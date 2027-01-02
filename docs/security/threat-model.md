# Threat Model

Baseline date: 2026-12-28. Review this document when a milestone adds an entry point, a data store or an external
service, and update the status column in the same pull request that delivers a control.

Much of this document describes the planned design, not protection that exists today; the status column tells which. See [SECURITY.md](../../SECURITY.md) for how to report a vulnerability.

## Controls that exist today

| Control | Where | Limit |
|---|---|---|
| NuGet vulnerability audit | `Directory.Build.props` | Covers direct and transitive NuGet packages with a known advisory. It does not detect a malicious package without one. |
| Secret file patterns | `.gitignore` | Stops common files such as `.env`, `secrets.json` and private keys. It does not detect a secret typed into a tracked file. |
| API host defaults | `src/OpsMind.Api` | Loopback address, host filtering, rate limit, body size limit, security headers, errors without internal details. They do not replace authentication. Requests that Kestrel or host filtering rejects never reach the application, so they carry no security headers and are not rate limited. |
| CI pipeline | `.github/workflows/ci.yml` | Secret scan of the full history with gitleaks, actions pinned to a commit, read-only token. CodeQL analysis runs through GitHub default setup. It finds a secret after it was pushed, not before. |
| Module boundary tests | `tests/OpsMind.ArchitectureTests` | Check dependencies between modules. They do not check authorization or tenant filters. |

## Assets

| Asset | Why it matters |
|---|---|
| Tenant data: incidents, logs, documents | May contain customer data, internal hostnames and credentials pasted by mistake |
| Embeddings and search indexes | Derived from tenant data, so they need the same protection as the source |
| Credentials: model provider, database, broker, storage | Give direct access to data or cause cost |
| Tool permissions and approval records | Decide which side effects can run and who allowed them |
| Audit and application logs | Needed for investigation, and can leak data themselves |
| Source code and build pipeline | A compromise reaches every installation |

## Trust boundaries

1. **Browser to API.** All client input is untrusted, including tenant and record identifiers.
2. **Tenant to tenant.** Tenants share the application and the database. The boundary is enforced in code and queries.
3. **Uploaded content to workers.** Documents and logs are untrusted files and untrusted text.
4. **API and workers to the model provider.** Data leaves the system, and the response is untrusted.
5. **Model to tools.** A model can propose an action. Only application code and a human can authorize it.
6. **Application to infrastructure.** Database, cache, broker and object storage hold data from all tenants.
7. **Third-party code to the build.** Packages, build actions and container images run with our privileges.

## Threats

`ASVS` is the OWASP Application Security Verification Standard 5.0.0 (chapter), `A..:2025` the OWASP Top 10, and
`LLM..:2026` the OWASP Top 10 for LLM Applications.

Status values: **Not started**, **Partial** (some control exists) and **Done** (control and test exist).

| # | Threat | Planned control | OWASP reference | Milestone | Status |
|---|---|---|---|---|---|
| T1 | A user reads or changes another tenant's data by changing an identifier or through a query without a tenant filter | Tenant taken from the session, never from request input. Tenant filter on every query, 404 for records of another tenant, isolation tests with two real accounts (exist). Next: row-level security, because documents and support requests of tenants are in the database now. | ASVS V8; A01:2025 | M1 | Partial |
| T2 | An anonymous caller uses the API, or an attacker takes over an account or session | Session required by default, with a tested list of exceptions. Server-side sessions, `HttpOnly` and `SameSite=Strict` cookie, equal answers for every failed sign-in, lockout and rate limit (exist, tested). The demo mode has no accounts by design. | ASVS V6, V7; A07:2025 | M1 | Done |
| T3 | A malicious upload exhausts resources, escapes its storage path or exploits a parser | Size, type, page, character and decompression limits, content check instead of trusting the extension, storage in the database without paths, parsing in a supervised process with a memory limit, three attempts per file, tenants take turns (exist, tested). Next: screenshots. The worker has the rights of the account that starts it. | ASVS V5; A06:2025, A10:2025 | M4 (screenshots: M16) | Partial |
| T4 | Retrieval returns chunks the user may not read, or a cached answer crosses tenants | Tenant filter inside the search query, before ranking. Deleting a document removes its chunks and embeddings. Limits keep one tenant from slowing the search of others (exist, tested). Next: access rights per document, and cache keys with tenant and access scope. | ASVS V8; LLM09:2026, LLM02:2026 | M5 (rights: M10, cache: M15) | Partial |
| T5 | Text in a log or document instructs the model to leak data or change its answer | Treat retrieved text as data and keep it separate from instructions. Give the model no secrets and no data the user cannot read. The model has no tools, sees only evidence, documents and support requests of the session tenant, and its answer is checked before display. Each proposal and planned step needs words that occur in the given text, a rule sets the priority, and a person decides (exist, tested). Next: a real injection test set. | LLM01:2026, LLM08:2026 | M13 | Partial |
| T6 | A tenant user plants false content that later answers present as fact | Source and uploader recorded per document and shown with every source. Every answer cites its evidence, invalid citations are rejected, and the screen also shows the sources that the answer does not cite (exist, tested). The share of wrong answers is measured with a golden set (ADR 0012). Next: approval of documents. | LLM05:2026, LLM07:2026 | M6, M7, M8 | Partial |
| T7 | Model output runs as script in the browser, or reaches a query, command or URL | Output validated against a schema and the evidence, invisible characters refused, rendered as plain text like all text of documents (exist, tested). Never build SQL or shell commands from it. | ASVS V1, V3; A05:2025; LLM10:2026 | M3 (schema), M7 (rendering), M10 (tools) | Partial |
| T8 | A model triggers a harmful action, or an approval is reused for different arguments | Tool allowlist with narrow permissions. Human approval bound to user, tenant, tool and exact arguments; single use, with expiry. Authorization checked again at execution. Audit record. | ASVS V2, V8; LLM03:2026 | M10 (MCP: M12) | Not started |
| T9 | Secrets or personal data reach logs, traces or the model provider | Structured logs without request bodies, prompts or document text by default. Questions and answers are not logged, a support request can be deleted, a remote model needs explicit consent, and a local one is never asked through a proxy (exist, tested). Support requests are not logged either (by review, no test). Next: redaction before logging and before provider calls, with tests. | ASVS V14, V16; A09:2025; LLM02:2026 | M13 (safe log defaults: M0, step 0.4) | Partial |
| T10 | A user or a loop causes excessive cost or load | Request rate limit per client address, a 1 MB body limit, at most three uses of the model at a time and one plan, which asks it up to twelve times (exist, tested). Token budgets per tenant, limits on agent steps, timeouts. | ASVS V2; LLM06:2026 | M13 | Partial |
| T11 | A vulnerable or malicious dependency, build action or image enters the product | NuGet audit, build actions pinned to a commit and least-privilege workflow tokens (exist). npm lock file, images pinned by digest. | ASVS V15; A03:2025, A08:2025; LLM04:2026 | M0, step 0.8 | Partial |
| T12 | A credential is committed to the repository | Ignore patterns and secret scanning in CI (exist). User Secrets or environment variables in development. Push protection on GitHub (on). | ASVS V13; A02:2025 | M0, step 0.8 | Partial |
| T13 | A module bypasses another module's access checks | Modules depend only on `BuildingBlocks` (tested). Internal types stay `internal` (not tested yet). | ASVS V15; A06:2025 | M0 | Partial |

## Order of work

- **T1 and T2 block any shared deployment.** The demo mode has neither, so it stays on localhost.
- **T5 and T9 should not wait for the whole of M13.** Untrusted documents reach a model in M6, and tools arrive in M10.
  M13 depends only on M3, so its injection tests and redaction can be delivered before M6.
- **T8 is the main limit on damage from T5.** Prompt injection cannot be fully prevented, so approval and permission
  checks must hold even when the model is fully controlled by an attacker.

## Not covered yet

Azure hosting (M20), realtime voice (M18), backup and recovery, and physical or insider attacks on the hosting
provider. Add them when the related milestone starts.

## Sources

- [OWASP ASVS 5.0.0](https://asvs.owasp.org/)
- [OWASP Top 10:2025](https://top10.owasp.org/2025)
- [OWASP Top 10 for LLM Applications 2026](https://genai.owasp.org/top-10-for-llm-applications-2026/)
