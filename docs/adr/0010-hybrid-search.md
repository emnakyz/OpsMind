# 0010. Hybrid search in the Documents module

- Status: Accepted
- Date: 2027-01-01

## Context

Milestone M5 makes the text of uploaded documents searchable, in Turkish and English and across both (ADR 0006), as the base for cited answers (M6). A first measurement with BGE-M3 on 18 parts of five synthetic documents compared search by meaning with search by shared words:

| Questions | Right part first / in the first three, by meaning | By words |
|---|---|---|
| Same language as the document (13) | 8 / 10 | 7 / 8 |
| Other language (8) | 6 / 8 | 0 / 0 |

Most misses of the search by meaning went to parts that held only a title. The best score of unrelated questions was 0.43, the lowest of related ones 0.51.

## Decision

- **Two searches, one list.** PostgreSQL full-text search finds exact words, names and error codes; pgvector finds meaning and works across languages. Their rankings are merged by reciprocal rank fusion, which needs no tuning of weights.
- **Search belongs to the Documents module.** It reads the same tables, and deleting a document removes everything that can be found in one transaction. A separate Retrieval module starts when something other than documents becomes searchable.
- **Chunks follow the sections** of ADR 0009, so every hit has a place to cite. Long sections are split at paragraphs or lines into parts of at most 1,200 characters. Sections without text below their heading are not indexed. The embedded text starts with the document name and the heading, because a part rarely repeats its topic.
- **Each document is indexed in its own language.** Full-text search uses the Turkish or English configuration by detected language, the simple one when it is unknown, and a query runs against all of them.
- **Embeddings are a second step of the worker.** A document is readable and found by words as soon as its text is stored. The worker then embeds parts that have no embedding of the configured model. Without a model this step waits; after a change of the model it runs again.
- **Search works without a model** and says so. The answer states whether meaning was searched.
- **A threshold of 0.45** keeps unrelated parts out of the search by meaning. Scores are not shown, because they mean nothing to a reader.
- **Exact comparison, no vector index yet.** With a tenant filter an approximate index can miss results, and a tenant has at most 500 documents.
- **BGE-M3** (MIT, 1,024 dimensions) is the local default, through `IEmbeddingGenerator` and the same OpenAI-compatible protocol, consent rule and proxy rule as ADR 0008.

## Alternatives considered

1. **Search by meaning only.** Misses identifiers such as `E1042`, and nothing works while the model is off.
2. **A reranking model.** Would improve the order, but needs another model in scarce memory. Reconsider it when the golden questions show the need.

## Consequences

- Positive: no new service; results always have a citable place; the access filter and the search run in one query.
- Negative: the exact comparison becomes slow for very large tenants; changing the model means embedding everything again.
- Security: every query filters by tenant before ranking. Found text is untrusted (ADR 0008, 0009). Queries are not logged.

## Not decided here

- How answers use the found parts (M6). Access rights below the tenant.
