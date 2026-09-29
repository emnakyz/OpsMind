# Yol Haritası (Roadmap)

Bu dosya milestone listesini ve durumlarını tutar. Her milestone'un ölçülebilir kabul kriteri
milestone başlamadan önce ADIM formatında sunulur ve onaylanır. 50 AI özelliği zorunlu değildir;
her biri uygulanmadan önce değer, güvenlik riski, bakım maliyeti ve ölçülebilir çıktı açısından
değerlendirilir, gerekirse ADR ile `Not implemented` kararı verilir.

Durum: `Açık` (üzerinde çalışılıyor) · `Bekliyor` · `Tamam`

| # | Milestone | Kapsam (özet) | Durum |
|---|---|---|---|
| M0 | Foundation | Git, .NET 10 SDK, solution iskeleti (BuildingBlocks, Identity, Tenancy), architecture test, API host + Serilog + health, Docker Compose, Aspire, Testcontainers, CI | Açık |
| M1 | Identity ve Tenancy (ilk çalışan API) | Authentication, tenant izolasyonu, authorization; tenant isolation ve authorization testleri | Bekliyor |
| M2 | Web shell (React) | Node 24 LTS geçişi, `web/` iskeleti, routing, API bağlantısı, login akışı; gelişmiş ekranlar yok | Bekliyor |
| M3 | AI abstraction | `IChatClient`, `IEmbeddingGenerator`, provider seçimi (config ile), streaming SSE, structured output | Bekliyor |
| M4 | Ingestion | PDF, DOCX, Markdown, log; object storage; RabbitMQ worker; outbox ve idempotency | Bekliyor |
| M5 | Retrieval | Chunking, pgvector, PostgreSQL FTS, hybrid, metadata filtre, ACL-aware retrieval; Precision@K ve Recall@K baseline | Bekliyor |
| M6 | Grounded answering | Kaynak gösterimi, citation validation, query rewriting, reranking | Bekliyor |
| M7 | UI: chat ve dokümanlar | Chat ekranı (SSE), doküman yükleme ve listeleme | Bekliyor |
| M8 | Evaluations | Golden dataset, groundedness, citation coverage, prompt versioning, A/B prompt eval, CI eval raporu | Bekliyor |
| M9 | Incidents | Triage, diagnostic reasoning, action planning, reviewer kontrolü | Bekliyor |
| M10 | Tools ve Approvals | Function calling, human-in-the-loop, pause/checkpoint/resume, audit | Bekliyor |
| M11 | UI: incident ve approval | Incident ekranları, onay ekranı | Bekliyor |
| M12 | MCP | MCP client, ardından güvenli MCP server | Bekliyor |
| M13 | AI güvenliği | Prompt injection savunması, PII/secret redaction, rate limiting, token budget | Bekliyor |
| M14 | Observability ve maliyet | OpenTelemetry agent tracing, Prometheus, Grafana, Tempo, token/maliyet/gecikme raporu | Bekliyor |
| M15 | Memory ve context | Kısa/uzun memory, context provider, compaction, semantic cache | Bekliyor |
| M16 | Multimodal | OCR, ekran görüntüsü analizi, multimodal input | Bekliyor |
| M17 | Deneysel özellikler (feature flag) | Model routing, provider failover, Agent Framework workflow'ları | Bekliyor |
| M18 | Realtime ve ses (feature flag) | Realtime voice, speech-to-text, sesle incident oluşturma | Bekliyor |
| M19 | Sentetik veri, load test, portföy | Sentetik veri üretimi, load test, teknik portföy belgeleri | Bekliyor |

## Notlar
- **React erken milestone:** React temel iskeleti M13'e ertelenmedi. İlk çalışan API (M1)
  tamamlanır tamamlanmaz M2'de shell, routing ve API bağlantısı kurulur. Gelişmiş ekranlar ilgili
  backend milestone'larından sonra M7 ve M11'de yapılır.
- **Modül projeleri ihtiyaç oldukça eklenir.** Knowledge, Documents, Retrieval, Incidents ve
  diğer modüller ilgili milestone başladığında oluşturulur (bkz. `CLAUDE.md`, Mimari kurallar).
- **Aspire ve Docker Compose sorumluluk ayrımı:**
  - Aspire AppHost: yalnızca geliştirme ortamında servis orkestrasyonu ve gözlemlenebilirlik.
  - Docker Compose (`deploy/`): IDE'den bağımsız taşınabilir çalıştırma, demo ve deployment.
  - Aynı servis tanımı iki yerde tekrarlanmaz; ortak ayarlar environment variable ile akar.
  - İki ayrı ADR yazılır ve bu ADR'ler Compose (0.5) ve Aspire (0.6) adımlarından önce hazırlanır.
- **Feature flag arkasında geliştirilecekler:** model routing, failover, realtime ve deneysel
  Agent Framework özellikleri (M17, M18).
- **Ortam:** .NET 10 için Visual Studio 2022 resmi olarak yeterli değildir; geliştirme başlangıçta
  Claude Code ve .NET CLI ile yürür. IDE seçimi (Visual Studio 2026 veya alternatif) ayrı değerlendirilir.
