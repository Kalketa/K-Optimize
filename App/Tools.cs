using Microsoft.Win32.SafeHandles;
using Microsoft.VisualBasic.FileIO;
using System.Text.RegularExpressions;

namespace KOptimize;
record DisposableFile(string Path,string Category,long Bytes,DateTime Modified,ulong FileId,uint Serial){
    public string SizeText=>Size(Bytes);
}
static class CleanupManager
{
    [StructLayout(LayoutKind.Sequential)] struct Info{
        public uint Attributes; public System.Runtime.InteropServices.ComTypes.FILETIME Created,Access,Write;
        public uint Serial,High,Low,Links,IdHigh,IdLow;
    }
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint share,nint security,uint disposition,uint flags,nint template);
    [DllImport("kernel32",SetLastError=true)] static extern bool GetFileInformationByHandle(SafeFileHandle h,out Info info);
    [DllImport("kernel32",SetLastError=true)] static extern bool SetFileInformationByHandle(SafeFileHandle h,int type,ref int value,uint size);
    [DllImport("kernel32",SetLastError=true)] static extern uint GetFinalPathNameByHandleW(SafeFileHandle h,[Out] char[] buffer,uint capacity,uint flags);
    static readonly Dictionary<string,string> Roots=new(StringComparer.OrdinalIgnoreCase){
        [Path.Combine(Local,"CrashDumps")]="Local dumps",
        [Path.Combine(Local,"Temp")]="WER temporary files",
        [Path.Combine(Local,@"Microsoft\Windows\WER\Temp")]="WER diagnostics"
    };
    static bool Dump(string name)=>Regex.IsMatch(name,@"^[\w. -]{1,120}\.exe\.[0-9]{1,10}\.dmp$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool Wer(string name)=>Regex.IsMatch(name,
        @"^WER\.[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\.tmp\.(mdmp|hdmp|dmp|WERInternalMetadata\.xml|WERInternalRequest\.xml|csv\.txt|txt|etl)$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)||
        Regex.IsMatch(name,@"^WER[0-9a-f]{4}\.tmp\.(mdmp|hdmp|dmp)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    public static bool Matches(string path){
        if(!Roots.TryGetValue(Path.GetDirectoryName(path)??"",out var category))return false;
        return category=="Local dumps"?Dump(Path.GetFileName(path)):Wer(Path.GetFileName(path));
    }
    static SafeFileHandle Open(string path,bool delete){
        Require(Matches(path)&&Direct(path),"Unapproved path");
        var handle=OpenExclusive(path,delete);
        var buffer=new char[1100];
        uint count=GetFinalPathNameByHandleW(handle,buffer,(uint)buffer.Length,0);
        if(count==0||count>=buffer.Length||!Same(new string(buffer,0,(int)count),@"\\?\"+path)){
            handle.Dispose();
            throw new IOException("Resolved path changed");
        }
        return handle;
    }
    internal static SafeFileHandle OpenForInspection(string path)=>OpenExclusive(path,false);
    static SafeFileHandle OpenExclusive(string path,bool delete){
        var handle=CreateFileW(path,0x80000000u|(delete?0x10000u:0),0,0,3,0x00200000,0);
        if(handle.IsInvalid){var e=new Win32Exception();handle.Dispose();throw e;}
        return handle;
    }
    static DisposableFile Inspect(string path,SafeFileHandle h){
        if(!GetFileInformationByHandle(h,out var f))throw new Win32Exception();
        Require(f.Links==1&&(f.Attributes&~(uint)(FileAttributes.Archive|FileAttributes.Normal|FileAttributes.Temporary|FileAttributes.NotContentIndexed))==0,"Special file");
        var time=DateTime.FromFileTimeUtc(((long)f.Write.dwHighDateTime<<32)|(uint)f.Write.dwLowDateTime);
        Require(time<DateTime.UtcNow.AddDays(-30),"Recent file");
        var bytes=((long)f.High<<32)|f.Low;
        Require(bytes>0,"Empty");
        if(path.EndsWith("dmp",StringComparison.OrdinalIgnoreCase)){
            Span<byte> header=stackalloc byte[4];
            Require(RandomAccess.Read(h,header,0)==4&&header.SequenceEqual("MDMP"u8),"Unrecognized dump");
        }
        return new(path,Roots[Path.GetDirectoryName(path)!],bytes,time,((ulong)f.IdHigh<<32)|f.IdLow,f.Serial);
    }
    public static DisposableFile Read(string path){using var h=Open(path,false);return Inspect(path,h);}
    public static List<DisposableFile> Scan(ProgressReporter p,CancellationToken token,out string retained){
        List<string> files=[];List<DisposableFile> result=[];
        int temporary=0,logs=0;
        p.Phase("Checking folders",Roots.Count);
        foreach(var root in Roots.Keys){
            p.Current(Roots[root]);
            try{
                if(!Directory.Exists(root)||!Direct(root)){p.End("Absent or linked",1);continue;}
                foreach(var path in Directory.EnumerateFiles(root)){
                    token.ThrowIfCancellationRequested();
                    if(Matches(path)){files.Add(path);continue;}
                    string ext=Path.GetExtension(path).ToLowerInvariant();
                    if(ext is not (".tmp" or ".log" or ".etl"))continue;
                    var item=new FileInfo(path);
                    if(!item.Exists||item.Attributes.HasFlag(FileAttributes.ReparsePoint)||item.LastWriteTimeUtc>=DateTime.UtcNow.AddDays(-30))continue;
                    if(ext==".tmp")temporary++;else logs++;
                }
                p.End();
            }catch(Exception e)when(e is not OperationCanceledException){p.End(e.Message,-1);}
        }
        retained=$"Kept for safety   ·   {temporary} other old temporary files and {logs} logs. Ownership or use is uncertain.";
        p.Phase("Checking file identity",files.Count);
        foreach(var file in files){
            token.ThrowIfCancellationRequested();p.Current(Path.GetFileName(file));
            try{result.Add(Read(file));p.End();}catch(Exception e){p.End(e.Message,1);}
        }
        return result;
    }
    public static (long bytes,int deleted) Delete(IEnumerable<DisposableFile> chosen,ProgressReporter p,CancellationToken token){
        var files=chosen.ToArray();p.Phase("Cleanup",files.Length);long total=0;int deleted=0;
        foreach(var entry in files){
            if(token.IsCancellationRequested)break;
            p.Current(Path.GetFileName(entry.Path));
            try{
                using(var h=Open(entry.Path,true)){
                    Require(Inspect(entry.Path,h)==entry,"File changed");
                    int remove=1;
                    if(!SetFileInformationByHandle(h,4,ref remove,4))throw new Win32Exception();
                }
                Require(!File.Exists(entry.Path),"Deletion not confirmed");total+=entry.Bytes;deleted++;p.End("Removed "+Size(entry.Bytes));
            }catch(Exception e){p.End(e.Message,e is InvalidOperationException or Win32Exception{NativeErrorCode:32}?1:-1);}
        }
        p.Note($"Removed {deleted} files • {Size(total)} logical size");
        return(total,deleted);
    }
}
record Benchmark(string Application,string Field,double Seconds,double Fps,double Low,double Deviation,double Spikes){
    public static Benchmark Read(string path,CancellationToken token){
        Require(Direct(path)&&Same(Path.GetExtension(path),".csv")&&new FileInfo(path).Length<100_000_000,"Choose a local PresentMon CSV under 100 MB.");
        using var parser=new TextFieldParser(path);
        parser.SetDelimiters(",");
        var headers=parser.ReadFields()??throw new InvalidDataException("Empty capture");
        int Find(string name)=>Array.FindIndex(headers,s=>Same(s,name));
        int app=Find("Application"),metric=Find("MsBetweenPresents"),chain=Find("SwapChainAddress"),pid=Find("ProcessID");
        if(metric<0)metric=Find("FrameTime");
        Require(app>=0&&metric>=0,"Expected Application and MsBetweenPresents or FrameTime (milliseconds).");
        string? title=null,source=null;List<double> values=[];
        while(!parser.EndOfData){
            token.ThrowIfCancellationRequested();
            var fields=parser.ReadFields()!;
            Require(fields.Length==headers.Length,"Malformed row");
            title??=fields[app];var stream=(chain<0?"":fields[chain])+"/"+(pid<0?"":fields[pid]);source??=stream;
            Require(title!=""&&Same(title,fields[app])&&stream==source,"Use a single game process and swap chain.");
            if(values.Count==0&&fields[metric] is "0" or "NA" or "")continue;
            Require(double.TryParse(fields[metric],NumberStyles.Float,CultureInfo.InvariantCulture,out double ms)&&ms is >0 and <=60000,"Invalid frame interval");
            values.Add(ms);
        }
        double seconds=values.Sum()/1000;
        Require(values.Count>=300&&seconds>=10,"Use at least 300 frames and 10 seconds per run.");
        values.Sort();double mean=values.Average();
        return new(title!,headers[metric],seconds,1000/mean,1000/values.TakeLast((int)Math.Ceiling(values.Count*.01)).Average(),
            Math.Sqrt(values.Average(x=>Math.Pow(x-mean,2))),values.Count(x=>x>50)*60/seconds);
    }
    public bool Matches(Benchmark other)=>Same(Application,other.Application)&&Same(Field,other.Field)&&Math.Max(Seconds,other.Seconds)<=1.05*Math.Min(Seconds,other.Seconds);
}
enum GameAction { None, Start, Restore }
sealed class GamingModeManager
{
    bool seen,hold;
    public static Change? PlanToRestore(Session? session,bool onAC)=>
        onAC||session?.Gaming!=true?null:session.Changes.FirstOrDefault(c=>c.Target.Kind==Kind.Power&&c.Result=="Applied");
    public void ManualStart(bool playing){hold=false;seen=playing;}
    public void ManualStop(){hold=seen;seen=false;}
    public GameAction Observe(bool enabled,bool playing,bool uncertain,bool running){
        if(playing){
            if(hold)return GameAction.None;
            var first=!seen;seen=true;
            return enabled&&first&&!running?GameAction.Start:GameAction.None;
        }
        if(uncertain)return GameAction.None;
        bool restore=seen&&running;
        seen=hold=false;
        return restore?GameAction.Restore:GameAction.None;
    }
}
static class Planner
{
    public static Session Build(Options o,bool gaming,bool custom,List<Session> history,Action<string> note,ManualPreset preset=ManualPreset.None){
        Require(preset==ManualPreset.None||gaming&&!custom&&Enum.IsDefined(preset),"Manual presets require a gaming session.");
        o.Validate();o.Upgrade();
        List<Change> plan=[];
        var session=new Session(Guid.NewGuid(),gaming?(o.Streaming?"Gaming + Streaming":"Gaming Mode"):custom?"Custom":"Safe",gaming,plan);
        void Add(Target t,string desired,string reason){
            try{
                Require(!history.SelectMany(s=>s.Changes).Any(c=>c.Pending&&c.Target==t),"Existing backup is active");
                var a=new WindowsOptimization(t,o,gaming);var original=a.GetCurrentState();
                if(original==desired){note(t.Kind+" • already in requested state");return;}
                Change c=new(Guid.NewGuid(),t,original,desired,reason);
                a.ValidateSafety(c,false);
                plan.Add(c);
            }catch(Exception e){note((t.Name==""?t.Kind.ToString():t.Name)+" • "+e.Message);}
        }
        if(preset!=ManualPreset.None){
            if(preset is ManualPreset.Quiet or ManualPreset.Both){
                Add(new(Kind.Sampling),"Paused","Stop live K-Optimize charts until restored.");
                if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
                    Add(UtilityEco.ThisLaunch,"Eco","Request efficient scheduling for K-Optimize only. Its UI may respond more slowly.");
                else note("EcoQoS requires Windows 11. Dashboard pause remains available.");
            }
            if(preset is ManualPreset.Power or ManualPreset.Both)
                Add(new(Kind.Power),PowerPlanManager.High,"Existing High performance scheme on AC. More heat and fan noise possible.");
            return session with{Profile=preset switch{ManualPreset.Power=>"AC performance",ManualPreset.Quiet=>"Quiet utility",_=>"Quiet utility + AC"}};
        }
        if(gaming){
            if(o.SelectedGame.PerformancePlan)Add(new(Kind.Power),PowerPlanManager.High,"Existing High performance plan • more heat and power possible");
            if(o.SelectedGame.PauseCharts)Add(new(Kind.Sampling),"Paused","Pause K-Optimize counters until the session ends");
        }else if(!custom||o.IncludeStartup){
            foreach(var name in o.Startup.Distinct())Add(new(Kind.Startup,name),StartupManager.Missing,StartupRule.Find(name)!.Purpose);
        }
        if(gaming||custom)
            foreach(var kind in gaming?o.SelectedGame.Effects:o.CustomEffects){
                var effect=Effect.Find(kind);
                Add(new(kind),"Off",effect.Benefit+" "+effect.Cost);
            }
        return session;
    }
}
