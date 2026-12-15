using System.Text.RegularExpressions;

namespace GodotLocalization;

public sealed class RecoveryOverview
{
    public int ExitCode {get;set;}
    public int? ScriptsRecovered {get;set;}
    public int? ScriptsFailed {get;set;}
    public int? FailedConversions {get;set;}
    public int MissingImports {get;set;}
    public int MissingDependencies {get;set;}
    public int ScenesExpected {get;set;}
    public int ScenesConverted {get;set;}
    public List<string> ParseFiles {get;set;}=[];
    public List<string> MergeConflictFiles {get;set;}=[];
    public List<string> ErrorMessages {get;set;}=[];
    public List<string> Notes {get;set;}=[];
    public List<string> Warnings {get;set;}=[];
}

public static class RecoveryDiagnostics
{
    public static bool HasMergeMarkers(string text)=>
        Regex.IsMatch(text,@"(?m)^<<<<<<< [^\r\n]+")&&Regex.IsMatch(text,@"(?m)^=======[ \t]*\r?$");
    public static RecoveryOverview Analyze(string text,int exitCode,Func<string,bool>? mergeLookup=null)
    {
        int? Count(string label){var m=Regex.Match(text,@"(?m)^"+Regex.Escape(label)+@":\s*(\d+)");return m.Success&&int.TryParse(m.Groups[1].Value,out int n)?n:null;}
        var r=new RecoveryOverview{ExitCode=exitCode,ScriptsRecovered=Count("Decompiled scripts"),ScriptsFailed=Count("Scripts not decompiled"),FailedConversions=Count("Failed conversions"),
            MissingImports=Regex.Matches(text,@"(?m)^\s*\* No existing resources found for this import").Count,
            MissingDependencies=Regex.Matches(text,@"(?m)^\s*\* Errors during dependency resolution:").Count};
        r.ParseFiles=Regex.Matches(text,@"(?m)^ERROR:\s+(res://[^\r\n]+?):\d+\s+-\s+Parse Error:")
            .Select(m=>m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();
        r.ErrorMessages=text.Split('\n').Select(l=>l.TrimEnd('\r')).Where(l=>l.StartsWith("ERROR:",StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Take(50).ToList();
        foreach(string path in r.ParseFiles)
        {
            bool conflict=false;
            try{conflict=mergeLookup?.Invoke(path)??false;}catch(IOException){}catch(ArgumentException){}
            if(conflict)r.MergeConflictFiles.Add(path);
            r.Warnings.Add("资源解析异常："+path+(conflict?"（原资源含未解决的合并冲突标记）":"")+"。");
        }
        if(r.MissingImports>0||r.MissingDependencies>0)
            r.Notes.Add($"文本包恢复：{r.MissingImports} 项导入缺少资源，{r.MissingDependencies} 项依赖不全；本次省略了图片、音频、模型等非文本数据，该数字不是失败词条数。");
        if(r.ScriptsRecovered is {} recovered)r.Notes.Add($"脚本恢复：{recovered} 成功，{r.ScriptsFailed?.ToString()??"未知"} 未恢复。");
        if(r.ScriptsFailed>0)r.Warnings.Add($"有 {r.ScriptsFailed} 个脚本未恢复，请检查原始日志。");
        if(r.FailedConversions is {} total&&total>r.MissingImports+r.MissingDependencies)
            r.Warnings.Add($"另有 {total-r.MissingImports-r.MissingDependencies} 项未分类的资源转换失败，详见恢复日志。");
        if(r.Warnings.Count==0&&(exitCode!=0||r.ErrorMessages.Count>0))
            r.Warnings.Add($"资源恢复包含未分类提示（退出码 {exitCode}），请查看 recovery.log。");
        return r;
    }
}
