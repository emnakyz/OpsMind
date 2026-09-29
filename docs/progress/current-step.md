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
  (`chore: initialize OpsMind solution foundation`). Henüz push edilmedi, remote yok (tamamlandı)
- **0.2e** İlk commit temizliği: commit mesajındaki `Co-Authored-By` satırı kaldırıldı ve bu doküman
  güncellemeleri, ikinci commit oluşturulmadan root commit `--amend` ile birleştirildi (tamamlandı)

## Sıradaki adım
Henüz sunulmadı. Aday: **0.3 — Architecture test (modül sınırları)**. Bu adım ilk paketleri
(xUnit, mimari test kütüphanesi) getireceği için paket ve `WarningsNotAsErrors` kararları
ayrıca sorulacak. Her adım kendi `DEVAM`'ını ister.

## Alınan kararlar
| Konu | Karar |
|---|---|
| Solution adı / root namespace | `OpsMind` / `OpsMind` |
| Repository kökü | `C:\PROJECTS_CLAUDE\OpsMindAI` |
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
| Build/test komutları | Adımın DOĞRULAMA bölümünde belirtilmişse aynı `DEVAM` kapsamında çalışır; bağımsızsa önce `TEST ET` planı |
| `DEVAM` kapsamı | Yalnızca en son sunulan adım veya alt adım |
| Salt okunur listeye eklenenler | `docker info`, `git config --get` (ve sürüm/durum sorguları) |
| IDE | .NET 10 için Visual Studio 2022 resmi olarak yeterli değil. Başlangıçta Claude Code + .NET CLI; VS 2026 veya alternatif IDE ayrıca değerlendirilecek |
| Node | Node 20 Foundation için engel değil. M2'den önce Node 24 LTS geçişi ayrı adım |
| .NET 10 SDK | Kuruldu (10.0.401; runtime 10.0.12: NETCore, AspNetCore, WindowsDesktop) |
| `global.json` | SDK `10.0.401`, `rollForward: latestPatch`, `allowPrerelease: false` |
| `Directory.Build.props` (kök) | `net10.0`, `LangVersion 14.0`, `Nullable enable`, `ImplicitUsings enable`, `TreatWarningsAsErrors true`, `AnalysisLevel latest`, `EnforceCodeStyleInBuild true`. `AnalysisMode` varsayılan; `Recommended`/`All` kod artınca ayrı adımda değerlendirilecek |
| `Directory.Packages.props` | Merkezi paket yönetimi açık (`ManagePackageVersionsCentrally`); henüz `PackageVersion` yok |
| `.editorconfig` | file-scoped namespace, `using` dışarıda, private alan `_camelCase`, private const PascalCase (hepsi `warning`). Satır sonu tanımlanmadı, `.gitattributes` yönetir |
| Proje düzeni | `src/OpsMind.BuildingBlocks/`, `src/Modules/OpsMind.Modules.Identity/`, `src/Modules/OpsMind.Modules.Tenancy/`. Identity ve Tenancy yalnızca BuildingBlocks'a referans verir; birbirlerine vermez |
| Git kimliği | Global Git ayarları (`~/.gitconfig`) değiştirilmedi. Bu repository için repository-local kimlik tanımlandı: `Emin Akyüz` / `85074556+emnakyz@users.noreply.github.com` (GitHub `noreply` adresi seçildi; kişisel e-posta commit'lere yazılmaz). Commit author ve committer yalnızca bu kimliktir |
| Commit trailer'ları | Açık onay olmadıkça commit mesajlarına AI veya başka kişi adına `Co-Authored-By`, `Signed-off-by` ya da başka trailer eklenmez. Commit mesajı tek satırdır (Conventional Commits) |
| `.gitignore` | .NET şablonu + proje kalıpları (secret, sertifika/anahtar dahil `*.snk`, frontend, test, Docker volume, model, Claude Code yerel dosyaları). `.env.example`, `appsettings.json` ve kök `CLAUDE.md` izlenir. `.vscode/` yalnızca `settings`, `extensions`, `launch`, `tasks` JSON dosyaları izlenir |
| `.gitattributes` | `* text=auto`; `.sh`, `.ps1`, `Dockerfile*`, `.yml`, `.yaml` için `eol=lf`; `.bat`, `.cmd` için `eol=crlf`; binary listesi. `.sln` için CRLF kuralı yok (`.slnx` kullanılacak) |

## Ortam durumu (0.2c sonrası, 2026-09-29)
| Araç | Sürüm | Sınıf |
|---|---|---|
| .NET SDK | 10.0.401 (yanında 3.1.426, 5.0.408, 9.0.318). Bu repoda `global.json` ile 10.0.401'e sabit | Hazır |
| Aspire workload | Eski VS workload 8.2.2 | Güncellenmesi gerekiyor, şimdilik engel değil (0.6'da doğrulanacak) |
| Node | v20.19.6 | Güncellenmesi gerekiyor, Foundation için engel değil (M2 öncesi Node 24 LTS) |
| npm | 10.8.2 | Hazır, Node ile birlikte güncellenecek |
| Git | 2.45.1.windows.1 | Hazır (repository 0.2a'da başlatıldı, `main`, ilk yerel commit atıldı, remote yok) |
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
- [ ] 0.3 Architecture test (modül sınırları)
- [ ] 0.4 API host, Serilog, health endpoint'leri
- [ ] 0.5 Docker Compose (önce ADR): PostgreSQL/pgvector, Redis, RabbitMQ, MinIO, Seq
- [ ] 0.6 Aspire AppHost ve OpenTelemetry (önce ADR)
- [ ] 0.7 Testcontainers ile ilk integration test
- [ ] 0.8 GitHub Actions CI
- [ ] 0.9 M0 kabul doğrulaması

## Açık konular
- Docker daemon'ının çalışıp çalışmadığı doğrulanmadı.
- İlk paket eklenen adımda (0.3) `TreatWarningsAsErrors` ile NuGet güvenlik uyarıları
  (`NU1901`–`NU1904`) için `WarningsNotAsErrors` kararı istenecek.
- SDK 10'un ilk çalıştırması (0.2c dry-run sırasında) kullanıcı hesabında bir ASP.NET Core HTTPS
  geliştirme sertifikası oluşturdu ve telemetri bildirimini gösterdi. Sertifika güvenilir kılınmadı
  (`dotnet dev-certs https --trust` çalıştırılmadı). Telemetri opt-out (`DOTNET_CLI_TELEMETRY_OPTOUT`)
  kararı kullanıcıya ait, henüz verilmedi.
- Bu repo Visual Studio 2022 ile derlenmez (`global.json` SDK 10'a sabit); kayıtlı IDE kararıyla uyumlu.
- İlk yerel checkpoint oluşturuldu: tek commit, mesajı `chore: initialize OpsMind solution foundation`.
  Commit push edilmedi, remote yok. Commit hash'i bu dokümana yazılmaz (amend hash'i değiştirir);
  güncel hash için `git log` kullanılır.
- Sonraki commit'ler öncesi diff gösterilir, mesaj önerilir, onay beklenir (`CLAUDE.md` Git kuralları).
- Git ortam notu: `core.autocrlf=true` ve `init.defaultBranch=master` Git'in sistem
  `gitconfig` dosyasından geliyor (`C:/Program Files/Git/etc/gitconfig`), kullanıcı dosyasından değil.
  Repo `git init -b main` ile başlatıldı, bu ayarlara dokunulmadı.
