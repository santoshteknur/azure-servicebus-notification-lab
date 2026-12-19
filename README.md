# Notification delivery during an outage

**If a provider accepts a message but loses the acknowledgement, will the customer receive two notifications?**

An Azure Service Bus exercise on duplicate delivery, bounded retries and dead-letter handling.

## Scope

This is a companion lab for [Azure/azure-service-bus-emulator-installer](https://github.com/Azure/azure-service-bus-emulator-installer). The application and its history belong to the upstream contributors. The lab adds synthetic examples, a decision rule and a procedure for evaluating observations. The examples are test inputs, not measured results from a running application. The upstream project does not promise this lab's proposed behavior.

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

## Try the rule offline

With jq 1.6 or newer, run the following in this directory.

```sh
jq -e -f check.jq cases.json
```

All 6 cases should match their expected verdicts. A mismatch exits with an error. To evaluate your own observations, copy the JSON, keep each case ID unique and set `expected` to `true` for every outcome that must satisfy the rule. Keep test data fictional.

The proposed policy allows up to three provider attempts per notification. A completed notification needs exactly one acceptance. Exhausted attempts without acceptance require dead-letter handling. A dead letter is a valid failure path, not successful delivery.

## Collect observations

1. Follow the upstream Docker instructions and open its linked .NET sender and receiver samples. Use a disposable local queue.
2. Send two messages with the same logical notification key. Track provider acceptances separately from broker deliveries using a test double. The emulator supplies messaging, not an email provider.
3. Model an unavailable provider for three attempts and inspect the dead-letter queue. Repeat with recovery on the second attempt.
4. Simulate a lost acknowledgement after acceptance. Reconcile with the test provider before a retry. Record the terminal state once all attempts settle.


Record the upstream revision, runtime, input, observed outcome and any limitations in a separate results file. Never commit credentials, real customer records or raw private traces. If the sample lacks a required observation, record that gap instead of treating it as a pass.

## Attribution

The [upstream project](https://github.com/Azure/azure-service-bus-emulator-installer) retains its own license and notices. Follow the linked project README for setup instructions. The offline check needs no cloud services.
