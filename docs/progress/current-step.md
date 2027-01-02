# Güncel Durum

## Açık milestone
**M0 — Foundation** (tüm milestone listesi: `docs/progress/roadmap.md`)

## Son tamamlanan adımlar
- **0.1** CLAUDE.md ve docs iskeleti (tamamlandı)
- **0.1b** Dokümantasyon düzeltmeleri, roadmap, ortam bilgisi ve kararlar (tamamlandı)
- **0.2a** Git başlatma: `git init -b main`, `.gitignore`, `.gitattributes` (tamamlandı)
- **0.2b** .NET 10 SDK kurulumu: kullanıcı kurdu, salt okunur doğrulama yapıldı (tamamlandı)
- **0.2c** Solution iskeleti: `OpsMind.slnx`, `global.json`, ortak build dosyaları, 3 boş proje (tamamlandı)
- **0.2d** İlk yerel commit: repository-local noreply kimliği ayarlandı, 15 dosya tek commit'te toplandı
  (`chore: initialize OpsMind solution foundation`) (tamamlandı)
- **0.2e** İlk commit temizliği: commit mesajındaki `Co-Authored-By` satırı kaldırıldı ve bu doküman
  güncellemeleri, ikinci commit oluşturulmadan root commit `--amend` ile birleştirildi (tamamlandı)
- **0.2f** GitHub remote ve ilk push: `origin` = `https://github.com/emnakyz/OpsMind.git` (Private),
  `main` → `origin/main` takibi, 1 commit gönderildi (tamamlandı)
- **0.3** Architecture test: `tests/OpsMind.ArchitectureTests` (xunit.v3 + ArchUnitNET), NuGet Audit
  politikası, MTP runner, assembly marker sınıfları. Restore/build/test başarılı: 6 test, 6 başarılı.
  Düzeltme sonrası Debug ve Release'te 6/6 test başarılı, iki build 0 uyarı/0 hata.
  Commit `a2306e8` (`test: add architecture tests for module boundaries`) ile `main` branch'ine commit
  edildi ve GitHub'a push edildi (`main` = `origin/main`)
- **0.3b** Doküman senkronu ve skill hazırlığı: `/opsmind-step` project skill'i
  (`.claude/skills/opsmind-step/SKILL.md`) oluşturuldu ve doğrulandı (frontmatter geçerli,
  `disable-model-invocation: true`, `/opsmind-step durum` çalıştı). Bu doküman gerçek duruma göre
  güncellendi. Skill dosyası ve doküman güncellemesi `main` branch'ine commit edilip push edildi
  (`chore: add opsmind-step skill and sync progress docs`)
- **0.3c** Ürün mimarisi ve yol haritası (yalnızca doküman): beş ADR (0001–0005, hepsi `Accepted`),
  `docs/adr/README.md` indeksi ve `docs/progress/roadmap.md` (M0–M20, kabul kriterleri ve bağımlılıklar).
  Kod, paket ve altyapı değişmedi (tamamlandı)
- **Çalışma modeli** (2026-12-28): otonom geliştirme kuralları (`CLAUDE.md`), `eng/env.ps1` H diski
  yönlendirmesi ve `AGENT_DASHBOARD.html` paneli eklendi (tamamlandı)

## Sıradaki iş
v0.1.0 demo yolu (`roadmap.md`, D1–D6). Tamamlanan: **D1** (API host, Serilog, OpenAPI), **D2** (Incidents modülü),
**D3** (Incident API'si), **D5** (CI). **D4** (Incident Replay web ekranı). **D7** (Türkçe varsayılan,
İngilizce tam destek), **D8** (vitrin hazırlığı). **D9** (public yayın) ve **D6** (`v0.1.0`, 2026-12-28).
Demo yolu tamamlandı. **M1 Identity ve Tenancy** (ADR 0007) PR 5 ile birleştirildi (2026-12-29).
**M3** (yerel dil modeliyle denetlenmiş yanıtlar, ADR 0008) PR 6 ile birleştirildi.
**M4** (belge yükleme, ADR 0009) PR 7 ile birleştirildi.
**M5** (belgelerde arama, ADR 0010; BGE-M3 yalnızca H diskinde) tamamlandı; ölçüm: `docs/ai-features/hybrid-search.md`.
**M6** (belgelerden kaynaklı yanıtlar, ADR 0011) tamamlandı; ölçüm: `docs/ai-features/answers-from-documents.md`.
**M7** (belge ve soru ekranları) tamamlandı.
`v0.2.0` 2027-01-02 tarihinde yayımlandı (GitHub sürümü ve GHCR imajı).
**M8** (kalite ölçümü, ADR 0012) tamamlandı: yanıtlar yerelde kaydedilir, CI puanlar ve uyarır. Sonuç: `docs/ai-features/answers-from-documents.md`.
**M9** (destek talebi, sınıflandırma ve denetlenen çözüm planı, ADR 0013) tamamlandı; yalnızca API, ekranı M11'de. Plan deneysel: 7 planın 4'ü eksiksiz (yeni taleplerde 4'te 1), hedef %80. Ölçüm: `docs/ai-features/support-requests.md`.
Sıradaki: **M10** (onaylı tool çağrıları). Denenmedi: gerçek modelle cevap ekranı, Microsoft Word'ün kendisinin kaydettiği bir dosya.
Gerçek bir PDF ve bir DOCX ile yükleme ve arama denendi, çalıştı.

## Kullanıcı onayı bekleyenler

## Alınan kararlar
| Konu | Karar |
|---|---|
| Solution adı / root namespace | `OpsMind` / `OpsMind` |
| Repository kökü | `H:\PROJECTS_CLAUDE\OpsMindAI` |
| Klasör düzeni | `src/`, `tests/`, `docs/`, `web/`, `deploy/` |
| Ana branch | `main` |
| Solution formatı | `.slnx` |
| Modül stratejisi | Modül başına tek proje. Ayrı Contracts projesi yalnızca gerçek ihtiyaçta, ADR ile |
| İlk iskelet projeleri | `OpsMind.BuildingBlocks`, `OpsMind.Modules.Identity`, `OpsMind.Modules.Tenancy`. Diğer modüller ilgili milestone başlayınca eklenir |
| Commit formatı | Conventional Commits, İngilizce (`feat`, `fix`, `docs`, `test`, `refactor`, `build`, `chore`) |
| İngilizce belgeler | Kod, commit, kök README, ADR, `docs/ai-features/`, teknik portföy belgeleri |
| Türkçe belgeler | `CLAUDE.md`, `docs/progress/`, `docs/learning/`, kullanıcıya açıklamalar |
| Aspire | Yalnızca geliştirme ortamı orkestrasyonu ve gözlemlenebilirlik |
| Docker Compose | IDE'den bağımsız taşınabilir çalıştırma, demo/deployment. Aynı servis tanımı Aspire ile tekrarlanmaz; ayrı ADR'ler |
| React iskeleti | İlk çalışan API (M1) sonrası M2'de: shell, routing, API bağlantısı |
| 50 AI özelliği | Aday liste; değer/risk/maliyet değerlendirmesi sonrası, ADR ile `Not implemented` da olabilir |
| Onaylı paketler (2026-12-28) | `Serilog.AspNetCore` 10.0.0, `Microsoft.AspNetCore.OpenApi` 10.0.16, `react`/`react-dom` 19.3.1, `vite` 8.4.6, `@vitejs/plugin-react` 6.4.0, `typescript` 7.1.2, `@types/react` 19.3.4, `@types/react-dom` 19.3.0, `@playwright/test` 1.66.1 |
| Lisans ve yayın | 2026-12-28: kullanıcı mevcut repoyu public yapmayı ve Apache-2.0 lisansını onayladı |
| Telemetri | `eng/env.ps1` .NET CLI ve MTP telemetrisini süreç seviyesinde kapatır, HTTPS geliştirme sertifikası üretimini engeller |
| IDE | .NET 10 için Visual Studio 2022 resmi olarak yeterli değil. Başlangıçta Claude Code + .NET CLI; VS 2026 veya alternatif IDE ayrıca değerlendirilecek |
| Node | Kurulu Node 20.19 seçilen Vite 8 sürümünün gereksinimini karşılıyor; demo için yükseltme yok |
| .NET 10 SDK | Kuruldu (10.0.401; runtime 10.0.12: NETCore, AspNetCore, WindowsDesktop) |
| `global.json` | SDK `10.0.401`, `rollForward: latestPatch`, `allowPrerelease: false` |
| `Directory.Build.props` (kök) | `net10.0`, `LangVersion 14.0`, `Nullable enable`, `ImplicitUsings enable`, `TreatWarningsAsErrors true`, `AnalysisLevel latest`, `EnforceCodeStyleInBuild true`. `AnalysisMode` varsayılan; `Recommended`/`All` kod artınca ayrı adımda değerlendirilecek |
| `Directory.Packages.props` | Merkezi paket yönetimi açık (`ManagePackageVersionsCentrally`); henüz `PackageVersion` yok |
| `.editorconfig` | file-scoped namespace, `using` dışarıda, private alan `_camelCase`, private const PascalCase (hepsi `warning`). Satır sonu tanımlanmadı, `.gitattributes` yönetir |
| Proje düzeni | `src/OpsMind.BuildingBlocks/`, `src/Modules/OpsMind.Modules.Identity/`, `src/Modules/OpsMind.Modules.Tenancy/`. Identity ve Tenancy yalnızca BuildingBlocks'a referans verir; birbirlerine vermez |
| Git kimliği | Global Git ayarları (`~/.gitconfig`) değiştirilmedi. Bu repository için repository-local kimlik tanımlandı: `Emin Akyüz` / `85074556+emnakyz@users.noreply.github.com` (GitHub `noreply` adresi seçildi; kişisel e-posta commit'lere yazılmaz). Commit author ve committer yalnızca bu kimliktir |
| Commit trailer'ları | Açık onay olmadıkça commit mesajlarına AI veya başka kişi adına `Co-Authored-By`, `Signed-off-by` ya da başka trailer eklenmez. Commit mesajı tek satırdır (Conventional Commits) |
| Test yığını (0.3) | `xunit.v3` 4.0.1 (Microsoft.Testing.Platform v2) ve `TngTech.ArchUnitNET.xUnitV3` 0.13.4. Hepsi stable, deprecated değil, güvenlik kaydı yok (NuGet metadata ve vulnerability DB ile doğrulandı). `xunit` v2 deprecated olduğu için seçilmedi. VSTest paketleri (`xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`) kullanılmıyor |
| Test runner | `global.json` içinde `"test": { "runner": "Microsoft.Testing.Platform" }`. MTP modunda tüm test projeleri MTP kullanmalı |
| NuGet Audit | `Directory.Build.props`: `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=low`. `TreatWarningsAsErrors` ile `NU1900`–`NU1905` hata olur (fail-closed). Bu kodlar `NoWarn`/`WarningsNotAsErrors`/`NuGetAuditSuppress` ile bastırılmaz; gerekirse ADR ve kullanıcı onayı |
| Assembly marker | Her üretim projesinde (`src/OpsMind.BuildingBlocks`, `src/Modules/OpsMind.Modules.Identity`, `src/Modules/OpsMind.Modules.Tenancy`) kendi namespace'i altında boş `public static class AssemblyMarker;` (`AssemblyMarker.cs`). `InternalsVisibleTo` yalnızca bir modülün kendi test projesine verilir (ilk kullanım: Incidents); üretim `.csproj` dosyalarında test projesine özel ayar yoktur. Testler assembly'leri bu public marker türleri üzerinden yükler; boş assembly'de tip bulunmasını sağlar |
| Mimari kurallar (0.3) | 6 test = 6 kural: BuildingBlocks→Modules yok; Identity→Tenancy yok; Tenancy→Identity yok; döngü yok (assembly referans grafiği üzerinde DFS); modüller yalnızca BuildingBlocks'a bağlı; testler sahte biçimde başarılı olamaz (assembly kümesi solution ile eşit, her assembly tip içerir, kural motoru ihlali bulur ve boş seçimde başarısız olur, DFS sentetik döngüyü bulur). Her kural iki bağımsız katmanda doğrulanır: (1) referans grafiği (csproj ProjectReference + assembly metadata), (2) ArchUnitNET kalıtım/arayüz kuralı `NotBeAssignableTo` |
| Debug ve Release | Architecture testleri Debug ve Release'te aynı şekilde çalışır (her ikisinde 6/6). ArchUnitNET açık hatası #498 yalnızca `NotDependOnAny` değerlendirmesini etkiler: optimize edilmiş derlemede `async` metot gövdesindeki bağımlılıklar mimariden kayboluyor. Bu yüzden `NotDependOnAny` kullanılmaz. Senkron gövde bağımlılığı ve `NotBeAssignableTo` Debug/Release'te aynı sonucu verir (scratchpad deneyiyle doğrulandı). `async` gövdedeki kullanım assembly metadata referansı ve csproj `ProjectReference` ile yakalanır. Kasıtlı ihlal denemesinde (scratchpad kopyası) iki yapılandırmada da aynı 2 test kırmızı oldu. Koşullu, atlanan veya yapılandırmaya özel test yok; CI'ın Debug'a zorlanması gerekmez |
| `.gitignore` | .NET şablonu + proje kalıpları (secret, sertifika/anahtar dahil `*.snk`, frontend, test, Docker volume, model, Claude Code yerel dosyaları). `.env.example`, `appsettings.json` ve kök `CLAUDE.md` izlenir. `.vscode/` yalnızca `settings`, `extensions`, `launch`, `tasks` JSON dosyaları izlenir |
| `.gitattributes` | `* text=auto`; `.sh`, `.ps1`, `Dockerfile*`, `.yml`, `.yaml` için `eol=lf`; `.bat`, `.cmd` için `eol=crlf`; binary listesi. `.sln` için CRLF kuralı yok (`.slnx` kullanılacak) |
| Ürün mimarisi (ADR 0001–0005, `Accepted`) | Modular monolith + iki background worker (0001); Aspire yalnız yerel orchestration/service discovery/observability, Docker Compose taşınabilir altyapı ve container çalıştırma, tekrar yok (0002); React + TypeScript ve SSE streaming, WebSocket/SignalR seçilmedi (0003); RAG (chunking, embeddings/vector search, reranking, evaluation) ve RabbitMQ ile arka plan indeksleme (0004); Azure Container Apps, GitHub Actions, SonarQube Cloud Free (0005). Seçilmeyenler her ADR'nin "Not decided here" bölümünde |
| SonarQube | SonarQube Cloud Free. Self-hosted Community Build ve üçüncü taraf branch plugin'i kullanılmaz. Özel repo sınırı (kullanıcının belirttiği ~50 bin LOC) veya plan yetersizliğinde ADR yeniden değerlendirilir; plan koşulları 0.8'de resmî kaynaktan doğrulanır |
| Roadmap sırası | M0 kalan adımlar → M1 Identity/Tenancy → M2 React shell → AI/ingestion/retrieval. Azure deployment ayrı milestone (M20), kontrollü agent workflow M9–M10 |

## Ortam durumu (0.2c sonrası, 2026-09-29)
| Araç | Sürüm | Sınıf |
|---|---|---|
| .NET SDK | 10.0.401 (yanında 3.1.426, 5.0.408, 9.0.318). Bu repoda `global.json` ile 10.0.401'e sabit | Hazır |
| Aspire workload | Eski VS workload 8.2.2 | Güncellenmesi gerekiyor, şimdilik engel değil (0.6'da doğrulanacak) |
| Node | v20.19.6 | Demo için yeterli |
| npm | 10.8.2 | Hazır, Node ile birlikte güncellenecek |
| Git | 2.45.1.windows.1 | Hazır (repository 0.2a'da başlatıldı, `main`, `origin` = GitHub Private repo, ilk commit push edildi) |
| Docker CLI | 29.8.0 | Hazır (daemon durumu doğrulanmadı, 0.5 öncesi `docker info` ile bakılacak) |
| Docker Compose | v5.5.1 | Hazır |

## M0 adım planı
- [x] 0.1 CLAUDE.md ve docs iskeleti
- [x] 0.1b Dokümantasyon düzeltmeleri ve roadmap
- [x] 0.2a Git başlatma (`git init -b main`, `.gitignore`, `.gitattributes`)
- [x] 0.2b .NET 10 SDK kurulumu (kullanıcı yaptı, doğrulandı)
- [x] 0.2c Solution iskeleti (`OpsMind.slnx`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, 3 proje)
- [x] 0.2d İlk yerel commit (checkpoint): `chore: initialize OpsMind solution foundation`
- [x] 0.2e İlk commit temizliği (trailer kaldırıldı, tek `--amend`)
- [x] 0.2f GitHub remote ve ilk push
- [x] 0.3 Architecture test (modül sınırları): Debug/Release 6/6 test başarılı, `a2306e8` ile commit ve push edildi
- [x] 0.3b Doküman senkronu ve `/opsmind-step` skill hazırlığı (commit ve push edildi)
- [x] 0.3c Ürün mimarisi ve yol haritası: ADR 0001–0005 ve roadmap
- [x] 0.4 API host, Serilog, OpenAPI, health endpoint'leri
- [ ] 0.5 Docker Compose: PostgreSQL/pgvector hazır (`deploy/compose.yml`); Redis, RabbitMQ, MinIO ve Seq ihtiyaç doğunca
- [ ] 0.6 Aspire AppHost ve OpenTelemetry (önce ADR)
- [x] 0.7 Testcontainers ile ilk integration test (M1 oturum testleri)
- [x] 0.8 GitHub Actions CI (SonarQube Cloud hariç; hesap ve token gerektirir)
- [ ] 0.9 M0 kabul doğrulaması

## Açık konular
- Docker daemon'ı kapalı. İmaj deposu C ve D diskinde (2026-12-28 kontrolü), disk politikasına uymuyor.
- **Ürün yönü** ADR 0001–0005 ve `roadmap.md` olarak kaydedildi (0.3c). Henüz uygulanmış bir şey yok:
  Aspire, Docker, React, RabbitMQ, Azure ve SonarQube ilgili adım/milestone başlayınca eklenir.
  Seçilmeyen ayrıntılar (AI sağlayıcısı, algoritmalar, Azure yönetilen servis ürünleri, bölge, IaC,
  modüller arası iletişim, web istemcisi araçları, gözlemlenebilirlik backend seti) `roadmap.md`
  "Açık kararlar" tablosunda, ilgili adımda sorulmak üzere listelenmiştir.
- NuGet Audit politikası fail-closed: ağ yokken paket içeren restore `NU1900` ile başarısız olabilir.
  Çevrimdışı çalışma gerekirse ayrı karar (kod bastırılmadan) alınacak.
- 0.3 doğrulaması sırasında kümedeki iki geçişli paketin (`Microsoft.ApplicationInsights` 2.23.0,
  `Microsoft.Bcl.AsyncInterfaces` 6.0.0) deprecated durumu NuGet registration uç noktasından alınamadı
  (404). Güvenlik kaydı yok. 24 paketlik gerçek çözüm kümesinin geri kalanı deprecated değil.
- Test komutu sözdizimi: `dotnet test OpsMind.slnx --no-restore` MTP modunda çalıştı (6 test).
- SDK 10'un ilk çalıştırması (0.2c dry-run sırasında) kullanıcı hesabında bir ASP.NET Core HTTPS
  geliştirme sertifikası oluşturdu ve telemetri bildirimini gösterdi. Sertifika güvenilir kılınmadı
  (`dotnet dev-certs https --trust` çalıştırılmadı).
- Bu repo Visual Studio 2022 ile derlenmez (`global.json` SDK 10'a sabit); kayıtlı IDE kararıyla uyumlu.
- İlk commit `chore: initialize OpsMind solution foundation` GitHub'a (Private `emnakyz/OpsMind`)
  push edildi. Bu ilk commit'in hash'i yazılmaz (amend ile yeniden yazılmıştı). 0.3 çıktıları
  `a2306e8` ile commit ve push edildi.
- Git ortam notu: `core.autocrlf=true` ve `init.defaultBranch=master` Git'in sistem
  `gitconfig` dosyasından geliyor (`C:/Program Files/Git/etc/gitconfig`), kullanıcı dosyasından değil.
  Repo `git init -b main` ile başlatıldı, bu ayarlara dokunulmadı.
