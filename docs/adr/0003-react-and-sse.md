# 0003. React web client and SSE streaming for AI answers

- Status: Accepted
- Date: 2026-10-05

## Context

The product needs a web client for chat, document management, incidents and approvals, and AI answers should appear incrementally while they are generated. The client technology and the streaming channel are independent choices that other work depends on (API design, authentication flow, end-to-end tests).

## Decision

- **Web client:** React with TypeScript, in `web/`. A basic shell (routing and API connection) is built early, right after the first working API, and richer screens follow in later UI milestones (see `docs/progress/roadmap.md`).
- **AI answer streaming:** Server-Sent Events (SSE) from the ASP.NET Core API to the browser.
- **WebSocket and SignalR are not selected** for now. They are reconsidered only if a concrete requirement needs a bidirectional channel (for example realtime voice).

## Alternatives considered

1. **SignalR.** Rich, .NET-native and bidirectional, but it adds a hub abstraction and a client library for what is, for chat answers, one-way server-to-client streaming.
2. **WebSocket.** Bidirectional and flexible, but more code for connection handling and no advantage for one-way text streaming.

## Consequences

- Positive: streaming over plain HTTP with simple client code, easy to test end to end.
- Negative: one-way only; the browser cannot send data on the same stream, and proxies and timeouts must be checked in the target environment.
- Follow-up: the streaming behavior behind the Azure ingress is verified during the deployment milestone.

## Not decided here

- Build tool, UI component library, state management and routing library for the web client.
- The SSE event schema (for example token, citation, done and error events) and reconnection behavior; designed with the first streaming endpoint.
- Authentication flow details between client and API.
- Realtime voice transport; it is a separate decision when that feature is evaluated.
