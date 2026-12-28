# 0007. Accounts, sessions and tenant isolation

- Status: Accepted
- Date: 2026-12-28

## Context

Milestone M1 needs users who sign in and see only the data of their own tenant. The web client and the API share one origin (ADR 0003). The project has no budget for an external identity provider or a mail service, and the public demo must keep working without a database or an account.

## Decision

- **ASP.NET Core Identity with PostgreSQL** stores accounts, password hashes and lockout state. Password handling is not written by hand.
- **Cookie session, no tokens in the browser.** Each session is also a row in the database that every request checks, so signing out, deleting an account or deactivating a tenant takes effect at once. The cookie is `HttpOnly`, `SameSite=Strict`, and `Secure` on every connection except loopback development. State-changing requests accept JSON only, which together with `SameSite` protects against cross-site request forgery.
- **The tenant comes from the session.** Each account belongs to exactly one tenant. The host turns the tenant claim into a `TenantId` and passes it to the modules. No endpoint reads a tenant from a path, query, header or body.
- **Deny by default.** Every API endpoint requires a session. Health checks, the API description, sign-in and the static client are explicit exceptions, and a test lists them.
- **One answer for every failed sign-in.** Unknown account, wrong password, locked account and inactive tenant give the same status and text. Attempts are limited per account by lockout and per address by a strict rate limit. The lockout blocks new sign-ins only. It does not end existing sessions, because otherwise anyone who knows an e-mail address could sign that person out.
- **Two modes, decided at startup.** With a connection string the API requires accounts. Without one it runs the demo as in v0.1.0: one fixed synthetic tenant, no accounts, no database. The active mode is visible in the interface and in the startup log. A present but unusable setting stops startup and never falls back to the demo. A misspelled name cannot be recognized and gives the demo.
- **Modules own their tables.** Identity uses the schema `identity`, Tenancy the schema `tenancy`, each with its own `DbContext` and migrations. There is no foreign key between them; the host asks Tenancy whether a tenant is active. Migrations run through an explicit command, not at startup.
- **No open registration.** An operator creates tenants and accounts from the command line; the password is read from standard input and never from an argument.

## Alternatives considered

1. **JWT access and refresh tokens.** Needed when other clients or origins call the API. For one browser client on the same origin they add storage and revocation problems without a benefit.
2. **An external provider such as Keycloak or Entra ID.** Strong features and single sign-on, but one more service to run or an account to depend on. The host can add OpenID Connect later without changing the modules.
3. **PostgreSQL row-level security from the start.** A valuable second barrier. It is added when tenant data moves into the database, because today no tenant-owned business table exists.

## Consequences

- Positive: no secrets in browser storage, sessions can be ended on the server at once, and the demo stays free of setup.
- Negative: every request with a session costs two small lookups; an attacker can still delay new sign-ins of a known account by locking it; two modes must both be tested; a single tenant per account excludes consultants who work for several tenants.
- All tabs of a browser share one session. A sign-in or sign-out in one tab reloads the others, so that no tab shows one account's data under another name.
- Security: the data protection keys that encrypt the cookie must be kept outside the repository and shared between instances.

## Not decided here

- Password reset and invitations by mail, multi-factor authentication, single sign-on.
- Roles beyond a plain member; they arrive with the first action that needs one (approvals, M10).
