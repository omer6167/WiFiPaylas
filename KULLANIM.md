# Wi-Fi Paylaş 3.0

Dosya aktarımı için bilgisayarı ve telefonları güvendiğin aynı yerel ağa bağla.

Her açılışta **Kolay mod** seçilidir. Pencerenin üstünden mod seçebilirsin.

- **Kolay mod** HTTP kullanır. Sertifika gerekmez. PIN ve dosya şifrelenmeden gönderilir. Bu modu yalnızca güvendiğin ağlarda ve hassas olmayan dosyalar için kullan.
- **Güvenli mod** HTTPS kullanır. Her paylaşımda geçici bir sertifika oluşturulur. Sertifika doğrulama adımı aşağıda anlatılmıştır.

Her iki modda da bağlantı tek kullanımlıktır. Doğru PIN’i ilk giren cihaz ilgili bağlantıyı kullanır. Bilgisayarda ek onay gerekmez. Paylaşım sırasında modu değiştirmek için önce paylaşımı kapat.

## Telefondan bilgisayara

1. **Bilgisayara al** sekmesini seç. Dosyalar varsayılan olarak **İndirilenler → Wi-Fi Paylaş** klasörüne kaydedilir. Başka bir yerel klasör seçebilirsin.
2. Ağı ve süreyi belirle. **Paylaşımı aç** düğmesine bas.
3. Telefonda QR kodu okut veya bağlantıyı tarayıcıda aç. PIN’i girip **Devam et** düğmesine dokun.
4. **Dosya seç** ile fotoğrafları, videoları veya belgeleri seç. **Gönder** düğmesine dokun. Kaydedildi mesajını görene kadar sayfayı açık tut.

Bir seferde en çok 100 dosya ve toplam 4 GB gönderebilirsin. İlerlemeyi telefonda ve bilgisayarda görebilirsin. Aynı isimdeki dosyalar korunur. Örneğin ikinci `foto.jpg` dosyası `foto (1).jpg` olarak kaydedilir. Dosyalar otomatik açılmaz. Yalnızca güvendiğin kişilerden dosya al ve açmadan önce kontrol et. Windows kısayolları, bazı sistem dosyaları ve geçersiz veya çok uzun dosya adları reddedilir.

## Telefondan telefona

1. Bilgisayarda **Telefondan telefona** sekmesine geç ve **Paylaşımı aç** düğmesine bas.
2. Gönderen telefon bilgisayar ekranındaki ilk QR kodu okutup PIN’i girsin. Dosyaları seçip göndersin.
3. Gönderen telefon ve bilgisayar **alıcı için yeni QR kod ve PIN** gösterir. Alıcı bu kodu okutup yeni PIN ile indirir. Çoklu seçimde bir ZIP dosyası iner.

Windows bilgisayar iki telefon arasında aracı olur. Paylaşım kapanınca bilgisayardaki geçici kopya silinir. Her iki adım da aynı süreyi kullanır. Büyük dosyalarda daha uzun süre seç ve bilgisayarın diskinde yeterli boş alan olduğundan emin ol. İndirme bitmeden pencereyi kapatma.

## Bilgisayardan gönderme

1. **Bilgisayardan gönder** sekmesinde dosyaları uygulamaya sürükle veya **Dosya seç** düğmesine bas. Birden fazla dosya geçici bir ZIP içinde gönderilir.
2. Yerel ağı ve kapanma süresini seç. Süre dolduğunda devam eden aktarım da kesilir. Büyük dosyalar için daha uzun bir süre seç.
3. **Paylaşımı aç** düğmesine bas. Alıcı QR kodu okutsun veya bağlantıyı tarayıcıda açsın.
4. **Yalnızca Güvenli modda** uygulama kendinden imzalı bir HTTPS sertifikası kullanır. Güven uyarısı görürsen alıcıdaki sertifikanın SHA-256 parmak izini **Sertifika bilgisi** ekranıyla karşılaştır. Doğrulayamıyorsan PIN girme. Uygulama güvenilir kök sertifika yüklemez.
5. PIN’i bağlantıdan ayrı ilet. Alıcı altı rakamı girip **İndir** düğmesine bassın.
6. Doğru PIN girildiğinde ilk bağlantı kullanımdan kalkar. İndirme ilk alıcının IP adresi ve tarayıcı oturumuyla sınırlıdır. Yarım kalan aktarım için aynı tarayıcıda devam etmeyi dene. Gerekirse yeni bir paylaşım aç.

Gönderim bitince sunucu kapanır. Dosyanın alıcı cihazına kaydedildiğini alıcıdan doğrula. Beş yanlış PIN, süre sonu, pencerenin kapanması veya **Paylaşımı kapat** düğmesi de erişimi sonlandırır.

## Kaynak kodu

- `App.cs` ve `Window.xaml` masaüstü arayüzünü içerir.
- `Share.cs` yerel ağ seçimini ve dosya aktarımını yönetir.
- `Transfers.cs` gelen dosyaları, geçici kopyaları ve ZIP paketlerini yönetir. `Mobile.html` telefondaki yükleme sayfasıdır.
- `Secure.cs` HTTPS, PIN ve tarayıcı oturumunu yönetir.
- `Build.ps1` uygulamayı yerel .NET Framework derleyicisiyle oluşturur. `-Test` seçeneği ayrıca `Check.exe` üretir. Test çalışırken yalnızca otomatik üretilen örnek dosya kullanılır.
- QR üretimi için QRCoder 1.7.0 kullanılır. Lisans metni `LICENSE-QRCoder.txt` dosyasındadır.
