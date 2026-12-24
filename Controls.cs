using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

public partial class App {
    bool en,sendAfter;
    string source,destination;
    long before,originalSize;
    int quality=1;
    VideoJob job;
    string T(string ru,string english){return en?english:ru;}
    string Size(long bytes){return Share.Pretty(bytes,en);}
    void InitControls(){
        string lang=Path.ChangeExtension(pref,"lang");
        try {en=File.Exists(lang)?File.ReadAllText(lang).Trim()=="en":System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="ru";}
        catch(IOException){}catch(UnauthorizedAccessException){}
        Btn("Language").Click+=delegate{
            en=!en;
            try {Directory.CreateDirectory(Path.GetDirectoryName(pref)); File.WriteAllText(lang,en?"en":"ru");}
            catch(IOException){}catch(UnauthorizedAccessException){}
            Translate(); ApplyTheme(dark);
        };
        Btn("Compress").Click+=delegate{
            var dlg=new OpenFileDialog{Title=T("Выбери видео","Select video"),Filter=T("Видео","Video")+"|*.mp4;*.mov;*.m4v;*.mkv;*.avi;*.webm;*.wmv;*.mpg;*.mpeg;*.mts;*.m2ts;*.3gp;*.flv;*.ts"};
            if(dlg.ShowDialog(Window)==true)EditVideo(dlg.FileName);
        };
        Btn("FromQR").Click+=delegate{
            if(share==null)return;
            if(share.Active>0){Alert(T("Сначала дождись конца передачи.","Wait for the current transfer to finish."));return;}
            string file=share.Files[0].Name;
            Stop();EditVideo(file);
        };
        for(int i=0;i<3;i++){int k=i; Btn("P"+k).Click+=delegate{quality=k;Highlight();};}
        Btn("Back").Click+=delegate{Home();};
        Btn("RunQr").Click+=delegate{SaveVideo(true);};
        Btn("RunSave").Click+=delegate{SaveVideo(false);};
        Btn("Cancel").Click+=delegate{if(job!=null)job.Cancel();};
        Translate();
    }
    void Translate(){
        Btn("Language").Content=T("EN","RU");
        Btn("Language").ToolTip=T("Switch to English","Переключить на русский");
        Btn("Options").ToolTip=T("Выбрать сеть","Choose network");
        System.Windows.Automation.AutomationProperties.SetName(Btn("Options"),(string)Btn("Options").ToolTip);
        Btn("Help").ToolTip=T("Справка","Help");
        Txt("DropTitle").Text=T("Перетащи файлы сюда","Drop files here");
        Txt("DropSub").Text=T("Передай оригиналы или создай сжатую копию видео","Send original files or make a smaller video copy");
        Txt("ChooseText").Text=T("Выбрать файлы","Choose files");
        Txt("CompressText").Text=Txt("EditorTitle").Text=T("Сжать видео","Compress video");
        Txt("ScanTitle").Text=T("Сканируй QR-код","Scan the QR code");
        Txt("ScanHint").Text=T("Наведи камеру телефона на код и открой ссылку для скачивания.","Point your phone camera at the code and open the download link.");
        Btn("Copy").Content=T("Скопировать ссылку","Copy link");
        Btn("Stop").Content=T("Остановить","Stop sharing");
        Btn("FromQR").Content=T("Сжать видео","Compress video");
        Btn("FromQR").ToolTip=T("Закрыть текущую ссылку и выбрать качество","Close the current link and choose a quality level");
        Txt("PT0").Text=T("Высокое качество","High quality");
        Txt("PT1").Text=T("Баланс","Balanced");
        Txt("PT2").Text=T("Меньше размер","Smallest preset");
        Txt("EncodeHint").Text=T("Выбери максимальное разрешение. Сжатие снижает качество. Оригинал останется без изменений.","Choose a resolution limit. Compression is lossy. Your original stays unchanged.");
        Btn("RunQr").Content=T("Сжать и создать QR","Compress + QR");
        Btn("RunSave").Content=T("Только сжать","Compress only");
        Btn("Back").Content=T("Назад","Back");
        Btn("Cancel").Content=T("Отменить","Cancel");
        if(share!=null){share.English=en;DescribeShare();Update();}
        else if(source!=null)DescribeVideo();
        else ShowNet();
    }
    void DescribeShare(){
        string[] names=share.Files.Select(x=>Path.GetFileName(x.Name)).ToArray();
        Txt("Label").Text=names.Length==1?names[0]:T("Выбрано файлов: ","Files selected: ")+names.Length;
        Txt("Label").ToolTip=String.Join("\n",names.Take(12))+(names.Length>12?"\n…":"");
        Txt("Details").Text=originalSize<0?Size(share.Size)+T("  ·  Без сжатия","  ·  Original"):Size(originalSize)+"  →  "+Size(share.Size)+"  ·  MP4";
        Txt("Hint").Text=T("Не закрывай окно до конца загрузки. Файлы доступны всем в твоей подсети, у кого есть ссылка.","Keep this window open. Anyone on your subnet with the link can download the files.");
        Btn("FromQR").Visibility=names.Length==1&&VideoJob.IsVideo(names[0])&&originalSize<0?Visibility.Visible:Visibility.Collapsed;
    }
    void Highlight(){
        for(int i=0;i<3;i++){
            var b=Btn("P"+i);
            if(i==quality){b.Background=ColorBrush("#2959EB");b.Foreground=Brushes.White;}
            else {b.SetResourceReference(Control.BackgroundProperty,"Tile");b.SetResourceReference(Control.ForegroundProperty,"MainText");}
        }
    }
    void DescribeVideo(){
        Txt("SourceName").Text=Size(before)+"   ·   "+Path.GetFileName(source);
        Txt("SourceName").ToolTip=source;
        Txt("Hint").Text=T("Копия сохранится на ПК в формате MP4. Для QR нужна домашняя сеть.","The MP4 copy stays on your PC. Sharing by QR requires a home network.");
    }
    void EditVideo(string file){
        if(VideoJob.Locate()==null){Alert(T("Для сжатия нужен FFmpeg в PATH. Установи FFmpeg и перезапусти приложение. Отправка оригиналов работает без него.","Compression requires FFmpeg on PATH. Install FFmpeg and restart QR Drop. Original sharing works without it."));return;}
        try {before=new FileInfo(file).Length;}catch(Exception ex){Alert(ex.Message);return;}
        source=file;
        Get<Grid>("DropArea").Visibility=Visibility.Collapsed;
        Get<Border>("Editor").Visibility=Visibility.Visible;
        Btn("Choose").IsDefault=false;
        Btn("Options").IsEnabled=false;
        DescribeVideo();Highlight();
    }
    void Home(){
        source=null;
        Get<Border>("Editor").Visibility=Visibility.Collapsed;
        Stop();
    }
    void SaveVideo(bool send){
        if(job!=null)return;
        if(send){
            Networks(false);DescribeVideo();
            if(net==null){Alert(T("Сеть недоступна. Можно выбрать «Только сжать».","No local network. You can still use Compress only."));return;}
        }
        var dlg=new SaveFileDialog {Title=T("Сохранить новую копию","Save a new copy"),Filter="MP4|*.mp4",DefaultExt=".mp4",AddExtension=true,OverwritePrompt=false,
            FileName=Path.GetFileNameWithoutExtension(source)+"-"+VideoJob.Limits[quality]+"p.mp4",InitialDirectory=Path.GetDirectoryName(source)};
        if(dlg.ShowDialog(Window)!=true)return;
        if(File.Exists(dlg.FileName)||!dlg.FileName.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)){
            Alert(T("Укажи новое имя с расширением .mp4. Существующие файлы не заменяются.","Choose a new .mp4 name. Existing files are never overwritten."));return;}
        Encode(dlg.FileName,send);
    }
    void Encode(string target,bool send){
        destination=target;sendAfter=send;
        Get<StackPanel>("Setup").Visibility=Visibility.Collapsed;
        Get<StackPanel>("Running").Visibility=Visibility.Visible;
        Txt("ProgressName").Text=Path.GetFileName(target);
        job=new VideoJob();
        var task=job;string file=source;int preset=quality;
        new System.Threading.Thread(new System.Threading.ThreadStart(delegate{task.Run(file,target,preset);})){IsBackground=false}.Start();
        timer.Start();PollJob();
    }
    void PollJob(){
        if(!job.Done){
            int percent=job.Percent;
            var bar=Get<ProgressBar>("Bar");bar.IsIndeterminate=percent<0;bar.Value=Math.Max(0,percent);
            Txt("ProgressTitle").Text=job.Cancelled?T("Отмена…","Cancelling…"):T("Сжатие видео","Compressing video")+(percent<0?"…":"  "+percent+"%");
            return;
        }
        timer.Stop();
        var done=job;job=null;
        Get<StackPanel>("Setup").Visibility=Visibility.Visible;
        Get<StackPanel>("Running").Visibility=Visibility.Collapsed;
        if(done.Cancelled)return;
        if(done.Failed){Alert(T("Не удалось сжать видео. Проверь файл, место на диске и поддержку libx264 в FFmpeg.","Compression failed. Check the video, free disk space and FFmpeg libx264 support."));return;}
        Home();
        if(!File.Exists(destination)){Alert(T("Копия недоступна.","The copy is unavailable."));return;}
        long after=new FileInfo(destination).Length;
        string result=Size(before)+"  →  "+Size(after)+"\n"+destination;
        if(after>=before)Alert(T("Копия не меньше оригинала. Попробуй более низкое разрешение.\n","The copy is no smaller. Try a lower resolution.\n")+result);
        else if(!sendAfter)Alert(T("Копия сохранена.\n","Copy saved.\n")+result);
        if(sendAfter)Begin(net,new[]{destination},before);
    }
}
