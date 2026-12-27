# Wi-Fi Paylaş yol haritası

## V4 Web · Bilgisayarsız telefondan telefona aktarım

**Durum — Planlandı.** Geliştirme henüz başlamadı. [V3 Windows](KULLANIM.md) yerel ağda internetsiz paylaşım için kullanılmaya devam edecek. V3’te iki telefon arasındaki aktarımı bilgisayar yönetiyor.

V4’te iki kişi yalnızca telefonlarının tarayıcısını kullanarak dosya paylaşabilecek. Bilgisayar, uygulama kurulumu veya üyelik gerekmeyecek. Web sayfasını açmak ve telefonları eşleştirmek için internet erişimi gerekecek.

### Kullanım

1. Gönderen, web sayfasında bir veya birden fazla dosya seçer. Sayfa tek kullanımlık bir bağlantı, QR kod ve altı haneli PIN oluşturur.
2. Alıcı QR kodu okutur veya bağlantıyı açar. Ayrı iletilen PIN’i ilk doğru giren cihaz oturuma katılır. Gönderenden ikinci bir onay istenmez.
3. İki telefon arasında doğrudan bağlantı kurulunca dosyalar şifreli olarak aktarılır. İki taraf da ilerlemeyi görür ve aktarım bitene kadar sayfayı açık tutar.
4. Aktarım tamamlandığında, gönderen iptal ettiğinde, süre dolduğunda veya beş kez yanlış PIN girildiğinde bağlantı geçersiz olur.

### Aylık altyapı maliyeti hedefi · 0 TL

| Bileşen | İlk sürüm için plan |
| --- | --- |
| Web sayfası | Cloudflare Pages’in ücretsiz adresini kullan. Alan adı satın alma. |
| Eşleştirme | Cloudflare Workers Free ve gerekirse ücretsiz Durable Objects ile kısa süreli oturumları yönet. Dosya içeriğini bu hizmetlere gönderme. |
| Aktarım | WebRTC veri kanalı ve ücretsiz STUN hizmetiyle telefonlar arasında doğrudan bağlantı kur. Dosyaları bulutta saklama. |
| Kota | Ücretli hizmetleri etkinleştirme. Ücretsiz kota dolarsa yeni oturumları durdur ve kullanıcıya daha sonra tekrar denemesini söyle. |

**Bağlantı sınırı.** Bazı mobil operatörler ve kısıtlı Wi-Fi ağları doğrudan bağlantıyı engelleyebilir. İlk sürümde dosya trafiğini ileten TURN sunucusu kullanılmayacak. Bağlantı kurulamazsa iki telefonu aynı Wi-Fi ağına bağlayıp yeniden deneme seçeneği gösterilecek. Farklı ağlarda aktarım garantisi verilmeyecek.

### Yayın öncesi kontroller

- [ ] Android Chrome ve iPhone Safari ile iki yönde, hem aynı Wi-Fi ağında hem de farklı ağlarda gerçek cihaz testleri yap.
- [ ] Büyük dosyalarda bellek kullanımını, çoklu seçimde dosya bütünlüğünü ve ekran kilitlendiğinde aktarımın davranışını kontrol et.
- [ ] Yanlış PIN, ikinci alıcı, süresi dolmuş bağlantı, iptal ve bağlantı kesintisi senaryolarını doğrula.
- [ ] Dosya içeriğinin eşleştirme hizmetine ulaşmadığını ve kota aşımında ücretli hizmete geçilmediğini doğrula.
- [ ] Yayından önce [Pages](https://developers.cloudflare.com/pages/functions/pricing/), [Workers](https://developers.cloudflare.com/workers/platform/limits/), [Durable Objects](https://developers.cloudflare.com/durable-objects/platform/pricing/) ve [STUN](https://developers.cloudflare.com/realtime/turn/faq/) için güncel ücretsiz kullanım koşullarını kontrol et.
