# 0004. RAG pipeline and background indexing

- Status: Accepted
- Date: 2026-10-05
- Changed by [0009](0009-document-ingestion.md): ingestion uses PostgreSQL instead of RabbitMQ and an outbox

## Context

OpsMind answers questions from technical documents (PDF, DOCX, Markdown, logs) and must show where an answer comes from. Document processing is slow and bursty, must be repeatable without creating duplicates, and must respect tenant and access boundaries. Answer quality has to be measurable, not assumed.

## Decision

- **RAG pipeline.** Retrieval-augmented generation built from these stages: chunking, embeddings with vector search, reranking, and evaluation. Retrieval is tenant-aware and respects document access rules.
- **Evaluation is part of the pipeline.** Quality is measured with a golden dataset and metrics such as groundedness, citation coverage and Precision@K / Recall@K, and the results gate later changes.
- **Background indexing.** Ingestion and indexing run in the document ingestion worker (ADR 0001). Work is triggered through RabbitMQ messages published reliably (outbox) and consumed idempotently, so reprocessing the same document does not create duplicates.
- Vector storage follows the technology stack already recorded in `CLAUDE.md` (PostgreSQL with pgvector); this ADR does not change it.

## Alternatives considered

1. **Index synchronously inside the upload request.** Simple, but slow requests, timeouts on large files and no retry or backpressure.
2. **A database-polling job instead of a message broker.** Fewer moving parts, but weaker decoupling, no natural retry and delay handling, and a poor fit with the planned event-driven approach.

## Consequences

- Positive: uploads return quickly, indexing scales and restarts independently, quality is visible from the start.
- Negative: asynchronous behavior needs idempotency and outbox tests; one more infrastructure component (RabbitMQ) to run and operate.
- Follow-up: each AI feature is evaluated for value, risk and cost before implementation, and may be recorded as not implemented.

## Not decided here

- The AI provider (OpenAI, Azure OpenAI or a local model), the embedding model and the chat model.
- Chunking strategy and sizes, hybrid search weighting, the reranking method and the exact evaluation thresholds.
- Message and queue topology, retry policy and dead-letter handling.
- Supported file types beyond the first ingestion milestone and the OCR approach.
