# 0005. Azure deployment target, delivery pipeline and quality analysis

- Status: Accepted
- Date: 2026-10-05

## Context

The portfolio product should be deployable to a real cloud environment, built and tested automatically, and analyzed for code quality. The repository is private. These choices affect cost, security (credentials, third-party access to source code) and the structure of the pipeline.

## Decision

- **Deployment target:** Azure Container Apps. Deployment is a separate milestone after the core product exists; no Azure resource is created before it.
- **CI/CD:** GitHub Actions. The first pipeline (Foundation milestone) builds, runs the tests and enforces the NuGet audit policy; deployment automation comes with the Azure milestone.
- **Quality analysis:** SonarQube Cloud Free, integrated into the GitHub Actions pipeline.
- **Not used:** a self-hosted SonarQube Community Build and any third-party branch plugin.
- **Re-evaluation trigger:** the decision is revisited through a new ADR if the private repository exceeds the Free plan limits or the plan limits become insufficient. The owner noted a limit of about 50,000 lines of code for private projects; the current official plan terms are checked before the integration step.

## Alternatives considered

1. **Azure Kubernetes Service.** Powerful, but a high operational burden for a single developer and a small system.
2. **Azure App Service.** Simple, but a weaker fit for the container-based workers and the Aspire and Docker based workflow.

## Consequences

- Positive: a container-based target that matches the Docker and Aspire workflow, one CI system next to the code, and a quality gate without running extra infrastructure.
- Negative: source code analysis results and metadata are sent to a third-party service (SonarQube Cloud); the Free plan has limits.
- Security: the SonarQube token and any Azure credentials are stored only in GitHub secrets, never in the repository.
- Follow-up: the CI step (0.8) verifies the Free plan terms, creates the project only with the owner's approval, and keeps the build free of suppressed security warnings.

## Not decided here

- Azure region, subscription, resource naming and cost limits.
- The managed services and products used for PostgreSQL, Redis, RabbitMQ and file storage.
- Infrastructure-as-code tool, container registry and how GitHub authenticates to Azure.
- The secret management product for the deployed environment.
- How the two workers are hosted in Azure Container Apps.
