using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class Bridge {
    static Window CreateWindow() {
        Window window;
        using(var xml=typeof(Bridge).Assembly.GetManifestResourceStream("Window.xaml"))
            window=(Window)XamlReader.Load(xml);
        Func<string,Button> button=name=>(Button)window.FindName(name);
        Func<string,TextBlock> label=name=>(TextBlock)window.FindName(name);
        var rows=(StackPanel)window.FindName("Rows");
        var timer=(CheckBox)window.FindName("Schedule");
        var reverse=(CheckBox)window.FindName("Reverse");
        var history=(CheckBox)window.FindName("History");
        var projects=new Dictionary<string,CheckBox>(StringComparer.OrdinalIgnoreCase);
        var sessions=new List<Session>();
        var saved=Read<Options>(Config);
        Func<string[]> selected=()=>projects.Where(kv=>kv.Value.IsChecked==true).Select(kv=>kv.Key).ToArray();
        Action count=()=>{
            var paths=selected();
            int n=sessions.Count(s=>paths.Contains(s.Project,StringComparer.OrdinalIgnoreCase));
            label("Count").Text=String.Format("已选 {0} 个项目   ·   对应 {1} 个已有会话   ·   自动排除多目录与无目录会话",paths.Length,n);
            bool submit=paths.Length>0;
            timer.IsEnabled=history.IsEnabled=submit;
            if(!submit){timer.IsChecked=false;history.IsChecked=false;}
            button("Apply").Content=submit?"保存并同步":"保存设置";
            button("Apply").IsEnabled=submit||reverse.IsChecked==true;
        };
        reverse.Click+=(sender,e)=>count();
        Action reload=()=>{
            saved=Read<Options>(Config);
            string error=null;
            try{sessions=Discover();}
            catch(Exception e){sessions=new List<Session>();error=e.Message;}
            timer.IsChecked=saved.Timer;reverse.IsChecked=saved.Inject&&saved.GlobalInjection;history.IsChecked=false;
            string file=Path.Combine(Memory,"memory_summary.md");
            label("Summary").Text=File.Exists(file)?"Codex 摘要更新于 "+File.GetLastWriteTime(file).ToString("yyyy-MM-dd HH:mm")+"     ·     后台整合由 Codex 调度":"暂无 Codex 摘要，请检查记忆开关";
            label("Badge").Text=saved.Enabled?(saved.GlobalInjection?"全局注入已开启":"已启用"):(saved.Projects.Length==0&&!saved.Inject?"未接入":"已暂停");
            button("Now").IsEnabled=saved.Enabled&&saved.Projects.Length>0;
            button("Pause").IsEnabled=button("Remove").IsEnabled=saved.Inject||saved.Projects.Length!=0;
            button("Pause").Content=saved.Enabled?"暂停":"恢复";
            label("Report").Text=File.Exists(Status)?File.ReadAllText(Status):"尚未同步。保存后会将所选项目的消息提交给本机 Codex 记忆扩展。";
            if(saved.Inject&&saved.Projects.Length==0)label("Report").Text=saved.Enabled?"全局摘要和检索规则将在新对话启动时注入。未向 Codex 提交对话。":"已暂停注入。";
            if(error!=null)label("Report").Text="项目列表读取失败，仍可单独开启注入。"+error;
            var hookStatus=Path.Combine(Data,"hook.txt");
            if(saved.Inject&&File.Exists(hookStatus))label("Summary").Text+="     ·     上次输出摘要 "+File.ReadAllText(hookStatus);
            rows.Children.Clear();projects.Clear();
            foreach(string path in sessions.Select(s=>s.Project).Concat(saved.Projects).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p=>p)) {
                int desk=sessions.Count(s=>String.Equals(path,s.Project,StringComparison.OrdinalIgnoreCase)&&s.Platform=="antigravity");
                int cli=sessions.Count(s=>String.Equals(path,s.Project,StringComparison.OrdinalIgnoreCase)&&s.Platform=="antigravity-cli");
                var row=new DockPanel {Margin=new Thickness(2,6,8,6)};
                var info=new TextBlock {Text="桌面 "+desk+"    CLI "+cli,Foreground=Brushes.SlateGray,FontSize=12,VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(info,Dock.Right);row.Children.Add(info);
                var check=new CheckBox {IsChecked=saved.Projects.Contains(path,StringComparer.OrdinalIgnoreCase),ToolTip=path,
                    Content=new TextBlock{Text=path,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(6,0,4,0)}};
                projects.Add(path,check);
                check.Click+=(sender,e)=>count();
                row.Children.Add(check);rows.Children.Add(row);
            }
            if(projects.Count==0)rows.Children.Add(new TextBlock{Text="未发现会话。请先在 Antigravity 里打开本地项目并发起对话。"});
            count();
        };
        bool busy=false;
        window.Closing+=(sender,e)=>{if(busy)e.Cancel=true;};
        Action<Func<int>> run=async operation=>{
            busy=true;window.IsEnabled=false;label("Report").Text="正在处理，请稍候…";
            try {await Task.Run(()=>Locked(operation));reload();}
            catch(Exception e){label("Report").Text="操作失败 · "+e.Message;}
            finally{window.IsEnabled=true;busy=false;}
        };
        button("Refresh").Click+=(s,e)=>run(()=>0);
        button("Apply").Click+=(s,e)=>{
            var opt=new Options{Enabled=true,Projects=selected(),Timer=timer.IsChecked==true,Inject=reverse.IsChecked==true};
            bool past=history.IsChecked==true;
            string confirm=label("Count").Text+"\n\n"+(past?"包括全部已有消息。":"新选项目从现在开始，已选项目继续上次进度。")+
              "\n用户消息和回复交给 Codex，可能进入全局记忆。敏感内容过滤可能漏检，解除接入不会撤回已提交的内容。"+
              (opt.Inject?"\n向所有 Antigravity 新对话注入全局摘要和检索规则，包括普通对话。":"\n不向 Antigravity 注入摘要。")+
              (opt.Timer?"\n注册每 30 分钟执行的 Windows 计划任务。":"\n仅手动同步。");
            if(opt.Projects.Length==0)confirm="所有 Antigravity 新对话都会收到 Codex 全局摘要与检索规则，可能包含个人偏好和其他项目信息。不会提交 Antigravity 对话。";
            if(MessageBox.Show(window,confirm,"确认共享范围",MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)==MessageBoxResult.OK)
                run(()=>{Configure(opt,past);return Sync();});
        };
        button("Now").Click+=(s,e)=>{
            if(!new HashSet<string>(selected(),StringComparer.OrdinalIgnoreCase).SetEquals(saved.Projects)||
               timer.IsChecked!=saved.Timer||reverse.IsChecked!=saved.Inject||history.IsChecked==true) {
                label("Report").Text="选项已更改，请先点击「保存并同步」。";return;
            }
            run(Sync);
        };
        button("Pause").Click+=(s,e)=>run(()=>{
            var opt=Read<Options>(Config);opt.Enabled=!opt.Enabled;Save(Config,Json.Serialize(opt));return 0;
        });
        button("Remove").Click+=(s,e)=>{
            if(MessageBox.Show(window,"解除忆桥的启动注入和定时任务，清空所选项目。保留原始会话、同步进度和已提交的资料。","解除接入",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK)
                run(()=>{Configure(new Options(),false);Save(Status,"已解除接入。已提交的记忆资料仍保留。");return 0;});
        };
        reload();
        return window;
    }
}
