using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Forms = System.Windows.Forms;

internal sealed class PaperTranslate {
    readonly Window popup;
    readonly TextBox result,source,portBox;
    readonly Button copy,pin,retry,network;
    readonly string text,warning;
    readonly string portFile=Path.Combine(Selection.Dir,"port.txt");
    readonly string themeFile;
    bool dark;
    CancellationTokenSource current;
    int port;
    bool pinned,moved,closed;
    readonly System.Drawing.Point pointer=Forms.Cursor.Position;
    readonly System.Drawing.Rectangle area=Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
    T Find<T>(string name) where T:class {return (T)popup.FindName(name);}
    Button Button(string name) {return Find<Button>(name);}
    static Visibility If(bool yes) {return yes?Visibility.Visible:Visibility.Collapsed;}

    internal PaperTranslate(string selection,string notice,string themePath=null) {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
            popup=(Window)XamlReader.Load(stream);
        text=selection; warning=notice;
        themeFile=themePath ?? Path.Combine(Selection.Dir,"theme.txt");
        bool night=true;
        try {
            if(File.Exists(themeFile)) night=File.ReadAllText(themeFile).Trim()!="light";
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
        ApplyTheme(night);
        Button("ThemeSwitch").Click+=(s,e)=>SwitchTheme();
        result=Find<TextBox>("Result"); source=Find<TextBox>("Src"); portBox=Find<TextBox>("Port");
        copy=Button("Copy"); pin=Button("Pin"); retry=Button("Retry"); network=Button("Network");
        source.Text=text;
        try {
            if(File.Exists(portFile)) int.TryParse(File.ReadAllText(portFile).Trim(),out port);
        } catch(IOException) {port=0;} catch(UnauthorizedAccessException) {port=0;}
        if(port<1 || port>65535) port=0;
        SetPort();
        var orig=Find<Border>("Original");
        var options=Find<Border>("Options");
        var hint=Find<TextBlock>("Hint");
        hint.Text=warning; hint.Visibility=If(warning.Length>0);
        Button("Quit").Click+=(s,e)=>popup.Close();
        pin.Click+=(s,e)=> {
            pinned=!pinned;
            pin.Content=pinned?"已固定":"固定";
            pin.ToolTip=pinned?"取消固定":"固定在最上层，点回论文后仍保留";
            if(pinned) pin.SetResourceReference(Control.BackgroundProperty,"PressedBrush");
            else pin.ClearValue(Control.BackgroundProperty);
        };
        Button("Source").Click+=(s,e)=> {
            orig.Visibility=If(!orig.IsVisible);
            Button("Source").Content=orig.IsVisible?"收起原文":"原文";
        };
        network.Click+=(s,e)=> {
            options.Visibility=If(!options.IsVisible);
            if(options.IsVisible) {portBox.Focus();portBox.SelectAll();}
        };
        Button("Save").Click+=(s,e)=>Save();
        portBox.KeyDown+=(s,e)=>{if(e.Key==Key.Enter) { e.Handled=true; Save(); }};
        retry.Click+=(s,e)=>Start();
        copy.Click+=async (s,e)=> {
            try { Clipboard.SetText(result.Text); copy.Content="已复制"; }
            catch(Exception) {copy.Content="请重试";}
            await Task.Delay(1450);
            copy.Content="复制译文";
        };
        Find<Border>("Head").MouseLeftButtonDown+=(s,e)=> {
            if(e.LeftButton==MouseButtonState.Pressed) { moved=true; popup.DragMove(); }
        };
        popup.PreviewKeyDown+=(s,e)=> {if(e.Key==Key.Escape) popup.Close();};
        popup.Closed+=(s,e)=> {closed=true; if(current!=null) current.Cancel();};
        popup.Deactivated+=(s,e)=> {if(!pinned && !closed && !options.IsVisible) popup.Close();};
        popup.SourceInitialized+=(s,e)=> {
            var scale=PresentationSource.FromVisual(popup).CompositionTarget.TransformFromDevice;
            double w=area.Width*scale.M11,h=area.Height*scale.M22;
            popup.Width=Math.Min(w,464);
            result.MaxHeight=Math.Max(65, Math.Min(298,(h-273)*0.67));
            source.MaxHeight=Math.Max(45,Math.Min(138,(h-273)*0.33));
            Place();
        };
        popup.SizeChanged+=(s,e)=>Place();
    }

    void Paint(string key,string day,string night) {
        var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark?night:day));
        brush.Freeze();
        popup.Resources[key+"Brush"]=brush;
    }
    void ApplyTheme(bool night) {
        dark=night;
        Paint("Ink","#162B3C","#D5DFE8");
        Paint("Tool","#405566","#C1CFDC");
        Paint("Hover","#D9EFEB","#2F4951");
        Paint("HoverText","#00655C","#A5F4DF");
        Paint("Pressed","#BDE5DF","#355E63");
        Paint("Select","#2D998C","#3DAA9C");
        Paint("Paper","#FEFFFF","#18212B");
        Paint("Edge","#C7D5DC","#384857");
        Paint("Header","#F2F8F8","#1E2B35");
        Paint("Accent","#00675E","#79DFCB");
        Paint("Subtle","#566D77","#A4B6C6");
        Paint("Text","#132C3B","#E2EAF0");
        Paint("Warning","#A34F14","#FFC179");
        Paint("Inset","#F3F6F8","#222F3B");
        Paint("English","#455D6D","#BFCEDA");
        Paint("Rule","#E5ECEF","#304050");
        Paint("Action","#E4F4F1","#1E403F");
        Paint("InputEdge","#B1C8CE","#506576");
        Paint("Caption","#586E79","#A4B6C6");
        Find<TextBlock>("ThemeLabel").Text=dark?"日间":"夜间";
        Button("ThemeSwitch").ToolTip=dark?"切换到日间模式":"切换到夜间模式";
        Find<System.Windows.Shapes.Path>("ThemeIcon").Data=Geometry.Parse(dark?
            "M8,4 A4,4 0 1 1 8,12 A4,4 0 1 1 8,4 M8,0 L8,2 M8,14 L8,16 M0,8 L2,8 M14,8 L16,8 M2.3,2.3 L3.7,3.7 M12.3,12.3 L13.7,13.7 M12.3,3.7 L13.7,2.3 M2.3,13.7 L3.7,12.3":
            "M8,1 A7,7 0 1 0 15,10 A6.7,6.7 0 0 1 8,1 Z");
    }
    void SwitchTheme() {
        ApplyTheme(!dark);
        try { File.WriteAllText(themeFile,dark?"dark":"light"); }
        catch(Exception) {
            var hint=Find<TextBlock>("Hint");
            hint.Text=warning+"  配色已切换，但未能保存到本机。";
            hint.Visibility=Visibility.Visible;
        }
    }
    void Place() {
        var screen=PresentationSource.FromVisual(popup);
        if(screen==null) return;
        var scale=screen.CompositionTarget.TransformFromDevice;
        double x=moved?popup.Left:pointer.X*scale.M11+5;
        double y=moved?popup.Top:pointer.Y*scale.M22+8;
        if(!moved && y+popup.ActualHeight>area.Bottom*scale.M22)
            y=pointer.Y*scale.M22-popup.ActualHeight-6;
        popup.Left=Math.Max(area.Left*scale.M11,Math.Min(x,area.Right*scale.M11-popup.Width));
        popup.Top=Math.Max(area.Top*scale.M22,Math.Min(y,area.Bottom*scale.M22-popup.ActualHeight));
    }
    void SetPort() {
        portBox.Text=port>0?port.ToString():"";
        network.Content=port>0?"本地代理  ·  "+port:"设置本地代理";
    }
    void Save() {
        int value;
        var info=Find<TextBlock>("Note");
        if(!int.TryParse(portBox.Text,out value) || value<1 || value>65535) {
            info.Text="端口应为 1 到 65535 之间的整数。"; return;
        }
        try {File.WriteAllText(portFile,value.ToString());}
        catch(Exception) {info.Text="无法保存端口，请检查本地目录的写入权限。";return;}
        port=value; SetPort();
        info.Text="请使用 HTTP 或混合代理端口。代理不可用时不会直连。";
        Find<Border>("Options").Visibility=Visibility.Collapsed;
        Start();
    }
    async void Start() {
        if(current!=null) current.Cancel();
        copy.IsEnabled=false;
        retry.Visibility=Visibility.Collapsed;
        Button("Source").IsEnabled=text.Length>0;
        if(text.Length==0) {
            result.Text=warning.Length==0?"请先在 PDF 中选中可复制的英文。":"没有取得可翻译的选文。";
            return;
        }
        if(port==0) {
            result.Text="请先填写本机的代理端口。保存后将把选中的文字发送给 Google 翻译。";
            Find<Border>("Options").Visibility=Visibility.Visible;
            portBox.Focus();
            return;
        }
        var task=current=new CancellationTokenSource();
        result.Text="正在翻译…";
        try {
            var translation=await Translate.Run(text,port,task.Token);
            if(!task.IsCancellationRequested) {
                result.Text=translation; result.ScrollToHome(); copy.IsEnabled=true;
            }
        } catch(Exception ex) {
            if(task.IsCancellationRequested || closed) return;
            string reason=ex is OperationCanceledException?"翻译请求超时。":
                ex is HttpRequestException?"连接失败。请确认本地代理已启动，端口和节点可用。":
                ex is InvalidOperationException ? ex.Message : "无法读取 Google 返回的译文，请稍后重试。";
            result.Text=reason;
            retry.Visibility=Visibility.Visible;
        } finally {
            if(task==current) current=null;
            task.Dispose();
        }
    }
    internal Window View {get{return popup;}}
    internal int Run() {
        popup.Loaded+=(s,e)=>{popup.Activate();Start();};
        return new Application().Run(popup);
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            string token=File.ReadAllText(Path.Combine(Selection.Dir,"token.txt")).Trim();
            string raw=Selection.Extract(args,token);
            if(raw==null) return 2;
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            string message="",value="";
            try {value=Selection.Get(raw,out message);}
            catch(InvalidDataException err) {message=err.Message;}
            return new PaperTranslate(value,message).Run();
        } catch(Exception) {
            MessageBox.Show("翻译小窗启动失败。请检查组件是否完整，或重新安装。","SumatraPDF 划词翻译",MessageBoxButton.OK,MessageBoxImage.Warning);
            return 1;
        }
    }
}
