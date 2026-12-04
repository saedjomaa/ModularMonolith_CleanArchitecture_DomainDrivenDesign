# Architecture

**Modular Monolith** (one deployable, five modules) where each module is a **DDD bounded context** split into **Clean Architecture** layers, one project per layer.
The business model itself is described in `Domain.md`; this file is about where code lives and how it flows.

## 1. Solution layout

```
ModularMonolith_CleanArchitecture_DomainDrivenDesign/
├── ModularMonolith_CleanArchi_DDD.slnx
├── Directory.Build.props, Directory.Packages.props, dotnet-tools.json, .editorconfig
├── AGENTS.md, CLAUDE.md, README.md
├── docs/                          Requirements, Domain, Architecture, Conventions, Phases, TestPlan.ar
├── out/                           Build output (bin, obj) for every project — see §6
├── src/
│   ├── Bootstrapper/
│   │   └── CourseHub.Api/                            Composition root: Program.cs, OpenAPI, ProblemDetails
│   ├── BuildingBlocks/                               Reusable DDD + Clean base types (no business)
│   │   ├── Domain/          CourseHub.BuildingBlocks.Domain: Entity, AggregateRoot, IDomainEvent, IBusinessRule, Result, Error, Money
│   │   ├── Application/     CourseHub.BuildingBlocks.Application: ICommand / IQuery + handlers, IUnitOfWork, IIntegrationEvent(Handler), Roles
│   │   ├── Infrastructure/  CourseHub.BuildingBlocks.Infrastructure: UnitOfWork<T>, Outbox / Inbox, module DbContext + handler registration
│   │   └── Presentation/    CourseHub.BuildingBlocks.Presentation: IEndpoint discovery, Result → ProblemDetails, ProducesErrors
│   └── Modules/
│       ├── Users/
│       │   ├── Domain/              CourseHub.Modules.Users.Domain.csproj
│       │   ├── Application/         CourseHub.Modules.Users.Application.csproj
│       │   ├── Infrastructure/      CourseHub.Modules.Users.Infrastructure.csproj
│       │   ├── Presentation/        CourseHub.Modules.Users.Presentation.csproj
│       │   └── IntegrationEvents/   CourseHub.Modules.Users.IntegrationEvents.csproj
│       ├── Courses/         (same 5 projects)
│       ├── Enrollment/      (same 5 projects)
│       ├── Billing/         (same 5 projects)
│       └── Notifications/   (same 5 projects)
└── tests/
    ├── CourseHub.UnitTests/           Domain unit tests, one folder per module (no database, no DI, no mocks)
    └── CourseHub.ArchitectureTests/   Layer and module boundary rules (NetArchTest + assembly references)
```

**Folder names are short on purpose.** A project's folder is just its layer name (`Domain/`), while the project, assembly and namespace keep the full name (`CourseHub.Modules.Courses.Domain`). With full-name folders, 11 project paths were longer than 260 characters (the Windows `MAX_PATH`), and Visual Studio aborted opening the solution without any message (`dotnet build` still worked). Keep every path under 260; the longest today is about 255 (a migration snapshot in Notifications).

## 2. The layers inside a module (Courses as the example)

Dependencies point **inwards**: Presentation → Application → Domain ← Infrastructure.

```
Domain/            Pure C#. No EF, no ASP.NET, no other module.
└── Courses/                                 One folder per aggregate
    ├── Course.cs                            Aggregate root + its domain events + ICourseRepository
    ├── ValueObjects.cs                      CourseId, InstructorId, CourseTitle, CoursePrice, Capacity, CourseStatus
    ├── CourseErrors.cs                      Error codes "Courses.*"
    └── Rules/CourseRules.cs                 IBusinessRule classes (CRS-03, CRS-05, CRS-08 …)

Application/       Use cases. Orchestrates; contains no business rules.
└── Courses/
    ├── CourseCommands.cs                    Commands + their handlers + ICoursesUnitOfWork
    └── CourseQueries.cs                     Query records + DTOs (their handlers are in Infrastructure)
    (other modules also have IntegrationEventHandlers/ and Abstractions/Ports.cs)

Infrastructure/    Technical details. Implements the interfaces above.
├── Persistence/CoursesPersistence.cs        DbContext (schema "courses"), EF configurations, repository, unit of work
├── Persistence/Migrations/
├── Queries/CourseQueryHandlers.cs           Read side: EF AsNoTracking → DTO
└── CoursesModule.cs                         AddCoursesModule(...) + CoursesDomainEventMapper

Presentation/      HTTP only.
└── CoursesEndpoints.cs                      AddCoursesPresentation, MapCoursesModule, one IEndpoint class per endpoint

IntegrationEvents/ The published language (public records only)
└── CoursesIntegrationEvents.cs              CoursePublished, CourseDetailsChanged
```

Small related types share one file, grouped by topic (an aggregate with its events and repository interface; all commands of an aggregate). This keeps each layer readable in a few files. Split a file when it grows past what you can read in one sitting.

## 3. Dependency rules

| Project | May reference |
|---|---|
| `BuildingBlocks.Domain` | Nothing (only the BCL) |
| `BuildingBlocks.Application` | `BuildingBlocks.Domain` |
| `BuildingBlocks.Infrastructure` | `BuildingBlocks.Application`, EF Core, ASP.NET Core (hosting) |
| `BuildingBlocks.Presentation` | `BuildingBlocks.Application`, ASP.NET Core |
| `<X>.Domain` | `BuildingBlocks.Domain` |
| `<X>.Application` | `<X>.Domain`, `BuildingBlocks.Application`, **other modules'** `IntegrationEvents` (to handle them) |
| `<X>.IntegrationEvents` | `BuildingBlocks.Application` (for `IIntegrationEvent`) only |
| `<X>.Infrastructure` | `<X>.Application`, `<X>.IntegrationEvents`, `BuildingBlocks.Infrastructure` |
| `<X>.Presentation` | `<X>.Application`, `BuildingBlocks.Presentation` |
| `CourseHub.Api` | `BuildingBlocks.*`, every module's `Infrastructure` and `Presentation` (registration only) |

Checked by `tests/CourseHub.ArchitectureTests`:
- Domain uses nothing outside `BuildingBlocks.Domain` (no EF Core, ASP.NET Core, Application or other layers).
- Application uses no EF Core, no ASP.NET Core, no Infrastructure, no Presentation.
- Presentation uses no Infrastructure and no EF Core.
- A project of module A references a project of module B **only** if it is B's `IntegrationEvents`.
- `IntegrationEvents` projects reference no module at all.
- Aggregates and entities are `sealed`.

Not checked by a test, but followed:
- No module reads another module's tables or schema; no foreign keys across modules (ids only).
- Presentation reaches Domain only for the `<Aggregate>Errors` classes (to document error codes with `.ProducesErrors(...)`) and for value-object length constants on request records. It never calls domain methods.
- Everything is `internal`, except the registration entry points (`Add<X>Module`, `Add<X>Presentation`, `Map<X>Module`) and the integration events.

## 4. How a request flows

### Command (changes state)

```
HTTP POST /courses/{id}/publish
 └─ Presentation: PublishCourseEndpoint                 maps HTTP → PublishCourseCommand
     └─ ICommandHandler<PublishCourseCommand> (injected, no mediator)
         └─ Application: PublishCourseCommandHandler
             ├─ ICourseRepository.GetByIdAsync(id)       ← Infrastructure (EF)
             ├─ course.Publish(actor, now)               ← Domain: rules CRS-03, CRS-05; raises CoursePublishedDomainEvent
             └─ ICoursesUnitOfWork.CommitAsync()         ← SaveChanges, ONE transaction:
                 ├─ business rows (rowversion checked)
                 └─ OutboxInterceptor: domain events → CoursesDomainEventMapper → courses.OutboxMessages
 └─ Result → 204 / ProblemDetails
```

The handler calls the unit of work itself (no pipeline decorators), so the whole use case is visible in one method.

### Query (reads only)

```
HTTP GET /courses/mine
 └─ Presentation → IQueryHandler<GetMyCoursesQuery, …> → GetMyCoursesQueryHandler (in Infrastructure)
     └─ CoursesDbContext.Courses.AsNoTracking() … → CourseSummaryDto
```

Queries skip the domain model and repositories (**CQRS**): aggregates exist to protect rules on writes; reads just project data. The query record and DTO are declared in Application; the handler that needs EF lives in Infrastructure.

Handlers are found by assembly scanning: `services.AddHandlersFrom(applicationAssembly, infrastructureAssembly)`.

## 5. Communication between modules

**Only asynchronous integration events.** There are no synchronous cross-module query interfaces. A module that needs another module's data keeps a **local read model**, fed by events (`Domain.md` §3–4).

```
Publisher module                                  Consumer module
────────────────                                  ───────────────
aggregate raises domain event
UnitOfWork.CommitAsync ── ONE transaction ─┐
  business rows                            │
  <schema>.OutboxMessages  ◀── OutboxInterceptor + <X>DomainEventMapper (domain → integration event)
                                           │
OutboxProcessor (background, ~1 s)
  └─ for each subscriber: ──▶ <schema>.InboxMessages (Id = outbox Id → duplicates ignored)
                               InboxProcessor (background, ~1 s)
                                 └─ that module's IIntegrationEventHandler<T> (own DI scope)
                                    success → ProcessedAt; exception → Attempts++, Error (retried)
```

- **No lost events**: saved in the same transaction as the change.
- **No coupled failures**: a consumer failing never fails the publisher's request; it is retried up to `Messaging:MaxAttempts` (default 5).
- **Idempotent**: inbox id = outbox id, and every handler tolerates running twice (`Confirm` is idempotent, invoices are unique per enrollment, messages are unique per enrollment and kind).
- **Fail to retry**: a handler that can't do its job yet (for example the course price hasn't arrived) **throws**; the inbox tries again later.
- **Eventually consistent**: about 1–2 seconds (`Messaging:PollingInterval`).
- Who publishes: Users, Courses, Enrollment, Billing (`AddOutbox`). Who consumes: Enrollment, Billing, Notifications (`AddInbox`). Notifications only consumes.
- Single-instance assumption: processors don't lock rows across API instances.

## 6. Data and build output

- One SQL Server database **`CourseHubDdd`** on `(localdb)\MSSQLLocalDB` (Windows Authentication), separate from the Vertical Slice project's `CourseHub`.
- Each module has its own `DbContext`, its own schema (`users`, `courses`, `enrollment`, `billing`, `notifications`), its own migrations and its own migrations history table.
- In Development the API applies pending migrations at startup (`DevelopmentMigrator`).
- Value objects: single-value ones use `HasConversion` (`CourseTitle` → `nvarchar`, `CourseId` → `uniqueidentifier`); multi-value ones use EF complex properties (`Recipient`, `MessageContent` → columns of `MessageLog`).
- Inner entities are mapped through the aggregate's private list (`CourseSeats._enrollments` → `enrollment.Enrollments`, `Invoice._attempts` → `billing.PaymentAttempts`).
- Local read models (`enrollment.Students`, `billing.CoursePrices`, `notifications.Recipients`, `notifications.CourseTitles`) are written only by that module's integration event handlers.
- Connection string name: `ConnectionStrings:CourseHub` in `appsettings.Development.json`.
- **Build output goes to `out/<short name>/`** (`UseArtifactsOutput`, `ArtifactsPath`, `ArtifactsProjectName` in `Directory.Build.props`), not to each project's `bin/obj`. `CourseHub.Modules.Notifications.IntegrationEvents` builds into `out/obj/Notifications.Events/`; `Directory.Build.targets` also drops the project name from generated files (`GlobalUsings.g.cs`, `AssemblyInfo.cs`, ...). The reason is Windows' 260-character path limit: with the defaults, the native `Microsoft.Data.SqlClient.SNI.dll` failed to load, and Visual Studio could not read `*.GlobalUsings.g.cs` / `*.nuget.g.props`, so its editor reported missing `using System;` everywhere while `dotnet build` still passed. Only MSBuild's own `*.cache` files remain over 260; MSBuild handles long paths.

## 7. Cross-cutting

- **Endpoints**: Minimal APIs only. Each endpoint is an `IEndpoint` class in the module's Presentation project, discovered by assembly scanning; each module maps a route group.
- **Auth**: ASP.NET Core Identity + bearer tokens, owned by the Users module's Infrastructure behind the `IIdentityService` port. Policies `StudentOnly`, `InstructorOnly`. No `MapIdentityApi`.
- **Errors**: domain methods return `Result` / `Result<T>`; Presentation maps errors with `ToProblem()` to the single `ApiProblem` shape (`Conventions.md` → Errors). Framework errors get the same shape through `ProblemDetailsCustomizer`.
- **Time**: always `TimeProvider`, passed into domain methods as a value (`now`), never `DateTime.Now` inside the domain.
- **Background work**: `PaymentTimeoutWorker` (Billing Infrastructure) sends `ExpireOverdueInvoicesCommand` every `Billing:ExpiryCheckInterval`; the rule itself (BIL-04) is in `Invoice.Expire`.
- **API docs**: `/openapi/v1.json` + Scalar at `/scalar` in Development. Each error response lists its possible codes.
- **Ports**: `http://localhost:5288` / `https://localhost:7088` (the Vertical Slice project uses 5277 / 7078, so both can run at once).

## 8. Compared with the Vertical Slice template

| Topic | Vertical Slice project | This project |
|---|---|---|
| Projects per module | 2 (module + Contracts) | 5 (Domain, Application, Infrastructure, Presentation, IntegrationEvents) |
| Boundaries enforced by | Folders + architecture tests | Project references (compiler) + architecture tests |
| A use case's code | One file (request, handler, endpoint) | Four projects (endpoint, command + handler, aggregate, repository) |
| Business rules | Domain classes | Named `IBusinessRule` classes checked by aggregates |
| Data access in writes | `DbContext` in the handler | Repository per aggregate (interface in Domain) + unit of work |
| Data access in reads | `DbContext` in the handler | Query handler in Infrastructure (CQRS) |
| Value objects | Few; primitives (`Guid`, `decimal`) | Many; strongly-typed ids per context, `Money`, `Capacity`, `Email`… |
| Cross-module reads | Sync interfaces (`ICoursesApi`) | Local read models fed by events |
| Modeling up front | Requirements only | Ubiquitous language, subdomains, context map (`Domain.md`) |
