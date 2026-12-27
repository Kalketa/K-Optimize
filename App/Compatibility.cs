namespace KOptimize;

static class Compatibility
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Display {
        public uint Size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
    }
    [DllImport("user32",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool EnumDisplayDevicesW(nint device,uint index,ref Display info,uint flags);
    internal static string[] Displays(){
        List<string> adapters=[];
        for(uint i=0;i<64;i++){
            Display info=new(){Size=(uint)Marshal.SizeOf<Display>()};
            if(!EnumDisplayDevicesW(0,i,ref info,0))break;
            if((info.Flags&1)!=0&&(info.Flags&8)==0)adapters.Add(info.Description);
        }
        return adapters.ToArray();
    }
    internal static string Graphics(IEnumerable<string> primary,Func<string[]> fallback){
        static string[] Names(IEnumerable<string> source)=>source.Where(s=>!string.IsNullOrWhiteSpace(s))
            .Select(s=>s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var names=Names(primary);
        if(names.Length==0)names=TryRead(()=>Names(fallback()),[]);
        return names.Length==0?"Unavailable":string.Join(" / ",names);
    }
    internal static string Processor(string? cpu,string? vendor,int logical){
        string label=string.IsNullOrWhiteSpace(cpu)?$"{logical} logical processors":cpu.Trim();
        return string.IsNullOrWhiteSpace(vendor)?label:label+" • "+vendor.Trim();
    }
    // No paths, hardware names, process names, user-controlled strings or log lines.
    internal static string Report(Live? sample,ScanReport? scan,bool high,int dpi){
        string Has(bool value)=>value?"available":"unavailable";
        string Signal(double? value)=>sample==null?"not sampled":Has(value.HasValue);
        string state=scan==null?"not run":scan.Warnings.Count==0?"complete":$"partial ({scan.Warnings.Count} notices)";
        var version=typeof(Compatibility).Assembly.GetName().Version?.ToString(3);
        return $"K-Optimize {version} · Windows build {Environment.OSVersion.Version.Build} · {RuntimeInformation.OSArchitecture} · {dpi}% scale\n"+
            $"CPU {Signal(sample?.Cpu)} · GPU {Signal(sample?.Gpu)} · Disk {Signal(sample?.Disk)}\n"+
            $"High performance plan {Has(high)} · Scan {state}";
    }
}
