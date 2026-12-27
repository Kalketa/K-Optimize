using System.Windows;
using System.Windows.Controls;

namespace KOptimize;

record CommitSample(double Used,double Limit)
{
    [StructLayout(LayoutKind.Sequential)]
    struct PerformanceInfo {
        public uint Size;
        public nuint Commit,Limit,Peak,Physical,Available,Cache,Kernel,Paged,NonPaged,PageSize;
        public uint Handles,Processes,Threads;
    }
    [DllImport("kernel32",SetLastError=true)]
    static extern bool K32GetPerformanceInfo(out PerformanceInfo info,uint size);
    public static CommitSample? Read(){
        if(!K32GetPerformanceInfo(out var info,(uint)Marshal.SizeOf<PerformanceInfo>()))return null;
        return FromPages(info.Commit,info.Limit,info.PageSize);
    }
    internal static CommitSample? FromPages(ulong count,ulong limit,ulong pageSize)=>
        limit==0||pageSize==0||count>limit?null:new(count*(double)pageSize,limit*(double)pageSize);
}

record AppMemory(string Path,int Processes,long Bytes,long? Change){
    public string Name=>System.IO.Path.GetFileName(Path);
    public string Used=>Size(Bytes);
    public string Delta=>Change.HasValue?Comparison.Delta(0,Change,"bytes"):"—";
}
record RamResult(DateTimeOffset Time,Live Last,double Available,double Lowest,int LowSignals,int Signals,
    CommitSample? Commit,double? PageInputs,List<AppMemory> Apps,int Omitted)
{
    public string Pressure=>LowSignals>0?$"Windows signalled low RAM in {LowSignals} of {Signals} readable samples. Save your work and review unused apps.":
        Signals==0?"Windows memory pressure signal unavailable.":$"No low-memory signal in {Signals} readable samples.";
    public static List<AppMemory> Group(IEnumerable<Sample> processes,RamResult? previous){
        var old=previous?.Apps.ToDictionary(a=>a.Path,a=>a.Bytes,StringComparer.OrdinalIgnoreCase);
        List<AppMemory> rows=[];
        foreach(var group in processes.GroupBy(s=>s.Path,StringComparer.OrdinalIgnoreCase)){
            if(!Executable(group.Key)||group.Any(p=>p.Private==null||p.Private<0||p.Private>p.Ram))continue;
            long total=group.Sum(s=>s.Private!.Value);
            long? delta=old!=null&&old.TryGetValue(group.Key,out var value)?total-value:null;
            rows.Add(new(group.Key,group.Count(),total,delta));
        }
        return rows.OrderByDescending(x=>x.Bytes).ThenBy(x=>x.Name).ToList();
    }
    public static RamResult Take(RamResult? previous,ProgressReporter progress,CancellationToken token){
        token.ThrowIfCancellationRequested();
        using var monitor=new PerformanceMonitor(memoryOnly:true);
        List<Live> samples=[];List<double?> pages=[];
        const int n=10;
        progress.Phase("Memory pressure",n+1);
        for(int i=1;i<=n;i++){
            progress.Current($"RAM and disk-backed page reads • {i} of {n}");
            if(token.WaitHandle.WaitOne(1000))token.ThrowIfCancellationRequested();
            samples.Add(monitor.Read());pages.Add(monitor.PageInputs);
            progress.End();
        }
        progress.Current("Grouping private working sets");
        token.ThrowIfCancellationRequested();
        var processes=SystemScanner.Snapshot(true);
        if(processes.Values.Any(p=>p.Private==null)){
            try{PerformanceMonitor.PrivateMemory(processes);}
            catch(Exception e){progress.Note("Private memory fallback unavailable • "+e.Message);}
        }
        token.ThrowIfCancellationRequested();
        var apps=Group(processes.Values,previous);
        var commit=CommitSample.Read();
        progress.End();
        return new(DateTimeOffset.Now,samples[^1],samples.Average(x=>(double)x.Available),samples.Min(x=>(double)x.Available),
            samples.Count(x=>x.Low==true),samples.Count(x=>x.Low.HasValue),commit,
            pages.All(x=>x.HasValue)?pages.Average():null,apps,processes.Count-apps.Sum(a=>a.Processes));
    }
}

public partial class MainWindow
{
    RamResult? memoryBaseline,memoryFollowup;
    async void MeasureRam(bool reset)=>await Work("RAM check",async(p,t)=>{
        var previous=reset?null:memoryBaseline;
        var reading=await Task.Run(()=>RamResult.Take(previous,p,t),t);
        t.ThrowIfCancellationRequested();
        if(reset){memoryBaseline=reading;memoryFollowup=null;}
        else memoryFollowup=reading;
        live=reading.Last;
        summary=reading.Pressure;p.Note(summary);
        page=1;reviewTab=6;lastReview=report;
    });
    void MemoryPage(){
        var baseline=memoryBaseline;var current=memoryFollowup??baseline;
        Put(Card(Stack(Pair(Txt("RAM check",15,Bright,true),Txt("Read-only   ·   10 seconds",12,Aqua,true)),
            Note("Take a baseline, save your work and manually close unused tabs or apps. Repeat under the same workload to see the difference."),
            Divider(),Spread(8,Act(baseline==null?"Measure baseline":"Replace baseline",()=>MeasureRam(true),"\uE916",baseline==null?Accent:""),
                Act("Measure again",()=>MeasureRam(false),"\uE916",baseline==null?"":Accent,baseline!=null)))));
        if(current!=null){
            var m=current.Last;
            var pressure=Stack(Pair(Txt("Memory pressure",14,Bright,true),Txt(current.Time.LocalDateTime.ToString("T"),12,Dim)),
                Note(current.Pressure,current.LowSignals>0?"#F5CB96":Aqua),Divider());
            void PairValues(string a,string v,string b,string w){
                var line=Spread(10,Pair(Txt(a,12,Dim),Txt(v,12,Bright,true)),Pair(Txt(b,12,Dim),Txt(w,12,Bright,true)));
                line.Margin=new(0,3,0,3);pressure.Children.Add(line);
            }
            PairValues("Mean available",Size(current.Available),"Minimum available",Size(current.Lowest));
            PairValues("In use",Size(m.Used),"Physical RAM",Size(m.Total));
            PairValues("Cache counter",Size(m.Cached),"Standby",Size(m.Standby));
            PairValues("Committed",Size(current.Commit?.Used),"Commit limit",Size(current.Commit?.Limit));
            PairValues("Page inputs / s",F(current.PageInputs,""),"Available change",memoryFollowup==null?"—":Comparison.Delta(baseline!.Available,current.Available,"bytes"));
            if(memoryFollowup!=null)pressure.Children.Add(Note($"Baseline {baseline!.Time.LocalDateTime:T}   ·   Mean available {Size(baseline.Available)}   ·   Now {Size(current.Available)}",Aqua));
            pressure.Children.Add(Note("Standby is reusable and overlaps available memory. Commit includes virtual memory. Page inputs include mapped files. A high count alone does not establish a shortage."));
            Put(Card(pressure));
            var table=Table(current.Apps,213,("Application","Name",170,null),("PIDs","Processes",61,null),
                ("Private RAM","Used",105,"Bytes"),("Change","Delta",110,"Change"),("Path","Path",460,null));
            var detail=Txt("Select an app to look for matching sign-in entries.",12,Dim);
            var startup=Act("Review startup",()=>{
                startupFilter=(table.SelectedItem as AppMemory)?.Path??"";
                eligibleOnly=false;
                Go(3);
                if(report==null)Scan();
            },"\uE768");
            table.SelectionChanged+=(_,_)=>{
                if(table.SelectedItem is not AppMemory app){detail.Text="Select an app to look for matching sign-in entries.";return;}
                var matches=report?.Startup.Where(s=>Same(s.Path,app.Path)).Select(s=>s.WithProtection(options)).ToList();
                string state=matches==null?"Review startup will run a read-only scan.":
                    $"{matches.Count} matching registrations   ·   {matches.Count(x=>x.Eligible)} eligible for review";
                detail.Text=app.Path+"\n"+state;
            };
            Section("Private RAM by app",startup);
            Put(table,Card(Stack(detail,Note($"End of each sample. Changes compare full paths, including changes in process count. {current.Omitted} processes excluded for incomplete data. No app is closed or trimmed."))));
        }
        Put(Card(Stack(Txt("Ways to reduce background RAM",14,Bright,true),
            Note("Chrome → Settings → Performance → Memory Saver. Edge → Settings → System and performance → Sleeping tabs. Keep calls, streams and unsaved sites active. Tabs may reload."),
            Divider(),Pair(Txt("Check which apps can stay closed after the next sign-in.",12,Dim),Act("Scan system",Scan,"\uE721")))));
    }
    internal FrameworkElement RenderRam(RamResult sample){
        memoryBaseline=sample;SelectReview(6);
        Surface.Measure(new Size(794,568));Surface.Arrange(new Rect(0,0,794,568));Surface.UpdateLayout();
        return Surface;
    }
    internal bool HasReports=>quickResult.Length>0||report!=null||lastReview!=null||cleanup!=null||memoryBaseline!=null||measurements.A!=null||comparison.Length>0||gameFrames.Count>0||gameTests.Count>0||reviewed.Count>0;
    internal void DiscardReports(){
        ForgetPreview();
        report=lastReview=null;cleanup=null;memoryBaseline=memoryFollowup=null;
        measurements.Clear();comparison=retained=startupFilter="";eligibleOnly=false;
        gameTests.Clear();gameFrames.Clear();reviewed.Clear();
        reviewTab=0;
    }
    void ClearReports(){
        if(!Confirm("Discard current scans, RAM and comparison results? You can rescan. No files, backups, Windows memory or other applications will be changed."))return;
        _=Work("Clear app cache",(p,t)=>{
            p.Phase("K-Optimize cache",1);p.Current("Releasing temporary reports");
            t.ThrowIfCancellationRequested();DiscardReports();p.End();
            summary="Temporary reports discarded. The runtime decides when to reuse memory.";
            p.Note(summary);return Task.CompletedTask;
        });
    }
    static string DiskTool=>Path.Combine(Environment.SystemDirectory,"cleanmgr.exe");
    static bool CanOpenDiskCleanup()=>TryRead(()=>Direct(DiskTool)&&File.Exists(DiskTool),false);
    void OpenDiskCleanup(){
        if(!Confirm("Open Windows Disk Cleanup for manual review? Deselect all categories you do not intend to delete. Windows deletion is permanent and outside K-Optimize recovery."))return;
        try{
            Require(CanOpenDiskCleanup(),"Windows Disk Cleanup is unavailable. Use Windows storage.");
            Process.Start(new ProcessStartInfo(DiskTool){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory})?.Dispose();
        }catch(Exception e){Alert(e.Message);}
    }
}
