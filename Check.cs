using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Threading.Tasks;

public class Check {
    static void Verify(bool ok,string msg) {
        if(!ok) throw new Exception(msg);
        Console.WriteLine("OK "+msg);
    }
    static void Screen(MainApp ui,string path) {
        var scene=(FrameworkElement)ui.win.Content;
        scene.Measure(new Size(850,689));scene.Arrange(new Rect(0,0,850,689));scene.UpdateLayout();
        ui.win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate {}));
        var image=new RenderTargetBitmap(850,689,96,96,PixelFormats.Pbgra32);
        image.Render(scene);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
        using(var f=File.Create(path)) enc.Save(f);
    }

    class Answer {
        public int Code;
        public string Location, SetCookie, Policy;
        public byte[] Data;
    }
    static Answer Send(Share server,string path=null,string pin=null,CookieContainer cookies=null,int offset=-1,int end=-1,bool follow=false,string origin=null,bool invalidKey=false,Answer loadedForm=null,string manifest=null,string key=null,byte[] payload=null) {
        var req=(HttpWebRequest)WebRequest.Create(new Uri(new Uri(server.Url),path??server.Url));
        req.Proxy=null;req.AllowAutoRedirect=follow;req.Timeout=10000;req.KeepAlive=false;
        req.CookieContainer=cookies??new CookieContainer();
        req.ServerCertificateValidationCallback=delegate(object sender,System.Security.Cryptography.X509Certificates.X509Certificate cert,
            System.Security.Cryptography.X509Certificates.X509Chain chain,System.Net.Security.SslPolicyErrors errors){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(cert.GetRawCertData())).Replace("-",":")==server.Fingerprint;
        };
        if(offset>=0) {if(end>=0)req.AddRange(offset,end);else req.AddRange(offset);}
        if(manifest!=null) {
            var meta=Encoding.ASCII.GetBytes(manifest);
            req.Method="POST";req.ContentType="application/octet-stream";req.ContentLength=meta.Length+payload.Length;
            req.Headers["X-Manifest"]=meta.Length.ToString();
            req.Headers["X-Transfer-Key"]=key;
            req.Headers["Origin"]=origin??new Uri(server.Url).GetLeftPart(UriPartial.Authority);
            using(var output=req.GetRequestStream()) {
                output.Write(meta,0,meta.Length);output.Write(payload,0,payload.Length);
            }
        }
        if(pin!=null) {
            var form=loadedForm??Send(server);
            var match=System.Text.RegularExpressions.Regex.Match(Encoding.UTF8.GetString(form.Data),"name='key' value='([^']+)'");
            if(!match.Success) throw new Exception("Missing form key");
            byte[] bytes=Encoding.ASCII.GetBytes("key="+(invalidKey?"expired":match.Groups[1].Value)+"&pin="+WebUtility.UrlEncode(pin));
            req.Method="POST";req.ContentType="application/x-www-form-urlencoded";req.ContentLength=bytes.Length;
            req.Headers["Origin"]=origin??(form.Policy=="no-referrer"?"null":new Uri(server.Url).GetLeftPart(UriPartial.Authority));
            using(var output=req.GetRequestStream()) output.Write(bytes,0,bytes.Length);
        }
        HttpWebResponse resp;
        try {resp=(HttpWebResponse)req.GetResponse();}
        catch(WebException e){ if(e.Response==null) throw;resp=(HttpWebResponse)e.Response; }
        using(resp) using(var ms=new MemoryStream()) {
            resp.GetResponseStream().CopyTo(ms);
            return new Answer {Code=(int)resp.StatusCode,Location=resp.Headers["Location"],SetCookie=resp.Headers["Set-Cookie"],Policy=resp.Headers["Referrer-Policy"],Data=ms.ToArray()};
        }
    }
    static void Closed(Share s) {
        var u=new Uri(s.Url);
        Verify(SpinWait.SpinUntil(()=>s.Stopped && !System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties()
             .GetActiveTcpListeners().Any(l=>l.Port==u.Port && l.Address.ToString()==u.Host),3000),"listener stopped");
    }
    static void ZipCheck(byte[] bytes,string name,string other,byte[] data) {
        using(var zip=new System.IO.Compression.ZipArchive(new MemoryStream(bytes))) {
            Verify(zip.Entries.Count==2 && zip.Entries[0].FullName==name && zip.Entries[1].FullName==other,"ZIP filenames");
            using(var input=zip.Entries[0].Open()) using(var ms=new MemoryStream()) {
                input.CopyTo(ms);
                Verify(ms.ToArray().SequenceEqual(data),"ZIP file content");
            }
        }
    }
    static void Transfers(MainApp ui,Lan network,bool secure,string file,byte[] data) {
        string dir=Path.Combine(Path.GetTempPath(),"WiFi-check-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string name="Örnek ç+1.bin";
        string manifest=data.Length+":"+Uri.EscapeDataString(name)+"\n0:empty.txt";
        var original=Path.Combine(dir,name);
        var saved=Path.Combine(dir,"Örnek ç+1 (1).bin");
        var empty=Path.Combine(dir,"empty.txt");
        try {
            File.WriteAllText(original,"koru");
            ui.Destination=dir;
            if(!secure) {
                using(var interrupted=new Share(TransferMode.Receive,null,dir,network,TimeSpan.FromMinutes(1),false)) {
                    var cookies=new CookieContainer();
                    var auth=Send(interrupted,pin:interrupted.Pin,cookies:cookies);
                    var page=Encoding.UTF8.GetString(Send(interrupted,auth.Location,cookies:cookies).Data);
                    string key=System.Text.RegularExpressions.Regex.Match(page,"const key='([^']+)'").Groups[1].Value;
                    var target=new Uri(new Uri(interrupted.Url),auth.Location);
                    using(var socket=new System.Net.Sockets.TcpClient(target.Host,target.Port)) {
                        const string header="1000000:partial.txt";
                        var raw=Encoding.ASCII.GetBytes("POST "+target.AbsolutePath+" HTTP/1.1\r\nHost: "+target.Authority+
                            "\r\nCookie: "+cookies.GetCookieHeader(target)+"\r\nX-Transfer-Key: "+key+"\r\nX-Manifest: "+header.Length+
                            "\r\nContent-Type: application/octet-stream\r\nContent-Length: "+(1000000+header.Length)+"\r\n\r\n"+header+"test");
                        socket.GetStream().Write(raw,0,raw.Length);
                        Verify(SpinWait.SpinUntil(()=>Directory.GetFiles(dir,"*.part").Length==1,3000),"staged incomplete upload");
                        interrupted.Dispose();
                        Verify(Directory.GetFiles(dir).SequenceEqual(new[]{original}),"cancel cleans partial upload");
                    }
                }
            }
            foreach(string direction in new[]{"Receive","Relay","Relay"}) {
                bool relay=direction=="Relay",single=relay && File.Exists(empty);
                ui.Find<RadioButton>(direction).IsChecked=true;
                ui.Start();
                var s=ui.server;
                Verify(s.Uploading && !ui.Find<FrameworkElement>("Directions").IsEnabled,"upload active, direction locked");
                string url=s.Url,pin=s.Pin;
                var jar=new CookieContainer();
                var auth=Send(s,pin:pin,cookies:jar);
                ui.UpdateStatus();
                Verify(auth.Code==303 && Send(s,auth.Location).Code==404 && Send(s).Code==410,"upload claims one session");
                var page=Encoding.UTF8.GetString(Send(s,auth.Location,cookies:jar).Data);
                string key=System.Text.RegularExpressions.Regex.Match(page,"const key='([^']+)'").Groups[1].Value;
                Verify(key.Length==32 && page.Contains("multiple"),"mobile upload page");
                var blank=new byte[0];
                Verify(Send(s,auth.Location,cookies:jar,manifest:"0:x",key:"fake",payload:blank).Code==403,"upload key required");
                Verify(Send(s,auth.Location,cookies:jar,manifest:"0:x",key:key,payload:blank,origin:"https://example.invalid").Code==403,"cross-origin upload blocked");
                foreach(string bad in new[]{"0:..%2Fa","0:..%5Cb","0:aux.txt","0:test:stream","0:desktop.ini","0:a.lnk","2:a","0:%00",string.Join("\n",Enumerable.Repeat("0:a",101))}) {
                    Verify(Send(s,auth.Location,cookies:jar,manifest:bad,key:key,payload:blank).Code==422,"bad metadata rejected");
                }
                var reply=Send(s,auth.Location,cookies:jar,manifest:single?manifest.Split('\n')[0]:manifest,key:key,payload:data);
                Verify(reply.Code==200,"upload accepted");
                if(!relay) {
                    Closed(s);
                    Verify(File.ReadAllText(original)=="koru" && File.ReadAllBytes(saved).SequenceEqual(data) &&
                        new FileInfo(empty).Length==0 && Directory.GetFiles(dir).Length==3,"collision, empty file, exact bytes and no leftovers");
                } else {
                    ui.UpdateStatus();
                    var result=Encoding.UTF8.GetString(reply.Data).Split('\n');
                    Verify(s.Url!=url && s.Pin!=pin && !s.Uploading && result[0]==s.Url && result[1]==s.Pin &&
                        Convert.FromBase64String(result[2])[0]==137 && ui.Find<TextBox>("Url").Text==s.Url && ui.Find<Image>("QR").Source!=null,"new relay PIN, QR and URL on both screens");
                    Verify(Send(s,url).Code==404 && Send(s,auth.Location,cookies:jar).Code==404,"old sender links invalid");
                    var download=Send(s,pin:s.Pin,cookies:new CookieContainer(),follow:true);
                    Verify(download.Code==200,"independent browser receives");
                    if(single) {Verify(download.Data.SequenceEqual(data),"relay exact bytes");File.Delete(empty);}
                    else ZipCheck(download.Data,name,"empty.txt",data);
                    Closed(s);
                }
                ui.UpdateStatus();
            }
            ui.Find<RadioButton>("Send").IsChecked=true;
            using(var multi=new Share(TransferMode.Send,new[]{file,file},null,network,TimeSpan.FromMinutes(1),secure)) {
                var answer=Send(multi,pin:multi.Pin,follow:true);
                ZipCheck(answer.Data,Path.GetFileName(file),Path.GetFileNameWithoutExtension(file)+" (1).bin",data);
                Closed(multi);
            }
        } finally {
            ui.Stop();
            foreach(string path in new[]{original,saved,empty}) if(File.Exists(path)) File.Delete(path);
            Directory.Delete(dir);
        }
    }
    [STAThread] public static int Main() {
        MainApp.Init();
        var app=new Application();
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        ServicePointManager.Expect100Continue=false;
        MainApp ui=null;
        var file=Path.Combine(Environment.CurrentDirectory,"Örnek aktarım çşğ 17.bin");
        if(File.Exists(file)) throw new IOException("test file exists");
        try {
            ui=new MainApp();
            Verify(ui.Find<RadioButton>("Easy").IsChecked==true && ui.Find<RadioButton>("Encrypted").IsChecked==false,"easy default");
            Screen(ui,"closed.png");
            var toggle=ui.Find<Button>("Toggle");
            Verify(!toggle.IsEnabled,"empty selection disabled");
            var data=new byte[2150403];new Random(1).NextBytes(data);
            File.WriteAllBytes(file,data);
            ui.SelectFile(file);
            Verify(toggle.IsEnabled,"selection enabled");
            var network=(Lan)ui.Find<ComboBox>("Networks").SelectedItem;
            foreach(bool secure in new[]{false,true}) {
            Console.WriteLine(secure?"HTTPS":"HTTP");
            if(secure) ui.Find<RadioButton>("Encrypted").IsChecked=true;
            Verify(ui.Find<Button>("Certificate").Visibility==(secure?Visibility.Visible:Visibility.Collapsed) &&
                ui.Find<TextBlock>("PlainWarning").Visibility==(secure?Visibility.Collapsed:Visibility.Visible),"mode-specific controls");
            using(var timed=new Share(file,network,TimeSpan.FromMilliseconds(900),secure)) {
                Closed(timed); Verify(timed.Reason.Contains("doldu"),"time limit");
            }
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var first=ui.server;
            Verify(first.Url.StartsWith(secure?"https://":"http://") && first.Url==ui.Find<TextBox>("Url").Text && ui.Find<Image>("QR").Source!=null,"URL and QR");
            Verify(first.Secure==secure && (first.Fingerprint!=null)==secure && !ui.Find<FrameworkElement>("Modes").IsEnabled,"protocol and mode lock");
            Screen(ui,secure?"secure-open.png":"open.png");
            var welcome=Send(first);
            Verify(welcome.Policy=="same-origin","browser form preserves same-origin POST");
            Verify(Send(first,pin:first.Pin,origin:"null",invalidKey:true).Code==403 && !first.Used,"unverified form blocked");
            Verify(Send(first,pin:first.Pin,origin:"https://example.invalid").Code==403 && !first.Used,"foreign origin blocked");
            Verify(welcome.Code==200 && Encoding.UTF8.GetString(welcome.Data).Contains("<button>İndir</button>"),"PIN form");
            Verify(Encoding.UTF8.GetString(welcome.Data).Contains(secure?"Güvenli mod · HTTPS":"Kolay mod · HTTP"),"receiver mode label");
            Verify(Send(first,"/").Code==404,"unrelated path");
            var cookies=new CookieContainer();
            Verify(Send(first,pin:first.Pin=="123456"?"000000":"123456").Code==403 && !first.Used,"wrong PIN then retry");
            var approved=Send(first,pin:first.Pin.Insert(3," "),cookies:cookies,origin:"null");
            Verify(approved.Code==303 && first.Used,"PIN alone starts transfer");
            ui.UpdateStatus();
            Verify(ui.win.FindName("Approval")==null && !ui.Find<Button>("Copy").IsEnabled,"no desktop prompt and no second link");
            Verify(approved.SetCookie.Contains("HttpOnly") && approved.SetCookie.Contains("SameSite=Strict") &&
                approved.SetCookie.Contains("; Secure;")==secure && approved.SetCookie.StartsWith(secure?"__Host-transfer=":"local-transfer="),"session cookie flags");
            Verify(Send(first).Code==410,"consumed link");
            Verify(Send(first,approved.Location).Code==404,"cookie required");
            var target=new Uri(new Uri(first.Url),approved.Location);
            Verify(cookies.GetCookies(target).Count==1,"cookie available on download path");
            var invalid=Send(first,approved.Location,null,cookies,data.Length);
            Verify(invalid.Code==416,"invalid range "+invalid.Code);
            var a=Send(first,approved.Location,null,cookies,0,1023);
            Verify(a.Code==206 && a.Data.SequenceEqual(data.Take(1024)),"first part");
            SpinWait.SpinUntil(()=>first.Sending==0,1000);
            var b=Send(first,approved.Location,null,cookies,1024);
            Verify(b.Code==206 && b.Data.SequenceEqual(data.Skip(1024)),"resume exact");
            Closed(first);ui.UpdateStatus();
            Verify(ui.server==null && ui.Find<Image>("QR").Source==null && ui.Find<TextBox>("Url").Text=="","clears UI");
            ui.Start();var next=ui.server;
            Verify(next.Url!=first.Url && (!secure || next.Fingerprint!=first.Fingerprint),"fresh link");
            Verify(Send(next,new Uri(first.Url).AbsolutePath).Code==404,"old link");
            for(int i=0;i<5;i++) Verify(Send(next,null,next.Pin=="000000"?"111111":"000000").Code==403,"wrong PIN");
            Closed(next);ui.UpdateStatus();
            ui.Start();var full=ui.server;cookies=new CookieContainer();
            var auto=Send(full,null,full.Pin,cookies,-1,-1,true);
            Verify(auto.Code==200 && auto.Data.SequenceEqual(data),"full automatic redirect + download without sender action");
            Closed(full);ui.UpdateStatus();
            ui.Start();var race=ui.server;
            var loaded=Send(race);
            var requests=Enumerable.Range(0,2).Select(i=>Task.Factory.StartNew(
                ()=>Send(race,pin:race.Pin,loadedForm:loaded))).ToArray();
            Task.WaitAll(requests);
            Verify(requests.Count(r=>r.Result.Code==303)==1 &&
                requests.Count(r=>r.Result.SetCookie!=null)==1,"only one concurrent receiver");
            ui.Stop();Closed(race);
            ui.Start();var manual=ui.server;
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Closed(manual);
            Verify(ui.Find<FrameworkElement>("Modes").IsEnabled,"mode unlocked");
            Transfers(ui,network,secure,file,data);
            }
            ui.Find<RadioButton>("Easy").IsChecked=true;
            ui.Start();var last=ui.server;
            Verify(!last.Secure && last.Url.StartsWith("http://"),"switch back to easy");ui.win.Close();Closed(last);
            return 0;
        } catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally { if(ui!=null)ui.Stop(); if(File.Exists(file)) File.Delete(file); }
    }
}
