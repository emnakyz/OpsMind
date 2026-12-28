# 0006. Turkish by default, English in full, further languages by adding files

- Status: Accepted
- Date: 2026-12-28

## Context

OpsMind is used by Turkish-speaking IT teams and is developed as an international open source project. The interface, messages, analysis results and reports must follow the language the user chose. Documents and logs arrive in Turkish and English and must be searchable in both. Adding a third language should not require code changes across the product.

## Decision

- **Supported languages** are Turkish (`tr`, the default) and English (`en`). `OpsMind.BuildingBlocks` holds the single list that the API and the modules use.
- **The client asks, the server answers.** The web client sends the chosen language in `Accept-Language`. The API negotiates it with ASP.NET Core request localization, falls back to Turkish, and returns `Content-Language` and `Vary: Accept-Language`. The language is passed to modules as an explicit argument, never read from ambient culture, so background workers behave the same as requests.
- **Text produced by OpsMind is translated.** This covers the interface, errors shown to users, hypotheses, missing evidence, suggested steps and reports. Identifiers, enum values, signal names, API field names and logs stay in English.
- **Evidence is not translated.** Real log lines, documents and quotations are shown as they were recorded, because a translated quotation is no longer evidence. The synthetic demo incidents are the exception: they ship in both languages so that the demo can be read in either.
- **Text lives in one file per language**: JSON resources inside the module that owns the text, and one typed TypeScript file per language in the web client. A missing translation breaks the build: the TypeScript compiler checks the client, a test checks the module resources.
- **No i18n library for now.** Two typed dictionaries, `Intl` for dates, numbers and plural rules, and a small React context cover the need.
- **Search across languages** (implemented with ingestion and retrieval, M4 and M5). Each document records its detected language. PostgreSQL full-text search uses the matching `turkish` or `english` configuration, and a query runs against both. The embedding model must be multilingual, and the golden dataset must contain Turkish and English questions, including questions in one language about documents in the other. Answers are written in the user's language and quote sources in their original language.

## Alternatives considered

1. **react-i18next and .resx files.** Well known and with tooling for translators, but it adds dependencies, and missing keys surface at run time instead of at build time. Reconsider it when translators who do not write code join or when a language needs complex message formats.
2. **Translate only in the client, by identifier.** Keeps the API neutral, but text written by a language model cannot be translated from an identifier, so the server needs to know the language anyway.

## Consequences

- Positive: a language is added with one entry in the supported list, one JSON file per module and one TypeScript file, and nothing can be forgotten silently.
- Negative: every text change must be made in all languages at once. Machine translation of a missing text is not a fallback.
- Security: the language is matched against the supported list and never used to build a path or resource name from raw input.

## Not decided here

- The embedding model and the language detection method (M3 to M5).
- Translation of tenant documents on request.
