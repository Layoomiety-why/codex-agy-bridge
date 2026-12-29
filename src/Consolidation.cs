using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Bridge {
    static string Helper {get{return Path.Combine(Data,"helper.json");}}
    static long Seconds(DateTime utc) {return new DateTimeOffset(utc).ToUnixTimeSeconds();}
    class Job {
        public long Start,Finish,Retry,Lease;
        public string State="";
        public bool Success;
        public string Gate(long published) {
            long now=Seconds(NowUtc());
            if(State=="running"&&(Lease==0||Lease>now))return "原生整合进行中，稍后复查";
            if(Success&&Start>published&&Start<=Finish)return "素材提交后原生整合已完成";
            if(Success&&Finish+21600>now)
                return "待整合，冷却至 "+DateTimeOffset.FromUnixTimeSeconds(Finish+21600).LocalDateTime.ToString("MM-dd HH:mm:ss")+"，下次检查再判断";
            if(Retry>now)return "待整合，等待 Codex 允许重试";
            return null;
        }
    }
    // Read the v1 singleton only. A new stage-one enqueue can change done to pending.
    static Job ReadJob() {
        string path=Path.Combine(Path.GetDirectoryName(Memory),"memories_1.sqlite");
        var unavailable=new Pause("无法确认原生整合状态，暂不唤起");
        CheckPath(path);
        if(!File.Exists(path))throw unavailable;
        IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
        try {
            const string sql="SELECT job_key,status,coalesce(started_at,0),coalesce(finished_at,0),"+
                "coalesce(retry_at,0),coalesce(lease_until,0),last_error IS NULL FROM jobs WHERE kind='memory_consolidate_global'";
            if(sqlite3_open_v2(Utf.GetBytes(path+"\0"),out db,1,IntPtr.Zero)!=0||
               sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero)!=0)throw unavailable;
            int rc=sqlite3_step(stmt);
            if(rc==101)return new Job();
            if(rc!=100)throw unavailable;
            Func<int,string> col=i=>Marshal.PtrToStringUni(sqlite3_column_text16(stmt,i));
            if(col(0)!="global")throw unavailable;
            var j=new Job{State=col(1),Start=long.Parse(col(2)),Finish=long.Parse(col(3)),
                Retry=long.Parse(col(4)),Lease=long.Parse(col(5))};
            j.Success=j.Finish>0&&col(6)=="1";
            if(sqlite3_step(stmt)!=101||!new[]{"done","pending","running","error","failed"}.Contains(j.State)||
                (j.State=="done"&&!j.Success))throw unavailable;
            return j;
        } finally {
            if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);
            if(db!=IntPtr.Zero)sqlite3_close(db);
        }
    }
    static string Consolidate(string paused) {
        try {
            if(File.Exists(Helper)) {
                using(var client=new Worker(true))client.Recover();
            }
            string dir=Path.Combine(Ext,"resources");
            // The resources are durable across restarts, including upgrades from v0.4.
            CheckPath(dir);
            var latest=Directory.Exists(dir)?Directory.EnumerateFiles(dir,"*.md")
                .Where(p=>Regex.IsMatch(Path.GetFileName(p),@"^\d{4}-\d\d-\d\dT\d\d-\d\d-\d\d-antigravity(?:-cli)?-[a-fA-F0-9-]{36}-[A-F0-9]{24}\.md$"))
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault():null;
            if(latest==null)return "暂无待整合素材";
            long published=Seconds(File.GetLastWriteTimeUtc(latest));
            string gate=ReadJob().Gate(published);
            if(gate!=null)return gate;
            if(paused!="")return "待整合，采集已暂停";
            VerifyResource(latest);
            using(var client=new Worker(true))return client.Wake(published);
        } catch(Pause e){return e.Message;}
        catch(Exception e){return "整合检查未完成，下次重试 · "+e.GetType().Name;}
    }
    partial class Worker {
        static string Prompt(string nonce) {
            return "Yiqiao memory check "+nonce+". Reply only OK. Do not use tools or modify files.";
        }
        void NativeConfig() {
            var cfg=OfficialConfig();
            var mem=Child(cfg,"memories");
            string root=Val(cfg,"sqlite_home");
            if((root!=""&&!String.Equals(Normalize(root),Normalize(Path.GetDirectoryName(Memory)),StringComparison.OrdinalIgnoreCase))||
               !Flag(Child(cfg,"features"),"memories",true)||mem==null||Flag(mem,"generate_memories",false)||
               !new[]{"","v1"}.Contains(Val(mem,"version"))||Val(mem,"max_rollouts_per_startup")!="0")
                throw new Pause("未确认 Codex v1 记忆配置，暂不唤起");
        }
        public void Recover() {
            NativeConfig();
            CheckPath(Helper);
            var record=Read<Map>(Helper);
            string id=Val(record,"id"),nonce=Val(record,"nonce");
            Guid parsed;
            if(!Guid.TryParseExact(id,"D",out parsed)||!Guid.TryParseExact(nonce,"N",out parsed))
                throw new Pause("辅助对话标记异常，已保留");
            DeleteHelper(id,nonce);
        }
        void DeleteHelper(string id,string nonce) {
            var thread=Child(Call("thread/read",new {threadId=id,includeTurns=true}),"thread");
            var turns=thread["turns"] as IList;
            var turn=turns!=null&&turns.Count==1?turns[0] as Map:null;
            var items=turn==null?null:turn["items"] as IList;
            var user=items==null?null:items.Cast<Map>().SingleOrDefault(x=>Val(x,"type")=="userMessage");
            var content=user==null?null:user["content"] as IList;
            if(Val(thread,"id")!=id||content==null||content.Count!=1||Val((Map)content[0],"text")!=Prompt(nonce))
                throw new Pause("无法确认辅助对话归属，已保留");
            Call("thread/delete",new {threadId=id});
            File.Delete(Helper);
        }
        public string Wake(long published) {
            NativeConfig();
            CheckAccount();
            string gate=ReadJob().Gate(published);
            if(gate!=null)return gate;
            long began=Seconds(NowUtc());
            var start=Call("thread/start",new {cwd=Data,ephemeral=false,model=ExtractionModel,
                modelProvider="openai",allowProviderModelFallback=false,approvalPolicy="never",
                sandbox="workspace-write",config=new {model_reasoning_effort=ExtractionEffort}});
            var thread=Child(start,"thread");
            string id=Val(thread,"id"),nonce=Guid.NewGuid().ToString("N");
            Guid parsed;
            if(!Guid.TryParseExact(id,"D",out parsed)||Val(start,"model")!=ExtractionModel||
                Val(start,"modelProvider")!="openai"||!Flag(thread,"ephemeral",false))
                throw new Pause("未确认辅助对话配置");
            gate=ReadJob().Gate(published);
            if(gate!=null)return gate;
            Save(Helper,Json.Serialize(new {id,nonce}));
            Call("turn/start",new {threadId=id,effort=ExtractionEffort,input=new[]{new {type="text",text=Prompt(nonce)}}});
            for(;;) {
                var msg=Next();
                var p=Child(msg,"params");
                if(Val(msg,"method")=="turn/completed"&&p!=null&&Val(p,"threadId")==id)break;
            }
            // Keep the server alive until the independent memory worker finishes.
            string result="未确认整合完成，下次复查";
            var waiting=System.Diagnostics.Stopwatch.StartNew();
            while(clock.Elapsed.TotalSeconds<900) {
                Job job;
                try {job=ReadJob();}
                catch(Pause) {
                    if(waiting.Elapsed.TotalSeconds>60)break;
                    Thread.Sleep(1500);
                    continue;
                }
                if(job.Success&&job.Start>=began&&job.State!="running") {
                    result="原生整合已完成，是否收录由 Codex 决定";
                    break;
                }
                if(job.State!="running"&&waiting.Elapsed.TotalSeconds>=60)break;
                Thread.Sleep(1500);
            }
            DeleteHelper(id,nonce);
            return result;
        }
    }
}
