using System.Security.Cryptography;

namespace KOptimize;

record Options
{
    public List<string> Protected {get;init;}=[];
    public List<string> Games {get;init;}=[];
    public Dictionary<string,bool> GameProfiles {get;init;}=[];
    public void AddProtectedPath(string path,bool game){
        Require(Executable(path),"Choose a local executable.");
        var list=game?Games:Protected;
        if(!list.Any(v=>Same(v,path)))list.Add(path);
        Startup.RemoveAll(name=>Same(StartupRule.Find(name)?.Path,path));
    }
    public Options ForRunningGames(IReadOnlySet<string> active){
        var first=Games.FirstOrDefault(active.Contains);
        Require(first!=null,"No matching game is running.");
        return this with{Streaming=GameProfiles.GetValueOrDefault(first!,Streaming)};
    }
    public List<string> Startup {get;init;}=[];
    public bool Animations {get;set;}
    public bool Menus {get;set;}
    public bool PerformancePlan {get;set;}
    public bool TemporaryAnimations {get;set;}
    public bool Streaming {get;set;}
    public bool Automatic {get;set;}
    public bool Notify {get;set;}=true;
    public bool SlowDashboard {get;set;}
    public bool IncludeStartup {get;set;}
    public List<Kind> CustomEffects {get;init;}=[];
    public GamePreferences? Play {get;set;}
    public GamePreferences? Broadcast {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]
    public GamePreferences SelectedGame=>Streaming?(Broadcast??=Previous()):(Play??=Previous());
    GamePreferences Previous()=>new(){PerformancePlan=PerformancePlan,Effects=TemporaryAnimations?[Kind.Animation]:[]};
    public void Upgrade(){
        if(Animations&&!CustomEffects.Contains(Kind.Animation))CustomEffects.Add(Kind.Animation);
        if(Menus&&!CustomEffects.Contains(Kind.Menu))CustomEffects.Add(Kind.Menu);
        Animations=Menus=false;
        Play??=Previous();Broadcast??=Previous();
        Startup.RemoveAll(name=>Games.Concat(Protected).Any(path=>Same(StartupRule.Find(name)?.Path,path)));
    }
    internal static void ValidateEffects(List<Kind> list)=>Require(list!=null&&list.All(Effect.Known)&&list.Count==list.Distinct().Count(),"Unsupported or duplicate effect");
    public void Validate(){
        Require(Games is {Count:<=128} && Protected is {Count:<=512} && Startup is {Count:<=16}
            && Games.Concat(Protected).All(Executable) && Startup.All(StartupManager.AllowedName)
            && Startup.Distinct(StringComparer.OrdinalIgnoreCase).Count()==Startup.Count,"Invalid settings. Changes blocked.");
        ValidateEffects(CustomEffects);Play?.Validate();Broadcast?.Validate();
        Require(GameProfiles is {Count:<=128}&&GameProfiles.Keys.All(Games.Contains)&&
            Games.Distinct(StringComparer.OrdinalIgnoreCase).Count()==Games.Count,"Invalid game profile assignment.");
    }
}
enum Kind { Animation, Menu, Power, Startup, WindowMotion, SelectionFade, Combo, ListScroll, Tooltip, WindowDrag, Sampling, Eco, DropShadow }
record Target(Kind Kind,string Name="");
record Change(Guid Id,Target Target,string Before,string After,string Reason)
{
    public DateTimeOffset Time {get;init;}=DateTimeOffset.Now;
    public string Result {get;set;}="Prepared";
    public string Verification {get;set;}="Not written";
    public bool Retired {get;set;}
    public string Rollback=> "Restore "+Target.Kind+" to saved state";
    public bool Pending=> Result is "Writing" or "Applied" or "Conflict" or "Restore pending" or "Restoring";
}
record Session(Guid Id, string Profile, bool Gaming, List<Change> Changes)
{
    public DateTimeOffset Time {get;init;}=DateTimeOffset.Now;
    public string State {get;set;}="Preparing";
    public string RestorePoint {get;set;}="Not attempted";
    public Measurement? Before {get;set;}
    public Measurement? After {get;set;}
    public bool Pending=>Changes.Any(c=>c.Pending);
}
static class RestoreSelection
{
    public static List<(Session s,Change c)> Select(List<Session> history,Session? session,Change? single,bool automatic,bool closing){
        if(automatic||closing)Require(session?.Gaming==true,"An active gaming session is required.");
        if(single!=null)Require(session!=null,"Missing session.");
        return history.Where(s=>session==null||ReferenceEquals(s,session))
            .SelectMany(s=>s.Changes.AsEnumerable().Reverse()
                .Where(c=>c.Pending&&(!automatic||c.Result=="Applied")&&(single==null||ReferenceEquals(single,c)))
                .Select(c=>(s,c))).ToList();
    }
}
interface IJournal { void Save(Session s); }

sealed class BackupManager(string folder) : IJournal
{
    static readonly byte[] Salt="K-Optimize/v1"u8.ToArray();
    public static string DefaultFolder=>Path.Combine(Local,"K-Optimize");
    public readonly List<string> Errors=[];
    public bool Blocked {get;private set;}
    public string Root=>folder;
    string FileName(Session s)=>Path.Combine(folder,$"{s.Time.UtcDateTime:yyyyMMdd-HHmmssfff}-{s.Id:N}.kopt");
    void Write<T>(string file,T value){
        Directory.CreateDirectory(folder);
        Require(Direct(folder),"App data must be on a local disk without links.");
        var plain=JsonSerializer.SerializeToUtf8Bytes(value);
        var bytes=ProtectedData.Protect(plain,Salt,DataProtectionScope.CurrentUser);
        Require(bytes.Length<2097152,"Record too large");
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            stream.Write(bytes);stream.Flush(true);
        }
        Require(bytes.SequenceEqual(File.ReadAllBytes(temp)),"Backup write failed");
        File.Move(temp,file,true);
        Require(plain.SequenceEqual(ReadBytes(file)),"Backup verification failed");
    }
    byte[] ReadBytes(string path){
        Require(Direct(path)&&new FileInfo(path).Length is >0 and <2097152,"Unsafe or damaged record");
        return ProtectedData.Unprotect(File.ReadAllBytes(path),Salt,DataProtectionScope.CurrentUser);
    }
    public void Save(Session s)=>Write(FileName(s),s);
    string Config=>Path.Combine(folder,"preferences.dat");
    public void SaveOptions(Options o){o.Validate();Write(Config,o);}
    public Options LoadOptions(){
        try{
            if(!File.Exists(Config))return new();
            var o=JsonSerializer.Deserialize<Options>(ReadBytes(Config))!;o.Validate();o.Upgrade();return o;
        }catch(Exception e){Blocked=true;Errors.Add("Preferences blocked • "+e.Message);return new();}
    }
    public List<Session> Load(){
        List<Session> list=[];
        if(!Directory.Exists(folder))return list;
        Require(Direct(folder),"Unsafe app data path");
        foreach(var file in Directory.EnumerateFiles(folder,"*.kopt")){
            try{
                var s=JsonSerializer.Deserialize<Session>(ReadBytes(file))!;
                Require(Same(file,FileName(s))&&s.Id!=Guid.Empty&&s.Changes.Count<=32&&s.Profile.Length<100
                    &&s.Changes.Select(c=>c.Target).Distinct().Count()==s.Changes.Count
                    &&s.Changes.All(c=>c.Id!=Guid.Empty&&c.Result is ("Prepared" or "Skipped" or "Writing" or "Applied" or "Conflict" or "Restore pending" or "Restoring" or "Restored")
                    &&SafetyValidator.Shape(c,s.Gaming)),"Invalid record");
                list.Add(s);
            }catch(Exception e){Blocked=true;Errors.Add(Path.GetFileName(file)+" • "+e.Message);}
        }
        return list.OrderByDescending(s=>s.Time).ToList();
    }
    public void Log(string message){
        try{
            Directory.CreateDirectory(folder);
            if(!Direct(folder))throw new IOException("Unsafe log folder");
            var path=Path.Combine(folder,"activity.log");
            if(File.Exists(path)){
                if(!Direct(path))throw new IOException("Unsafe log file");
                if(new FileInfo(path).Length>524288)File.Move(path,path+".old",true);
            }
            File.AppendAllText(path,$"{DateTime.Now:yyyy-MM-dd HH:mm:ss}   {message.ReplaceLineEndings(" ")}\n");
        }catch(Exception e){Errors.Add("Log write failed • "+e.Message);}
    }
    public string History()=>TryRead(()=>string.Join("\n",File.ReadLines(Path.Combine(folder,"activity.log")).TakeLast(200).Reverse()),"");
}
record Step(string Category,string Item,int Done,int Total,int Success,int Skipped,int Failed,string Detail);
sealed class ProgressReporter(Action<Step> publish,Action<string> log)
{
    int done,ok,skip,fail,total;
    internal int Successful=>ok;
    internal int Failed=>fail;
    string category="",item="";
    public void Phase(string name,int count){category=name;total=count;done=ok=skip=fail=0;Current("Starting");}
    public void Current(string name){item=name;Send("");}
    void Send(string detail)=>publish(new(category,item,done,total,ok,skip,fail,detail));
    public void End(string text="",int result=0){
        done++; if(result==0)ok++;else if(result>0)skip++;else fail++;
        if(text!="")log($"{category} • {item} • {text}");
        Send(text);
    }
    public void Note(string message){log(message);Send(message);}
}
interface IOptimization
{
    Target Detect();
    bool CheckCompatibility();
    void ValidateSafety(Change c,bool undo);
    string GetCurrentState();
    void CreateBackup(IJournal journal,Session s);
    void Apply(Change c);
    bool Verify(string expected);
    void Rollback(Change c);
}
static class SafetyValidator
{
    public static bool Supports(Version v)=>v.Major==10 && v.Build>=19041;
    public static bool Shape(Change c,bool game)=>c.Target.Kind switch {
        Kind.Eco=>game&&Guid.TryParseExact(c.Target.Name,"N",out var launch)&&launch!=Guid.Empty&&c.Before=="System"&&c.After=="Eco",
        Kind.Sampling=>game&&c.Target.Name==""&&c.Before=="Running"&&c.After=="Paused",
        Kind.Power=>game&&c.Target.Name==""&&Guid.TryParseExact(c.Before,"D",out _)&&c.After==PowerPlanManager.High&&c.Before!=c.After,
        Kind.Startup=>!game&&StartupManager.AllowedName(c.Target.Name)&&StartupManager.Parse(c.Target.Name,c.Before)!=null&&c.After==StartupManager.Missing,
        _=>Effect.Known(c.Target.Kind)&&c.Target.Name==""&&c.Before=="On"&&c.After=="Off"
    };
}
sealed class OptimizationEngine(IJournal journal, Func<Target,IOptimization> resolve, Func<string> point,ProgressReporter progress)
{
    int busy;
    public void Execute(Session session,bool preview,CancellationToken token){
        Require(Interlocked.CompareExchange(ref busy,1,0)==0,"Already busy");
        try{
            var plan=session.Changes;
            progress.Phase(preview?"Dry run":"Applying",plan.Count);
            Require(plan.Select(c=>c.Target).Distinct().Count()==plan.Count,"Duplicate target");
            if(!preview&&plan.Count>0){
                Require(session.State=="Preparing"&&plan.All(c=>c.Result=="Prepared"&&SafetyValidator.Shape(c,session.Gaming)),"Invalid or reused session");
                journal.Save(session);
                token.ThrowIfCancellationRequested();
                progress.Current("System Restore");
                try{session.RestorePoint=plan.All(c=>c.Target.Kind is Kind.Sampling or Kind.Eco)?"App-only change • no Windows settings":point();}catch(Exception e){session.RestorePoint="Unavailable • "+e.Message;}
                progress.Note(session.RestorePoint);
                session.State="Applying";journal.Save(session);
            }
            foreach(var c in plan){
                if(token.IsCancellationRequested)break;
                progress.Current(Label(c));
                IOptimization? action=null;
                bool attempted=false;
                try{
                    Require(SafetyValidator.Shape(c,session.Gaming),"Unapproved state");
                    action=resolve(c.Target);
                    Require(action.Detect()==c.Target&&action.CheckCompatibility(),"Unsupported setting");
                    action.ValidateSafety(c,false);
                    Require(action.GetCurrentState()==c.Before,"Current value changed. Scan again.");
                    if(preview){progress.End("Eligible • "+c.Reason);continue;}
                    c.Result="Writing";action.CreateBackup(journal,session);
                    token.ThrowIfCancellationRequested();
                    action.ValidateSafety(c,false);
                    Require(action.GetCurrentState()==c.Before,"Conflict before write");
                    attempted=true;
                    action.Apply(c);
                    Require(action.Verify(c.After),"Verification failed");
                    c.Result="Applied";c.Verification="Verified";journal.Save(session);
                    progress.End("Applied and verified");
                }catch(Exception e){
                    if(!preview){
                        if(attempted&&c.Pending&&action!=null)UndoOne(c,action,session);
                        else c.Result="Skipped";
                        c.Verification=e.Message+" • "+c.Verification;
                        journal.Save(session);
                    }
                    progress.End(e.Message+(preview?"":" • "+c.Result),e is OperationCanceledException?1:-1);
                }
            }
            if(!preview){
                session.State=token.IsCancellationRequested?"Cancelled":"Complete";
                journal.Save(session);
            }
        }finally{Volatile.Write(ref busy,0);}
    }
    public static string Label(Change c)=>c.Target.Kind switch{
        Kind.Power=>"Active power plan",Kind.Startup=>"Startup • "+c.Target.Name,
        Kind.Sampling=>"K-Optimize dashboard sampling",Kind.Eco=>"K-Optimize EcoQoS",_=>Effect.Find(c.Target.Kind).Label};
    public void KeepNewer(Session session,Change change){
        Require(Interlocked.CompareExchange(ref busy,1,0)==0,"Already busy");
        try{
            Require(session.Changes.Any(c=>ReferenceEquals(c,change))&&change.Result=="Conflict"&&SafetyValidator.Shape(change,session.Gaming),"Select a valid conflict.");
            var action=resolve(change.Target);
            Require(action.Detect()==change.Target&&action.CheckCompatibility(),"Unsupported setting");
            string current=action.GetCurrentState();
            Require(current!=change.Before&&current!=change.After,"The conflict has changed. Check Restore again.");
            var previous=(session.State,change.Result,change.Verification,change.Retired);
            change.Retired=true;
            change.Result="Skipped";
            change.Verification="Kept newer setting by user choice. Rollback retired.";
            if(!session.Pending)session.State="Closed";
            try{journal.Save(session);}
            catch{(session.State,change.Result,change.Verification,change.Retired)=previous;throw;}
        }finally{Volatile.Write(ref busy,0);}
    }
    void UndoOne(Change c,IOptimization action,Session s){
        try{
            Require(SafetyValidator.Shape(c,s.Gaming)&&action.Detect()==c.Target&&action.CheckCompatibility(),"Unsupported backup");
            var actual=action.GetCurrentState();
            if(actual==c.Before){c.Result="Restored";c.Verification="Original already present";return;}
            if(actual!=c.After){c.Result="Conflict";c.Verification="Newer value preserved";return;}
            action.ValidateSafety(c,true);
            c.Result="Restoring";journal.Save(s);
            Require(action.GetCurrentState()==c.After,"Changed during restore");
            action.Rollback(c);
            Require(action.Verify(c.Before),"Restore failed verification");
            c.Result="Restored";c.Verification="Original verified";
        }catch(Exception e){c.Result="Restore pending";c.Verification=e.Message;}
    }
    public void Restore(IEnumerable<(Session session,Change change)> entries,CancellationToken token){
        Require(Interlocked.CompareExchange(ref busy,1,0)==0,"Already busy");
        try{
            var items=entries.Where(p=>p.change.Pending).ToArray();
            progress.Phase("Restoring",items.Length);
            foreach(var (s,c) in items){
                if(token.IsCancellationRequested)break;
                progress.Current(Label(c));
                UndoOne(c,resolve(c.Target),s);
                if(!s.Pending)s.State=s.Changes.Any(x=>x.Retired)?"Closed":"Restored";
                journal.Save(s);
                progress.End(c.Result+" • "+c.Verification,c.Pending?-1:0);
            }
        }finally{Volatile.Write(ref busy,0);}
    }
}
