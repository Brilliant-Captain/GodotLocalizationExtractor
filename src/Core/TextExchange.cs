using System.Text;
using System.Text.Json;

namespace GodotLocalization;

public static class TextExchange
{
    static readonly string[] Columns=["key","original","translation","context","confidence","sources","obsolete"];
    public static List<Term> Read(string path,bool collapse=true)
    {
        if(!Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase))return TextExtractor.ReadTerms(path,collapse);
        if(new FileInfo(path).Length>128*1024*1024)throw new InvalidDataException("词表超过 128 MiB。");
        string text;try{text=File.ReadAllText(path,new UTF8Encoding(false,true)).TrimStart('\uFEFF');}catch(DecoderFallbackException){throw new InvalidDataException("CSV 需要 UTF-8 编码，请另存为 UTF-8 CSV。");}
        var rows=Parse(text).ToList();
        if(rows.Count==0)throw new InvalidDataException("CSV 词表为空。");
        var aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"source","original"},{"原文","original"},{"译文","translation"},{"键","key"},{"上下文","context"},{"来源","context"},{"类型","confidence"},{"过期","obsolete"}};
        var header=rows[0].Select(s=>s.Trim()).Select(s=>aliases.GetValueOrDefault(s,s.ToLowerInvariant())).ToArray();
        if(header.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=header.Length)throw new InvalidDataException("CSV 表头包含重复列。");
        if(!header.Contains("original")||!header.Contains("translation"))throw new InvalidDataException("CSV 需要 original 和 translation 两列（或原文、译文）。");
        var terms=new List<Term>();
        for(int n=1;n<rows.Count;n++)
        {
            var row=rows[n];if(row.Count==1&&row[0].Length==0)continue;
            if(row.Count!=header.Length)throw new InvalidDataException($"CSV 第 {n+1} 条记录的列数与表头不一致。");
            string Get(string name){int i=Array.IndexOf(header,name);return i<0?"":row[i];}
            string original=Get("original");if(original.Length==0){if(row.All(s=>s.Length==0))continue;throw new InvalidDataException($"CSV 第 {n+1} 条记录缺少原文。");}
            var t=new Term{Original=original,Translation=Get("translation"),Key=Get("key"),Context=Get("context"),Confidence=Get("confidence")};
            if(t.Key.Length==0)t.Key=TextExtractor.Key(original);
            if(t.Confidence.Length==0)t.Confidence="imported";
            string sources=Get("sources");
            if(sources.Length>0){try{t.Sources=JsonSerializer.Deserialize<List<string>>(sources)??[];if(t.Sources.Any(s=>s==null))throw new JsonException();}catch(JsonException){throw new InvalidDataException($"CSV 第 {n+1} 条记录的 sources 需要 JSON 字符串数组。");}}
            string obsolete=Get("obsolete");if(obsolete.Length>0&&obsolete!="0"&&obsolete!="1"&&!bool.TryParse(obsolete,out _))throw new InvalidDataException($"CSV 第 {n+1} 条记录的 obsolete 值无效。");
            t.Obsolete=obsolete=="1"||obsolete.Equals("true",StringComparison.OrdinalIgnoreCase);terms.Add(t);
        }
        if(!collapse)return terms;
        var result=new List<Term>();
        foreach(var group in terms.GroupBy(t=>t.Original,StringComparer.Ordinal))
        {
            var translations=group.Select(t=>t.Translation).Where(s=>s.Length>0).Distinct(StringComparer.Ordinal).ToArray();
            if(translations.Length>1)throw new InvalidDataException("同一原文存在不同译文："+group.Key);
            var term=group.First();term.Translation=translations.FirstOrDefault()??"";result.Add(term);
        }
        return result;
    }
    public static void Write(string path,IEnumerable<Term> terms)
    {
        var rows=terms.ToList();
        if(!Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase)){Files.Save(path,rows);return;}
        static string Quote(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
        var text=new StringBuilder("\uFEFF").AppendLine(string.Join(',',Columns));
        foreach(var t in rows)text.Append(string.Join(',',new[]{t.Key,t.Original,t.Translation,t.Context,t.Confidence,JsonSerializer.Serialize(t.Sources),t.Obsolete?"true":"false"}.Select(Quote))).Append("\r\n");
        Files.Write(path,text.ToString());
    }
    // Strict CSV quoting. CR/LF inside a quoted field is data, never trimmed.
    public static IEnumerable<List<string>> Parse(string text)
    {
        var row=new List<string>();var field=new StringBuilder();bool quoted=false,closed=false,started=false;
        for(int i=0;i<text.Length;i++)
        {
            char c=text[i];
            if(quoted){if(c=='"'){if(i+1<text.Length&&text[i+1]=='"'){field.Append('"');i++;}else{quoted=false;closed=true;}}else field.Append(c);continue;}
            if(c==','||c=='\r'||c=='\n')
            {
                row.Add(field.ToString());field.Clear();closed=false;started=false;
                if(c!=','){if(c=='\r'&&i+1<text.Length&&text[i+1]=='\n')i++;yield return row;row=[];}
                continue;
            }
            if(closed)throw new InvalidDataException("CSV 引号后存在无效字符。");
            if(c=='"'){if(started)throw new InvalidDataException("CSV 字段引号位置无效。");quoted=true;started=true;}
            else{started=true;field.Append(c);}
        }
        if(quoted)throw new InvalidDataException("CSV 引号未闭合。");
        if(started||closed||row.Count>0){row.Add(field.ToString());yield return row;}
    }
}
