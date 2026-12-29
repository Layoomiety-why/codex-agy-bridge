using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

partial class Bridge {
    static string Note(string file,string fallback) {
        return File.Exists(file)?File.ReadAllText(file,Utf):fallback;
    }
    static string Updated(string name) {
        string file=Path.Combine(Memory,name);
        return File.Exists(file)?File.GetLastWriteTime(file).ToString("yyyy-MM-dd HH:mm"):"未检测到";
    }
    static Window CreateWindow() {
        Window window;
        using(var xml=typeof(Bridge).Assembly.GetManifestResourceStream("Window.xaml"))
            window=(Window)XamlReader.Load(xml);
        Func<string,Button> button=name=>(Button)window.FindName(name);
        Func<string,TextBlock> label=name=>(TextBlock)window.FindName(name);
        Func<string,CheckBox> toggle=name=>(CheckBox)window.FindName(name);
        bool busy=false;
        Action reload=()=>{

                var opt=Load();
                toggle("Inject").IsChecked=opt.Inject;
                toggle("Collect").IsChecked=opt.Collect;
                toggle("History").IsChecked=opt.History;
                toggle("History").IsEnabled=button("Now").IsEnabled=opt.Collect;
                label("Output").Text="上次注入输出    "+Note(Path.Combine(Data,"hook.txt"),"暂无")+"    ·    无法确认模型是否读取";
                label("Progress").Visibility=opt.History?Visibility.Visible:Visibility.Collapsed;
                label("Progress").Text=(opt.Collect?"历史导入    ":"历史导入已暂停    ")+Note(HistoryStatus,"等待检查");
                string codex=Note(Path.Combine(Data,"codex.txt"),"暂无");
                label("Trust").Visibility=!opt.Collect?Visibility.Visible:Visibility.Collapsed;
                label("Triggers").Text=opt.Collect?"最近触发     Codex   "+codex+"         Antigravity   "+Note(Path.Combine(Data,"agy.txt"),"暂无"):
                    "采集已关闭，两端新对话均不会触发检查。";
                try {CliPath();label("Cli").Text="已检测到 Codex CLI";}
                catch {label("Cli").Text="未找到 Codex CLI";}
                var stats=Read<System.Collections.Generic.Dictionary<string,object>>(Stats);
                Func<string,string> stat=k=>stats.ContainsKey(k)?Val(stats,k):"—";
                label("Last").Text="上次检查    "+stat("time");
                label("Waiting").Text=stat("waiting");
                label("Pending").Text=stat("pending");
                label("Sent").Text=stat("sent");
                label("Total").Text=Note(Total,"—");
                label("Report").Text=stats.Count==0?Note(Status,"尚无检查记录"):
                    (Val(stats,"note")==""?"":"暂停 · "+Val(stats,"note")+"    ")+
                    "Token  "+stat("tokens")+(Flag(stats,"unknown",true)?"（部分未知）":"")+
                    "     未提取内容 "+stat("empty")+"     截断 "+stat("clipped")+"     敏感跳过 "+stat("blocked")+
                    "     缺少日志 "+stat("missing")+"     失败 "+stat("errors");
                label("Report").ToolTip=Note(Status,"");
                label("Consolidation").Text="上次整合检查    "+stat("consolidation");
                label("Updates").Text="摘要更新    "+Updated("memory_summary.md")+"      索引更新    "+Updated("MEMORY.md")+"      是否收录由 Codex 决定。";
        };
        window.Closing+=(sender,e)=>{if(busy)e.Cancel=true;};
        Action<Func<int>> run=async operation=>{
            busy=true;window.IsEnabled=false;label("Notice").Text="处理中…";
            try {
                int code=await Task.Run(()=>Locked(operation));
                reload();
                label("Notice").Text=code==0?"":"本轮未全部完成，请查看检查结果。";
            } catch(Exception e){
                try{reload();}catch{}
                label("Notice").Text="操作失败 · "+e.Message;
            } finally {window.IsEnabled=true;busy=false;}
        };
        foreach(var name in new[]{"Inject","Collect","History"}) {
            var control=toggle(name);
            control.Click+=(s,e)=>{
                string field=control.Name.ToLowerInvariant();
                int value=control.IsChecked==true?1:0;
                run(()=>Change(field,value));
                if(field=="collect"&&value==1&&busy)label("Notice").Text="正在核对并信任忆桥启动命令…";
            };
        }
        button("Refresh").Click+=(s,e)=>run(()=>0);
        button("Now").Click+=(s,e)=>run(Sync);
        button("Remove").Click+=(s,e)=>{
            if(MessageBox.Show(window,"关闭两个方向并移除忆桥的双端 Hook、扩展资料、设置和进度。再次导入可能重复提交。\n\n保留程序、其他配置、两端原始对话和已经整合的记忆。此操作无法撤回。","恢复原始配置",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)==MessageBoxResult.OK)
                run(Restore);
        };
        reload();
        return window;
    }
}
