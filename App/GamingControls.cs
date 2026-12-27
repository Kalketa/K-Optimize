using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KOptimize;

record GameTest(Measurement Before,Measurement? After);
public partial class MainWindow
{
    int gamingTab,gameIndex;
    readonly HashSet<GameOption> reviewed=[];
    readonly Dictionary<GameOption,GameTest> gameTests=[];
    readonly Dictionary<GameOption,FramePair> gameFrames=[];
    void GamingTab(int tab,int index=0){gamingTab=tab;gameIndex=index;Go(2);}
    bool GamingNavigation(){
        string[] labels=["My session","All overlays","Windows","Quick actions"];
        var tabs=Spread(6,labels.Select((label,i)=>Act(label,()=>GamingTab(i),"",i==gamingTab?"#463A6B":"#20212B")).ToArray());
        tabs.Margin=new(-3,0,-3,13);Put(tabs);
        if(gamingTab==0)return false;
        var group=gamingTab switch{1=>GamingCatalog.Overlays,2=>GamingCatalog.Windows,_=>GamingCatalog.Presets};
        var entry=group[gameIndex];
        bool direct=entry.Preset!=ManualPreset.None;
        if(direct&&gaming!=null)Header(Act("End and restore",()=>Restore(gaming),"\uE777",Accent));
        else if(gamingTab==1)Header(Act(report==null?"Scan clients":"Rescan",Scan,"\uE721"),new Border{Width=7},
            Act(reviewed.Count==0?"Review all":"Reset review",()=>{
                if(!Confirm("Start a guided review of all ten items? This runs a read-only scan and clears review marks. Nothing is disabled. Change one setting at a time in its own app, then select Reviewed to advance."))return;
                reviewed.Clear();GamingTab(1);Scan();
            },"\uE73E",Accent));
        else if(gamingTab==2)Header(Act("Refresh readings",RefreshSettings,"\uE72C"));
        var menu=Stack();
        int done=group.Count(g=>reviewed.Contains(g.Key));
        menu.Children.Add(Txt(gamingTab==1?$"{done} / {group.Length} reviewed":direct?"Temporary":"Manual settings",12,Aqua,true));
        for(int i=0;i<group.Length;i++){
            int index=i;
            var item=group[i];
            var button=Act((reviewed.Contains(item.Key)?"✓  ":"")+item.Title,()=>GamingTab(gamingTab,index),"",gameIndex==i?"#463A6B":"#20212B");
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            button.Padding=new(8,6,6,6);button.MinHeight=30;button.Margin=new(0,5,0,0);
            menu.Children.Add(button);
        }
        var details=Stack(Txt(entry.Title,17,Bright,true),Note(entry.Priority,Purple,3),Divider(),
            Txt(entry.Benefit,12,Bright),Note(entry.Cost,"#F5CB96",5),Divider(),
            Txt(entry.Steps,12,Dim));
        if(direct){
            var eco=TryRead(()=>UtilityEco.Read(UtilityEco.ThisLaunch),"Unavailable");
            if(entry.Preset!=ManualPreset.Power)details.Children.Add(Note($"Charts {(DashboardSampling.Paused?"paused":"running")}   ·   EcoQoS {eco}",Aqua));
            if(entry.Preset!=ManualPreset.Quiet)details.Children.Add(Note($"Current plan   ·   {planName}",Aqua));
            details.Children.Add(Divider());
            details.Children.Add(Spread(6,Act("Preview",()=>Preset(entry,true)),Act("Start session",()=>Preset(entry,false),"",Accent,gaming==null&&!blocked&&!HasRecovery)));
            details.Children.Add(Note("Manual only. No startup or overlay changes. Your saved gaming profile stays unchanged.",Faint));
        }else{
            if(entry.Hint!=null){
                string state=recommendations.FirstOrDefault(x=>x.Title==entry.Hint).State??"Unavailable";
                details.Children.Add(Note("Reading   ·   "+state+(state.Contains('*')?"   (* inferred)":""),Aqua));
            }
            var family=GamingCatalog.Family(entry.Key);
            var matches=family==null||report==null?[]:report.Processes.Where(p=>GamingCatalog.Identify(p)==family).ToArray();
            if(family!=null){
                string cpu=matches.All(x=>x.Cpu.HasValue)?F(matches.Sum(x=>x.Cpu)):"—";
                string ram=matches.All(x=>x.Private.HasValue)?Size(matches.Sum(x=>x.Private)):"—";
                details.Children.Add(Note(report==null?"Scan clients to check related processes.":matches.Length==0?"No verified client in the scan. Status unknown.":
                    $"{family} at scan   ·   {matches.Length} matched   ·   {cpu} CPU   ·   {ram} private",Aqua));
            }
            details.Children.Add(Divider());
            var controls=new List<FrameworkElement>();
            if(GamingCatalog.IsSetting(entry.Uri))controls.Add(Act("Open settings",()=>OpenSetting(entry.Uri),"",Accent));
            else if(matches.Length>0)controls.Add(Act("Show app",()=>FocusClient(matches,entry),"",Accent));
            if(gamingTab==1){
                controls.Add(Act(reviewed.Contains(entry.Key)?"Undo check":"Reviewed",()=>{
                    if(!reviewed.Add(entry.Key))reviewed.Remove(entry.Key);
                    else if(done+1<group.Length){
                        do{gameIndex=(gameIndex+1)%group.Length;}while(reviewed.Contains(group[gameIndex].Key));
                    }
                    GamingTab(1,gameIndex);
                }));
            }
            if(controls.Count>0)details.Children.Add(Spread(5,controls.ToArray()));
            details.Children.Add(Note(gamingTab==1?"Manual review only. A running client does not prove its overlay is active. Restore changes in the original app.":"Change and restore this setting in Windows. Record its original value first.",Faint));
        }
        var body=Stack(Card(details),GameMeasurements(entry));
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(157)});
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        menu.Margin=new(0,0,11,0);Grid.SetColumn(body,1);
        grid.Children.Add(menu);grid.Children.Add(body);Put(grid);
        return true;
    }
    void Preset(GameGuide guide,bool preview)=>_=ApplyAsync(true,false,preview,false,preset:guide.Preset);
    async void CaptureGame(GameOption key,bool baseline)=>await Work(baseline?"Measure before":"Measure after",async(p,t)=>{
        var existing=gameTests.GetValueOrDefault(key);
        Require(baseline||existing!=null,"Measure the baseline first.");
        var m=await Task.Run(()=>Measurement.Take(p,baseline?"Before":"After",t,withGpu:true),t);
        t.ThrowIfCancellationRequested();
        gameTests[key]=baseline?new(m,null):new(existing!.Before,m);
        summary="Measurement complete. No setting changed.";p.Note(summary);
    });
    Border GameMeasurements(GameGuide guide){
        var test=gameTests.GetValueOrDefault(guide.Key);
        var frames=gameFrames.GetValueOrDefault(guide.Key);
        var panel=Stack(Pair(Txt("Measured difference",13,Bright,true),Txt(frames==null?"FPS unknown":FramePair.Percent(frames.Before.Fps,frames.After.Fps)+" FPS",12,Aqua,true)),
            Note("Change one option between matching runs. Repeat to check variation. Results stay in memory.",Dim,4),
            Divider(),Spread(6,Act(test==null?"Before · 10 s":"New baseline",()=>CaptureGame(guide.Key,true)),
            Act("After · 10 s",()=>CaptureGame(guide.Key,false),"","",test!=null)));
        if(test!=null){
            var a=test.Before;var b=test.After;
            void Row(string title,string first,string next,string delta){
                var line=Spread(3,Txt(title,12,Dim),Txt(first,12,Bright),Txt(next,12,Bright),Txt(delta,12,Aqua));
                line.Margin=new(0,4,0,0);panel.Children.Add(line);
            }
            Row("Metric","Before","After","Change");
            Row("CPU",F(a.Cpu),F(b?.Cpu),Comparison.Delta(a.Cpu,b?.Cpu," pp"));
            Row("Backgr.",F(a.Background),F(b?.Background),Comparison.Delta(a.Background,b?.Background," pp"));
            Row("GPU",F(a.Gpu),F(b?.Gpu),Comparison.Delta(a.Gpu,b?.Gpu," pp"));
            Row("Disk",F(a.Disk),F(b?.Disk),Comparison.Delta(a.Disk,b?.Disk," pp"));
            Row("Available",Size(a.Available),Size(b?.Available),Comparison.Delta(a.Available,b?.Available,"bytes"));
            panel.Children.Add(Note("pp = percentage points. GPU shows the busiest engine. Background CPU excludes the foreground process and K-Optimize. Missing readings show a dash.",Faint));
        }
        panel.Children.Add(Divider());
        panel.Children.Add(Act("Compare PresentMon CSVs",()=>BenchmarkPair(guide.Key),"\uE9D2"));
        if(test!=null||frames!=null){
            var clear=Act("Clear these results",()=>{gameTests.Remove(guide.Key);gameFrames.Remove(guide.Key);Go(2);});
            clear.Margin=new(0,6,0,0);panel.Children.Add(clear);
        }
        panel.Children.Add(Note(frames?.Summary??"FPS and 1% lows require two comparable game captures. CPU usage cannot predict FPS.",frames==null?Dim:Aqua));
        return Card(panel);
    }
    [DllImport("user32")] static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint hwnd,out int id);
    [DllImport("user32")] static extern bool IsIconic(nint hwnd);
    [DllImport("user32")] static extern bool ShowWindowAsync(nint hwnd,int command);
    void FocusClient(ProcessRow[] rows,GameGuide guide){
        foreach(var row in rows){
            try{
                using var process=Process.GetProcessById(row.PID);
                if(process.SessionId!=SystemScanner.CurrentSession||!SystemScanner.MatchesPath(row.PID,row.Path))continue;
                var handle=process.MainWindowHandle;
                if(handle==0||GetWindowThreadProcessId(handle,out int id)==0||id!=row.PID)continue;
                if(IsIconic(handle))ShowWindowAsync(handle,9);
                if(SetForegroundWindow(handle))return;
            }catch(InvalidOperationException){}catch(Win32Exception){}catch(ArgumentException){}
        }
        Alert("No accessible main window. Open the app from its tray icon or Start menu.\n\n"+guide.Steps);
    }
    internal FrameworkElement RenderControls(int tab,int item=0,GameTest? test=null){
        if(test!=null)gameTests[GamingCatalog.Overlays[item].Key]=test;
        GamingTab(tab,item);
        Surface.Measure(new Size(794,568));Surface.Arrange(new Rect(0,0,794,568));Surface.UpdateLayout();
        return Surface;
    }
}
