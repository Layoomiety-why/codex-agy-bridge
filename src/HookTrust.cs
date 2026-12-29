using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Bridge {
    static string TrustConfig {get{return Path.Combine(Path.GetDirectoryName(Memory),"config.toml");}}
    static string HookCommand() {
        string shell=Path.Combine(Environment.SystemDirectory,"cmd.exe");
        if(shell.Contains(" ")||Exe.IndexOfAny("%!$".ToCharArray())>=0||Exe.Contains("\x60"))
            throw new IOException("请把忆桥放到不含命令行特殊字符的目录");
        return shell+" /d /v:off /c call \""+Exe+"\" codex-hook";
    }
    static Map InspectHook(string expected) {
        if(Snapshot(CodexHooks)!=expected)throw new IOException("Codex 启动配置有变化，请重试");
        Map response;
        using(var worker=new Worker())response=worker.ListHooks();
        var rows=response["data"] as IList;
        if(rows==null||rows.Count!=1)throw new IOException("无法确认 Codex 启动配置");
        var row=(Map)rows[0];
        if(((IList)row["errors"]).Count!=0)throw new IOException("Codex Hook 配置存在错误");
        var hooks=((IList)row["hooks"]).Cast<Map>().Where(h=>Val(h,"command")==HookCommand()&&
            Val(h,"source")=="user"&&Val(h,"eventName")=="sessionStart"&&Val(h,"matcher")=="^startup$"&&
            Val(h,"handlerType")=="command"&&Val(h,"timeoutSec")=="10"&&Flag(h,"async",false)&&
            Flag(h,"isManaged",false)&&String.Equals(Val(h,"sourcePath"),CodexHooks,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(hooks.Length!=1||!Flag(hooks[0],"enabled",true))throw new IOException("未找到唯一启用的忆桥启动命令，请检查 Codex Hook 设置");
        var hook=hooks[0];
        var groups=(IList)Child(Json.Deserialize<Map>(expected),"hooks")["SessionStart"];
        int index=Enumerable.Range(0,groups.Count).Single(i=>{
            var handlers=((Map)groups[i])["hooks"] as IList;
            return handlers!=null&&handlers.Count==1&&Val((Map)handlers[0],"command")==HookCommand();
        });
        string key=CodexHooks+":session_start:"+index+":0";
        if(!String.Equals(Val(hook,"key"),key,StringComparison.OrdinalIgnoreCase)||
            !Regex.IsMatch(Val(hook,"currentHash"),@"\Asha256:[0-9a-f]{64}\z")||Snapshot(CodexHooks)!=expected)
            throw new IOException("无法核对忆桥 Hook 标识或哈希");
        return hook;
    }
    // Preserve unrelated TOML, including comments. Only remove the exact block we added.
    static string TrustBlock(string key,string hash) {
        if(!Regex.IsMatch(key,@"\A"+Regex.Escape(CodexHooks)+@":session_start:\d+:0\z",RegexOptions.IgnoreCase)||
            !Regex.IsMatch(hash,@"\Asha256:[0-9a-f]{64}\z"))throw new IOException("信任记录不匹配");
        return "\n# Yiqiao SessionStart\n[hooks.state."+Json.Serialize(key)+"]\ntrusted_hash = \""+hash+"\"\n";
    }
    static void RemoveTrust(Options old) {
        if(String.IsNullOrEmpty(old.TrustKey))return;
        string before=Snapshot(TrustConfig);
        if(before==null)return;
        string block=TrustBlock(old.TrustKey,old.TrustHash);
        int index=before.IndexOf(block,StringComparison.Ordinal);
        if(index<0)return; // user edited or already removed
        string tail=before.Substring(index+block.Length).TrimStart();
        if(tail.Length>0&&!tail.StartsWith("["))throw new IOException("忆桥信任配置后有新增内容，已保留");
        string after=before.Remove(index,block.Length);
        ReplaceSnapshot(TrustConfig,before,after==""&&old.CreatedTrustConfig?null:after);
    }
    static void EnableTrust(Options next,string planned) {
        var hook=InspectHook(planned);
        if(Val(hook,"trustStatus")=="trusted")return;
        if(Val(hook,"trustStatus")!="untrusted"||!String.IsNullOrEmpty(next.TrustKey))
            throw new IOException("原有信任已改变，请在 Codex 中核对忆桥 Hook");
        string key=Val(hook,"key"),hash=Val(hook,"currentHash");
        string before=Snapshot(TrustConfig);
        if(before!=null&&(before.Contains(Json.Serialize(key))||before.Contains("'"+key+"'")))
            throw new IOException("该位置已有 Codex Hook 设置，已保留，请检查原有配置");
        string after=before+TrustBlock(key,hash);
        ReplaceSnapshot(TrustConfig,before,after);
        try {
            var verified=InspectHook(planned);
            if(Val(verified,"trustStatus")!="trusted"||Val(verified,"currentHash")!=hash||Val(verified,"key")!=key)
                throw new IOException("Codex 未确认忆桥的信任状态");
            next.TrustKey=key;
            next.TrustHash=hash;
            next.CreatedTrustConfig=before==null;
        } catch {
            ReplaceSnapshot(TrustConfig,after,before);
            throw;
        }
    }
}
