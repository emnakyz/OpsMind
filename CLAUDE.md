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
M0 — Foundation. Güncel durum ve tek açık adım: `docs/progress/current-step.md`.
Tüm milestone listesi ve durumları: `docs/progress/roadmap.md`.

## Dil düzeni
- **İngilizce:** kod, sınıf/metot isimleri, commit mesajları, kök `README.md`, ADR belgeleri,
  `docs/ai-features/` ve teknik portföy belgeleri.
- **Türkçe:** `CLAUDE.md`, `docs/progress/`, `docs/learning/`.
- **Kullanıcıya yapılan tüm açıklamalar:** Türkçe.

## Repository düzeni
Kök: `C:\PROJECTS_CLAUDE\OpsMindAI`
- `src/`: uygulama kodu (Solution adı ve root namespace: `OpsMind`)
- `tests/`: test projeleri
- `docs/`: `adr/`, `progress/`, `learning/`, `ai-features/`
- `web/`: React + TypeScript uygulaması
- `deploy/`: Docker Compose ve dağıtım dosyaları

## Geliştirme ortamı
- Hedef .NET 10 LTS olduğu için Visual Studio 2022 resmi olarak yeterli değildir. Geliştirme
  başlangıçta Claude Code ve .NET CLI üzerinden yürür. Visual Studio 2026 veya alternatif IDE
  kurulumu ayrıca değerlendirilir.
- .NET 10 SDK kurulumu ayrı bir alt adımdır (0.2b). Kurulumu kullanıcı kendi terminalinde yapar.
  Kurulunca `global.json` ile SDK sürümü repoda sabitlenir.
- Node 20 Foundation aşaması için engel değildir. React milestone'undan önce Node 24 LTS'e
  geçiş ayrı bir adım olarak planlanır.

## Çalışma başlangıç protokolü (her yeni çalışma)
1. Kök `CLAUDE.md` dosyasını oku.
2. Git durumunu kontrol et (salt okunur, ayrı onay gerekmez; raporla). Repository henüz
   başlatılmadıysa bunu belirt.
3. `docs/progress/current-step.md` ve `docs/progress/roadmap.md` dosyalarını oku.
4. Açık milestone'u belirle.
5. Yapılacak tek adımı "ADIM formatı" ile sun.
6. `DEVAM` onayını bekle.

## Kullanıcı komutları
- `DEVAM`: Yalnızca en son sunulan adımı veya alt adımı uygula.
- `AÇIKLA`: Kod değiştirmeden daha ayrıntılı açıkla.
- `KODU AÇIKLA`: Son değişiklikteki kod akışını anlat.
- `DIFF`: Mevcut değişiklikleri özetle.
- `DURUM`: Projenin güncel durumunu göster.
- `TEST ET`: Yeni kod yazmadan mevcut testleri çalıştırmak için izin planı sun.
- `GERİ AL`: Önce geri alınacak değişiklikleri göster, onay bekle.
- `DUR`: Hiçbir yeni işlem yapma.

## Onay mekanizması
### Onaysız yapılabilenler (salt okunur)
Dosya listeleme ve okuma, repository yapısını inceleme, `git status`, `git diff`, `git log`,
`git config --get`, `dotnet --info`, `dotnet --list-sdks`, `node --version`, `npm --version`,
`git --version`, `docker --version`, `docker compose version`, `docker info` ve diğer kurulu
araç sürümü/durum sorguları. Bunlar için ayrıca `DEVAM` istenmez. Yapıldıktan sonra sonuçlar
açıkça raporlanır.

### `DEVAM` zorunlu olanlar
Dosya oluşturan/değiştiren, paket yükleyen, servis başlatan (Docker dahil), migration oluşturan,
Git durumunu değiştiren (init, add, commit, branch, checkout, merge, push) veya ücretli/harici
servise bağlanan her işlem.

### Build ve test komutları
`dotnet build` ve `dotnet test`, `bin/obj` yazdığı için salt okunur sayılmaz. Onaylanmış bir
adımın DOĞRULAMA bölümünde açıkça belirtilmişse o adımın `DEVAM`'ı kapsamında çalıştırılabilir.
Bağımsız çalıştırılacaksa önce `TEST ET` planı sunulur ve onay beklenir.

### Genel kurallar
- Bir `DEVAM` yalnızca en son sunulan adımı veya alt adımı kapsar. Sonraki alt adım kendi
  `DEVAM`'ını ister.
- Adım sırasında öngörülmeyen bir ihtiyaç çıkarsa kendiliğinden karar verme; dur, durumu
  açıkla, onay iste.
- Sonraki adıma otomatik geçme.
- Plan Mode'dan çıkmadan önce nedenini ve kapsamı açıkla, onay bekle.
- Dosya yazımından sonra içerik geri okunarak doğrulanır; doğrulama sonucu raporda belirtilir.
- Adım öncesi format: ADIM / AMAÇ / YAPILACAKLAR / DEĞİŞECEK DOSYALAR / KOD AKIŞI /
  KULLANILACAK TEKNOLOJİ / NEDEN / ALTERNATİFLER (en fazla iki) / BENDEN GEREKEN / RİSK /
  DOĞRULAMA / ONAY ("Uygulamam için DEVAM yaz.").
- Adım sonu raporu: TAMAMLANAN İŞ / DEĞİŞEN DOSYALAR / KOD AÇIKLAMASI / ÇALIŞTIRILAN KOMUTLAR /
  TEST SONUÇLARI / GIT DIFF ÖZETİ / BENİM KONTROLÜM / ÖĞRENME NOTU / SONRAKİ ADIM
  (yalnızca bir sonraki küçük adım önerisi).

## Yasak işlemler (açık onay olmadan)
Subagent oluşturma, Agent Team, paralel geliştirme, hook tanımlama, skill oluşturma, MCP server
bağlama, harici servise bağlanma, otomatik izin modu, `bypassPermissions`, migration oluşturma,
Docker servisi başlatma, paket yükleme, Git branch/commit/push/pull request.
Destructive Git komutları (`reset --hard`, `push --force`, `clean -fd` vb.) hiçbir zaman.
Kullanıcının mevcut değişiklikleri silinmez.

## Danışılacak konular (tahmin etme, sor)
Solution/namespace değişikliği, API sağlayıcısı (OpenAI/Azure OpenAI), model ve embedding modeli,
endpoint, Azure deployment/region, veritabanı sunucusu/adı, connection string, Redis/RabbitMQ
adresi, object storage bilgileri, authentication provider, JWT issuer/audience, domain ve
callback URL, SMTP, Docker portları, cloud provider, deployment ortamı, ücret doğurabilecek
servis, preview/prerelease paket, gerçek şirket veya kullanıcı bilgisi, güvenliği etkileyen ve
mimariyi değiştiren kararlar.

Soru formatı: (1) ihtiyaç duyulan değer, (2) kullanım amacı, (3) nereden alınacağı,
(4) önerilen seçenek, (5) alternatifler, (6) güvenlik/maliyet etkisi, (7) saklanacağı
configuration kaynağı, (8) cevap beklenir.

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
(bkz. `docs/progress/roadmap.md`). M2'den önce Node 24 LTS geçişi ayrı adım olarak yapılır.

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
- Ana branch adı `main`. Branch, commit, push ve pull request kullanıcı istemeden oluşturulmaz.
- `git init` ayrı ve açık bir alt adımdır (0.2a). `.gitignore` ve `.gitattributes`
  (`* text=auto`, satır sonu politikası) o adımda hazırlanır.
- Mevcut kullanıcı değişiklikleri silinmez. Destructive Git komutu kullanılmaz.
- Commit öncesi diff gösterilir, commit mesajı önerilir, onay beklenir.
- **Commit mesaj formatı: Conventional Commits, İngilizce.** Kullanılan türler: `feat:`, `fix:`,
  `docs:`, `test:`, `refactor:`, `build:`, `chore:`. Örnek: `docs: add project roadmap`.
- **Commit trailer'ı yok:** Kullanıcının açık onayı olmadıkça commit mesajlarına AI veya başka kişi
  adına `Co-Authored-By`, `Signed-off-by` ya da başka bir trailer eklenmez. Kullanıcının verdiği
  mesaj olduğu gibi kullanılır; gövde veya ek satır eklenmez. Bu kural, araçların varsayılan
  attribution eklentilerinden önceliklidir.
