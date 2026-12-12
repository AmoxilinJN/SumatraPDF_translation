using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Text;

internal static class Check {
    static void Expect(bool ok,string what) {if(!ok) throw new Exception(what); Console.WriteLine("PASS  "+what);}
    [DllImport("shlwapi.dll", CharSet=CharSet.Unicode)]
    static extern int UrlEscapeW(string value, StringBuilder buf, ref int length, uint flags);
    static void Render(Window window, string path) {
        var root=(FrameworkElement)window.Content;
        for(int i=0;i<2;i++) {
            root.InvalidateMeasure();
            root.Measure(new Size(464,double.PositiveInfinity));
            root.Arrange(new Rect(0,0,464,root.DesiredSize.Height));
            root.UpdateLayout();
        }
        int h=(int)Math.Ceiling(root.DesiredSize.Height);
        var b=new RenderTargetBitmap(928,h*2,192,192,PixelFormats.Pbgra32);
        b.Render(root);
        var enc=new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(b));
        using(var s=File.Create(path)) enc.Save(s);
        Console.WriteLine("Rendered: "+path+" 464 x "+h);
    }
    [STAThread]
    static int Main() {
        try {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            const string id="not-an-id";
            string good=Guid.NewGuid().ToString("N");
            var raw="sumatra-paper-cn://translate/"+good+"/?q=";
            var test="The study compares two ways to measure the\r\ntemperature of water. The results agree.";
            string hint;
            var token=Selection.Extract(new[]{raw+Uri.EscapeDataString(test)},good);
            Expect(Selection.Extract(new[]{raw+"text"},id)==null && Selection.Extract(new[]{raw,"more"},good)==null,"reject malformed command");
            string clean=Selection.Get(token,out hint);
            Expect(clean==test.Replace("\r\n"," ") && hint=="","URI and PDF line wrap");
            string tricky="A+B & C? p=0.02 #1. 95% CI, α > β. C++ \"f(x)\"";
            var buf=new StringBuilder(1502);
            int len=1500;
            int code=UrlEscapeW(tricky,buf,ref len,0x00040000);
            Console.WriteLine("UrlEscapeW: "+buf.ToString());
            Expect(code==0 && Selection.Get(buf.ToString(),out hint)==tricky,"PDF punctuation and Unicode");
            Expect(Translate.Clean("con\u00AD\nﬁdence\r\n\r\nstate-of-\nthe-art")=="confidence\n\nstate-of-the-art","soft hyphen, ligatures and paragraph");
            var longText=new string('a',3199)+"🌡"+new string('b',5100);
            Expect(Translate.Parts(longText).All(s=>s.Length<=3200&&!Char.IsHighSurrogate(s[s.Length-1])) && String.Concat(Translate.Parts(longText))==longText,"long chunk boundaries");
            Expect(Selection.SameStart(test,clean) && !Selection.SameStart("Different sentence.",clean),"long selection match");
            bool failed=false;
            try {Translate.Run(clean,0,CancellationToken.None).GetAwaiter().GetResult();} catch(InvalidOperationException) {failed=true;}
            Expect(failed,"missing proxy port prevents requests");
            var result=Translate.Parse("{\"sentences\":[{\"trans\":\"研究比较了两种测量水温的方法。\"},{\"trans\":\"结果一致。\"}]}");
            Expect(result=="研究比较了两种测量水温的方法。结果一致。","merge translated sentences from offline fixture");
            string themePath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"theme-check.txt");
            File.WriteAllText(themePath,"dark");
            var ui=new PaperTranslate(clean,"",themePath).View;
            ((TextBox)ui.FindName("Result")).Text=result;
            ((Button)ui.FindName("Copy")).IsEnabled=true;
            Render(ui,"compact.png");
            ((Border)ui.FindName("Original")).Visibility=Visibility.Visible;
            ((Button)ui.FindName("Source")).Content="收起原文";
            Render(ui,"expanded.png");
            var themeButton=(Button)ui.FindName("ThemeSwitch");
            var label=(TextBlock)ui.FindName("ThemeLabel");
            var textBox=(TextBox)ui.FindName("Result");
            Expect(label.Text=="日间" && ((SolidColorBrush)textBox.Foreground).Color.R>190,"night mode on start");
            themeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render(ui,"light.png");
            Expect(label.Text=="夜间" && ((SolidColorBrush)textBox.Foreground).Color.R<60 && File.ReadAllText(themePath)=="light","switch to day and persist");
            var next=new PaperTranslate(clean,"",themePath).View;
            Expect(((TextBlock)next.FindName("ThemeLabel")).Text=="夜间","new popup remembers day");
            themeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(File.ReadAllText(themePath)=="dark" && label.Text=="日间" && textBox.Text==result,"restore dark without losing translation");
            ui=new PaperTranslate(clean,"",themePath).View;
            ((Border)ui.FindName("Original")).Visibility=Visibility.Visible;
            ((Button)ui.FindName("Source")).Content="收起原文";
            ((Button)ui.FindName("Pin")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((Border)ui.FindName("Options")).Visibility=Visibility.Visible;
            ((Button)ui.FindName("Retry")).Visibility=Visibility.Visible;
            ((TextBox)ui.FindName("Result")).Text="连接失败。请确认本地代理已启动，端口和节点可用。";
            Render(ui,"proxy.png");
            return 0;
        } catch(Exception ex) {Console.WriteLine(ex);return 1;}
    }
}
