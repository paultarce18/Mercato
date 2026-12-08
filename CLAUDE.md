# CLAUDE.md

This file provides guidance to Claude (Claude Code, Claude Desktop, Claude app sessions linked to this folder) when working in this repository.

## Read at every session start — mandatory

Before doing anything else in a session, read all, in this order:

1. `docs/Rules/*.md` — every rule file (`GeneralRules.md`, `AngularRules.md`); they override default behaviour.
2. `docs/PLAN.md` — the plan, architecture, stack and current phase status.
3. `docs/DECISIONS.md` — what has been decided and built so far (ADRs + phase log).
4. `docs/REQUIREMENTS-V1.md` — what is being built now; `docs/REQUIREMENTS.md` is the final goal; `docs/ARCHITECTURE.md` — how it is structured (projects, modules, dependency rule, flows).

Do not start phase work, generate code, or answer design questions from chat memory alone; the repo docs are the source of truth (GR-04).

## Rules

- `docs/Rules/GeneralRules.md` — cross-cutting rules: verify every file write by reading it back (GR-01), no installs or system changes without explicit permission (GR-10/11), never commit or push unless asked in the current turn (GR-20), Conventional Commits and branch naming (GR-22), English for everything repo-bound, no secrets and no employer code in the repo (GR-30/31), C# standards, exceptions, logging, KISS/SOLID, testing, safe renames.
- `docs/Rules/AngularRules.md` — Angular coding standard for `web/mercato-web` (Angular's own best-practices guidance plus Mercato additions).
- Further rule files (architecture, naming, module boundaries) will be added to `docs/Rules/` as phases land; the mandate above applies to all of them.

## Project status

Mercato is an online marketplace with multi-vendor order fulfillment, built as a portfolio/learning project. **Phases 1 (setup & solution structure), 2 (domain model & database) and 3 (API core) are done; Phase 4 (Auth v1: Identity + JWT) is next.** The V1 path runs end to end through the API: vendors, categories and products, stock, cart with timed stock holds, checkout with a simulated payment, order history, and a vendor shipping its part of an order. There is no authentication yet: until Phase 4 the caller is named in the request (`vendorId` in the body of `POST /products`, `customerId` / `vendorId` in the URLs of cart, order and vendor-order endpoints; ADR-030, ADR-032). SQL Server runs in Docker (`deploy/compose/infra.yml`). Test projects were deferred to Phase 11, so every change is verified by the user's build and by hand (Postman, the Scalar page, SSMS). A session linked to the user's computer through Claude Desktop cannot delete files there; the user deletes them.

## Build, test, run

Requires the .NET 10 SDK (pinned by `global.json`; run commands from the repo root so the pin applies) and Node.js 24 for the frontend.

```powershell
dotnet build Mercato.slnx                 # whole solution; analyzers on, warnings are errors
dotnet format Mercato.slnx --verify-no-changes   # .editorconfig compliance (run before committing)
dotnet test Mercato.slnx                  # once tests/ exists (Phase 11)
dotnet run --project src/Mercato.Api      # API: https://localhost:7267 (http: 5296); in Development: Scalar page at /scalar, OpenAPI at /openapi/v1.json
dotnet run --project src/Mercato.Worker   # Worker: logs a heartbeat every 10 s
```

```powershell
cd web/mercato-web
npm install                               # once per clone
npm run build                             # production build to dist/
npm start                                 # dev server on http://localhost:4200
npm test                                  # Vitest
npx prettier --check .                    # formatting
```

In Visual Studio 2026: open `Mercato.slnx`, Build → Rebuild Solution (expect 0 warnings). F5 on `Mercato.Api` opens the Scalar page; the log (Serilog, with the correlation id and, in Development, the SQL) is in the console window. The SQL Server container must be running. Start both `Mercato.Api` and `Mercato.Worker` via "Multiple startup projects" when both are needed. The Angular app is not part of the solution; use a terminal or VS Code for it.

## Solution layout

```
Mercato.slnx, global.json, Directory.Build.props (shared settings), Directory.Packages.props (all NuGet versions)
src/   Mercato.Domain, Mercato.Contracts            → reference nothing
       Mercato.Application                          → Domain, Contracts
       Mercato.Infrastructure                       → Application
       Mercato.Api (Web API), Mercato.Worker (Worker Service) → Application, Infrastructure
web/mercato-web   Angular 22 (standalone, signals, SCSS, Vitest); own package.json, .gitignore, .editorconfig, .prettierrc
tests/ (Phase 11)   services/, tools/, deploy/ (later phases)
```

Dependency rule and module layout: `docs/ARCHITECTURE.md` §4–5 (TR-01…TR-15). Project files carry no versions and no framework settings — those live in the two `Directory.*.props` files at the root; a `.csproj` only states what differs (package references, project references, `UserSecretsId`).

## Code conventions in force

`.editorconfig` encodes GeneralRules §6 and is enforced in the build (`EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`): file-scoped namespaces, explicit types unless the type is evident (`var` only for `new`, casts, literals), braces always, private fields `camelCase` without underscore, `Async` suffix, `I`-prefixed interfaces, `ConfigureAwait(false)` on every await (the analyzer checks the Api project too), PascalCase log placeholders, no primary constructors. `IDE0058`, `CA1848` and `CA1873` are off with a justification. When a template or generated file trips a rule, fix the code to the rule; do not suppress without a justification comment (GeneralRules §13).

Learned from build errors in Phase 3, easy to get wrong:

- **Interface members carry `public`** (`dotnet_style_require_accessibility_modifiers = always`): `public Task<Cart?> GetAsync(...)` inside an interface.
- **`System` usings come first**, then the rest alphabetically; unused usings fail the build (IDE0005).
- **FluentValidation validators are `public sealed`**: the assembly scan skips internal ones and validation is then silently not run.
- **Line endings:** the repo stores LF, but files created in Visual Studio can be CRLF in the working copy (`Mercato.Application/DependencyInjection.cs` is). Check before editing with a line-based tool and keep the file's own endings.
- **Log identifiers, never payloads** (GeneralRules §8): `{ProductId}`, not the product's name; addresses and e-mails never.

## Application layer conventions (Phase 3)

Details and the folder tree: `docs/ARCHITECTURE.md` §5.3. In short:

- **One use case = one folder** under `Mercato.Application/<Module>/<Area>/<UseCase>/` with the MediatR message (`...Command` / `...Query`), its `...Handler`, a `...Validator` when input needs checking, and DTOs for reads. Handlers, validators and behaviours are found by assembly scanning; ports are registered by hand in the two `DependencyInjection.cs` files.
- **Writes:** handler → repository (tracked aggregate) → domain method → the handler itself calls `IUnitOfWork.SaveChangesAsync` as its last step (ADR-029). Repositories never save. Not found → `NotFoundException` (404).
- **Reads:** handler → query port (`I<X>Queries`) → DTO. Lists are EF projections; the cart and the order detail load the aggregate with `AsNoTracking` because they need its calculated values (ADR-028).
- **Validation layers:** shape of the input and existence/uniqueness checks (`MustAsync` against query ports) in the validator → 400; rules that depend on current state in the domain → 409; uniqueness and "last unit" guaranteed by the database (unique indexes, `rowversion`), translated in `MercatoDbContext.SaveChangesAsync` and retried by `ConcurrencyRetryBehaviour` (ADR-033).
- **Across modules** only through a port owned by the calling module, exchanging plain values (`IProductLookup`, `IProductCatalog`, `IStockReservation`, `IPaymentService`, `IShippingService`); never another module's domain type (TR-12, ADR-031).
- **Api:** one controller per resource with `[ApiVersion("1.0")]` and the route `api/v{version:apiVersion}/...`; an action only builds the message, sends it and maps the result (201 + `Location` built by hand, 204 for updates, 200 for reads). Request bodies are records next to the controllers. Errors are never caught in controllers or handlers; `GlobalExceptionHandler` maps them to ProblemDetails.
- **Time** comes from the injected `TimeProvider`; never `DateTime.UtcNow`.

## Key documents

- `docs/PLAN.md` — project plan: goal, working mode, source control & identity, domain, architecture, tech stack, repository layout, phase table with status, out of scope, open questions.
- `docs/DECISIONS.md` — source of truth for what was decided and built. ADR table (`ADR-NNN`) and a per-phase log (Status / Built / Decisions / Known issues / TODO / Next).
- `docs/REQUIREMENTS-V1.md` — the version being built: every module, minimal use cases, three roles, growth path in §8.
- `docs/REQUIREMENTS.md` — the final functional goal (all roles, returns, reviews, payouts…).
- `docs/ARCHITECTURE.md` — technical requirements: deployables, projects and dependency rule, modules, request/event flow, data ownership, cross-cutting concerns, environments, evolution path, V1 footprint.
- `docs/LearningProcess.md` — explanations captured during the phases (sections 1–24: layers and modules, EF Core, dependency injection, async, the request pipeline, building use cases, the cart, checkout), each with interview points; append a section per topic when the user asks to save an explanation.
- `docs/SQLLearning.md` — SQL syntax and database concepts with examples on Mercato's tables; the database topics of `LearningProcess.md` are collected there. Add SQL-related explanations to it.
- `docs/AuthLearning.md` — authentication, authorisation, JWT, Identity and API security explained on Mercato's code; the security topics of `LearningProcess.md` (section 22 onwards) are collected and extended there, with a roadmap per Phase 4 step. Add security-related explanations to it.
- `docs/DBArchitecture.md` — the relational schema: schemas, tables, relationships, constraints.
- `docs/Rules/` — rule files (see above).

## Working conventions

- The user does setup steps (creating projects in Visual Studio, references, connection strings, Docker config) by hand with step-by-step guidance; explain the concept before the step. Bulk code generation only when the user asks for it. In Phase 3 the rhythm became: Claude describes the next slice (what, why, the files, interview points), the user says "write", Claude writes the files with explaining comments in all code, lists every file, gives the manual checks and a commit message; the user builds, tests and commits. Decisions that need approval are presented with options, a recommendation and the trade-off, and recorded as an ADR.
- The user is learning and preparing for interviews: explain concepts with a concrete example from this code base, state trade-offs honestly, and add interview points to learning notes.
- Tooling generators (`ng new`, `ng add`, templates) may drop AI config files (`CLAUDE.md`, `AGENTS.md`, `.mcp.json`) into sub-folders. Do not keep them there: fold useful content into `docs/Rules/` and delete the files, so the repo has one `CLAUDE.md` (this one) and no silently registered MCP servers (GR-10).
- Claude may write config and bulk files directly into the repo when asked; every write is read back from disk before it is reported (GR-01). Claude's session may have no .NET SDK: then nothing Claude writes is compiled before the user builds it, which must be said plainly each time, and the user's build errors are the feedback.
- At the end of every phase, append a phase-log entry to `docs/DECISIONS.md` (copy the existing block template) and update the phase's Status column in `docs/PLAN.md` §7. The same entry is also pasted into the Claude project knowledge, so keep it self-contained.
- Record significant architectural choices as a new ADR row in `docs/DECISIONS.md`, including the alternatives considered.
- Work proceeds phase by phase in the order listed in `docs/PLAN.md` §7; avoid pulling in later-phase concerns (e.g. Keycloak, messaging, Kubernetes) before their phase.
- Git: repo `github.com/paultarce18/Mercato`, owner and commit author `paultarce18` with personal e-mail; never commit automatically (GR-20); Conventional Commits (GR-22).

## Intended architecture (from PLAN.md / ARCHITECTURE.md)

- Modular monolith core (Identity, Catalog, Ordering, Inventory; one SQL Server DB) with capabilities later extracted into microservices (Payments → SQL Server, Shipping → PostgreSQL, Notifications → Redis) behind a YARP gateway, communicating via Kafka events and a saga in the Worker (Phase 8–9). `Mercato.Contracts` holds versioned events/DTOs and is the only cross-service reference.
- Auth evolves in two steps: Identity + JWT first (Phase 4), then Keycloak / OIDC (Phase 7).
- Angular frontend (Phase 5); Docker (6) → Kubernetes (13) → Azure (14). CI/CD: GitHub Actions primary, Azure DevOps secondary (12).
