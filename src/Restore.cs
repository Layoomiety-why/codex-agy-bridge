using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

partial class Bridge {
    static void CheckPath(string path) {
        for(string p=path;!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)) {
            if((Directory.Exists(p)||File.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("发现重定向路径，未清理 "+p);
        }
    }
    static void DropEmpty(string path) {
        if(Directory.Exists(path)&&!Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path);
    }
    static int Restore() {
        var old=Load();
        old.Inject=old.Collect=old.History=false;
        if(old.Periods.Count>0&&old.Periods.Last().End==long.MaxValue)
            old.Periods.Last().End=DateTimeOffset.UtcNow.UtcTicks;
        CheckPath(Config);
        Save(Config,Json.Serialize(old));
        string resources=Path.Combine(Ext,"resources"),instructions=Path.Combine(Ext,"instructions.md");
        string progress=Path.Combine(Data,"progress");
        CheckPath(resources);
        CheckPath(progress);
        CheckPath(Hooks);
        var owned=new List<string>();
        const string session=@"antigravity(?:-cli)?-[a-fA-F0-9]{8}(?:-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12}";
        if(Directory.Exists(progress)) {
            foreach(string p in Directory.GetFiles(progress)) {
                if(!Regex.IsMatch(Path.GetFileName(p),"^"+session+@"\.json$"))continue;
                CheckPath(p);
                var state=Read<Dictionary<string,string>>(p);
                if(state.ContainsKey("_signature")&&state.All(x=>x.Key=="_signature"||x.Key=="_tokens"&&Regex.IsMatch(x.Value,@"^(-1|[0-9]+)$")||x.Key=="_sent"&&x.Value=="1"||
                    (x.Key=="_project"||Regex.IsMatch(x.Key,"^[0-9]+$"))&&Regex.IsMatch(x.Value,"^[A-F0-9]{64}$")))owned.Add(p);
                else throw new IOException("进度文件已更改，已保留 "+p);
            }
        }
        bool ours=OwnedInstructions(instructions);
        if(!ours&&Directory.Exists(Ext)&&Directory.GetFileSystemEntries(Ext).Length>0&&owned.Count>0)
            throw new IOException("扩展归属无法确认，已保留扩展和进度");
        if(ours) {
            CheckPath(instructions);
            if(Directory.Exists(resources))foreach(string p in Directory.GetFiles(resources)) {
                var match=Regex.Match(Path.GetFileName(p),@"^\d{4}-\d\d-\d\dT\d\d-\d\d-\d\d-"+session+@"-([A-F0-9]{24})\.md$");
                if(!match.Success)continue;
                CheckPath(p);
                if(!Hash(File.ReadAllText(p,Utf)).StartsWith(match.Groups[1].Value))
                    throw new IOException("资料已被修改，已保留 "+p);
                owned.Add(p);
            }
        }
        RemoveLegacyTimer(old);
        Uninstall(old);
        foreach(string p in owned)File.Delete(p);
        if(ours) {
            DropEmpty(resources);
            if(Directory.GetFileSystemEntries(Ext).Length==1) {
                File.Delete(instructions);
                DropEmpty(Ext);
            }
        }
        DropEmpty(progress);
        foreach(string p in new[]{Status,Total,HistoryStatus,Stats,Path.Combine(Data,"agy.txt"),Path.Combine(Data,"codex.txt"),Path.Combine(Data,"hook.txt"),Path.Combine(Data,"original-hooks.json"),Config})
            File.Delete(p);
        DropEmpty(Data);
        return 0;
    }
}
