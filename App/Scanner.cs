using System.Text;
using System.Text.RegularExpressions;

namespace KOptimize;
record Hardware(string CPU,string GPU,string OS,string Refresh,string Chipset,string Form,string Storage);
static class HardwareDetector
{
    public static Hardware Read(Action<string> warn,bool detailed=true){
        string? ReadRegistry(string key,string name){
            try{return Reg(Registry.LocalMachine,key,name);}
            catch(Exception e){warn(name+" • "+e.Message);return null;}
        }
        var cpu=ReadRegistry(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString");
        var vendor=ReadRegistry(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0","VendorIdentifier");
        List<string> gpu=[],refresh=[],drivers=[];
        string form="Chassis unknown";
        void Query(string q,Action<dynamic> action){try{Wmi.Query(q,action);}catch(Exception e){warn(q.Split(" FROM ").Last().Split(' ')[0]+" • "+e.Message);}}
        Query("SELECT Name,CurrentRefreshRate FROM Win32_VideoController",r=>{
            string? adapter=Convert.ToString(r.Name);
            if(!string.IsNullOrWhiteSpace(adapter))gpu.Add(adapter);
            if(r.CurrentRefreshRate!=null&&Convert.ToUInt32(r.CurrentRefreshRate) is >1 and <10000)refresh.Add(r.CurrentRefreshRate+" Hz");
        });
        Query("SELECT PCSystemType FROM Win32_ComputerSystem",r=>form=Convert.ToInt32(r.PCSystemType) switch{1=>"Desktop",2=>"Mobile",3=>"Workstation",_=>"Other chassis"});
        if(detailed)Query("SELECT DeviceName,DriverVersion FROM Win32_PnPSignedDriver WHERE DeviceClass='SYSTEM' AND (DeviceName LIKE '%SMBus%' OR DeviceName LIKE '%Chipset%')",r=>drivers.Add($"{r.DeviceName} {r.DriverVersion}"));
        List<string> volumes=[];
        try{
            foreach(var drive in DriveInfo.GetDrives()){
                try{if(drive.DriveType==DriveType.Fixed&&drive.IsReady)volumes.Add(drive.Name[..2]+" "+Size(drive.AvailableFreeSpace)+" free");}
                catch(Exception e){warn("Drive • "+e.Message);}
            }
        }catch(Exception e){warn("Storage • "+e.Message);}
        string storage=string.Join("    ",volumes.DefaultIfEmpty("Unavailable"));
        var ver=Environment.OSVersion.Version;
        string release=ReadRegistry(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion","DisplayVersion")??"";
        return new(Compatibility.Processor(cpu,vendor,Environment.ProcessorCount),Compatibility.Graphics(gpu,Compatibility.Displays),$"Windows {(ver.Build>=22000?11:10)} {release} • {ver.Build}",
            string.Join(", ",refresh.DefaultIfEmpty("Unavailable")),string.Join(", ",drivers.Distinct().DefaultIfEmpty("Not identified")),form,storage);
    }
}
record Live(double? Cpu,ulong Total,ulong Available,double? Disk,double? Gpu,double? Cached,double? Standby,int Count,bool? Low)
{
    public double Used=>Total-Available;
}
sealed partial class PerformanceMonitor:IDisposable
{
    [DllImport("kernel32",SetLastError=true)] static extern bool K32EnumProcesses([Out] uint[] ids,int capacity,out int bytes);
    uint[] ids=new uint[1024];
    int ProcessCount(){
        while(true){
            int capacity=ids.Length*sizeof(uint);
            if(!K32EnumProcesses(ids,capacity,out int bytes))throw new Win32Exception();
            if(bytes<capacity)return bytes/sizeof(uint);
            Require(ids.Length<1_048_576,"Process list too large");
            ids=new uint[ids.Length*2];
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct Memory{public uint Length,Load;public ulong Total,Available,Page,FreePage,Virtual,FreeVirtual,Extended;}
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Memory memory);
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32")] static extern nint CreateMemoryResourceNotification(int type);
    [DllImport("kernel32")] static extern bool QueryMemoryResourceNotification(nint handle,out bool low);
    [DllImport("kernel32")] internal static extern bool CloseHandle(nint h);
    [DllImport("pdh")] static extern uint PdhOpenQueryW(nint data,nint context,out nint query);
    [DllImport("pdh",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint q,string path,nint ctx,out nint counter);
    [DllImport("pdh")] static extern uint PdhCollectQueryData(nint q);
    [DllImport("pdh")] static extern uint PdhCloseQuery(nint q);
    [DllImport("pdh")] static extern uint PdhGetFormattedCounterValue(nint counter,uint fmt,nint type,out Value value);
    [DllImport("pdh")] static extern uint PdhGetFormattedCounterArrayW(nint counter,uint fmt,ref uint bytes,out uint count,nint result);
    [StructLayout(LayoutKind.Sequential)] struct Value{public uint Status;public double Number;}
    [StructLayout(LayoutKind.Sequential)] struct Item{public nint Name;public Value Data;}
    nint query,lowHandle=CreateMemoryResourceNotification(0),disk,cache,gpu,reserve,normal,core,pageInputs;
    long idle,kernel,user;
    public PerformanceMonitor(bool detailed=true,bool memoryOnly=false){
        if(PdhOpenQueryW(0,0,out query)==0){
            nint Add(string path)=>PdhAddEnglishCounterW(query,path,0,out var counter)==0?counter:0;
            if(!memoryOnly)disk=Add(@"\PhysicalDisk(_Total)\% Idle Time");
            if(detailed){
                if(!memoryOnly)gpu=Add(@"\GPU Engine(*)\Utilization Percentage");
                else pageInputs=Add(@"\Memory\Pages Input/sec");
                cache=Add(@"\Memory\Cache Bytes");
                reserve=Add(@"\Memory\Standby Cache Reserve Bytes");
                normal=Add(@"\Memory\Standby Cache Normal Priority Bytes");
                core=Add(@"\Memory\Standby Cache Core Bytes");
            }
            PdhCollectQueryData(query);
        }
        GetSystemTimes(out idle,out kernel,out user);
    }
    static double? ValueOf(nint counter)=>counter!=0&&PdhGetFormattedCounterValue(counter,512,0,out var v)==0&&v.Status<=1?v.Number:null;
    double? Gpu(){
        if(gpu==0)return null;
        uint size=0;
        PdhGetFormattedCounterArrayW(gpu,512,ref size,out _,0);
        if(size is 0 or >8388608)return null;
        var ptr=Marshal.AllocHGlobal((int)size);
        try{
            if(PdhGetFormattedCounterArrayW(gpu,512,ref size,out var count,ptr)!=0)return null;
            Dictionary<string,double> engines=[];
            for(int i=0;i<count;i++){
                var item=Marshal.PtrToStructure<Item>(ptr+i*Marshal.SizeOf<Item>());
                if(item.Data.Status>1)continue;
                var name=Marshal.PtrToStringUni(item.Name)??"";
                var at=name.IndexOf("luid_",StringComparison.Ordinal);
                if(at<0)continue;
                var key=name[at..];engines[key]=engines.GetValueOrDefault(key)+item.Data.Number;
            }
            return engines.Count==0?null:Math.Clamp(engines.Values.Max(),0,100);
        }finally{Marshal.FreeHGlobal(ptr);}
    }
    public double? PageInputs {get;private set;}
    public Live Read(int? count=null){
        bool collected=query!=0&&PdhCollectQueryData(query)==0;
        PageInputs=collected?ValueOf(pageInputs):null;
        var m=new Memory{Length=(uint)Marshal.SizeOf<Memory>()};
        Require(GlobalMemoryStatusEx(ref m),"RAM counters unavailable");
        double? cpu=null;
        if(GetSystemTimes(out var i,out var k,out var u)){
            long total=k-kernel+u-user;
            if(total>0&&kernel!=0)cpu=Math.Clamp(100d*(total-i+idle)/total,0,100);
            (idle,kernel,user)=(i,k,u);
        }
        count??=ProcessCount();
        return new(cpu,m.Total,m.Available,collected&&ValueOf(disk) is double d?Math.Clamp(100-d,0,100):null,
            collected?TryRead(Gpu,null):null,collected?ValueOf(cache):null,
            collected?ValueOf(reserve)+ValueOf(normal)+ValueOf(core):null,count.Value,lowHandle!=0&&QueryMemoryResourceNotification(lowHandle,out var low)?low:null);
    }
    public void Dispose(){if(query!=0)PdhCloseQuery(query);if(lowHandle!=0)CloseHandle(lowHandle);query=lowHandle=0;}
}
record Sample(int Id,string Name,string Path,int Session,long Start,long Cpu,long? Io,long Ram,long? Private,bool Window);
record ProcessRow(string Name,int PID,string Category,double? Cpu,long Ram,long? Private,double? Io,string Publisher,string Path,string Reason){
    public string CPUUsage=>F(Cpu);
    public string Memory=>Size(Ram);
    public string PrivateWS=>Size(Private);
    public string IOUsage=>Io==null?"—":Size(Io)+"/s";
}
static class ProcessClassifier
{
    static readonly string[] Security=["defender","security","antivirus","anticheat","anti-cheat","battleye","firewall","vpn","crowdstrike","sentinel","msmpeng","vanguard","eset"];
    static readonly string[] Drivers=["nvidia","advanced micro devices","realtek","razer","logitech","intel corporation","gigabyte","corsair","steelseries","audio","elgato"];
    static readonly string[] Games=["steam","epic games","ubisoft","rockstar","discord","obs studio","obs-studio","riot games","gog galaxy","overwolf","rainbow six","grand theft auto"];
    public static (string,string) Classify(Sample p,string? signer,bool service,bool startup,Options o,int session){
        string path=p.Path;
        string evidence=(path+" "+signer).ToLowerInvariant();
        if(o.Protected.Any(x=>Same(x,path)))return ("Protected","User protection list");
        if(Security.Any(evidence.Contains))return ("Security","Security or anti-cheat indicator");
        if(Drivers.Any(evidence.Contains))return ("Hardware","Device or media dependency");
        if(Games.Any(evidence.Contains)||o.Games.Any(x=>Same(x,path)))return ("Gaming","Game, capture or launcher dependency");
        if(service||p.Session==0||path.StartsWith(Util.Windows+"\\",StringComparison.OrdinalIgnoreCase))return ("System / service","Service, Windows path or system session");
        if(!Executable(path)||p.Session!=session)return ("Unknown","Insufficient identity or different session");
        if(p.Window)return ("User app","Visible window • activity uncertain");
        if(signer==null)return ("Unknown","Publisher could not be verified");
        if(startup)return ("Optional startup","Approved registration • review next sign-in");
        if(StartupRule.Rules.Any(r=>Same(r.Path,path)&&r.Publishers.Contains(signer))||
           signer is "Google LLC" or "Mozilla Corporation" or "Slack Technologies, Inc." or "Opera Norway AS")
            return ("Background","Signed background candidate • activity unknown");
        return ("Unknown","Dependencies or activity not established");
    }
}
static class SystemScanner
{
    [DllImport("kernel32")] static extern nint OpenProcess(uint access,bool inherit,int id);
    [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(nint handle,int flags,StringBuilder name,ref int length);
    [DllImport("kernel32")] static extern bool GetProcessTimes(nint h,out long start,out long exit,out long kernel,out long user);
    [DllImport("kernel32")] static extern bool GetProcessIoCounters(nint h,out IO io);
    [StructLayout(LayoutKind.Sequential)] struct MemoryEx2{
        public uint Size,Faults;
        public long Peak,Working,PeakPaged,Paged,PeakNonPaged,NonPaged,Pagefile,PeakPagefile,Commit,PrivateWorking,Shared;
    }
    [DllImport("kernel32")] static extern bool K32GetProcessMemoryInfo(nint h,ref MemoryEx2 sample,uint size);
    [StructLayout(LayoutKind.Sequential)] struct IO{public long Reads,Writes,Other,ReadBytes,WriteBytes,OtherBytes;}
    [DllImport("user32")] static extern nint GetForegroundWindow();
    delegate bool WindowVisitor(nint window,nint arg);
    [DllImport("user32")] static extern bool EnumWindows(WindowVisitor visitor,nint arg);
    [DllImport("user32")] static extern bool IsWindowVisible(nint window);
    static HashSet<int> VisibleApps(){
        HashSet<int> visible=[];
        EnumWindows((window,_)=>{
            if(IsWindowVisible(window)&&GetWindowThreadProcessId(window,out var pid)!=0)visible.Add(pid);
            return true;
        },0);
        return visible;
    }
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint window,out int id);
    public static int Foreground(){GetWindowThreadProcessId(GetForegroundWindow(),out var pid);return pid;}
    static string Image(nint handle){
        int length=1024;var b=new StringBuilder(length);
        return QueryFullProcessImageName(handle,0,b,ref length)?b.ToString():"";
    }
    internal static bool MatchesPath(int pid,string expected){
        if(!Executable(expected))return false;
        var handle=OpenProcess(0x1000,false,pid);
        if(handle==0)return false;
        try{return Same(Image(handle),expected);}
        finally{PerformanceMonitor.CloseHandle(handle);}
    }
    public static bool Playing(List<string> paths,out bool uncertain)=>ActiveGames(paths,out uncertain).Count!=0;
    public static HashSet<string> ActiveGames(List<string> paths,out bool uncertain){
        HashSet<string> active=new(StringComparer.OrdinalIgnoreCase);
        uncertain=false;
        if(paths.Count==0)return active;
        var names=paths.Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var exact=paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var processes=names.Count==1?Process.GetProcessesByName(names.First()):Process.GetProcesses();
        try{
            foreach(var p in processes){
                nint h=0;
                try{
                    if(!names.Contains(p.ProcessName)||p.SessionId!=CurrentSession)continue;
                    h=OpenProcess(0x1000,false,p.Id);
                    if(h==0){uncertain=true;continue;}
                    string image=Image(h);
                    if(image=="")uncertain=true;
                    else if(exact.Contains(image)){
                        active.Add(image);
                        if(active.Count==exact.Count)break;
                    }
                }catch(InvalidOperationException){uncertain=true;}
                catch(Win32Exception){uncertain=true;}
                finally{if(h!=0)PerformanceMonitor.CloseHandle(h);}
            }
        }finally{foreach(var p in processes)p.Dispose();}
        return active;
    }
    public static readonly int CurrentSession=Process.GetCurrentProcess().SessionId;
    public static Dictionary<int,Sample> Snapshot(bool detailed){
        Dictionary<int,Sample> samples=[];
        var visible=detailed?VisibleApps():null;
        var ps=Process.GetProcesses();
        foreach(var p in ps)using(p){
            nint h=0;
            try{
                h=OpenProcess(0x1000,false,p.Id);
                long start=0,k=0,u=0;
                long? io=null;
                if(h!=0){
                    GetProcessTimes(h,out start,out _,out k,out u);
                    if(detailed&&GetProcessIoCounters(h,out var counters))io=counters.ReadBytes+counters.WriteBytes;
                }
                long working=p.WorkingSet64;
                long? privateBytes=null;
                if(detailed&&h!=0){
                    MemoryEx2 memory=new(){Size=(uint)Marshal.SizeOf<MemoryEx2>(),PrivateWorking=-1};
                    if(K32GetProcessMemoryInfo(h,ref memory,memory.Size)&&memory.PrivateWorking>0&&memory.PrivateWorking<=memory.Working){
                        working=memory.Working;
                        privateBytes=memory.PrivateWorking;
                    }
                }
                samples[p.Id]=new(p.Id,p.ProcessName,detailed&&h!=0?Image(h):"",p.SessionId,start,k+u,io,working,privateBytes,
                    visible?.Contains(p.Id)==true);
            }catch(InvalidOperationException){}catch(Win32Exception){}finally{if(h!=0)PerformanceMonitor.CloseHandle(h);}
        }
        return samples;
    }
    public static double? Usage(Sample p,Dictionary<int,Sample> first,double seconds)=>
        double.IsFinite(seconds)&&seconds>0&&first.TryGetValue(p.Id,out var prior)&&p.Start!=0&&p.Start==prior.Start&&p.Cpu>=prior.Cpu?
        Math.Clamp((p.Cpu-prior.Cpu)/1e5/Environment.ProcessorCount/seconds,0,100):null;
    public static double? IoRate(Sample p,Sample prior,double seconds)=>
        double.IsFinite(seconds)&&seconds>0&&p.Id==prior.Id&&p.Start!=0&&p.Start==prior.Start&&p.Io>=prior.Io?
        (p.Io-prior.Io)/seconds:null;
    public static ScanReport Scan(Options options,ProgressReporter progress,CancellationToken token){
        List<string> warnings=[],services=[];
        HashSet<int> serviceIds=[];
        progress.Phase("Inventory",5);
        progress.Current("Hardware and Windows");var hardware=HardwareDetector.Read(warnings.Add);progress.End();
        token.ThrowIfCancellationRequested();
        progress.Current("Startup registrations");var startup=StartupManager.Scan(options,warnings.Add,true,token);progress.End();
        progress.Current("Scheduled logons");
        try{StartupManager.Tasks(startup,warnings.Add,token);}catch(Exception e)when(e is not OperationCanceledException){warnings.Add(e.Message);}
        progress.End();
        progress.Current("Service relationships");
        try{NativeServices.Read(serviceIds,services);}catch(Exception e){warnings.Add("Services • "+e.Message);}
        progress.End();
        progress.Current("Sampling process CPU and I/O • 3 seconds");
        var first=Snapshot(true);var watch=Stopwatch.StartNew();
        if(token.WaitHandle.WaitOne(3000))token.ThrowIfCancellationRequested();
        var second=Snapshot(true);var seconds=watch.Elapsed.TotalSeconds;
        if(second.Values.Any(x=>x.Private==null))
            try{PerformanceMonitor.PrivateMemory(second);}catch(Exception e){warnings.Add("Private working sets • "+e.Message);}
        progress.End();
        progress.Phase("Classifying",second.Count);
        List<ProcessRow> rows=[];
        Dictionary<string,string?> cache=new(StringComparer.OrdinalIgnoreCase);
        foreach(var p in second.Values){
            token.ThrowIfCancellationRequested();progress.Current(p.Name);
            if(!cache.TryGetValue(p.Path,out var signer))cache[p.Path]=signer=TryRead(()=>Signature.Publisher(p.Path),null);
            var (category,reason)=ProcessClassifier.Classify(p,signer,serviceIds.Contains(p.Id),startup.Any(s=>s.Eligible&&Same(s.Path,p.Path)),options,CurrentSession);
            var cpu=Usage(p,first,seconds);
            var io=first.TryGetValue(p.Id,out var prior)?IoRate(p,prior,seconds):null;
            rows.Add(new(p.Name,p.Id,category,cpu,p.Ram,p.Private,io,signer??"—",p.Path,reason));
            progress.End("",category=="Unknown"?1:0);
        }
        foreach(var warning in warnings.Distinct())progress.Note(warning);
        return new(hardware,startup.Select(s=>s.WithActivity(rows)).ToList(),rows.OrderByDescending(p=>p.Cpu).ThenByDescending(p=>p.Ram).ToList(),services,warnings);
    }
}
record ScanReport(Hardware Device,List<StartupItem> Startup,List<ProcessRow> Processes,List<string> Services,List<string> Warnings);
record Measurement(double? Cpu,double? Background,double Used,double Available,int Processes,double? Disk,int? Startup)
{
    public double? Gpu {get;init;}
    public static Measurement Take(ProgressReporter progress,string label,CancellationToken token,BackgroundSamples? contributors=null,bool withGpu=false,bool quickCheck=false){
        int N=quickCheck?3:10;
        contributors??=new BackgroundSamples();
        progress.Phase(label,N);
        using var monitor=new PerformanceMonitor(withGpu);
        var last=SystemScanner.Snapshot(false);
        int active=SystemScanner.Foreground();
        var sw=Stopwatch.StartNew();List<Live> live=[];List<double> bg=[];
        int? count=null;
        for(int i=0;i<N;i++){
            progress.Current("CPU, memory and disk • sample "+(i+1));
            if(token.WaitHandle.WaitOne(1000))token.ThrowIfCancellationRequested();
            var now=SystemScanner.Snapshot(false);
            double interval=sw.Elapsed.TotalSeconds;sw.Restart();
            live.Add(monitor.Read(now.Count));
            var fg=SystemScanner.Foreground();
            if(contributors.Add(last,now,interval,fg,active) is double value)bg.Add(value);
            last=now;active=fg;
            if(!quickCheck&&i==N-1){
                bool partial=false;
                var entries=StartupManager.Scan(new(),_=>partial=true,false);
                if(!partial)count=entries.Count(x=>x.State is "Registered" or "Enabled*");
            }
            progress.End();
        }
        return new(live.Average(x=>x.Cpu),bg.Count>0?bg.Average():null,live.Average(x=>x.Used),live.Average(x=>(double)x.Available),live.Last().Count,live.Average(x=>x.Disk),count)
            {Gpu=withGpu&&live.All(x=>x.Gpu.HasValue)?live.Average(x=>x.Gpu):null};
    }
}
