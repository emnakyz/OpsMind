---
name: opsmind-step
description: Sıradaki OpsMind işini otonom modelle uygular ve doğrular ya da güncel durumu raporlar. Yalnız kullanıcı doğrudan /opsmind-step komutuyla çağırdığında çalışır.
argument-hint: "[durum|devam|doğrula]"
disable-model-invocation: true
---

# OpsMind Step

İstek: $ARGUMENTS

Yetki sınırları, disk politikası, ajan kuralları ve Git kuralları kök `CLAUDE.md` dosyasındadır; burada
tekrarlanmaz. Çelişki olursa `CLAUDE.md` geçerlidir.

- `durum`: Hiçbir şey değiştirme. Git durumu, açık milestone, son doğrulama sonucu ve engelleri raporla.
- `doğrula`: Kod yazma. Debug ve Release build ile tüm testleri çalıştır, sonucu raporla.
- `devam` veya boş: Aşağıdaki döngüyü uygula.

## Döngü

1. `docs/progress/current-step.md` dosyasından bağımlılığı çözülmüş ilk işi seç. Paneli güncelle.
2. Gerekiyorsa ajan görevlendir; dosya sahipliğini görev metninde belirt.
3. Paket gerekiyorsa resmî metadata ile sürüm, lisans, deprecated ve güvenlik durumunu doğrula, sonra toplu
   kurulum onayı iste. Onay gelene kadar bağımsız işlere geç.
4. Uygula. Yeni davranış için test yaz. `src/` altına proje eklenirse mimari testleri genişlet.
5. `. ./eng/env.ps1` sonrası Debug ve Release'te build ve test çalıştır. Hatayı teşhis etmeden aynı komutu
   tekrarlama.
6. Önemli değişikliği başka bir ajana incelet. Kritik ve yüksek bulguları düzelt.
7. İlerleme dokümanını güncelle, commit ve push kurallarını uygula, sonraki işe geç.
