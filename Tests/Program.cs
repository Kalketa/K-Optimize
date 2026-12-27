using KOptimize;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using static KOptimize.Util;

class TestSuite
{
    static int passed,failed;
    static readonly Target Animation=new(Kind.Animation),Menu=new(Kind.Menu),Power=new(Kind.Power),Startup=new(Kind.Startup,"Spotify");
    const string Balanced="381b4222-f694-41f0-9685-ff5bb260df2e";
    static readonly string Original="\""+Path.Combine(Roaming,@"Spotify\Spotify.exe")+"\" --autostart";
    static readonly string Sandbox=Path.Combine(Environment.CurrentDirectory,".build","tests",Guid.NewGuid().ToString("N"));
    static Change New(Target t)=>new(Guid.NewGuid(),t,t.Kind switch{Kind.Power=>Balanced,Kind.Startup=>Original,_=>"On"},t.Kind switch{Kind.Power=>PowerPlanManager.High,Kind.Startup=>StartupManager.Missing,_=>"Off"},"test");
    static Session Batch(params Target[] targets)=>new(Guid.NewGuid(),"Test",targets.Contains(Power),targets.Select(New).ToList());
    static void Check(bool ok){if(!ok)throw new Exception("assertion failed");}
    static void Throws(Action run){try{run();}catch{return;}throw new Exception("expected rejection");}
    static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
        if(root is T child)yield return child;
        foreach(var element in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach(var match in Find<T>(element))yield return match;
    }
    static void Test(string name,Action body){
        try{body();Console.WriteLine("PASS  "+name);passed++;}
        catch(Exception e){Console.WriteLine("FAIL  "+name+"\n"+e);failed++;}
    }
    class Model:IJournal
    {
        public Dictionary<Target,string> Values=new(){{Power,Balanced},{Animation,"On"},{Menu,"On"},{Startup,Original}};
        public Target? Fail,Denied;
        public bool BadBackup,Point,Intent;
        public int Writes;
        public List<Step> Steps=[];
        public Action? OnSave;
        public void Save(Session s){
            if(BadBackup)throw new IOException();
            if(s.Changes.Any(c=>c.Result=="Writing"))Intent=true;
            OnSave?.Invoke();
        }
        public OptimizationEngine Engine=>new(this,t=>new ActionStub(t,this),()=>{Point=true;return "Mock restore point";},new(Steps.Add,_=>{}));
        public void Restore(Session s)=>Engine.Restore(s.Changes.Select(c=>(s,c)),default);
        class ActionStub(Target target,Model m):IOptimization
        {
            public Target Detect()=>target;
            public bool CheckCompatibility()=>true;
            public void ValidateSafety(Change c,bool undo){if(m.Denied==target)throw new UnauthorizedAccessException();}
            public string GetCurrentState()=>m.Values[target];
            public void CreateBackup(IJournal j,Session s)=>j.Save(s);
            public void Apply(Change c){
                Check(m.Intent&&(m.Point||target.Kind==Kind.Eco));
                m.Values[target]=c.After;m.Writes++;
                if(target==m.Fail)throw new IOException("injected partial write");
                
            }
            public bool Verify(string expected)=>GetCurrentState()==expected;
            public void Rollback(Change c)=>m.Values[target]=c.Before;
        }
    }
    [STAThread] static int Main(string[] args){
        Directory.CreateDirectory(Sandbox);
        Test("Fresh profile has no startup dependency",()=>{
            Options fresh=new();Check(fresh.Startup.Count==0&&!fresh.IncludeStartup);
            Model model=new();
            var session=DesktopPlan.Build(DesktopPreset.Quick,[],[],new(model.Steps.Add,_=>{}),default,_=>"On");
            Check(session.Changes.Count==4&&session.Changes.All(c=>Effect.Known(c.Target.Kind)));
            foreach(var c in session.Changes)model.Values[c.Target]="On";
            model.Engine.Execute(session,true,default);
            Check(!model.Intent&&!model.Point&&model.Writes==0&&model.Steps.Last().Success==4);
        });
        Test("Optimized desktop is a completed check with zero writes",()=>{
            List<string> notes=[];List<Step> steps=[];
            var s=DesktopPlan.Build(DesktopPreset.Quick,[],notes,new(steps.Add,_=>{}),default,_=>"Off");
            Check(!s.Pending&&s.Changes.Count==0&&notes.Count==4&&steps.Last() is {Skipped:4,Done:4,Total:4});
        });
        Test("A failed read and an active backup preserve independent work",()=>{
            var old=Batch(Menu);old.Changes.Single().Result="Applied";
            List<Step> steps=[];
            var s=DesktopPlan.Build(DesktopPreset.Quick,[old],[],new(steps.Add,_=>{}),default,
                e=>e.Id==Kind.Animation?throw new UnauthorizedAccessException():"On");
            Check(s.Changes.Count==2&&steps.Last() is {Success:2,Failed:1,Skipped:1,Done:4});
            Check(s.Changes.All(c=>c.Target!=Animation&&c.Target!=Menu));
        });
        Test("Light desktop changes only its three effects and restores",()=>{
            Model model=new();
            var s=DesktopPlan.Build(DesktopPreset.Light,[],[],new(_=>{},_=>{}),default,_=>"On");
            Check(s.Changes.Select(c=>c.Target.Kind).SequenceEqual(new[]{Kind.WindowDrag,Kind.ListScroll,Kind.DropShadow}));
            foreach(var c in s.Changes)model.Values[c.Target]="On";
            model.Engine.Execute(s,false,default);Check(model.Writes==3&&s.Pending);
            model.Restore(s);Check(!s.Pending&&s.Changes.All(c=>model.Values[c.Target]=="On")&&model.Values[Startup]==Original);
        });
        Test("Desktop presets reject unexpected identifiers and unsupported values",()=>{
            Throws(()=>DesktopPlan.Targets((DesktopPreset)40));
            Check(DesktopPlan.Build(DesktopPreset.Light,[],[],new(_=>{},_=>{}),default,_=>"Unknown").Changes.Count==0);
            Check((int)Kind.Eco==11&&(int)Kind.DropShadow==12);
        });
        Test("Cancel desktop checks before reading a setting",()=>{
            int calls=0;
            Throws(()=>DesktopPlan.Build(DesktopPreset.Quick,[],[],new(_=>{},_=>{}),new(true),_=>{calls++;return "On";}));
            Check(calls==0);
        });
        Test("Quiet sessions stop idle polling but retain power and game watches",()=>{
            var quiet=Batch(new Target(Kind.Sampling)) with{Gaming=true};
            Check(!MainWindow.NeedsWatcher(quiet,0,false)&&MainWindow.NeedsWatcher(quiet,1,false));
            Check(MainWindow.NeedsWatcher(null,1,true)&&!MainWindow.NeedsWatcher(null,1,false));
            var ac=Batch(Power);ac.Changes[0].Result="Applied";
            Check(MainWindow.NeedsWatcher(ac,0,false));ac.Changes[0].Result="Restored";
            Check(!MainWindow.NeedsWatcher(ac,0,false));
        });
        Sample app=new(3,"example",Path.Combine(Sandbox,"test.exe"),1,1,1,1,0,null,false);
        string Category(string path,string? signer=null,bool service=false,Options? o=null)=>ProcessClassifier.Classify(app with{Path=path},signer,service,false,o??new(),1).Item1;
        Test("Unknown is preserved",()=>Check(Category(app.Path)=="Unknown"));
        Test("Filename is insufficient",()=>Check(Category(Path.Combine(Sandbox,"Spotify.exe"))=="Unknown"));
        Test("Background classification",()=>Check(Category(StartupRule.Find("Spotify")!.Path,"Spotify AB")=="Background"));
        Test("Active window",()=>Check(ProcessClassifier.Classify(app with{Window=true},null,false,false,new(),1).Item1=="User app"));
        Test("Protected component",()=>Check(Category(app.Path,"NVIDIA Corporation")=="Hardware"));
        Test("Security component",()=>Check(Category(Path.Combine(Sandbox,"anticheat","agent.exe"))=="Security"));
        Test("Gaming dependency",()=>Check(Category(Path.Combine(Sandbox,"steam","bin.exe"))=="Gaming"));
        Test("User protection",()=>Check(Category(app.Path,"Spotify AB",false,new(){Protected=[app.Path]})=="Protected"));
        Test("Service relationship",()=>Check(Category(app.Path,"Spotify AB",true)=="System / service"));
        Test("Unsupported OS",()=>Check(!SafetyValidator.Supports(new Version(6,3,9600))&&!SafetyValidator.Supports(new Version(10,0,17763))));
        Test("Windows 10 and 11",()=>Check(SafetyValidator.Supports(new(10,0,19045))&&SafetyValidator.Supports(new(10,0,22631))));
        Test("Reject arbitrary command",()=>Check(StartupManager.Parse("Spotify",Original+" & example.exe")==null));
        Test("Reject critical startup",()=>Check(!StartupManager.AllowedName("SecurityHealth")&&!StartupManager.AllowedName("OneDrive")));
        Test("Reject UNC and command options",()=>Check(!Executable(@"\\server\test.exe")&&!Executable(app.Path+" /abc")));
        Test("Reject invalid preferences",()=>Throws(()=>new Options{Startup=["Windows Defender"]}.Validate()));
        Test("Startup registry string round trip",()=>{Model m=new();var s=Batch(Startup);m.Engine.Execute(s,false,default);Check(s.Pending&&m.Values[Startup]==StartupManager.Missing);m.Restore(s);Check(m.Values[Startup]==Original&&!s.Pending);});
        Test("Missing registry value never synthesized",()=>{Model m=new();m.Values[Startup]=StartupManager.Missing;var s=Batch(Startup);m.Engine.Execute(s,false,default);m.Restore(s);Check(m.Writes==0&&m.Values[Startup]==StartupManager.Missing);});
        Test("Power plan restoration",()=>{Model m=new();var s=Batch(Power);m.Engine.Execute(s,false,default);Check(m.Values[Power]==PowerPlanManager.High);m.Restore(s);Check(m.Values[Power]==Balanced);});
        Test("Power rejected outside gaming",()=>Check(!SafetyValidator.Shape(New(Power),false)));
        Test("Gaming and streaming settings isolated",()=>Check(!SafetyValidator.Shape(New(Startup),true)&&SafetyValidator.Shape(New(Menu),true)));
        Test("Automatic gaming disabled by default",()=>Check(!new Options().Automatic&&new GamingModeManager().Observe(false,true,false,false)==GameAction.None));
        Test("Game edge activation and last game exit",()=>{GamingModeManager g=new();Check(g.Observe(true,true,false,false)==GameAction.Start);Check(g.Observe(true,true,false,true)==GameAction.None);Check(g.Observe(true,false,true,true)==GameAction.None);Check(g.Observe(true,false,false,true)==GameAction.Restore);});
        Test("Manual override suppresses repeat",()=>{GamingModeManager g=new();g.Observe(true,true,false,false);g.ManualStop();Check(g.Observe(true,true,false,false)==GameAction.None);});
        Test("Verified encrypted backup and recovery",()=>{
            BackupManager b=new(Sandbox);
            var s=Batch(Startup);s.Changes[0].Result="Writing";b.Save(s);
            Check(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Directory.GetFiles(Sandbox,"*.kopt").Single())).Contains(Original));
            var r=b.Load().Single();Check(r.Pending&&r.Changes[0].Before==Original);
            Model m=new();m.Values[Startup]=StartupManager.Missing;m.Restore(r);Check(m.Values[Startup]==Original&&!r.Pending);
        });
        Test("Invalid backup isolated",()=>{var b=new BackupManager(Sandbox);File.WriteAllText(Path.Combine(Sandbox,"bad.kopt"),"invalid");b.Load();Check(b.Blocked&&b.Errors.Count>0);});
        Test("Preference round trip",()=>{BackupManager b=new(Sandbox);b.SaveOptions(new(){Games=[app.Path]});Check(b.LoadOptions().Games.Single()==app.Path);});
        Test("Failed backup blocks writes",()=>{Model m=new(){BadBackup=true};Throws(()=>m.Engine.Execute(Batch(Animation),false,default));Check(m.Writes==0&&!m.Point);});
        Test("Invalid encrypted target blocked",()=>{
            var b=new BackupManager(Path.Combine(Sandbox,"sub"));
            b.Save(Batch(new Target(Kind.Startup,"SecurityHealth")));
            Check(b.Load().Count==0&&b.Blocked);
        });
        Test("Restore interrupted midway is idempotent",()=>{
            var s=Batch(Menu);s.Changes.Single().Result="Restoring";
            Model m=new();m.Restore(s);Check(!s.Pending&&m.Values[Menu]=="On");
        });
        Test("Recovery after permission failure",()=>{
            var s=Batch(Menu);Model m=new();m.Engine.Execute(s,false,default);m.Denied=Menu;
            m.Restore(s);Check(s.Pending&&s.Changes.Single().Result=="Restore pending");
            m.Denied=null;m.Restore(s);Check(!s.Pending);
        });
        Test("Duplicate targets rejected",()=>{Model m=new();Throws(()=>m.Engine.Execute(Batch(Menu,Menu),false,default));Check(m.Writes==0);});
        Test("Preserve replaced registration",()=>{
            var s=Batch(Startup);Model m=new();m.Engine.Execute(s,false,default);m.Values[Startup]="changed";
            m.Restore(s);Check(m.Values[Startup]=="changed"&&s.Pending);
        });
        Test("Mixed captures rejected",()=>{
            string path=Path.Combine(Sandbox,"mixed.csv");
            File.WriteAllLines(path,new[]{"Application,FrameTime,SwapChainAddress"}.Concat(Enumerable.Repeat("a.exe,20,1",600)).Append("a.exe,20,2"));
            Throws(()=>Benchmark.Read(path,default));
        });
        Test("Dry run",()=>{Model m=new();m.Engine.Execute(Batch(Animation),true,default);Check(m.Writes==0&&!m.Point&&!m.Intent);});
        Test("Permission denied",()=>{Model m=new(){Denied=Animation};var s=Batch(Animation);m.Engine.Execute(s,false,default);Check(!s.Pending&&m.Writes==0&&m.Steps.Last().Failed==1);});
        Test("Cancellation before mutation",()=>{Model m=new();var c=new CancellationTokenSource();m.OnSave=()=>{if(m.Intent)c.Cancel();};m.Engine.Execute(Batch(Animation),false,c.Token);Check(m.Writes==0);});
        Test("Independent partial failure with rollback",()=>{Model m=new(){Fail=Menu};var s=Batch(Menu,Animation);m.Engine.Execute(s,false,default);Check(m.Values[Menu]=="On"&&m.Values[Animation]=="Off"&&m.Steps.Last().Failed==1);});
        Test("Idempotent repeated optimization",()=>{Model m=new();var s=Batch(Animation);m.Engine.Execute(s,false,default);m.Engine.Execute(Batch(Animation),false,default);Check(m.Writes==1);m.Restore(s);m.Restore(s);Check(m.Values[Animation]=="On");});
        Test("Preserve newer user power value",()=>{Model m=new();var s=Batch(Power);m.Engine.Execute(s,false,default);m.Values[Power]="Other";m.Restore(s);Check(m.Values[Power]=="Other"&&s.Changes[0].Result=="Conflict");});
        Test("Change just before write preserved",()=>{Model m=new();m.OnSave=()=>{if(m.Intent)m.Values[Animation]="Off";};m.Engine.Execute(Batch(Animation),false,default);Check(m.Writes==0&&m.Values[Animation]=="Off");});
        Test("Nested operation blocked",()=>{Model m=new();var engine=m.Engine;bool rejected=false;m.OnSave=()=>{try{engine.Execute(Batch(Menu),true,default);}catch{rejected=true;}};engine.Execute(Batch(Animation),false,default);Check(rejected);});
        Test("Real step totals",()=>{Model m=new();m.Engine.Execute(Batch(Animation,Menu),false,default);Check(m.Steps.Last() is {Total:2,Done:2,Success:2});});
        Test("Cleanup rejects personal and nested files",()=>Check(!CleanupManager.Matches(Path.Combine(Local,@"Temp\app\game.exe.123.dmp"))&&!CleanupManager.Matches(Path.Combine(Local,@"Temp\notes.txt"))));
        Test("Locked file skipped",()=>{
            string file=Path.Combine(Sandbox,"test.exe.123.dmp");File.WriteAllText(file,"MDMP");using var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None);
            Throws(()=>CleanupManager.OpenForInspection(file));Throws(()=>CleanupManager.Read(file));Check(File.Exists(file));
        });
        Test("Benchmark timing and compatibility",()=>{
            string path=Path.Combine(Sandbox,"timing.csv");File.WriteAllLines(path,new[]{"Application,MsBetweenPresents"}.Concat(Enumerable.Repeat("test.exe,20",600)));
            var b=Benchmark.Read(path,default);Check(b.Low==50&&b.Fps==50&&b.Spikes==0&&b.Matches(b)&&!b.Matches(b with{Application="other"})&&!b.Matches(b with{Seconds=30}));
        });
        Test("PID reuse discarded",()=>Check(SystemScanner.Usage(app,new(){{3,app with{Start=2}}},1)==null));
        Test("Closing without a game cannot restore all",()=>{
            var safe=Batch(Startup);safe.Changes.Single().Result="Applied";
            Throws(()=>RestoreSelection.Select([safe],null,null,false,true));
            Throws(()=>RestoreSelection.Select([safe],null,null,true,false));
            Throws(()=>RestoreSelection.Select([safe],safe,null,true,false));
            Check(RestoreSelection.Select([safe],null,null,false,false).Count==1);
        });
        Test("Automatic exit leaves conflicts and persistent changes alone",()=>{
            var safe=Batch(Startup);safe.Changes.Single().Result="Applied";
            var active=Batch(Power,Animation);active.Changes[0].Result="Conflict";active.Changes[1].Result="Applied";
            var pick=RestoreSelection.Select([safe,active],active,null,true,false);
            Check(pick.Count==1&&pick[0].c.Target==Animation);
        });
        Test("Battery recovery isolates temporary power",()=>{
            var s=Batch(Power,Animation);Model m=new();m.Engine.Execute(s,false,default);
            Check(GamingModeManager.PlanToRestore(s,true)==null);
            var c=GamingModeManager.PlanToRestore(s,false)!;
            m.Engine.Restore([(s,c)],default);
            Check(m.Values[Power]==Balanced&&m.Values[Animation]=="Off"&&s.Pending&&GamingModeManager.PlanToRestore(s,false)==null);
        });
        Test("No battery retry loop after conflict",()=>{
            var s=Batch(Power);s.Changes.Single().Result="Conflict";
            Check(GamingModeManager.PlanToRestore(s,false)==null);
        });
        Test("Manual restarts can observe exit",()=>{
            var w=new GamingModeManager();w.Observe(true,true,false,false);w.ManualStop();w.ManualStart(true);
            Check(w.Observe(false,false,false,true)==GameAction.Restore);
        });
        Test("Keep current closes conflict without writing",()=>{
            Model m=new();var s=Batch(Power);m.Engine.Execute(s,false,default);m.Values[Power]="Other";m.Restore(s);
            m.Engine.KeepNewer(s,s.Changes.Single());m.Restore(s);
            Check(m.Writes==1&&!s.Pending&&s.Changes.Single().Retired&&m.Values[Power]=="Other");
        });
        Test("Cannot retire ordinary change",()=>{
            Model m=new();var s=Batch(Power);m.Engine.Execute(s,false,default);Throws(()=>m.Engine.KeepNewer(s,s.Changes.Single()));Check(s.Pending);
        });
        Test("Retirement rejects changed conflict",()=>{
            Model m=new();var s=Batch(Power);m.Engine.Execute(s,false,default);m.Values[Power]="Other";m.Restore(s);
            m.Values[Power]=PowerPlanManager.High;Throws(()=>m.Engine.KeepNewer(s,s.Changes.Single()));Check(s.Pending);
        });
        Test("Failed conflict save retains rollback",()=>{
            Model m=new();var s=Batch(Power);m.Engine.Execute(s,false,default);m.Values[Power]="Other";m.Restore(s);
            m.BadBackup=true;Throws(()=>m.Engine.KeepNewer(s,s.Changes.Single()));Check(s.Pending&&!s.Changes.Single().Retired);
        });
        Test("Foreground switches and reused PID excluded",()=>{
            var data=new BackgroundSamples();var before=new Dictionary<int,Sample>{{3,app}};
            Check(data.Add(before,before,1,7,9)==null&&data.Add(before,before,1,3,3)==null);
            Check(data.Add(before,new(){{3,app with{Start=2}}},1,9,9)==null&&data.Intervals==0);
        });
        Test("Background contribution normalized over stable samples",()=>{
            var data=new BackgroundSamples();var first=new Dictionary<int,Sample>{{3,app}};
            var next=new Dictionary<int,Sample>{{3,app with{Cpu=app.Cpu+100000L*Environment.ProcessorCount}}};
            Check(data.Add(first,next,1,9,9)==1&&data.Add(next,next,1,9,9)==0);
            Check(data.Intervals==2&&data.Top().Single().Cpu==0.5);
        });
        Test("Equal CPU contribution distinguishes one burst from repeat activity",()=>{
            BackgroundSamples data=new();
            Dictionary<int,Sample> Pair(int a,int b)=>new(){
                {3,app with{Cpu=a*100000L*Environment.ProcessorCount}},
                {5,app with{Id=5,Cpu=b*100000L*Environment.ProcessorCount}}};
            data.Add(Pair(0,0),Pair(0,2),1,7,7);
            data.Add(Pair(0,2),Pair(6,4),1,7,7);
            data.Add(Pair(6,4),Pair(6,6),1,7,7);
            var results=data.Top();
            Check(results.Single(c=>c.Pid==3) is {Peak:6,Active:1,Observed:3,Cpu:2});
            Check(results.Single(c=>c.Pid==5) is {Peak:2,Active:3,Observed:3,Cpu:2});
        });
        Test("Peak and activity exclude a changed foreground and reused process ID",()=>{
            BackgroundSamples data=new();
            var first=new Dictionary<int,Sample>{{3,app}};
            var last=new Dictionary<int,Sample>{{3,app with{Cpu=app.Cpu+100000L*Environment.ProcessorCount}}};
            data.Add(first,last,1,7,9);
            data.Add(first,new(){{3,app with{Start=2}}},1,7,7);
            data.Add(first,last,1,7,7);
            Check(data.Top().Single() is {Active:1,Observed:1,Peak:1});
        });
        Test("An unobserved interval never appears as idle activity",()=>{
            BackgroundSamples data=new();
            var first=new Dictionary<int,Sample>{{3,app}};
            var last=new Dictionary<int,Sample>{{3,app with{Cpu=app.Cpu+100000L*Environment.ProcessorCount}}};
            data.Add(first,last,1,7,7);
            var other=new Dictionary<int,Sample>{{5,app with{Id=5}}};
            data.Add(other,other,1,7,7);
            Check(data.Intervals==2&&data.Top().Single() is {Active:1,Observed:1,Peak:1,Cpu:0.5});
        });
        Test("Missing readings have no delta",()=>Check(Comparison.Delta(null,2)=="—"&&Comparison.Delta(4,null)=="—"));
        Test("Signed memory and count changes",()=>Check(Comparison.Delta(4,2,"","0")=="−2"&&Comparison.Delta(100,2048,"bytes").StartsWith("+")));
        Test("New baseline clears stale comparison",()=>{
            var pair=new Comparison();Reading r=new(DateTimeOffset.Now,new(5,1,12,30,4,50,6),[],10);
            Throws(()=>pair.Record(false,r));pair.Record(true,r);pair.Record(false,r);Check(pair.B!=null);
            pair.Record(true,r);Check(pair.A==r&&pair.B==null);
        });
        Test("All startup rules reject command extensions and wrong signers",()=>{
            Check(StartupRule.Rules.Length==StartupRule.Rules.Select(r=>r.Name).Distinct().Count());
            foreach(var r in StartupRule.Rules){
                var accepted="\""+r.Path+"\""+r.Args.First();
                Check(StartupManager.Parse(r.Name,accepted)==r.Path&&StartupManager.Parse(r.Name,accepted+" --update")==null);
                Check(!r.Accepts("Unrecognized",new(),false)&&!r.Accepts(null,new(),false));
                Check(!r.Accepts(r.Publishers[0],new(){Games=[r.Path]},false)&&!r.Accepts(r.Publishers[0],new(){Protected=[r.Path]},false));
                Check(r.Accepts(r.Publishers[0],new(),false));
            }
        });
        Test("Browser assistant and main executable are distinct",()=>{
            var rule=StartupRule.Find("Opera GX Stable")!;
            var helper=StartupRule.Find("Opera GX Browser Assistant")!;
            Check(!rule.Matches("\""+helper.Path+"\" --autostart")&&!helper.Matches("\""+rule.Path+"\" --autostart"));
            Check(!helper.Matches("\""+helper.Path+"\" --update")&&!StartupManager.AllowedName("Opera scheduled Autoupdate"));
        });
        Test("Overlay, launcher and sync registrations rejected",()=>{
            foreach(var name in new[]{"Discord","EpicGamesLauncher","OneDrive","Steam","NVIDIA App","OBS Studio","Logitech G HUB","Razer Synapse"})
                Check(!StartupManager.AllowedName(name));
        });
        Test("Startup observations aggregate exact paths only",()=>{
            var row=new StartupItem("App","Test",app.Path,"—","Registered","Keep","Unknown");
            var one=new ProcessRow("test",100,"Unknown",1,500,200,0,"—",app.Path,"");
            var captured=row.WithActivity([one,one with{PID=101},one with{PID=102,Path=app.Path+".exe"}]);
            Check(captured.Observed.StartsWith("2 running")&&captured.Impact=="Unmeasured"&&!captured.Eligible);
        });
        Test("Legacy selections migrate once",()=>{
            var o=new Options{Animations=true,Menus=true,PerformancePlan=true,TemporaryAnimations=true};
            o.Upgrade();o.Upgrade();o.Validate();
            Check(o.CustomEffects.Count==2&&o.SelectedGame.PerformancePlan&&o.SelectedGame.Effects.SequenceEqual([Kind.Animation]));
        });
        Test("Gaming and streaming settings are independent",()=>{
            Options o=new();o.SelectedGame.Effects.Add(Kind.Combo);o.SelectedGame.PauseCharts=true;
            o.Streaming=true;Check(!o.SelectedGame.PauseCharts&&o.SelectedGame.Effects.Count==0);
            o.SelectedGame.PerformancePlan=true;o.Streaming=false;Check(!o.SelectedGame.PerformancePlan&&o.SelectedGame.PauseCharts);
        });
        Test("Reject unlisted custom settings",()=>{
            Throws(()=>new Options{CustomEffects=[(Kind)789]}.Validate());
            Throws(()=>new Options{Play=new(){Effects=[Kind.Power]}}.Validate());
            Throws(()=>new Options{Broadcast=new(){Effects=[Kind.Startup]}}.Validate());
            Throws(()=>new Options{CustomEffects=[Kind.Animation,Kind.Animation]}.Validate());
        });
        Test("Each effect journals and rolls back in both modes",()=>{
            foreach(bool game in new[]{true,false}){
                var targets=Effect.All.Select(e=>new Target(e.Id)).ToArray();
                var s=Batch(targets) with{Gaming=game};
                Model m=new();foreach(var target in targets)m.Values[target]="On";
                m.Engine.Execute(s,false,default);Check(m.Writes==targets.Length&&targets.All(x=>m.Values[x]=="Off"));
                m.Restore(s);Check(!s.Pending&&targets.All(x=>m.Values[x]=="On"));
            }
        });
        Test("Dashboard suspension and recovery affect only the test process",()=>{
            var o=new Options();o.SelectedGame.PauseCharts=true;
            var session=Planner.Build(o,true,false,[],_=>{});
            Check(session.Changes.Count==1&&session.Changes[0].Target.Kind==Kind.Sampling);
            bool point=false;
            var engine=new OptimizationEngine(new Model(),tg=>new WindowsOptimization(tg,o,true),()=>{point=true;return "";},new(_=>{},_=>{}));
            engine.Execute(session,false,default);Check(DashboardSampling.Paused&&!point);
            engine.Restore([(session,session.Changes[0])],default);Check(!DashboardSampling.Paused&&!session.Pending);
        });
        Test("Custom profile can exclude approved startup",()=>{
            var plan=Planner.Build(new Options{IncludeStartup=false,Startup=["Spotify"]},false,true,[],_=>throw new Exception());
            Check(plan.Changes.Count==0);
        });
        Test("Cleanup rejects malformed report names",()=>{
            var temp=Path.Combine(Local,"Temp");
            Check(!CleanupManager.Matches(Path.Combine(temp,"WER."+new string('-',36)+".tmp.txt")));
            Check(CleanupManager.Matches(Path.Combine(temp,"WER1234.tmp.mdmp")));
            Check(!CleanupManager.Matches(Path.Combine(temp,"WER1234.tmp.txt")));
            Check(CleanupManager.Matches(Path.Combine(temp,$"WER.{Guid.NewGuid():D}.tmp.WERInternalRequest.xml")));
        });
        var sampleRow=new ProcessRow("app",51,"Unknown",1.25,200,125,30,"Test Publisher",app.Path,"");
        var entry=new StartupItem("App","User Run",app.Path,"Test Publisher","Registered","Keep","Unknown");
        var other=Path.Combine(Sandbox,"sub","test.exe");
        Test("Application totals use full path, never name alone",()=>{
            var groups=AppUsage.Group([sampleRow,sampleRow with{PID=52,Path=app.Path.ToUpperInvariant()},sampleRow with{PID=53,Path=other}],[entry]);
            Check(groups.Count==2&&groups[0] is {Count:2,Cpu:2.5,Private:250,Io:60,Registrations:1}&&groups[1].Registrations==0);
        });
        Test("Partial application metrics are unavailable",()=>{
            var group=AppUsage.Group([sampleRow,sampleRow with{PID=52,Cpu=null,Private=null,Io=null,Category="Protected",Publisher="—"}],[]).Single();
            Check(group.Cpu==null&&group.Private==null&&group.Io==null&&group.Groups.Contains("Protected")&&group.Publisher=="Mixed");
        });
        Test("Unresolved paths excluded from application totals",()=>Check(AppUsage.Group([sampleRow with{Path=""},sampleRow with{Path="test.exe"}],[]).Count==0));
        Test("Startup search and eligibility gates stay independent",()=>{
            Check(entry.MatchesFilter(" PUBLISHER ",false)&&entry.MatchesFilter("run",false)&&entry.MatchesFilter(app.Path,false));
            Check(!entry.MatchesFilter("App",true)&&!entry.MatchesFilter("ZZZ-unmatched",false)&&(entry with{Eligible=true}).MatchesFilter("",true));
        });
        Test("Protection immediately revokes stale approval",()=>{
            foreach(bool game in new[]{true,false}){
                var path=StartupRule.Find("Spotify")!.Path;
                var o=new Options{Startup=["Spotify","Zoom"]};
                o.AddProtectedPath(path,game);
                Check(o.Startup.SequenceEqual(["Zoom"])&&!(entry with{Eligible=true,Path=path}).WithProtection(o).Eligible);
            }
        });
        Test("Older preferences discard protected approvals on load",()=>{
            var o=new Options{Protected=[StartupRule.Find("Zoom")!.Path],Startup=["Zoom"]};
            o.Upgrade();Check(o.Startup.Count==0);
        });
        Test("Per-game profile overrides preserve manual selection",()=>{
            var o=new Options{Games=[app.Path,other],GameProfiles={{app.Path,true}},Broadcast=new(){PauseCharts=true}};
            var selected=o.ForRunningGames(new HashSet<string>{app.Path});
            Check(selected.Streaming&&selected.SelectedGame.PauseCharts&&!o.Streaming&&!o.SelectedGame.PauseCharts);
            Check(!o.ForRunningGames(new HashSet<string>{other}).Streaming);
            var planned=Planner.Build(selected,true,false,[],_=>throw new Exception());
            Check(planned.Profile=="Gaming + Streaming"&&planned.Changes.Single().Target.Kind==Kind.Sampling);
        });
        Test("First listed active game wins without trusting filenames",()=>{
            var o=new Options{Games=[other,app.Path],Streaming=true,GameProfiles={{other,false}}};
            Check(!o.ForRunningGames(new HashSet<string>{app.Path,other}).Streaming);
            Throws(()=>o.ForRunningGames(new HashSet<string>{"test.exe"}));
        });
        Test("Game bindings encrypted round trip",()=>{
            BackupManager b=new(Sandbox);
            b.SaveOptions(new(){Games=[app.Path],GameProfiles={{app.Path,true}}});
            Check(b.LoadOptions().GameProfiles[app.Path]);
        });
        Test("Duplicate or unlisted game assignments rejected",()=>{
            Throws(()=>new Options{Games=[app.Path,app.Path.ToUpperInvariant()]}.Validate());
            Throws(()=>new Options{Games=[other],GameProfiles={{app.Path,true}}}.Validate());
        });
        Test("Invalid sample times and reset I/O counters rejected",()=>{
            Check(SystemScanner.Usage(app,new(){{app.Id,app}},0)==null&&SystemScanner.IoRate(app,app,double.NaN)==null);
            Check(SystemScanner.IoRate(app,app with{Io=500},3)==null&&SystemScanner.IoRate(app,app with{Start=8},3)==null);
            Check(SystemScanner.IoRate(app with{Io=7},app,3)==2);
        });
        Test("CPU identity fallback needs no vendor name",()=>{
            Check(Compatibility.Processor(null,null,4)=="4 logical processors");
            Check(Compatibility.Processor(" Intel CPU ","GenuineIntel",8)=="Intel CPU • GenuineIntel");
            Check(Compatibility.Processor("Other CPU","",12)=="Other CPU");
        });
        Test("Multi-adapter primary data takes priority",()=>{
            Check(Compatibility.Graphics(["Integrated","Discrete","discrete"],()=>["Other"])=="Integrated / Discrete");
        });
        Test("Missing WMI graphics uses active display fallback",()=>{
            Check(Compatibility.Graphics([" "],()=>[" Display adapter ","DISPLAY ADAPTER"])=="Display adapter");
            Check(Compatibility.Graphics([],()=>throw new UnauthorizedAccessException())=="Unavailable");
        });
        Test("Unmeasured compatibility data is distinct from missing counters",()=>{
            Check(Compatibility.Report(null,null,false,150).Contains("GPU not sampled"));
            var sample=new Live(3,100,80,null,null,null,null,14,null);
            string summary=Compatibility.Report(sample,null,false,150);
            Check(summary.Contains("GPU unavailable")&&summary.Contains("Disk unavailable")&&summary.Contains("150%"));
        });
        Test("Compatibility report excludes all inventory strings",()=>{
            var inventory=new ScanReport(new("PRIVATE","PRIVATE","PRIVATE","PRIVATE","PRIVATE","PRIVATE","PRIVATE"),[entry],[sampleRow],["PRIVATE"],["PRIVATE"]);
            var text=Compatibility.Report(null,inventory,true,100);
            Check(!text.Contains("PRIVATE")&&!text.Contains(app.Path)&&!text.Contains(sampleRow.Publisher)&&text.Contains("partial"));
        });
        Test("Commit page conversion and invalid input",()=>{
            Check(CommitSample.FromPages(3,10,4096)==new CommitSample(12288,40960));
            Check(CommitSample.FromPages(5,4,4096)==null&&CommitSample.FromPages(2,3,0)==null&&CommitSample.FromPages(0,0,4096)==null);
        });
        var ramRow=app with{Private=512,Ram=1024};
        var ramData=new RamResult(DateTimeOffset.Now,new(null,1024,512,null,null,null,null,1,null),512,500,0,0,null,null,[],0);
        Test("Private RAM aggregation never infers missing counters",()=>{
            var rows=RamResult.Group([ramRow,ramRow with{Id=6,Private=null},ramRow with{Id=8,Path=other,Private=2048}],null);
            Check(rows.Count==0);
            Check(RamResult.Group([ramRow with{Path=""}],null).Count==0);
        });
        Test("Private RAM deltas compare applications by path",()=>{
            var old=ramData with{Apps=RamResult.Group([ramRow,ramRow with{Id=6}],null)};
            var current=RamResult.Group([ramRow with{Id=12,Path=app.Path.ToUpperInvariant()},ramRow with{Path=other}],old);
            Check(current.Single(a=>Same(a.Path,app.Path)).Change==-512&&current.Single(a=>a.Path==other).Change==null);
        });
        Test("Memory pressure requires a real signal",()=>{
            Check(ramData.Pressure.Contains("unavailable"));
            Check((ramData with{Signals=9}).Pressure.Contains("No low-memory"));
            Check((ramData with{Signals=9,LowSignals=3}).Pressure.Contains("3 of 9"));
        });
        Test("Cancelled RAM check does not start collection",()=>{
            int calls=0;
            Throws(()=>RamResult.Take(null,new(_=>calls++,_=>calls++),new CancellationToken(true)));
            Check(calls==0);
        });
        Test("Discarding comparisons drops both readings",()=>{
            var m=new Comparison();Reading a=new(DateTimeOffset.Now,new(5,1,1,1,1,1,1),[],1);
            m.Record(true,a);m.Record(false,a);m.Clear();Check(m.A==null&&m.B==null);
        });
        Test("Sampling stops when idle and never delays game checks",()=>{
            Check(MainWindow.PollSeconds(false,false,false)==0&&MainWindow.PollSeconds(false,true,true)==2);
            Check(MainWindow.PollSeconds(true,true,false)==6&&MainWindow.PollSeconds(true,true,true)==2&&MainWindow.PollSeconds(true,false,false)==2);
        });
        Test("Reduced polling preference round trip",()=>{
            var folder=Path.Combine(Sandbox,"polling");
            BackupManager b=new(folder);Check(!b.LoadOptions().SlowDashboard);
            b.SaveOptions(new(){SlowDashboard=true});Check(b.LoadOptions().SlowDashboard);
        });
        string suffix=new string('A',32);
        Test("Browser registration requires exact suffix, executable, arguments and signer",()=>{
            foreach(var prefix in new[]{"GoogleChrome","MicrosoftEdge","BraveBrowser"}){
                string n=prefix+"AutoLaunch_"+suffix;
                var rule=StartupRule.Find(n)!;
                var cmd="\""+rule.Path+"\" --no-startup-window";
                Check(rule.Matches(cmd)&&rule.Matches(cmd+" /prefetch:5")&&!rule.Matches(cmd+" --update"));
                Check(!rule.Matches("\""+app.Path+"\" --no-startup-window")&&!rule.Matches("\""+rule.Path+"\""));
                Check(!rule.Accepts("Other publisher",new(),false)&&!rule.Accepts(rule.Publishers[0],new(){Protected=[rule.Path]},false));
                Check(!StartupManager.AllowedName(n+"a")&&!StartupManager.AllowedName(n[..^1]+"z")&&!StartupManager.AllowedName(n[..^1]));
                Check(!StartupManager.AllowedName(prefix+"Update_"+suffix));
            }
        });
        Test("Browser policies and unreadable policy state block changes",()=>{
            var rule=StartupRule.Find("MicrosoftEdgeAutoLaunch_"+suffix)!;
            Check(rule.Unmanaged((_,_)=>false)&&!rule.Unmanaged((_,_)=>true)&&!rule.Unmanaged((_,_)=>throw new UnauthorizedAccessException()));
        });
        Test("Case variant duplicate startup approvals rejected",()=>{
            string key="GoogleChromeAutoLaunch_";
            Throws(()=>new Options{Startup=[key+suffix,key+suffix.ToLowerInvariant()]}.Validate());
        });
        Test("Browser startup dry run and exact rollback",()=>{
            string name="GoogleChromeAutoLaunch_"+suffix;
            Target tg=new(Kind.Startup,name);
            string cmd="\""+StartupRule.Find(name)!.Path+"\" --no-startup-window /prefetch:5";
            var s=Batch(tg);s.Changes[0]=s.Changes[0] with{Before=cmd};
            Model m=new();m.Values[tg]=cmd;m.Engine.Execute(s,true,default);
            Check(m.Writes==0);m.Engine.Execute(s,false,default);Check(m.Values[tg]==StartupManager.Missing);
            m.Restore(s);Check(!s.Pending&&m.Values[tg]==cmd);
        });
        Test("Manual catalog has unique entries and fixed Windows pages",()=>{
            var items=GamingCatalog.Overlays.Concat(GamingCatalog.Windows).Concat(GamingCatalog.Presets).ToList();
            Check(items.Count==Enum.GetValues<GameOption>().Length&&items.Select(x=>x.Key).Distinct().Count()==items.Count);
            Check(items.All(x=>x.Steps.Length>0&&x.Cost.Length>0&&x.Benefit.Length>0));
            Check(!GamingCatalog.IsSetting("")&&!GamingCatalog.IsSetting("file:///C:/test.exe")&&!GamingCatalog.IsSetting("ms-settings:untrusted"));
            Check(GamingCatalog.IsSetting("ms-settings:gaming-gamebar")&&GamingCatalog.IsSetting("ms-settings:gaming-gamedvr"));
        });
        Test("Manual catalog never applies overlay or Windows choices",()=>{
            Check(GamingCatalog.Overlays.Concat(GamingCatalog.Windows).All(x=>x.Preset==ManualPreset.None));
            Check(Planner.Build(new(),true,false,[],_=>{}).Changes.Count==0);
            Throws(()=>Planner.Build(new(),false,false,[],_=>{},ManualPreset.Quiet));
            Throws(()=>Planner.Build(new(),true,false,[],_=>{},(ManualPreset)99));
        });
        Test("Client evidence requires both publisher and path",()=>{
            var steam=sampleRow with{Path=Path.Combine(Sandbox,"Steam","steam.exe"),Publisher="Valve Corp."};
            Check(GamingCatalog.Identify(steam)=="Steam");
            Check(GamingCatalog.Identify(steam with{Publisher="—"})==null);
            Check(GamingCatalog.Identify(steam with{Path=Path.Combine(Sandbox,"other","steam.exe")})==null);
            Check(GamingCatalog.Identify(steam with{Path=Path.Combine(Sandbox,"nvcontainer.exe"),Publisher="NVIDIA Corporation"})==null);
        });
        Test("EcoQoS preserves unrelated policies",()=>{
            Check(UtilityEco.Decode(1,0,0)=="System"&&UtilityEco.Decode(1,1,1)=="Eco");
            Throws(()=>UtilityEco.Decode(1,1,0));Throws(()=>UtilityEco.Decode(1,5,5));Throws(()=>UtilityEco.Decode(2,0,0));
        });
        Test("EcoQoS only accepts a typed gaming change for one launch",()=>{
            var c=new Change(Guid.NewGuid(),UtilityEco.ThisLaunch,"System","Eco","test");
            Check(SafetyValidator.Shape(c,true)&&!SafetyValidator.Shape(c,false));
            Check(!SafetyValidator.Shape(c with{Target=new(Kind.Eco,"123")},true)&&!SafetyValidator.Shape(c with{After="High"},true));
        });
        Test("Stale utility policy recovery cannot modify this process",()=>{
            var old=new Target(Kind.Eco,Guid.NewGuid().ToString("N"));
            var c=new Change(Guid.NewGuid(),old,"System","Eco","old"){Result="Applied"};
            var s=new Session(Guid.NewGuid(),"Quiet utility",true,[c]);
            var a=new WindowsOptimization(old,new(),true);
            Throws(()=>a.ValidateSafety(c,true));
            new OptimizationEngine(new Model(),_=>a,()=>throw new Exception(),new(_=>{},_=>{})).Restore([(s,c)],default);
            Check(!s.Pending&&c.Result=="Restored"&&c.Verification=="Original already present");
        });
        Test("Quiet session rollback and no system restore request via fake adapter",()=>{
            var c=new Change(Guid.NewGuid(),UtilityEco.ThisLaunch,"System","Eco","test");
            var s=new Session(Guid.NewGuid(),"Quiet utility",true,[c]);
            Model model=new();model.Values[c.Target]="System";
            model.Engine.Execute(s,false,default);Check(s.Pending&&model.Values[c.Target]=="Eco"&&!model.Point);
            model.Restore(s);Check(!s.Pending&&model.Values[c.Target]=="System");
        });
        Test("Frame deltas include losses and reject invalid baselines",()=>{
            Check(FramePair.Percent(0,20)=="—"&&FramePair.Percent(double.NaN,10)=="—");
            Check(FramePair.Percent(50,60).StartsWith("+20")&&FramePair.Percent(100,96).StartsWith("-4"));
        });
        if(args.Contains("--read-only"))ReadOnly(args.Contains("--screenshots"));
        Console.WriteLine($"{passed} passed, {failed} failed");return failed>0?1:0;
    }
    static void ReadOnly(bool screenshots){
        var progress=new ProgressReporter(_=>{},_=>{});
        ScanReport? report=null;Live? snapshot=null;
        Test("Read-only scanner",()=>{
            report=Task.Run(()=>SystemScanner.Scan(new(),progress,default)).GetAwaiter().GetResult();
            Console.WriteLine($"Processes {report.Processes.Count}, signed {report.Processes.Count(x=>x.Publisher!="—")}, private WS {report.Processes.Count(x=>x.Private!=null)}, startup {report.Startup.Count}, tasks {report.Startup.Count(x=>x.Source=="Boot / logon")}, services {report.Services.Count}, warnings {report.Warnings.Count}");
            foreach(var warning in report.Warnings.Distinct().Take(5))Console.WriteLine(warning);
            Check(report.Processes.Any(r=>r.PID==Environment.ProcessId));
            Check(report.Processes.Any(r=>r.Private>0)&&report.Services.Count>0&&!string.IsNullOrWhiteSpace(report.Device.GPU));
            Check(report.Processes.All(r=>r.Private==null||r.Private<=r.Ram));
        });
        Test("Display adapter fallback can be queried",()=>{
            var displays=Compatibility.Displays();
            Console.WriteLine("Active display entries "+displays.Length);
            Check(displays.Length<=64&&displays.All(x=>x!=null));
        });
        Test("Native counters",()=>{using var monitor=new PerformanceMonitor();Thread.Sleep(1200);snapshot=monitor.Read();Console.WriteLine($"CPU {snapshot.Cpu.HasValue} GPU {snapshot.Gpu.HasValue} disk {snapshot.Disk.HasValue} standby {snapshot.Standby.HasValue}");Check(snapshot.Total>0&&snapshot.Cpu!=null);});
        Test("Read existing schemes",()=>Check(PowerPlanManager.Plans().ContainsKey(PowerPlanManager.Current())));
        Test("Current process path detection",()=>Check(SystemScanner.Playing([Environment.ProcessPath!],out _)));
        Test("Client identity uses a limited query and rejects a different path",()=>{
            Check(SystemScanner.MatchesPath(Environment.ProcessId,Environment.ProcessPath!)&&!SystemScanner.MatchesPath(Environment.ProcessId,Path.Combine(Sandbox,"other.exe")));
        });
        Test("Read-only manual session target isolation",()=>{
            var o=new Options{Startup=["Spotify"],Play=new(){PerformancePlan=true,Effects=[Kind.Menu]}};
            List<string> notes=[];
            foreach(var preset in new[]{ManualPreset.Quiet,ManualPreset.Power,ManualPreset.Both}){
                var s=Planner.Build(o,true,false,[],notes.Add,preset);
                Check(s.Changes.All(c=>SafetyValidator.Shape(c,true)&&c.Target.Kind is Kind.Eco or Kind.Sampling or Kind.Power));
                if(preset==ManualPreset.Quiet)Check(s.Changes.Any(c=>c.Target.Kind==Kind.Sampling)&&s.Changes.All(c=>c.Target.Kind!=Kind.Power));
                if(preset==ManualPreset.Power)Check(s.Changes.All(c=>c.Target.Kind==Kind.Power));
                var e=new OptimizationEngine(new Model(),t=>new WindowsOptimization(t,o,true),()=>throw new Exception(),progress);
                e.Execute(s,true,default);Check(!s.Pending);
            }
            Console.WriteLine("Utility policy read: "+TryRead(()=>UtilityEco.Read(UtilityEco.ThisLaunch),"Unsupported or custom"));
            Check(o.Play.PerformancePlan&&o.Play.Effects.Count==1&&!o.Play.PauseCharts);
        });
        Test("Native animation read",()=>Check(new WindowsOptimization(Animation,new(),false).GetCurrentState() is "On" or "Off"));
        Test("Native reads for every desktop effect",()=>{
            foreach(var effect in Effect.All){string value=effect.Read();Console.WriteLine(effect.Label+" = "+value);Check(value is "On" or "Off");}
        });
        Test("All eligible startup rows pass dry run only",()=>{
            var approved=report!.Startup.Where(r=>r.Eligible).Select(r=>r.Name).ToList();
            var o=new Options{Startup=approved};
            var s=Planner.Build(o,false,false,[],_=>{});
            Console.WriteLine($"Eligible startup entries {approved.Count}, preview {s.Changes.Count}");
            Check(s.Changes.Count==approved.Count);
            var engine=new OptimizationEngine(new Model(),tg=>new WindowsOptimization(tg,o,false),()=>throw new Exception(),progress);
            engine.Execute(s,true,default);Check(!s.Pending);
        });
        Test("Actual dry-run planner",()=>{var s=Planner.Build(new(){Animations=true,Menus=true},false,true,[],_=>{});var engine=new OptimizationEngine(new Model(),t=>new WindowsOptimization(t,new(),false),()=>throw new Exception(),progress);engine.Execute(s,true,default);Check(!s.Pending);});
        Test("Multiple game paths exact matching",()=>{
            var current=Environment.ProcessPath!;
            var alternative=Path.Combine(Sandbox,Path.GetFileName(current));
            Check(!SystemScanner.Playing([alternative],out _));
            Check(SystemScanner.Playing([Path.Combine(Sandbox,"other.exe"),alternative,current],out _));
        });
        Reading ReadSample(){
            var bg=new BackgroundSamples();
            var m=Measurement.Take(progress,"Sample",default,bg,true);Check(m.Cpu!=null&&m.Available>0&&m.Processes>0);
            Check(m.Gpu==null||m.Gpu is >=0 and <=100);
            return new(DateTimeOffset.Now,m,bg.Top(),bg.Intervals);
        }
        Reading? first=null,second=null;
        Test("Live ten-second measurement",()=>first=ReadSample());
        Test("Live follow-up measurement",()=>{second=ReadSample();Check(second.Completed>first!.Completed);});
        RamResult? memory=null;
        Test("Ten physical memory samples plus native commit data",()=>{
            List<Step> steps=[];
            memory=RamResult.Take(null,new(steps.Add,_=>{}),default);
            Check(steps.Last().Done==11&&steps.Last().Total==11);
            Check(memory.Commit is {Limit:>0,Used:>0}&&memory.Commit.Limit>=memory.Commit.Used);
            Check(memory.Lowest<=memory.Available&&memory.Available<=memory.Last.Total&&memory.Apps.Count>0);
            Console.WriteLine($"RAM readings {memory.Signals} · Page inputs available {memory.PageInputs.HasValue}");
        });
        Test("Second memory measurement preserves the baseline and compares exact paths",()=>{
            var initial=memory!.Time;
            var next=RamResult.Take(memory,progress,default);
            Check(next.Time>initial&&memory.Time==initial&&memory.Apps.All(a=>a.Change==null));
            Check(next.Apps.Any(a=>a.Change.HasValue));
            foreach(var row in next.Apps){
                var old=memory.Apps.SingleOrDefault(x=>Same(x.Path,row.Path));
                Check(row.Change==row.Bytes-old?.Bytes);
            }
        });
        Test("Offscreen WPF eight pages",()=>{
            var app=new Application();
            var view=new MainWindow(Sandbox,false);
            var dir=Path.Combine(Environment.CurrentDirectory,".build","views");Directory.CreateDirectory(dir);
            Test("Home starts with one accordion and optional startup",()=>{
                var categories=Find<Expander>(view.Body).ToArray();
                Check(categories.Length==5&&categories.All(c=>!c.IsExpanded));
                Check(!Find<Button>(view.Body).Any(b=>AutomationProperties.GetName(b)=="Disable approved"));
                foreach(var category in categories){
                    category.IsExpanded=true;
                    Check(categories.Count(c=>c.IsExpanded)==1);
                }
                categories.Last().IsExpanded=false;
            });
            Test("Click home Dry run twice without a scan or startup approval",()=>{
                var shell=new MainWindow(Path.Combine(Sandbox,"PreviewOnly"),false);
                var initial=Effect.All.Select(e=>e.Read()).ToList();
                foreach(int i in new[]{1,2}){
                    var button=Find<Button>(shell.Body).Single(b=>AutomationProperties.GetName(b)=="Dry run");
                    Check(button.IsEnabled);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var timeout=Stopwatch.StartNew();
                    while(!shell.Body.IsEnabled&&timeout.Elapsed.TotalSeconds<20){
                        shell.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                        Thread.Sleep(5);
                    }
                    Check(shell.Body.IsEnabled&&Find<TextBlock>(shell.Body).Any(b=>b.Text.Contains("Dry run complete.")&&b.Text.Contains("Background CPU")));
                    Check(shell.HasReports);
                    Check(Effect.All.Select(e=>e.Read()).SequenceEqual(initial));
                    Check(!Directory.EnumerateFiles(Path.Combine(Sandbox,"PreviewOnly"),"*.kopt").Any());
                }
                shell.DiscardReports();Check(!shell.HasReports);
                shell.Close();
            });
            Test("Light preview and category navigation work from a blank profile",()=>{
                var shell=new MainWindow(Path.Combine(Sandbox,"LightPreview"),false);
                void Click(string name){
                    var button=Find<Button>(shell.Body).Single(b=>AutomationProperties.GetName(b)==name);
                    Check(button.IsEnabled);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                Find<Expander>(shell.Body).First().IsExpanded=true;
                Click("Preview light");
                var timeout=Stopwatch.StartNew();
                while(!shell.Body.IsEnabled&&timeout.Elapsed.TotalSeconds<10){
                    shell.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                    Thread.Sleep(5);
                }
                Check(shell.Body.IsEnabled&&Find<TextBlock>(shell.Body).Any(b=>b.Text.Contains("Light desktop")&&b.Text.Contains("Dry run complete.")));
                Click("Custom effects");Check(shell.BackButton.Visibility==Visibility.Visible);
                shell.BackButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(Find<Expander>(shell.Body).First().IsExpanded);
                Check(!Directory.EnumerateFiles(Path.Combine(Sandbox,"LightPreview"),"*.kopt").Any());
                shell.Close();
            });
            for(int i=0;i<8;i++){
                var surface=view.RenderForTest(i,report!.Device,snapshot!,report);
                var bitmap=new RenderTargetBitmap(794,568,96,96,PixelFormats.Pbgra32);
                bitmap.Render(surface);
                PngBitmapEncoder encoder=new();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var output=File.Create(Path.Combine(dir,$"page{i}.png"));encoder.Save(output);
            }
            Test("Grouped app view renders real process totals",()=>{
                var surface=view.RenderApps();
                var bitmap=new RenderTargetBitmap(794,568,96,96,PixelFormats.Pbgra32);
                bitmap.Render(surface);PngBitmapEncoder encoder=new();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var output=File.Create(Path.Combine(dir,"page9.png"));encoder.Save(output);
                Check(AppUsage.Group(report!.Processes,report.Startup).Any(row=>Same(row.Path,Environment.ProcessPath)));
            });
            Test("Comparison renders live measurements",()=>{
                var surface=view.RenderComparison(first!,second!);
                var bitmap=new RenderTargetBitmap(794,568,96,96,PixelFormats.Pbgra32);
                bitmap.Render(surface);PngBitmapEncoder encoder=new();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var output=File.Create(Path.Combine(dir,"page8.png"));encoder.Save(output);
            });
            Test("RAM page renders and cached reports can be discarded",()=>{
                var surface=view.RenderRam(memory!);
                var bitmap=new RenderTargetBitmap(794,568,96,96,PixelFormats.Pbgra32);
                bitmap.Render(surface);PngBitmapEncoder encoder=new();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var output=File.Create(Path.Combine(dir,"page10.png"));encoder.Save(output);
                Check(view.HasReports);view.DiscardReports();Check(!view.HasReports);
            });
            Test("Missing optional counters and adapters render offscreen",()=>{
                var reduced=snapshot! with{Gpu=null,Disk=null,Low=null,Standby=null,Cached=null};
                var minimal=report!.Device with{GPU="Unavailable",Chipset="Not identified",Storage="Unavailable",Refresh="Unavailable"};
                foreach(int i in new[]{0,2,6}){
                    var surface=view.RenderForTest(i,minimal,reduced);
                    Check(surface.ActualWidth>0&&surface.ActualHeight>0);
                }
            });
            Test("All gaming guides and quick actions render without applying",()=>{
                foreach(var (tab,length) in new[]{(1,GamingCatalog.Overlays.Length),(2,GamingCatalog.Windows.Length),(3,GamingCatalog.Presets.Length)}){
                    for(int i=length-1;i>=0;i--){
                        var surface=view.RenderControls(tab,i);Check(surface.ActualWidth>0);
                        if(i!=0)continue;
                        var bitmap=new RenderTargetBitmap(794,568,96,96,PixelFormats.Pbgra32);
                        bitmap.Render(surface);PngBitmapEncoder encoder=new();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                        using var output=File.Create(Path.Combine(dir,$"gaming{tab}.png"));encoder.Save(output);
                    }
                }
            });
            Test("Per-option before and after render with GPU data or gaps",()=>{
                var test=new GameTest(first!.Metrics,second!.Metrics with{Gpu=null});
                Check(view.RenderControls(1,0,test).ActualHeight>0&&view.HasReports);
                view.DiscardReports();Check(!view.HasReports);
            });
            view.Close();
            if(screenshots)Capture(dir,report!,snapshot!);
        });
    }
    // Re-render only the three non-identifying pages. Never publish the inventory views.
    static void Capture(string dir,ScanReport scan,Live current){
        var view=new MainWindow(Sandbox,false);
        var hw=scan.Device with{CPU=Environment.ProcessorCount+" logical processors",
            GPU=scan.Device.GPU=="Unavailable"?"Unavailable":"Adapter detected · model hidden",
            OS=OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)?"Windows 11":"Windows 10"};
        void Write(FrameworkElement surface,string file){
            surface.UpdateLayout();
            var bitmap=new RenderTargetBitmap(1588,1136,192,192,PixelFormats.Pbgra32);
            bitmap.Render(surface);PngBitmapEncoder encoder=new();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var output=File.Create(Path.Combine(dir,file+".png"));encoder.Save(output);
        }
        Write(view.RenderForTest(1,hw,current),"profiles");
        Write(view.RenderForTest(2,hw,current,hidePlanName:true),"gaming");
        var dashboard=view.RenderForTest(0,hw,current,scan);
        using var monitor=new PerformanceMonitor();
        for(int i=0;i<32;i++){Thread.Sleep(2000);view.UpdateLive(monitor.Read());}
        Write(dashboard,"dashboard");
        view.Close();
    }
}
