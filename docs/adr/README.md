# Architecture Decision Records

This directory holds the Architecture Decision Records (ADRs) for OpsMind AI.
ADRs are written in English.

## Conventions
- File name: `NNNN-short-kebab-title.md` (four-digit sequence, e.g. `0001-modular-monolith-and-workers.md`).
- One decision per record. Records are immutable once accepted; a change is a new ADR that
  supersedes the old one.
- Status values: `Proposed`, `Accepted`, `Rejected`, `Deprecated`, `Superseded by NNNN`,
  `Not implemented` (for evaluated AI features that were deliberately skipped).
- A record states what is decided and, in a "Not decided here" section, what is deliberately left
  open, so that unchosen providers and details are never presented as decisions.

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

## Not decided here
Related choices that are intentionally left open, and where they will be decided.
```

## Index

| ADR | Title | Status |
|---|---|---|
| [0001](0001-modular-monolith-and-workers.md) | Modular monolith and background workers | Accepted |
| [0002](0002-aspire-and-docker-compose.md) | Responsibilities of .NET Aspire and Docker Compose | Accepted |
| [0003](0003-react-and-sse.md) | React web client and SSE streaming for AI answers | Accepted |
| [0004](0004-rag-and-background-indexing.md) | RAG pipeline and background indexing | Accepted |
| [0005](0005-azure-deployment-and-delivery-quality.md) | Azure deployment target, delivery pipeline and quality analysis | Accepted |
| [0006](0006-languages.md) | Turkish by default, English in full, further languages by adding files | Accepted |
| [0007](0007-identity-and-tenancy.md) | Accounts, sessions and tenant isolation | Accepted |
| [0008](0008-explanations-by-a-language-model.md) | A language model explains, the rules decide | Accepted |
| [0009](0009-document-ingestion.md) | Document ingestion without a message broker or object storage | Accepted |
| [0010](0010-hybrid-search.md) | Hybrid search in the Documents module | Accepted |
| [0011](0011-answers-from-documents.md) | Answers from documents cite what they say | Accepted |
| [0012](0012-recorded-evaluations.md) | Answers are recorded locally and scored in CI | Accepted |
| [0013](0013-support-requests.md) | The model sorts support requests, rules set the priority, people decide | Proposed |

## Planned later ADRs
- Cross-module communication mechanism (decided when the first module needs it)
- Managed Azure services for data, messaging and storage (decided in the Azure deployment milestone)
- Policy for preview packages and for AI features evaluated but not implemented, as cases arise
