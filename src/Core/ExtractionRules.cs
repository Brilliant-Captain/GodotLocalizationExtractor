using System.Text.RegularExpressions;

namespace GodotLocalization;

public sealed class ExtractionRules
{
    public string Preset {get;set;}="balanced";
    public string ExcludePaths {get;set;}="";
    public string IncludePattern {get;set;}="";
    public string ExcludePattern {get;set;}="";
    public void Validate()
    {
        if(Preset is not ("balanced" or "ui" or "broad"))throw new InvalidDataException("提取预设无效。");
        if(ExcludePaths.Length>8000)throw new InvalidDataException("排除路径规则过长。");
        Compile(IncludePattern);Compile(ExcludePattern);
    }
    internal static Regex? Compile(string pattern)
    {
        if(pattern.Length>2000)throw new InvalidDataException("提取正则最长 2000 字符。");
        try{return pattern.Length==0?null:new Regex(pattern,RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));}
        catch(ArgumentException){throw new InvalidDataException("提取正则格式错误。");}
    }
    internal Func<string,bool> PathFilter()
    {
        var globs=ExcludePaths.Split(['\n','\r',';'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Select(s=>new Regex("^"+Regex.Escape(s.Replace('\\','/')).Replace(@"\*", ".*").Replace(@"\?",".")+"$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100))).ToArray();
        return path=>!globs.Any(g=>g.IsMatch(path));
    }
}
