# Idempotency of the Service Bus consumers

**Principle:** every service that reads from a queue must be idempotent. Processing a message N times
must leave the system exactly as if it had been processed once.

## Why it is essential

Delivery is *at least once*, never *exactly once*. A message can arrive repeated because:

- the outbox relay publishes to Service Bus and dies before marking the row as sent: it republishes it;
- the consumer processes and saves, but dies before `Complete`: Service Bus redelivers it;
- the message lock expires while it is being processed and another instance receives it;
- someone reprocesses the dead-letter queue by hand.

And duplicates can reach two instances of the same service **at the same time**.

## Two layers of defense (both are necessary)

| Layer | Where | What it prevents | Key |
|---|---|---|---|
| 1. Inbox | `MessageConsumer` (`FunEvents.Messaging` library) | Reprocessing the *same message* | `MessageId` (PK of the `Inbox` table) |
| 2. Business key | Each handler | Reprocessing the *same fact* in different messages | Natural key or state, e.g. `ReservationId` |

Layer 1 is generic and is run by the consumer for every handler. Layer 2 is the responsibility of each
handler and is declared in the `IMessageHandler` contract.

## How the consumer works

For each message, **in a single transaction** (one `SaveChanges`):

1. Is the `MessageId` in the Inbox? Yes -> it is completed without running anything.
2. The handler runs (domain changes + new messages to the outbox).
3. The `MessageId` is inserted into the Inbox.
4. Only after saving is `Complete` called in Service Bus.

If two instances process the same message at the same time, the Inbox PK makes one of them fail; that one
detects it (the message is already in the Inbox) and completes it as a duplicate. If two instances collide on the
same business row (`RowVersion`), the handler is repeated with fresh data up to 5 times.

Because changes, reply (outbox) and mark (inbox) go together, there is no intermediate state: either the message
was fully processed or it was not processed at all.

## Current handlers

| Service | Message | Idempotency key |
|---|---|---|
| Inventory | `ReservationRequested` | `StockHold.ReservationId` (if it exists, nothing is deducted and no reply is sent again) |
| Reservations | `StockReserved` / `StockRejected` | Only transitions from `Pending` (a final state is never changed again) |

Every new handler must declare its key here.

## What has been verified

- The same message resent (same `MessageId`): processed once (Inbox).
- The same reservation in two messages with different `MessageId`: deducted once (`StockHold`).
- Two Inventory instances competing with 380 messages: each capacity is granted exactly, with no losses.
- A late `StockRejected` over a confirmed reservation, a `StockReserved` over a rejected one, and a message for an
  unknown reservation: no state change.
- Pending (step 8): automated tests for all of the above.
