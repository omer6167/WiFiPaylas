using System;
using System.IO;
using System.Net.Security;
using System.Security.Authentication;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Globalization;

public class Lan {
    public string Name;
    public IPAddress Ip, Mask;
    public int Score;
    public override string ToString() { return Name+"    ·    "+Ip; }
    public bool Contains(IPAddress ip) {
        byte[] a=ip.GetAddressBytes(), b=Ip.GetAddressBytes(), m=Mask.GetAddressBytes();
        for(int i=0;i<4;i++) if((a[i]&m[i])!=(b[i]&m[i])) return false;
        return IsPrivate(a);
    }
    static bool IsPrivate(byte[] a) {
        return a[0]==10 || (a[0]==192 && a[1]==168) || (a[0]==172 && a[1]>=16 && a[1]<=31);
    }
    public static List<Lan> All() {
        var result=new List<Lan>();
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces()) {
            if(n.OperationalStatus!=OperationalStatus.Up || n.NetworkInterfaceType==NetworkInterfaceType.Loopback ||
                n.NetworkInterfaceType==NetworkInterfaceType.Tunnel) continue;
            var p=n.GetIPProperties();
            foreach(var u in p.UnicastAddresses) {
                if(u.Address.AddressFamily!=AddressFamily.InterNetwork || !IsPrivate(u.Address.GetAddressBytes()) ||
                   u.IPv4Mask==null || u.IPv4Mask.Equals(IPAddress.Any)) continue;
                result.Add(new Lan {Name=n.Name,Ip=u.Address,Mask=u.IPv4Mask,
                    Score=(n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?4:0)+(p.GatewayAddresses.Count>0?2:0)});
            }
        }
        return result.OrderByDescending(n=>n.Score).ToList();
    }
}
public sealed partial class Share : IDisposable {
    readonly object gate=new object(), io=new object();
    readonly HashSet<TcpClient> clients=new HashSet<TcpClient>();
    readonly Lan lan;
    FileStream file;
    string disposition, root;
    long size;
    public volatile int Percent;
    readonly TransferMode mode;
    readonly string folder;
    TcpListener listener;
    volatile bool stopped;
    public volatile string State="İndirme bekleniyor";
    public int Sending { get { return Interlocked.CompareExchange(ref sending,0,0); } }
    int sending;
    long sentPrefix;

    public bool Secure {get;private set;}
    public Share(string path,Lan network,TimeSpan duration,bool secure)
        : this(TransferMode.Send,new[]{path},null,network,duration,secure) {}
    void SetDownload(FileStream source,string name) {
        file=source;
        size=file.Length;
        string ascii=new string(name.Select(c=>c>=' ' && c<127 && c!='"' && c!='\\' && c!='%' ? c:'_').ToArray());
        disposition="attachment; filename=\""+ascii+"\"; filename*=UTF-8''"+Uri.EscapeDataString(name);
    }
    public Share(TransferMode direction,string[] paths,string destination,Lan network,TimeSpan duration,bool secure,FileStream archive=null) {
        if(duration<=TimeSpan.Zero || duration>TimeSpan.FromHours(1)) throw new ArgumentOutOfRangeException("duration");
        Secure=secure;
        lan=network;
        mode=direction;
        try {
            if(mode==TransferMode.Send) {
                if(paths.Length==1) SetDownload(OpenLocal(paths[0]),Path.GetFileName(paths[0]));
                else SetDownload(archive??Pack(paths,CancellationToken.None),"WiFiPaylas.zip");
            } else {
                if(mode==TransferMode.Receive) folder=LocalFolder(destination);
                State="Gönderen telefon bekleniyor";
            }
            if(Secure) {
                certificate=Issue(network.Ip);
                using(var sha=SHA256.Create()) Fingerprint=BitConverter.ToString(sha.ComputeHash(certificate.RawData)).Replace("-",":");
            }
            listener=new TcpListener(network.Ip,Secure?8171:8172);
            listener.ExclusiveAddressUse=true;
            try {listener.Start(12);} catch(SocketException e) {
                if(e.SocketErrorCode!=SocketError.AddressAlreadyInUse) throw;
                listener=new TcpListener(network.Ip,0);
                listener.ExclusiveAddressUse=true;
                listener.Start(12);
            }
            root=(Secure?"https://":"http://")+listener.LocalEndpoint;
            current=new Access(root,Secure,mode!=TransferMode.Send);
            Until=DateTime.UtcNow.Add(duration);
            lifetime=new Timer(delegate { Finish("Süre doldu. Paylaşım kapandı."); },null,duration,Timeout.InfiniteTimeSpan);
            var t=new Thread(Accept); t.IsBackground=true; t.Start();
        } catch { Dispose(); throw; }
    }
    void Accept() {
        while(!stopped) {
            TcpClient client;
            try { client=listener.AcceptTcpClient(); }
            catch(SocketException) { if(!stopped) Finish("Ağ bağlantısı kesildi."); return; }
            catch(ObjectDisposedException) { return; }
            lock(gate) {
                if(stopped || clients.Count>=12 || !lan.Contains(((IPEndPoint)client.Client.RemoteEndPoint).Address)) {
                    client.Close(); continue;
                }
                clients.Add(client);
            }
            ThreadPool.QueueUserWorkItem(Handle,client);
        }
    }
    static void Write(Stream s,string text) {
        byte[] data=Encoding.ASCII.GetBytes(text);
        s.Write(data,0,data.Length);
    }
    static void Empty(Stream s,string status) {
        Write(s,"HTTP/1.1 "+status+"\r\nConnection: close\r\nContent-Length: 0\r\n\r\n");
    }
    static string[] Headers(Stream s) {
        byte[] buffer=new byte[16384];
        var watch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<buffer.Length && watch.ElapsedMilliseconds<10000;i++) {
            int c=s.ReadByte(); if(c<0) return null;
            buffer[i]=(byte)c;
            if(i>=3 && buffer[i-3]==13 && buffer[i-2]==10 && buffer[i-1]==13 && c==10)
                return Encoding.ASCII.GetString(buffer,0,i-3).Split(new[]{"\r\n"},StringSplitOptions.None);
        }
        return null;
    }
    static bool Number(string s,out long v) {
        return long.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out v);
    }
    bool Range(string value,out long start,out long end) {
        start=0; end=size-1;
        if(size==0 || !value.StartsWith("bytes=",StringComparison.OrdinalIgnoreCase)) return false;
        var parts=value.Substring(6).Split('-');
        if(parts.Length!=2) return false;
        long val;
        if(parts[0]=="") {
            if(!Number(parts[1],out val) || val<=0) return false;
            start=Math.Max(0,size-val);
        } else {
            if(!Number(parts[0],out start) || start>=size) return false;
            if(parts[1]!="") {
                if(!Number(parts[1],out val) || val<start) return false;
                end=Math.Min(end,val);
            }
        }
        return true;
    }
    void Handle(object arg) {
        var client=(TcpClient)arg;
        bool sendingNow=false,complete=false;
        string received=null;
        Stream stream=null;
        try {
            client.ReceiveTimeout=8000; client.SendTimeout=30000;
            var ip=((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
            stream=client.GetStream();
            if(Secure) {
                var tls=new SslStream(stream,false);
                stream=tls;
                tls.AuthenticateAsServer(certificate,false,SslProtocols.Tls12,false);
            }
            var lines=Headers(stream); if(lines==null) return;
            var req=lines[0].Split(' ');
            if(req.Length!=3 || Field(lines,"Host")!=new Uri(Url).Authority || stopped || DateTime.UtcNow>=Until) {
                Empty(stream,"404 Not Found"); return;
            }
            var session=current;
            if(!Authorize(stream,lines,req,ip,session)) return;
            if(session.Upload) {
                if(req[0]=="HEAD") {Empty(stream,"200 OK");return;}
                if(req[0]=="GET") {UploadPage(stream,session);return;}
                lock(gate) {
                    if(current==session && !stopped && Interlocked.CompareExchange(ref sending,1,0)==0) sendingNow=true;
                }
                if(!sendingNow) {Empty(stream,"409 Conflict");return;}
                client.ReceiveTimeout=30000;
                lock(io) {
                    if(!stopped) Upload(stream,lines,session,ref received);
                }
                return;
            }
            long start=0,end=size-1;
            string range=lines.FirstOrDefault(s=>s.StartsWith("Range:",StringComparison.OrdinalIgnoreCase));
            bool partial=range!=null && req[0]=="GET";
            if(partial && !Range(range.Substring(6).Trim(),out start,out end)) {
                Empty(stream,"416 Range Not Satisfiable\r\nContent-Range: bytes */"+size); return;
            }
            if(req[0]=="GET") {
                if(Interlocked.CompareExchange(ref sending,1,0)!=0) {Empty(stream,"409 Conflict");return;}
                sendingNow=true;
                if(start>sentPrefix) {
                    Empty(stream,"416 Range Not Satisfiable\r\nContent-Range: bytes */"+size);
                    return;
                }
            }
            Write(stream,"HTTP/1.1 "+(partial?"206 Partial Content":"200 OK")+"\r\n"+
                "Connection: close\r\nCache-Control: private, no-store\r\nAccept-Ranges: bytes\r\n"+
                "Content-Type: application/octet-stream\r\nX-Content-Type-Options: nosniff\r\n"+
                "Content-Disposition: "+disposition+"\r\n"+
                (partial?"Content-Range: bytes "+start+"-"+end+"/"+size+"\r\n":"")+
                "Content-Length: "+(end-start+1)+"\r\n\r\n");
            if(req[0]=="HEAD") return;

            var block=new byte[131072]; long pos=start;
            while(pos<=end && !stopped && DateTime.UtcNow<Until) {
                int count;
                lock(io) {
                    if(stopped) return;
                    file.Position=pos;
                    count=file.Read(block,0,(int)Math.Min(block.Length,end-pos+1));
                }
                if(count==0) throw new EndOfStreamException();
                stream.Write(block,0,count);
                pos+=count;
                sentPrefix=Math.Max(sentPrefix,pos);
                Percent=(int)(100.0*pos/size);
                State="Gönderiliyor  ·  %"+Percent;
            }
            if(pos>end && !stopped) {
                stream.Flush();
                complete=end==size-1;
                State=complete?"Dosya gönderildi":"Kısmi aktarım";
            }
        } catch(Exception ex) {
            if(!(ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception || ex is CryptographicException || ex is AuthenticationException || ex is IOException || ex is SocketException || ex is InvalidOperationException || ex is ObjectDisposedException)) throw;
            if(sendingNow && !stopped) State="Aktarım kesildi. Yeniden deneyebilirsin.";
        } finally {
            try { if(stream!=null) stream.Dispose(); } catch(IOException) {} catch(ObjectDisposedException) {}
            if(received!=null) complete=true;
            if(sendingNow && !complete) Interlocked.Exchange(ref sending,0);
            lock(gate) clients.Remove(client);
            client.Close();
            if(complete) {
                Finish(received??"Dosya gönderildi. Tek kullanımlık bağlantı kapandı.");
                Interlocked.Exchange(ref sending,0);
            }
        }
    }
    public void Dispose() {
        Finish("Paylaşım kapandı. Eski bağlantı artık geçersiz.");
        // Wait for pending staging-file cleanup even when the timer closed the listener first.
        lock(io) {}
    }
    void Finish(string why) {
        lock(gate) {
            if(stopped) return;
            Reason=why;
            stopped=true;
            if(lifetime!=null) lifetime.Dispose();
            if(listener!=null) listener.Stop();
            foreach(var c in clients) c.Close();
        }
        lock(io) if(file!=null) file.Dispose();
        if(certificate!=null) certificate.Dispose();
    }
}
