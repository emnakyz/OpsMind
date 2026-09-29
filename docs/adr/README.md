# Architecture Decision Records

This directory holds the Architecture Decision Records (ADRs) for OpsMind AI.
ADRs are written in English.

## Conventions
- File name: `NNNN-short-kebab-title.md` (four-digit sequence, e.g. `0001-modular-monolith.md`).
- One decision per record. Records are immutable once accepted; a change is a new ADR that
  supersedes the old one.
- Status values: `Proposed`, `Accepted`, `Rejected`, `Deprecated`, `Superseded by NNNN`,
  `Not implemented` (for evaluated AI features that were deliberately skipped).

## Template

```markdown
# NNNN. Title

- Status: Proposed | Accepted | ...
- Date: YYYY-MM-DD

## Context
What problem or force requires a decision?

## Decision
What we decided and why.

## Alternatives considered
Realistic options and their trade-offs.

## Consequences
Positive, negative, and follow-up work. Include security, cost and maintenance impact.
```

## Planned early ADRs
- Modular monolith as the initial architecture
- Responsibility split between .NET Aspire (development orchestration and observability)
  and Docker Compose (portable, IDE-independent run and demo/deployment)
- AI provider abstraction via `IChatClient` and `IEmbeddingGenerator`
- Policy for preview packages and for AI features evaluated but not implemented

## Index
_No ADRs recorded yet._
