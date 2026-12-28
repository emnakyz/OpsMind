# Security Policy

OpsMind is in early development. **It has no authentication yet. Run it only on your own machine, with synthetic
data, and never expose it to a network.**

## Supported versions

There is no release yet. Security fixes go to the latest commit on `main` only. This section will list supported
versions once v0.1.0 is published.

## Reporting a vulnerability

Please do not open a public issue, pull request or discussion for a vulnerability.

Report it through GitHub private vulnerability reporting:

1. Open the repository's [Security advisories](https://github.com/emnakyz/OpsMind/security/advisories) page.
2. Choose **Report a vulnerability**.

If that button is missing, open an issue that asks for a private contact channel and contains no details about
the vulnerability.

A useful report includes:

- the affected commit and component
- steps to reproduce, or a minimal proof of concept
- the impact you expect, for example reading another tenant's data

Use synthetic data only. Do not include real credentials, personal data or company logs.

The project has a single maintainer and offers no guaranteed response time and no bug bounty. Please allow time
for a fix before you publish details.

## Scope

In scope:

- code, build configuration and scripts in this repository
- a dependency vulnerability that OpsMind makes exploitable

Out of scope:

- vulnerabilities in third-party packages or services that do not affect OpsMind; report those upstream
- the missing controls listed below, which are already known
- testing against systems, accounts or data that you do not own

## Not implemented yet

| Area | Current state | Planned |
|---|---|---|
| Authentication and authorization | None | M1 |
| Tenant isolation | Queries filter by tenant and tests cover it, but the tenant is a fixed demo value, not an authenticated identity | M1 |
| Document upload validation | No upload feature | M4 |
| Access control on retrieved documents | No retrieval feature | M5 |
| Human approval for tool calls | No tool feature | M10 |
| Prompt injection defenses, secret and personal data redaction, token budgets | None. A basic request rate limit per client address exists | M13 |

What exists today: a NuGet vulnerability audit that fails the restore, a secret scan of the full history in CI,
ignore rules for common secret files, architecture tests for module boundaries, and API defaults such as loopback
binding, host filtering and size limits.

The [threat model](docs/security/threat-model.md) describes the planned controls. The milestones are defined in the
[roadmap](docs/progress/roadmap.md) (in Turkish).
