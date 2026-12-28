export const tr = {
  headline: 'Olayı, yalnızca o anda bildiklerinizle yeniden izleyin',
  intro:
    'OpsMind bir BT olayını dakika dakika geri sarar. Her an için eldeki kanıtı, açık hipotezleri ve eksik olanı gösterir. Yeterli kanıt yoksa neden söylemez.',
  openDemo: 'Demoyu aç',
  viewSource: 'Kaynak kodu',
  tryIt: 'Çizelgeyi sürükleyin. Bu, ürünün kendisi.',
  promises: 'Kesinlik taklidi yapmaz',
  promise: [
    ['Yüzde yok, kanıt var', 'Uydurma bir güven oranı yerine her hipotezin yanında onu destekleyen, onunla çelişen ve henüz eksik olan kanıtlar durur. Her kanıt kendi kaydına bağlıdır.'],
    ['Sonradan bilgelik yok', 'Saat 14:08 için yapılan analiz 14:09’daki logu göremez. Olay sonrası değerlendirmede “bunu neden fark etmediniz?” sorusu, gerçekten görülebilecek olana göre sorulur.'],
    ['Son söz insanda', 'Sistemi değiştiren her adım işaretlidir ve bir kişinin onayını bekler. OpsMind inceleme önerir, müdahaleyi kendiliğinden yapmaz.'],
  ] as [string, string][],
  statusTitle: 'Bugün ne çalışıyor, sırada ne var',
  statusIntro: 'OpsMind geliştirmenin başında. Neyin hazır, neyin henüz hazır olmadığını burada açıkça görürsünüz.',
  working: 'Çalışıyor',
  workingItems: [
    'Olay tekrarı: zaman çizelgesi, kanıtlar, hipotezler, dönüm noktaları',
    'Kural tabanlı analiz ve benzer geçmiş olaylar',
    'Türkçe ve İngilizce arayüz, API ve analiz metinleri',
    'Modül sınırlarını denetleyen testler, CI ve gizli bilgi taraması',
  ],
  planned: 'Planlandı',
  plannedItems: [
    'Kimlik doğrulama ve kiracı izolasyonu',
    'PDF, DOCX, Markdown ve log belgelerinden kaynak gösteren yanıtlar',
    'Türkçe ve İngilizce belgelerde birlikte arama',
    'Dil modeli destekli inceleme ve onaylı araç çağrıları',
  ],
  runTitle: 'Kendi bilgisayarınızda çalıştırın',
  runIntro: '.NET 10 SDK ve Node.js yeterli. Hesap veya API anahtarı gerekmez.',
  sourceLabel: 'Kurulum komutları',
  footer: 'Tüm olaylar, sistemler ve loglar sentetiktir. Demo hiçbir veri göndermez.',
  roadmap: 'Yol haritası',
  security: 'Güvenlik',
  contributing: 'Katkı',
};

export type SiteMessages = typeof tr;
