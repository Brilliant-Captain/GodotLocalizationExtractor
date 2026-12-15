using System.Diagnostics;
using System.Text.RegularExpressions;

namespace GodotLocalization;

public static class SteamSupport
{
    public static bool Valid(string id)=>id.Length>0&&id.All(char.IsAsciiDigit)&&uint.TryParse(id,out uint number)&&number>0;
    public static string Detect(string path)
    {
        if(string.IsNullOrWhiteSpace(path))return "";
        string directory=Directory.Exists(path)?Path.GetFullPath(path):Path.GetDirectoryName(Path.GetFullPath(path))!;
        string sidecar=Path.Combine(directory,"steam_appid.txt");
        if(File.Exists(sidecar)&&new FileInfo(sidecar).Length<128){string id=File.ReadAllText(sidecar).Trim();if(Valid(id))return id;}
        var game=new DirectoryInfo(directory);
        for(int i=0;i<8&&game.Parent!=null&&!game.Parent.Name.Equals("common",StringComparison.OrdinalIgnoreCase);i++)game=game.Parent;
        if(game.Parent?.Name.Equals("common",StringComparison.OrdinalIgnoreCase)!=true||game.Parent.Parent==null)return "";
        foreach(string file in Directory.EnumerateFiles(game.Parent.Parent.FullName,"appmanifest_*.acf",SearchOption.TopDirectoryOnly))
        {
            if(new FileInfo(file).Length>1024*1024)continue;
            string content=File.ReadAllText(file);
            string folder=Regex.Match(content,"\"installdir\"\\s+\"([^\"]+)\"").Groups[1].Value;
            if(!folder.Equals(game.Name,StringComparison.OrdinalIgnoreCase))continue;
            string id=Regex.Match(content,"\"appid\"\\s+\"([0-9]+)\"").Groups[1].Value;
            if(Valid(id))return id;
        }
        return "";
    }
    public static ProcessStartInfo StartInfo(string executable,string appId,IEnumerable<string>? arguments=null)
    {
        var start=new ProcessStartInfo(executable){WorkingDirectory=Path.GetDirectoryName(executable)!,UseShellExecute=false};
        if(appId.Length>0)
        {
            if(!Valid(appId))throw new InvalidDataException("Steam App ID 无效。");
            start.Environment["SteamAppId"]=appId;start.Environment["SteamGameId"]=appId;
        }
        foreach(string argument in arguments??[])start.ArgumentList.Add(argument);
        return start;
    }
}
