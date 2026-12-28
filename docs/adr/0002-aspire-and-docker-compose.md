# 0002. Responsibilities of .NET Aspire and Docker Compose

- Status: Accepted
- Date: 2026-10-05

## Context

OpsMind needs two things at development time: a productive inner loop for the .NET projects (start, discover each other, observe) and a way to run the supporting infrastructure and containers that works without any IDE and can be reused for demos and deployment-like runs. .NET Aspire and Docker Compose can both start containers, so without a clear split the same services would be defined twice and drift apart.

## Decision

- **.NET Aspire (AppHost)** is used only for local development orchestration of the .NET projects, service discovery between them, and the local observability experience (dashboard, OpenTelemetry wiring).
- **Docker Compose (`deploy/`)** is the portable, IDE-independent definition of the local infrastructure and of container-based runs.
- **One source of truth per concern.** Container definitions of infrastructure services (image, port, volume, environment) live only in Docker Compose. Aspire consumes those services through configuration (connection settings supplied by environment variables or user secrets) and does not redefine them. Application settings shared by both flow only through environment variables.
- If the Aspire step shows that this split cannot be implemented cleanly, the work stops and this ADR is revised instead of duplicating definitions.

## Alternatives considered

1. **Aspire only.** Best inner loop, but it ties the project to Aspire tooling and gives no portable run for people or machines without it.
2. **Docker Compose only.** Portable, but no service discovery for the .NET projects and a weaker local observability experience.

## Consequences

- Positive: each responsibility has one owner, a clone can run the infrastructure with Compose alone, and developers get the Aspire experience on top.
- Negative: two tools to learn and keep compatible; Aspire must be able to point at externally started services.
- Follow-up: the Compose step (0.5) is implemented before the Aspire step (0.6), so Aspire is built against the Compose definitions.

## Not decided here

- The exact set of observability backends run through Compose (for example Seq, Prometheus, Grafana, Tempo) and how they relate to the Aspire dashboard; this is decided in the Compose, Aspire and observability steps.
- Aspire package versions and whether any preview package is needed (checked at the time of installation under the package policy).
