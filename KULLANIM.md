# Wi-Fi Paylaş 2.2

Dosya aktarımı için bilgisayarı ve alıcı cihazı güvendiğin aynı yerel ağa bağla.

Her açılışta **Kolay mod** seçilidir. Pencerenin üstünden mod seçebilirsin.

- **Kolay mod** HTTP kullanır. Sertifika gerekmez. PIN ve dosya şifrelenmeden gönderilir. Bu modu yalnızca güvendiğin ağlarda ve hassas olmayan dosyalar için kullan.
- **Güvenli mod** HTTPS kullanır. Her paylaşımda geçici bir sertifika oluşturulur. Sertifika doğrulama adımı aşağıda anlatılmıştır.

Her iki modda da bağlantı tek kullanımlıktır. Doğru PIN’i ilk giren alıcı indirmeyi başlatır. Bilgisayarda ek onay gerekmez. Paylaşım sırasında modu değiştirmek için önce paylaşımı kapat.

## Dosya gönderme

1. Dosyayı uygulamaya sürükle veya **Dosya seç** düğmesine bas.
2. Yerel ağı ve kapanma süresini seç. Süre dolduğunda devam eden aktarım da kesilir. Büyük dosyalar için daha uzun bir süre seç.
3. **Paylaşımı aç** düğmesine bas. Alıcı QR kodu okutsun veya bağlantıyı tarayıcıda açsın.
4. **Yalnızca Güvenli modda** uygulama kendinden imzalı bir HTTPS sertifikası kullanır. Güven uyarısı görürsen alıcıdaki sertifikanın SHA-256 parmak izini **Sertifika bilgisi** ekranıyla karşılaştır. Doğrulayamıyorsan PIN girme. Uygulama güvenilir kök sertifika yüklemez.
5. PIN’i bağlantıdan ayrı ilet. Alıcı altı rakamı girip **İndir** düğmesine bassın.
6. Doğru PIN girildiğinde ilk bağlantı kullanımdan kalkar. İndirme ilk alıcının IP adresi ve tarayıcı oturumuyla sınırlıdır. Yarım kalan aktarım için aynı tarayıcıda devam etmeyi dene. Gerekirse yeni bir paylaşım aç.

Gönderim bitince sunucu kapanır. Dosyanın alıcı cihazına kaydedildiğini alıcıdan doğrula. Beş yanlış PIN, süre sonu, pencerenin kapanması veya **Paylaşımı kapat** düğmesi de erişimi sonlandırır.

## Kaynak kodu

- `App.cs` ve `Window.xaml` masaüstü arayüzünü içerir.
- `Share.cs` yerel ağ seçimini ve dosya aktarımını yönetir.
- `Secure.cs` HTTPS, PIN ve tarayıcı oturumunu yönetir.
- `Build.ps1` uygulamayı yerel .NET Framework derleyicisiyle oluşturur. `-Test` seçeneği ayrıca `Check.exe` üretir. Test çalışırken yalnızca otomatik üretilen örnek dosya kullanılır.
- QR üretimi için QRCoder 1.7.0 kullanılır. Lisans metni `LICENSE-QRCoder.txt` dosyasındadır.
