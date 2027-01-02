# orders-db yedekleme ve geri yükleme

## Yedekleme planı

Tam yedek her gece 02:30'da alınır ve 35 gün saklanır. İşlem günlükleri 15 dakikada bir kopyalanır; bir arızada en fazla 15 dakikalık
sipariş verisi kaybedilir.

## Geri yükleme denemesi

Geri yükleme üç ayda bir ayrı bir sunucuda denenir. Denemenin süresi ve sonucu olay kayıtlarına yazılır.
