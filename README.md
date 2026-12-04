# CourseHub — Modular Monolith + Clean Architecture + DDD

A course platform backend (.NET 11, Minimal APIs, EF Core, SQL Server LocalDB) built as a **learning template**:

- **Modular Monolith**: one deployable, five modules (Users, Courses, Enrollment, Billing, Notifications).
- **Domain-Driven Design**: each module is a bounded context with its own model, language and database schema.
- **Clean Architecture**: each module is split into Domain, Application, Infrastructure, Presentation and IntegrationEvents projects.

It implements the same business as `../ModularMonolith_VerticalSliceArchitecture`, so the two styles can be compared side by side (`docs/Architecture.md` §8).

## Run it

```powershell
dotnet tool restore
dotnet build
dotnet test
dotnet run --project src/Bootstrapper/CourseHub.Api --launch-profile http
```

- Scalar: `http://localhost:5288/scalar`
- Database: `CourseHubDdd` on `(localdb)\MSSQLLocalDB`, created and migrated at startup in Development.
- Seeded instructor: `instructor@coursehub.local` / `Instructor#2026`.
- Walk through the whole scenario by hand with `docs/TestPlan.ar.md`.

Build output goes to `out/` instead of each project's `bin/obj`, with short folder and file names: this folder's path is long, and Windows (and Visual Studio) refuse paths over 260 characters (`docs/Architecture.md` §6).

## How to read it to learn DDD

1. **The language first.** `docs/Domain.md` §1–4: the ubiquitous language, why Enrollment is the *core* subdomain, the bounded contexts and how they relate. No code yet: this is the part of DDD most projects skip.
2. **The building blocks.** `src/BuildingBlocks/Domain`: `Entity`, `AggregateRoot`, `IBusinessRule`, `Result`, `Money`. Small files; read all of them.
3. **A simple aggregate.** `src/Modules/Courses/Domain/Courses`: `Course.cs`, its value objects and `Rules/CourseRules.cs`. Then its tests in `tests/CourseHub.UnitTests/Courses`.
4. **One use case through all layers.** Publishing a course: `CoursesEndpoints.cs` (Presentation) → `CourseCommands.cs` (Application) → `Course.Publish` (Domain) → `CoursesPersistence.cs` + `CoursesModule.cs` (Infrastructure: repository, unit of work, domain event mapper) → `CoursesIntegrationEvents.cs` (the published language).
5. **The core aggregate.** `src/Modules/Enrollment/.../Seats/CourseSeats.cs` and the comment on why it is big. Then `tests/CourseHub.UnitTests/Enrollment`.
6. **Contexts talking through events.** `.../Application/IntegrationEventHandlers/IntegrationEventHandlers.cs` in Enrollment, Billing and Notifications: anti-corruption layers, local read models, idempotency.
7. **Ports and adapters.** Billing's `IPaymentGateway` and how `Invoice` stays pure (`EnsurePayable` → gateway → `RecordPayment`); Notifications' `MessageComposer` domain service.
8. **Keeping the shape.** `tests/CourseHub.ArchitectureTests`: the dependency rule and module boundaries as tests.

## Docs

| File | What |
|---|---|
| `docs/Requirements.md` | Business rules, each with an id (CRS-03, ENR-04, …) and the design decisions |
| `docs/Domain.md` | Strategic and tactical design: language, subdomains, context map, aggregates, events |
| `docs/Architecture.md` | Projects, layers, dependency rules, request and event flows, data |
| `docs/Conventions.md` | Code style and the DDD building block rules |
| `docs/Phases.md` | Build record: what was verified and what each part teaches |
| `docs/TestPlan.ar.md` | Manual end-to-end test plan (Arabic) |
| `AGENTS.md` | Instructions for AI coding agents |
