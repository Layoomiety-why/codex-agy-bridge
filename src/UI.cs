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
        var schedule=(ComboBox)window.FindName("Schedule");
        schedule.ItemsSource=Intervals.Select(n=>n+" 分钟").ToArray();
        bool loading=false,busy=false;
        Action reload=()=>{
            loading=true;
            try {
                var opt=Load();
                toggle("Inject").IsChecked=opt.Inject;
                toggle("Collect").IsChecked=opt.Collect;
                toggle("History").IsChecked=opt.History;
                schedule.SelectedIndex=Array.IndexOf(Intervals,opt.Minutes);
                schedule.IsEnabled=toggle("History").IsEnabled=button("Now").IsEnabled=opt.Collect;
                label("Output").Text="上次 Hook 输出   "+Note(Path.Combine(Data,"hook.txt"),"暂无")+"   ·   无法确认模型是否读取";
                label("Progress").Text="历史导入   "+(!opt.History?"关闭":opt.Collect?"开启":"已暂停")+"    "+Note(HistoryStatus,"");
                label("Report").Text="上次同步   "+Note(Status,"暂无");
                label("Total").Text="累计提交   "+(File.Exists(Total)?Note(Total,"")+" 个会话":"暂无统计");
                label("Updates").Text="摘要更新   "+Updated("memory_summary.md")+"       索引更新   "+Updated("MEMORY.md");
            } finally {loading=false;}
        };
        window.Closing+=(sender,e)=>{if(busy)e.Cancel=true;};
        Action<Func<int>> run=async operation=>{
            busy=true;window.IsEnabled=false;label("Notice").Text="处理中…";
            try {
                int code=await Task.Run(()=>Locked(operation));
                reload();
                label("Notice").Text=code==0?"":"部分会话失败，下次同步将重试。";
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
            };
        }
        schedule.SelectionChanged+=(s,e)=>{
            if(loading||schedule.SelectedIndex<0)return;
            int minutes=Intervals[schedule.SelectedIndex];
            run(()=>Change("minutes",minutes));
        };
        button("Refresh").Click+=(s,e)=>run(()=>0);
        button("Now").Click+=(s,e)=>run(Sync);
        button("Remove").Click+=(s,e)=>{
            if(MessageBox.Show(window,"关闭两个方向并移除忆桥的 Hook、计划任务、扩展资料、设置和进度。再次导入可能重复提交。\n\n保留程序、其他配置、两端原始对话和已经整合的记忆。此操作无法撤回。","恢复原始配置",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)==MessageBoxResult.OK)
                run(Restore);
        };
        reload();
        return window;
    }
}
