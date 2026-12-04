# Coding conventions

## Language and framework

- .NET 11 (SDK 11.0.100), C# latest, `Nullable` enabled, `ImplicitUsings` enabled, `TreatWarningsAsErrors` on.
- Shared settings live in `Directory.Build.props`; package versions in `Directory.Packages.props` (central package management).
- File-scoped namespaces. Namespace = project + folder path (`CourseHub.Modules.Courses.Domain.Courses`).

## Packages (keep the list short)

- `Microsoft.EntityFrameworkCore.SqlServer` — **Infrastructure projects only**; `Microsoft.EntityFrameworkCore.Design` — Api only (for `dotnet ef`)
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` — Users Infrastructure only
- `Microsoft.AspNetCore.OpenApi` + `Scalar.AspNetCore` — Api only
- Tests: `xunit`, `Shouldly`, `NetArchTest.Rules`
- **No MediatR, no AutoMapper, no Carter, no FluentValidation.** Endpoints inject `ICommandHandler<…>` / `IQueryHandler<…>` directly; there is no dispatcher and no pipeline. Mapping is written by hand.
- Ask the user before adding any other package.

## Naming = ubiquitous language

- Classes, methods and events use the words in `Domain.md` §1. `course.Publish()`, not `course.SetStatus(Published)`; `seats.Enroll(...)`, not `enrollmentService.Add(...)`.
- Commands are imperative verb + noun (`PublishCourseCommand`). Domain events are past tense (`CoursePublishedDomainEvent`). Integration events are past tense with no suffix (`CoursePublished`); their namespace `<X>.IntegrationEvents` says what they are.
- A new business term goes into the glossary before it goes into code.

## Domain layer (DDD building blocks)

### Aggregates and entities

- Aggregate roots derive from `AggregateRoot<TId>`; inner entities from `Entity<TId>`.
- Private setters, a private parameterless constructor for EF, collections exposed as `IReadOnlyCollection<T>` over a private list.
- Creation through a static factory (`Course.Create(...)`) returning `Result<Course>`.
- Every state change is a method named in the ubiquitous language, returning `Result`. No public setters, ever.
- An aggregate references other aggregates **by id only**.
- Inner entities (`StudentEnrollment` inside `CourseSeats`, `PaymentAttempt` inside `Invoice`) are created and changed only through the root.
- Aggregates and entities are `sealed`.

### Value objects

- `sealed record` with a private constructor. Immutable. Records give value equality for free, so there is no `ValueObject` base class.
- Created through `Create(...)` returning `Result<T>`, which validates the value (e.g. `Capacity.Create(0)` fails, CRS-04). A value object that exists is always valid. Optional values use `CreateOptional(...)` returning `Result<T?>`.
- `FromStorage(...)` rebuilds a value already validated when it was saved (used only by EF conversions).
- Strongly-typed ids: `readonly record struct CourseId(Guid Value)` with `New()` using `Guid.CreateVersion7()`. **Each context declares its own id types**, even for the same concept.
- `Money` (`decimal` amount, precision `(18,2)`) lives in `BuildingBlocks.Domain` as a small **shared kernel**. Range rules specific to a context (CRS-07) stay in that context (`CoursePrice`).

### Business rules

- A rule is a class implementing `IBusinessRule` (`IsBroken()`, `Error`), named as a sentence: `CourseMustHavePriceToBePublishedRule`.
- Aggregates check them with `CheckRule(...)`, which returns a failed `Result`. Rules are not exceptions.
- Put the requirement id next to the rule: `// CRS-03`.
- Errors are static fields in `<Aggregate>Errors` with codes `<Module>.<Reason>` (`Courses.PriceRequired`).

### Domain events

- `sealed record XDomainEvent(...) : IDomainEvent`, raised inside an aggregate method with `Raise(...)`.
- Carry ids and values, never aggregate objects.

### Domain services

- Only when a rule needs **more than one aggregate** or does not belong to any one entity (`MessageComposer`). Stateless, in the Domain project, no I/O.

### Repositories

- One interface per **aggregate root** (never per inner entity), in the Domain project, next to its aggregate: `ICourseRepository` with `GetByIdAsync`, `Add`, plus intention-revealing lookups the use cases need (`GetByEnrollmentIdAsync`, `GetOverdueIdsAsync`).
- No `IQueryable`, no generic `IRepository<T>`, no `Update`/`SaveChanges` on repositories: saving is the unit of work's job.

### Time and side effects

- The domain never reads the clock or calls services. Handlers pass `now` (from `TimeProvider`) and gateway results into domain methods.

## Application layer

- One folder per aggregate; its commands (with handlers) in one file and its queries (records + DTOs) in another: `Courses/CourseCommands.cs`, `Courses/CourseQueries.cs`.
- Each module has its own unit of work interface (`ICoursesUnitOfWork : IUnitOfWork`), so a handler can never save another module's DbContext by mistake.
- Command handler shape — always the same four steps:
  1. load the aggregate through its repository (return `NotFound` if missing),
  2. call **one** domain method,
  3. `await unitOfWork.CommitAsync()` — called by the handler itself, so the use case reads top to bottom,
  4. return `Result` (a concurrency conflict comes back as `Concurrency.Conflict`, 409).
- **No business rules in handlers.** An `if` about business state in a handler is a sign the rule belongs in the domain.
- Queries: record + result DTO in Application, handler in Infrastructure (needs EF).
- Ports for the outside world (`IPaymentGateway`, `IMessageSender`) are interfaces in Application; fakes live in Infrastructure.
- Integration event handlers (`IIntegrationEventHandler<T>`) live in `Application/IntegrationEventHandlers/`, translate the event into this context's language (anti-corruption layer) and call the aggregate. They **must be idempotent**, and they **throw** when they can't do their job yet (missing data) or the save fails, so the inbox retries them.
- Input shape validation (required, lengths) is in Presentation (DataAnnotations on request records). Value objects re-check their own invariants anyway.

## Infrastructure layer

- `<X>DbContext` with `HasDefaultSchema("<x>")`, one `IEntityTypeConfiguration<T>` per aggregate, value object conversions configured there; registered with `AddModuleDbContext<T>(config, schema, publishesEvents)`.
- Repositories and the unit of work (`UnitOfWork<TContext>`) implement the Application/Domain interfaces with EF.
- `<X>DomainEventMapper` maps domain events to integration events (the only place where a module "publishes"). Modules never publish directly.
- `<X>Module.Add<X>Module(services, config)` registers everything for the module.

## Presentation layer

- One `IEndpoint` class per endpoint, all in `<X>Endpoints.cs`, plus `Add<X>Presentation` and `Map<X>Module`.
- An endpoint: binds the HTTP request record, builds the command/query (with the current user id from `principal.GetUserId()`), calls the injected handler, maps the `Result`.
- Endpoints return `TypedResults` (`Results<Ok<T>, ProblemHttpResult>`), declare business errors with `.ProducesErrors(...)`, and have an explicit policy or `.AllowAnonymous()`.
- Routes are plural and lowercase. Module groups: `/users`, `/courses`, `/enrollments`, `/billing`, `/notifications`.
- Each module calls `services.AddValidation()` in its Presentation registration so the validation source generator sees its request records.

## Visibility

- Everything in Domain, Application, Infrastructure and Presentation is `internal`, except:
  - the `<X>Module` registration class (Infrastructure) and the `<X>Endpoints` registration class (Presentation),
  - what another project of the **same module** must see — granted with `InternalsVisibleTo` between that module's own projects (set in each `.csproj`), never to another module.
- `IntegrationEvents` projects are `public`.
- Domain projects grant `InternalsVisibleTo` to `CourseHub.UnitTests`. Test classes are public, so a test can't take an internal type as a parameter (use a string and parse it, see `MessageComposerTests`).

## Errors (one shape for every non-2xx response)

Same contract as the Vertical Slice project:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "An account with this email already exists.",
  "instance": "/users/register",
  "code": "Users.EmailTaken",
  "traceId": "00-…",
  "errors": { "password": ["…"] }
}
```

- `errors` only on 400; camelCase request field names as keys.
- Status by `ErrorType`: Validation 400, Unauthorized 401, Forbidden 403, NotFound 404, Conflict 409, Unexpected 500.
- Framework errors: `Validation.Failed`, `Auth.Unauthorized`, `Auth.Forbidden`, `Route.NotFound`, `Server.Unexpected`.
- Never build `ProblemDetails` by hand in an endpoint. Return `result.ToProblem()`.

## Tests

- Names are sentences in snake case, with the rule id: `Publish_requires_a_price() // CRS-03`.
- Every rule in the domain has at least one unit test in `tests/CourseHub.UnitTests/<Module>/`. These tests need no database, no DI and no mocks — if they do, the rule is in the wrong layer.
- Value objects: test creation (valid / invalid) and equality.
- Architecture tests cover the rules in `Architecture.md` §3.
- Rules that span modules (events, eventual consistency) are checked by hand against the running API with `docs/TestPlan.ar.md`. Wait 1–2 seconds after a step that raises an event: delivery is asynchronous.
