using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;

internal static class Selection {
    internal static readonly string Dir=AppDomain.CurrentDomain.BaseDirectory;
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint processId);

    internal static string Extract(string[] args, string id) {
        if(args.Length!=1 || !Regex.IsMatch(id,@"\A[0-9a-f]{32}\z")) return null;
        string prefix="sumatra-paper-cn://translate/"+id+"/?q=";
        if(!args[0].StartsWith(prefix,StringComparison.Ordinal) || args[0].Length>10000) return null;
        return args[0].Substring(prefix.Length);
    }

    // SumatraPDF 3.6 can truncate the selection in the URI. Only inspect the active
    // reader's selection, never the clipboard, other windows or the complete PDF.
    static string SelectedText(IntPtr hwnd) {
        uint pid;
        GetWindowThreadProcessId(hwnd,out pid);
        using(var proc=Process.GetProcessById((int)pid))
            if(!String.Equals(proc.ProcessName,"SumatraPDF",StringComparison.OrdinalIgnoreCase)) return null;
        var root=AutomationElement.FromHandle(hwnd);
        var doc=root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
        object pattern;
        if(doc==null || !doc.TryGetCurrentPattern(TextPattern.Pattern,out pattern)) return null;
        var ranges=((TextPattern)pattern).GetSelection();
        if(ranges.Length!=1 || GetForegroundWindow()!=hwnd) return null;
        return ranges[0].GetText(Translate.MaxInput+1);
    }
    internal static bool SameStart(string part,string whole) {
        string a=Regex.Replace(part,@"\s+","");
        string b=Regex.Replace(whole,@"\s+","");
        int n=Math.Min(96,a.Length);
        return n>=12 && b.StartsWith(a.Substring(0,n),StringComparison.Ordinal);
    }
    internal static string Get(string raw,out string hint) {
        string part=Translate.Clean(Uri.UnescapeDataString(raw));
        hint="";
        if(raw.Length<850 || part.Length==0) return part;
        try {
            var hwnd=GetForegroundWindow();
            var job=Task.Run(()=>SelectedText(hwnd));
            if(job.Wait(850) && !String.IsNullOrWhiteSpace(job.Result)) {
                string full=Translate.Clean(job.Result);
                if(SameStart(part,full)) {
                    if(job.Result.Length>Translate.MaxInput)
                        throw new InvalidDataException("选文较长，请分几次选择，每次最多 16000 个字符。");
                    if(full.Length>=part.Length-2) return full;
                }
            }
        } catch(InvalidDataException) {throw;} catch(Exception) { /* use the supplied selection */ }
        if(raw.Length>=850) hint="阅读器可能截短了选文。请展开原文核对末尾，必要时分段选择。";
        return part;
    }
}
