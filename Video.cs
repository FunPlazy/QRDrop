using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;

public sealed class VideoJob {
    public static readonly int[] Limits={1080,720,480};
    public static string Locate() {
        string paths=Environment.GetEnvironmentVariable("PATH")??"";
        foreach(string value in paths.Split(';')) {
            string dir=value.Trim().Trim('"');
            if(dir.Length<3||dir[1]!=':'||dir[2]!='\\')continue;
            try {
                string file=Path.Combine(dir,"ffmpeg.exe");
                if(File.Exists(file))return file;
            } catch(ArgumentException){}
        }
        return null;
    }
    public static bool IsVideo(string file) {
        return Regex.IsMatch(file,@"\.(mp4|mov|m4v|mkv|avi|webm|wmv|mpg|mpeg|mts|m2ts|3gp|flv|ts)$",RegexOptions.IgnoreCase);
    }
    readonly object gate=new object();
    Process running;
    public volatile bool Cancelled,Done;
    public volatile int Percent=-1;
    public bool Failed;
    public void Cancel() {
        lock(gate) {
            if(Done)return;
            Cancelled=true;
            if(running!=null)try {running.Kill();}catch(InvalidOperationException){} catch(System.ComponentModel.Win32Exception){}
        }
    }
    static string Quote(string path) {
        if(path.IndexOf('"')>=0)throw new ArgumentException();
        return "\""+path+"\"";
    }
    // Encode to a temporary file in the destination directory. Publish it only on success.
    public void Run(string source,string output,int preset) {
        string part=null;
        try {
            source=Path.GetFullPath(source);
            output=Path.GetFullPath(output);
            if(File.Exists(output)||!IsVideo(source)||!File.Exists(source)||!output.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase))throw new IOException();
            int h=Limits[preset],w=new[]{1920,1280,854}[preset];
            string dir=Path.GetDirectoryName(output);
            part=Path.Combine(dir,".qrdrop-"+Guid.NewGuid().ToString("N")+".mp4");
            string filter="scale=w='min(iw,if(gte(iw,ih),"+w+","+h+"))':h='min(ih,if(gte(iw,ih),"+h+","+w+"))':force_original_aspect_ratio=decrease:force_divisible_by=2,setsar=1";
            string args="-nostdin -hide_banner -loglevel info -nostats -progress pipe:1 -n -protocol_whitelist file -i "+Quote(source)+
                " -map 0:V:0 -map 0:a:0? -map_metadata -1 -map_chapters -1 -vf "+Quote(filter)+
                " -c:v libx264 -threads 4 -preset veryfast -crf "+new[]{21,25,29}[preset]+" -pix_fmt yuv420p -c:a aac -ac 2 -b:a "+new[]{160,128,96}[preset]+"k -movflags +faststart -f mp4 "+Quote(part);
            var info=new ProcessStartInfo(Locate(),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,WorkingDirectory=dir};
            long total=0;
            using(var proc=new Process {StartInfo=info}) {
                proc.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e) {
                    if(e.Data==null||!e.Data.Contains("Duration:"))return;
                    Match m=Regex.Match(e.Data,@"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)");
                    double a,b,c;
                    if(m.Success&&double.TryParse(m.Groups[1].Value,out a)&&double.TryParse(m.Groups[2].Value,out b)&&double.TryParse(m.Groups[3].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out c))
                        Interlocked.Exchange(ref total,(long)((a*3600+b*60+c)*1000000));
                };
                lock(gate){
                    if(Cancelled)return;
                    proc.Start();running=proc;
                }
                proc.BeginErrorReadLine();
                string line;
                while((line=proc.StandardOutput.ReadLine())!=null) {
                    long pos,len=Interlocked.Read(ref total);
                    if(len>0&&line.StartsWith("out_time_us=")&&long.TryParse(line.Substring(12),out pos))
                        Percent=(int)Math.Min(99,Math.Max(0,pos*100.0/len));
                }
                proc.WaitForExit();
                lock(gate) {
                    running=null;
                    if(Cancelled)return;
                    if(proc.ExitCode!=0||new FileInfo(part).Length==0) throw new IOException();
                    File.Move(part,output);
                    part=null;Percent=100;Done=true;
                }
            }
        } catch(Exception) { Failed=!Cancelled; }
        finally {
            if(part!=null)try{File.Delete(part);}catch(IOException){}catch(UnauthorizedAccessException){}
            lock(gate){running=null;Done=true;}
        }
    }
}
