namespace KOptimize;

enum ManualPreset { None, Quiet, Power, Both }

// This feature only ever addresses the current instance of K-Optimize.
static class UtilityEco
{
    internal static readonly Target ThisLaunch=new(Kind.Eco,Guid.NewGuid().ToString("N"));
    const int ProcessPowerThrottling=4;
    [StructLayout(LayoutKind.Sequential)] struct Policy { public uint Version,Control,State; }
    [DllImport("kernel32")] static extern nint GetCurrentProcess();
    [DllImport("kernel32",SetLastError=true)] static extern bool GetProcessInformation(nint process,int kind,ref Policy data,uint size);
    [DllImport("kernel32",SetLastError=true)] static extern bool SetProcessInformation(nint process,int kind,ref Policy data,uint size);
    static readonly uint Bytes=(uint)Marshal.SizeOf<Policy>();
    internal static string Decode(uint version,uint control,uint state)=>(version,control,state) switch{
        (1,0,0)=>"System",(1,1,1)=>"Eco",_=>throw new InvalidOperationException("Existing power policy preserved.")
    };
    internal static string Read(Target target){
        // A past instance ended with its own power policy. Never restore against another process.
        if(target!=ThisLaunch)return "System";
        Require(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000),"EcoQoS requires Windows 11.");
        var data=new Policy{Version=1};
        if(!GetProcessInformation(GetCurrentProcess(),ProcessPowerThrottling,ref data,Bytes))throw new Win32Exception();
        return Decode(data.Version,data.Control,data.State);
    }
    internal static void Set(Target target,bool enabled){
        Require(target==ThisLaunch&&Read(target)==(enabled?"System":"Eco"),"Application power policy changed.");
        uint mask=enabled?1u:0u;
        var data=new Policy{Version=1,Control=mask,State=mask};
        if(!SetProcessInformation(GetCurrentProcess(),ProcessPowerThrottling,ref data,Bytes))throw new Win32Exception();
    }
}
