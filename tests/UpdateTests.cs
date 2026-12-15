using GodotLocalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

static class UpdateTests
{
    sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> respond):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){token.ThrowIfCancellationRequested();return Task.FromResult(respond(request));}
    }
    public static void Run(string root,Action<bool,string> check)
    {
        string version="0.4.0",name="GodotLocalizationExtractor.exe",repo=ApplicationUpdates.Repository;
        byte[] payload=Encoding.UTF8.GetBytes("Synthetic executable download");
        string hash=Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        string Json(string page,bool prerelease=false)=>JsonSerializer.Serialize(new{draft=false,prerelease,tag_name="v"+version,html_url=page,body="Notes",assets=new[]{new{name,browser_download_url=repo+"/releases/download/v"+version+"/"+name,size=payload.Length,digest="sha256:"+hash},new{name="GodotLocalizationExtractor-"+version+".sha256",browser_download_url=repo+"/releases/download/v"+version+"/GodotLocalizationExtractor-"+version+".sha256",size=100,digest=""}}});
        string json=Json(repo+"/releases/tag/v"+version);
        var release=ApplicationUpdates.ParseRelease(json,"0.3.0")!;
        check(release.Version==version&&release.FileName==name,"update accepts stable single executable release");
        check(ApplicationUpdates.ParseRelease(json,version)==null,"update ignores current version");
        check(ApplicationUpdates.ParseRelease(json,"0.5.0")==null,"update never downgrades");
        check(ApplicationUpdates.ParseRelease(Json(repo+"/releases/tag/v"+version,true),"0.3.0")==null,"update ignores prereleases");
        bool failed=false;try{ApplicationUpdates.ParseRelease(Json("https://example.com/release"),"0.3.0");}catch(IOException){failed=true;}check(failed,"update rejects release pages outside repository");
        check(ApplicationUpdates.ExpectedHash(hash+"  "+name+"\n",name)==hash,"checksum resolves exact asset name");
        failed=false;try{ApplicationUpdates.ExpectedHash(hash+"  "+name+"\n"+hash+"  "+name+"\n",name);}catch(IOException){failed=true;}check(failed,"duplicate checksum entries are rejected");
        string folder=Path.Combine(root,"updates");Directory.CreateDirectory(folder);string destination=Path.Combine(folder,name);
        bool corrupt=false;
        using var client=new HttpClient(new Handler(request=>new HttpResponseMessage(HttpStatusCode.OK){Content=request.RequestUri!.AbsolutePath.EndsWith(".sha256")?new StringContent(hash+"  "+name+"\n"):new ByteArrayContent(corrupt?new byte[payload.Length]:payload)}));
        using var updates=new ApplicationUpdates(Path.Combine(folder,"settings.json"),client);
        updates.Skip(version);check(updates.IsSkipped(version)&&!updates.IsSkipped("0.5.0"),"skipping a version preserves future update notifications");
        updates.Download(release,destination,null,default).GetAwaiter().GetResult();check(File.ReadAllBytes(destination).SequenceEqual(payload),"update download verifies and saves bytes");
        corrupt=true;failed=false;try{updates.Download(release,destination,null,default).GetAwaiter().GetResult();}catch(IOException){failed=true;}
        check(failed&&File.ReadAllBytes(destination).SequenceEqual(payload),"checksum failure preserves previous destination");
        check(!Directory.EnumerateFiles(folder,"*.download").Any(),"failed download removes partial file");
        using var cancel=new CancellationTokenSource();cancel.Cancel();failed=false;try{updates.Download(release,destination,null,cancel.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){failed=true;}
        check(failed&&File.ReadAllBytes(destination).SequenceEqual(payload),"cancelled update preserves destination");
    }
}
