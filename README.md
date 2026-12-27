# Wi-Fi Paylaş

Windows bilgisayarındaki bir dosyayı aynı yerel ağdaki telefona, tablete veya başka bir bilgisayara gönder. Alıcı QR kodu okutur, altı haneli PIN’i girer ve dosyayı tarayıcıdan indirir. Dosya doğrudan iki cihaz arasında aktarılır.

**[Windows için indir · WiFiPaylas.exe](https://github.com/omer6167/WiFiPaylas/releases/latest/download/WiFiPaylas.exe)** &nbsp; · &nbsp; [Sürümler ve SHA-256](https://github.com/omer6167/WiFiPaylas/releases) &nbsp; · &nbsp; [Kullanım kılavuzu](KULLANIM.md)

Wi-Fi Paylaş ücretsiz ve [MIT lisanslı](LICENSE) bir Windows uygulamasıdır. İndirmek için GitHub hesabı veya kurulum gerekmez. Gönderen bilgisayarda .NET Framework 4.8 veya üzeri, alıcı cihazda bir tarayıcı yeterlidir.

![Wi-Fi Paylaş ana penceresi, örnek ağ adresiyle](docs/uygulama.png)

## İlk paylaşım

1. İki cihazı aynı yerel ağa bağla. Bilgisayarda `WiFiPaylas.exe` dosyasını aç.
2. Bir dosyayı pencereye sürükle veya **Dosya seç** düğmesini kullan.
3. Ağı, paylaşım modunu ve süreyi seç. **Paylaşımı aç** düğmesine bas.
4. Alıcı QR kodu okutsun veya bağlantıyı açsın. PIN’i ayrı ilet. Doğru PIN’i ilk giren kişi **İndir** düğmesine bastığında indirme başlar.

Gönderim tamamlandığında paylaşım kapanır. **Paylaşımı kapat** düğmesiyle de istediğin an durdurabilirsin. Zaman sınırı varsayılan olarak 15 dakikadır. Süre dolarsa devam eden aktarım da kesilir.

## Hangi modu seçmeliyim?

| Mod | Nasıl çalışır? |
| --- | --- |
| Kolay mod (varsayılan) | HTTP kullanır. **PIN ve dosya şifrelenmeden iletilir.** Yalnızca güvendiğin ağlarda, hassas olmayan dosyalar için kullan. |
| Güvenli mod | HTTPS kullanır. Her paylaşımda geçici, kendinden imzalı bir sertifika oluşturur. Alıcıdaki SHA-256 parmak izini **Sertifika bilgisi** ekranındaki değerle karşılaştır. Doğrulayamıyorsan PIN girme. |

Her iki modda da tek dosya paylaşılır. Bağlantı tek kullanımlıktır. Beş yanlış PIN girilirse paylaşım kapanır. Açık paylaşımın QR kodunu veya PIN’ini herkese açık yerlerde yayımlama.

## İndirdiğin dosyayı doğrula

Windows, dijital imzası bulunmayan bu uygulama için uyarı gösterebilir. Dosyayı bu deponun sürümlerinden indir. Aşağıdaki PowerShell komutunu dosyanın bulunduğu klasörde çalıştırıp sonucu aynı sürümün `SHA256SUMS.txt` dosyasıyla karşılaştırabilirsin.

```powershell
Get-FileHash .\WiFiPaylas.exe -Algorithm SHA256
```

## Kaynaktan derleme

Windows’ta PowerShell ile proje klasöründe çalıştır.

```powershell
.\Build.ps1
```

İlk derlemede betik [QRCoder 1.7.0](https://www.nuget.org/packages/QRCoder/1.7.0) paketini NuGet’ten alır, SHA-256 değerini doğrular ve kütüphaneyi tek bir `WiFiPaylas.exe` dosyasına gömer. QR kodlar bilgisayarda oluşturulur. [QRCoder lisansı](LICENSE-QRCoder.txt)

İki modun aktarım testlerini çalıştırmak için özel IPv4 adresi olan bir yerel ağa bağlan. Testler geçici bir örnek dosya paylaşır. Oluşan test ekran görüntüleri yerel ağ adresi ve geçici PIN içerebilir.

```powershell
.\Build.ps1 -Test
.\Check.exe
```

## Lisans

[MIT lisansı](LICENSE) kapsamında uygulamayı kullanabilir, değiştirebilir ve ticari amaçlarla da dağıtabilirsin. Yazılımı veya önemli bölümlerini paylaşırken telif hakkı ve lisans bildirimlerini koru. [QRCoder’ın lisans bildirimi](LICENSE-QRCoder.txt) ayrıca geçerlidir.
