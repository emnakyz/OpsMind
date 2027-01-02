# Yol Haritası (Roadmap)

Bu dosya milestone listesini, ölçülebilir hedef kabul kriterlerini, bağımlılıkları ve durumları tutar.
Kabul kriterleri hedef düzeyindedir ve milestone başlarken kesinleştirilir (çalışma modeli: `CLAUDE.md`). 50 AI özelliği zorunlu değildir; her biri uygulanmadan önce değer,
güvenlik riski, bakım maliyeti ve ölçülebilir çıktı açısından değerlendirilir, gerekirse ADR ile
`Not implemented` kararı verilir.

Durum: `Açık` (üzerinde çalışılıyor) · `Bekliyor` · `Tamam`

## Mimari kararlar (ADR, hepsi `Accepted`)
- [0001](../adr/0001-modular-monolith-and-workers.md) Modular monolith ve iki background worker
- [0002](../adr/0002-aspire-and-docker-compose.md) Aspire (yalnız yerel orchestration, service discovery, observability) ve Docker Compose (taşınabilir altyapı ve container çalıştırma)
- [0003](../adr/0003-react-and-sse.md) React + TypeScript web istemcisi ve SSE streaming (WebSocket/SignalR seçilmedi)
- [0004](../adr/0004-rag-and-background-indexing.md) RAG (chunking, embeddings/vector search, reranking, evaluation) ve RabbitMQ ile arka plan indeksleme
- [0006](../adr/0006-languages.md) Türkçe varsayılan, İngilizce tam destek, dosya ekleyerek yeni dil
- [0005](../adr/0005-azure-deployment-and-delivery-quality.md) Azure Container Apps, GitHub Actions, SonarQube Cloud Free

## Öncelik: v0.1.0 demosu
Hedef: API anahtarı ve hesap gerektirmeden çalışan, açıkça "demo" etiketli **Incident Replay**. Kullanıcı
zaman çizelgesinde gezinir; T anındaki analiz yalnızca T'ye kadar oluşmuş kanıtı kullanır.

| Sıra | İş | Kabul kriteri | Engel |
|---|---|---|---|
| D1 | 0.4 API host, health, güvenli varsayılanlar | Health 200 döner, hatalar ProblemDetails, testler yeşil | — |
| D2 | Incidents modülü: replay, kural tabanlı analiz, benzer vakalar (M9'un LLM'siz ilk dilimi) | T anındaki analiz T'den sonraki kanıta atıf yapmaz (test); kanıt yetersizse teşhis üretmez (test) | — |
| D3 | Incident API'si | Tenant dışı kayıt 404 döner (test) | D1, D2 |
| D4 | Incident Replay web ekranı (M2'nin demo dilimi) | Playwright E2E yeşil; masaüstü ve mobil ekran görüntüleri incelendi | npm paket onayı |
| D5 | 0.8 CI: build, test, secret ve bağımlılık taraması | CI yeşil | — |
| D7 | Dil desteği: Türkçe varsayılan, İngilizce tam (ADR 0006) | Dil seçimi kaydedilir; arayüz, hata ve analiz metinleri seçilen dilde (E2E, iki dil); eksik çeviri derlemeyi veya testi kırar | — |
| D8 | GitHub vitrini, hazırlık (repo private iken): About, Topics, sunucusuz etkileşimli demo, iki dilli tanıtım sitesi, container imajı, Pages/GHCR/release iş akışları | Site ve demo yerelde E2E ile doğrulanır; imaj CI'da derlenir, yayımlanmaz | — |
| D9 | GitHub vitrini, yayın: public repo, Pages, Website alanı, GHCR, CI rozetleri, sosyal görsel, private vulnerability reporting, branch koruması | Site ve imaj herkese açık çalışır; rozetler gerçek sonucu gösterir | Public yayın ve lisans onayı |
| D6 | v0.1.0 (etiket, release, changelog) | README gerçek ekran görüntüsü içerir; açık kritik/yüksek bulgu yok | Public yayın ve lisans onayı |

0.5, 0.6 ve 0.7 (Docker, Aspire, Testcontainers) demo için gerekli değildi. Docker kullanımına kullanıcı
2026-12-28'de izin verdi; 0.5 ve 0.7 M1 ile birlikte yapılır. Demo sonrası sıra: M1, M2'nin kalanı, M3, M4.

## Milestone listesi

| # | Milestone | Kapsam | Ölçülebilir kabul kriteri (hedef) | Bağımlılık | Durum |
|---|---|---|---|---|---|
| M0 | Foundation | Tamam: Git, .NET 10 SDK, solution iskeleti, architecture test (6 test), proje skill'i. Kalan: 0.4 API host + Serilog + health, 0.5 Docker Compose altyapısı, 0.6 Aspire AppHost + OpenTelemetry, 0.7 Testcontainers integration test, 0.8 GitHub Actions + SonarQube Cloud Free, 0.9 kabul | Debug ve Release build 0 uyarı/0 hata, tüm testler yeşil; `docker compose` altyapıyı ayağa kaldırır; Aspire AppHost servisleri keşfeder; health endpoint 200 döner; CI yeşil ve SonarQube analizi üretilir; NuGet audit uyarısı yok | — | Açık |
| M1 | Identity ve Tenancy (ilk çalışan API) | Authentication, tenant izolasyonu, authorization | Tenant A, tenant B verisini göremez (test); yetkisiz çağrı reddedilir (test); korumalı en az bir endpoint çalışır | M0 | Tamam |
| M2 | Web shell (React) | `web/` iskeleti, routing, API bağlantısı, login akışı | Login sonrası korumalı endpoint çağrısı çalışır; Playwright smoke testi yeşil | M1 | Bekliyor |
| M3 | AI abstraction ve SSE | `IChatClient`, `IEmbeddingGenerator`, provider seçimi (config ile; sağlayıcı kararı M3 başında), SSE streaming, structured output | Provider yalnızca config ile değişir; SSE ile akış çalışır, ilk token süresi ölçülür; JSON schema ihlali testle yakalanır | M0 | Tamam (SSE yerine denetlenmiş tek yanıt, ADR 0008) |
| M4 | Ingestion | PDF, DOCX, Markdown, metin ve log yükleme; ayrı işleme süreci; kuyruk ve depo PostgreSQL'de (ADR 0009) | Aynı doküman iki kez işlenince tek kayıt oluşur (test); işleme ayrı süreçte yapılır; bozuk dosya API'yi etkilemez (test) | M0, M1 | Tamam |
| M5 | Retrieval | Chunking, vector search, PostgreSQL FTS (Türkçe ve İngilizce), hybrid, metadata filtre, ACL-aware retrieval, çok dilli embedding | Türkçe ve İngilizce sorular, diğer dildeki belgeler dahil, golden sette ölçülür; Precision@K ve Recall@K baseline raporu üretilir; yetkisiz kullanıcıya sonuç dönmez (test) | M4 | Tamam |
| M6 | Grounded answering | Kaynak gösterimi, citation validation, query rewriting, reranking | Citation coverage ve groundedness eşikleri üzerinde (eşikler milestone başında belirlenir); geçersiz citation reddedilir | M3, M5 | Tamam |
| M7 | UI: dokümanlar ve sorular | Doküman yükleme, listeleme, silme; arama; kaynaklı yanıt ekranı. Akış (SSE) yok: denetlenmemiş metin gösterilmez (ADR 0008, 0011) | Playwright E2E: doküman yükle, soru sor, kaynaklı yanıtı gör; zararlı belge metni düz metin kalır (test) | M2, M6 | Tamam |
| M8 | Evaluations | Golden dataset, groundedness, citation coverage, prompt versioning, A/B prompt eval | CI'da eval raporu üretilir; eşik altı sonuç pipeline'ı uyarır | M6 | Bekliyor |
| M9 | Incidents | Triage, diagnostic reasoning, action planning, reviewer kontrolü | Triage sınıflandırma doğruluğu golden sette ölçülür; çözüm planı reviewer kontrolünden geçer | M5, M8 | Bekliyor |
| M10 | Tools ve Approvals (kontrollü agent workflow) | Function calling, human-in-the-loop, pause/checkpoint/resume, audit | Onaysız yan etkili tool çağrısı çalışmaz (test); workflow duraklatılıp kaldığı yerden devam eder; her işlem audit'e yazılır | M9 | Bekliyor |
| M11 | UI: incident ve approval | Incident ekranları, onay ekranı | Playwright E2E: onay isteği görünür, onaylanınca devam eder | M2, M10 | Bekliyor |
| M12 | MCP | MCP client, ardından güvenli MCP server | Yetkisiz tool çağrısı reddedilir (test) | M10 | Bekliyor |
| M13 | AI güvenliği | Prompt injection savunması, PII/secret redaction, rate limiting, token budget | Prompt injection test seti geçer; PII/secret redaction testleri geçer; bütçe aşımı engellenir | M3 | Bekliyor |
| M14 | Observability ve maliyet | OpenTelemetry agent tracing, Prometheus, Grafana, Tempo, token/maliyet/gecikme raporu | Tek istek tek trace'te izlenir; token ve maliyet raporu üretilir | M0, M3 | Bekliyor |
| M15 | Memory ve context | Kısa/uzun memory, context provider, compaction, semantic cache | Semantic cache isabet oranı ve token tasarrufu ölçülür | M6 | Bekliyor |
| M16 | Multimodal | OCR, ekran görüntüsü analizi, multimodal input | Ekran görüntüsünden incident taslağı üretilir (golden örneklerle ölçülür) | M4, M9 | Bekliyor |
| M17 | Deneysel özellikler (feature flag) | Model routing, provider failover, Agent Framework workflow'ları | Flag kapalıyken davranış değişmez (test); failover testle gösterilir | M3, M10 | Bekliyor |
| M18 | Realtime ve ses (feature flag) | Realtime voice, speech-to-text, sesle incident oluşturma | Sesli komuttan incident kaydı oluşur; flag kapalıyken özellik erişilemez | M9, M17 | Bekliyor |
| M19 | Sentetik veri, load test, portföy | Sentetik veri üretimi, load test, teknik portföy belgeleri | Load test raporu üretilir; her uygulanan AI özelliği için `docs/ai-features/` kaydı vardır | M14 | Bekliyor |
| M20 | Azure deployment | Azure Container Apps'e dağıtım, GitHub Actions ile teslimat, yönetilen veri/mesajlaşma/depolama servisleri (ürün seçimleri milestone başında) | Uygulama Container Apps'te çalışır; smoke testi ve health kontrolü geçer; secret'lar kod dışında tutulur | M0, M14 | Bekliyor |

## Notlar
- **Bütçe 0 TL** (`CLAUDE.md`, Maliyet politikası): M20 (Azure) ve ücretli her adım kullanıcı onayı olmadan başlamaz. Ücretsiz karşılığı: GitHub Pages demosu ve yerelde çalışan container imajı.
- **Sıra:** önce v0.1.0 demosu, ardından M1 Identity/Tenancy, M2 React shell, sonra AI, ingestion ve retrieval. React temel iskeleti ilk çalışan API'den hemen sonra kurulur; gelişmiş ekranlar M7 ve M11'de yapılır.
- **Numaralandırma:** Mevcut M0–M19 numaraları ve tamamlanan M0 adımları korunur. Azure deployment M20 olarak sona eklendi; M19'daki portföy belgeleri M20 tamamlandıktan sonra son hâlini alabilir.
- **Modül projeleri ihtiyaç oldukça eklenir.** Knowledge, Documents, Retrieval, Incidents ve diğer modüller ilgili milestone başladığında oluşturulur (bkz. `CLAUDE.md`, ADR 0001).
- **Aspire ve Docker Compose** aynı sorumluluğu tekrarlamaz: altyapı konteyner tanımları yalnız Compose'ta, Aspire yalnız .NET projelerinin yerel orchestration, service discovery ve observability deneyimi için (ADR 0002). Compose adımı (0.5) Aspire adımından (0.6) önce yapılır.
- **Feature flag arkasında geliştirilecekler:** model routing, failover, realtime ve deneysel Agent Framework özellikleri (M17, M18).
- **Ortam:** .NET 10 için Visual Studio 2022 resmi olarak yeterli değildir; geliştirme başlangıçta Claude Code ve .NET CLI ile yürür. IDE seçimi ayrı değerlendirilir.

## Açık kararlar (henüz verilmedi, ilgili adımda sorulacak)
| Karar | Ne zaman |
|---|---|
| AI sağlayıcısı ve modeller: önce yerel ve ücretsiz modeller; ücretli sağlayıcı yalnızca kullanıcı onayıyla (bütçe 0 TL) | M3 başında |
| Chunking, hybrid ağırlıkları, reranking yöntemi, evaluation eşikleri | M4–M6 |
| Modüller arası iletişim mekanizması | İlk ihtiyaçta |
| SSE olay şeması, web istemcisi araçları (bundler, UI kütüphanesi, state yönetimi) | M2 ve M3 |
| Gözlemlenebilirlik backend seti (Compose'ta hangi araçlar) ve Aspire paket sürümleri | 0.5, 0.6, M14 |
| SonarQube Cloud Free plan koşulları doğrulaması ve proje oluşturma izni | 0.8 |
| Azure bölgesi, abonelik, yönetilen PostgreSQL/Redis/RabbitMQ/depolama ürünleri, IaC aracı, registry, GitHub→Azure kimlik doğrulaması | M20 başında |
