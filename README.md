# FunEvents ticket-booking prototype

A small but realistic slice of a ticket-sales system: a **console client** books tickets for an event, through a
**single web API** made of three microservices (Catalog, Inventory, Reservations) that stay consistent through the
**outbox/inbox pattern** over **Azure Service Bus**. Everything is orchestrated with **.NET Aspire**.

- Architecture, decisions and diagrams: [docs/architecture.md](docs/architecture.md)
- Why and how the queue consumers are idempotent: [docs/idempotency.md](docs/idempotency.md)

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Docker (Docker Desktop is fine). Aspire starts SQL Server and the Azure Service Bus emulator as containers.
  The first start downloads the images; on Apple Silicon they run emulated and take longer.

## Run the system

From the repository root:

```bash
dotnet run --project src/FunEvents.AppHost --launch-profile http
```

This starts SQL Server (three databases), the Service Bus emulator (two queues), the three services, the two outbox
relays and the gateway. Databases are migrated and seeded automatically.

- Aspire dashboard (resources, logs, traces): http://localhost:15019
- Public API (the gateway): **http://localhost:5080**

Seed data: events `ROCK2026` (capacity 100) and `TEATRO2026` (capacity 5); buyers `U001` and `U002`.

Stop it with Ctrl+C.

## Book tickets with the console client

With the system running, in another terminal:

```bash
dotnet run --project src/FunEvents.Console -- --event ROCK2026 --user U001 --qty 2
```

The client posts the reservation, receives `202 Accepted` with status `Pending`, then polls until the reservation is
`Confirmed` or `Rejected` (up to 30 s).

| Option | Meaning |
|---|---|
| `--event` | Event code (case-insensitive) |
| `--user` | Buyer code (case-insensitive) |
| `--qty` | Number of tickets, 1 to 10 |
| `--api` | Gateway URL. Default: the `FUNEVENTS_API` environment variable, or `http://localhost:5080` |

The client prints a **trace id** (the correlation id). Paste it in the dashboard's *Traces* or *Structured logs*
page to see the HTTP request and all the asynchronous work (outbox, queues, consumers) of that booking as one
trace. See [architecture.md](docs/architecture.md) (Observability).

Exit codes: `0` confirmed, `1` rejected, `2` error (usage, network, server or timeout).

Try the sold-out case: `TEATRO2026` only has 5 tickets, so the sixth ticket is rejected.

## API

All requests go through the gateway. Errors are `application/problem+json`.

| Method and path | Service | Result |
|---|---|---|
| `GET /v1/events/{code}` | Catalog | `200` event, `404` |
| `GET /v1/events/{code}/availability` | Inventory | `200` available tickets, `404` |
| `POST /v1/events/{code}/reservations` body `{"userCode":"U001","quantity":2}` | Reservations | `202` + `Location` (status `Pending`), `400` invalid quantity, `404` unknown user or event, `409` the event has already started, `503` Catalog unavailable |
| `GET /v1/reservations/{id}` | Reservations | `200` (`Pending` / `Confirmed` / `Rejected`), `404` |

```bash
curl -i -X POST http://localhost:5080/v1/events/ROCK2026/reservations \
  -H 'Content-Type: application/json' \
  -d '{"userCode":"U001","quantity":2}'
```

## Run the tests

There are two test projects.

**Unit tests** (`tests/FunEvents.UnitTests`) need no Docker and run in milliseconds. They cover the domain rules
(stock never negative, a reservation moves out of `Pending` only once, the dead-letter policy, events that already started) and the
message handlers with fake repositories, including that **delivering the same message twice is harmless**.

```bash
dotnet test tests/FunEvents.UnitTests
```

**Integration tests** (`tests/FunEvents.IntegrationTests`) start the whole system through the AppHost (Docker required)
and talk to it only through the gateway. Stop the system first: the tests use the same fixed gateway port (5080).

```bash
dotnet test
```

They cover the reservation flow, validation errors, an event that already started, **50 parallel reservations over a
capacity of 5** (exactly 5 confirmed), the **idempotency** of the queue consumers, a **poison message reaching the dead-letter
queue** (the reservation ends `Rejected`), a message of an unknown type being **parked**, and the trace id kept across the asynchronous hops.

## Repository layout

```
src/
  FunEvents.AppHost/          Aspire: declares and wires every resource
  FunEvents.ServiceDefaults/  Shared Aspire defaults (telemetry, health, resilience, service discovery)
  FunEvents.Gateway/          YARP reverse proxy: the single /v1/* entry point (routes only, no logic)
  FunEvents.Contracts/        Messages and DTOs shared between services and clients
  FunEvents.Messaging/        Outbox, inbox, handler contract and queue consumer (EF Core abstractions only)
  FunEvents.OutboxRelay/      Separate worker that publishes the outbox to Service Bus (one instance per service)
  FunEvents.Console/          Console client
  Catalog/                    FunEvents.Catalog.Domain + FunEvents.Catalog.Api
  Inventory/                  FunEvents.Inventory.Domain + FunEvents.Inventory.Api
  Reservations/               FunEvents.Reservations.Domain + FunEvents.Reservations.Api
tests/
  FunEvents.UnitTests/        Domain and handler unit tests (no Docker)
  FunEvents.IntegrationTests/ Aspire-based integration tests
docs/                         Architecture and idempotency
```

Each service has a **Domain** project (rules and repository interfaces, no EF Core or ASP.NET) and an **Api** project
(endpoints, handlers, repository implementations, DbContext, migrations). Endpoints and handlers use repositories,
never the `DbContext`.

## Where to change things

| I want to... | Change |
|---|---|
| Change the .NET version | `TargetFramework` in `Directory.Build.props` |
| Change a NuGet version | `Directory.Packages.props` (projects never carry a `Version`) |
| Add a query or a write to a service | Its repository interface (Domain) and implementation (`Api/Infrastructure`) |
| Use another database engine | The EF Core provider package and the single `AddSqlServerDbContext` line in each service's `Program.cs` (and `DesignTimeFactory`), then regenerate migrations |
| Scale a relay | Add another resource in `AppHost.cs` with the same project and `outboxdb` reference as the relay (for example `inventory-relay-2`); `WithReplicas(n)` did not start a second instance here |
| Add or change a gateway route | `ReverseProxy` section of `src/FunEvents.Gateway/appsettings.json` |
| Add a migration | `dotnet tool restore`, then `dotnet ef migrations add <Name> --project src/<Service>/FunEvents.<Service>.Api --output-dir Infrastructure/Migrations` |
| Change seed data | The `DatabaseInitializer` of each service (Inventory seeds its own copy of the capacities) |

## Conventions

- Code comments, log messages and all text in the repository are in English.
- Every queue consumer must be idempotent (see [docs/idempotency.md](docs/idempotency.md)).
- Services reference each other by business code (`ROCK2026`, `U001`), never by internal Id.

## Known limits

No authentication, payments, cancellation or `Idempotency-Key` header;
see [docs/architecture.md](docs/architecture.md#12-known-limits-and-next-steps) for the full list.
