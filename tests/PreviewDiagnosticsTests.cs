using GodotLocalization;
internal static class PreviewDiagnosticsTests
{
    public static void Run(Action<bool,string> check)
    {
        check(ImageWorkspace.EstimateGpuBytes(1200,1200,10,5)==7679680,"settings grid RGBA8 mip chain memory estimate");
        check(ImageWorkspace.EstimateGpuBytes(7,5,2,22)==96,"BC7 estimate rounds every mip to compression blocks");
        check(ImageWorkspace.EstimateGpuBytes(7,5,2,5)==168,"RGBA8 estimate includes small mips");
        check(ImageWorkspace.EstimateGpuBytes(1024,1024,0,22)==1048576&&ImageWorkspace.EstimateGpuBytes(1024,1024,0,5)==4194304,"BC7 to RGBA8 base level is four times the pixel storage");
        check(ImageWorkspace.EstimateGpuBytes(int.MaxValue,1,0,5)==null&&ImageWorkspace.EstimateGpuBytes(64,64,0,-1)==null,"unsupported memory estimates are unknown rather than guessed");
        string log="Decompiled scripts: 290\nScripts not decompiled: 0\nFailed conversions: 3\n* No existing resources found for this import\n* No existing resources found for this import\n* Errors during dependency resolution:\nERROR: res://tools/testing/test.tscn:1 - Parse Error: Expected '['.\nERROR: res://tools/testing/test.tscn:1 - Parse Error: Expected '['.\n";
        var r=RecoveryDiagnostics.Analyze(log,0,path=>path=="res://tools/testing/test.tscn");
        check(r.ScriptsRecovered==290&&r.ScriptsFailed==0,"recovery script coverage parsed independently from imports");
        check(r.FailedConversions==3&&r.MissingImports==2&&r.MissingDependencies==1,"missing imports and dependencies classified separately");
        check(r.ParseFiles.Count==1&&r.MergeConflictFiles.Count==1,"duplicate parser messages map to one conflicted source");
        check(r.Warnings.Count==1&&r.Notes.Any(n=>n.Contains("不是失败词条数")),"recovery warning distinguishes source issue from text failure counts");
        check(RecoveryDiagnostics.HasMergeMarkers("<<<<<<< Updated upstream\nx\n=======\ny\n>>>>>>> Stashed changes"),"merge conflict marker identified");
        check(!RecoveryDiagnostics.HasMergeMarkers("text = \"<<<<<<< marker\"\n"),"quoted marker is not mistaken for a merge conflict");
        check(RecoveryDiagnostics.Analyze("ERROR: unexpected tool problem",1).Warnings.Count>0,"unclassified recovery failures remain visible");
    }
}
