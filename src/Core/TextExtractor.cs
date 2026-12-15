using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GodotLocalization;

public static class TextExtractor
{
    public static readonly HashSet<string> TextExtensions=new(StringComparer.OrdinalIgnoreCase){".gd",".tscn",".tres",".json",".csv",".po",".pot",".txt",".md",".dialogue"};
    public static readonly HashSet<string> RecoverExtensions=new(StringComparer.OrdinalIgnoreCase){".gdc",".gde",".scn",".res",".translation",".remap",".import",".godot",".binary",".uid"};
    static readonly Regex Token=new("(?:%\\([^)]+\\))?%?(?:[0-9]+\\$)?[-+0 #]*[0-9]*(?:\\.[0-9]+)?[sdif]|\\{[^{}\\r\\n]+\\}|\\[/?[a-zA-Z][^\\]\\r\\n]*\\]",RegexOptions.Compiled);
    public static string Key(string text){uint h=5381;foreach(var rune in text.EnumerateRunes())h=unchecked(h*33+(uint)rune.Value);return h.ToString(CultureInfo.InvariantCulture);}
    public static List<string> Issues(Term t)
    {
        var issues=new List<string>();if(string.IsNullOrWhiteSpace(t.Translation))return issues;
        string[] Tokens(string v)=>Regex.Matches(v,@"(?<!%)%(?!%)(?:\d+\$)?[-+0 #]*\d*(?:\.\d+)?[sdifvcoxXeEgG]|(?<!\{)\{[^{}\r\n]*\}(?!\})|\[/?[a-zA-Z][^\]\r\n]*\]").Select(m=>m.Value).Order().ToArray();
        if(!Tokens(t.Original).SequenceEqual(Tokens(t.Translation)))issues.Add("占位符或富文本标签不一致");
        if(t.Original.StartsWith(' ')!=t.Translation.StartsWith(' ') || t.Original.EndsWith(' ')!=t.Translation.EndsWith(' '))issues.Add("首尾空格与原文不同");
        if(t.Original.Count(c=>c=='\n')!=t.Translation.Count(c=>c=='\n'))issues.Add("换行数量与原文不同");
        return issues;
    }
    public static List<Term> ReadTerms(string path,bool collapse=true)
    {
        if(new FileInfo(path).Length>128*1024*1024)throw new InvalidDataException("词表超过 128 MiB。");
        var data=Files.Load<List<Term>>(path);
        if(data.Any(t=>t==null||t.Original==null||t.Translation==null||string.IsNullOrEmpty(t.Original)))throw new InvalidDataException("词表必须是含 original 和 translation 字符串的数组。");
        foreach(var t in data){ if(string.IsNullOrEmpty(t.Key))t.Key=Key(t.Original);t.Context??="";t.Confidence??="candidate";t.Sources=(t.Sources??[]).Where(s=>s!=null).ToList(); }
        if(!collapse)return data;
        if(data.GroupBy(t=>t.Original,StringComparer.Ordinal).Any(g=>g.Select(t=>t.Translation).Where(s=>s.Length>0).Distinct().Count()>1))throw new InvalidDataException("词表中同一原文存在不同译文，请先解决冲突。");
        return data.GroupBy(t=>t.Original,StringComparer.Ordinal).Select(g=>g.OrderByDescending(t=>t.Translation.Length>0).First()).ToList();
    }
    public static List<Term> Scan(string root,List<Term> previous,List<string> warnings,CancellationToken ct,Action<string> log,out int scanned,ExtractionRules? rules=null,string sourceLocale="auto")
    {
        rules??=new();rules.Validate();var pathFilter=rules.PathFilter();var include=ExtractionRules.Compile(rules.IncludePattern);var exclude=ExtractionRules.Compile(rules.ExcludePattern);
        var terms=new Dictionary<string,Term>(StringComparer.Ordinal);scanned=0;
        var old=previous.GroupBy(t=>t.Original,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.Ordinal);
        void Add(string text,string source,string confidence)
        {
            if(!Valid(text,confidence=="ui"||rules.Preset=="broad"))return;
            if(rules.Preset=="ui"&&confidence!="ui")return;
            try{if(include!=null&&!include.IsMatch(text)||exclude!=null&&exclude.IsMatch(text))return;}
            catch(RegexMatchTimeoutException){throw new InvalidDataException("提取正则执行超时，请简化表达式。");}
            if(!terms.TryGetValue(text,out var t))
            {
                old.TryGetValue(text,out var prior);
                t=new Term {Original=text,Key=prior?.Key??Key(text),Translation=prior?.Translation??"",Context=prior?.Context??source,Confidence=confidence,Extra=prior?.Extra};terms.Add(text,t);
            }
            if(!t.Sources.Contains(source)&&t.Sources.Count<100)t.Sources.Add(source);
            if(confidence=="ui")t.Confidence="ui";
        }
        foreach(string file in Files.Enumerate(root).Order(StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();string ext=Path.GetExtension(file).ToLowerInvariant();string rel=Path.GetRelativePath(root,file).Replace('\\','/');
            if(rel.StartsWith("_gloc/",StringComparison.OrdinalIgnoreCase)||!pathFilter(rel))continue;
            if(!TextExtensions.Contains(ext)||rel.StartsWith(".git/")||rel.StartsWith(".godot/editor/")||Path.GetFileName(file) is "auto_translator.gd" or "greedy_extractor.gd" or "translator_runtime.gd" || Path.GetFileName(file).StartsWith("greedy_translation"))continue;
            if(new FileInfo(file).Length>32*1024*1024)
            {
                if(ext is ".tscn" or ".tres" or ".gd")
                {
                    using var reader=new StreamReader(file,new UTF8Encoding(false,true));
                    try{foreach(var literal in StreamLiterals(reader))
                    {
                        ct.ThrowIfCancellationRequested();if(literal.Metadata)continue;
                        bool ui=Regex.IsMatch(literal.Prefix,@"(?:\b(?:text|tooltip_text|hint_tooltip|placeholder_text|title|dialog_text)\s*=\s*|\b(?:tr|tr_n|set_text|set_tooltip_text)\s*\(\s*)$");
                        Add(literal.Value,rel+":"+literal.Line,ui?"ui":"candidate");
                    }}catch(DecoderFallbackException){warnings.Add($"非 UTF-8 大型文本：{rel}");}
                    scanned++;log("已流式扫描大型资源："+rel);continue;
                }
                warnings.Add($"跳过超过 32 MiB 的数据文本：{rel}");continue;
            }
            string text;try{text=File.ReadAllText(file,new UTF8Encoding(false,true));}catch(DecoderFallbackException){warnings.Add($"非 UTF-8 文本：{rel}");continue;}
            scanned++;
            if(ext.Equals(".json",StringComparison.OrdinalIgnoreCase))
            {
                try{using var doc=JsonDocument.Parse(text);void Walk(JsonElement e,string ctx){if(e.ValueKind==JsonValueKind.String)Add(e.GetString()!,rel+":"+ctx,Regex.IsMatch(ctx,@"\.(?:text|title|description|message|dialogue|tooltip|placeholder|content)$",RegexOptions.IgnoreCase)?"ui":"data");else if(e.ValueKind==JsonValueKind.Array){int i=0;foreach(var item in e.EnumerateArray())Walk(item,ctx+"["+(i++)+"]");}else if(e.ValueKind==JsonValueKind.Object)foreach(var p in e.EnumerateObject())Walk(p.Value,ctx+"."+p.Name);}Walk(doc.RootElement,"$");}
                catch(JsonException){warnings.Add($"JSON 格式错误：{rel}");}continue;
            }
            if(ext==".csv"){try{foreach(var entry in StructuredText.Csv(text,sourceLocale,warnings,rel))Add(entry.Value,rel+":"+entry.Line,entry.Confidence);}catch(InvalidDataException e){warnings.Add("CSV 格式错误："+rel+"："+e.Message);}continue;}
            if(ext is ".po" or ".pot"){foreach(var entry in StructuredText.Po(text))Add(entry.Value,rel+":"+entry.Line,"ui");continue;}
            if(ext==".dialogue"){foreach(var entry in StructuredText.Dialogue(text))Add(entry.Value,rel+":"+entry.Line,"ui");continue;}
            if(ext is ".txt" or ".md"){int line=0;foreach(var s in text.Split('\n'))Add(s.TrimEnd('\r'),rel+":"+(++line),"data");continue;}
            foreach(var literal in Literals(text))
            {
                string before=text[Math.Max(0,literal.Start-100)..literal.Start];
                // Scene metadata describes nodes and resources, rather than displayed text.
                int lineStart=text.LastIndexOf('\n',Math.Max(0,literal.Start-1));string linePrefix=text[(lineStart+1)..literal.Start].TrimStart();
                if((ext is ".tscn" or ".tres")&&linePrefix.StartsWith('['))continue;
                bool ui=Regex.IsMatch(before,@"(?:\b(?:text|tooltip_text|hint_tooltip|placeholder_text|title|dialog_text)\s*=\s*|\b(?:tr|tr_n|set_text|set_tooltip_text)\s*\(\s*)$",RegexOptions.CultureInvariant);
                Add(literal.Value,rel+":"+literal.Line,ui?"ui":"candidate");
            }
            if(scanned%100==0)log($"已扫描 {scanned} 个文本文件，候选 {terms.Count} 条");
        }
        foreach(var t in previous)if(!terms.ContainsKey(t.Original)){t.Obsolete=true;terms.TryAdd(t.Original,t);}
        return terms.Values.ToList();
    }
    static bool Valid(string text,bool ui)
    {
        var s=text.Trim();if(s.Length==0||s.Length>20000||!s.Any(char.IsLetter)||s.Contains('\0'))return false;
        if(s.StartsWith("res://")||s.StartsWith("user://")||s.StartsWith("uid://")||s.StartsWith("http://")||s.StartsWith("https://"))return false;
        if(ui)return true;
        if(s.Length>2048||s.Contains("shader_type ")||s.Contains("uniform sampler")||s.StartsWith("// Game:")||s.Contains("\"classname\" \"worldspawn\""))return false;
        if(s.Length>=48&&Regex.IsMatch(s,@"^[A-Za-z0-9+/=]+$"))return false;
        if(Regex.IsMatch(s,@"^[A-Za-z0-9_./\\-]+\.(png|jpg|tscn|tres|gd|wav|ogg|ttf|otf|import|uid)$",RegexOptions.IgnoreCase))return false;
        if(Regex.IsMatch(s,@"^[a-z_][a-z0-9_]*$")||Regex.IsMatch(s,@"^[A-Z][a-z]+(?:[A-Z][a-z0-9]+)+$")||s.StartsWith("NodePath("))return false;
        if(s.Contains('_')&&!s.Contains(' '))return false;
        if(s is "Control" or "Node" or "Node2D" or "Node3D" or "Label" or "Button" or "FontFile" or "Resource" or "PackedScene" or "DXT1 RGB8" or "DXT5 RGBA8")return false;
        return true;
    }
    public static IEnumerable<(string Value,int Start,int Line)> Literals(string text)
    {
        int line=1;for(int i=0;i<text.Length;)
        {
            char c=text[i];if(c=='\n'){line++;i++;continue;}if(c=='#'){while(i<text.Length&&text[i]!='\n')i++;continue;}
            if(c!='"'&&c!='\''){i++;continue;}
            int start=i,startLine=line;bool triple=i+2<text.Length&&text[i+1]==c&&text[i+2]==c;int width=triple?3:1;i+=width;var b=new StringBuilder();bool closed=false;
            while(i<text.Length)
            {
                if(text[i]==c&&(!triple||i+2<text.Length&&text[i+1]==c&&text[i+2]==c)){i+=width;closed=true;break;}
                if(text[i]=='\n')line++;
                if(text[i]=='\\'&&i+1<text.Length){b.Append(text[i++]);b.Append(text[i++]);}else b.Append(text[i++]);
            }
            if(closed)yield return(Decode(b.ToString()),start,startLine);
        }
    }
    public static IEnumerable<(string Value,int Line,string Prefix,bool Metadata)> StreamLiterals(TextReader reader)
    {
        int line=1;var prefix=new StringBuilder();bool metadata=false,seenContent=false;
        void Track(int c){if(c=='\n'){line++;prefix.Clear();metadata=false;seenContent=false;}else{if(!seenContent&&!char.IsWhiteSpace((char)c)){seenContent=true;metadata=c=='[';}if(prefix.Length==160)prefix.Remove(0,1);prefix.Append((char)c);}}
        int ch;while((ch=reader.Read())>=0)
        {
            if(ch=='#'){while((ch=reader.Read())>=0&&ch!='\n'){}if(ch>=0)Track(ch);continue;}
            if(ch!='"'&&ch!='\''){Track(ch);continue;}
            int quote=ch,startLine=line;string before=prefix.ToString();bool meta=metadata;bool triple=false;
            if(reader.Peek()==quote){reader.Read();if(reader.Peek()==quote){reader.Read();triple=true;}else{prefix.Append("\"\"");continue;}}
            var value=new StringBuilder();bool closed=false,tooLong=false;
            void Add(int c){if(value.Length<20000)value.Append((char)c);else tooLong=true;if(c=='\n')line++;}
            while((ch=reader.Read())>=0)
            {
                if(ch=='\\'){Add(ch);if((ch=reader.Read())>=0)Add(ch);continue;}
                if(ch==quote)
                {
                    if(!triple){closed=true;break;}
                    if(reader.Peek()==quote){reader.Read();if(reader.Peek()==quote){reader.Read();closed=true;break;}Add(quote);Add(quote);continue;}
                }
                Add(ch);
            }
            prefix.Clear();prefix.Append("<literal>");
            if(closed&&!tooLong)yield return(Decode(value.ToString()),startLine,before,meta);
        }
    }
    public static string Decode(string value)
    {
        var b=new StringBuilder();for(int i=0;i<value.Length;i++)
        {
            char c=value[i];if(c!='\\'||i+1==value.Length){b.Append(c);continue;}char n=value[++i];
            if(n is 'u' or 'U') {int len=n=='u'?4:8;if(i+len<value.Length&&int.TryParse(value.AsSpan(i+1,len),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out int code)&&Rune.IsValid(code)){b.Append(char.ConvertFromUtf32(code));i+=len;continue;}}
            b.Append(n switch{'n'=>'\n','r'=>'\r','t'=>'\t','b'=>'\b','f'=>'\f','v'=>'\v','a'=>'\a','"'=>'"','\''=>'\'','\\'=>'\\',_=>n});
        }return b.ToString();
    }
    public static IEnumerable<List<string>> Csv(string text)
    {
        var fields=new List<string>();var b=new StringBuilder();bool quoted=false;
        for(int i=0;i<text.Length;i++){char c=text[i];if(c=='"'){if(quoted&&i+1<text.Length&&text[i+1]=='"'){b.Append('"');i++;}else quoted=!quoted;}else if(c==','&&!quoted){fields.Add(b.ToString());b.Clear();}else if(c=='\n'&&!quoted){fields.Add(b.ToString().TrimEnd('\r'));b.Clear();yield return fields;fields=[];}else b.Append(c);}
        if(quoted)throw new InvalidDataException("CSV 引号未闭合。");if(b.Length>0||fields.Count>0){fields.Add(b.ToString());yield return fields;}
    }
}
