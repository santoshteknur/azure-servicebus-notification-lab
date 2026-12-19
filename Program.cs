using Azure.Messaging.ServiceBus;
using System.Text.Json;

var provider = new SimulatedProvider();
if (args.Length == 0 || args[0] == "--test")
{
    using var rows = JsonDocument.Parse(File.ReadAllText("cases.json"));
    foreach (var row in rows.RootElement.EnumerateArray())
    {
        var trace = row.GetProperty("trace");
        var delivery = new Delivery(trace.GetProperty("attempts").GetInt32(),
            trace.GetProperty("accepted").GetInt32(), trace.GetProperty("state").GetString()!);
        if (delivery.Valid != row.GetProperty("expected").GetBoolean())
            throw new InvalidOperationException(row.GetProperty("id").GetString());
    }
    var recovered = await provider.SendAsync(new("a", 1, false));
    var replay = await provider.SendAsync(new("a", 1, false));
    var lostAck = await provider.SendAsync(new("b", 0, true));
    var failed = await provider.SendAsync(new("c", 3, false));
    if (recovered.Attempts != 2 || replay != recovered || lostAck.Accepted != 1 ||
        failed.State != "dead-letter" || provider.AcceptedCount != 2)
        throw new InvalidOperationException("Unexpected delivery state");
    Console.WriteLine("Retry, duplicate and lost acknowledgement checks passed.");
    return;
}

if (args.Length != 2 || args[0] != "--demo")
    throw new ArgumentException("Use --demo <dedicated-empty-test-queue>");
var connection = Environment.GetEnvironmentVariable("SERVICEBUS_CONNECTION")
    ?? throw new InvalidOperationException("Set SERVICEBUS_CONNECTION for the test namespace.");
await using var client = new ServiceBusClient(connection);
await using var sender = client.CreateSender(args[1]);
await using var receiver = client.CreateReceiver(args[1]);
var run = Guid.NewGuid().ToString("N");
Notice[] events = [new(run + "-a", 1, false), new(run + "-a", 1, false),
    new(run + "-b", 0, true), new(run + "-c", 3, false)];
foreach (var notice in events)
    await sender.SendMessageAsync(new ServiceBusMessage(BinaryData.FromObjectAsJson(notice))
    {
        MessageId = Guid.NewGuid().ToString("N"), CorrelationId = run
    });

for (int i = 0; i < events.Length; i++)
{
    var message = await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(15))
        ?? throw new TimeoutException("Expected a test message.");
    if (message.CorrelationId != run)
    {
        await receiver.AbandonMessageAsync(message);
        throw new InvalidOperationException("Use a dedicated empty queue.");
    }
    var notice = message.Body.ToObjectFromJson<Notice>()!;
    var outcome = await provider.SendAsync(notice);
    if (outcome.State == "completed")
        await receiver.CompleteMessageAsync(message);
    else
        await receiver.DeadLetterMessageAsync(message, "RetryBudgetExhausted");
    Console.WriteLine($"{notice.Id} {outcome}");
}

record Notice(string Id, int Failures, bool LoseAcknowledgement);
record Delivery(int Attempts, int Accepted, string State)
{
    public bool Valid => Attempts is >= 1 and <= 3 &&
        ((State == "completed" && Accepted == 1) ||
         (State == "dead-letter" && Accepted == 0 && Attempts == 3));
}

// Sequential, process-local provider. A real system needs durable idempotency keys.
sealed class SimulatedProvider
{
    readonly Dictionary<string, Delivery> receipts = new();
    public int AcceptedCount => receipts.Count;

    public async Task<Delivery> SendAsync(Notice notice)
    {
        if (receipts.TryGetValue(notice.Id, out var prior)) return prior;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            if (attempt <= notice.Failures)
            {
                if (attempt < 3) await Task.Delay(25 << (attempt - 1));
                continue;
            }
            var receipt = new Delivery(attempt, 1, "completed");
            receipts.Add(notice.Id, receipt);
            // If the response is lost, reconcile by key before sending again.
            if (notice.LoseAcknowledgement)
            {
                Console.WriteLine("Acknowledgement lost. Looking up provider receipt.");
                return receipts[notice.Id];
            }
            return receipt;
        }
        return new Delivery(3, 0, "dead-letter");
    }
}
