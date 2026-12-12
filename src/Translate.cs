using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class Translate {
    internal const int MaxInput = 16000;
    const int ChunkLength = 3200;
    const string Api = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=en&tl=zh-CN&dt=t&dj=1&ie=UTF-8&oe=UTF-8";
    internal static string Clean(string text) {
        // Keep real hyphens in scientific terms. Merge soft wrap breaks, keep paragraphs.
        string s = (text ?? "").Replace("\r\n","\n").Replace('\r','\n')
            .Replace("\u200B","").Replace("\uFEFF","").Replace("\u00A0"," ")
            .Replace("ﬀ","ff").Replace("ﬁ","fi").Replace("ﬂ","fl").Replace("ﬃ","ffi").Replace("ﬄ","ffl");
        s = Regex.Replace(s,@"[^\S\n]+"," ").Trim();
        s = Regex.Replace(s,@" *\n *","\n");
        s = s.Replace("\u00AD\n","").Replace("\u00AD","");
        s = Regex.Replace(s,@"(?<=\p{L}-)\n(?=\p{Ll})","");
        s = Regex.Replace(s,@"(?<!\n)\n(?!\n)"," ");
        return Regex.Replace(s,@"\n{3,}","\n\n").Trim();
    }

    internal static IEnumerable<string> Parts(string input) {
        while(input.Length > ChunkLength) {
            int end = input.LastIndexOf("\n\n", ChunkLength-1, StringComparison.Ordinal);
            if(end < ChunkLength/2)
                end = input.LastIndexOfAny(new char[]{'.','!','?','。','？','！'},ChunkLength-1)+1;
            if(end < ChunkLength/2) end = input.LastIndexOf(' ',ChunkLength-1);
            if(end < ChunkLength/2) end = ChunkLength;
            if(Char.IsHighSurrogate(input[end-1])) end--;
            yield return input.Substring(0,end).TrimEnd();
            input = input.Substring(end).TrimStart();
        }
        if(input.Length>0) yield return input;
    }

    public class Payload { public Sentence[] sentences {get;set;} }
    public class Sentence { public string trans {get;set;} }
    internal static string Parse(string body) {
        var reply = new JavaScriptSerializer().Deserialize<Payload>(body);
        var result = new StringBuilder();
        if(reply!=null && reply.sentences!=null)
            foreach(var row in reply.sentences)
                if(row!=null && row.trans!=null) result.Append(row.trans);
        if(String.IsNullOrWhiteSpace(result.ToString()))
            throw new InvalidOperationException("Google 没有返回译文，请稍后重试。");
        return result.ToString().Trim();
    }
    internal static async Task<string> Run(string text, int port, CancellationToken cancel) {
        if(string.IsNullOrWhiteSpace(text) || text.Length > MaxInput)
            throw new InvalidOperationException("请在 PDF 中选择 1 到 16000 个字符后重试。");
        if(port<1 || port>65535) throw new InvalidOperationException("请点击下方代理设置，输入有效的本地端口。");
        // Set an explicit HTTP proxy. Do not use PAC, direct connections or alternate hosts.
        var handler = new HttpClientHandler {
            UseProxy=true, Proxy=new WebProxy(new Uri("http://127.0.0.1:"+port),false),
            AllowAutoRedirect=false, UseCookies=false, AutomaticDecompression=DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        using(var client = new HttpClient(handler)) {
            client.Timeout=TimeSpan.FromSeconds(18);
            client.MaxResponseContentBufferSize=1024*1024;
            var list=new List<string>();
            foreach(string part in Parts(text)) {
                using(var data=new FormUrlEncodedContent(new[]{new KeyValuePair<string,string>("q",part)}))
                using(var response=await client.PostAsync(Api,data,cancel).ConfigureAwait(false)) {
                    if((int)response.StatusCode == 429)
                        throw new InvalidOperationException("Google 暂时限制了请求频率，请稍后重试。");
                    if(!response.IsSuccessStatusCode)
                        throw new InvalidOperationException("翻译请求失败（HTTP "+(int)response.StatusCode+"）。请检查代理节点，稍后重试。");
                    list.Add(Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false)));
                }
            }
            return string.Join("\n",list);
        }
    }
}
