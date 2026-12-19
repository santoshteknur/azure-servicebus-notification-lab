# Azure Service Bus notification delivery in C#

The [.NET 10 worker](Program.cs) sends and consumes test messages using Azure.Messaging.ServiceBus. It separates transport message IDs from business keys and reconciles a lost acknowledgement against a simulated provider.

## Run locally

```sh
dotnet run -- --test
```

The default test runs offline after package restore. It checks redelivery, retries, failure after three attempts and the six fixtures.

### Optional broker demonstration

Use a dedicated empty, non-session test queue with no other consumers. Configure SERVICEBUS_CONNECTION privately for an emulator or test namespace with send and listen permissions. Run `dotnet run -- --demo queue-name`. The demo sends four messages, including one logical duplicate, and leaves one failed message in the dead-letter queue. Cloud use can incur charges. Never use a shared or production queue.

Receipts are process-local. Restarting loses deduplication history. The simulation does not send email or SMS.

## Scenario

```mermaid
flowchart TD
  Q[Message] --> W[Consumer]
  W --> D{Already accepted?}
  D -->|Yes| C[Complete]
  D -->|No| S[Contact provider]
  S -->|Accepted| C
  S -->|Transient failure| R{Retry budget left?}
  R -->|Yes| W
  R -->|No| L[Dead-letter]
```

## Test data and credits

The examples in [cases.json](cases.json) include both accepted and rejected outcomes. The original jq check is optional. The application runs independently.

The [upstream project](https://github.com/Azure/azure-service-bus-emulator-installer) retains its own license and notices. The implementation here is a separate demonstration using synthetic data. No production service or real transaction is involved.
