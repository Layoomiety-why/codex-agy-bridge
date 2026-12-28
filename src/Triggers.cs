using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Bridge {
    static string CodexHooks {get{return Path.Combine(Path.GetDirectoryName(Memory),"hooks.json");}}
    const string WorkerMarker="YIQIAO_EXTRACTING";
    static string Snapshot(string path) {
        CheckPath(path);
        return File.Exists(path)?File.ReadAllText(path,Utf):null;
    }
    static void ReplaceSnapshot(string path,string expected,string value) {
        if(Snapshot(path)!=expected)throw new IOException("配置正被修改，请重试");
        if(expected==value)return;
        if(value==null)File.Delete(path);else Save(path,value);
    }
    static string PrepareCodex(Options old,Options next,string before) {
        var doc=before==null?new Map():Json.Deserialize<Map>(before);
        if(doc==null)throw new IOException("Codex hooks.json 无法解析");
        var events=Child(doc,"hooks");
        if(events==null) {
            if(doc.ContainsKey("hooks"))throw new IOException("Codex hooks 格式不兼容");
            doc["hooks"]=events=new Map();
        }
        object value;
        var groups=new List<object>();
        if(events.TryGetValue("SessionStart",out value)) {
            var entries=value as System.Collections.IList;
            if(entries==null)throw new IOException("Codex SessionStart 格式不兼容");
            foreach(object entry in entries) {
                string encoded=Json.Serialize(entry);
                if(encoded==old.CodexHook)continue;
                if(encoded.IndexOf(" codex-hook",StringComparison.OrdinalIgnoreCase)>=0)
                    throw new IOException("Codex 内已有其他或被修改的忆桥 Hook，已保留");
                groups.Add(entry);
            }
        }
        next.CodexHook=null;
        if(next.Collect) {
            // Use an unquoted shell executable so both cmd and PowerShell accept a quoted bridge path.
            string shell=Path.Combine(Environment.SystemDirectory,"cmd.exe");
            if(shell.Contains(" ")||Exe.IndexOfAny("%!$".ToCharArray())>=0||Exe.Contains("\x60"))
                throw new IOException("请把忆桥放到不含命令行特殊字符的目录");
            string command=shell+" /d /v:off /c call \""+Exe+"\" codex-hook";
            var group=new {matcher="^startup$",hooks=new[]{new {type="command",command,timeout=10}}};
            next.CodexHook=Json.Serialize(group);
            groups.Add(group);
        } else if(before==null||!before.Contains(" codex-hook"))return before;
        if(groups.Count>0)events["SessionStart"]=groups;
        else events.Remove("SessionStart");
        if(events.Count==0)doc.Remove("hooks");
        if(doc.Count==0&&old.CreatedCodexHooks&&!next.Collect)return null;
        if(before==null)next.CreatedCodexHooks=true;
        return Json.Serialize(doc);
    }
    static void Install(Options old,Options next) {
        string agy=Snapshot(Hooks),codex=next.Collect?Snapshot(CodexHooks):null;
        string planned=next.Collect?PrepareCodex(old,next,codex):null;
        string written=null;
        bool changed=false,updated=false;
        try {
            Hook(old,next);
            changed=true;
            written=Snapshot(Hooks);
            if(next.Collect) {
                ReplaceSnapshot(CodexHooks,codex,planned);
                updated=true;
            }
            Save(Config,Json.Serialize(next));
        } catch {
            if(updated)ReplaceSnapshot(CodexHooks,planned,codex);
            if(changed&&written!=null)ReplaceSnapshot(Hooks,written,agy);
            throw;
        }
    }
    static void Uninstall(Options old) {
        string before=old.CodexHook==null?null:Snapshot(CodexHooks);
        string after=old.CodexHook==null?null:PrepareCodex(old,new Options(),before);
        if(old.CodexHook!=null)ReplaceSnapshot(CodexHooks,before,after);
        try {if(old.InstalledHook!=null)Hook(old,new Options());}
        catch {
            if(old.CodexHook!=null)ReplaceSnapshot(CodexHooks,after,before);
            throw;
        }
    }

    // Do not inherit the hook host's stdin/stdout handles. The host must see EOF immediately.
    [StructLayout(LayoutKind.Sequential)]
    struct Startup {
        public int cb;
        public IntPtr reserved,desktop,title;
        public int x,y,width,height,xCount,yCount,fill,flags;
        public short show,cbReserved;
        public IntPtr reserved2,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessHandles {public IntPtr process,thread; public int pid,tid;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcessW(string file,StringBuilder command,IntPtr pa,IntPtr ta,bool inherit,
        uint flags,IntPtr env,string cwd,ref Startup startup,out ProcessHandles info);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    static void Dispatch(string source) {
        var startup=new Startup{cb=Marshal.SizeOf(typeof(Startup))};
        ProcessHandles handles;
        Directory.CreateDirectory(Data);
        if(!CreateProcessW(Exe,new StringBuilder("\""+Exe+"\" background "+source),
            IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,Data,ref startup,out handles))
            throw new IOException("未能启动后台检查");
        CloseHandle(handles.thread);
        CloseHandle(handles.process);
    }
    static string SessionStart(bool codex) {
        if(Environment.GetEnvironmentVariable(WorkerMarker)=="1")return "{}";
        var opt=Load();
        if(!opt.Collect&&(codex||!opt.Inject))return "{}";
        var input=Json.Deserialize<Map>(new StreamReader(Console.OpenStandardInput(),Utf).ReadToEnd());
        if(input==null)return "{}";
        if(codex) {
            if(Val(input,"hook_event_name")!="SessionStart"||Val(input,"source")!="startup"||
                Val(input,"agent_id")!=""||Val(input,"agent_type")!="")return "{}";
        } else if(input.ContainsKey("hookEventName")&&Val(input,"hookEventName")!="SessionStart")return "{}";
        if(opt.Collect) {
            try {Dispatch(codex?"codex":"agy");}
            catch {try {Save(Status,DateTime.Now+" 后台检查启动失败");}catch{}}
        }
        return !codex&&opt.Inject?Inject():"{}";
    }
    static int Background(string source) {
        if(!Load().Collect||Environment.GetEnvironmentVariable(WorkerMarker)=="1")return 0;
        Save(Path.Combine(Data,source+".txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        return Sync();
    }
}
