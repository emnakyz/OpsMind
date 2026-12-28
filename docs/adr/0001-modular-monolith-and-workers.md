# 0001. Modular monolith and background workers

- Status: Accepted
- Date: 2026-10-05

## Context

OpsMind AI is a multi-tenant platform for IT operations (knowledge answers, incident triage, approvals, evaluation, observability). It is a portfolio product built and operated by one developer. The team size, the need for fast iteration and the cost of operating many services argue against starting with microservices. The product still needs long-running background work (document ingestion and indexing, automation) that must not run inside request handling.

## Decision

- **Modular monolith.** One deployable API host composed of modules. Each module is one project, `OpsMind.Modules.<Name>`. The target modules are Identity, Tenancy, Knowledge, Documents, Retrieval, Incidents, AI Orchestration, Tools, Approvals, Notifications, Audit, Evaluations and Observability. Projects are added when the milestone that needs them starts.
- **Module boundaries.** Types are `internal` by default. A module exposes only public contracts. Modules may depend on `OpsMind.BuildingBlocks` and must not depend on each other's assemblies. This is enforced by the architecture tests in `tests/OpsMind.ArchitectureTests` (reference graph checks and ArchUnitNET inheritance rules, identical in Debug and Release).
- **Two background workers** as separate processes in the same solution, reusing the module assemblies:
  - a **document ingestion worker** (document processing and indexing, see ADR 0004);
  - a **background automation worker** (scheduled and long-running automation work).
- **No microservices** unless a later ADR justifies splitting a specific module out.

## Alternatives considered

1. **Microservices from the start.** Independent scaling and deployment, but a high operational and testing cost for a single developer, and distributed-system problems before any product value exists.
2. **Single process with background services hosted inside the API.** Simpler to run, but ingestion load would compete with request handling and could not be scaled or restarted independently.

## Consequences

- Positive: one codebase and one transaction boundary per module, simple local run, boundaries checked by tests so extraction into a service stays possible.
- Negative: module discipline depends on the architecture tests staying strict; a shared database needs clear table ownership per module.
- Follow-up: the mechanism for cross-module communication (contracts, in-process events) is designed when the first module needs it.

## Not decided here

- How modules communicate (in-process contracts, domain events, or another mechanism).
- Database schema layout per module and migration strategy.
- Hosting layout of the workers in the target environment (see ADR 0005).
