# Mercato

Online marketplace with multi-vendor order fulfillment — a portfolio / learning project that
walks the path from a well-structured **modular monolith** to **extracted microservices**
(Kafka events, saga, YARP gateway), with an Angular frontend, Docker, Kubernetes, CI/CD and an
Azure deployment.

> Status: **Phase 3 of 15 done** (setup, domain model & database, API core). The V1 path works through
> the API: catalogue, stock, cart with timed stock holds, checkout with a simulated payment, order
> history, shipping per vendor. Authentication is next (Phase 4). See `docs/PLAN.md` §7 for the phase
> table and `docs/DECISIONS.md` for what has been decided and built.

## Stack

| Area | Technology |
|---|---|
| Backend | .NET 10, ASP.NET Core Web API (controllers, API versioning, OpenAPI + Scalar), Worker Service, C# |
| Application | CQRS with MediatR, pipeline behaviours (logging, validation, concurrency retry), FluentValidation, ProblemDetails, Serilog |
| Architecture | Clean Architecture layers × DDD modules (Identity, Catalog, Inventory, Ordering, Payments, Shipping, Notifications) |
| Data | EF Core + SQL Server (monolith), PostgreSQL (Shipping), Redis |
| Messaging | Kafka, outbox pattern, saga in the Worker |
| Frontend | Angular 22, standalone components, signals, Angular Material |
| Auth | ASP.NET Core Identity + JWT → Keycloak (OIDC, PKCE) |
| Ops | Docker Compose → Kubernetes (Helm) → Azure (Container Apps, Bicep); GitHub Actions + Azure Pipelines |

## Repository layout

```
Mercato.slnx, global.json, Directory.Build.props, Directory.Packages.props, .editorconfig
docs/      PLAN.md, DECISIONS.md, REQUIREMENTS-V1.md (build target), REQUIREMENTS.md (final goal),
           ARCHITECTURE.md, LearningProcess.md, Rules/
src/       Mercato.Domain, Mercato.Contracts, Mercato.Application, Mercato.Infrastructure,
           Mercato.Api, Mercato.Worker
web/       mercato-web (Angular)
services/  tests/  tools/  deploy/  .github/   (later phases)
```

Dependency rule: `Domain` and `Contracts` reference nothing; `Application` → Domain, Contracts;
`Infrastructure` → Application; `Api` and `Worker` → Application + Infrastructure. Details in
`docs/ARCHITECTURE.md`.

## Build and run

Prerequisites: .NET 10 SDK (pinned by `global.json`), Node.js 24, Git.

```powershell
# backend
dotnet build Mercato.slnx                      # analyzers on, warnings are errors
docker compose -f deploy/compose/infra.yml up -d   # SQL Server (needs deploy/compose/.env, see .env.example)
dotnet run --project src/Mercato.Api           # https://localhost:7267; Scalar page at /scalar, OpenAPI at /openapi/v1.json (Development)
dotnet run --project src/Mercato.Worker        # logs a heartbeat every 10 s

# frontend
cd web/mercato-web
npm install
npm start                                      # http://localhost:4200
```

## Documents

- `docs/PLAN.md` — goal, working mode, domain, architecture, stack, phases.
- `docs/REQUIREMENTS-V1.md` — what is being built first; `docs/REQUIREMENTS.md` — the final goal.
- `docs/ARCHITECTURE.md` — deployables, projects, modules, request/event flow, data ownership.
- `docs/DECISIONS.md` — architecture decision records (ADR-001…034) and the per-phase log.
- `docs/DBArchitecture.md` — the database schema.
- `docs/LearningProcess.md`, `docs/SQLLearning.md`, `docs/AuthLearning.md` — explanations and interview notes written along the way.
- `docs/Rules/` — engineering rules (general, Angular).
- `docs/LearningProcess.md` — notes on the reasoning behind the design, for re-reading.

## Author

`paultarce18` — personal project, not affiliated with any employer.
