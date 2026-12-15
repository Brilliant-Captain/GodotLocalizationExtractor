using GodotLocalization;
using System.Text.Json;

internal static class DropInTests
{
    public static void Run(string parent,Action<bool,string> check)
    {
        string root=Path.Combine(parent,"drop-in"),game=Path.Combine(root,"game"),assets=Path.Combine(root,"assets");
        Directory.CreateDirectory(game);
        string exe=Path.Combine(game,"Game.exe"),source=Path.Combine(game,"Game.pck"),text=Path.Combine(root,"hello.txt");
        Files.Write(exe,"not executable");Files.Write(text,"NEW GAME");Pck.Write(source,[("hello.txt",text)]);
        Files.Write(Path.Combine(assets,"runtime","loader.gd"),"extends Node\n# __MOUNT__\n");
        foreach(int major in new[]{3,4})Files.Write(Path.Combine(assets,"runtime",$"translator{major}.gd"),"extends Node\n# __MOUNT__ __TARGET_LOCALE__ __FONT_SIZE__\n");
        string exeHash=Files.Hash(exe),packHash=Files.Hash(source);
        var workbench=new Workbench(assets);
        JsonElement Args(object value)=>JsonSerializer.SerializeToElement(value,Files.Json);
        var p=(Project)workbench.Dispatch("create",Args(new{source,workspace=Path.Combine(root,"project")})).GetAwaiter().GetResult()!;
        check(p.DeploymentMode=="drop-in","new projects default to drop-in deployment");
        p.ModId="DropIn_Test";p.Terms=[new(){Original="NEW GAME",Translation="新游戏"}];
        string Build()=>JsonSerializer.SerializeToElement(ModBuilder.Build(p,assets,CancellationToken.None,_=>{}),Files.Json).GetProperty("output").GetString()!;
        string output=Build();
        var manifest=Files.Load<ModManifest>(Path.Combine(output,"localization-mod.json"));
        check(manifest.DeploymentMode=="drop-in"&&manifest.Files.Count==3,"drop-in manifest owns exactly three runtime files");
        check(!Files.Enumerate(output).Any(f=>Path.GetExtension(f)==".exe"),"drop-in builds without launcher assets or executable output");
        string config=File.ReadAllText(Path.Combine(output,"override.cfg"));
        check(config.Contains("*res://localization/DropIn_Test/loader.gd")&&!config.Contains(root)&&!config.Contains("user://"),"drop-in configuration is portable and avoids user data deployment");
        check(manifest.Files.All(f=>Files.Hash(Files.Under(output,f.Key))==f.Value),"drop-in manifest verifies all runtime file hashes");
        check(Pck.Open(Files.Under(output,"localization/DropIn_Test/translation.pck")).Entries.Any(e=>e.Path=="_gloc/DropIn_Test/translations.json"),"drop-in pack includes translations");
        var instructions=File.ReadAllText(Path.Combine(output,"README.txt"));check(instructions.Contains("中文")&&instructions.Contains("English")&&instructions.Contains("Existing configuration:")&&instructions.Contains("Remove:")&&instructions.Contains("保留原设置")&&instructions.Length<1800,"concise bilingual installation and removal instructions");
        bool Reject(Action action){try{action();return false;}catch(Exception e)when(e is IOException or InvalidDataException){return true;}}
        p.EngineMajor=3;string output3=Build();check(Pck.Open(Files.Under(output3,"localization/DropIn_Test/translation.pck")).Format==1,"Godot 3 drop-in uses compatible PCK format");p.EngineMajor=4;
        string existing=Path.Combine(game,"override.cfg");Files.Write(existing,"; preserve me\r\n[display]\r\nvalue=1\r\n");string hash=Files.Hash(existing);
        check(Reject(()=>Build())&&Files.Hash(existing)==hash,"drop-in export preserves and rejects existing override configuration");
        File.Delete(existing);Directory.CreateDirectory(existing);check(Reject(()=>Build()),"drop-in rejects a directory named override.cfg");Directory.Delete(existing);
        string occupied=Files.Under(game,"localization/DropIn_Test");Directory.CreateDirectory(occupied);
        check(Reject(()=>Build()),"drop-in rejects an existing dedicated localization folder");Directory.Delete(occupied);
        check(Reject(()=>workbench.Dispatch("configure",Args(new{deploymentMode="unsupported"})).GetAwaiter().GetResult()),"configure rejects invalid deployment mode");
        Files.Write(existing,ModBuilder.Configuration(p.ModId));Directory.CreateDirectory(occupied);
        string updated=Build();check(File.Exists(Path.Combine(updated,"override.cfg")),"same drop-in configuration allows package updates");
        p.DeploymentMode="launcher";p.Save();workbench.Dispatch("open",Args(new{path=p.ProjectFile})).GetAwaiter().GetResult();
        check(workbench.Required().DeploymentMode=="drop-in","old launcher projects migrate to drop-in on open");
        check(JsonSerializer.Deserialize<Project>("{}",Files.Json)!.DeploymentMode=="drop-in","missing deployment metadata defaults to drop-in");
        check(Files.Hash(exe)==exeHash&&Files.Hash(source)==packHash,"both deployment builds preserve original executable and PCK");
    }
}
