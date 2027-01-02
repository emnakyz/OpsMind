# Security Policy

OpsMind is in early development. **The demo mode has no sign-in. Run it only on your own machine and never expose it to
a network.** Accounts mode has been reviewed and tested by the project itself only. Use synthetic data in both.

## Supported versions

| Version | Security fixes |
|---|---|
| Latest 0.x release | Yes, in a new release |
| Older releases | No |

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
| Password reset, multi-factor authentication, single sign-on | None. An operator creates accounts | Not scheduled |
| Roles | Every account of a tenant has the same rights | M10 |
| Second barrier for tenant isolation in the database (row-level security) | Isolation is enforced in code and covered by tests | Before any shared deployment |
| Encryption of the session key files at rest | None. Protect the directory in `DataProtection:KeysDirectory` | Deployment |
| Malware scan of uploaded documents | None. Type, size and content limits apply, files are parsed in a separate process with a memory limit, and the API never returns an uploaded file | Not scheduled |
| Access rights below the tenant | Every account of a tenant can search and read all documents of the tenant | M10 |
| Human approval for tool calls | No tool feature | M10 |
| Secret and personal data redaction | None. Do not upload real secrets, and think before you set `Ai:AllowRemote` | M13 |
| Test set for prompt injection, token budgets per tenant | Document text is marked as data, the model has no tools, and answers are checked before they are shown. This limits an injection, it does not prevent one | M13 |

What exists today: server-side sessions with lockout and rate limits, a tenant filter in every query with isolation tests,
parsing of uploads in a separate process with limits, a NuGet vulnerability audit that fails the restore, a secret scan of the full history in CI,
ignore rules for common secret files, architecture tests for module boundaries, and API defaults such as loopback
binding, host filtering and size limits.

The [threat model](docs/security/threat-model.md) describes the planned controls. The milestones are defined in the
[roadmap](docs/progress/roadmap.md) (in Turkish).
