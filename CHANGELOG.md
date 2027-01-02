# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project will follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html) from its first release, v0.1.0.

## [Unreleased]

### Added

- Support requests in the API: people write, sort and delete them. With a language model OpsMind proposes a category, who is affected
  and whether they can work, each with the words of the request it rests on. A fixed table gives the priority, and a person decides.
- Experimental: a plan for a request from the documents of the tenant. Every step is checked again on its own, and steps that change a system
  are marked. Nothing is carried out ([ADR 0013](docs/adr/0013-support-requests.md)). Screens follow later.
- A golden set of synthetic documents and questions. CI scores recorded answers of the local models against it and warns
  below a target or when the recording is out of date ([ADR 0012](docs/adr/0012-recorded-evaluations.md)).

### Fixed

- List marks that some PDF files draw after all other text no longer pile up at the end of a page. Upload such a file
  again to see the difference.

## [0.2.0] - 2027-01-02

OpsMind gets accounts and documents: upload runbooks and logs, search in them in Turkish and English, and ask questions
whose answers name their sources. Language models are optional and run on your own computer. The demo without a database
works as before.

This is still early software. It has no roles, so every account of a tenant can read and delete all its documents, and it
does not scan uploads for malware. Answers come from a small language model and can be wrong; compare them with their
sources. See [SECURITY.md](SECURITY.md) before you expose it to a network.

### Added

- Screens to upload documents, search in them and ask questions, in Turkish and English. Every source shows who uploaded
  the document and when, also the sources that an answer does not cite.
- Answers from documents through the API. Every sentence names its source, and an answer that fails the checks is not shown.
- Search in documents through the API, by words and, with an optional local embedding model, by meaning across Turkish and
  English. Run `migrate` after updating.
- Document upload through the API for PDF, DOCX, Markdown, text and log files, and the command `process-documents` that
  turns them into text.
- Questions about a moment of an incident, answered by an optional local language model. Every answer is checked against
  the evidence before it is shown.
- Accounts mode with PostgreSQL: sign-in, server-side sessions, lockout, and isolation of every tenant's incidents.
  The demo without a database is unchanged.
- Operator commands `migrate`, `create-tenant` and `create-user`.
- PostgreSQL 18 with pgvector for local development in `deploy/compose.yml`.

### Fixed

- The address keeps the last moment when the language changes right after moving on the timeline.

## [0.1.0] - 2026-12-28

The first usable demo: replay a synthetic incident and see what could be known at each moment. It has no
authentication and calls no language model. Run it on your own machine only.

### Added

- .NET 10 solution with the `BuildingBlocks`, `Identity` and `Tenancy` projects. They contain no features yet.
- Architecture tests that enforce module boundaries in Debug and Release builds.
- Build policy: pinned SDK, central package versions, warnings as errors and NuGet vulnerability audit.
- Architecture decision records 0001 to 0006 and the project roadmap.
- API host with health endpoints, structured logging, an OpenAPI document, rate limiting, request size limit,
  security headers and problem details.
- Incident Replay API on synthetic data: timeline, rule-based analysis as of any moment, turning points and
  similar past incidents.
- Incident Replay screen: interactive timeline, evidence, hypotheses, suggested steps and similar incidents.
- Turkish (default) and English for the interface, the API and the analysis texts, chosen in the interface.
- Bilingual website with a live replay, and a demo that runs without a server from exported API answers.
- Container image that runs as a non-root user, with a vulnerability scan in CI.
- Release and GitHub Pages workflows, with an SBOM and build provenance for the container image.
- Apache License 2.0.
- Continuous integration with Debug and Release tests, end-to-end tests, dependency audits and a secret scan.
- Contributor documentation, issue forms and a pull request template.
