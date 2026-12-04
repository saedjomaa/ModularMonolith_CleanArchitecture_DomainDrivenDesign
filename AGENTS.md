# AGENTS.md

Instructions for AI coding agents working in this repository.

## What this is

**CourseHub** is a course platform backend: a .NET 11 Web API built as a **Modular Monolith**.
Each module is a **Bounded Context** designed with **Domain-Driven Design (DDD)** and split into **Clean Architecture** layers (one project per layer).

It is a learning template. It implements the same business as `../ModularMonolith_VerticalSliceArchitecture`, so the two can be compared side by side. Code should **teach DDD**: prefer the explicit DDD building block over a shortcut, and explain the "why" in docs, not in long code comments.

## Read before coding

1. `docs/Requirements.md` — business rules, each with an ID (CRS-03, ENR-04, ...).
2. `docs/Domain.md` — strategic design: ubiquitous language, subdomains, context map, aggregates, events.
3. `docs/Architecture.md` — layers, projects, dependency rules, events, data.
4. `docs/Conventions.md` — code style, DDD building blocks, packages, API and test rules.
5. `docs/Phases.md` — the build record: what exists, how it was verified, what each part teaches.

## Working rules

- After any change:
  - Run `dotnet build` and `dotnet test`.
  - For a change to events or cross-module behavior, run the relevant part of `docs/TestPlan.ar.md` against the running API.
  - Report to the user: what was done, what was verified, which DDD concepts it touches, and open questions.
- **Business rules live in the Domain layer** (aggregates, value objects, domain services), never in application handlers or endpoints. Reference the rule ID in a comment and in its test.
- **Use the ubiquitous language** from `docs/Domain.md` for every class, method and event name. If a new term is needed, add it to the glossary first.
- **Respect boundaries**:
  - Layers: only the references allowed in `docs/Architecture.md` §3.
  - Modules: talk only through integration events (and the module's `IntegrationEvents` project). No cross-module project references, table access or foreign keys.
- If a requirement is unclear or missing, **ask the user**. Don't guess. Record the decision in `docs/Requirements.md`.
- Don't add NuGet packages beyond those listed in `docs/Conventions.md` without asking.
- Keep these docs up to date when a decision changes.

## Commands

Run all commands from this folder:

```powershell
dotnet tool restore   # installs dotnet-ef (local tool, dotnet-tools.json)
dotnet build
dotnet test
dotnet run --project src/Bootstrapper/CourseHub.Api
dotnet ef migrations add <Name> --project src/Modules/<X>/Infrastructure --startup-project src/Bootstrapper/CourseHub.Api --context <X>DbContext --output-dir Persistence/Migrations
dotnet ef database update --project src/Modules/<X>/Infrastructure --startup-project src/Bootstrapper/CourseHub.Api --context <X>DbContext
```

## Environment

- Windows, PowerShell, .NET SDK 11.0.100.
- SQL Server LocalDB `(localdb)\MSSQLLocalDB` with Windows Authentication. The database is `CourseHubDdd` (separate from the Vertical Slice project's `CourseHub`).
- Build output is in `out/<short name>/` (not `bin/obj`), with short generated file names (`Directory.Build.props` / `.targets`). With longer paths the native SqlClient DLL failed to load and Visual Studio lost the implicit usings.
- **Keep every file path under 260 characters.** This folder's path is already 151 characters. Project folders use the short layer name (`src/Modules/Courses/Domain/`), not the project name; with full names Visual Studio silently refused to open the solution. Check before adding deep folders or long file names.
- The API listens on `http://localhost:5288` (Scalar at `/scalar`).
- The user communicates in Arabic. Reply in Arabic unless asked otherwise. Code, identifiers and these docs are in English.
