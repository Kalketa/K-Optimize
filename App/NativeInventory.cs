namespace KOptimize;
static class NativeServices
{
    [StructLayout(LayoutKind.Sequential)] struct Entry
    {
        public nint Name,Display;
        public uint Type,State,Controls,Error,SpecificError,CheckPoint,Wait;
        public int Pid; public uint Flags;
    }
    [DllImport("advapi32",SetLastError=true)] static extern nint OpenSCManagerW(nint machine,nint database,uint access);
    [DllImport("advapi32")] static extern bool CloseServiceHandle(nint handle);
    [DllImport("advapi32",SetLastError=true)] static extern bool EnumServicesStatusExW(nint scm,uint info,uint type,uint state,nint buffer,uint size,out uint needed,out uint returned,ref uint resume,nint group);
    public static void Read(HashSet<int> ids,List<string> rows){
        var scm=OpenSCManagerW(0,0,4); // SC_MANAGER_ENUMERATE_SERVICE
        if(scm==0)throw new Win32Exception();
        const int size=256*1024;
        var ptr=Marshal.AllocHGlobal(size);
        try{
            uint resume=0;
            do{
                var ok=EnumServicesStatusExW(scm,0,0x30,3,ptr,size,out _,out var count,ref resume,0);
                if(!ok&&(Marshal.GetLastWin32Error()!=234||count==0))throw new Win32Exception();
                for(int i=0;i<count;i++){
                    var row=Marshal.PtrToStructure<Entry>(ptr+i*Marshal.SizeOf<Entry>());
                    if(row.Pid>0)ids.Add(row.Pid);
                    var state=row.State switch {1=>"Stopped",4=>"Running",7=>"Paused",_=>"Transition"};
                    rows.Add($"{Marshal.PtrToStringUni(row.Name)}   •   {state}   •   PID {row.Pid}   •   {Marshal.PtrToStringUni(row.Display)}");
                }
                if(ok)break;
            }while(resume!=0);
        }finally{Marshal.FreeHGlobal(ptr);CloseServiceHandle(scm);}
    }
}
sealed partial class PerformanceMonitor
{
    public static void PrivateMemory(Dictionary<int,Sample> samples){
        Require(PdhOpenQueryW(0,0,out var q)==0,"PDH unavailable");
        try{
            string prefix=OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)?@"\Process V2(*)\":@"\Process(*)\";
            if(PdhAddEnglishCounterW(q,prefix+"ID Process",0,out var process)!=0){
                prefix=@"\Process(*)\";
                Require(PdhAddEnglishCounterW(q,prefix+"ID Process",0,out process)==0,"Process IDs unavailable");
            }
            Require(PdhAddEnglishCounterW(q,prefix+"Working Set - Private",0,out var memory)==0,"Private memory unavailable");
            Require(PdhAddEnglishCounterW(q,prefix+"Working Set",0,out var total)==0,"Working set unavailable");
            Require(PdhCollectQueryData(q)==0,"PDH collection failed");
            var ids=Values(process);var working=Values(total);
            foreach(var (name,bytes) in Values(memory)){
                if(!ids.TryGetValue(name,out var id)||id<=0||!samples.TryGetValue((int)id,out var sample))continue;
                if(sample.Private==null&&working.TryGetValue(name,out var ws)&&ws>=bytes&&bytes>=0)
                    samples[(int)id]=sample with{Private=(long)bytes,Ram=(long)ws};
            }
        }finally{PdhCloseQuery(q);}
    }
    static Dictionary<string,double> Values(nint counter){
        uint size=0;
        PdhGetFormattedCounterArrayW(counter,512,ref size,out _,0);
        Require(size is >0 and <=8388608,"Missing performance values");
        var ptr=Marshal.AllocHGlobal((int)size);
        try{
            Require(PdhGetFormattedCounterArrayW(counter,512,ref size,out var count,ptr)==0,"Counter list changed");
            Dictionary<string,double> result=[];
            for(int i=0;i<count;i++){
                var item=Marshal.PtrToStructure<Item>(ptr+i*Marshal.SizeOf<Item>());
                if(item.Data.Status<=1&&Marshal.PtrToStringUni(item.Name) is string name)
                    if(!result.TryAdd(name,item.Data.Number))result[name]=-1;
            }
            return result;
        }finally{Marshal.FreeHGlobal(ptr);}
    }
}
