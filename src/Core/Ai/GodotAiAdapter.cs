using System.Text.Json;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("GodotLocalizationExtractor")]
[assembly: InternalsVisibleTo("GodotLocalization.Tests")]

namespace GodotLocalization.Ai;

internal static class UiLanguage
{
    internal static string Current {get;set;}="zh-CN";
    internal static string Pick(string zh,string en)=>Current=="en"?en:zh;
}
internal record TextEntry(int Id,string Namespace,string Key,string Text,string Original,uint SourceHash=0,uint NamespaceHash=0,uint KeyHash=0,string Mark="");
internal sealed class AiSourceDocument {internal List<TextEntry> Entries {get;}=[];}
internal static class CsvRecords
{
    internal static IEnumerable<string[]> Read(string path)=>TextExchange.Parse(File.ReadAllText(path).TrimStart('\uFEFF')).Select(r=>r.ToArray());
}
internal static class AiStructuredCsv
{
    internal static bool IsSource(string path)=>true;
    internal static AiSourceDocument Read(string path)
    {
        var doc=new AiSourceDocument();
        foreach(var term in TextExchange.Read(path).Where(t=>!t.Obsolete))
            doc.Entries.Add(new(doc.Entries.Count,"",AiProject.Digest(term.Original),term.Original,term.Original,uint.Parse(TextExtractor.Key(term.Original))));
        return doc;
    }
    internal static void AddContext(AiProject project)
    {
        var originals=TextExchange.Read(project.Input).ToDictionary(t=>t.Original,StringComparer.Ordinal);
        foreach(var row in project.Rows)
        {
            var term=originals[row.Entry.Original];
            row.SourceContext=term.Context+(term.Sources.Count>0?"\n"+string.Join("\n",term.Sources.Take(8)):"");
            if(!string.IsNullOrWhiteSpace(term.Translation))
            {
                row.Translation=term.Translation;row.Candidate=term.Translation;row.Locked=true;row.Origin="Godot";
                row.Issues=AiQuality.Check(project,row,term.Translation);row.Status=row.Issues.Count==0?"accepted":"review";
            }
        }
    }
    internal static void Write(AiProject project,string target)
    {
        var terms=TextExchange.Read(project.Input);var lookup=project.Rows.ToDictionary(r=>r.Entry.Original,StringComparer.Ordinal);
        foreach(var term in terms)
        {
            if(!lookup.TryGetValue(term.Original,out var row))continue;
            term.Translation=row.Status=="accepted"?row.Translation:row.Status=="keep_original"?term.Original:"";
        }
        TextExchange.Write(target,terms);
        var back=TextExchange.Read(target);
        if(back.Count!=terms.Count||!back.Zip(terms).All(pair=>pair.First.Original==pair.Second.Original&&pair.First.Translation==pair.Second.Translation&&pair.First.Key==pair.Second.Key&&pair.First.Context==pair.Second.Context))
            throw new IOException("Godot dictionary readback differs.");
    }
}
internal static class GodotAiAdapter
{
    internal static object Sync(Project project,AiProject task,IEnumerable<Term> selection)
    {
        if(task.WorkbenchInput.Length==0||!string.Equals(Path.GetFullPath(task.WorkbenchInput),project.ProjectFile,StringComparison.OrdinalIgnoreCase))
            throw new IOException("This task is not linked to this Godot workbench.");
        if(task.TargetLanguage.Replace('-','_')!=project.TargetLocale)
            throw new IOException("AI target locale differs from the Godot project. Save matching target languages before applying.");
        if(TextMaintenance.Fingerprint(project.Terms)!=TextMaintenance.Fingerprint(Files.Load<Project>(project.ProjectFile).Terms))
            throw new IOException("Godot workbench changed on disk. Reopen it before syncing.");
        var terms=selection.Where(t=>!t.Obsolete).ToList();if(terms.Count==0)throw new IOException("No active source entries selected.");
        string source=Files.Under(task.Directory,"sources/"+Guid.NewGuid().ToString("N")+".json");
        TextExchange.Write(source,terms);int reused=task.UpdateSource(source);
        task.WorkbenchInput=project.ProjectFile;task.GodotBindingFingerprint=TextMaintenance.Fingerprint(project.Terms);
        task.SourceLanguage=project.SourceLocale.Replace('_','-');task.Save();
        return new{reused,total=task.Rows.Count,pending=task.Rows.Count(r=>r.Status=="pending")};
    }
    internal static AiProject Create(Project project,IEnumerable<Term> selection)
    {
        var terms=selection.Where(t=>!t.Obsolete).ToList();
        if(terms.Count==0)throw new IOException("No active source entries selected.");
        string folder=Files.Under(project.Workspace,"ai/tasks/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        string source=Path.Combine(folder,"source.json");TextExchange.Write(source,terms);
        var task=AiProject.Create(folder,source);task.Name=project.Name;
        task.SourceLanguage=project.SourceLocale.Replace('_','-');task.TargetLanguage=project.TargetLocale.Replace('_','-');
        task.WorkbenchInput=project.ProjectFile;task.GodotBindingFingerprint=TextMaintenance.Fingerprint(project.Terms);
        task.Save();project.AiProject=Path.GetRelativePath(project.Workspace,folder).Replace('\\','/');project.Save();return task;
    }
    internal static int Apply(Project project,AiProject task)
    {
        task.CheckSource();
        if(task.WorkbenchInput.Length==0||task.GodotBindingFingerprint.Length==0)throw new IOException("This task is not linked to a Godot workbench. Export JSON or CSV, or create a task from the current text workbench.");
        if(!string.Equals(Path.GetFullPath(task.WorkbenchInput),project.ProjectFile,StringComparison.OrdinalIgnoreCase)||
            task.GodotBindingFingerprint!=TextMaintenance.Fingerprint(project.Terms)||
            task.GodotBindingFingerprint!=TextMaintenance.Fingerprint(Files.Load<Project>(project.ProjectFile).Terms))
            throw new IOException("Godot source or translations changed after the AI snapshot. Create a new task from the current workbench, or export this task separately.");
        if(task.TargetLanguage.Replace('-','_')!=project.TargetLocale)
            throw new IOException("AI target locale differs from the Godot project. Save matching target languages before applying.");
        var incoming=task.Rows.Where(r=>r.Status=="accepted"&&!string.IsNullOrWhiteSpace(r.Translation)).ToList();
        foreach(var row in incoming)
        {
            var issues=AiQuality.Check(task,row,row.Translation);
            if(issues.Count>0&&!AiQuality.Approved(row,row.Translation,issues))throw new IOException("Resolve AI validation issues before applying.");
            if(TextExtractor.Issues(new(){Original=row.Entry.Original,Translation=row.Translation}).Any(i=>i.Contains("占位符")))throw new IOException("Godot placeholders or BBCode differ. Correct them before applying.");
        }
        if(incoming.Count==0)throw new IOException("Accept validated translations first.");
        string path=Files.Under(task.Directory,"apply/"+Guid.NewGuid().ToString("N")+".json");
        TextExchange.Write(path,incoming.Select(r=>new Term{Original=r.Entry.Original,Translation=r.Translation}));
        var maintenance=new TextMaintenance();
        var preview=JsonSerializer.SerializeToElement(maintenance.Preview(project,path,new("overwrite","original",false)),Files.Json);
        int count=preview.GetProperty("updated").GetInt32();
        if(count>0)maintenance.Apply(project,preview.GetProperty("token").GetString()!);
        task.GodotBindingFingerprint=TextMaintenance.Fingerprint(project.Terms);task.Save();return count;
    }
}
