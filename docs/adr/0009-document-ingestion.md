# 0009. Document ingestion without a message broker or object storage

- Status: Accepted
- Date: 2026-12-29
- Changes parts of [0004](0004-rag-and-background-indexing.md): PostgreSQL replaces RabbitMQ and the outbox for ingestion

## Context

Milestone M4 lets a tenant upload PDF, DOCX, Markdown, text and log files, and turns them into text that search (M5) and cited answers (M6) can use. Uploaded files are untrusted: a parser can be made to use all memory, to loop or to crash its process. ADR 0004 planned RabbitMQ with an outbox and object storage. The first installations run on one machine with little free memory, and both would be additional services to run, secure and back up.

## Decision

- **PostgreSQL is the queue and the store.** An upload writes the document, its bytes and its pending state in one transaction. A worker claims the next document with `FOR UPDATE SKIP LOCKED`. Without a second system there is nothing to keep in step, so no outbox is needed.
- **A separate worker process parses.** It is the same program, started with the command `process-documents` (ADR 0001 planned the process). A crash or an exhausted memory never affects the API. The attempt is counted before parsing starts, so a file that kills the worker is given up after three attempts instead of being retried forever. The command supervises itself: a small parent process starts the worker with a memory limit of 768 MB and replaces it when it ends.
- **Tenants take turns.** The tenant whose last turn is longest ago goes first, so a large upload of one never holds up the others for more than one document.
- **The same file is stored once per tenant,** recognized by its SHA-256 hash. Uploading it again returns the existing document. Processing a document again replaces its text and never adds to it.
- **The content decides the type,** not only the file name: the signature of the file must match one of the supported types, and text must be valid UTF-8.
- **Limits:** 20 MB per file, 2,000 pages, 50 MB of unpacked DOCX text, 5 million characters and 10,000 sections of extracted text, two minutes per document, 500 documents and 1 GB per tenant, two uploads at a time per tenant and six in total.
- **The result is sections** with a place a reader can find again: a page, a heading or a line range. Citations in M6 point to them.
- **The language is detected** (Turkish or English) and stored, as ADR 0006 requires.
- **Uploads are raw bodies,** not HTML forms: a cross-site form cannot send `application/octet-stream`, so the protection of ADR 0007 also covers them.
- **Only with accounts.** The demo without a database has no documents.
- PDF text comes from **PdfPig** (Apache-2.0, managed code). DOCX is read with the XML and ZIP support of .NET. Scanned pages without text are reported as such; OCR is M16.

## Alternatives considered

1. **RabbitMQ and MinIO as planned.** Right when several services consume the events or files become large. Until then they cost memory and operations. The worker's claim and the storage sit behind the Documents module, so the change stays local.
2. **Parsing inside the API.** Simpler to start, but one hostile file could stop the service for everybody.

## Consequences

- Positive: one service to run and back up; upload, queue and deletion are transactional.
- Negative: files make the database larger; the worker polls, so processing starts up to two seconds late; a second process must be started.
- Security: extracted text is untrusted data for search and for the language model, exactly like log lines (ADR 0008).

## Not decided here

- Chunk size, embeddings and ranking (M5). Access rights below the tenant, for example per team.
