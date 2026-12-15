using System.Text.RegularExpressions;

namespace GodotLocalization;

public static class StructuredText
{
    public static IEnumerable<(string Value,int Line,string Confidence)> Csv(string text,string locale,List<string> warnings,string path)
    {
        var rows=TextExchange.Parse(text.TrimStart('\uFEFF')).ToList();if(rows.Count==0)yield break;
        var aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            ["English"]="en",["Portuguese"]="pt",["Russian"]="ru",["Spanish"]="es",
            ["French"]="fr",["German"]="de",["Italian"]="it",["Japanese"]="ja",
            ["Korean"]="ko",["Chinese"]="zh",["Simplified Chinese"]="zh_CN",["Traditional Chinese"]="zh_TW",
            ["简体中文"]="zh_CN",["繁體中文"]="zh_TW",["Polish"]="pl",["Turkish"]="tr"};
        var header=rows[0].Select(s=>aliases.GetValueOrDefault(s.Trim(),s.Trim())).ToArray();int source=-1;
        bool localized=header.Length>1&&header[0].ToLowerInvariant() is "key" or "keys" or "id"&&
            header.Skip(1).All(s=>Regex.IsMatch(s,@"^[a-z]{2,3}(?:[_-][A-Za-z0-9]{2,8})*$"));
        if(localized)
        {
            string wanted=locale=="auto"?"en":locale.Replace('-','_');
            source=Array.FindIndex(header,1,s=>s.Replace('-','_').Equals(wanted,StringComparison.OrdinalIgnoreCase));
            if(source<0)source=Array.FindIndex(header,1,s=>s.Split('_','-')[0].Equals(wanted.Split('_','-')[0],StringComparison.OrdinalIgnoreCase));
            if(source<0){source=1;if(locale!="auto")warnings.Add("CSV 缺少源语言 "+locale+"，使用 "+header[source]+"："+path);}
        }
        else source=Array.FindIndex(header,s=>s.Equals("original",StringComparison.OrdinalIgnoreCase)||s.Equals("source",StringComparison.OrdinalIgnoreCase)||s=="原文");
        for(int i=source>=0?1:0;i<rows.Count;i++)
        {
            if(source>=0){if(source<rows[i].Count)yield return(rows[i][source],i+1,"ui");else warnings.Add("CSV 数据列缺失："+path+":"+(i+1));}
            else foreach(string value in rows[i])yield return(value,i+1,"data");
        }
    }
    public static IEnumerable<(string Value,int Line)> Po(string text)
    {
        string value="";int start=0,line=0;bool active=false;
        foreach(string raw in text.Split('\n'))
        {
            line++;string s=raw.Trim();
            var id=Regex.Match(s,"^msgid(?:_plural)?\\s+\"(.*)\"$");
            if(id.Success)
            {
                if(active&&value.Length>0)yield return(value,start);
                active=true;value=TextExtractor.Decode(id.Groups[1].Value);start=line;
            }
            else if(active&&s.StartsWith('"')&&s.EndsWith('"'))value+=TextExtractor.Decode(s[1..^1]);
            else {if(active&&value.Length>0)yield return(value,start);active=false;value="";}
        }
        if(active&&value.Length>0)yield return(value,start);
    }
    public static IEnumerable<(string Value,int Line)> Dialogue(string text)
    {
        int line=0;
        foreach(string raw in text.Split('\n'))
        {
            line++;string s=raw.Trim();
            if(s.Length==0||s.StartsWith('#')||s.StartsWith('~')||s.StartsWith("=>")||
                Regex.IsMatch(s,@"^(?:if|elif|else|while|do|set|var|match|when|import|using)\b"))continue;
            if(s.StartsWith("- "))s=s[2..].TrimStart();
            s=Regex.Replace(s,@"\s+\[if [^\]]+\]\s*$","");
            int jump=s.IndexOf(" =>",StringComparison.Ordinal);if(jump>=0)s=s[..jump];
            var speaker=Regex.Match(s,@"^[\p{L}\p{N}_ .\-]+:\s+");
            if(speaker.Success)s=s[speaker.Length..];
            if(s.Length>0)yield return(s,line);
        }
    }
}
