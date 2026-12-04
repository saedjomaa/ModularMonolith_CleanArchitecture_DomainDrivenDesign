# Build record

The project was first planned in phases (0–8). At the user's request it was then **built in one pass**.
This file records what exists, how it was verified, and which DDD / Clean concepts each part teaches, in the order a learner should read the code.

| # | Part | Status |
|---|---|---|
| 0 | Strategic design (`Domain.md`) | Done |
| 1 | Solution skeleton + Domain building blocks | Done |
| 2 | Application + Infrastructure building blocks (CQRS interfaces, unit of work, Outbox / Inbox) | Done |
| 3 | Users | Done |
| 4 | Courses | Done |
| 5 | Enrollment | Done |
| 6 | Billing | Done |
| 7 | Notifications | Done |
| 8 | Tests, migrations, docs | Done |

## Verification (2026-12-03)

- `dotnet build ModularMonolith_CleanArchi_DDD.slnx`: 0 warnings, 0 errors (`TreatWarningsAsErrors` on).
- `dotnet test`: **54** domain unit tests and **75** architecture tests pass.
- Migrations `Initial` for all 5 DbContexts; applied automatically at startup in Development.
- End-to-end run against the API (`docs/TestPlan.ar.md` covers the same flow by hand):
  1. seeded instructor creates and publishes a course (capacity 1); publishing twice → `409 Courses.AlreadyPublished`;
  2. two students register; duplicate email → `409`;
  3. student A takes the seat (`Pending`), student B is waitlisted at position 1; A enrolling again → `409`;
  4. Billing issues A's invoice (120.50, `Unpaid`); A pays; paying again → `409 Billing.AlreadyPaid`;
  5. A's enrollment becomes `Confirmed`, and A gets one confirmation message;
  6. A is refunded → A's enrollment `Cancelled (Refunded)`, B is promoted to `Pending`, A gets exactly one "refund complete" message;
  7. B's card is declined → B's enrollment `Cancelled (PaymentFailed)` with a "payment was declined" message;
  8. the instructor sees the roster (`seatsTaken = 0`), a student gets `403`, no token gets `401`.

## What each part teaches

### 0 — Strategic design
Ubiquitous language, subdomains (core / supporting / generic), bounded contexts, context map, published language, anti-corruption layer. Files: `docs/Domain.md`.

### 1 — Domain building blocks
Entity (identity equality) vs value object (value equality), aggregate root with domain events, business rules as objects (`IBusinessRule` + `CheckRule`), `Result` instead of exceptions, shared kernel (`Money`). Files: `src/BuildingBlocks/Domain`.

### 2 — Application + Infrastructure building blocks
CQRS (`ICommandHandler`, `IQueryHandler`), unit of work per module, ports, domain events → integration events through the Outbox, Inbox with retries and idempotency. Files: `BuildingBlocks.Application`, `BuildingBlocks.Infrastructure`.

### 3 — Users (generic)
A thin model for a generic subdomain; keeping a framework (Identity) out of the domain behind a port (`IIdentityService`); value objects that validate themselves (`Email`, `PhoneNumber`); two writes in one transaction (Identity user + profile).

### 4 — Courses (supporting)
A rich aggregate with named business rules, strongly-typed ids, a repository per aggregate, the CQRS read side, events raised only when other contexts care (`CourseDetailsChanged` only after publishing).

### 5 — Enrollment (core)
Choosing aggregate size from invariants (`CourseSeats` holds all seats), entities inside an aggregate, optimistic concurrency (`rowversion`), a context's own id types, local read models, idempotent policies.

### 6 — Billing (supporting)
Why payment attempts live inside `Invoice` (one consistency boundary), ports and adapters (`IPaymentGateway`), the domain never calling the outside world (`EnsurePayable` → gateway → `RecordPayment`), time as an input (`PaymentWindow`, `RefundWindow`), a background worker that only sends a command.

### 7 — Notifications (generic)
A context that only consumes and builds its own view of others (`Recipients`, `CourseTitles`), a domain service (`MessageComposer`), translating another context's language into ours (`CancellationReason` string → `CancellationCause`).

### 8 — Tests
Domain tests with no database, DI or mocks; architecture tests that keep the dependency rule and module boundaries from eroding.

## Ideas for later (not built)

- In-module domain event handlers (`IDomainEventHandler<T>`), for reactions inside the same context and transaction.
- Integration tests with `WebApplicationFactory` for the event chain (today: the manual test plan).
- A `.http` file with the full scenario.
- `CoursePriceChanged` / `CourseCapacityChanged` as separate fine-grained events instead of `CourseDetailsChanged`.
