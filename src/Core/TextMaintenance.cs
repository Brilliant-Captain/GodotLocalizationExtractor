using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GodotLocalization;

public sealed record TransferOptions(string Mode="fill", string Match="original", bool Validate=true);
public sealed record TransferRow(string Original,string Before,string After,string Status,string Detail);
public sealed class TextOperation
{
    public string Backup {get;set;}="";
    public string Report {get;set;}="";
    public string AfterHash {get;set;}="";
}
public sealed class TransferReport
{
    public string Token {get;set;}=Guid.NewGuid().ToString("N");
    public string Source {get;set;}="";
    public TransferOptions Options {get;set;}=new();
    public int Updated {get;set;}
    public int Added {get;set;}
    public int Conflicts {get;set;}
    public int Skipped {get;set;}
    public List<TransferRow> Rows {get;set;}=[];
    public List<Term> ChangedTerms {get;set;}=[];
}
public sealed class TextMaintenance
{
    TransferReport? pending;
    List<Term>? next;
    string beforeHash="", sourceHash="", workspace="", projectHash="";
    internal static string Fingerprint(List<Term> terms)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(terms,Files.Json))));
    static List<Term> Clone(List<Term> terms)=>JsonSerializer.Deserialize<List<Term>>(JsonSerializer.Serialize(terms,Files.Json),Files.Json)!;
    public object Preview(Project p,string path,TransferOptions options)
    {
        pending=null;next=null;
        if(options.Mode is not ("fill" or "overwrite" or "append"))throw new InvalidDataException("请选择补空、覆盖或追加模式。");
        if(options.Match is not ("original" or "key-original" or "context-original" or "exact"))throw new InvalidDataException("匹配规则无效。");
        path=Path.GetFullPath(path);
        string hash=Files.Hash(path);var incoming=TextExchange.Read(path,false);
        if(Files.Hash(path)!=hash)throw new IOException("输入文件已变化，请重新预览。");
        var report=new TransferReport{Source=path,Options=options};
        var result=Clone(p.Terms);
        if(result.GroupBy(t=>t.Original,StringComparer.Ordinal).Any(g=>g.Count()>1))throw new InvalidDataException("当前工程存在重复原文，请先整理词表。");
        var current=result.ToDictionary(t=>t.Original,StringComparer.Ordinal);
        var keys=result.Where(t=>!t.Obsolete&&t.Key.Length>0).Select(t=>t.Key).ToHashSet(StringComparer.Ordinal);
        bool Match(Term a,Term b)=>options.Match switch
        {
            "key-original"=>a.Key==b.Key,
            "context-original"=>a.Context==b.Context,
            "exact"=>a.Key==b.Key&&a.Context==b.Context,
            _=>true
        };
        void Record(Term t,string before,string status,string detail)
        {
            report.Rows.Add(new(t.Original,before,t.Translation,status,detail));
            if(status=="conflict")report.Conflicts++;
            else if(status=="skipped")report.Skipped++;
        }
        foreach(var group in incoming.GroupBy(t=>t.Original,StringComparer.Ordinal))
        {
            var active=group.Where(t=>!t.Obsolete).ToArray();var exemplar=group.First();
            current.TryGetValue(group.Key,out var target);
            if(active.Length==0){Record(exemplar,target?.Translation??"","skipped","旧词条已过期");continue;}
            if(target?.Obsolete==true){Record(exemplar,target.Translation,"skipped","当前词条已过期");continue;}
            if(options.Mode=="append"&&target!=null){Record(exemplar,target.Translation,"skipped","原文已经存在");continue;}
            var candidates=active.Where(t=>target==null||Match(t,target)).ToArray();
            if(candidates.Length==0){Record(exemplar,target?.Translation??"","skipped","Key 或上下文不匹配");continue;}
            // Runtime translations are keyed by original text. Never select a last-wins
            // translation from ambiguous source duplicates, even across contexts.
            var translations=active.Select(t=>t.Translation).Where(t=>!string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.Ordinal).ToArray();
            if(translations.Length>1){Record(exemplar,target?.Translation??"","conflict","同一原文有多种旧译文");continue;}
            var selected=candidates.FirstOrDefault(t=>!string.IsNullOrWhiteSpace(t.Translation));
            if(selected==null){Record(exemplar,target?.Translation??"","skipped","空译文保持现状");continue;}
            if(target==null&&options.Mode!="append"){bool changed=keys.Contains(selected.Key);Record(selected,"",changed?"conflict":"skipped",changed?"相同 Key 的原文已变化":"新词表没有此原文");continue;}
            if(target!=null&&(target.Translation==selected.Translation||options.Mode=="fill"&&target.Translation.Length>0))
            {Record(selected,target.Translation,"skipped","已有译文保持现状");continue;}
            var issues=TextExtractor.Issues(selected);
            if(options.Validate&&issues.Count>0){Record(selected,target?.Translation??"","conflict",string.Join("；",issues));continue;}
            if(target==null)
            {
                target=Clone([selected])[0];target.Confidence="imported";target.Obsolete=false;
                result.Add(target);current.Add(target.Original,target);report.Added++;Record(target,"","added","");
            }
            else
            {
                string before=target.Translation;target.Translation=selected.Translation;report.Updated++;Record(target,before,"updated","");
            }
            report.ChangedTerms.Add(Clone([target])[0]);
        }
        pending=report;next=result;beforeHash=Fingerprint(p.Terms);sourceHash=hash;workspace=p.Workspace;projectHash=Files.Hash(p.ProjectFile);
        return new{report.Token,report.Source,report.Options,report.Updated,report.Added,report.Conflicts,report.Skipped,total=report.Rows.Count,rows=report.Rows.Take(200)};
    }
    public object Apply(Project p,string token)
    {
        var report=pending??throw new InvalidDataException("请先预览本次迁移。");
        if(token!=report.Token||workspace!=p.Workspace||Fingerprint(p.Terms)!=beforeHash||Files.Hash(report.Source)!=sourceHash||Files.Hash(p.ProjectFile)!=projectHash)
            throw new IOException("工程或输入文件已变化，请重新预览。");
        if(report.Updated+report.Added==0)throw new InvalidDataException("本次预览没有可应用的修改。");
        var previous=p.Terms;var previousOperation=p.LastTextOperation;
        string prefix="text-history/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+report.Token;
        var operation=new TextOperation{Backup=prefix+"-before.json",Report=prefix+"-report.json",AfterHash=Fingerprint(next!)};
        Files.Save(Files.Under(p.Workspace,operation.Backup),previous);
        Files.Save(Files.Under(p.Workspace,operation.Report),report);
        p.Terms=next!;p.LastTextOperation=operation;
        try{p.Save();}catch{p.Terms=previous;p.LastTextOperation=previousOperation;throw;}
        pending=null;next=null;
        return new{project=p,report=new{report.Updated,report.Added,report.Conflicts,report.Skipped,operation.Backup,operation.Report}};
    }
    public static Project Undo(Project p)
    {
        var op=p.LastTextOperation??throw new InvalidDataException("尚无可撤销的迁移。");
        if(Fingerprint(p.Terms)!=op.AfterHash||Fingerprint(Files.Load<Project>(p.ProjectFile).Terms)!=op.AfterHash)throw new IOException("迁移后词表已修改。请从 text-history 手动取回需要的译文。");
        var old=p.Terms;p.Terms=Files.Load<List<Term>>(HistoryPath(p,op.Backup));p.LastTextOperation=null;
        try{p.Save();}catch{p.Terms=old;p.LastTextOperation=op;throw;}return p;
    }
    static string HistoryPath(Project p,string relative)
    {
        if(!relative.StartsWith("text-history/",StringComparison.Ordinal))throw new InvalidDataException("迁移记录路径无效。");
        return Files.Under(p.Workspace,relative);
    }
    public static object ExportChanges(Project p,string path)
    {
        var op=p.LastTextOperation??throw new InvalidDataException("尚无差异记录。");
        string target=Path.GetFullPath(path),reportPath=HistoryPath(p,op.Report),backupPath=HistoryPath(p,op.Backup);
        if(new[]{p.ProjectFile,reportPath,backupPath}.Any(f=>target.Equals(f,StringComparison.OrdinalIgnoreCase)))throw new IOException("请选择独立的词表输出文件。");
        var report=Files.Load<TransferReport>(reportPath);
        if(target.Equals(report.Source,StringComparison.OrdinalIgnoreCase))throw new IOException("请选择旧词表以外的输出文件。");
        TextExchange.Write(target,report.ChangedTerms);return new{path=target,count=report.ChangedTerms.Count};
    }
}
