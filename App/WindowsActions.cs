using System.Text;
using System.Security.Cryptography.X509Certificates;

namespace KOptimize;

static class PowerPlanManager
{
    internal const string High="8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    [DllImport("powrprof")] static extern uint PowerGetActiveScheme(nint root,out nint ptr);
    [DllImport("kernel32")] static extern nint LocalFree(nint ptr);
    [DllImport("powrprof")] static extern uint PowerSetActiveScheme(nint root,ref Guid scheme);
    [DllImport("powrprof")] static extern uint PowerEnumerate(nint root,nint scheme,nint subgroup,uint type,uint index,out Guid id,ref uint size);
    [DllImport("powrprof")] static extern uint PowerReadFriendlyName(nint root,ref Guid scheme,nint group,nint setting,[Out] byte[] name,ref uint size);
    [DllImport("kernel32")] static extern bool GetSystemPowerStatus(out Status status);
    [StructLayout(LayoutKind.Sequential)] struct Status {public byte AC,Battery,Percent,Saver;public int Remaining,Full;}
    public static bool Plugged=>GetSystemPowerStatus(out var s)&&s.AC==1&&s.Saver==0;
    public static string Source=>GetSystemPowerStatus(out var s)?(s.Battery switch {128=>"No system battery",255=>"Battery unknown",_=>"Battery present"})+" • "+(s.AC switch{1=>"AC",0=>"On battery",_=>"Source unknown"}):"Power unavailable";
    static void Check(uint error){if(error!=0)throw new Win32Exception((int)error);}
    public static string Current(){
        Check(PowerGetActiveScheme(0,out var ptr));
        try{return Marshal.PtrToStructure<Guid>(ptr).ToString();}finally{LocalFree(ptr);}
    }
    public static Dictionary<string,string> Plans(){
        Dictionary<string,string> plans=[];
        for(uint i=0;i<256;i++){
            uint size=16;
            var error=PowerEnumerate(0,0,0,16,i,out var id,ref size);
            if(error==259)break;
            Check(error);
            size=2048;byte[] name=new byte[size];
            var key=id.ToString();
            plans[key]=PowerReadFriendlyName(0,ref id,0,0,name,ref size)==0?Encoding.Unicode.GetString(name,0,(int)size).TrimEnd('\0'):key;
        }
        return plans;
    }
    public static void Set(string value){
        var id=Guid.Parse(value);Check(PowerSetActiveScheme(0,ref id));
    }
}
sealed class WindowsOptimization(Target target,Options settings,bool temporary) : IOptimization
{
    public Target Detect()=>target;
    public bool CheckCompatibility()=>SafetyValidator.Supports(Environment.OSVersion.Version)&&Environment.Is64BitOperatingSystem;
    public void ValidateSafety(Change c,bool undo){
        Require(c.Target==target&&SafetyValidator.Shape(c,temporary),"Rejected target");
        if(target.Kind==Kind.Eco)Require(target==UtilityEco.ThisLaunch,"EcoQoS belongs to a different launch.");
        if(target.Kind==Kind.Power){
            Require(undo||PowerPlanManager.Plugged,"Requires AC without battery saver");
            var plans=PowerPlanManager.Plans();
            Require(plans.ContainsKey(c.Before)&&plans.ContainsKey(c.After),"Power plan unavailable");
        }
        if(target.Kind==Kind.Startup){
            Require(StartupManager.Eligible(target.Name,c.Before,settings,undo),"Startup identity changed or protected");
        }
    }
    public string GetCurrentState(){
        if(target.Kind==Kind.Eco)return UtilityEco.Read(target);
        if(target.Kind==Kind.Power)return PowerPlanManager.Current();
        if(target.Kind==Kind.Startup)return StartupManager.Current(target.Name);
        if(target.Kind==Kind.Sampling)return DashboardSampling.Paused?"Paused":"Running";
        return Effect.Find(target.Kind).Read();
    }
    public void CreateBackup(IJournal journal,Session s)=>journal.Save(s);
    public void Apply(Change c)=>Set(c,false);
    public void Rollback(Change c)=>Set(c,true);
    public bool Verify(string expected)=>GetCurrentState()==expected;
    void Set(Change c,bool undo){
        ValidateSafety(c,undo);
        var value=undo?c.Before:c.After;
        Require(GetCurrentState()==(undo?c.After:c.Before),"Concurrent change detected");
        switch(target.Kind){
            case Kind.Eco:UtilityEco.Set(target,!undo);break;
            case Kind.Power: PowerPlanManager.Set(value);break;
            case Kind.Startup:StartupManager.Set(target.Name,c.Before,undo);break;
            case Kind.Sampling:DashboardSampling.Paused=value=="Paused";break;
            default:Effect.Find(target.Kind).Write(value=="On",temporary);break;
        }
    }
}
static class Wmi
{
    public static dynamic Connect(string ns=@"root\cimv2"){
        dynamic locator=Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator",true)!)!;
        try{return locator.ConnectServer(".",ns);}finally{Marshal.ReleaseComObject(locator);}
    }
    public static void Query(string query,Action<dynamic> visit){
        dynamic service=Connect();
        try{
            dynamic rows=service.ExecQuery(query,"WQL",16);
            try{foreach(object row in (System.Collections.IEnumerable)rows)visit(row);}
            finally{Marshal.ReleaseComObject(rows);}
        }finally{Marshal.ReleaseComObject(service);}
    }
    public static string RestorePoint(){
        dynamic svc=Connect(@"root\default");
        try{
            dynamic sr=svc.Get("SystemRestore");
            try{
                uint status=Convert.ToUInt32(sr.CreateRestorePoint("K-Optimize",12,100));
                return status==0?"Restore point request accepted • Windows may reuse a recent point":"System Restore unavailable • code "+status;
            }finally{Marshal.ReleaseComObject(sr);}
        }finally{Marshal.ReleaseComObject(svc);}
    }
}
static class Signature
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileData{public uint Size;public nint Path,Handle,Subject;}
    [StructLayout(LayoutKind.Sequential)]
    struct Trust{public uint Size;public nint Policy,Sip;public uint Ui,Revocation,Choice;public nint File;public uint Action;public nint State,Url;public uint Flags,Context;public nint Settings;}
    [DllImport("wintrust",ExactSpelling=true)] static extern int WinVerifyTrust(nint window,ref Guid method,ref Trust data);
    public static string? Publisher(string path){
        if(!Executable(path)||!Direct(path))return null;
        using var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        var file=new FileData{Size=(uint)Marshal.SizeOf<FileData>(),Path=Marshal.StringToCoTaskMemUni(path),Handle=locked.SafeFileHandle.DangerousGetHandle()};
        var data=new Trust{Size=(uint)Marshal.SizeOf<Trust>(),Ui=2,Choice=1,File=Marshal.AllocHGlobal((int)file.Size),Flags=0x1000|0x10};
        try{
            Marshal.StructureToPtr(file,data.File,false);
            Guid method=new("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            if(WinVerifyTrust(-1,ref method,ref data)!=0)return null;
#pragma warning disable SYSLIB0057
            using var raw=X509Certificate.CreateFromSignedFile(path);
            using var cert=new X509Certificate2(raw);
#pragma warning restore SYSLIB0057
            return cert.GetNameInfo(X509NameType.SimpleName,false);
        }finally{Marshal.FreeHGlobal(data.File);Marshal.FreeCoTaskMem(file.Path);}
    }
}
record StartupItem(string Name,string Source,string Path,string Publisher,string State,string Advice,string Reason,bool Eligible=false)
{
    public string Impact=>"Unmeasured";
    public bool MatchesFilter(string term,bool onlyEligible){
        if(onlyEligible&&!Eligible)return false;
        term=term.Trim();
        return term==""||Name.Contains(term,StringComparison.OrdinalIgnoreCase)||
            Path.Contains(term,StringComparison.OrdinalIgnoreCase)||Publisher.Contains(term,StringComparison.OrdinalIgnoreCase)||
            Source.Contains(term,StringComparison.OrdinalIgnoreCase);
    }
    public StartupItem WithProtection(Options options)=>Eligible&&options.Protected.Concat(options.Games).Any(p=>Same(p,Path))
        ?this with{Eligible=false,Advice="Keep",Reason="Protected application or monitored game"}:this;
    public string Observed {get;init;}="—";
    public StartupItem WithActivity(IEnumerable<ProcessRow> processes){
        if(!Executable(Path))return this;
        var matches=processes.Where(p=>Same(p.Path,Path)).ToArray();
        if(matches.Length==0)return this;
        double? cpu=matches.All(p=>p.Cpu!=null)?matches.Sum(p=>p.Cpu):null;
        long? ram=matches.All(p=>p.Private!=null)?matches.Sum(p=>p.Private):null;
        return this with{Observed=$"{matches.Length} running   ·   CPU {F(cpu)}   ·   Private {Size(ram)}"};
    }
}
static class StartupManager
{
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Approval=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    public const string Missing="<absent>";
    public static bool AllowedName(string name)=>StartupRule.Find(name)!=null;
    public static string? Parse(string name,string command){
        var rule=StartupRule.Find(name);
        return rule?.Matches(command)==true?rule.Path:null;
    }
    static string Status(RegistryKey root,string bucket,string name){
        using var key=root.OpenSubKey(Approval+bucket);
        if(key?.GetValue(name) is not byte[] data)return "Registered";
        return data.Length>=4?BitConverter.ToUInt32(data) switch{2 or 6=>"Enabled*",3 or 7=>"Disabled*",_=>"Unknown"}:"Unknown";
    }
    public static bool Eligible(string name,string command,Options o,bool undo){
        var path=Parse(name,command);
        if(path==null||!Direct(path)||(!undo&&(o.Protected.Concat(o.Games).Any(p=>Same(p,path))||Status(Registry.CurrentUser,"Run",name) is not ("Registered" or "Enabled*"))))return false;
        var rule=StartupRule.Find(name)!;
        if(!rule.Unmanaged((root,policy)=>{
            using var k=root.OpenSubKey(@"Software\Policies\"+policy);
            return k!=null;
        }))return false;
        var publisher=Signature.Publisher(path);
        return rule.Accepts(publisher,o,undo);
    }
    static string Current(RegistryKey k,string name){
        if(k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) is not object value)return Missing;
        Require(k.GetValueKind(name)==RegistryValueKind.String&&value is string&& !Equals(value,Missing),"Unsupported registry type or value");
        return (string)value;
    }
    public static string Current(string name){
        using var key=Registry.CurrentUser.OpenSubKey(Run);
        return key==null?Missing:Current(key,name);
    }
    public static void Set(string name,string original,bool undo){
        Require(Parse(name,original)!=null,"Unsupported startup item");
        using var key=Registry.CurrentUser.OpenSubKey(Run,true)??throw new IOException("Run key unavailable");
        Require(Current(key,name)==(undo?Missing:original),"Startup value changed");
        if(undo)key.SetValue(name,original,RegistryValueKind.String);else key.DeleteValue(name,true);
        key.Flush();
    }
    static string ImagePath(string command){
        var s=Environment.ExpandEnvironmentVariables(command.Trim());
        if(s.StartsWith('"'))return s.Split('"').ElementAtOrDefault(1)??"";
        var end=s.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
        return end>=0?s[..(end+4)]:"Unresolved";
    }
    public static List<StartupItem> Scan(Options o,Action<string> warn,bool full=true,CancellationToken token=default){
        List<StartupItem> rows=[];
        foreach(var (root,sub,source,bucket) in new[]{
            (Registry.CurrentUser,Run,"User Run","Run"),(Registry.LocalMachine,Run,"Machine Run","Run"),
            (Registry.LocalMachine,@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run","Machine 32","Run32"),
            (Registry.CurrentUser,Run+"Once","User RunOnce",""),(Registry.LocalMachine,Run+"Once","Machine RunOnce","")}){
            try{
                using var k=root.OpenSubKey(sub);
                if(k==null)continue;
                foreach(string name in k.GetValueNames()){
                    token.ThrowIfCancellationRequested();
                    if(k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) is not string command||string.IsNullOrWhiteSpace(command))continue;
                    string path=ImagePath(command);
                    var state=bucket==""?"One time":Status(root,bucket,name);
                    bool eligible=full&&source=="User Run"&&k.GetValueKind(name)==RegistryValueKind.String&&TryRead(()=>Eligible(name,command,o,false),false);
                    var pub=full?TryRead(()=>Signature.Publisher(path),null):null;
                    rows.Add(new(string.IsNullOrWhiteSpace(name)?"(Unnamed registration)":name,source,path,pub??"—",state,eligible?"Optional":"Keep",eligible?StartupRule.Find(name)!.Purpose:"Protected, disabled or identity outside approved rules",eligible));
                }
            }catch(Exception e)when(e is not OperationCanceledException){warn(source+" • "+e.Message);}
        }
        foreach(var folder in new[]{Environment.SpecialFolder.Startup,Environment.SpecialFolder.CommonStartup}){
            try{
                var dir=Environment.GetFolderPath(folder);if(!LocalPath(dir)||!Directory.Exists(dir)||!Direct(dir))continue;
                foreach(var path in Directory.EnumerateFiles(dir).Where(f=>!Same(Path.GetFileName(f),"desktop.ini"))){
                    var name=Path.GetFileName(path);
                    rows.Add(new(name,folder.ToString(),path,"—",Status(Registry.CurrentUser,"StartupFolder",name),"Keep","Folder item • links are not followed"));
                }
            }catch(Exception e){warn(e.Message);}
        }
        try{
            using var packages=Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData");
            foreach(var package in packages?.GetSubKeyNames()??[]){
                using var key=packages!.OpenSubKey(package);
                foreach(var taskName in key?.GetSubKeyNames()??[]){
                    using var task=key!.OpenSubKey(taskName);
                    if(task?.GetValue("State") is int state)rows.Add(new(taskName,"Package",package,"—",state switch{2 or 4=>"Enabled*",0 or 1 or 3=>"Disabled*",_=>"Unknown"},"Keep","Package-managed registration • verify in Windows"));
                }
            }
        }catch(Exception e){warn(e.Message);}
        return rows;
    }
    public static void Tasks(List<StartupItem> rows,Action<string> warn,CancellationToken token){
        dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true)!)!;
        try{service.Connect();Walk(service.GetFolder(@"\"));}finally{Marshal.ReleaseComObject(service);}
        void Walk(dynamic folder){
            try{
                foreach(dynamic task in folder.GetTasks(0)){
                    token.ThrowIfCancellationRequested();
                    try{
                        dynamic def=task.Definition;
                        bool startup=false;
                        foreach(dynamic trigger in def.Triggers)if((int)trigger.Type is 8 or 9)startup=true;
                        if(!startup)continue;
                        string path="Managed action";
                        foreach(dynamic a in def.Actions)if((int)a.Type==0){path=a.Path;break;}
                        rows.Add(new(task.Name,"Boot / logon",path,TryRead(()=>Signature.Publisher(Environment.ExpandEnvironmentVariables(path)),null)??"—",task.Enabled?"Enabled":"Disabled","Keep","Scheduled task • may maintain software or devices"));
                    }catch(COMException e){warn(e.Message);}finally{Marshal.ReleaseComObject(task);}
                }
                foreach(dynamic child in folder.GetFolders(0)){
                    if(Same((string)child.Path,@"\Microsoft")){Marshal.ReleaseComObject(child);continue;}
                    Walk(child);
                }
            }catch(COMException e){warn(e.Message);}finally{Marshal.ReleaseComObject(folder);}
        }
    }
}
