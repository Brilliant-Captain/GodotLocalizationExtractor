using System.Text.Json;

namespace GodotLocalization;

public static class TranslationImport
{
    public static object Apply(Project p,string path,bool clearEmpty=false,string encoding="auto",string delimiter="auto")
    {
        string projectHash=Files.Hash(p.ProjectFile);
        var input=TextExchange.ReadDocument(path,false,encoding,delimiter);
        var next=JsonSerializer.Deserialize<List<Term>>(JsonSerializer.Serialize(p.Terms,Files.Json),Files.Json)!;
        if(next.GroupBy(t=>t.Original,StringComparer.Ordinal).Any(g=>g.Count()>1))throw new InvalidDataException("当前工程存在重复原文，请先整理词表。");
        var map=next.ToDictionary(t=>t.Original,StringComparer.Ordinal);
        var report=new TransferReport{Source=Path.GetFullPath(path),Options=new("import-all","original",false)};
        int matched=0,unchanged=0,emptySkipped=0,unmatched=0,obsoleteSkipped=0,withIssues=0;
        foreach(var group in input.Terms.GroupBy(t=>t.Original,StringComparer.Ordinal))
        {
            var active=group.Where(t=>!t.Obsolete).ToArray();
            if(active.Length==0){obsoleteSkipped++;continue;}
            if(!map.TryGetValue(group.Key,out var target)){unmatched++;continue;}
            if(target.Obsolete){obsoleteSkipped++;continue;}
            matched++;
            var values=active.Select(t=>t.Translation).Where(t=>clearEmpty||t.Length>0).Distinct(StringComparer.Ordinal).ToArray();
            if(values.Length>1)throw new InvalidDataException("同一原文存在不同译文："+group.Key);
            if(values.Length==0){emptySkipped++;continue;}
            if(target.Translation==values[0]){unchanged++;continue;}
            string before=target.Translation;target.Translation=values[0];report.Updated++;
            var issues=TextExtractor.Issues(target);if(issues.Count>0)withIssues++;
            report.Rows.Add(new(target.Original,before,target.Translation,"updated",string.Join("；",issues)));report.ChangedTerms.Add(target);
        }
        report.Skipped=unchanged+emptySkipped+unmatched+obsoleteSkipped;
        if(Files.Hash(p.ProjectFile)!=projectHash)throw new IOException("工程或输入文件已变化，请重新预览。");
        if(report.Updated>0){
            string prefix="text-history/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+report.Token;
            var operation=new TextOperation{Backup=prefix+"-before.json",Report=prefix+"-report.json",AfterHash=TextMaintenance.Fingerprint(next)};
            Files.Save(Files.Under(p.Workspace,operation.Backup),p.Terms);Files.Save(Files.Under(p.Workspace,operation.Report),report);
            var previous=p.Terms;var previousOperation=p.LastTextOperation;p.Terms=next;p.LastTextOperation=operation;
            try{p.Save();}catch{p.Terms=previous;p.LastTextOperation=previousOperation;throw;}
        }
        return new{project=p,report=new{updated=report.Updated,matched,unchanged,emptySkipped,unmatched,obsoleteSkipped,withIssues,total=input.Terms.Count,input.Encoding,input.Delimiter,clearEmpty,backup=report.Updated>0?p.LastTextOperation!.Backup:""}};
    }
}
