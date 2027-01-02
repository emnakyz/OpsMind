<img src="docs/assets/logo.svg" alt="" width="96" height="96">

# OpsMind

**English** | [Türkçe](README.tr.md)

[![CI](https://github.com/emnakyz/OpsMind/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/emnakyz/OpsMind/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/emnakyz/OpsMind?include_prereleases)](https://github.com/emnakyz/OpsMind/releases)
[![License](https://img.shields.io/github/license/emnakyz/OpsMind)](LICENSE)

**[Website](https://emnakyz.github.io/OpsMind/)** and **[interactive demo](https://emnakyz.github.io/OpsMind/demo/)**, no installation needed.

OpsMind is an AI-assisted incident analysis and knowledge platform for IT operations teams.

Its central idea is **Incident Memory & AI Investigator**: resolved incidents become searchable evidence for
new ones, and every analysis points to the evidence behind it. The interactive **Incident Replay** lets you
move along an incident's timeline. The analysis shown at time T uses only evidence that was available at T,
so you can see what could have been known at each moment, without hindsight.

![Incident Replay at 14:22: the timeline up to that moment, the supported cause and the evidence behind it](docs/assets/incident-replay.en.png)

> **Project status:** early development. Incident Replay runs with synthetic data. A language model is optional.
> The demo mode has no sign-in, so do not expose it to a network.

## Features

| Area | What it covers | Status |
|---|---|---|
| Incident Replay screen | Interactive timeline, evidence, hypotheses and next steps for any moment. Keyboard and touch, light and dark | Working (demo data) |
| Incident Replay API | Timeline, analysis as of any moment, turning points and similar past incidents. Rule-based: it does not call a language model and knows two causes | Working (demo data) |
| Questions about a moment (experimental) | A language model on your own computer answers from the known evidence. Every answer is checked, and unchecked text is never shown. Off by default | Working (after v0.1.0) |
| Document upload | PDF, DOCX, Markdown, text and log files become sections of text with a page, heading or line range, processed by a separate worker. API only, needs accounts | Working (after v0.1.0) |
| Accounts and tenant isolation | Sign-in with a server-side session, lockout, accounts and tenants created by an operator. Off in the demo | Working (after v0.1.0) |
| API host | Health endpoints, structured logs, OpenAPI document, rate limit, body size limit, security headers | Working |
| Module boundaries | Architecture tests that fail when a module depends on another module, or when a new project is left out of the checks | Working |
| Build policy | Pinned SDK, central package versions, warnings as errors, NuGet vulnerability audit during restore | Working |
| Continuous integration | Build and test in Debug and Release, end-to-end tests, NuGet and npm audit, secret scan of the full history | Working |
| Language support | Interface, API and analysis texts. Turkish by default, English in full | Working |
| Search in documents | Finds parts of Turkish and English documents by words and, with an optional local model, by meaning across both languages. API only, needs accounts | Working (after v0.1.0) |
| Answers from documents | Short answers in which every sentence names its source, or "not known". Needs accounts and an optional local model. API only | Working (after v0.1.0) |
| Screens for documents and answers | Upload, search and questions in the web application | Planned (M7) |
| Evaluation | Golden dataset, groundedness and citation metrics | Planned (M8) |
| Model-assisted incident analysis | Triage, diagnostic reasoning, action plans | Planned (M9) |
| Tools and approvals | Tool calls with side effects run only after human approval | Planned (M10) |

The full milestone list with acceptance criteria is in the [roadmap](docs/progress/roadmap.md) (in Turkish).

## Architecture

OpsMind is a modular monolith. Each module is one project, and modules may depend only on `BuildingBlocks`,
never on each other.

```mermaid
flowchart TB
    web["React web client<br/>(Incident Replay)"]
    api["API host<br/>(exists)"]

    subgraph modules["Modules"]
        incidents["Incidents<br/>(exists, demo data)"]
        ai["AI Orchestration<br/>(exists, optional)"]
        identity["Identity<br/>(exists)"]
        tenancy["Tenancy<br/>(exists)"]
        docs["Documents<br/>(exists)"]
        later["Knowledge, Retrieval,<br/>Approvals and others<br/>(planned)"]
    end

    bb["BuildingBlocks<br/>(exists)"]
    worker["Ingestion worker<br/>(exists, own process)"]
    workers["Automation worker<br/>(planned)"]
    db["PostgreSQL + pgvector<br/>(accounts, tenants, documents)"]
    infra["Redis and other services<br/>(when needed)"]

    web --> api
    api --> incidents
    api --> ai
    api --> docs
    api --> identity
    api --> tenancy
    api -.-> later
    worker --> docs
    workers -.-> modules
    ai --> bb
    docs --> bb
    identity --> bb
    tenancy --> bb
    incidents --> bb
    later -.-> bb
    docs --> db
    identity --> db
    tenancy --> db
    modules -.-> infra

    classDef exists fill:#d1fae5,stroke:#047857,stroke-width:2px,color:#064e3b
    classDef planned fill:#f3f4f6,stroke:#6b7280,stroke-dasharray:5 5,color:#374151
    class bb,ai,docs,worker,identity,tenancy,api,incidents,web,db exists
    class later,workers,infra planned
```

Solid arrows are references that exist in the code today. Dotted arrows are not in place yet.

The reasoning behind these choices is recorded in the [architecture decision records](docs/adr/README.md):

- [0001: Modular monolith and background workers](docs/adr/0001-modular-monolith-and-workers.md)
- [0002: Responsibilities of .NET Aspire and Docker Compose](docs/adr/0002-aspire-and-docker-compose.md)
- [0003: React web client and SSE streaming](docs/adr/0003-react-and-sse.md)
- [0004: RAG pipeline and background indexing](docs/adr/0004-rag-and-background-indexing.md)
- [0005: Azure deployment target, delivery pipeline and quality analysis](docs/adr/0005-azure-deployment-and-delivery-quality.md)
- [0006: Turkish by default, English in full](docs/adr/0006-languages.md)
- [0007: Accounts, sessions and tenant isolation](docs/adr/0007-identity-and-tenancy.md)
- [0008: A language model explains, the rules decide](docs/adr/0008-explanations-by-a-language-model.md)
- [0009: Document ingestion without a message broker or object storage](docs/adr/0009-document-ingestion.md)

## Try the demo

The quickest way is the [demo in your browser](https://emnakyz.github.io/OpsMind/demo/). To run the real API with
Docker, open <http://127.0.0.1:8080> after:

```shell
docker run --rm -p 127.0.0.1:8080:8080 ghcr.io/emnakyz/opsmind:0.1.0
```

To run it from source:

You need the .NET 10 SDK (see below) and Node.js 20.19 or 22.12 and later. No account or API key is needed.

```shell
cd web
npm ci
npm run build
cd ..
dotnet run --project src/OpsMind.Api
```

Open <http://127.0.0.1:5080>. All data is synthetic. In the demo incident a deployment leaks database
connections while an early symptom points at the payment gateway. Drag the timeline, or press Play, and watch
the wrong suspect being ruled out.

The same data is available from the API:

| Request | Shows |
|---|---|
| `GET /api/v1/incidents` | The incident list |
| `GET /api/v1/incidents/INC-2041/replay` | The full timeline |
| `GET /api/v1/incidents/INC-2041/analysis?at=2026-11-17T14:15:00Z` | Two open hypotheses and the evidence still missing |
| `GET /api/v1/incidents/INC-2041/analysis?at=2026-11-17T14:22:00Z` | The supported cause, the evidence for it, and steps that need human approval |
| `GET /openapi/v1.json` | The API description |
| `GET /api/v1/incidents/INC-2041/turning-points` | When each hypothesis changed, and because of what |

## Run it with accounts

Without a database OpsMind runs the demo. With one it requires a sign-in, and every user sees only the incidents of
their own tenant. You need Docker. In PowerShell, from the repository root:

```powershell
Copy-Item deploy/.env.example deploy/.env   # then set your own password in deploy/.env
docker compose -f deploy/compose.yml up -d --wait
$password = (Select-String '^OPSMIND_DB_PASSWORD=(.*)$' deploy/.env).Matches[0].Groups[1].Value
$env:ConnectionStrings__OpsMind = "Host=127.0.0.1;Database=opsmind;Username=opsmind;Password='$password'"
$env:DataProtection__KeysDirectory = "$PWD/.cache/keys"

dotnet run --project src/OpsMind.Api -- migrate
dotnet run --project src/OpsMind.Api -- create-tenant --id 6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10 --name "Demo Company"
dotnet run --project src/OpsMind.Api -- create-user --tenant 6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10 --email ada@example.com --name "Ada"
dotnet run --project src/OpsMind.Api
```

`create-user` asks for a password of at least 12 characters. The tenant above owns the synthetic demo incidents. How
sessions and isolation work is described in [ADR 0007](docs/adr/0007-identity-and-tenancy.md).

### Documents

With accounts, documents can be uploaded through the API. A second process turns them into text. Files are untrusted, so
they are never opened inside the API ([ADR 0009](docs/adr/0009-document-ingestion.md)):

```powershell
dotnet run --project src/OpsMind.Api -- process-documents   # in a second window with the same settings
```

The command restarts its worker when a file crashes it. After an update, run `migrate` again first.

| Request | Does |
|---|---|
| `POST /api/v1/documents` | Uploads a file of up to 20 MB: raw body, `application/octet-stream`, name in the header `X-File-Name` |
| `GET /api/v1/documents` | Lists the documents of the tenant with their state |
| `GET /api/v1/documents/{id}/sections` | The extracted text with its places |
| `DELETE /api/v1/documents/{id}` | Deletes the file and its text |
| `POST /api/v1/search` | Finds parts of documents for `{ "query": "..." }` |
| `POST /api/v1/answers` | Answers `{ "question": "..." }` from the documents. Needs `Ai__Model`, see below |

Invented documents to try are in [`docs/samples`](docs/samples/). Scanned PDFs without text are not readable yet.

## Ask a local language model

OpsMind works without a language model. With one, you can ask questions about a moment of an incident. The rules still
decide the cause; the model only explains, and its answer is checked against the evidence before you see it
([ADR 0008](docs/adr/0008-explanations-by-a-language-model.md)). Any server with an OpenAI-compatible API works, for
example [Ollama](https://ollama.com):

```powershell
ollama pull qwen3.5:4b   # 3.3 GB, needs about 4 GB of free graphics memory
$env:Ai__Endpoint = "http://127.0.0.1:11434/v1"
$env:Ai__Model = "qwen3.5:4b"
dotnet run --project src/OpsMind.Api
```

An address outside this computer also needs `Ai__AllowRemote=true`, because it receives incident data and may cost
money. In our small measurement (`eng/ai-eval.mjs`, 20 questions, one incident, 2026-12-29) this model answered 11 of 12
answerable questions with fitting evidence and refused 7 of 8 questions that the evidence does not answer. The
instructions were tuned on the same questions, so expect less on others.

### Search by meaning

The search in documents works by words alone. A second model lets a Turkish question find an English document and the
other way round ([ADR 0010](docs/adr/0010-hybrid-search.md)). Set it for the API and for `process-documents`:

```powershell
ollama pull bge-m3   # 1.2 GB
$env:Ai__Endpoint = "http://127.0.0.1:11434/v1"
$env:Ai__EmbeddingModel = "bge-m3"
```

In our measurement with 21 questions the right part was among the first three for 20 of them, and for 10 with words
alone. The set is small; the [details](docs/ai-features/hybrid-search.md) say what it does not show.

### Answers from documents

With `Ai__Model` and accounts, questions about the uploaded documents are answered. An answer is shown only if every
sentence names a given source and every number occurs in it ([ADR 0011](docs/adr/0011-answers-from-documents.md)). With 21
questions that were not used for tuning, 13 of 13 were answered from the right document and 7 of 8 without an answer in the
documents were refused ([details and limits](docs/ai-features/answers-from-documents.md)).

## Build and test

You need a .NET 10 SDK from the 10.0.4xx band, version 10.0.401 or later. The version is pinned in
[`global.json`](global.json). Run these commands from the repository root:

```shell
dotnet build OpsMind.slnx
dotnet test --solution OpsMind.slnx
```

The API tests start their own PostgreSQL container, so Docker must be running.

Restore needs access to nuget.org. The build fails if the vulnerability audit cannot run or finds an advisory.

## Repository layout

| Path | Contents |
|---|---|
| `src/OpsMind.Api/` | API host and HTTP endpoints |
| `src/OpsMind.BuildingBlocks/` | Code shared by all modules |
| `src/Modules/` | One project per module |
| `web/` | React client and end-to-end tests |
| `tests/` | Module boundary, API and module tests |
| `deploy/` | PostgreSQL for local development (Docker Compose) |
| `docs/adr/` | Architecture decision records |
| `docs/progress/` | Roadmap and current status (in Turkish) |
| `docs/learning/` | Code walkthrough (in Turkish) |
| `docs/open-source/` | License comparison and starter tasks |
| `eng/` | Optional development scripts |

## Contributing and security

- [CONTRIBUTING.md](CONTRIBUTING.md) covers setup, conventions and tests.
- [SECURITY.md](SECURITY.md) explains how to report a vulnerability. Please do not open a public issue for one.
- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) applies to all project spaces.
- [CHANGELOG.md](CHANGELOG.md) lists notable changes.

## License

[Apache License 2.0](LICENSE). The licenses of the libraries in the web client are listed in
`THIRD_PARTY_LICENSES.md`, which every build puts next to the client.
