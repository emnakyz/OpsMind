<img src="docs/assets/logo.svg" alt="" width="96" height="96">

# OpsMind

[English](README.md) | **Türkçe**

[![CI](https://github.com/emnakyz/OpsMind/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/emnakyz/OpsMind/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/emnakyz/OpsMind?include_prereleases)](https://github.com/emnakyz/OpsMind/releases)
[![License](https://img.shields.io/github/license/emnakyz/OpsMind)](LICENSE)

**[Tanıtım sitesi](https://emnakyz.github.io/OpsMind/)** ve **[etkileşimli demo](https://emnakyz.github.io/OpsMind/demo/)**, kurulum gerekmez.

OpsMind, BT operasyon ekipleri için yapay zekâ destekli bir olay analizi ve bilgi platformudur.

Temel fikri **Incident Memory & AI Investigator** (olay hafızası ve yapay zekâ destekli inceleme): çözülmüş
olaylar, yeni olaylar için aranabilir kanıta dönüşür ve her analiz dayandığı kanıtı gösterir. Etkileşimli
**Incident Replay** ekranında bir olayın zaman çizelgesi üzerinde gezinebilirsiniz. T anı için gösterilen analiz
yalnızca T anında eldeki kanıtları kullanır. Böylece her an neyin bilinebileceğini, sonradan öğrenilenler işin
içine karışmadan görürsünüz.

![Saat 14:22'de Incident Replay: o ana kadarki zaman çizelgesi, desteklenen neden ve dayandığı kanıtlar](docs/assets/incident-replay.tr.png)

> **Proje durumu:** geliştirmenin başlarında. Incident Replay sentetik verilerle çalışıyor. Dil modeli isteğe
> bağlıdır. Demo modunda giriş yoktur, bu yüzden demoyu ağa açmayın.

## Özellikler

| Alan | Kapsam | Durum |
|---|---|---|
| Incident Replay ekranı | Seçilen her an için etkileşimli zaman çizelgesi, kanıtlar, hipotezler ve sonraki adımlar. Klavye ve dokunmatik kullanım, açık ve koyu tema | Çalışıyor (demo verisi) |
| Incident Replay API'si | Zaman çizelgesi, seçilen ana ait analiz, dönüm noktaları ve geçmişteki benzer olaylar. Kural tabanlıdır: dil modeli çağırmaz ve iki neden tanır | Çalışıyor (demo verisi) |
| Bir ana dair sorular (deneysel) | Kendi bilgisayarınızdaki bir dil modeli, bilinen kanıtlardan yanıt verir. Her yanıt denetlenir, denetlenmemiş metin gösterilmez. Varsayılan olarak kapalıdır | Çalışıyor (v0.2.0) |
| Belge yükleme | PDF, DOCX, Markdown, metin ve log dosyaları; sayfa, başlık veya satır aralığı belli metin bölümlerine dönüşür. Ayrı bir süreç işler. Hesap gerektirir | Çalışıyor (v0.2.0) |
| Hesaplar ve kiracı izolasyonu | Sunucu taraflı oturumla giriş, hesap kilitleme, operatörün oluşturduğu hesap ve kiracılar. Demoda kapalıdır | Çalışıyor (v0.2.0) |
| API sunucusu | Sağlık kontrolü uç noktaları, yapılandırılmış loglar, OpenAPI belgesi, istek hızı sınırı, istek gövdesi boyut sınırı, güvenlik başlıkları | Çalışıyor |
| Modül sınırları | Bir modül başka bir modüle bağımlı olduğunda veya yeni bir proje denetimlerin dışında kaldığında başarısız olan mimari testler | Çalışıyor |
| Derleme kuralları | Sabitlenmiş SDK, merkezi paket sürümleri, hata sayılan uyarılar, restore sırasında NuGet güvenlik açığı denetimi | Çalışıyor |
| Sürekli entegrasyon | Debug ve Release yapılandırmalarında derleme ve test, uçtan uca testler, NuGet ve npm denetimi, tüm Git geçmişinde gizli bilgi taraması | Çalışıyor |
| Dil desteği | Arayüz, API ve analiz metinleri. Varsayılan dil Türkçe, eksiksiz İngilizce desteği | Çalışıyor |
| Belgelerde arama | Türkçe ve İngilizce belgelerin bölümlerini kelimeyle, isteğe bağlı yerel bir modelle iki dil arasında anlama göre de bulur. Hesap gerektirir | Çalışıyor (v0.2.0) |
| Belgelerden yanıt | Her cümlesi kaynağını gösteren kısa yanıtlar ya da "bilinmiyor". Bütün kaynakları yükleyen ve tarihle gösterir. Hesap ve isteğe bağlı yerel model gerektirir | Çalışıyor (v0.2.0) |
| Değerlendirme | Sentetik belge, soru ve taleplerden oluşan referans kümesi (golden set). CI kaydedilmiş yanıtları puanlar, sonuç hedefin altındaysa uyarır | Çalışıyor (v0.2.0 sonrası) |
| Destek talepleri | OpsMind kategori ve aciliyeti dayandığı kelimelerle birlikte önerir, önceliği sabit bir tablo belirler, kararı insan verir. Yalnızca API, hesap gerektirir | Çalışıyor (v0.2.0 sonrası) |
| Talep için plan (deneysel) | Belgelerinizden ilk adımlar; her adım ikinci kez denetlenir. Hiçbir şey çalıştırılmaz. Kalite hedefini henüz tutmuyor ([ölçüm](docs/ai-features/support-requests.md), İngilizce) | Deneysel (v0.2.0 sonrası) |
| Araçlar ve onaylar | Yan etkisi olan araç çağrıları ancak insan onayından sonra çalışır | Planlandı (M10) |

Kabul kriterleriyle birlikte tüm kilometre taşları [yol haritasında](docs/progress/roadmap.md) yer alıyor.

## Mimari

OpsMind modüler bir monolittir. Her modül tek bir projedir. Modüller yalnızca `BuildingBlocks` projesine bağımlı
olabilir, birbirlerine bağımlı olamaz.

```mermaid
flowchart TB
    web["React web istemcisi<br/>(Incident Replay)"]
    api["API sunucusu<br/>(mevcut)"]

    subgraph modules["Modüller"]
        incidents["Incidents<br/>(mevcut, demo verisi)"]
        ai["AI Orchestration<br/>(mevcut, isteğe bağlı)"]
        identity["Identity<br/>(mevcut)"]
        tenancy["Tenancy<br/>(mevcut)"]
        docs["Documents<br/>(mevcut)"]
        later["Knowledge, Retrieval,<br/>Approvals ve diğerleri<br/>(planlandı)"]
    end

    bb["BuildingBlocks<br/>(mevcut)"]
    worker["Belge işleme worker'ı<br/>(mevcut, ayrı süreç)"]
    workers["Otomasyon worker'ı<br/>(planlandı)"]
    db["PostgreSQL + pgvector<br/>(hesaplar, kiracılar, belgeler)"]
    infra["Redis ve diğer servisler<br/>(ihtiyaç doğunca)"]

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

Düz oklar bugün kodda bulunan referansları gösterir. Noktalı oklarla gösterilen bağlantılar henüz yok.

Bu tercihlerin gerekçeleri [mimari karar kayıtlarında](docs/adr/README.md) (İngilizce) açıklanıyor:

- [0001: Modüler monolit ve arka plan worker'ları](docs/adr/0001-modular-monolith-and-workers.md)
- [0002: .NET Aspire ve Docker Compose'un sorumlulukları](docs/adr/0002-aspire-and-docker-compose.md)
- [0003: React web istemcisi ve SSE ile akış](docs/adr/0003-react-and-sse.md)
- [0004: RAG hattı ve arka planda indeksleme](docs/adr/0004-rag-and-background-indexing.md)
- [0005: Azure dağıtım hedefi, teslimat hattı ve kalite analizi](docs/adr/0005-azure-deployment-and-delivery-quality.md)
- [0006: Türkçe varsayılan, İngilizce tam destek](docs/adr/0006-languages.md)
- [0007: Hesaplar, oturumlar ve kiracı izolasyonu](docs/adr/0007-identity-and-tenancy.md)
- [0008: Dil modeli açıklar, kurallar karar verir](docs/adr/0008-explanations-by-a-language-model.md)
- [0009: Mesaj kuyruğu ve nesne depolama olmadan belge işleme](docs/adr/0009-document-ingestion.md)

## Demoyu deneyin

En hızlı yol [tarayıcıdaki demo](https://emnakyz.github.io/OpsMind/demo/). Gerçek API'yi Docker ile çalıştırmak için
aşağıdaki komuttan sonra <http://127.0.0.1:8080> adresini açın:

```shell
docker run --rm -p 127.0.0.1:8080:8080 ghcr.io/emnakyz/opsmind:0.2.0
```

Kaynaktan çalıştırmak için:

.NET 10 SDK (aşağıya bakın) ve Node.js gerekir. Node.js sürümü 20.19 ya da 22.12 ve üzeri olmalıdır. Hesap veya
API anahtarı gerekmez.

```shell
cd web
npm ci
npm run build
cd ..
dotnet run --project src/OpsMind.Api
```

<http://127.0.0.1:5080> adresini açın. Tüm veriler sentetiktir. Demodaki olayda bir dağıtım veritabanı
bağlantılarını sızdırıyor, erken ortaya çıkan bir belirti ise ödeme geçidini işaret ediyor. Zaman çizelgesini
sürükleyin veya oynatma düğmesine basın ve yanlış şüphelinin nasıl elendiğini izleyin.

Aynı verilere API üzerinden de ulaşabilirsiniz:

| İstek | Ne gösterir |
|---|---|
| `GET /api/v1/incidents` | Olay listesi |
| `GET /api/v1/incidents/INC-2041/replay` | Zaman çizelgesinin tamamı |
| `GET /api/v1/incidents/INC-2041/analysis?at=2026-11-17T14:15:00Z` | Açık durumdaki iki hipotez ve hâlâ eksik olan kanıtlar |
| `GET /api/v1/incidents/INC-2041/analysis?at=2026-11-17T14:22:00Z` | Desteklenen neden, bunu destekleyen kanıtlar ve insan onayı gerektiren adımlar |
| `GET /openapi/v1.json` | API tanımı |
| `GET /api/v1/incidents/INC-2041/turning-points` | Her hipotezin ne zaman ve neye bağlı olarak değiştiği |

## Hesaplarla çalıştırın

OpsMind veritabanı olmadan demo modunda çalışır. Veritabanı tanımlandığında giriş ister ve her kullanıcı yalnızca kendi
kiracısının olaylarını görür. Docker gerekir. PowerShell'de, deponun kök dizininde:

```powershell
Copy-Item deploy/.env.example deploy/.env   # sonra deploy/.env içinde kendi parolanızı belirleyin
docker compose -f deploy/compose.yml up -d --wait
$password = (Select-String '^OPSMIND_DB_PASSWORD=(.*)$' deploy/.env).Matches[0].Groups[1].Value
$env:ConnectionStrings__OpsMind = "Host=127.0.0.1;Database=opsmind;Username=opsmind;Password='$password'"
$env:DataProtection__KeysDirectory = "$PWD/.cache/keys"

dotnet run --project src/OpsMind.Api -- migrate
dotnet run --project src/OpsMind.Api -- create-tenant --id 6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10 --name "Demo Company"
dotnet run --project src/OpsMind.Api -- create-user --tenant 6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10 --email ada@example.com --name "Ada"
dotnet run --project src/OpsMind.Api
```

`create-user` en az 12 karakterlik bir parola sorar. Yukarıdaki kiracı, sentetik demo olaylarının sahibidir. Oturumların
ve izolasyonun nasıl çalıştığı [ADR 0007](docs/adr/0007-identity-and-tenancy.md)'de (İngilizce) açıklanıyor.

### Belgeler

Hesaplarla çalışırken "Belgeler" sayfasından dosya yükleyebilir, içlerinde arayabilir ve soru sorabilirsiniz. İkinci bir süreç bunları metne dönüştürür. Yüklenen dosyalar
güvenilmez kabul edilir, bu yüzden API'nin içinde hiç açılmaz ([ADR 0009](docs/adr/0009-document-ingestion.md),
İngilizce):

```powershell
dotnet run --project src/OpsMind.Api -- process-documents   # aynı ayarlarla ikinci bir pencerede
```

Bir dosya işleyiciyi çökertirse komut onu yeniden başlatır. Güncellemeden sonra önce `migrate` komutunu yeniden çalıştırın.

| İstek | Ne yapar |
|---|---|
| `POST /api/v1/documents` | En fazla 20 MB'lık dosya yükler: ham gövde, `application/octet-stream`, ad `X-File-Name` başlığında |
| `GET /api/v1/documents` | Kiracının belgelerini durumlarıyla listeler |
| `GET /api/v1/documents/{id}/sections` | Çıkarılan metni yerleriyle verir |
| `DELETE /api/v1/documents/{id}` | Dosyayı ve metnini siler |
| `POST /api/v1/search` | `{ "query": "..." }` için belge bölümlerini bulur |
| `POST /api/v1/answers` | `{ "question": "..." }` sorusunu belgelerden yanıtlar. `Ai__Model` gerektirir, aşağıya bakın |

Denemek için uydurma belgeler [`docs/samples`](docs/samples/) klasöründe. Metin içermeyen taranmış PDF'ler henüz okunamıyor.

## Yerel bir dil modeline soru sorun

OpsMind dil modeli olmadan da çalışır. Model varsa bir olayın belirli bir anına dair soru sorabilirsiniz. Nedeni yine
kurallar belirler; model yalnızca açıklar ve yanıtı size gösterilmeden önce kanıtlarla karşılaştırılır
([ADR 0008](docs/adr/0008-explanations-by-a-language-model.md), İngilizce). OpenAI uyumlu API sunan her sunucu olur,
örneğin [Ollama](https://ollama.com):

```powershell
ollama pull qwen3.5:4b   # 3,3 GB, yaklaşık 4 GB boş ekran kartı belleği ister
$env:Ai__Endpoint = "http://127.0.0.1:11434/v1"
$env:Ai__Model = "qwen3.5:4b"
dotnet run --project src/OpsMind.Api
```

Bu bilgisayarın dışındaki bir adres için ayrıca `Ai__AllowRemote=true` gerekir, çünkü olay verisini alır ve ücretli
olabilir. Küçük ölçümümüzde (`eng/ai-eval.mjs`, 20 soru, tek olay, 2026-12-29) bu model yanıtlanabilir 12 sorunun
11'ini uygun kanıtla yanıtladı, kanıtların yanıtlamadığı 8 sorunun 7'sini reddetti. Yönergeler aynı sorularla
ayarlandı, bu yüzden başka sorularda sonuç daha düşük olabilir.

### Anlama göre arama

Belgelerde arama modelsiz de, yalnızca kelimelerle çalışır. İkinci bir model, Türkçe sorunun İngilizce belgeyi bulmasını
sağlar, tersi de geçerlidir ([ADR 0010](docs/adr/0010-hybrid-search.md), İngilizce). Hem API hem `process-documents`
için ayarlayın:

```powershell
ollama pull bge-m3   # 1,2 GB
$env:Ai__Endpoint = "http://127.0.0.1:11434/v1"
$env:Ai__EmbeddingModel = "bge-m3"
```

21 soruluk ölçümümüzde doğru bölüm 20 soruda ilk üç sonuçtaydı, yalnızca kelimelerle 10 soruda. Soru kümesi küçük;
ölçümün neyi göstermediği [ayrıntılarda](docs/ai-features/hybrid-search.md) yazıyor (İngilizce).

### Belgelerden yanıt

`Ai__Model` ve hesaplarla, yüklenen belgeler hakkındaki sorular yanıtlanır. Yanıt ancak her cümlesi verilen bir kaynağı
gösteriyorsa ve içindeki her sayı o kaynakta geçiyorsa gösterilir ([ADR 0011](docs/adr/0011-answers-from-documents.md),
İngilizce). Ayar için kullanılmayan 30 sentetik soruda, yanıtı belgelerde olan 20 sorunun 20 tanesi doğru yanıtlandı, yanıtı
olmayan 10 sorunun 9 tanesi reddedildi. CI kaydedilmiş yanıtları her çalışmada yeniden puanlar
([ayrıntılar, sınırlar ve bilinen hatalar](docs/ai-features/answers-from-documents.md), İngilizce).

### Destek talepleri

Hesaplarla, kişiler API üzerinden destek talebi yazar, sınıflandırır ve siler (`/api/v1/requests`). `Ai__Model` ile
`POST /api/v1/requests/{id}/proposal` kategoriyi, kimlerin etkilendiğini ve çalışıp çalışamadıklarını, dayandığı kelimelerle birlikte
önerir. Öncelik her zaman sabit bir tablodan gelir ve kararı insan verir ([ADR 0013](docs/adr/0013-support-requests.md), İngilizce).
Ayar için kullanılmayan 20 sentetik talebin 20 tanesinde kategori, 16 tanesinde öncelik doğruydu.

`POST /api/v1/requests/{id}/plan` belgelerinizden ilk adımları yazar. Bu bölüm deneyseldir: 7 planın yalnızca 4 tanesi, yeni yazılan
taleplerde ise 4 planın yalnızca 1 tanesi belgedeki bütün adımları içeriyordu ([ayrıntılar ve bilinen hatalar](docs/ai-features/support-requests.md), İngilizce).

## Derleme ve test

10.0.4xx bandından bir .NET 10 SDK gerekir, sürüm 10.0.401 veya üzeri olmalıdır. Sürüm
[`global.json`](global.json) dosyasında sabitlenmiştir. Komutları deponun kök dizininde çalıştırın:

```shell
dotnet build OpsMind.slnx
dotnet test --solution OpsMind.slnx
```

API testleri kendi PostgreSQL container'ını başlatır, bu yüzden Docker çalışıyor olmalıdır.

Restore işlemi nuget.org erişimi gerektirir. Güvenlik açığı denetimi çalışamazsa veya bir güvenlik açığı bildirimi
bulursa derleme başarısız olur.

## Depo yapısı

| Yol | İçerik |
|---|---|
| `src/OpsMind.Api/` | API sunucusu ve HTTP uç noktaları |
| `src/OpsMind.BuildingBlocks/` | Tüm modüllerin paylaştığı kod |
| `src/Modules/` | Her modül için bir proje |
| `web/` | React istemcisi ve uçtan uca testler |
| `tests/` | Modül sınırı, API ve modül testleri |
| `deploy/` | Yerel geliştirme için PostgreSQL (Docker Compose) |
| `docs/adr/` | Mimari karar kayıtları (İngilizce) |
| `docs/progress/` | Yol haritası ve güncel durum |
| `docs/learning/` | Kod rehberi |
| `docs/open-source/` | Lisans karşılaştırması ve başlangıç görevleri (İngilizce) |
| `eng/` | İsteğe bağlı geliştirme betikleri |

## Katkı ve güvenlik

Bu bölümdeki belgeler İngilizcedir.

- [CONTRIBUTING.md](CONTRIBUTING.md) kurulumu, kuralları ve testleri anlatır.
- [SECURITY.md](SECURITY.md) güvenlik açıklarının nasıl bildirileceğini açıklar. Lütfen güvenlik açıkları için
  herkese açık issue açmayın.
- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) projenin tüm alanlarında geçerlidir.
- [CHANGELOG.md](CHANGELOG.md) önemli değişiklikleri listeler.

## Lisans

[Apache License 2.0](LICENSE). Web istemcisindeki kütüphanelerin lisansları, her derlemenin istemcinin yanına
koyduğu `THIRD_PARTY_LICENSES.md` dosyasında listelenir.
