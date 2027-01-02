# Kod Rehberi (Code Walkthrough)

Bu dosya, her adımdan sonra önemli sınıfların, framework kullanımlarının ve mimari kararların
Türkçe açıklamasıyla güncellenir.

## Kayıt şablonu

### Adım X.Y — Kısa ad
- **Amaç:**
- **Önemli dosyalar:**
- **Kod akışı:**
- **Framework / paket kullanımı:**
- **Mimari karar ve gerekçe:** (varsa ilgili ADR)
- **Mülakatta savunulabilecek noktalar:**
- **Bilinen sınırlar:**

## Kayıtlar
Henüz uygulama kodu yazılmadı. Adım 0.1 ve 0.1b dokümantasyon iskeletini kurdu.

### Adım 0.2c — Solution iskeleti
- **Amaç:** SDK sürümü sabit, ortak build kuralları tek yerde, içinde yalnızca üç boş proje olan
  derlenebilir bir solution.
- **Önemli dosyalar:** `global.json`, `OpsMind.slnx`, `Directory.Build.props`,
  `Directory.Packages.props`, `.editorconfig`, `src/OpsMind.BuildingBlocks`,
  `src/Modules/OpsMind.Modules.Identity`, `src/Modules/OpsMind.Modules.Tenancy`.
- **Kod akışı:**
  - `global.json` SDK'yı `10.0.401`'e sabitler (`latestPatch`: yalnızca aynı bant içindeki yamalar).
  - MSBuild, her `.csproj` için üst klasörlere doğru `Directory.Build.props` ve
    `Directory.Packages.props` dosyalarını otomatik bulur. Böylece `net10.0`, C# 14,
    nullable, implicit using ve `TreatWarningsAsErrors` tüm projelere tek yerden uygulanır.
  - `EnforceCodeStyleInBuild`, `.editorconfig` içindeki stil kurallarını (`IDE...` uyarıları)
    IDE yerine build sırasında da çalıştırır. Kurallar `warning` seviyesinde olduğu için
    `TreatWarningsAsErrors` ile build'i kırar.
  - Identity ve Tenancy yalnızca `BuildingBlocks`'a referans verir, birbirlerine vermez.
- **Framework / paket kullanımı:**
  - Paket yok. `.csproj` dosyaları elle yazıldı (`dotnet new classlib` `Class1.cs` üretirdi).
  - Kaynak dosyası olmayan projeler de derlenir: MSBuild `obj/` altında `AssemblyInfo.cs`,
    `AssemblyAttributes.cs` ve (`ImplicitUsings` açık olduğu için) `GlobalUsings.g.cs` üretir
    (build çıktısında doğrulandı).
  - Merkezi paket yönetimi açık: paket sürümleri yalnızca `Directory.Packages.props` içinde
    `PackageVersion` ile tutulacak, `.csproj` dosyalarında `PackageReference` sürümsüz olacak.
- **Mimari karar ve gerekçe:** Modül başına tek proje. Sınırlar `internal` ve architecture test
  (0.3) ile korunacak. Modül sayısı ihtiyaç oldukça artacak.
- **Mülakatta savunulabilecek noktalar:**
  - Ayarlar kökte tek yerde; yeni proje eklemek build kurallarını otomatik miras alır.
  - `TreatWarningsAsErrors` ve stil kuralları kod artmadan açıldı; sonradan açmanın toplu
    düzeltme maliyeti yok.
  - `global.json` ile SDK sabit: aynı kaynak farklı makinelerde ve CI'da aynı derleyiciyle derlenir.
- **Bilinen sınırlar:**
  - Henüz `.cs` dosyası olmadığı için `TreatWarningsAsErrors` ve `.editorconfig` kuralları
    fiilen sınanmadı; ilk kod geldiğinde devreye girecekler.
  - Restore harici kaynağa bağlanmadan doğrulandı (tek kaynak boş yerel klasör). Paket eklenince
    bu garanti geçerli olmayacak.

### Adım 0.2a — Git başlatma
- **Amaç:** Secret ve geliştirme çıktıları en baştan izlenmeyen, `main` branch'li boş bir repository.
- **Önemli dosyalar:** `.gitignore`, `.gitattributes`, `.git/`.
- **Kod akışı:** Kod yok. `.gitignore` neyin izleneceğini, `.gitattributes` satır sonu ve binary
  davranışını belirler. Commit henüz atılmadı.
- **Araç kullanımı:**
  - `dotnet new gitignore`, .NET SDK'nın yerleşik şablonudur. Ağ veya .NET 10 SDK gerektirmez
    (SDK 9.0.318 ile çalıştı). Önce `--dry-run` ile hedef dosya ve üzerine yazma riski kontrol edildi.
  - Şablon üzerine yalnızca eksik proje kalıpları eklendi: `.env.*` (`.env.example` hariç),
    `appsettings.*.Local.json`, `secrets.json`, `*.p12`, `*.pem`, `*.key`, `*.snk`, frontend/test
    çıktıları, Docker volume verisi, `*.gguf`, Claude Code yerel dosyaları.
  - Şablonda hazır gelenler tekrar edilmedi: `.env`, `*.user`, `bin/obj`, `node_modules/`, `*.pfx`,
    `.vscode/*` (istisnalarıyla), IDE ve işletim sistemi dosyaları.
- **Mimari karar ve gerekçe:**
  - `.gitattributes` içinde `.sh`, `.ps1`, `Dockerfile*`, `.yml`, `.yaml` için `eol=lf`.
    Sistem seviyesinde `core.autocrlf=true` olduğundan bu dosyalar Windows'ta CRLF'e düşer;
    Linux container ve CI'da script ve YAML bozulur. `.ps1` için LF gerekçesi: PowerShell betikleri
    ileride Linux CI ortamında çalışabilir; PowerShell LF'i sorunsuz okur.
  - `.sln` için CRLF zorlanmadı, çünkü `.slnx` (XML) kullanılacak.
- **Mülakatta savunulabilecek noktalar:** Secret'ın commit'e girmemesi için ignore kuralları ilk
  commit'ten önce kuruldu ve `git check-ignore` ile pozitif ve negatif örneklerle test edildi.
- **Bilinen sınırlar:** `.gitignore`, secret'ı içerik olarak taramaz; yalnızca yol kalıplarına bakar.
  Commit öncesi diff incelemesi (`CLAUDE.md` Secret yönetimi) gereklidir.

### Adım 0.4 (D1) — API host
- **Amaç:** Güvenli varsayılanlarla çalışan ilk uygulama.
- **Önemli dosyalar:** `src/OpsMind.Api/ApiHost.cs`, `SecurityHeadersMiddleware.cs`, `IncidentEndpoints.cs`.
- **Kod akışı:** `Program` yalnızca `ApiHost.Build(args).RunAsync()` çağırır. Kurma ile çalıştırma ayrı olduğu
  için testler gerçek Kestrel host'unu boş bir portta başlatır; `WebApplicationFactory` paketi gerekmez.
- **Karar ve gerekçe:**
  - Güvenlik başlıkları `OnStarting` içinde yazılır, çünkü exception handler yanıt başlıklarını temizler.
  - `StatusCodeSelector`, Kestrel'in istemci hatası istisnalarını (ör. büyük gövde, 413) 500'e çevirmeyi önler.
    Bu hatayı test yakaladı.
  - Serilog istek logu yalnızca metot, yol, durum ve süreyi yazar; query string ve gövde yazılmaz.
  - Tenant istekten değil configuration'dan gelir; M1'de kimlikten gelecek.
- **Bilinen sınırlar:** Authentication yok, yalnızca loopback. Rate limit tek süreç içindir.

### D2, D3 — Incidents modülü ve Incident Replay API'si
- **Amaç:** "O an ne bilinebilirdi?" sorusuna kanıtla cevap veren analiz.
- **Önemli dosyalar:** `IncidentAnalyzer.cs`, `HypothesisRules.cs`, `Data/demo-incidents.json`.
- **Kod akışı:** Zaman kesimi `Analyze` içinde tek yerde yapılır; kurallar tam zaman çizelgesini hiç görmez.
  Her hipotez tetikleyici sinyalle açılır, gerekli kanıtlar tamamlanınca `Supported`, çelişen kanıtla
  `Contradicted` olur. Sistem değiştiren adım yalnızca desteklenen neden için önerilir.
- **Mülakatta savunulabilecek noktalar:** Güven yüzdesi yerine destekleyen, çelişen ve eksik kanıt listelenir.
  Başka tenant'ın kaydı, var olmayan kayıtla aynı 404 yanıtını verir (test).
- **Zaman kuralları:** Suçlanan değişiklik ilk belirtiden önce olmalıdır. Yalnızca o anı anlatan kanıt (sağlıklı probe)
  ancak soru açıkken çelişki sayılır. Bu iki kural bağımsız kalite incelemesinde bulunan hatalardan çıktı.
- **Bilinen sınırlar:** İki kural var; sinyaller veride elle etiketli ve servis adı taşımaz; veri bellekte.

### D4 — Incident Replay ekranı
- **Amaç:** T anında ne bilindiğini tek ekranda göstermek.
- **Önemli dosyalar:** `web/src/ReplayScreen.tsx`, `Timeline.tsx`, `useLoad.ts`.
- **Kod akışı:** Zaman çizelgesinin üstünde görünmez bir `input type="range"` durur; klavye, dokunma ve ekran okuyucu
  desteği tarayıcıdan gelir. Analiz isteği son bilinen olayın zamanıyla yapılır, böylece sürüklerken yalnızca kanıt
  değiştiğinde istek gider.
- **Karar ve gerekçe:** `useLoad` sonucu yalnızca istendiği anahtar için döndürür. Geç gelen bir yanıt, daha erken bir
  anda ileri tarihli sonuç gösteremez (E2E testi var). State veya routing kütüphanesi eklenmedi; URL parametresi yeterli.
- **Dağıtım:** Vite çıktısı API'nin `wwwroot` klasörüne yazılır (git'e girmez). Tek süreç, tek origin, CORS yok, sıkı CSP.

### D7 — Dil desteği (ADR 0006)
- **Kod akışı:** İstemci seçilen dili `Accept-Language` ile gönderir, API pazarlık eder ve dili modüle açık parametre olarak
  verir. Kurallar metin içermez; metinler `Texts/tr.json` ve `Texts/en.json` dosyalarındadır.
- **Tuzak:** İstekle yalnızca UI kültürü değişir. Biçimlendirme kültürü sabittir; yoksa Türkçe istek 1.5'i 1,5 yazar.
- **Eksik çeviri:** Sunucuda açılışı, istemcide derlemeyi durdurur. E2E testi iki dildeki ekranları karşılaştırıp
  çevrilmemiş metin arar.
- **Yeni dil:** `Language.cs` listesi, modül ve API `Texts/xx.json` dosyaları, `web/src/i18n/xx.ts`, `web/site/xx.ts`.

### D8 — Tanıtım sitesi, sunucusuz demo, container
- **Kod akışı:** `npm run build:site` aynı React bileşenlerini derler, sonra gerçek API'yi başlatıp demonun sorabileceği tüm
  yanıtları dosyaya yazar. Site ürünün vermediği bir sonucu gösteremez.
- **Container:** Chiseled imajda shell yoktur ve süreç root değildir. Türkçe kültür için ICU içeren `extra` varyantı gerekir.

### M1 — Hesaplar, oturum ve kiracı izolasyonu (ADR 0007)
- **Önemli dosyalar:** `src/OpsMind.Api/Accounts.cs`, `SessionEndpoints.cs`, `OperatorCommands.cs`, Identity modülünde `Accounts.cs`.
- **Kod akışı:** Bağlantı cümlesi varsa hesap modu açılır. Çerezin içeriği şifrelidir; oturumun kendisi
  veritabanında bir satırdır ve her istekte kontrol edilir. Kiracı yalnızca oturumdan okunur.
- **Tuzaklar:**
  - Hatalı deneme, parola kontrolünden önce tek SQL cümlesiyle sayılır. Önce okuyup sonra yazmak, paralel isteklerin
    sınırdan fazla parola denemesine izin verirdi.
  - Kilit yalnızca yeni girişi engeller. İlk tasarımda açık oturumları da kapatıyordu; e-postayı bilen herkes kullanıcıyı
    sistemden atabilirdi.
  - Sekmeler aynı çerezi paylaşır. `BroadcastChannel` olmadan eski sekme, yeni hesabın verisini eski kişinin adıyla
    gösterirdi. Bunu bağımsız güvenlik incelemesi buldu.
  - Bilinmeyen hesapta da parola doğrulaması yapılır, yoksa yanıt süresi hesabın varlığını ele verir.
- **Bilinen sınırlar:** Parola sıfırlama, rol ve çok faktörlü doğrulama yok. Hesap silmek veya kiracı kapatmak SQL ister.

### M3 — Dil modeli açıklar, kurallar karar verir (ADR 0008)
- **Önemli dosyalar:** `AiOrchestration` modülünde `Explainer.cs` ve `AnswerCheck.cs`, `ExplanationEndpoints.cs`, `web/src/Ask.tsx`.
- **Kod akışı:** Host, seçilen ana kadarki kanıtı ve kuralların sonucunu bir özet (`Brief`) olarak modüle verir. Modelin
  yanıtı JSON şemasıyla gelir; olmayan kanıt, kanıtta geçmeyen sayı veya gizli karakter varsa gösterilmez.
- **Tuzaklar:**
  - Küçük modele önce "cevaplayabilir misin?" diye sorulunca bakmadan hayır dedi (12 sorudan 3). Şemada önce ilgili
    kanıtları listeletmek sonucu 11'e çıkardı.
  - Yerel adrese giden istek `HTTP_PROXY` üzerinden dışarı çıkabiliyordu; bağımsız güvenlik incelemesi buldu.
- **Bilinen sınırlar:** Denetim yanlış yorumu yakalayamaz. Ölçüm tek olayda 20 soruyla yapıldı.

### M4 — Belge yükleme (ADR 0009)
- **Önemli dosyalar:** `Documents` modülünde `DocumentStore.cs`, `DocumentWorker.cs` ve `Parsing/`; `DocumentEndpoints.cs`.
- **Kod akışı:** Yükleme belgeyi, baytlarını ve `Pending` durumunu tek transaction'da yazar. `process-documents` süreci
  `FOR UPDATE SKIP LOCKED` ile sıradakini alır, metne çevirir ve bölümleri tek transaction'da değiştirir.
- **Karar ve gerekçe:** RabbitMQ ve MinIO yerine PostgreSQL. Tek sistem olunca outbox'a gerek kalmaz; tek makinede iki servis
  daha çalıştırmanın bellek ve bakım yükü yoktur.
- **Tuzaklar:** Deneme sayısı ayrıştırmadan önce yazılır, yoksa süreci çökerten dosya sonsuza dek denenir. DOCX'in açılmış
  boyutu arşivin söylediğinden değil, gerçekten çıkan bayttan sayılır.

### M5 — Belgelerde arama (ADR 0010)
- **Önemli dosyalar:** `Documents` modülünde `Chunker.cs`, `EmbeddingWorker.cs`, `DocumentSearch.cs`; `AiOrchestration`
  modülünde `Embedder.cs`; host'ta ikisini bağlayan `DocumentEmbedder.cs`.
- **Kod akışı:** Bölümler en fazla 1.200 karakterlik parçalara ayrılır ve metinle aynı transaction'da yazılır. Kelime araması
  hemen çalışır. Embedding ikinci adımdır; model kapalıysa bekler, okuma işini durdurmaz. Arama iki sıralamayı
  (`tsvector` ve `halfvec`) reciprocal rank fusion ile tek sorguda birleştirir.
- **Karar ve gerekçe:** Vektör indeksi yok. Kiracı filtresiyle yaklaşık indeks sonuç kaçırabilir; kiracı başına 50.000 parça
  sınırıyla tam karşılaştırma yetiyor. Modüller birbirini tanımadığı için arayüzü her modül kendi tarafında tanımlar.
- **Tuzaklar:** Türkçe metinde hem `I/ı` hem `İ/i` geçer ("SIZINTI", "INFO"), bu yüzden metin iki biçimde indekslenir. Başlık
  her parçada tekrarlandığı için uzunluğu sınırlıdır; sınırsızken tek bir dosya işleyiciyi bellekten düşürebiliyordu.

### M6 — Belgelerden kaynaklı yanıt (ADR 0011)
- **Önemli dosyalar:** `AiOrchestration` modülünde `Answerer.cs`, `AnswerCheck.cs`, `ModelQueue.cs`; host'ta `AnswerEndpoint.cs`.
- **Kod akışı:** Soru önce aranır, en fazla 6 parça numaralı kaynak olarak modele verilir. Yanıt JSON olarak gelir ve
  gösterilmeden önce denetlenir: her cümlenin kaynağı olmalı, her sayı o kaynakta geçmeli. Denetim geçmezse bir kez daha
  sorulur, yine geçmezse yanıt atılır.
- **Karar ve gerekçe:** Sonuç yoksa model hiç çağrılmaz; boş kaynakla sormak uydurmaya davettir. Olay açıklamaları ve belge
  yanıtları aynı kuyruğu paylaşır, çünkü yerel model zaten tek soruyu yanıtlayabiliyor.
- **Tuzaklar:** Belge satırlarının başında `| ` vardır; belge bu işaret olmadan satır yazamadığı için kendi kaynağını kapatıp
  yenisini başlatamaz. Ama denetim, cümlenin gerçekten gösterilen kaynaktan geldiğini kanıtlamaz. Ollama'da iki modele izin
  verilmezse her soruda arama modeli bellekten atılır ve arama sessizce yalnızca kelimelere düşer.

### M7 — Belge ve soru ekranları
- **Önemli dosyalar:** `web/src` içinde `Documents.tsx`, `Finder.tsx`, `Excerpt.tsx`, `useUploads.ts`, `useQuestion.ts`.
- **Kod akışı:** Sayfa adresteki `?page=documents` ile açılır, router kütüphanesi yoktur. Yükleme kuyruğu `Workspace` içinde durur;
  kullanıcı olaylara geçse de yükleme sürer, başka hesap açılırsa kuyruk boşalır.
- **Karar ve gerekçe:** Yanıtta kullanılmayan kaynaklar da görünür, çünkü zararlı bir belge modele başka bir kaynağı
  gösterttirebilir. Her kaynakta yükleyen ve tarih vardır, çünkü iki belgenin adı aynı olabilir.
- **Tuzaklar:** Belgeden gelen her metin düz metin olarak ve `bdi` içinde çizilir; yön işaretleri arayüzün metnini karıştıramaz.
  20 MB sınırı tarayıcıda da denetlenir, çünkü sunucu büyük dosyanın bağlantısını kapatır ve neden ekrana ulaşmaz.

### M8 — Kalite ölçümü (ADR 0012)
- **Önemli dosyalar:** `eng/golden/` (sentetik belgeler ve sorular), `eng/answer-eval.mjs` (kaydeder), `eng/eval-score.mjs` (puanlar),
  `eng/eval-report.mjs` (raporlar), `docs/evaluations/answers.json` (kayıt), CI'da `evaluation` işi.
- **Kod akışı:** Gerçek modellerin yanıtları yerelde bir kez kaydedilir. CI kaydı her seferinde yeniden puanlar, hedefin altında ya da kayıt
  eskiyse uyarır. Her soru, doğru yanıtta ve gösterilen kaynakta geçmesi gereken bilgileri taşır.
- **Karar ve gerekçe:** Model CI'da çalışmaz; her seferinde 4,5 GB indirmek gerekirdi. Yanıtı puanlayan ikinci bir model de yok,
  çünkü ücretsiz tek seçenek yanıtı yazan küçük modelin kendisi.
- **Tuzaklar:** `test` soruları talimatı düzeltmek için kullanılırsa `dev` grubuna taşınır ve yerlerine yenisi yazılır. Puanlama, doğru
  yanıta eklenen yanlış cümleyi yalnızca `never` listesinde varsa görür; kaydı okumak yine gerekir. Kayıt ve sorular bir PR ile
  değişebildiği için rapor bu metinleri kaçış işaretleriyle yazar, modelin metnini hiç yazmaz.

### M9 — Destek talepleri ve çözüm planı (ADR 0013)
- **Önemli dosyalar:** `SupportRequestStore.cs` ve `PriorityRule.cs` (Incidents modülü), `Triager.cs` ve `Planner.cs` (model),
  `SourceText.cs` (güvenilmeyen metnin modele veriliş biçimi), `SupportRequestEndpoints.cs` (API), `eng/triage-eval.mjs` ve `eng/plan-eval.mjs` (ölçüm).
- **Kod akışı:** Talep kaydedilir. İstenirse model kategori, etkilenen kişi ve çalışabilme durumu önerir; öncelik tablodan çıkar. İnsan
  onaylar ya da düzeltir, öneri de saklanır. Plan için belgeler aranır, model adımları yazar, her adım ayrı bir istekle denetlenir.
- **Karar ve gerekçe:** Model her seçim için talepten, her adım için belgeden alıntı verir; kod alıntıyı metinde arar. Böylece modelin "eminim"
  demesine güvenilmez. Denetçi planın tamamını değil tek adımı görür, çünkü model kendi yazdığı bütün bir metni onaylamaya yatkındır.
- **Tuzaklar:** Küçük model seçimi doğrudan yapınca zayıf kaldı, önce tek cümleyle özetleyince düzeldi; şemadaki alan sırası bu yüzden önemlidir.
  Alıntı tam kelimelerle aranır, yoksa "phone" içindeki "one" kanıt sayılırdı. Bir plan modele 12 kez sorabildiği için aynı anda tek plan çalışır.
