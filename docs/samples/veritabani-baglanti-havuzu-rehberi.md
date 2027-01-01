# Veritabanı bağlantı havuzu rehberi

Bu rehber, checkout-api ve orders-api servislerinde bağlantı havuzu tükendiğinde izlenecek adımları anlatır.

## Belirtiler

- Servis "30 sn içinde havuzdan veritabanı bağlantısı alınamadı" hatası yazar.
- Veritabanı CPU kullanımı normaldir, çalışan sorgu sayısı azdır.
- Oturumların çoğu açık bir transaction içinde boşta bekler.

## İlk kontrol

Açık oturumları uygulamaya ve duruma göre sayın. Boşta bekleyen oturumların oranı %50'yi geçiyorsa bağlantı sızıntısından
şüphelenin. Oturumları tek tek sonlandırmayın; sızıntı sürdüğü için havuz birkaç dakikada yeniden dolar.

## Geri alma

Sızıntı yeni bir sürümden sonra başladıysa sürümü geri alın. Geri alma kararını olay yöneticisi verir. Geri aldıktan sonra
bağlantı sayısının en az 10 dakika sabit kaldığını doğrulayın.

## Havuz boyutu

Havuz boyutu örnek başına 100 bağlantıdır. Boyutu artırmak sızıntıyı gidermez, yalnızca geciktirir.
