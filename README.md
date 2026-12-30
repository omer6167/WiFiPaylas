# Wi-Fi Paylaş

Aynı yerel ağda bilgisayardan telefona, telefondan bilgisayara veya iki telefon arasında dosya aktar. Telefonda QR kodu okut ve altı haneli PIN’i gir. Telefona uygulama kurman gerekmez. **Üç seçenekte de Windows bilgisayar açık kalır.** Dosyalar buluta yüklenmez.

**[Windows için indir · WiFiPaylas.exe](https://github.com/omer6167/WiFiPaylas/releases/latest/download/WiFiPaylas.exe)** &nbsp; · &nbsp; [Sürümler ve SHA-256](https://github.com/omer6167/WiFiPaylas/releases) &nbsp; · &nbsp; [Kullanım kılavuzu](KULLANIM.md) &nbsp; · &nbsp; [V4 Web yol haritası](ROADMAP.md)

Wi-Fi Paylaş, kişisel ve [ticari olmayan kullanım](LICENSE) için ücretsiz bir Windows uygulamasıdır. İndirmek için GitHub hesabı veya kurulum gerekmez. Bilgisayarda .NET Framework 4.8 veya üzeri, telefonlarda güncel bir tarayıcı gerekir.

![Wi-Fi Paylaş ana penceresi, örnek ağ adresiyle](docs/uygulama.png)

## İlk paylaşım

Cihazları aynı yerel ağa bağla ve Windows’ta **WiFiPaylas.exe** dosyasını aç. Aktarım yönünü seç, ağ ve süreyi kontrol edip **Paylaşımı aç** düğmesine bas.

| Yön | Nasıl kullanılır? |
| --- | --- |
| Bilgisayardan gönder | Dosyaları pencereye sürükle veya **Dosya seç** ile ekle. Telefonda QR kodu okut, PIN’i gir ve **İndir** düğmesine dokun. |
| Bilgisayara al | Varsayılan klasör **İndirilenler → Wi-Fi Paylaş**. İstersen **Klasör seç** ile değiştir. Telefonda QR kodu okut, PIN’i gir, dosyaları seçip gönder. Aynı adlı dosyalar numaralandırılır. |
| Telefondan telefona | Gönderen telefon ilk QR kod ve PIN ile dosyaları yükler. Alıcı, gönderen telefonun veya bilgisayarın ekranındaki **yeni** QR kodu okutur ve **yeni** PIN’i girer. Bilgisayardaki geçici kopya paylaşım kapanınca silinir. |

Telefondan tek seferde en fazla 100 dosya ve toplam 4 GB gönderebilirsin. Bilgisayara gelenler ayrı ayrı kaydedilir. Telefona birden fazla dosya gönderildiğinde tek ZIP iner. Tek dosya orijinal içeriğiyle iletilir.

Aktarım tamamlandığında paylaşım kapanır. **Paylaşımı kapat** düğmesiyle de istediğin an durdurabilirsin. Varsayılan süre 15 dakikadır ve iki telefon arasındaki aktarımın her iki adımını kapsar. Süre dolarsa devam eden aktarım da kesilir.

## Hangi modu seçmeliyim?

| Mod | Nasıl çalışır? |
| --- | --- |
| Kolay mod (varsayılan) | HTTP kullanır. **PIN ve dosya şifrelenmeden iletilir.** Yalnızca güvendiğin ağlarda, hassas olmayan dosyalar için kullan. |
| Güvenli mod | HTTPS kullanır. Her paylaşımda geçici, kendinden imzalı bir sertifika oluşturur. Alıcıdaki SHA-256 parmak izini **Sertifika bilgisi** ekranındaki değerle karşılaştır. Doğrulayamıyorsan PIN girme. |

Her bağlantıyı doğru PIN’i ilk giren cihaz kullanır. Bilgisayarda ayrıca onay istenmez. Aldığın dosyaları açmadan önce kaynağını kontrol et. Beş yanlış PIN girilirse paylaşım kapanır. Açık paylaşımın QR kodunu veya PIN’ini herkese açık yerlerde yayımlama.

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

İki modun aktarım testlerini çalıştırmak için özel IPv4 adresi olan bir yerel ağa bağlan. Testler otomatik oluşturulan örnek verilerle üç aktarım yönünü, PIN kontrollerini, dosya adlarını ve ZIP içeriğini sınar. Oluşan test ekran görüntüleri yerel ağ adresi ve geçici PIN içerebilir.

```powershell
.\Build.ps1 -Test
.\Check.exe
```

## Lisans

Bu yazılım [PolyForm Noncommercial 1.0.0](LICENSE) lisansıyla sunulur. Kişisel ve ticari olmayan amaçlarla kullanabilir, değiştirebilir ve paylaşabilirsin. Ticari kullanım bu lisansın kapsamında değildir, önce izin iste. Paylaşırken lisans metnini ve telif bildirimini koru. Bu lisans 3.0.1 sürümüyle başlar. 3.0.0 MIT lisansıyla yayımlanmıştı. [QRCoder’ın lisans bildirimi](LICENSE-QRCoder.txt) ayrıca geçerlidir.
