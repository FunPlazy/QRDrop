using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using System.Net;
using System.Net.Sockets;
using Microsoft.Win32;

[assembly: AssemblyTitle("QR Drop")]
[assembly: AssemblyProduct("QR Drop")]
[assembly: AssemblyVersion("1.2.0.0")]

public partial class App {
    public Window Window;
    Lan net;
    Share share;
    readonly DispatcherTimer timer=new DispatcherTimer();
    DateTime copied;
    T Get<T>(string name) where T:class {return Window.FindName(name) as T;}
    Button Btn(string name){return Get<Button>(name);}
    TextBlock Txt(string name){return Get<TextBlock>(name);}
    void Alert(string msg){MessageBox.Show(Window,msg,"QR Drop",MessageBoxButton.OK,MessageBoxImage.Information);}
    static Brush ColorBrush(string value){return (Brush)new BrushConverter().ConvertFromString(value);}
    [STAThread] public static void Main(string[] args) {
        try {
            var app=new Application();
            var view=new App();
            if(args.Length>0) view.Window.ContentRendered+=delegate{if(view.share==null) view.Start(args);};
            app.Run(view.Window);
        } catch(Exception e) {MessageBox.Show("Не удалось запустить QR Drop.\n"+e.Message,"QR Drop");}
    }
    bool dark;
    readonly string pref;
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    void TitleBar() {
        var handle=new System.Windows.Interop.WindowInteropHelper(Window).Handle;
        if(handle==IntPtr.Zero) return;
        int state=dark?1:0;
        try {
            if(DwmSetWindowAttribute(handle,20,ref state,4)!=0)
                DwmSetWindowAttribute(handle,19,ref state,4);
        } catch(DllNotFoundException){} catch(EntryPointNotFoundException){}
    }
    void ApplyTheme(bool useDark) {
        dark=useDark;
        var r=Window.Resources;
        r["Base"]=ColorBrush(dark?"#000000":"#F3F6FC");
        r["Panel"]=ColorBrush(dark?"#0E0F12":"#FFFFFF");
        r["Frame"]=ColorBrush(dark?"#262932":"#DFE6F6");
        r["Tile"]=ColorBrush(dark?"#1D1F26":"#F3F6FC");
        r["MainText"]=ColorBrush(dark?"#F7F8FB":"#14203C");
        r["Sub"]=ColorBrush(dark?"#B4BDCE":"#536482");
        r["SmallButton"]=ColorBrush(dark?"#1A1C23":"#E4EAFA");
        r["Symbol"]=ColorBrush(dark?"#D1D9EB":"#355283");
        r["Outline"]=ColorBrush(dark?"#445780":"#9EB7FD");
        r["IconGlow"]=ColorBrush(dark?"#192441":"#F0F5FF");
        r["Good"]=ColorBrush(dark?"#5AE2B0":"#087858");
        r["Warn"]=ColorBrush(dark?"#391823":"#FFEDEE");
        r["WarnText"]=ColorBrush(dark?"#FF97AA":"#B52C45");
        r["Accent"]=ColorBrush(dark?"#82A5FF":"#436EF0");
        r["Hover"]=ColorBrush(dark?"#132449":"#EAF1FF");
        Get<FrameworkElement>("Sun").Visibility=dark?Visibility.Visible:Visibility.Collapsed;
        Get<FrameworkElement>("Moon").Visibility=dark?Visibility.Collapsed:Visibility.Visible;
        string label=dark?T("Светлая тема","Light theme"):T("Чёрная тема","Black theme");
        Btn("Theme").ToolTip=label;
        System.Windows.Automation.AutomationProperties.SetName(Btn("Theme"),label);
        if(share!=null)share.Dark=dark;
        TitleBar();
    }
    public App():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QRDrop","theme.txt")){}
    public App(string settingsPath) {
        pref=settingsPath;
        using(var input=typeof(App).Assembly.GetManifestResourceStream("ui")) Window=(Window)XamlReader.Load(input);
        bool useDark=true;
        try {useDark=!File.Exists(pref)||File.ReadAllText(pref).Trim()!="light";}
        catch(IOException){} catch(UnauthorizedAccessException){}
        InitControls();
        ApplyTheme(useDark);
        Window.SourceInitialized+=delegate{TitleBar();};
        Btn("Theme").Click+=delegate{
            ApplyTheme(!dark);
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(pref));
                File.WriteAllText(pref,dark?"dark":"light");
            } catch(IOException){} catch(UnauthorizedAccessException){}
        };
        Window.MaxHeight=SystemParameters.WorkArea.Height;
        Window.MaxWidth=SystemParameters.WorkArea.Width;
        Btn("Choose").Click+=delegate{
            var dlg=new OpenFileDialog{Multiselect=true,Title=T("Выбери файлы для телефона","Select files to share"),Filter=T("Все файлы","All files")+"|*.*"};
            if(dlg.ShowDialog(Window)==true) Start(dlg.FileNames);
        };
        Window.PreviewDragOver+=(sender,e)=>{
            var yes=share==null&&source==null&&e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects=yes?DragDropEffects.Copy:DragDropEffects.None;
            if(yes) Get<System.Windows.Shapes.Rectangle>("Target").SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Hover");
            e.Handled=true;
        };
        Window.DragLeave+=delegate{Get<System.Windows.Shapes.Rectangle>("Target").SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Panel");};
        Window.Drop+=(sender,e)=>{
            Get<System.Windows.Shapes.Rectangle>("Target").SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Panel");
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files!=null&&share==null&&source==null) Start(files);
        };
        Btn("Options").Click+=delegate{Networks(true);};
        Btn("Help").Click+=delegate{
            Alert(T("Подключи телефон и ПК к одной домашней сети. Перетащи файлы в окно или выбери «Сжать видео». Отсканируй QR-код и скачай файл. Оставь окно открытым до конца загрузки.\\n\\nЕсли страница не открывается, проверь выбор сети, профиль частной сети Windows и разрешение QR Drop в брандмауэре.\\n\\nПередача по HTTP без шифрования. Любой в подсети со ссылкой может скачать файлы до остановки передачи.",
            "Connect both devices to the same trusted network. Drop files or choose Compress video. Scan the QR code and keep the window open until the download finishes.\\n\\nIf the page times out, check your network adapter, the Windows private network profile and firewall permissions for QR Drop.\\n\\nHTTP is unencrypted. Anyone on this subnet with the link can download until you stop sharing."));
        };
        Btn("Stop").Click+=delegate{Stop();Networks(false);};
        Btn("Copy").Click+=delegate{
            if(share==null)return;
            try {Clipboard.SetText(share.Url);copied=DateTime.UtcNow;Btn("Copy").Content=T("Скопировано","Copied");}
            catch(System.Runtime.InteropServices.COMException){Alert(T("Буфер обмена занят. Попробуй ещё раз.","Clipboard busy. Try again."));}
        };
        Window.Closed+=delegate{if(job!=null)job.Cancel();Stop();};
        timer.Interval=TimeSpan.FromMilliseconds(350);
        timer.Tick+=delegate{if(job!=null)PollJob();else Update();};
        Networks(false);
    }
    void Networks(bool menu) {
        var list=Lan.Available();
        net=list.FirstOrDefault(x=>net!=null&&net.Address.Equals(x.Address))??list.FirstOrDefault();
        ShowNet();
        if(!menu)return;
        ContextMenu popup=new ContextMenu();
        foreach(var n in list) {
            var item=new MenuItem{Header=n.ToString(),IsChecked=net==n};
            item.Click+=delegate{net=n;ShowNet();};
            popup.Items.Add(item);
        }
        var refresh=new MenuItem{Header=T("Обновить список сетей","Refresh networks")};
        refresh.Click+=delegate{Networks(false);};
        popup.Items.Add(refresh);
        popup.PlacementTarget=Btn("Options");
        popup.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
        popup.IsOpen=true;
    }
    void ShowNet() {
        string label=net==null?T("Нет локальной сети","No local network"):net.ToString();
        Txt("Connection").Text=label.Length>40?label.Substring(0,19)+"…   "+net.Address:label;
        Txt("Connection").ToolTip=label;
        Get<System.Windows.Shapes.Ellipse>("Led").Fill=ColorBrush(net==null?"#DE9020":"#13AB78");
        Txt("Hint").Text=net==null?T("Подключись к домашней сети и обнови список сетей.","Connect to your home network and refresh the network list."):T("Подключи телефон и компьютер к одной домашней сети.","Connect your phone and PC to the same home network.");
    }
    public void Start(string[] filenames) {
        Networks(false);
        if(net==null){Alert(T("Подключи компьютер к домашней сети и попробуй снова.","Connect your PC to a home network and try again."));return;}
        Begin(net,filenames);
    }
    public void Begin(Lan network,string[] filenames,long original=-1) {
        try {
            originalSize=original;
            share=new Share(network,filenames,original>=0,en){Dark=dark};
            Get<Image>("Code").Source=Qr.Draw(share.Url);
            DescribeShare();
            Get<Grid>("DropArea").Visibility=Visibility.Collapsed;
            Get<Border>("Sending").Visibility=Visibility.Visible;
            Btn("Options").IsEnabled=false;
            Btn("Choose").IsDefault=false;
            copied=DateTime.MinValue;
            Update();timer.Start();Btn("Copy").Focus();
        } catch(Exception ex) {
            Stop();Alert(ex is SocketException?T("Не удалось открыть передачу. Проверь сеть.","Cannot start sharing. Check your network."):T("Не удалось открыть файлы.\n","Cannot open files.\n")+ex.Message);
        }
    }
    void Update() {
        if(share==null)return;
        Txt("Status").Text=share.Active>0?T("Идёт передача…","Sending…"):share.Sent>0?T("Проверь загрузку на телефоне","Check your phone downloads"):share.Opened>0?T("Ссылка открыта","Link opened"):T("Ожидание сканирования","Waiting for scan");
        if((DateTime.UtcNow-copied).TotalSeconds>2) Btn("Copy").Content=T("Скопировать ссылку","Copy link");
    }
    public void Stop() {
        timer.Stop();
        if(share!=null){share.Dispose();share=null;}
        Get<Image>("Code").Source=null;
        Get<Border>("Sending").Visibility=Visibility.Collapsed;
        Get<Grid>("DropArea").Visibility=Visibility.Visible;
        Txt("Label").Text=""; Txt("Label").ToolTip=null;
        Btn("Options").IsEnabled=true;
        Btn("Choose").IsDefault=true;
        ShowNet();
    }
}

