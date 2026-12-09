# FunEvents architecture

FunEvents sells tickets for entertainment events. Tickets are sold through:

- an **online portal**,
- the company's **own customer-service offices** around the world,
- **partners** with their own portals or points of sale (POS), who integrate with FunEvents and customize their experience.

This document answers part 1 of the test (general architecture of the ticket-sales system) and explains how the
prototype of part 2 (see the [README](../README.md)) implements a slice of it. What is only designed, not built,
is marked as **(design only)**.

## 1. Guiding decisions

| Decision | Why |
|---|---|
| **One single API, many clients** (no BFF) | The portal, the offices' tools, the partners and the console client all consume the same contract. A client is just another consumer; nobody gets a private backend. |
| **Gateway is infrastructure, not a layer** | It only routes `/v1/*`. No business logic, no response aggregation. |
| **One microservice per domain (DDD bounded context)** | Each context owns its model, its code and its database, and can be deployed and scaled on its own. |
| **Database per service** | A service is the only one that touches its own data. Services reference each other by *business code* (`ROCK2026`, `U001`), never by internal Id. |
| **Outbox + inbox over a message broker** | Keeps data in different databases consistent without distributed transactions. |
| **Asynchronous confirmation (HTTP 202)** | Booking needs several services to agree. The client gets `Pending` immediately and the result later. |
| **Idempotent consumers** | Delivery is at-least-once; every handler must tolerate repeats. See [idempotency.md](idempotency.md). |
| **The application does not know the database engine** | Only the EF Core provider NuGet package and one line of code name SQL Server. |
| **Aspire orchestrates everything** | One command starts databases, broker, services, relays and gateway, with service discovery, health checks and telemetry. |
| **Centralized versions** | The .NET version lives in `Directory.Build.props`; every NuGet version lives in `Directory.Packages.props`. |
| **Keep it simple** | It is a technical test: the smallest thing that is still realistic, with each step verifiable. |

## 2. System context

```mermaid
flowchart LR
    subgraph Clients
        Portal["Online portal<br/>(web components)"]
        Offices["Customer-service offices<br/>(worldwide)"]
        Partners["Partner portals / POS"]
        Console["Console client"]
    end

    Gateway["API gateway (YARP)<br/>single entry point /v1/*"]

    subgraph Services["Microservices (one per domain)"]
        Catalog["Catalog"]
        Inventory["Inventory"]
        Reservations["Reservations"]
    end

    Bus[["Message broker<br/>(Azure Service Bus)"]]

    Portal --> Gateway
    Offices --> Gateway
    Partners --> Gateway
    Console --> Gateway

    Gateway --> Catalog
    Gateway --> Inventory
    Gateway --> Reservations

    Reservations -. "ReservationRequested" .-> Bus
    Bus -. "ReservationRequested" .-> Inventory
    Inventory -. "StockReserved / StockRejected" .-> Bus
    Bus -. "StockReserved / StockRejected" .-> Reservations
    Reservations -- "HTTP: does the event exist?" --> Catalog
```

Solid arrows are synchronous HTTP; dotted arrows are asynchronous messages.

## 3. Clients

### One API for everyone

Every client, internal or external, uses the same versioned HTTP API (`/v1/...`). Differences between channels
(office vs. partner vs. portal) are handled by *who* calls (authentication and authorization, **design only**), not by
having a different backend per channel. Partners integrate against the same contract the portal uses.

### Web front end: web components and an event core (design only)

The portal is built from **web components**, so each component can be written in a different framework
(Angular, React, Vue) and still be assembled on the same page. This is also what lets partners embed or replace
individual pieces and customize their experience.

Components do not call each other: they communicate **through events**. A small framework-agnostic package,
**`@funevents/events`** (npm), is the *core of events*: it defines the event names and payloads
(for example `ticket-selected`, `reservation-requested`, `reservation-confirmed`) and the publish/subscribe helpers.
Because it is the same package in every technology, a React component and a Vue component understand each other.

```mermaid
flowchart LR
    Core["@funevents/events<br/>(npm package, framework-agnostic)"]
    A["Event list<br/>(Angular)"]
    B["Seat / quantity picker<br/>(React)"]
    C["Checkout summary<br/>(Vue)"]
    API["FunEvents API (/v1/*)"]

    A <-- "events" --> Core
    B <-- "events" --> Core
    C <-- "events" --> Core
    B -- "HTTP" --> API
    C -- "HTTP" --> API
```

This package and the components are documented here only; the prototype implements the back end and a console client.

## 4. Services (bounded contexts)

| Service | Owns | Exposes | Talks to |
|---|---|---|---|
| **Catalog** | Events: code, name, date, total capacity | `GET /v1/events/{code}` | Nobody |
| **Inventory** | Available tickets per event (`EventStock`) and the holds already granted (`StockHold`) | `GET /v1/events/{code}/availability`; consumes `ReservationRequested` | Publishes `StockReserved` / `StockRejected` |
| **Reservations** | Reservations and buyers | `POST /v1/events/{code}/reservations`, `GET /v1/reservations/{id}`; consumes `StockReserved` / `StockRejected` | Catalog (HTTP, to validate the event); publishes `ReservationRequested` |

Each service is split into a **Domain** project (business rules and repository interfaces; no EF Core, no ASP.NET)
and an **Api** project (endpoints, handlers, EF Core DbContext, repository implementations, migrations).

**Repository pattern.** Endpoints and message handlers never see the `DbContext`: they depend on small repository
interfaces declared in the Domain project (`IEventRepository`, `IInventoryRepository`, `IReservationRepository`,
`IBuyerRepository`), implemented with EF Core in `Api/Infrastructure`. Repositories only add and query; they never
save. Two small abstractions from `FunEvents.Messaging` complete the picture: `IOutbox` (add a message) and
`IUnitOfWork` (one `SaveChangesAsync` that commits repositories + outbox in a single transaction). HTTP endpoints
call `IUnitOfWork` once; message handlers never do, because the consumer commits (this is what keeps handlers
idempotent and atomic, see [idempotency.md](idempotency.md)). Examples of rules that live in the domain:

- `EventStock.TryReserve(qty)`: never lets `Available` go negative.
- `Reservation.Confirm()` / `Reject()`: only act from `Pending`; a resolved reservation never changes again.
- `Reservation.Create(...)`: refuses an event that has already started (the API answers `409`).

```mermaid
stateDiagram-v2
    [*] --> Pending: POST /reservations (202)
    Pending --> Confirmed: StockReserved
    Pending --> Rejected: StockRejected
    Pending --> Rejected: message dead-lettered
    Confirmed --> [*]
    Rejected --> [*]
```

## 5. Booking flow

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant G as Gateway
    participant R as Reservations
    participant Cat as Catalog
    participant B as Service Bus
    participant I as Inventory

    C->>G: POST /v1/events/ROCK2026/reservations {user, qty}
    G->>R: forward
    R->>Cat: GET /v1/events/ROCK2026 (does it exist?)
    Cat-->>R: 200
    Note over R: one transaction:<br/>Reservation(Pending) + Outbox(ReservationRequested)
    R-->>C: 202 Accepted, status Pending, Location: /v1/reservations/{id}

    R-)B: outbox relay publishes ReservationRequested
    B-)I: deliver
    Note over I: one transaction:<br/>deduct stock + StockHold + Outbox(reply) + Inbox
    I-)B: outbox relay publishes StockReserved or StockRejected
    B-)R: deliver
    Note over R: one transaction:<br/>Pending -> Confirmed / Rejected + Inbox

    C->>G: GET /v1/reservations/{id}
    G->>R: forward
    R-->>C: 200 Confirmed (or Rejected)
```

The only synchronous call between services is the event-existence check against Catalog; if Catalog is down the
client gets `503`. Everything else is asynchronous.

## 6. Data

- **One database per service**: `catalogdb`, `inventorydb`, `reservationsdb`.
- **In development** the three databases live in **one SQL Server container** (cheap and simple). **In production**
  each service points to its own server just by changing its connection string; nothing else changes.
- **The application does not know the database engine.** Domain, repository interfaces, endpoints and handlers know
  nothing about it; only the repository implementations and DbContexts use EF Core. The engine is named in exactly one place per service, `Program.cs`
  (`AddSqlServerDbContext`), plus the design-time factory used by `dotnet ef`, and both carry a comment saying so.
  Switching to PostgreSQL means swapping the EF Core provider package, that line, and regenerating the migrations
  (which are provider-specific).
- Dates are stored and returned as UTC.

## 7. Messaging

**Transport:** Azure Service Bus (the Aspire emulator locally), with two queues:

| Queue | Receives | Consumer |
|---|---|---|
| `inventory` | `ReservationRequested` | Inventory |
| `reservations` | `StockReserved`, `StockRejected` | Reservations |

### Outbox

A service never publishes to the broker inside its business transaction. It writes the message to its own
**`Outbox` table in the same transaction** as the business change. That is what makes "save the reservation" and
"tell Inventory about it" atomic across two databases.

### A separate, scalable relay

Publishing is done by **`FunEvents.OutboxRelay`**, a **separate deployable**, not a background service inside the
API. It can be scaled on its own, independently of the API. It is *one project, several instances*: the same code is
started once per service that has an outbox (`inventory-relay`, `reservations-relay`), each reading its own
service's database.

Several instances can run for the same database. Each one **claims** a batch by setting `LockedUntil`, and a
`RowVersion` concurrency token guarantees that if two instances claim the same row only one wins. If the broker is
down the relay backs off and retries; no message is lost.

### Inbox

The consumer (a `ServiceBusProcessor` inside each service API) records every processed `MessageId` in an **`Inbox`**
table, **in the same transaction** as the handler's changes. That turns the broker's at-least-once delivery into
effectively-once processing. Details, and why the inbox alone is not enough, are in [idempotency.md](idempotency.md).

### Observability: one trace id end to end

The **trace id is the correlation id**. It is a W3C `traceparent`, so no custom header or library is needed:

1. A client may start a trace (the console client does, and prints the id); otherwise the first service creates it.
   The gateway and `HttpClient` propagate it automatically.
2. When a use case adds a message to the outbox, the current `traceparent` is stored **in the outbox row**
   (`OutboxMessage.TraceParent`), in the same transaction as the business change.
3. The relay publishes the message in a `publish <Type>` span (a child of the stored context) and sends the
   `traceparent` as a Service Bus application property.
4. The consumer resumes it in a `process <Type>` span. Any message created while handling it (`StockReserved`)
   stores that context, so the chain continues for as many hops as needed.

Result: one trace in the Aspire dashboard with the HTTP request, both queues and both services. Logs carry the same
trace id (OpenTelemetry adds it), so filtering logs by it shows everything that happened for one booking.
The code is in `FunEvents.Messaging/MessagingTelemetry.cs`; the sources are registered in `ServiceDefaults`.

### A reservation never stays Pending when its messages are lost for good

Service Bus redelivers a message that fails and, after the delivery limit, moves it to the **dead-letter queue** (DLQ).
Nobody would ever answer the client then, so the Reservations service runs a small worker (`DeadLetterWorker`) that
reads the DLQ of both queues of the flow:

| DLQ | Message found there | Meaning |
|---|---|---|
| `inventory` | `ReservationRequested` | Inventory could not process the request |
| `reservations` | `StockReserved` / `StockRejected` | Reservations could not process the answer |

For each one, `DeadLetterPolicy` rejects the reservation (reason "Processing failed (message dead-lettered)") if it is
still `Pending`, and in the same transaction adds a `ReservationFailed` message to the outbox. Inventory handles it
idempotently, by the state of the `StockHold`:
- tickets were held (for example the answer was lost): they are **given back**, once; a repeated message changes nothing;
- no hold exists yet: a hold that is **not granted** is recorded, so a late `ReservationRequested` becomes a no-op.

Why the DLQ and not a timer: the reservation is rejected only when delivery has definitively failed, never because the
system is merely slow or Inventory is down for a while (the messages wait in the queue and are processed on recovery).
A message that is not part of the flow (an unknown type, an unreadable body, or a `ReservationFailed` that Inventory
could not process) is **parked**: stored in the `ParkedMessages` table of the Reservations database with its queue,
subject, body and dead-letter reason, logged as an error, and removed from the DLQ. Nothing is lost, the DLQ empties,
and the worker never reads the same message in a loop. The table key is the Service Bus `MessageId`, so parking the
same message twice (a crash before completing it) is harmless. A confirmation racing
with this rejection cannot also win: `Reservation.RowVersion` makes one of the two saves fail and be re-evaluated.

## 8. Concurrency

Selling the last tickets is the classic race. Inventory protects `EventStock` with an optimistic concurrency token
(`RowVersion`). If two consumers deduct from the same row at once, one fails on save and **repeats the handler with
fresh data** (bounded to five attempts, then the broker redelivers). An integration test fires 50 parallel
reservations at an event with capacity 5 and checks that exactly 5 are confirmed.

## 9. Offices worldwide and partners (design only)

None of this is implemented in the prototype; it is how the architecture is meant to extend:

- **Offices around the world.** The API is stateless and the broker decouples services, so the same system can be
  deployed in several regions. Offices use the same API and web components. The natural next questions are where
  Inventory lives (a single source of truth for stock per event avoids overselling) and how reads are cached close to
  each region.
- **Partners.** They call the same public API with their own credentials (API keys or OAuth client credentials),
  with per-partner rate limits applied at the gateway. For asynchronous results, partners can poll
  `GET /v1/reservations/{id}` as the console client does; webhooks would be the natural evolution (the outbox
  is already the right place to emit them).
- **Customization.** Partners customize the experience by composing or replacing web components, which only depend on
  the event contract in `@funevents/events` and on the public API.

## 10. Orchestration and conventions

- **.NET Aspire** (`FunEvents.AppHost`) declares the SQL Server container with three databases, the Service Bus
  emulator with two queues, every service, both relays and the gateway. It gives service discovery between
  services (`http://catalog`), health checks (`/health`, `/alive` in development), OpenTelemetry and a dashboard.
- **Versions:** `Directory.Build.props` holds the target framework (`net10.0`), nullable and implicit usings for all
  projects; `Directory.Packages.props` holds every NuGet version (central package management).
- **Minimal APIs** for every HTTP service; **ProblemDetails** for every error response.
- **Language:** code comments, log messages and all text in the repository are in English.
- **Contracts:** messages and HTTP DTOs shared by services live in `FunEvents.Contracts`. The message type name is
  the Service Bus message `Subject`.

## 11. Testing

**Unit tests** (`tests/FunEvents.UnitTests`, no Docker, milliseconds) cover the domain rules and the message handlers
with fake repositories (this is what the repository pattern buys): stock never negative, one-way state changes,
the dead-letter policy, events that already started, and handlers that are idempotent when a message is delivered more than once.

**Integration tests** (`tests/FunEvents.IntegrationTests`) start the whole system through the real AppHost and use it
only through the gateway. They cover the reservation flow, validation errors, an event that already started, the
50-in-parallel concurrency scenario, idempotency (same reservation in two messages, same message delivered twice, late
or duplicated results), a poison message reaching the dead-letter queue (the reservation is rejected), giving the tickets back exactly once, and the trace id.

## 12. Known limits and next steps

What the prototype deliberately leaves out:

| Not done | Notes |
|---|---|
| Authentication and authorization, partner credentials, rate limiting | Would live at the gateway plus per-service authorization. |
| Payments | A reservation holds stock; there is no charge. |
| `Idempotency-Key` header on `POST` | Today two identical POSTs create two reservations. |
| Reviewing and replaying `ParkedMessages` | They are only stored today; a human reads them with SQL. An admin endpoint to list and replay them would be the next step. |
| Cleanup of the Outbox and Inbox tables | Processed rows are kept forever; a periodic purge (for example older than 7 days) is needed in production. |
| Cancellation | No way to cancel a reservation or return its stock. |
| Webhooks / push notifications | Clients poll. |
| Slow `503` when Catalog is down | The default resilience timeout makes the call take about 30 s before failing; it could be lowered. |
| Real message broker choice in production | The outbox/inbox code only needs a transport; Service Bus is used here. |
| Observability beyond the Aspire dashboard | OpenTelemetry is wired, but no external collector is configured. |
| Seed data | Events, stock and buyers are loaded at startup for the demo; Inventory seeds its own copy of the capacities. |
