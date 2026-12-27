using System.Windows;
using System.Windows.Controls;

namespace KOptimize;

public partial class MainWindow
{
    int reviewTab;
    ScanReport? lastReview;
    void SelectReview(int index){
        lastReview=report;
        reviewTab=index;
        Go(1);
    }
    void OptimizePage(){
        if(report!=null&&!ReferenceEquals(report,lastReview)){
            lastReview=report;
            reviewTab=1;
        }
        Header(Act("RAM check",()=>SelectReview(6),"\uE7F4",reviewTab==6?"#463A6B":""),new Border{Width=7},
            Act(report==null?"Scan system":"Scan again",Scan,"\uE721",Accent));
        string[] titles=["Profiles","Processes","Device","Windows","Compare","Apps"];
        var tabs=Spread(5,titles.Select((label,index)=>
            Act(label,()=>SelectReview(index),"",reviewTab==index?"#463A6B":"#20212B")).ToArray());
        tabs.Margin=new(-2,0,-2,14);
        Put(tabs);
        switch(reviewTab){
            case 1:ResourcePage();return;
            case 2:DevicePage();return;
            case 3:WindowsPage();return;
            case 4:ComparePage();return;
            case 5:AppsPage();return;
            case 6:MemoryPage();return;
        }
        bool canEdit=gaming==null;
        if(!canEdit)Put(Card(Pair(Txt("Temporary gaming settings are active.",13,Aqua),Act("Open Restore",()=>Go(5)))));
        var safe=Stack(Pair(Txt("Safe optimization",15,Bright,true),Txt("Recommended",12,Aqua,true)),
            Note("Only startup entries you approve can change. Open applications and Windows services stay running."),
            Divider(),Pair(Txt(options.Startup.Count+" approved for next sign-in",12,Dim),Act("Manage startup",()=>Go(3),"\uE8B7")),
            Divider(),Spread(9,Act("Dry run",()=>Preview(false),"\uE9D9"),Act("Safe optimize",()=>StartProfile(false),"\uE945",Accent,canEdit)));
        Put(Card(safe));
        var custom=Stack(Pair(Txt("Custom",15,Bright,true),Txt(options.CustomEffects.Count+" effects selected",12,Aqua,true)),
            Choice("Include approved startup entries",options.IncludeStartup,x=>options.IncludeStartup=x,canEdit),
            Note("Only selected effects change. They persist until restored. No restart required.",Faint),
            Divider(),Spread(9,Act("Dry run",()=>Preview(false,true),"\uE9D9"),Act("Apply custom",()=>StartProfile(false,true),"\uE945",Accent,canEdit)),
            EffectsList(options.CustomEffects,canEdit));
        Put(Card(custom));
    }
    static Dictionary<Kind,string> ReadEffects()=>KOptimize.Effect.All.ToDictionary(x=>x.Id,x=>TryRead(x.Read,"Unavailable"));
    StackPanel EffectsList(List<Kind> selected,bool edit){
        var list=Stack();
        foreach(var effect in KOptimize.Effect.All){
            var value=effectStates.GetValueOrDefault(effect.Id,"Unavailable");
            bool active=selected.Contains(effect.Id);
            var box=Choice("Reduce "+effect.Label.ToLowerInvariant(),active,on=>{
                if(on&&!selected.Contains(effect.Id))selected.Add(effect.Id);
                if(!on)selected.Remove(effect.Id);
            },edit&&(value=="On"||active));
            list.Children.Add(Divider());
            list.Children.Add(Pair(box,Txt(value=="On"?"On → Off   ·   Low risk":value=="Off"?"Already off":value,12,value=="On"?Purple:Faint)));
            list.Children.Add(Note(effect.Benefit+" "+effect.Cost,Dim,1));
        }
        return list;
    }
    void ResourcePage(){
        if(live is {} mem){
            Put(Card(Stack(Spread(9,
                Stack(Txt("RAM in use",12,Dim),Txt(Size(mem.Used),16,Bright,true)),
                Stack(Txt("Cache",12,Dim),Txt(Size(mem.Cached),16,Bright,true)),
                Stack(Txt("Standby",12,Dim),Txt(Size(mem.Standby),16,Bright,true)),
                Stack(Txt("Available",12,Dim),Txt(Size(mem.Available),16,Bright,true))),
                Note(mem.Low switch{true=>"Windows reports low memory.",false=>"Windows has not reported low memory.",null=>"Memory pressure signal unavailable."},mem.Low==false?Aqua:"#F2C698"),
                Note("Snapshot at page load. Counters overlap. Standby pages can be reused when needed."))));
        }
        if(report==null)Put(Card(Pair(Txt("Scan to list running applications and services.",12,Dim),Act("Scan system",Scan))));
        else{
            if(report.Warnings.Count>0)Put(Card(Note($"Partial inventory   ·   {report.Warnings.Count} notices in Logs","#F1C58A",0)));
            var table=Table(report.Processes,236,("Process","Name",136,null),("CPU","CPUUsage",62,"Cpu"),
                ("RAM","Memory",85,"Ram"),("Private","PrivateWS",85,"Private"),("Read + write","IOUsage",106,"Io"),
                ("Group","Category",118,null),("PID","PID",70,null),("Publisher","Publisher",170,null),("Path","Path",460,null));
            var selected=Txt("Select a process for identity and classification.",12,Dim);
            var protect=Act("Protect app",()=>{
                if(table.SelectedItem is ProcessRow p&&Executable(p.Path)&&!options.Protected.Any(path=>Same(path,p.Path))){
                    options.AddProtectedPath(p.Path,false);SaveOptions();Go(6);
                }
            },"\uEA18","",false);
            table.SelectionChanged+=(_,_)=>{
                var p=table.SelectedItem as ProcessRow;
                protect.IsEnabled=p!=null&&Executable(p.Path)&&!options.Protected.Any(path=>Same(path,p.Path));
                selected.Text=p==null?"Select a process.":$"{p.Category}  ·  {p.Reason}\n{p.Publisher}  ·  {(p.Path==""?"Path unavailable":p.Path)}";
            };
            var filter=SearchBox("Filter by name, group or publisher");
            filter.TextChanged+=(_,_)=>{
                var term=filter.Text.Trim();
                table.ItemsSource=term==""?report.Processes:report.Processes.Where(x=>
                    x.Name.Contains(term,StringComparison.OrdinalIgnoreCase)||x.Category.Contains(term,StringComparison.OrdinalIgnoreCase)||
                    x.Publisher.Contains(term,StringComparison.OrdinalIgnoreCase)).ToList();
            };
            Section($"Processes   ·   {report.Processes.Count}",Inline(Symbol("\uE721",Dim,13),filter));
            Put(table,Card(Stack(Pair(selected,protect),
                Note("CPU and process I/O are sampled over three seconds. I/O includes traffic beyond disk. RAM is the working set. Private shows its nonshared portion. A dash means unavailable."))));
            var services=report.Services.OrderBy(x=>x).Select(s=>new{Service=s}).ToArray();
            Section($"Windows services   ·   {services.Length}");
            Put(Table(services,155,("Name   /   State   /   Process   /   Display name","Service",680,null)));
        }
    }
    void DevicePage(){
        Section("Device details");
        if(device is {} d)Put(Card(Stack(Txt(d.CPU,13,Bright,true),Note(d.GPU),Note(d.OS),Divider(),
            Txt(d.Form+"   ·   "+PowerPlanManager.Source,12,Dim),Note("Chipset   ·   "+d.Chipset),
            Note("Refresh rate   ·   "+d.Refresh),Note("Storage   ·   "+d.Storage),Note("Current plan   ·   "+planName,Aqua),
            Note("Available plans   ·   "+string.Join("  /  ",plans.Values.DefaultIfEmpty("Unavailable"))))));
        else Put(Card(Txt("Run a system scan to check device information.",12,Dim)));
    }
    void WindowsPage(){
        Section("Windows recommendations",Act("Refresh readings",RefreshSettings,"\uE72C"));
        Put(Card(Txt("Review settings in Windows. An asterisk marks an inferred value, which may differ from the effective setting. Some controls depend on your Windows version and hardware.",12,Dim)));
        foreach(var rec in recommendations){
            var info=Stack(Txt(rec.Title,13,Bright,true),Note(rec.State,Aqua,3),Note(rec.Advice,Dim,4));
            Put(Card(string.IsNullOrEmpty(rec.Uri)?info:Pair(info,Act("Open",()=>OpenSetting(rec.Uri),"\uE8A7"))));
        }
    }
    async void RefreshSettings()=>await Work("Refresh Windows settings",async(p,t)=>{
        p.Phase("Checking Windows",2);p.Current("Display and devices");
        var previous=recommendations;
        device=await Task.Run(()=>HardwareDetector.Read(p.Note),t);p.End();
        p.Current("Gaming, power and desktop settings");
        await Task.Run(()=>Refresh(p),t);p.End();
        string[] changed=recommendations.Where(x=>previous.Any(y=>y.Title==x.Title&&y.State!=x.State))
            .Select(x=>x.Title+"   "+previous.First(y=>y.Title==x.Title).State+" → "+x.State).ToArray();
        summary=changed.Length==0?"No change detected in readable Windows settings.":string.Join("\n",changed);
        p.Note(summary);Alert(summary);
    });

    void GamingPage(){
        if(GamingNavigation())return;
        var running=gaming;
        var prefs=options.SelectedGame;
        bool edit=running==null;
        if(running!=null)Header(Act("End and restore",()=>Restore(running),"\uE777",Accent));
        else Header(Act("Dry run",()=>Preview(true),"\uE9D9"),new Border{Width=8},Act("Enable",()=>StartProfile(true),"\uE7FC",Accent));
        Put(Card(Stack(Pair(Txt(running?.Profile??(options.Streaming?"Streaming preferences":"Gaming preferences"),15,Bright,true),Txt(edit?"Ready to review":"Active",12,Aqua,true)),
            Choice("Gaming + Streaming",options.Streaming,x=>options.Streaming=x,edit),
            Note("Each profile saves its own selections. Both keep apps, voice, launchers, OBS, NVENC, capture devices and overlays running.",Dim,3),
            Divider(),Choice("Pause dashboard sampling",prefs.PauseCharts,x=>prefs.PauseCharts=x,edit),
            Note((DashboardSampling.Paused?"Paused":"Running → Paused")+"   ·   Low risk. Reduces K-Optimize polling. Live charts stop until restored.",Dim,2),
            Divider(),Choice("Use High performance on AC",prefs.PerformancePlan,x=>prefs.PerformancePlan=x,edit&&(prefs.PerformancePlan||plans.ContainsKey(PowerPlanManager.High))),
            Note(planName+"  →  High performance    /    Moderate risk",Purple,1),
            Note(plans.ContainsKey(PowerPlanManager.High)?"May improve response under load. Can increase heat and power use.":"Unavailable on this system. K-Optimize will skip this change.",Dim,3),
            Note("Losing AC power or enabling battery saver triggers plan recovery. End the session or use Restore for all changes. No restart required.",Faint))));
        Section("Temporary desktop effects");
        Put(Card(Stack(Txt("Selected effects apply during play only. Restore ends them without restarting.",12,Dim),
            EffectsList(prefs.Effects,edit))));
        Section("Game detection",Act("Add game",()=>AddPath(true),"\uE710","",edit));
        Put(Card(Stack(Choice("Start automatically for listed games",options.Automatic,x=>options.Automatic=x,edit),
            Note("While open, K-Optimize applies the first running game’s profile in list order without another prompt. Default follows the profile above. The session stays fixed until all detected games exit, then restores.",Dim,2),
            Choice("Show gaming notifications",options.Notify,x=>options.Notify=x,edit),
            Divider(),PathList(true,edit))));
        Section("Frame timing",Act("Compare CSVs",()=>BenchmarkPair(),"\uE9D2"));
        Put(Card(Stack(Txt("PresentMon captures",13,Bright,true),Note("Choose two single-process, single-swap-chain runs of the same game and scene. Match resolution, graphics, duration and frame cap."),
            Note(string.IsNullOrWhiteSpace(comparison)?"At least 300 frames and 10 seconds per run. No game injection.":comparison,Aqua))));
    }
    StackPanel PathList(bool games,bool editable){
        StackPanel group=new();
        var paths=games?options.Games:options.Protected;
        if(paths.Count==0)group.Children.Add(Txt(games?"No game executables selected.":"No additional protected paths.",12,Dim));
        foreach(var path in paths.ToArray()){
            var controls=Inline();
            if(games){
                string profile=options.GameProfiles.TryGetValue(path,out var streaming)?streaming?"Streaming":"Gaming":"Default";
                var change=Act(profile,()=>{
                    if(!options.GameProfiles.TryGetValue(path,out var stream))options.GameProfiles[path]=false;
                    else if(!stream)options.GameProfiles[path]=true;
                    else options.GameProfiles.Remove(path);
                    SaveOptions();
                },"\uE895","",editable);
                change.ToolTip="Cycle automatic profile · Default → Gaming → Gaming + Streaming";
                System.Windows.Automation.AutomationProperties.SetName(change,"Change automatic profile for "+Path.GetFileName(path)+". Current: "+profile);
                controls.Children.Add(change);controls.Children.Add(new Border{Width=6});
            }
            controls.Children.Add(Act("Remove",()=>{
                paths.Remove(path);if(games)options.GameProfiles.Remove(path);
                SaveOptions();Go(games?2:6);
            },"","",editable));
            var row=Pair(Stack(Txt(Path.GetFileName(path),13,Bright,true),Note(path,Dim,2)),controls);
            row.Margin=new(0,5,0,5);group.Children.Add(row);
        }
        return group;
    }
    void SettingsPage(){
        Header(Act("Protect app",()=>AddPath(false),"\uE710",Accent));
        Put(Card(Stack(Choice("Reduce dashboard polling",options.SlowDashboard,on=>{options.SlowDashboard=on;nextDashboard=0;}),
            Note("Update charts every six seconds instead of two. This reduces sampling work but can miss short spikes. Game and power checks keep their normal interval.",Dim,2))));
        Put(Card(Stack(Txt("Protected applications",15,Bright,true),
            Note("These executable paths are excluded from startup optimization. Windows, security, gaming and hardware dependencies stay protected even if this list is empty."),Divider(),PathList(false,true))));
        Section("Compatibility report");
        var dpi=(int)Math.Round(System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX*100);
        var info=Compatibility.Report(live,report,plans.ContainsKey(PowerPlanManager.High),dpi);
        var output=new TextBox{IsReadOnly=true,Text=info,FontSize=12,TextWrapping=TextWrapping.Wrap,
            Background=Paint(Tile),Foreground=Paint(Aqua),BorderThickness=new(0)};
        System.Windows.Automation.AutomationProperties.SetName(output,"Local compatibility report");
        Put(Card(Stack(output,Divider(),Pair(Txt("For test feedback. No logs, paths or names. Nothing is sent.",12,Dim),
            Act("Copy report",()=>{
                try{Clipboard.SetText(info);Alert("Report copied. Review before sharing.");}
                catch(Exception e){Alert("Copy failed. Select the text manually. "+e.Message);}
            },"\uE8C8")))));
        Section("Local storage");
        Put(Card(Stack(Txt("Backups, settings and activity logs",13,Bright,true),Note(store.Root,Aqua),
            Note("Keep this folder until every change is restored. Backups and preferences are protected for your Windows account. Logs may contain local paths."))));
        Section("About K-Optimize");
        Put(Card(Stack(Txt("K-Optimize   ·   "+(typeof(MainWindow).Assembly.GetName().Version?.ToString(3)??"Windows x64"),13,Bright,true),
            Note("Portable Windows x64 application. No service, scheduled monitor or telemetry. Automatic detection ends when you quit."),
            Divider(),Pair(Txt("Manage automatic detection and session notifications.",12,Dim),Act("Gaming Mode",()=>Go(2),"\uE7FC")))));
    }
}
