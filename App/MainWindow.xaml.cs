using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using System.Security.Principal;
using System.Collections.Concurrent;

namespace KOptimize;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args){
        if(args.Length>0){
            Environment.ExitCode=2;
            if(args is ["--verify"]){
                try{
                    var host=new Application();
                    var shell=new MainWindow(BackupManager.DefaultFolder,false);
                    using var counters=new PerformanceMonitor();
                    var hardware=HardwareDetector.Read(_=>{});
                    var current=counters.Read();
                    for(int i=0;i<8;i++){
                        var page=shell.RenderForTest(i,hardware,current);
                        Require(page.ActualWidth>0&&page.ActualHeight>0,"Invalid page");
                    }
                    for(int i=1;i<=3;i++)Require(shell.RenderControls(i).ActualWidth>0,"Invalid gaming controls");
                    shell.Close();
                    Environment.ExitCode=0;
                }catch{Environment.ExitCode=1;}
            }
            return;
        }
        using var single=new Mutex(true,@"Global\KOptimize.V1."+WindowsIdentity.GetCurrent().User?.Value,out bool owner);
        if(!owner){MessageBox.Show("K-Optimize is already running in this session.","K-Optimize");return;}
        try{
            var app=new Application();
            var window=new MainWindow();
            app.DispatcherUnhandledException+=(_,e)=>{e.Handled=true;window.Alert(e.Exception.Message);};
            app.Run(window);
        }catch(Exception e){MessageBox.Show(e.Message,"K-Optimize");}
        finally{single.ReleaseMutex();}
    }
}

public partial class MainWindow:Window
{
    readonly BackupManager store;
    Options options=new();
    List<Session> history=[];
    Session? gaming;
    ScanReport? report;
    Hardware? device;
    Live? live;
    List<DisposableFile>? cleanup;
    string retained="";
    string summary="",planName="—",comparison="",logText="";
    Dictionary<Kind,string> effectStates=[];
    Dictionary<string,string> plans=[];
    List<(string Title,string State,string Advice,string Uri)> recommendations=[];
    int? startupCount;
    int page;
    readonly Stopwatch clock=new();
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(2)};
    long nextDashboard;
    bool initialized;
    readonly GamingModeManager watcher=new();
    readonly ConcurrentQueue<Step> messages=new();
    PerformanceMonitor? monitor;
    bool sampling,busy,checking,closed,blocked,allowClose,configuredAuto,counterFault,monitorFault;
    bool HasRecovery=>history.Any(s=>s.Pending&&(s.Gaming&&s!=gaming||s.State=="Applying"||s.Changes.Any(c=>c.Result is "Restore pending" or "Restoring" or "Writing" or "Conflict")));
    CancellationTokenSource? cancel;
    Step? latest;
    readonly DispatcherTimer paint=new(){Interval=TimeSpan.FromMilliseconds(100)};
    static readonly string[] Titles=["Dashboard","Optimize","Gaming Mode","Startup Manager","Cleanup","Restore","Settings","Logs"];
    static readonly string[] Icons=["\uE80F","\uE945","\uE7FC","\uE768","\uE74D","\uE777","\uE713","\uE9D5"];
    public MainWindow():this(BackupManager.DefaultFolder,true){}
    internal MainWindow(string folder,bool initialize){
        store=new(folder);
        InitializeComponent();
        foreach(int i in new[]{1,0,5,6}){
            int next=i;
            var content=new StackPanel{Orientation=Orientation.Horizontal};
            content.Children.Add(new TextBlock{Text=Icons[i],FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=15,VerticalAlignment=VerticalAlignment.Center,Width=25});
            content.Children.Add(new TextBlock{Text=Titles[i],FontSize=12,VerticalAlignment=VerticalAlignment.Center});
            var button=new Button{Content=content,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,10,0,10),Margin=new Thickness(0,0,0,4)};
            System.Windows.Automation.AutomationProperties.SetName(button,Titles[i]);
            button.Tag=next;
            button.Click+=(_,_)=>{if(next==1)SelectReview(0);else Go(next);};
            Nav.Children.Add(button);
        }
        Go(1);
        if(!initialize)return;
        paint.Tick+=(_,_)=>Paint();
        timer.Tick+=async (_,_)=>await Tick();
        Loaded+=async (_,_)=>{
            await Work("Reading system",async (p,t)=>{
                p.Phase("Initializing",3);p.Current("Local backup integrity");
                await Task.Run(()=>{
                    history=store.Load();options=store.LoadOptions();configuredAuto=options.Automatic;
                    blocked=store.Blocked;
                    if(blocked)options.Automatic=false;
                    p.End();p.Current("Devices and Windows");
                    device=HardwareDetector.Read(p.Note,false);p.End();
                    p.Current("Power, gaming and startup");Refresh(p);p.End();
                });
                if(HasRecovery||blocked){
                    summary="Recovery needs attention. Automatic changes are paused.";
                    page=5;
                }
            });
            if(store.Errors.Count>0)Alert(string.Join("\n",store.Errors.Take(5)));
            initialized=true;ScheduleMonitoring();await Tick();
        };
        StateChanged+=(_,_)=>ScheduleMonitoring();
        Closing+=ClosingWindow;
        Closed+=(_,_)=>{closed=true;timer.Stop();paint.Stop();if(!sampling)monitor?.Dispose();};
    }
    void Minimize(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    void Maximize(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    void Exit(object s,RoutedEventArgs e)=>Close();
    internal static int PollSeconds(bool dashboard,bool slow,bool watch)=>watch?2:dashboard?slow?6:2:0;
    bool NeedDashboard=>!closed&&!counterFault&&!DashboardSampling.Paused&&page==0&&WindowState!=WindowState.Minimized;
    void ScheduleMonitoring(){
        if(!initialized||closed)return;
        var dashboard=NeedDashboard;
        if(!dashboard&&!sampling){
            monitor?.Dispose();monitor=null;nextDashboard=0;
        }
        bool watch=NeedsWatcher(gaming,options.Games.Count,!blocked&&configuredAuto&&options.Automatic);
        int seconds=PollSeconds(dashboard,options.SlowDashboard,watch);
        if(seconds==0){timer.Stop();return;}
        timer.Interval=TimeSpan.FromSeconds(seconds);timer.Start();
    }
    internal static bool NeedsWatcher(Session? active,int games,bool automatic)=>
        games>0&&(active!=null||automatic)||active?.Changes.Any(c=>c.Target.Kind==Kind.Power&&c.Result=="Applied")==true;
    async void ClosingWindow(object? s,CancelEventArgs e){
        if(allowClose)return;
        if(busy){e.Cancel=true;cancel?.Cancel();return;}
        if(gaming is not Session active)return;
        e.Cancel=true;
        if(!Confirm("Restore the active gaming session and exit?"))return;
        if(ReferenceEquals(active,gaming))await RestoreAsync(active,null,confirmed:true);
        if(gaming==null||Confirm("Some changes still need recovery. Exit and review them next launch?")){
            allowClose=true;_=Dispatcher.BeginInvoke(Close);
        }
    }
    void Go(int target){
        if(target==7)logText=store.History();
        page=target;Heading.Text=Titles[target];Body.Children.Clear();HeaderTools.Children.Clear();Scroll.ScrollToTop();
        Profile.Text=gaming?.Profile??history.FirstOrDefault(x=>x.Pending&&!x.Gaming)?.Profile??"Safe";
        for(int i=0;i<Nav.Children.Count;i++){
            var b=(Button)Nav.Children[i];
            bool selected=(int)b.Tag==(page switch{2 or 3 or 4=>1,7=>6,_=>page});
            b.Background=selected?new SolidColorBrush(Color.FromRgb(54,46,80)):Brushes.Transparent;
            b.Foreground=selected?new SolidColorBrush(Color.FromRgb(196,174,255)):new SolidColorBrush(Color.FromRgb(180,182,201));
        }
        RenderPage(page);
        ScheduleMonitoring();
        if(IsLoaded&&SystemParameters.ClientAreaAnimation)Body.BeginAnimation(OpacityProperty,new DoubleAnimation(.68,1,TimeSpan.FromMilliseconds(130)));
    }
    internal FrameworkElement RenderForTest(int index,Hardware data,Live snapshot,ScanReport? scan=null,Session? session=null,bool hidePlanName=false){
        device=data;report=scan;live=snapshot;startupCount=scan?.Startup.Count(x=>x.State is "Registered" or "Enabled*");
        if(session!=null)history=[session];
        recommendations=SettingsReview.Inspect(data);
        effectStates=ReadEffects();
        plans=TryRead(PowerPlanManager.Plans,new Dictionary<string,string>());
        planName=TryRead(()=>plans.GetValueOrDefault(PowerPlanManager.Current(),"Unavailable"),"Unavailable");
        if(hidePlanName)planName="Current plan (name hidden)";
        Go(index);
        Surface.Measure(new Size(794,568));Surface.Arrange(new Rect(0,0,794,568));Surface.UpdateLayout();
        return Surface;
    }
    void ToggleDetails(object s,RoutedEventArgs e){
        Trace.Visibility=Trace.IsVisible?Visibility.Collapsed:Visibility.Visible;
        Details.Content=Trace.Visibility==Visibility.Visible?"Hide details":"Details";
    }
    void Stop(object s,RoutedEventArgs e){cancel?.Cancel();Cancel.Content="Cancelling…";Cancel.IsEnabled=false;}
    void Paint(){
        while(messages.TryDequeue(out var step)){
            latest=step;
            if(step.Detail!=""){
                Trace.AppendText(step.Item+"   "+step.Detail+"\n");
                if(Trace.Text.Length>12000)Trace.Text=Trace.Text[^8000..];
                Trace.ScrollToEnd();
            }
        }
        if(latest is not Step x)return;
        Item.Text=x.Category+"   /   "+x.Item;
        Bar.Value=x.Total==0?0:100d*x.Done/x.Total;
        Counts.Text=$"{x.Done} / {x.Total} steps     •     {x.Total-x.Done} remaining     •     {Math.Floor(Bar.Value)}%     •     {clock.Elapsed:mm\\:ss}";
        Results.Text=$"{x.Success} successful        {x.Skipped} skipped        {x.Failed} failed";
    }
    async Task Work(string title,Func<ProgressReporter,CancellationToken,Task> run){
        if(busy)return;
        busy=true;
        using var cts=cancel=new CancellationTokenSource();
        var p=new ProgressReporter(messages.Enqueue,store.Log);
        Nav.IsEnabled=Body.IsEnabled=HeaderTools.IsEnabled=false;
        Cancel.IsEnabled=true;Cancel.Content="Cancel";Shade.Visibility=Visibility.Visible;
        Trace.Clear();Trace.Visibility=Visibility.Collapsed;Details.Content="Details";
        Operation.Text=title;clock.Restart();paint.Start();p.Phase(title,1);Paint();
        int errorsAtStart=store.Errors.Count;
        try{
            await Dispatcher.Yield(DispatcherPriority.Background);
            await run(p,cts.Token);
            if(cts.IsCancellationRequested){summary="Cancelled. Check Restore for any completed changes.";store.Log(summary);}
        }catch(OperationCanceledException){summary="Cancelled. Completed changes remain listed in Restore.";store.Log(summary);}
        catch(Exception e){
            store.Log(title+" failed • "+e.Message);
            summary=title+" • "+e.Message;
            if(title=="Reading system")blocked=true;
            Alert(summary);
        }finally{
            paint.Stop();Paint();clock.Stop();
            logText="";
            Nav.IsEnabled=Body.IsEnabled=HeaderTools.IsEnabled=true;Shade.Visibility=Visibility.Collapsed;
            busy=false;cancel=null;Go(page);
            if(store.Errors.Count>errorsAtStart)Alert(store.Errors.Last());
        }
    }
    async Task Tick(){
        if(closed||busy||checking||dialogOpen)return;
        checking=true;
        try{
            if(NeedDashboard&&!sampling&&Environment.TickCount64>=nextDashboard){
                nextDashboard=options.SlowDashboard?Environment.TickCount64+5900:0;
                sampling=true;
                try{
                    live=await Task.Run(()=>(monitor??=new PerformanceMonitor()).Read());
                    if(!closed&&!busy&&page==0&&!DashboardSampling.Paused)UpdateLive(live);
                }catch(Exception e){
                    counterFault=true;summary="Live counters unavailable • "+e.Message;store.Log(summary);
                    if(!closed&&!busy)Go(page);
                }finally{sampling=false;if(!NeedDashboard){monitor?.Dispose();monitor=null;nextDashboard=0;}}
            }
            if(closed||busy||dialogOpen)return;
            if(gaming!=null&&GamingModeManager.PlanToRestore(gaming,PowerPlanManager.Plugged) is Change power){
                store.Log("AC unavailable or battery saver enabled • restoring the previous plan");
                await RestoreAsync(gaming,power,true);
                if(gaming==null)watcher.ManualStop();
                return;
            }
            if(monitorFault||blocked||options.Games.Count==0||gaming==null&&(!configuredAuto||!options.Automatic||HasRecovery))return;
            var paths=options.Games.ToList();
            var result=await Task.Run(()=>{var active=SystemScanner.ActiveGames(paths,out var uncertain);return(active,uncertain);});
            if(closed||busy||dialogOpen||!paths.SequenceEqual(options.Games))return;
            switch(watcher.Observe(configuredAuto&&options.Automatic,result.active.Count>0,result.uncertain,gaming!=null)){
                case GameAction.Start:await ApplyAsync(true,false,false,true,options.ForRunningGames(result.active));break;
                case GameAction.Restore:await RestoreAsync(gaming,null,true);break;
            }
        }catch(Exception e){monitorFault=true;summary=e.Message;store.Log(summary);Alert("Game detection paused. Use Restore for any active session. • "+summary);}
        finally{checking=false;}
    }
    void Refresh(ProgressReporter p){
        plans=TryRead(PowerPlanManager.Plans,new Dictionary<string,string>());
        planName=TryRead(()=>plans.GetValueOrDefault(PowerPlanManager.Current(),"Unavailable"),"Unavailable");
        effectStates=ReadEffects();
        if(device!=null)recommendations=SettingsReview.Inspect(device);
        var entries=StartupManager.Scan(options,p.Note,false);
        startupCount=entries.Count(x=>x.State is "Registered" or "Enabled*");
    }
    internal void Alert(string text)=>MessageBox.Show(this,text,"K-Optimize",MessageBoxButton.OK,MessageBoxImage.Information);
    bool dialogOpen;
    bool Confirm(string text){
        if(dialogOpen)return false;
        dialogOpen=true;
        try{return MessageBox.Show(this,text,"K-Optimize",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
        finally{dialogOpen=false;}
    }
    void SaveOptions(){
        try{
            Require(!store.Blocked&&!blocked,"Resolve backup or preference errors before editing.");
            if(options.Automatic&&!configuredAuto&&!Confirm("Allow K-Optimize to apply the selected temporary gaming options when a listed game is running, including on future launches? Changes are restored when all detected games exit."))options.Automatic=false;
            store.SaveOptions(options);configuredAuto=options.Automatic;
        }catch(Exception e){options=store.LoadOptions();Alert(e.Message);}
        int previous=page;
        var offset=Scroll.VerticalOffset;
        Dispatcher.BeginInvoke(()=>{if(!busy&&!closed&&page==previous){Go(page);Scroll.ScrollToVerticalOffset(offset);}});
    }
    void AddPath(bool isGame){
        var picker=new OpenFileDialog{Title=isGame?"Select a game executable":"Protect an application",Filter="Application (*.exe)|*.exe",CheckFileExists=true,DereferenceLinks=false};
        if(picker.ShowDialog(this)!=true)return;
        var path=picker.FileName;
        if(!Executable(path)||!TryRead(()=>Direct(path),false)){Alert("Choose an executable on a local disk without symbolic links.");return;}
        options.AddProtectedPath(path,isGame);
        SaveOptions();Go(page);
    }
    void OpenSetting(string uri){
        if(!recommendations.Any(r=>r.Uri==uri)&&uri!="ms-settings:startupapps"&&uri!="ms-settings:storagesense"&&!GamingCatalog.IsSetting(uri))return;
        try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true})?.Dispose();}catch(Exception e){Alert(e.Message);}
    }
    async void Scan()=>await Work("Scan system",async(p,t)=>{
        var data=await Task.Run(()=>SystemScanner.Scan(options,p,t),t);
        report=data;device=data.Device;counterFault=false;monitorFault=false;
        await Task.Run(()=>Refresh(p));
        summary=$"{data.Processes.Count} processes • {data.Startup.Count} registrations • {data.Warnings.Count} warnings. No changes.";
        store.Log(summary);
        if(page==0||page==1&&reviewTab==0){page=1;reviewTab=1;}
    });
    void Preview(bool game,bool custom=false)=>_=ApplyAsync(game,custom,true,false);
    void StartProfile(bool game,bool custom=false){
        if(game&&gaming!=null){Restore(gaming);return;}
        _=ApplyAsync(game,custom,false,false);
    }
    static string Describe(Change c)=>OptimizationEngine.Label(c)+"   •   "+(c.Target.Kind==Kind.Startup?"Registered → disabled":c.Before+" → "+c.After);
    Task ApplyAsync(bool game,bool custom,bool preview,bool auto,Options? automaticProfile=null,ManualPreset preset=ManualPreset.None,DesktopPreset? desktop=null)=>Work(preview?"Dry run":game?"Gaming session":"Optimize",async(p,t)=>{
        ForgetPreview();
        Require(desktop==null||!auto&&!game&&!custom&&preset==ManualPreset.None,"Choose one manual preset.");
        Require(!auto||preset==ManualPreset.None,"This preset requires manual approval.");
        Require(preview||(!blocked&&!HasRecovery&&gaming==null),"Restore outstanding sessions or resolve backup errors first.");
        var notes=new List<string>();
        var selected=desktop!=null?new Options():automaticProfile??options;
        var s=await Task.Run(()=>desktop is DesktopPreset choice
            ?DesktopPlan.Build(choice,history,notes,p,t,e=>e.Read())
            :Planner.Build(selected,game,custom,history,m=>{notes.Add(m);p.Note(m);},preset),t);
        t.ThrowIfCancellationRequested();
        int unavailable=p.Failed;
        if(s.Changes.Count==0){
            if(desktop is {} emptyPreset){await DesktopResult(emptyPreset,s,notes,0,unavailable,preview,p,t);return;}
            summary=(preview?"Dry run complete. ":"")+"No changes made. "+(notes.Count>0?"No selected change is available.":game?"The gaming profile is empty.":custom?"No desktop effects selected.":"No optional startup changes selected.");
            store.Log(summary);
            if(!auto)Alert(summary+"\n"+string.Join("\n",notes));
            return;
        }
        var engine=new OptimizationEngine(store,tg=>new WindowsOptimization(tg,selected,game),Wmi.RestorePoint,p);
        string info=s.Profile+"\n\n"+string.Join("\n",s.Changes.Select(c=>Describe(c)+"\n"+c.Reason))+"\n\n"+string.Join("\n",notes);
        if(preview){
            await Task.Run(()=>engine.Execute(s,true,t),t);Paint();
            t.ThrowIfCancellationRequested();
            if(desktop is {} previewPreset){await DesktopResult(previewPreset,s,notes,p.Successful,unavailable+p.Failed,true,p,t);return;}
            Alert("Preview only • no changes\n"+info+"\n"+Trace.Text);return;
        }
        Paint();
        if(!auto&&!Confirm(info+(game?"\nTemporary until restored. Power use may rise.":desktop!=null?"\nLow risk · No restart. Undo in Restore. Startup stays unchanged.":"\nSaved until restored. Sign-in changes apply next logon.")+"\n\nApply these changes?"))return;
        if(game&&!auto&&options.Games.Count>0){
            bool running=await Task.Run(()=>SystemScanner.Playing(options.Games,out _));
            watcher.ManualStart(running);
        }
        if(!auto)s.Before=await Task.Run(()=>Measurement.Take(p,"Before",t,withGpu:game));
        t.ThrowIfCancellationRequested();
        history.Insert(0,s);
        try{
            await Task.Run(()=>{
                if(auto){
                    var active=SystemScanner.ActiveGames(options.Games,out _);
                    if(active.Count==0||options.ForRunningGames(active).Streaming!=selected.Streaming){
                        watcher.ManualStart(false);
                        throw new OperationCanceledException();
                    }
                }
                engine.Execute(s,false,t);
                if(!auto&&s.Pending&&!t.IsCancellationRequested){
                    s.After=Measurement.Take(p,"After",t,withGpu:game);store.Save(s);
                }
            });
        }finally{
            if(game&&s.Pending)gaming=s;
            if(preset!=ManualPreset.None&&s.Before!=null&&s.Changes.Any(c=>c.Result=="Applied"))
                gameTests[GamingCatalog.Presets.Single(g=>g.Preset==preset).Key]=new(s.Before,s.After);
            if(!game&&s.Changes.Any(c=>c.Target.Kind==Kind.Startup))report=null;
            await Task.Run(()=>Refresh(p));
            summary=s.Profile+" • "+s.Changes.Count(c=>c.Result=="Applied")+" applied • "+s.Changes.Count(c=>c.Result!="Applied")+" other";
            store.Log(summary);
            if(!auto){page=5;Alert(summary+"\n"+s.RestorePoint+"\n"+string.Join("\n",s.Changes.Select(c=>OptimizationEngine.Label(c)+" • "+c.Result+" • "+c.Verification)));}
            else if(options.Notify)Notify(summary);
        }
    });
    void Notify(string message){
        var banner=new System.Windows.Controls.Primitives.Popup{PlacementTarget=Surface,Placement=System.Windows.Controls.Primitives.PlacementMode.Center,AllowsTransparency=true,
            Child=new Border{Background=new SolidColorBrush(Color.FromRgb(45,42,70)),CornerRadius=new CornerRadius(10),Padding=new Thickness(20),Child=new TextBlock{Text=message,Foreground=Brushes.White}}};
        if(WindowState==WindowState.Minimized)return;
        banner.IsOpen=true;
        var hide=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
        hide.Tick+=(_,_)=>{hide.Stop();banner.IsOpen=false;};hide.Start();
    }
    async void Restore(Session? session=null,Change? single=null)=>await RestoreAsync(session,single);
    async void KeepNewer(Session session,Change change)=>await Work("Resolve conflict",async(p,t)=>{
        p.Phase("Resolve conflict",1);
        p.Current(OptimizationEngine.Label(change));
        if(!Confirm($"Keep the newer Windows value for {OptimizationEngine.Label(change)}?\n\nThis closes the rollback for this item. Its history stays available. No Windows value will be written."))return;
        await Task.Run(()=>{
            t.ThrowIfCancellationRequested();
            var engine=new OptimizationEngine(store,tg=>new WindowsOptimization(tg,options,session.Gaming),Wmi.RestorePoint,p);
            engine.KeepNewer(session,change);
        });
        if(gaming==session&&!session.Pending){gaming=null;watcher.ManualStop();}
        p.End(change.Verification);
        summary="Current value kept. No setting changed.";
    });
    Task RestoreAsync(Session? session,Change? single,bool auto=false,bool confirmed=false)=>Work("Restore changes",async(p,t)=>{
        var items=RestoreSelection.Select(history,session,single,auto,confirmed);
        if(items.Count==0){if(!auto)Alert("Nothing to restore.");return;}
        if(!auto&&!confirmed&&!Confirm("Restore the original values? Newer conflicting values are preserved.\n\n"+string.Join("\n",items.Select(x=>Describe(x.c)+"  (undo)"))))return;
        ForgetPreview();
        await Task.Run(()=>{
            var engine=new OptimizationEngine(store,tg=>new WindowsOptimization(tg,options,tg.Kind==Kind.Power||items.Any(i=>i.c.Target==tg&&i.s.Gaming)),Wmi.RestorePoint,p);
            engine.Restore(items,t);Refresh(p);
        });
        if(gaming!=null&&!gaming.Pending){gaming=null;if(!auto)watcher.ManualStop();}
        if(items.Any(x=>x.c.Target.Kind==Kind.Startup))report=null;
        summary=$"Restored {items.Count(i=>!i.c.Pending)} • {items.Count(i=>i.c.Pending)} pending";
        store.Log(summary);
        if(auto&&options.Notify)Notify(summary);
        if(items.Any(i=>i.c.Pending))Alert(summary+"\n"+string.Join("\n",items.Where(i=>i.c.Pending).Select(i=>i.c.Verification)));
    });
    async void ScanFiles()=>await Work("Scan cleanup candidates",async(p,t)=>{
        cleanup=await Task.Run(()=>CleanupManager.Scan(p,t,out retained),t);
        summary=$"{cleanup.Count} candidates • {Size(cleanup.Sum(f=>f.Bytes))} logical size";
        store.Log(summary);
    });
    async void DeleteFiles(IEnumerable<DisposableFile> chosen){
        var files=chosen.Distinct().Where(f=>cleanup?.Contains(f)==true).ToArray();
        if(files.Length==0){Alert("Select files to remove.");return;}
        if(!Confirm($"Permanently remove {files.Length} selected diagnostic files ({Size(files.Sum(f=>f.Bytes))})?\n\nYou may lose troubleshooting data. This bypasses the Recycle Bin and cannot be undone."))return;
        await Work("Confirmed cleanup",async(p,t)=>{
            var drive=new DriveInfo(Path.GetPathRoot(Local)!);
            var before=drive.AvailableFreeSpace;
            var result=await Task.Run(()=>CleanupManager.Delete(files,p,t));
            cleanup=null;
            summary=$"Removed {result.deleted} • {Size(result.bytes)} logical • volume free {Size(before)} → {Size(drive.AvailableFreeSpace)}";
            store.Log(summary);Alert(summary);
        });
    }
    async void BenchmarkPair(GameOption? option=null){
        var pick=new OpenFileDialog{Filter="PresentMon captures|*.csv",Title="Before capture"};
        if(pick.ShowDialog(this)!=true)return;
        string first=pick.FileName;pick.FileName="";pick.Title="After capture";
        if(pick.ShowDialog(this)!=true||Same(pick.FileName,first))return;
        string second=pick.FileName;
        if(!Confirm("Confirm the same game build, scene, resolution, frame cap, hardware and capture method. Change only the selected test variable between runs."))return;
        await Work("Compare captures",async(p,t)=>{
            p.Phase("PresentMon",2);p.Current("Before");
            var a=await Task.Run(()=>Benchmark.Read(first,t));p.End();p.Current("After");
            var b=await Task.Run(()=>Benchmark.Read(second,t));p.End();
            Require(a.Matches(b),"Use matching applications, timing fields and durations within 5%.");
            t.ThrowIfCancellationRequested();
            var pair=new FramePair(a,b);
            if(option is GameOption key)gameFrames[key]=pair;
            else comparison=pair.Summary;
            Alert(pair.Summary+"\n\nObserved difference for these captures. Repeat to check variation.");
        });
    }
}
