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
        scene.Measure(new Size(850,627));scene.Arrange(new Rect(0,0,850,627));scene.UpdateLayout();
        ui.win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate {}));
        var image=new RenderTargetBitmap(850,627,96,96,PixelFormats.Pbgra32);
        image.Render(scene);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
        using(var f=File.Create(path)) enc.Save(f);
    }

    class Answer {
        public int Code;
        public string Location, SetCookie, Policy;
        public byte[] Data;
    }
    static Answer Send(Share server,string path=null,string pin=null,CookieContainer cookies=null,int offset=-1,int end=-1,bool follow=false,string origin=null,bool invalidKey=false,Answer loadedForm=null) {
        var req=(HttpWebRequest)WebRequest.Create(new Uri(new Uri(server.Url),path??server.Url));
        req.Proxy=null;req.AllowAutoRedirect=follow;req.Timeout=10000;req.KeepAlive=false;
        req.CookieContainer=cookies??new CookieContainer();
        req.ServerCertificateValidationCallback=delegate(object sender,System.Security.Cryptography.X509Certificates.X509Certificate cert,
            System.Security.Cryptography.X509Certificates.X509Chain chain,System.Net.Security.SslPolicyErrors errors){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(cert.GetRawCertData())).Replace("-",":")==server.Fingerprint;
        };
        if(offset>=0) {if(end>=0)req.AddRange(offset,end);else req.AddRange(offset);}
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
            }
            ui.Find<RadioButton>("Easy").IsChecked=true;
            ui.Start();var last=ui.server;
            Verify(!last.Secure && last.Url.StartsWith("http://"),"switch back to easy");ui.win.Close();Closed(last);
            return 0;
        } catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally { if(ui!=null)ui.Stop(); if(File.Exists(file)) File.Delete(file); }
    }
}
