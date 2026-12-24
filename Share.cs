using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.IO;
using System.Globalization;
using System.Text;
using System.Security.Cryptography;
using System.Threading;

public sealed class Lan {
    public IPAddress Address,Mask;
    public string Name;
    public int Rank;
    public override string ToString(){return Name+"   ·   "+Address;}
    public static bool Private(IPAddress ip) {
        byte[] a=ip.GetAddressBytes();
        return a.Length==4&&(a[0]==10||(a[0]==172&&a[1]>=16&&a[1]<=31)||(a[0]==192&&a[1]==168));
    }
    public bool Accepts(IPAddress peer) {
        if(IPAddress.IsLoopback(Address)) return IPAddress.IsLoopback(peer);
        if(!Private(peer)) return false;
        byte[] a=Address.GetAddressBytes(),b=peer.GetAddressBytes(),m=Mask.GetAddressBytes();
        for(int i=0;i<4;i++) if((a[i]&m[i])!=(b[i]&m[i])) return false;
        return true;
    }
    public static List<Lan> Available() {
        var list=new List<Lan>();
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
            if(nic.OperationalStatus!=OperationalStatus.Up) continue;
            try {
                var ip=nic.GetIPProperties();
                bool wifi=nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211;
                bool gateway=ip.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork);
                foreach(var u in ip.UnicastAddresses) if(Private(u.Address)&&u.IPv4Mask!=null) {
                    list.Add(new Lan{Address=u.Address,Mask=u.IPv4Mask,Name=wifi?"Wi-Fi":nic.Name,
                        Rank=(gateway?4:0)+(wifi?2:nic.NetworkInterfaceType==NetworkInterfaceType.Ethernet?1:0)});
                }
            } catch(NetworkInformationException) {}
        }
        return list.OrderByDescending(x=>x.Rank).ToList();
    }
}

public sealed class Share : IDisposable {
    public readonly List<FileStream> Files=new List<FileStream>();
    readonly HashSet<TcpClient> peers=new HashSet<TcpClient>();
    readonly Lan lan;
    TcpListener server;
    volatile bool stopped;
    readonly string path,host;
    readonly byte[][] pages=new byte[4][];
    public volatile bool English;
    public volatile bool Dark=true;
    public readonly string Url;
    public long Size;
    public int Opened,Active,Sent;
    public static string Pretty(long size,bool english=false) {
        double n=size; int i=0;
        while(n>=1024&&i<4){i++;n/=1024;}
        return n.ToString(i==0?"0":"0.#",CultureInfo.GetCultureInfo(english?"en-US":"ru-RU"))+" "+(english?new[]{"B","KB","MB","GB","TB"}:new[]{"Б","КБ","МБ","ГБ","ТБ"})[i];
    }
    static string Escape(string s) {return WebUtility.HtmlEncode(s);}
    public Share(Lan network,string[] names,bool compressed=false,bool english=false) {
        lan=network;English=english;
        try {
            if(names.Length==0||names.Length>200) throw new ArgumentException(english?"Select 1 to 200 files.":"Выбери от 1 до 200 файлов.");
            foreach(string name in names.Distinct(StringComparer.OrdinalIgnoreCase)) {
                if(!File.Exists(name)) throw new IOException(english?"Choose individual files. Zip a folder first.":"Перетащи отдельные файлы. Папку можно сначала упаковать в ZIP.");
                var f=new FileStream(name,FileMode.Open,FileAccess.Read,FileShare.Read);
                Files.Add(f); Size+=f.Length;
            }
            byte[] id=new byte[18];
            using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(id);
            path="/"+Convert.ToBase64String(id).Replace('+','-').Replace('/','_');
            server=new TcpListener(lan.Address,0);
            server.ExclusiveAddressUse=true;
            server.Start(16);
            host=server.LocalEndpoint.ToString();
            Url="http://"+host+path;
            string html;
            using(var reader=new StreamReader(typeof(Share).Assembly.GetManifestResourceStream("mobile"),Encoding.UTF8))html=reader.ReadToEnd();
            for(int lang=0;lang<2;lang++){
            bool en=lang!=0;
            string action=compressed?(en?"Download MP4":"Скачать MP4"):(en?"Download original":"Скачать оригинал");
            var rows=new StringBuilder();
            for(int i=0;i<Files.Count;i++) {
                var f=Files[i];
                string file=Escape(Path.GetFileName(f.Name));
                string ext=Path.GetExtension(f.Name).TrimStart('.').ToUpperInvariant();
                if(ext.Length>5||ext.Length==0) ext="FILE";
                rows.Append("<article><div class='row'><div class='type'>"+Escape(ext)+"</div><div class='file'><b>"+file+"</b><small>"+Pretty(f.Length,en)+"</small></div></div><a download=\""+file+"\" href='"+path+"/"+i+"'><svg width='21' height='21' viewBox='0 0 24 24'><path d='M12 3v12m-5-5 5 5 5-5M4 16v4h16v-4'/></svg>"+action+"</a></article>");
            }
            string title=compressed?(en?"MP4 ready":"Видео готово"):Files.Count==1?(en?"File ready":"Файл готов"):(en?"Files ready":"Файлы готовы");
            string template=html.Replace("{lang}",en?"en":"ru").Replace("{title}",title)
                .Replace("{download}",en?"Download":"Скачать")
                .Replace("{tip}",en?"Keep QR Drop open on your PC until the download finishes.":"Оставь приложение на компьютере открытым до конца загрузки.")
                .Replace("{footer}",en?"<b>Where is my file?</b><br>Check your browser downloads. On iPhone, open the photo or video in Files and use Share to save it to Photos.":"<b>Где найти файл?</b><br>Открой загрузки браузера. На iPhone открой фото или видео в «Файлах» и через «Поделиться» сохрани в «Фото».");
            pages[2*lang]=Encoding.UTF8.GetBytes(template.Replace("{theme}","dark").Replace("{bg}","#000000").Replace("{rows}",rows.ToString()));
            pages[2*lang+1]=Encoding.UTF8.GetBytes(template.Replace("{theme}","light").Replace("{bg}","#f3f6fc").Replace("{rows}",rows.ToString()));
            }
            new Thread(Listen){IsBackground=true}.Start();
        } catch {Dispose();throw;}
    }
    void Listen() {
        while(!stopped) {
            TcpClient c;
            try {c=server.AcceptTcpClient();}
            catch(ObjectDisposedException){return;}
            catch(SocketException){return;}
            lock(peers) {
                if(stopped||peers.Count>=16||!lan.Accepts(((IPEndPoint)c.Client.RemoteEndPoint).Address)) {c.Close();continue;}
                peers.Add(c);
            }
            ThreadPool.QueueUserWorkItem(Serve,c);
        }
    }
    static void Header(Stream stream,string status,string type,long length,string extra) {
        string header="HTTP/1.1 "+status+"\r\nConnection: close\r\nContent-Length: "+length+"\r\nContent-Type: "+type+
          "\r\nCache-Control: private, no-store, no-transform\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'\r\n"+extra+"\r\n";
        byte[] b=Encoding.ASCII.GetBytes(header); stream.Write(b,0,b.Length);
    }
    static bool Range(string s,long len,out long start,out long end) {
        start=0;end=len-1;
        if(!s.StartsWith("bytes=",StringComparison.OrdinalIgnoreCase)||len==0) return false;
        var p=s.Substring(6).Trim().Split('-');
        if(p.Length!=2) return false;
        if(p[0]=="") {
            long tail;
            if(!long.TryParse(p[1],out tail)||tail<=0) return false;
            start=Math.Max(0,len-tail);
        } else {
            if(!long.TryParse(p[0],out start)||start<0||start>=len) return false;
            if(p[1]!=""&&!long.TryParse(p[1],out end)) return false;
            end=Math.Min(len-1,end);
        }
        return end>=start;
    }
    void Serve(object client) {
        var c=(TcpClient)client;
        try {
            c.ReceiveTimeout=7000;c.SendTimeout=45000;
            var stream=c.GetStream();
            var buffer=new byte[16384];int count=0;
            var deadline=DateTime.UtcNow.AddSeconds(12);
            while(count<buffer.Length) {
                int n=stream.Read(buffer,count,buffer.Length-count);
                if(n<=0||DateTime.UtcNow>deadline) return;
                count+=n;
                if(Encoding.ASCII.GetString(buffer,0,count).Contains("\r\n\r\n")) break;
            }
            var lines=Encoding.ASCII.GetString(buffer,0,count).Split(new[]{"\r\n"},StringSplitOptions.None);
            var first=lines[0].Split(' ');
            if(first.Length!=3||!(first[0]=="HEAD"||first[0]=="GET")) return;
            bool head=first[0]=="HEAD";
            string uri=first[1],range=null,domain=null;
            for(int i=1;i<lines.Length&&lines[i]!="";i++) {
                int colon=lines[i].IndexOf(':');if(colon<1) return;
                string val=lines[i].Substring(colon+1).Trim();
                switch(lines[i].Substring(0,colon).ToLowerInvariant()) {
                    case "host":domain=val;break;
                    case "range":range=val;break;
                }
            }
            if(domain==host&&(uri==path||uri==path+"/")) {
                var page=pages[(English?2:0)+(Dark?0:1)];
                Header(stream,"200 OK","text/html; charset=utf-8",page.Length,"");
                if(!head) {stream.Write(page,0,page.Length);Interlocked.Exchange(ref Opened,1);}
                return;
            }
            int index;
            if(domain!=host||!uri.StartsWith(path+"/",StringComparison.Ordinal)||
                !int.TryParse(uri.Substring(path.Length+1),NumberStyles.None,CultureInfo.InvariantCulture,out index)||index<0||index>=Files.Count) {
                Header(stream,"404 Not Found","text/plain",0,"");return;
            }
            FileStream fs;
            lock(peers) {
                if(stopped)return;
                fs=new FileStream(Files[index].Name,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
            }
            using(fs) {
                long len=fs.Length,start=0,end=len-1;
                string file=Path.GetFileName(fs.Name);
                string fallback=new string(file.Select(ch=>ch>=32&&ch<127&&ch!='"'&&ch!='\\'&&ch!='%'?ch:'_').ToArray());
                string extra="Accept-Ranges: bytes\r\nContent-Disposition: attachment; filename=\""+fallback+"\"; filename*=UTF-8''"+Uri.EscapeDataString(file)+"\r\n";
                if(range!=null) {
                    if(!Range(range,len,out start,out end)) {
                        Header(stream,"416 Range Not Satisfiable","text/plain",0,"Content-Range: bytes */"+len+"\r\n");return;
                    }
                    extra+="Content-Range: bytes "+start+"-"+end+"/"+len+"\r\n";
                }
                long left=end-start+1;
                Header(stream,range==null?"200 OK":"206 Partial Content","application/octet-stream",left,extra);
                if(head) return;
                Interlocked.Increment(ref Active);
                try {
                    fs.Position=start;
                    var chunk=new byte[131072];
                    while(left>0&&!stopped) {
                        int n=fs.Read(chunk,0,(int)Math.Min(left,chunk.Length));
                        if(n==0) return;
                        stream.Write(chunk,0,n);left-=n;
                    }
                    if(left==0&&end==len-1) Interlocked.Increment(ref Sent);
                } finally {Interlocked.Decrement(ref Active);}
            }
        } catch(IOException){} catch(SocketException){} catch(ObjectDisposedException){} catch(UnauthorizedAccessException){} catch(InvalidOperationException){}
        finally {lock(peers) peers.Remove(c); c.Close();}
    }
    public void Dispose() {
        lock(peers) {
            if(stopped)return;
            stopped=true;
            if(server!=null) server.Stop();
            foreach(var p in peers) p.Close();
            foreach(var f in Files) f.Dispose();
        }
    }
}
