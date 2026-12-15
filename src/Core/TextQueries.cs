using System.Text.Json;
using System.Text.RegularExpressions;

namespace GodotLocalization;

public sealed class TextQuery
{
    public string Search { get; set; } = "";
    public string Field { get; set; } = "all";
    public string Status { get; set; } = "all";
    public string Confidence { get; set; } = "";
    public string Extension { get; set; } = "";
    public bool CaseSensitive { get; set; }
    public bool Regex { get; set; }
    public bool Invert { get; set; }
    public int MinLength { get; set; }
    public int MaxLength { get; set; }
    public string Sort { get; set; } = "id";
}

public static class TextQueries
{
    public static TextQuery Read(JsonElement args) => args.TryGetProperty("query", out var value)
        ? value.Deserialize<TextQuery>(Files.Json) ?? new() : new();

    public static int[] Apply(IReadOnlyList<Term> terms, TextQuery q)
    {
        if(q.Search.Length>512)throw new InvalidDataException("搜索表达式最多 512 个字符。");
        if(q.MinLength<0||q.MaxLength<0||q.MaxLength>0&&q.MinLength>q.MaxLength)throw new InvalidDataException("文本长度范围无效。");
        Regex? regex=null;
        if(q.Regex&&q.Search.Length>0)
        {
            try { regex=new Regex(q.Search,RegexOptions.CultureInvariant|(q.CaseSensitive?RegexOptions.None:RegexOptions.IgnoreCase),TimeSpan.FromMilliseconds(50)); }
            catch(ArgumentException) { throw new InvalidDataException("正则表达式无效，请检查语法。"); }
        }
        var comparison=q.CaseSensitive?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
        var result=new List<int>();var timer=System.Diagnostics.Stopwatch.StartNew();
        for(int index=0;index<terms.Count;index++)
        {
            if(timer.ElapsedMilliseconds>1500)throw new InvalidDataException("搜索耗时过长，请简化表达式。");
            var t=terms[index];
            if(q.Status=="obsolete"?!t.Obsolete:t.Obsolete)continue;
            if(q.Status=="ui"&&t.Confidence!="ui"||q.Status=="untranslated"&&t.Translation.Length>0||q.Status=="translated"&&t.Translation.Length==0||q.Status=="issues"&&TextExtractor.Issues(t).Count==0)continue;
            if(q.Confidence.Length>0&&q.Confidence!=t.Confidence)continue;
            var sources=t.Sources.Count>0?t.Sources:[t.Context];
            if(q.Extension.Length>0&&!sources.Any(s=>Regex.IsMatch(s,Regex.Escape(q.Extension)+@"(?::\d+)?$",RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(50))))continue;
            if(t.Original.Length<q.MinLength||q.MaxLength>0&&t.Original.Length>q.MaxLength)continue;
            if(q.Search.Length>0)
            {
                var fields=q.Field switch { "original"=>new[]{t.Original},"translation"=>[t.Translation],"key"=>[t.Key],"source"=>sources.ToArray(),_=>new[]{t.Original,t.Translation,t.Key,t.Context}.Concat(sources).ToArray() };
                bool match;
                try { match=fields.Any(s=>regex?.IsMatch(s)??s.Contains(q.Search,comparison)); }
                catch(RegexMatchTimeoutException) { throw new InvalidDataException("搜索耗时过长，请简化表达式。"); }
                if(q.Invert?match:!match)continue;
            }
            result.Add(index);
        }
        return q.Sort switch {
            "original"=>result.OrderBy(i=>terms[i].Original,StringComparer.OrdinalIgnoreCase).ToArray(),
            "translation"=>result.OrderBy(i=>terms[i].Translation,StringComparer.OrdinalIgnoreCase).ToArray(),
            "key"=>result.OrderBy(i=>terms[i].Key,StringComparer.OrdinalIgnoreCase).ToArray(),
            "source"=>result.OrderBy(i=>terms[i].Context,StringComparer.OrdinalIgnoreCase).ToArray(),
            "length"=>result.OrderByDescending(i=>terms[i].Original.Length).ToArray(),
            _=>result.ToArray()
        };
    }
}
