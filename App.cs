using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Shapes;
using Microsoft.Win32;
using QRCoder;
using System.Net.NetworkInformation;
using System.Globalization;
using System.Threading;

[assembly:AssemblyTitle("Wi-Fi Paylaş")]
[assembly:AssemblyProduct("Wi-Fi Paylaş")]
[assembly:AssemblyVersion("2.2.0.0")]
public class MainApp {
    public Window win;
    public Share server;
    string selected;
    Button toggle,choose,copy,refresh;
    ComboBox nets;
    TextBox url;
    TextBlock footer,display,info;
    Image qr;
    DispatcherTimer progress=new DispatcherTimer(), copied=new DispatcherTimer();
    static Stream Resource(string name) { return typeof(MainApp).Assembly.GetManifestResourceStream(name); }
    public static void Init() {
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs e) {
            if(new AssemblyName(e.Name).Name!="QRCoder") return null;
            using(var s=Resource("QRCoder.dll")) using(var buf=new MemoryStream()) {
                s.CopyTo(buf);return Assembly.Load(buf.ToArray());
            }
        };
        Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("tr-TR");
        Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("tr-TR");
    }
    [STAThread] public static void Main(string[] args) {
        Init();
        try {
            var app=new Application();
            var ui=new MainApp();
            if(args.Length==1) ui.SelectFile(args[0]);
            else if(args.Length>1) ui.Note("Tek seferde bir dosya seç.");
            app.Run(ui.win);
        } catch(Exception e) { MessageBox.Show(e.GetBaseException().Message,"Wi-Fi Paylaş"); }
    }
    public T Find<T>(string name) where T:class {return win.FindName(name) as T;}
    static SolidColorBrush ColorOf(string hex) {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    }
    static BitmapImage Icon() {
        var b=new BitmapImage(); using(var s=Resource("logo.png")) {
            b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad; b.StreamSource=s;b.EndInit();
        }
        return b;
    }
    static BitmapSource RenderQR(string text) {
        using(var g=new QRCodeGenerator())
        using(var data=g.CreateQrCode(text,QRCodeGenerator.ECCLevel.M)) {
            int n=data.ModuleMatrix.Count, k=214/n, w=n*k;
            byte[] bits=new byte[w*w];
            for(int y=0;y<w;y++)
                for(int x=0;x<w;x++)
                    bits[y*w+x]=(byte)(data.ModuleMatrix[y/k][x/k]?0:255);
            return BitmapSource.Create(w,w,96,96,PixelFormats.Gray8,null,bits,w);
        }
    }
    public MainApp() {
        using(var x=Resource("Window.xaml")) win=(Window)XamlReader.Load(x);
        win.Icon=Find<Image>("Logo").Source=Icon();
        win.MinHeight=Math.Min(win.MinHeight,SystemParameters.WorkArea.Height);
        win.MinWidth=Math.Min(win.MinWidth,SystemParameters.WorkArea.Width);
        win.Height=Math.Min(win.Height,SystemParameters.WorkArea.Height);
        win.Width=Math.Min(win.Width,SystemParameters.WorkArea.Width);
        toggle=Find<Button>("Toggle"); choose=Find<Button>("Choose");copy=Find<Button>("Copy");
        refresh=Find<Button>("Refresh");nets=Find<ComboBox>("Networks");url=Find<TextBox>("Url");
        footer=Find<TextBlock>("Footer");display=Find<TextBlock>("FileName");info=Find<TextBlock>("Info");qr=Find<Image>("QR");
        choose.Click+=delegate {
            var picker=new OpenFileDialog { Title="Paylaşılacak dosyayı seç",Filter="Tüm dosyalar|*.*", CheckFileExists=true, DereferenceLinks=false };
            if(picker.ShowDialog(win)==true) SelectFile(picker.FileName);
        };
        refresh.Click+=delegate {Reload();};
        nets.SelectionChanged+=delegate{Ready();};
        toggle.Click+=delegate { if(server==null) Start(); else if(CanStop()) Stop(); };
        copy.Click+=delegate {
            try {
                Clipboard.SetDataObject(url.Text,true);
                copy.Content="Kopyalandı";copied.Stop();copied.Start();
            } catch { url.Focus();url.SelectAll();Note("Kopyalamak için Ctrl+C tuşlarına bas.");}
        };
        copied.Interval=TimeSpan.FromSeconds(1.8);
        copied.Tick+=delegate { copied.Stop();copy.Content="Bağlantıyı kopyala"; };
        progress.Interval=TimeSpan.FromMilliseconds(350);
        progress.Tick+=delegate {
            UpdateStatus();
        };
        Find<RadioButton>("Easy").Checked+=delegate { ShowMode(); };
        Find<RadioButton>("Encrypted").Checked+=delegate { ShowMode(); };
        ShowMode();
        Find<Button>("Certificate").Click+=delegate {
            var fp=server==null?"Paylaşım açıldığında SHA-256 parmak izi burada görünür.":
                "SHA-256 parmak izi\n"+server.Fingerprint.Substring(0,47)+"\n"+server.Fingerprint.Substring(48);
            MessageBox.Show(win,"Her paylaşımda geçici, kendinden imzalı bir HTTPS sertifikası oluşturulur. Tarayıcı güven uyarısı gösterebilir. Alıcı cihazdaki sertifikanın SHA-256 parmak izini aşağıdaki değerle karşılaştır. Eşleşmiyorsa veya doğrulayamıyorsan PIN girme.\n\n"+fp,"Yerel HTTPS sertifikası",MessageBoxButton.OK,MessageBoxImage.Information);
        };
        win.AllowDrop=true;
        win.PreviewDragOver+=delegate(object sender,DragEventArgs e) {
            bool ok=server==null && e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects=ok?DragDropEffects.Copy:DragDropEffects.None;
            Find<Rectangle>("Frame").Fill=ColorOf(ok?"#DDEBFF":"#F4F8FF");e.Handled=true;
        };
        win.PreviewDragLeave+=delegate { Find<Rectangle>("Frame").Fill=ColorOf("#F4F8FF"); };
        win.PreviewDrop+=delegate(object sender,DragEventArgs e) {
            Find<Rectangle>("Frame").Fill=ColorOf("#F4F8FF");
            e.Handled=true;
            if(server!=null) return;
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths==null || paths.Length!=1) Note("Tek seferde bir dosya bırak.");
            else SelectFile(paths[0]);
        };
        win.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
            if(!CanStop()) e.Cancel=true; else Stop();
        };
        win.Closed+=delegate {NetworkChange.NetworkAddressChanged-=Changed;};
        NetworkChange.NetworkAddressChanged+=Changed;
        Reload();
    }
    bool SecureMode {get {return Find<RadioButton>("Encrypted").IsChecked==true;}}
    void ShowMode() {
        bool secure=SecureMode;
        Find<TextBlock>("ModeInfo").Text=(secure?"HTTPS":"HTTP")+"  ·  PIN  ·  Tek kullanımlık bağlantı";
        Find<TextBlock>("ModeInfo").Foreground=ColorOf(secure?"#306154":"#465A76");
        Find<Button>("Certificate").Visibility=secure?Visibility.Visible:Visibility.Collapsed;
        Find<TextBlock>("PlainWarning").Visibility=secure?Visibility.Collapsed:Visibility.Visible;
    }
    public void UpdateStatus() {
        if(server==null) return;
        if(server.Stopped) {Stop();return;}
        var left=server.Until-DateTime.UtcNow;
        if(left<TimeSpan.Zero) left=TimeSpan.Zero;
        Find<TextBlock>("Clock").Text=left.ToString(@"hh\:mm\:ss");
        info.Text=server.State;
        if(server.Used && copy.IsEnabled) {
            copy.IsEnabled=false;copied.Stop();copy.Content="Bağlantı kullanıldı";
            qr.Source=null;url.Clear();url.ToolTip=null;
            Find<FrameworkElement>("Empty").Visibility=Visibility.Visible;
            Find<TextBlock>("Waiting").Text="PIN doğrulandı.\nYeni bir istek kabul edilmez.";
            Find<TextBlock>("Hint").Text="İndirme bitene kadar pencereyi açık tut.";
            Find<TextBlock>("Pin").Text="✓";Find<TextBlock>("PinTip").Text="PIN kullanıldı.";
            Find<TextBlock>("Placeholder").Text="Bağlantı kilitlendi";
            Find<TextBlock>("Placeholder").Visibility=Visibility.Visible;
        }
    }
    void Changed(object sender,EventArgs args) {
        win.Dispatcher.BeginInvoke(new Action(delegate {
            var current=nets.SelectedItem as Lan;
            if(server!=null) {
                try {if(Lan.All().Any(n=>n.Ip.Equals(current.Ip) && n.Name==current.Name && n.Mask.Equals(current.Mask))) return;}
                catch {}
                Stop();Reload();Note("Ağ değiştiği için paylaşım kapatıldı.");
            } else Reload();
        }));
    }
    void Reload() {
        var previous=nets.SelectedItem as Lan;
        try {
            var items=Lan.All();
            nets.ItemsSource=items;
            nets.SelectedItem=items.FirstOrDefault(n=>previous!=null && n.Ip.Equals(previous.Ip)) ?? items.FirstOrDefault();
        } catch { nets.ItemsSource=null; }
        Note(nets.SelectedItem==null?"Yerel ağ bulunamadı. Wi-Fi veya Ethernet’e bağlanıp ağları yenile.":
            "Yalnızca seçtiğin dosya paylaşılır. Pencereyi kapattığında paylaşım durur.");
        Ready();
    }
    void Ready() {toggle.IsEnabled=server!=null || (selected!=null && nets.SelectedItem!=null);}
    void Note(string message) {footer.Text=message;}
    static string Size(long size) {
        double v=size; int i=0;string[] units={"B","KB","MB","GB","TB"};
        while(v>=1000 && i<4) {v/=1000;i++;}
        return v.ToString("0.##")+" "+units[i];
    }
    public void SelectFile(string path) {
        if(server!=null) return;
        try {
            var f=new FileInfo(path);
            if(!f.Exists || f.FullName.StartsWith(@"\\") || (f.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException();
            info.Text=Size(f.Length);display.Text=f.Name;display.ToolTip=f.FullName;
            selected=f.FullName;
            Find<TextBlock>("FileSymbol").Text="\uE8A5";
            choose.Content="Dosyayı değiştir";
            Note(nets.SelectedItem==null?"Bir yerel ağa bağlanıp ağları yenile.":"Paylaşımı açana kadar dosyaya ağdan erişilemez.");
        } catch {
            selected=null;display.Text="Dosyayı buraya bırak";display.ToolTip=null;
            info.Text="veya bilgisayarından seç";choose.Content="Dosya seç";
            Find<TextBlock>("FileSymbol").Text="\uE898";
            Note("Bilgisayarında kayıtlı tek bir dosya seç. Klasörleri önce ZIP yapabilirsin.");
        }
        Ready();
    }
    bool CanStop() {
        return server==null || server.Stopped || server.Sending==0 || MessageBox.Show(win,
            "İndirme sürüyor. Paylaşımı kapatırsan aktarım kesilecek. Kapatılsın mı?",
            "Wi-Fi Paylaş",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    public void Start() {
        if(selected==null || nets.SelectedItem==null || server!=null) return;
        try {
            var option=(ComboBoxItem)Find<ComboBox>("Duration").SelectedItem;
            var currentFile=new FileInfo(selected);
            if(!currentFile.Exists || (currentFile.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Dosya değişti. Lütfen yeniden seç.");
            server=new Share(selected,(Lan)nets.SelectedItem,TimeSpan.FromMinutes(Int32.Parse((string)option.Tag)),SecureMode);
            qr.Source=RenderQR(server.Url);
            url.Text=server.Url;url.ToolTip=url.Text;
            SetActive(true);
            UpdateStatus();progress.Start();
            Note(SecureMode?"Tarayıcı güven uyarısı verirse sertifika parmak izini doğrulamadan PIN girme.":
                "Kolay modu yalnızca güvendiğin ağda kullan. Modu değiştirmek için önce paylaşımı kapat.");
        } catch(Exception e) {
            Stop();
            MessageBox.Show(win,e.GetBaseException().Message,"Paylaşım açılamadı",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
    }
    public void Stop() {
        if(server==null) return;
        server.Dispose();string why=server.Reason;server=null;
        progress.Stop();copied.Stop();
        qr.Source=null;url.Clear();url.ToolTip=null;copy.Content="Bağlantıyı kopyala";
        SetActive(false);
        SelectFile(selected);
        if(selected!=null) Note(why);
    }
    void SetActive(bool on) {
        Find<FrameworkElement>("Modes").IsEnabled=!on;
        Find<ComboBox>("Duration").Visibility=on?Visibility.Collapsed:Visibility.Visible;
        Find<Border>("ClockBox").Visibility=on?Visibility.Visible:Visibility.Collapsed;
        Find<TextBlock>("Pin").Text=on?server.Pin.Substring(0,3)+" "+server.Pin.Substring(3):"—";
        Find<TextBlock>("PinTip").Text=on?"Alıcıya bağlantıdan ayrı ilet.":"Paylaşımı açınca oluşturulur.";
        Find<TextBlock>("Waiting").Text="Paylaşımı açtığında QR kod\nburada görünecek.";
        Find<TextBlock>("Placeholder").Text="Henüz bağlantı yok";
        nets.IsEnabled=refresh.IsEnabled=choose.IsEnabled=!on;copy.IsEnabled=on;
        Find<FrameworkElement>("Empty").Visibility=Find<TextBlock>("Placeholder").Visibility=on?Visibility.Collapsed:Visibility.Visible;
        Find<TextBlock>("Status").Text=on?"Paylaşım açık":"Paylaşım kapalı";
        Find<TextBlock>("Status").Foreground=ColorOf(on?"#006548":"#465A76");
        Find<Ellipse>("Dot").Fill=ColorOf(on?"#00895F":"#61718B");
        Find<Border>("Badge").Background=ColorOf(on?"#D2F5E6":"#E1E7F0");
        toggle.Content=on?"Paylaşımı kapat":"Paylaşımı aç";
        toggle.Background=ColorOf(on?"#BF2F44":"#1853D3");
        Find<TextBlock>("Hint").Text=on?"QR kodu okut, PIN’i gir ve İndir’e dokun.":"İki cihaz da aynı ağda olmalı.";
        choose.Content=on?Size(new FileInfo(selected).Length):"Dosyayı değiştir";
        Ready();
    }
}
