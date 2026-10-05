---
name: opsmind-step
description: Kontrollü OpsMind geliştirme adımlarını planlar, uygular ve doğrular. Yalnız kullanıcı doğrudan /opsmind-step komutuyla çağırdığında çalışır.
argument-hint: "[durum|plan|uygula|doğrula|commit]"
disable-model-invocation: true
---

# OpsMind Step

İstek: $ARGUMENTS

Her seferinde yalnızca bir onaylanmış OpsMind adımını yönet.

## Başlangıç

1. Repository kökündeki `CLAUDE.md` dosyasını oku ve onu birincil proje talimatı kabul et.
2. Kullanıcının mevcut mesajı açıkça yetki vermiyorsa salt okunur Git kontrolleri için izin iste.
3. `git status`, branch, HEAD ve remote eşleşmesini doğrula.
4. `docs/progress/current-step.md` dosyasını oku.
5. Tamamlanan son adımı ve açık milestone’u belirle.
6. Yalnızca bir sonraki küçük, sınırları belirli adımı öner ve uygulamadan önce `DEVAM` onayı bekle.

## Onay sınırları

- `DEVAM`, yalnız açıklanan uygulama kapsamına izin verir.
- Commit, amend, push, branch, tag ve PR için ayrı açık onay gerekir.
- Kullanıcı açıkça istemeden sonraki adıma geçme.
- Yeni bağımlılık, secret, token, credential, dış servis veya önemli mimari karar gerekirse dur ve sor.
- Beklenmeyen kullanıcı değişikliklerine dokunma.
- Force işlemi ve güvenlik uyarısı bastırma yapma.
- Subagent veya paralel agent kullanmadan önce kullanıcıdan izin iste.

## Uygulama

1. Onaylanan kapsamı ve beklenen dosyaları kısa biçimde belirt.
2. Yalnız bu dosyaları değiştir.
3. Paket eklenecekse önce resmî metadata üzerinden stable, deprecated ve vulnerability durumunu doğrula. Sorun veya belirsizlik varsa dosyalara dokunmadan dur.
4. Plan dışı ihtiyaç çıkarsa kapsamı genişletmeden dur.
5. İlgili restore, build ve test komutlarını belirtilen sırada çalıştır.
6. Hataları teşhis etmeden aynı komutu tekrar tekrar çalıştırma.
7. Güvenlik, test veya kalite kurallarını sonucu yeşile çevirmek amacıyla zayıflatma.

## Tamamlama

- `git status` ve diff kapsamını kontrol et.
- Secret, parola, token, connection string ve kişisel e-posta taraması yap.
- İlgili doğrulamaların sonuçlarını bildir.
- Yalnız kapsamda istenmişse ilerleme dokümanını güncelle.
- Değişen dosyaları, kararları, doğrulama sonuçlarını ve sapmaları kısa raporla.
- Commit mesajı öner; commit veya push yapmadan onay bekle.

## Token disiplini

- Hedefli arama için `rg` kullan.
- Değişmeyen dosyaları gerekçesiz tekrar okuma.
- Tam dosyaları, uzun diffleri ve standart başarılı komut çıktılarını sohbete basma.
- Ara raporları kısa tut; yalnız ilerleme veya engel bildir.
- Gereksiz açıklama, tekrar ve plan dışı araştırma yapma.
