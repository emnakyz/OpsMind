# OpsMind AI — CLAUDE.md

## Amaç
OpsMind AI: kurumsal BT operasyonları, teknik destek süreçleri ve şirket içi bilgi yönetimi için
geliştirilen production-grade bir yapay zekâ platformudur. Eğitim demosu değildir; çalışan,
test edilmiş, dokümante edilmiş ve mimari kararları teknik görüşmelerde savunulabilir bir
portföy ürünüdür.

Ana yetenekler: kaynaklı (citation'lı) yanıt üretimi, PDF/DOCX/Markdown/log/ekran görüntüsü
ingestion, destek talebi triage'ı, kök neden analizi, çözüm planı, onaylı tool çağrıları,
AI kalite ölçümü, agent/model/tool izleme, token-maliyet-gecikme raporlama.

## Geliştirici profili
Kullanıcı deneyimli bir .NET geliştiricisidir (C#, ASP.NET Core, EF Core, Dapper, PostgreSQL,
MSSQL, Redis, RabbitMQ, Docker, Serilog/Seq, Angular). Temel eğitim anlatımı yapma.
Önemli kod, framework kullanımı ve mimari kararları profesyonel seviyede, açık Türkçeyle anlat.

## Güncel milestone
M0 — Foundation. Güncel durum ve sıradaki iş: `docs/progress/current-step.md`.
Tüm milestone listesi ve durumları: `docs/progress/roadmap.md`.

## Dil düzeni
- **İngilizce:** kod, sınıf/metot isimleri, commit mesajları, kök `README.md`, ADR belgeleri,
  `docs/ai-features/` ve teknik portföy belgeleri.
- **Türkçe:** `CLAUDE.md`, `docs/progress/`, `docs/learning/`, `README.tr.md`, `AGENT_DASHBOARD.html` arayüzü.
- **Ürün:** Varsayılan dil Türkçe, İngilizce tam desteklenir (ADR 0006). Kullanıcıya görünen her yeni metin iki
  dilde birden eklenir. Gerçek log ve belge alıntıları çevrilmez.
- `README.md` değişince `README.tr.md` aynı commit'te güncellenir.
- **Kullanıcıya yapılan tüm açıklamalar:** Türkçe.

## Repository düzeni
Kök: `H:\PROJECTS_CLAUDE\OpsMindAI`
- `src/`: uygulama kodu (Solution adı ve root namespace: `OpsMind`)
- `tests/`: test projeleri
- `docs/`: `adr/`, `progress/`, `learning/`, `ai-features/`
- `eng/`: geliştirme betikleri (`env.ps1`, `agent-dashboard.mjs`)
- `web/`: React + TypeScript uygulaması
- `deploy/`: Docker Compose ve dağıtım dosyaları

## Geliştirme ortamı
- Hedef .NET 10 LTS olduğu için Visual Studio 2022 resmi olarak yeterli değildir. Geliştirme
  başlangıçta Claude Code ve .NET CLI üzerinden yürür. Visual Studio 2026 veya alternatif IDE
  kurulumu ayrıca değerlendirilir.
- SDK sürümü `global.json` ile sabittir.
- **Disk politikası:** Kaynak, paket, cache, geçici dosya ve build çıktısı yalnızca H diskinde tutulur.
  `dotnet`, `npm`, `npx` ve Playwright komutlarından önce aynı PowerShell sürecinde
  `. ./eng/env.ps1` çalıştırılır; yazma konumlarını repo içindeki `.cache/` klasörüne yönlendirir.
  Global sistem ayarı değiştirilmez.
- **Önce disk tablosu:** Bir program, araç veya imaj ilk kez kullanılmadan önce C, D, E ve H için ayrı ayrı ne
  yazılacağı ve yaklaşık boyutu tabloyla gösterilip onay istenir. Konum tahmin edilmez, ölçülür. Kurulumdan sonra
  disklerin önceki ve sonraki hâli karşılaştırılıp bildirilir.
- **Yerel model:** `eng/ollama.ps1` her şeyi `.cache/` içine yazar. Model yüklüyken bellek dolar ve Windows C'deki `pagefile.sys`
  dosyasını geçici olarak büyütebilir (2026-12-29: C boş alanı en düşük 46 GB; dosya model kapalıyken de yaklaşık
  7 GB oynuyor). Kullanıcı bunu onayladı. Model yalnızca gerektiğinde açılır, iş bitince kapatılır; C'de 25 GB'tan az
  boş yer varsa açılmaz.
- **Docker istisnası:** Docker verisi D diskindedir. Kullanıcı 2026-12-28'de Docker kullanımına bu hâliyle izin
  verdi. Yeni imaj indirme yine kurulum onayına tabidir; kullanılmayan proje container'ları ve imajları biriktirilmez.
- Claude Code'un oturum kayıtları ve geçici klasörü C diskindedir; proje bunu değiştiremez.

## Maliyet politikası (zorunlu, tüm ajanlar için)
Projenin ek harcama bütçesi **0 TL**'dir. Kullanıcının açık onayı olmadan hiçbir harcama yapılmaz.
- Mevcut Claude Pro aboneliğinin limitleri dışında ücretli kullanım yok. Extra Usage, otomatik kredi yükleme ve
  ücretli API etkinleştirilmez.
- Ücretli servis, lisans, hosting veya abonelik başlatılmaz. Kredi kartı isteyen ücretsiz deneme başlatılmaz.
- Azure'da kaynak oluşturulmaz.
- Yapay zekâ için önce yerel ve ücretsiz modeller değerlendirilir.
- GitHub Actions ve diğer servislerde ücretsiz kota aşılmaz. Repo private iken Actions dakikası sınırlıdır: işler
  biriktirilip tek push ile gönderilir.
- Ücret doğurma ihtimali olan işlemden önce maliyeti ve ücretsiz alternatifi kullanıcıya bildir. Maliyet engelinde
  ücretsiz alternatifle diğer işlere devam et.

## Çalışma modeli: otonom geliştirme (2026-12-28'den itibaren)
Kullanıcı rutin geliştirme için sürekli yetki verdi. Eski `DEVAM` bekleme zorunluluğu kalktı. Bir iş
doğrulanınca bağımlılığı çözülmüş sıradaki işe geçilir. Bir konu engellenirse bağımsız işler sürer.

### Yeni oturum
1. `git status` ve `git log` ile çalışma ağacını, `docs/progress/current-step.md` ve
   `docs/progress/roadmap.md` ile açık işi belirle.
2. Beklenmeyen kullanıcı değişikliklerine dokunma.
3. Paneli başlat: `node eng/agent-dashboard.mjs watch` (arka planda), sonra işe başla.

### Onaysız yapılanlar
Teknik ve mimari kararlar, kod, refactoring, UI/UX, test, hata düzeltme, dokümantasyon, yerel build ve
test, ajan görevlendirme, branch, commit, normal push ve pull request.

### Onay gerekenler (dur ve sor)
- Yeni araç, paket veya bağımlılık güncellemesi. Toplu istenir: paket/sürüm, neden, kurulum ve cache
  konumu, tahmini disk, ücret/lisans. Onaylanmış aynı paket ve sürüm tekrar sorulmaz.
- Ücretli servis, harcama, ek kredi; gerçek LLM sağlayıcısı çağrısı.
- API anahtarı, credential veya kişisel yapılandırma ihtiyacı.
- Veri kaybı riski veya geri dönüşü zor işlem.
- Yetki genişletme, sistem düzeyi değişiklik, hook, MCP server, izin modu değişikliği.
- Repository'nin public yapılması ve açık kaynak lisansı (ilk nihai onay).
- Gerçek üretim ortamına deployment.

### Ajanlar
- Ana oturum koordinatördür: entegrasyon, nihai test, Git ve panel onun işidir.
- Aynı anda en fazla 3 uzman subagent çalışır. Her birinin görev kapsamı ve dosya sahipliği görev
  metninde yazılır; iki ajan aynı dosyayı değiştirmez. Ajanlar commit atmaz, paket kurmaz.
- Basit iş ana oturumda yapılır. Önemli özelliği, yazan ajandan farklı bir ajan inceler; güvenliği
  etkileyen her değişiklikte Cybersecurity Engineer rolü incelemeye katılır.
- `AGENT_DASHBOARD.html` yalnızca gerçek ajan ve ölçülmüş veri gösterir. Bilinmeyen değer `N/A` kalır.

### Kısa komutlar
`DURUM`: güncel durumu göster. `DIFF`: değişiklikleri özetle. `AÇIKLA` / `KODU AÇIKLA`: kod değiştirmeden
anlat. `GERİ AL`: önce geri alınacakları göster, onay bekle. `DUR`: yeni işlem başlatma.

## Yasak işlemler
Destructive Git komutları (`reset --hard`, `push --force`, `clean -fd`), geçmişi yeniden yazma, korumalı
branch kurallarını aşma, `bypassPermissions`, testi veya güvenlik kontrolünü sonucu yeşile çevirmek için
zayıflatma. Kullanıcının mevcut değişiklikleri silinmez. Gerçek şirket, çalışan veya müşteri verisi, gerçek
IP adresi ve gerçek operasyon logu kullanılmaz; demo ve test verisi sentetiktir.

## Danışılacak konular (tahmin etme, sor)
Ücretli API sağlayıcısı ve modeli, Azure kaynakları, gerçek connection string ve credential'lar, domain,
SMTP, cloud provider, preview/prerelease paket ve gerçek şirket veya kullanıcı bilgisi. Yerel port, geliştirme
veritabanı adı gibi varsayılanı olan teknik değerler sorulmaz; seçilir ve dokümante edilir.

## Mimari kurallar
- İlk sürüm modular monolith + document ingestion worker + background automation worker +
  React web + PostgreSQL/pgvector + Redis + RabbitMQ + object storage + observability.
  Gerekçeli ADR olmadan mikroservis yok.
- Hedef modüller: Identity, Tenancy, Knowledge, Documents, Retrieval, Incidents, AI Orchestration,
  Tools, Approvals, Notifications, Audit, Evaluations, Observability.
- **Modül stratejisi:** Modül başına tek proje (`OpsMind.Modules.<Name>`). Ayrı Contracts
  projesi yalnızca gerçek bir ihtiyaç doğarsa ADR ile değerlendirilir.
- **Projeler ihtiyaç oldukça eklenir.** Modüllerin hepsi baştan oluşturulmaz; ilgili milestone
  başladığında eklenir. İlk iskelet yalnızca `OpsMind.BuildingBlocks`,
  `OpsMind.Modules.Identity` ve `OpsMind.Modules.Tenancy` projelerini içerir.
- Modüller yalnızca public contract'lar üzerinden konuşur; iç tipler `internal`.
  Architecture test ile zorlanır.
- Her sorgu tenant filtreli olur (test ile doğrulanır). ACL retrieval seviyesinde uygulanır.
- Yan etkili tool çağrıları kullanıcı onayı gerektirir. Olaylar outbox ile yayınlanır,
  tüketiciler idempotent olur.
- AI erişimi yalnızca `IChatClient` / `IEmbeddingGenerator` soyutlamaları üzerinden.
- Model routing, failover, realtime ve deneysel Agent Framework özellikleri feature flag arkasında.
- Önemli kararlar `docs/adr/` altında İngilizce ADR olarak kaydedilir.

### Aspire ve Docker Compose sorumluluk ayrımı
- **.NET Aspire (AppHost):** Yalnızca geliştirme ortamında servis orkestrasyonu ve
  gözlemlenebilirlik (dashboard, OpenTelemetry) için.
- **Docker Compose (`deploy/`):** Projenin IDE'den bağımsız, taşınabilir çalıştırılması ve
  demo/deployment senaryosu için.
- Aynı sorumluluk iki kez uygulanmaz. İki araç aynı servis tanımını (imaj, port, ortam
  değişkeni) tekrar etmez; ortak ayarlar yalnızca environment variable üzerinden akar.
- Her iki aracın kapsamı ayrı ADR ile açıklanır. Bu ADR'ler Compose ve Aspire adımlarından
  (0.5, 0.6) önce yazılır.

### Frontend
React + TypeScript uygulaması (`web/`) M13'e ertelenmez. İlk çalışan API (Identity ve Tenancy,
M1) tamamlandıktan sonra erken milestone'da (M2) temel shell, routing ve API bağlantısı kurulur.
Gelişmiş doküman, chat, incident ve approval ekranları sonraki UI milestone'larında yapılır
(bkz. `docs/progress/roadmap.md`).

## AI özellik politikası
Roadmap'teki 50 AI özelliği aday listesidir, zorunlu kodlama listesi değildir. Her özellik
uygulanmadan önce gerçek kullanım değeri, güvenlik riski, bakım maliyeti ve ölçülebilir çıktısı
değerlendirilir. Değer sağlamayan özellik için ADR ile `Not implemented` kararı verilebilir.
Uygulanan her özellik için `docs/ai-features/` altında (İngilizce) şu bilgiler tutulur: neden
kullanıldığı, çözdüğü problem, alternatifi, maliyet etkisi, güvenlik riski, test yöntemi,
LinkedIn'de gösterilebilecek teknik çıktı.

## Paket politikası
- Paket kurmadan önce resmi ve güncel dokümantasyon kontrol edilir.
- Preview paketler yalnızca teknoloji göstermek için kullanılmaz. Kararlı çözüm yeterliyse
  kararlı çözüm önerilir.
- Preview gerekiyorsa: preview olduğu belirtilir, neden gerektiği açıklanır, kararlı alternatif
  sunulur, onay beklenir.

## Teknoloji yığını
.NET 10 LTS, C# 14, ASP.NET Core Web API, React + TypeScript, PostgreSQL + pgvector,
EF Core (gerektiğinde Dapper), Redis, RabbitMQ, MinIO/S3, Docker Compose, .NET Aspire,
Serilog, Seq, OpenTelemetry, Prometheus, Grafana, Tempo, xUnit, Testcontainers, Playwright,
GitHub Actions. AI: Microsoft.Extensions.AI, DataIngestion, VectorData, AI.Evaluation,
Microsoft Agent Framework, MCP, OpenAI/Azure OpenAI, local model desteği. Paketlerin
kararlı/preview durumu kurulumdan önce NuGet ve resmi dokümanlardan doğrulanır.

## Kod standartları
.NET 10, C# 14, nullable enabled, warnings as errors, `async` metotlarda `CancellationToken`,
constructor injection, hata yanıtları ProblemDetails, yapılandırılmış Serilog logları (PII ve
secret loglanmaz), EF Core varsayılan, Dapper yalnızca ölçülmüş ihtiyaçta. Yorumlar yalnızca
"neden"i açıklar. Çevredeki kodun stiline uyulur.

## Test kuralları
Unit, integration (Testcontainers), architecture, tenant isolation, authorization,
outbox/idempotency, retrieval, evaluation, tool güvenliği, prompt injection, Playwright E2E,
load test ve CI build/test. Her milestone ölçülebilir kabul kriterine sahiptir. Kod içeren bir
adım, test çalıştırılmadan "bitti" sayılmaz. Henüz test projesi olmayan veya yalnızca
dokümantasyon içeren adımlarda bu durum raporda açıkça belirtilir ve doğrulama geri okuma ile
yapılır. Başarısız ve atlanan testler raporda açıkça belirtilir.

## Secret yönetimi
API key, parola, token, gerçek connection string, client secret ve sertifika parolası
`appsettings.json` içine yazılmaz. Geliştirmede .NET User Secrets, environment variables veya
güvenli secret manager kullanılır. `appsettings.json` yalnızca güvenli placeholder ve secret
olmayan ayarlar içerir. Anahtar sohbette istenmez; kullanıcıya anahtarın nereden alınacağı,
`dotnet user-secrets set` komutu ve uygulamanın nasıl okuyacağı gösterilir, değeri kullanıcı
kendi terminalinde girer.

`.gitignore` içinde secret kalıpları bulunmalıdır (`.env`, `*.user`, `secrets.json`,
`appsettings.*.local.json`, sertifika ve anahtar dosyaları). Commit öncesi diff, secret
sızıntısı açısından gözden geçirilir.

## Git kuralları
- Ana branch adı `main`. Küçük işler doğrudan `main`e, büyük işler feature branch ve PR ile gider.
- Mevcut kullanıcı değişiklikleri silinmez. Destructive Git komutu kullanılmaz.
- Commit öncesi: kapsam ve staged diff kontrolü, secret taraması, ilgili build ve testler. Yalnızca ilgili
  dosyalar stage edilir. Push sonrası uzak commit eşleşmesi doğrulanır.
- Sürümleme SemVer: `v0.1.0` ilk çalışan ve test edilmiş demo. Her commit release değildir.
- **Commit mesaj formatı: Conventional Commits, İngilizce.** Kullanılan türler: `feat:`, `fix:`,
  `docs:`, `test:`, `refactor:`, `build:`, `chore:`. Örnek: `docs: add project roadmap`.
- **Commit trailer'ı yok:** Kullanıcının açık onayı olmadıkça commit mesajlarına AI veya başka kişi
  adına `Co-Authored-By`, `Signed-off-by` ya da başka bir trailer eklenmez. Kullanıcının verdiği
  mesaj olduğu gibi kullanılır; gövde veya ek satır eklenmez. Bu kural, araçların varsayılan
  attribution eklentilerinden önceliklidir.
