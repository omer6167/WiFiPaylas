using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;

public sealed partial class Share {
    static string Token() {
        byte[] b=new byte[24];
        using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(b);
        return Convert.ToBase64String(b).Replace('+','-').Replace('/','_');
    }
    static string NewPin() {
        byte[] b=new byte[4]; uint n;
        using(var rng=RandomNumberGenerator.Create()) {
            do { rng.GetBytes(b); n=BitConverter.ToUInt32(b,0); } while(n>=4294000000U);
        }
        return (n%1000000).ToString("D6",CultureInfo.InvariantCulture);
    }
    static X509Certificate2 Issue(IPAddress ip) {
        using(var rsa=new RSACng(2048)) {
            var request=new CertificateRequest("CN="+ip,rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            var san=new SubjectAlternativeNameBuilder(); san.AddIpAddress(ip);
            request.CertificateExtensions.Add(san.Build());
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") },false));
            var now=DateTimeOffset.UtcNow;
            using(var cert=request.CreateSelfSigned(now.AddMinutes(-5),now.AddHours(3))) {
                // Schannel needs a key handle that survives the RSA builder. No trust-store import.
                var password=Token();
                var raw=cert.Export(X509ContentType.Pfx,password);
                try {return new X509Certificate2(raw,password,X509KeyStorageFlags.UserKeySet);}
                finally {Array.Clear(raw,0,raw.Length);}
            }
        }
    }
    sealed class Access {
        public readonly string route="/"+Token().Substring(0,22), cookie, ticket, formKey=Token(), uploadKey=Token(), Pin, Url;
        public string owner;
        public int mistakes;
        public readonly bool Upload;
        public Access(string root,bool secure,bool upload,string previousPin=null) {
            Upload=upload;
            do { Pin=NewPin(); } while(Pin==previousPin);
            Url=root+route;
            cookie=(secure?"__Host-transfer=":"local-transfer=")+Token();
            ticket=route+(upload?"/u/":"/d/")+Token();
        }
    }
    volatile Access current;
    public string Pin { get {return current.Pin;} }
    public string Url { get {return current.Url;} }
    public bool Uploading { get {return current.Upload;} }
    public string Fingerprint {get;private set;}
    public DateTime Until {get;private set;}
    public bool Stopped {get{return stopped;}}
    public volatile string Reason;
    public bool Used {get {lock(gate) return current.owner!=null;} }
    Timer lifetime;
    X509Certificate2 certificate;
    static void Reply(Stream s,string status,string page,string extra,string nonce=null) {
        byte[] data=Encoding.UTF8.GetBytes(page);
        Write(s,"HTTP/1.1 "+status+"\r\nContent-Type: text/html; charset=utf-8\r\nConnection: close\r\n"+
            "Cache-Control: no-store\r\nReferrer-Policy: same-origin\r\nX-Frame-Options: DENY\r\n"+
            "Content-Security-Policy: default-src 'none'; "+
            (nonce==null?"":"script-src 'nonce-"+nonce+"'; connect-src 'self'; img-src data:; ")+
            "style-src 'unsafe-inline'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'\r\n"+
            "X-Content-Type-Options: nosniff\r\n"+extra+"Content-Length: "+data.Length+"\r\n\r\n");
        s.Write(data,0,data.Length);
    }
    string Form(Access a) {
        return Template.Replace("{title}",a.Upload?(mode==TransferMode.Relay?"Telefona gönder":"Bilgisayara gönder"):"Dosyayı indir")
        .Replace("{action}",a.Upload?"Devam et":"İndir")
        .Replace("{help}",a.Upload?"PIN’i gir, ardından göndereceğin dosyaları seç.":"6 haneli PIN’i gir. Doğru PIN ile indirme hemen başlar.")
        .Replace("{key}",a.formKey).Replace("{mode}",Secure?"Güvenli mod · HTTPS":"Kolay mod · HTTP")
        .Replace("{warning}",Secure?"":"<p style='color:#92400e'>PIN ve dosya şifrelenmeden iletilir. Yalnızca güvendiğin ağda kullan.</p>"); }
    const string Template=@"<!doctype html><html lang='tr'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>
<title>Wi-Fi Paylaş</title><style>
*{box-sizing:border-box}body{background:#f2f5fa;color:#172943;font:16px/1.5 system-ui;margin:0;padding:8vh 18px}
main{max-width:405px;margin:auto;background:white;padding:28px;border:1px solid #dae3ef;border-radius:20px}
small{font-weight:650;color:#1853d3}h1{font-size:25px;margin:12px 0}p{color:#536985;font-size:15px}
input,button{display:block;width:100%;padding:14px;margin-top:14px;border-radius:10px;font:inherit}
input{font-size:25px;border:1px solid #8dacee;text-align:center;letter-spacing:.32em}
button{background:#1853d3;color:white;border:0;font-weight:650}strong{color:#ad2946}</style>
<main><small>Wi-Fi Paylaş · {mode}</small><h1>{title}</h1>{warning}
<p>{help}</p>
<strong>{message}</strong><form method='post' autocomplete='off'>
<input type='hidden' name='key' value='{key}'>
<label for='pin'>Paylaşım PIN’i</label><input id='pin' type='password' name='pin' inputmode='numeric' pattern='[0-9]{3} ?[0-9]{3}' maxlength='7' required autocomplete='one-time-code'>
<button>{action}</button></form><p>Bu bağlantı tek kullanımlıktır.</p></main></html>";
    static string Field(string[] lines,string header) {
        var row=lines.Skip(1).FirstOrDefault(x=>x.StartsWith(header+":",StringComparison.OrdinalIgnoreCase));
        return row==null?"":row.Substring(header.Length+1).Trim();
    }
    bool Authorize(Stream connection,string[] lines,string[] req,string ip,Access a) {
        if(req[1]==a.ticket && (req[0]=="GET" || req[0]=="HEAD" || (a.Upload && req[0]=="POST"))) {
            bool auth;
            lock(gate) auth=current==a && !stopped && a.owner==ip && Field(lines,"Cookie").Split(';').Any(x=>x.Trim()==a.cookie);
            if(!auth) Empty(connection,"404 Not Found");
            return auth;
        }
        if(req[1]!=a.route || (req[0]!="GET" && req[0]!="HEAD" && req[0]!="POST")) {
            Empty(connection,"404 Not Found");return false;
        }
        if(Used) { Empty(connection,"410 Gone");return false; }
        if(req[0]=="HEAD") {Empty(connection,"200 OK");return false;}
        if(req[0]=="GET") {Reply(connection,"200 OK",Form(a).Replace("{message}",""),"");return false;}
        int length;
        if(!int.TryParse(Field(lines,"Content-Length"),NumberStyles.None,CultureInfo.InvariantCulture,out length)
            || length<1 || length>256 || Field(lines,"Transfer-Encoding")!="") {
            Empty(connection,"400 Bad Request");return false;
        }
        byte[] data=new byte[length];
        for(int n=0;n<data.Length;) {
            int read=connection.Read(data,n,data.Length-n); if(read==0) return false; n+=read;
        }
        // Some browsers suppress Origin. Always require the secret from this share's form.
        var origin=Field(lines,"Origin");
        var parts=Encoding.ASCII.GetString(data).Split('&');
        var pinField=parts.FirstOrDefault(x=>x.StartsWith("pin=",StringComparison.Ordinal));
        if((origin!="" && origin!="null" && origin!=new Uri(Url).GetLeftPart(UriPartial.Authority)) ||
            Field(lines,"Sec-Fetch-Site")=="cross-site" ||
            !Field(lines,"Content-Type").Split(';')[0].Trim().Equals("application/x-www-form-urlencoded",StringComparison.OrdinalIgnoreCase) ||
            parts.Length!=2 || !parts.Contains("key="+a.formKey) || pinField==null) {
            Reply(connection,"403 Forbidden","Paylaşım sayfasını yeniden aç ve tekrar dene.","");return false;
        }
        var entered=WebUtility.UrlDecode(pinField.Substring(4)).Replace(" ","");
        if(entered.Length!=6 || entered.Any(c=>c<'0'||c>'9')) {
            Reply(connection,"200 OK",Form(a).Replace("{message}","Altı rakam gir."),"");return false;
        }
        string error=null; bool locked=false;
        lock(gate) {
            if(stopped || current!=a) return false;
            if(a.owner!=null || a.mistakes>=5 || DateTime.UtcNow>=Until) error="Bu bağlantı artık kullanılamıyor.";
            else if(entered!=a.Pin) {
                locked=++a.mistakes>=5;
                error="PIN yanlış. Kalan deneme sayısı "+(5-a.mistakes)+".";
            } else {
                // Claim the link inside the lock so concurrent PIN submissions cannot both win.
                a.owner=ip;
                State=a.Upload?"Telefondan dosya bekleniyor":"PIN doğrulandı. İndirme başlıyor.";
            }
        }
        if(error!=null) {
            if(locked) {
                try { Reply(connection,"403 Forbidden","Beş hatalı PIN nedeniyle paylaşım kapandı.",""); }
                finally { Finish("Beş hatalı PIN nedeniyle paylaşım kapandı."); }
            } else Reply(connection,"403 Forbidden",Form(a).Replace("{message}",error),"");
            return false;
        }
        string scope=Secure?"Path=/; Secure":"Path="+a.route;
        int seconds=Math.Max(1,(int)Math.Ceiling((Until-DateTime.UtcNow).TotalSeconds));
        Reply(connection,"303 See Other","","Location: "+a.ticket+"\r\nSet-Cookie: "+a.cookie+"; "+scope+"; Max-Age="+seconds+"; HttpOnly; SameSite=Strict\r\n");
        return false;
    }
}
