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
[assembly:AssemblyVersion("3.0.1.0")]
public class MainApp {
    public Window win;
    public Share server;
    string[] selected;
    public string Destination=DefaultFolder();
    string shown;
    CancellationTokenSource packing;
    static string DefaultFolder() {
        const string key=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders";
        string folder=null;
        try {folder=Registry.GetValue(key,"{374DE290-123F-4565-9164-39C4925E467B}",null) as string;} catch {}
        return System.IO.Path.Combine(folder??System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),"Wi-Fi Paylaş");
    }
    TransferMode Direction { get {
        return Find<RadioButton>("Receive").IsChecked==true?TransferMode.Receive:
            Find<RadioButton>("Relay").IsChecked==true?TransferMode.Relay:TransferMode.Send;
    } }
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
            if(args.Length>0) ui.SelectFiles(args);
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
        foreach(string name in new[]{"Send","Receive","Relay"})
            Find<RadioButton>(name).Checked+=delegate { RefreshDirection(); };
        choose.Click+=delegate {
            if(Direction==TransferMode.Receive) {
                using(var pickerFolder=new System.Windows.Forms.FolderBrowserDialog {
                    Description="Gelen dosyaların kaydedileceği yerel klasörü seç",SelectedPath=Destination }) {
                    if(pickerFolder.ShowDialog()==System.Windows.Forms.DialogResult.OK) {
                        Destination=pickerFolder.SelectedPath;RefreshDirection();
                    }
                }
                return;
            }
            var picker=new OpenFileDialog { Multiselect=true,Title="Paylaşılacak dosyaları seç",Filter="Tüm dosyalar|*.*", CheckFileExists=true, DereferenceLinks=false };
            if(picker.ShowDialog(win)==true) SelectFiles(picker.FileNames);
        };
        refresh.Click+=delegate {Reload();};
        nets.SelectionChanged+=delegate{Ready();};
        toggle.Click+=delegate { if(packing!=null) packing.Cancel(); else if(server==null) Start(); else if(CanStop()) Stop(); };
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
            bool ok=Direction==TransferMode.Send && server==null && packing==null && e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects=ok?DragDropEffects.Copy:DragDropEffects.None;
            Find<Rectangle>("Frame").Fill=ColorOf(ok?"#DDEBFF":"#F4F8FF");e.Handled=true;
        };
        win.PreviewDragLeave+=delegate { Find<Rectangle>("Frame").Fill=ColorOf("#F4F8FF"); };
        win.PreviewDrop+=delegate(object sender,DragEventArgs e) {
            Find<Rectangle>("Frame").Fill=ColorOf("#F4F8FF");
            e.Handled=true;
            if(server!=null || packing!=null || Direction!=TransferMode.Send) return;
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths!=null) SelectFiles(paths);
        };
        win.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
            if(packing!=null) packing.Cancel();
            if(!CanStop()) e.Cancel=true; else Stop();
        };
        win.Closed+=delegate {NetworkChange.NetworkAddressChanged-=Changed;};
        NetworkChange.NetworkAddressChanged+=Changed;
        Reload();RefreshDirection();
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
        if(shown!=server.Url) {
            shown=server.Url;
            qr.Source=RenderQR(shown);
            url.Text=shown;url.ToolTip=shown;
            copied.Stop();copy.Content="Bağlantıyı kopyala";
            SetActive(true);
            if(Direction==TransferMode.Relay && !server.Uploading) {
                display.Text="2. Alıcı telefonu bağla";
                Find<TextBlock>("LinkLabel").Text="Alıcı telefon · 2 / 2";
                Note("Yeni QR kodu alıcı telefona okut. Kod, gönderen telefonda da görünüyor.");
            }
        }
        Find<ProgressBar>("Meter").Value=server.Percent;
        if(server.Used && copy.IsEnabled) {
            copy.IsEnabled=false;copied.Stop();copy.Content="Bağlantı kullanıldı";
            qr.Source=null;url.Clear();url.ToolTip=null;
            Find<FrameworkElement>("Empty").Visibility=Visibility.Visible;
            Find<TextBlock>("Waiting").Text="PIN doğrulandı.\nYeni bir istek kabul edilmez.";
            Find<TextBlock>("Hint").Text="Aktarım bitene kadar pencereyi açık tut.";
            Find<TextBlock>("Pin").Text="✓";Find<TextBlock>("PinTip").Text="PIN kullanıldı.";
            Find<TextBlock>("Placeholder").Text="Bağlantı kilitlendi";
            Find<TextBlock>("Placeholder").Visibility=Visibility.Visible;
        }
    }
    void Changed(object sender,EventArgs args) {
        win.Dispatcher.BeginInvoke(new Action(delegate {
            if(packing!=null) packing.Cancel();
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
    void Ready() {toggle.IsEnabled=server!=null || packing!=null || ((Direction!=TransferMode.Send || selected!=null) && nets.SelectedItem!=null);}
    void Note(string message) {footer.Text=message;}
    static string Size(long size) {
        double v=size; int i=0;string[] units={"B","KB","MB","GB","TB"};
        while(v>=1000 && i<4) {v/=1000;i++;}
        return v.ToString("0.##")+" "+units[i];
    }
    void RefreshDirection() {
        bool send=Direction==TransferMode.Send, receive=Direction==TransferMode.Receive;
        choose.Visibility=send || receive?Visibility.Visible:Visibility.Collapsed;
        Find<TextBlock>("SelectionLabel").Text=send?"Paylaşılacak dosyalar":receive?"Kayıt klasörü":"İki telefon arasında aktarım";
        Find<TextBlock>("LinkLabel").Text=send?"İndirme bağlantısı":receive?"Gönderen telefon":"Gönderen telefon · 1 / 2";
        Find<TextBlock>("Hint").Text=send||receive?"İki cihaz da aynı ağda olmalı.":"Bilgisayar ve iki telefon aynı ağda olmalı.";
        Find<TextBlock>("FileSymbol").Text=send?(selected==null?"\uE898":"\uE8A5"):receive?"\uE8B7":"\uE8EA";
        display.ToolTip=null;
        if(send) {
            if(selected!=null) {SelectFiles(selected);return;}
            display.Text="Dosyaları buraya bırak"; info.Text="veya bilgisayarından seç";
            choose.Content="Dosya seç";
            Note("Birden fazla dosya tek ZIP olarak gönderilir. Pencereyi kapattığında paylaşım durur.");
        } else if(receive) {
            display.Text=Destination;display.ToolTip=Destination;
            info.Text="Aynı adlı dosyalar numaralandırılır.";
            choose.Content="Klasör seç";
            Note("PIN’i bilen ilk cihaz en fazla 100 dosya (4 GB) gönderebilir. Yalnızca güvendiğin dosyaları aç.");
        } else {
            display.Text="1. Gönderen telefonu bağla";
            info.Text="Yükleme bitince alıcı için yeni QR kod çıkar.";
            Note("Bilgisayar geçici bir kopya tutar. İndirme bitince veya paylaşım kapanınca kopya silinir.");
        }
        if(nets.SelectedItem==null) Note("Yerel ağa bağlanıp ağları yenile.");
        Ready();
    }
    public void SelectFile(string path) {SelectFiles(new[]{path});}
    public void SelectFiles(string[] paths) {
        if(server!=null || packing!=null || Direction!=TransferMode.Send) return;
        try {
            var files=paths.Select(path=>new FileInfo(path)).ToArray();
            if(files.Length==0 || files.Any(f=>!f.Exists || f.FullName.StartsWith(@"\\") || (f.Attributes&FileAttributes.ReparsePoint)!=0))
                throw new IOException();
            info.Text=Size(files.Sum(f=>f.Length))+(files.Length>1?"  ·  Tek ZIP olarak gönderilir":"");
            display.Text=files.Length==1?files[0].Name:files.Length+" dosya seçildi";
            display.ToolTip=string.Join("\n",files.Take(10).Select(f=>f.FullName));
            selected=files.Select(f=>f.FullName).ToArray();
            Find<TextBlock>("FileSymbol").Text="\uE8A5";
            choose.Content="Seçimi değiştir";
            Note(nets.SelectedItem==null?"Bir yerel ağa bağlanıp ağları yenile.":"Paylaşımı açana kadar dosyalara ağdan erişilemez.");
        } catch {
            selected=null;RefreshDirection();
            Note("Bilgisayarında kayıtlı dosyaları seç. Klasörleri önce ZIP yapabilirsin.");
        }
        Ready();
    }
    bool CanStop() {
        return server==null || server.Stopped || server.Sending==0 || MessageBox.Show(win,
            "Aktarım sürüyor. Paylaşımı kapatırsan aktarım kesilecek. Kapatılsın mı?",
            "Wi-Fi Paylaş",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    public async void Start() {
        if((Direction==TransferMode.Send && selected==null) || nets.SelectedItem==null || server!=null || packing!=null) return;
        FileStream archive=null;
        try {
            var option=(ComboBoxItem)Find<ComboBox>("Duration").SelectedItem;
            if(Direction==TransferMode.Send && selected.Length>1) {
                packing=new CancellationTokenSource();
                try {
                    Find<FrameworkElement>("Directions").IsEnabled=choose.IsEnabled=nets.IsEnabled=refresh.IsEnabled=false;
                    info.Text="ZIP hazırlanıyor…";toggle.Content="İptal et";
                    var token=packing.Token;
                    archive=await System.Threading.Tasks.Task.Run(()=>Share.Pack(selected,token));
                    token.ThrowIfCancellationRequested();
                } finally {
                    packing.Dispose();packing=null;
                    Find<FrameworkElement>("Directions").IsEnabled=choose.IsEnabled=nets.IsEnabled=refresh.IsEnabled=true;
                    toggle.Content="Paylaşımı aç";RefreshDirection();
                }
            }
            server=new Share(Direction,selected,Destination,(Lan)nets.SelectedItem,TimeSpan.FromMinutes(Int32.Parse((string)option.Tag)),SecureMode,archive);
            archive=null;
            UpdateStatus();progress.Start();
            Note(SecureMode?"Tarayıcı güven uyarısı verirse sertifika parmak izini doğrulamadan PIN girme.":
                "Kolay modu yalnızca güvendiğin ağda kullan. Modu değiştirmek için önce paylaşımı kapat.");
        } catch(OperationCanceledException) { Note("ZIP hazırlığı iptal edildi."); }
        catch(Exception e) {
            Stop();
            MessageBox.Show(win,e.GetBaseException().Message,"Paylaşım açılamadı",MessageBoxButton.OK,MessageBoxImage.Warning);
        } finally {if(archive!=null) archive.Dispose();}
    }
    public void Stop() {
        if(server==null) return;
        server.Dispose();string why=server.Reason;server=null;
        progress.Stop();copied.Stop();
        qr.Source=null;url.Clear();url.ToolTip=null;copy.Content="Bağlantıyı kopyala";
        SetActive(false);
        shown=null;RefreshDirection();Note(why);
    }
    void SetActive(bool on) {
        Find<FrameworkElement>("Directions").IsEnabled=Find<FrameworkElement>("Modes").IsEnabled=!on;
        Find<ProgressBar>("Meter").Visibility=on?Visibility.Visible:Visibility.Collapsed;
        choose.Visibility=on?Visibility.Collapsed:Visibility.Visible;
        Find<ComboBox>("Duration").Visibility=on?Visibility.Collapsed:Visibility.Visible;
        Find<Border>("ClockBox").Visibility=on?Visibility.Visible:Visibility.Collapsed;
        Find<TextBlock>("Pin").Text=on?server.Pin.Substring(0,3)+" "+server.Pin.Substring(3):"—";
        Find<TextBlock>("PinTip").Text=on?"Bağlantıdan ayrı ilet.":"Paylaşımı açınca oluşturulur.";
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
        Find<TextBlock>("Hint").Text=on && server.Uploading?"QR kodu okut, PIN’i gir ve dosyaları seç.":"QR kodu okut, PIN’i gir ve İndir’e dokun.";
        Ready();
    }
}
