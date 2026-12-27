using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Text;
using System.Net;
using QRCoder;

public enum TransferMode { Send, Receive, Relay }

public sealed partial class Share {
    const long MaxBytes=4L*1024*1024*1024;
    const int MaxFiles=100;
    const int Block=131072;

    static FileStream TempFile() {
        return new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),
            FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,Block,FileOptions.DeleteOnClose);
    }
    static FileStream OpenLocal(string path) {
        if(Path.GetFullPath(path).StartsWith(@"\\") || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Yerel bir dosya seç.");
        return File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
    }
    static string Unique(string name,ISet<string> names) {
        string result=name;
        for(int i=1;!names.Add(result);i++) result=Numbered(name,i);
        return result;
    }
    static string Numbered(string name,int i) {
        return Path.GetFileNameWithoutExtension(name)+" ("+i+")"+Path.GetExtension(name);
    }
    public static FileStream Pack(string[] paths,CancellationToken cancel) {
        var result=TempFile();
        try {
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var bytes=new byte[Block];
            using(var zip=new ZipArchive(result,ZipArchiveMode.Create,true,Encoding.UTF8)) {
                foreach(string path in paths) {
                    cancel.ThrowIfCancellationRequested();
                    string name=Unique(Path.GetFileName(path),names);
                    using(var input=OpenLocal(path))
                    using(var output=zip.CreateEntry(name,CompressionLevel.NoCompression).Open()) {
                        int n;
                        while((n=input.Read(bytes,0,Block))!=0) {
                            cancel.ThrowIfCancellationRequested();
                            output.Write(bytes,0,n);
                        }
                    }
                }
            }
            return result;
        } catch {result.Dispose();throw;}
    }
    static string LocalFolder(string path) {
        string full=Path.GetFullPath(path);
        if(full.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(full)).DriveType==DriveType.Network)
            throw new IOException("Bilgisayarda yerel bir klasör seç.");
        var dir=Directory.CreateDirectory(full);
        for(var d=dir;d!=null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0) throw new IOException("Bağlantı olmayan yerel bir klasör seç.");
        return dir.FullName;
    }
    static bool ValidName(string name) {
        if(name.Length==0 || name.Length>180 || name.Trim()!=name || name.EndsWith(".") ||
            name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
            name.Any(c=>char.IsControl(c) || char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)) return false;
        string stem=name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if(new[]{"CON","AUX","PRN","NUL","CONIN$","CONOUT$","CLOCK$"}.Contains(stem) ||
            (stem.Length==4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && "0123456789¹²³".Contains(stem[3]))) return false;
        string lower=name.ToLowerInvariant();
        if(lower=="desktop.ini" || lower=="autorun.inf") return false;
        return !new[]{".url",".lnk",".scf",".library-ms",".search-ms",".searchconnector-ms",".local",".theme",".website"}
            .Contains(Path.GetExtension(lower));
    }
    sealed class Item {
        public string Name, Part;
        public long Length;
    }
    static List<Item> Manifest(Stream input,int length,long expected) {
        var bytes=new byte[length];
        for(int i=0;i<length;) {
            int n=input.Read(bytes,i,length-i);
            if(n==0) throw new EndOfStreamException();
            i+=n;
        }
        var result=new List<Item>();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string row in Encoding.ASCII.GetString(bytes).Split('\n')) {
            int colon=row.IndexOf(':');
            long size;
            if(result.Count>=MaxFiles || colon<=0 || !Number(row.Substring(0,colon),out size) || size>expected) return null;
            string name=WebUtility.UrlDecode(row.Substring(colon+1));
            if(!ValidName(name)) return null;
            result.Add(new Item{Name=Unique(name,names),Length=size});
            expected-=size;
        }
        return expected==0?result:null;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string path,uint access,uint share,
        IntPtr security,uint creation,uint flags,IntPtr template);
    static void MarkDownloaded(string part) {
        // Mark the new file before moving it, so Windows can apply its download protections.
        using(var handle=CreateFile(part+":Zone.Identifier",0x40000000,0,IntPtr.Zero,1,0,IntPtr.Zero)) {
            if(handle.IsInvalid) throw new IOException("Dosya kaynağı işaretlenemedi.");
            using(var stream=new FileStream(handle,FileAccess.Write)) Write(stream,"[ZoneTransfer]\r\nZoneId=3\r\n");
        }
    }
    static void Commit(Item item,string target) {
        // Move without replacement, including if another program created the name during upload.
        for(int i=0;i<10000;i++) {
            string path=Path.Combine(target,i==0?item.Name:Numbered(item.Name,i));
            try {File.Move(item.Part,path);item.Part=null;return;}
            catch(IOException) {if(!File.Exists(path) && !Directory.Exists(path)) throw;}
        }
        throw new IOException("Dosya adı kullanılıyor.");
    }
    void UploadPage(Stream stream,Access session) {
        string nonce=Token();
        using(var reader=new StreamReader(typeof(Share).Assembly.GetManifestResourceStream("Mobile.html"))) {
            string page=reader.ReadToEnd().Replace("{nonce}",nonce).Replace("{key}",session.uploadKey)
                .Replace("{target}",mode==TransferMode.Relay?"Telefona gönder":"Bilgisayara gönder")
                .Replace("{mode}",Secure?"HTTPS":"HTTP · Şifresiz")
                .Replace("{hint}",mode==TransferMode.Relay?"Yükleme bitince diğer telefon bu ekrandaki yeni QR kodu okutabilir.":"Dosyalar bilgisayarda seçilen klasöre kaydedilecek.");
            Reply(stream,"200 OK",page,"",nonce);
        }
    }
    static string Handoff(Access next) {
        using(var generator=new QRCodeGenerator())
        using(var data=generator.CreateQrCode(next.Url,QRCodeGenerator.ECCLevel.M))
        using(var qr=new PngByteQRCode(data)) {
            return next.Url+"\n"+next.Pin+"\n"+Convert.ToBase64String(qr.GetGraphic(7));
        }
    }
    void Upload(Stream input,string[] lines,Access session,ref string received) {
        var origin=Field(lines,"Origin");
        if(Field(lines,"X-Transfer-Key")!=session.uploadKey || (origin!="" && origin!="null" && origin!=root)
            || Field(lines,"Sec-Fetch-Site")=="cross-site") {Empty(input,"403 Forbidden");return;}
        long length,header;
        if(Field(lines,"Content-Type")!="application/octet-stream" || Field(lines,"Transfer-Encoding")!="" ||
            !Number(Field(lines,"Content-Length"),out length) || !Number(Field(lines,"X-Manifest"),out header)
            || header<1 || header>196608 || length<header || length-header>MaxBytes) {
            Empty(input,"413 Payload Too Large");return;
        }
        if(Field(lines,"Expect").Equals("100-continue",StringComparison.OrdinalIgnoreCase)) Write(input,"HTTP/1.1 100 Continue\r\n\r\n");
        long total=length-header;
        var items=Manifest(input,(int)header,total);
        if(items==null) {Empty(input,"422 Unprocessable Entity");return;}

        FileStream temp=null;
        try {
            bool relay=mode==TransferMode.Relay;
            if(relay) temp=TempFile();
            else LocalFolder(folder);
            var bytes=new byte[Block];
            long done=0;
            using(var zip=relay && items.Count>1?new ZipArchive(temp,ZipArchiveMode.Create,true,Encoding.UTF8):null) {
                foreach(var item in items) {
                    if(stopped) return;
                    Stream output;
                    if(relay) output=zip==null?(Stream)temp:zip.CreateEntry(item.Name,CompressionLevel.NoCompression).Open();
                    else {
                        string part=Path.Combine(folder,Guid.NewGuid().ToString("N")+".part");
                        output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                        item.Part=part;
                    }
                    try {
                        for(long left=item.Length;left>0;) {
                            if(stopped) return;
                            int n=input.Read(bytes,0,(int)Math.Min(Block,left));
                            if(n==0) throw new EndOfStreamException();
                            output.Write(bytes,0,n);
                            done+=n;left-=n;
                            Percent=(int)(100.0*done/total);
                            State=items.Count+" dosya alınıyor  ·  %"+Percent;
                        }
                    } finally {if(output!=temp) output.Dispose();}
                }
            }
            string result="OK";
            if(relay) {
                var next=new Access(root,Secure,false,session.Pin);
                result=Handoff(next);
                lock(gate) {
                    if(stopped || DateTime.UtcNow>=Until) return;
                    SetDownload(temp,items.Count==1?items[0].Name:"WiFiPaylas.zip");
                    temp=null;
                    Percent=0;
                    State=items.Count+" dosya hazır  ·  Alıcı bekleniyor";
                    current=next;
                }
            } else {
                LocalFolder(folder);
                if(new DriveInfo(Path.GetPathRoot(folder)).DriveFormat=="NTFS")
                    foreach(var item in items) MarkDownloaded(item.Part);
                lock(gate) {
                    if(stopped || DateTime.UtcNow>=Until) return;
                    foreach(var item in items) {
                        if(Path.Combine(folder,item.Name).Length>=260) throw new IOException("Dosya yolu çok uzun.");
                    }
                    foreach(var item in items) Commit(item,folder);
                    received=items.Count+" dosya kaydedildi. Paylaşım kapandı.";
                }
            }
            Reply(input,"200 OK",result,"");
            input.Flush();
        } catch(Exception e) {
            if(!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
                 e is NotSupportedException || e is InvalidOperationException)) throw;
            if(!stopped && current==session && received==null) {
                State="Aktarım tamamlanamadı. Klasörü ve alanı kontrol et.";
                Empty(input,"500 Internal Server Error");
            }
        } finally {
            if(temp!=null) temp.Dispose();
            foreach(var item in items) if(item.Part!=null) {
                try {File.Delete(item.Part);} catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
    }
}
