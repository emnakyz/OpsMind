# Hybrid search in documents

Status: server side implemented (M5), no screen yet. Decision: [ADR 0010](../adr/0010-hybrid-search.md).

| Aspect | Answer |
|---|---|
| Problem | The knowledge that solves an incident sits in runbooks and logs, written in other words or in another language than the question |
| What it does | Merges PostgreSQL full-text search with a comparison of embeddings (BGE-M3) and returns parts of documents with their place |
| Why AI | A search by words cannot connect a Turkish question with an English document |
| Alternatives | Words only (see the numbers below); a reranking model (deferred); a search server or vector database (another service to run) |
| Cost | No fees. The model is a 1.2 GB download, runs locally and used 0.66 GB of graphics memory. Changing it means embedding all documents again |
| Security risk | Showing text of another tenant; sending text to a remote model without consent; hostile documents that slow the search for others |
| Tests | API tests with a fake model for isolation, limits, failures and merging; `eng/search-eval.mjs` for quality with the real model |

## Measured

2027-01-02, `eng/search-eval.mjs`, through the real API, five synthetic documents, 21 questions. Numbers are questions whose right part came first / among the first three.

| Questions | Words only | Words and meaning |
|---|---|---|
| Same language as the document (13) | 8 / 9 | 10 / 12 |
| Other language (8) | 1 / 1 | 7 / 8 |
| Unrelated questions without a result (6) | 5 | 5 |

A search took 30 ms (median) with the model loaded, 606 ms while the worker embedded another large document, and 8 ms by words only. Ollama unloads the model after five idle minutes. Loading it again took 3 seconds once and more than 10 another time; a search waits 10 seconds, then uses words only and says so, and the next one had the model.

## What the numbers do not show

- The set is small, and the threshold of 0.45 was chosen with the same questions. Expect less on other documents.
- "Bağlantılar neden bitti?" still misses its part ("why did the connections run out?", in very general words).
- Five documents say nothing about ranking among hundreds.

## What can be shown

A Turkish question that finds the right paragraph of an English runbook, on a laptop, without a paid service, with the comparison above to prove the benefit of the model.
