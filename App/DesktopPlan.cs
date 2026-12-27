namespace KOptimize;

enum DesktopPreset { Quick, Light }

// Fixed manual actions never inherit sign-in approvals, automatic profiles or custom selections.
static class DesktopPlan
{
    internal static Kind[] Targets(DesktopPreset preset)=>preset switch {
        DesktopPreset.Quick=>[Kind.Animation,Kind.WindowMotion,Kind.Menu,Kind.Combo],
        DesktopPreset.Light=>[Kind.WindowDrag,Kind.ListScroll,Kind.DropShadow],
        _=>throw new ArgumentOutOfRangeException(nameof(preset))
    };
    public static Session Build(DesktopPreset preset,List<Session> history,List<string> notes,
        ProgressReporter progress,CancellationToken token,Func<Effect,string> read){
        var targets=Targets(preset);
        var name=preset==DesktopPreset.Quick?"Quick desktop":"Light desktop";
        Session session=new(Guid.NewGuid(),name,false,[]);
        progress.Phase(name,targets.Length);
        foreach(var id in targets){
            token.ThrowIfCancellationRequested();
            var effect=Effect.Find(id);
            progress.Current(effect.Label);
            var target=new Target(id);
            void Skip(string reason,int result=1){
                notes.Add(effect.Label+" · "+reason);
                progress.End(reason,result);
            }
            if(history.Any(s=>s.Changes.Any(c=>c.Target==target&&c.Pending))){
                Skip("Already managed. See Restore.");
                continue;
            }
            try{
                var current=read(effect);
                if(current=="Off"){Skip("Already off");continue;}
                Change change=new(Guid.NewGuid(),target,current,"Off",effect.Benefit+" "+effect.Cost);
                Require(SafetyValidator.Shape(change,false),"Unsupported state");
                session.Changes.Add(change);
                progress.End("On → Off available");
            }catch(Exception e)when(e is not OperationCanceledException){Skip("Unavailable · "+e.Message,-1);}
        }
        return session;
    }
}

public partial class MainWindow
{
    string quickResult="";
    string[] quickDetails=[];
    void QuickRun(bool preview)=>_=RunDesktop(DesktopPreset.Quick,preview);
    void LightRun(bool preview)=>_=RunDesktop(DesktopPreset.Light,preview);
    void QuietRun(bool preview)=>_=ApplyAsync(true,false,preview,false,preset:ManualPreset.Quiet);
    Task RunDesktop(DesktopPreset preset,bool preview)=>ApplyAsync(false,false,preview,false,desktop:preset);
    void ForgetPreview(){quickResult="";quickDetails=[];}
    async Task DesktopResult(DesktopPreset preset,Session s,List<string> notes,int eligible,int errors,bool preview,ProgressReporter progress,CancellationToken token){
        int total=notes.Count+s.Changes.Count;
        bool alreadyOff=notes.Count==total&&notes.All(n=>n.EndsWith("Already off",StringComparison.Ordinal));
        var result=eligible>0?$"{eligible} of {total} can change":alreadyOff?$"All {total} effects already off":$"{total} checked · No changes available";
        string title=s.Profile+" · "+result+(errors>0?$" · {errors} failed":"");
        List<string> details=[..s.Changes.Select(c=>Describe(c)),..notes];
        if(errors>0)details.Add("Some checks failed. See Settings → Logs before applying.");
        string snapshot="";
        if(preset==DesktopPreset.Quick){
            try{
                BackgroundSamples contributors=new();
                var sample=await Task.Run(()=>Measurement.Take(progress,"Background check",token,contributors,quickCheck:true),token);
                snapshot="\nBackground CPU "+F(sample.Background)+"   ·   Available RAM "+Size(sample.Available)+"   ·   3 s";
                details.Add($"CPU {F(sample.Cpu)}   ·   Disk {F(sample.Disk)}   ·   {sample.Processes} processes");
                details.Add($"Background excludes the foreground process and K-Optimize. {contributors.Intervals}/3 stable intervals.");
                foreach(var item in contributors.Top())
                    details.Add(item.Name+"   ·   "+F(item.Cpu,"%","0.00")+"   ·   "+item.Activity);
                details.Add("A short sample can catch spikes. Repeat under System insights → Compare before making decisions.");
            }catch(Exception e)when(e is not OperationCanceledException){
                snapshot="\nBackground readings unavailable.";
                details.Add(e.Message);
                progress.Note("Background check unavailable · "+e.Message);
            }
        }
        token.ThrowIfCancellationRequested();
        quickResult=title+(preview?"\nDry run complete. Nothing changed.":"\nNothing changed. See details.")+snapshot;
        quickDetails=details.ToArray();
        summary=title;store.Log(summary);
        page=1;reviewTab=0;
    }
}
