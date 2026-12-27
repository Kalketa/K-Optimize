using System.Windows;
using System.Windows.Controls;

namespace KOptimize;

public partial class MainWindow
{
    void StartupPage(){
        Header(Act("Windows startup",()=>OpenSetting("ms-settings:startupapps")),new Border{Width=8},Act("Scan system",Scan,"\uE721",Accent));
        if(report==null){
            Put(Card(Stack(Txt("Startup inventory",15,Bright,true),Note("Scan to inspect user and machine registrations, startup folders, packaged apps and scheduled logons."))));
        }else{
            var entries=report.Startup.Select(x=>x.WithProtection(options)).OrderByDescending(x=>x.Eligible).ThenBy(x=>x.Name).ToList();
            var table=Table(entries,218,("Application","Name",161,null),("State","State",89,null),("Source","Source",110,null),
                ("Advice","Advice",88,null),("Observed at scan","Observed",280,null),("Boot impact","Impact",100,null),("Publisher","Publisher",170,null),("Path / registration","Path",460,null),
                ("Reason","Reason",320,null));
            int count=entries.Count(x=>x.Eligible);
            var filter=SearchBox("Search name, source, publisher or path",startupFilter);
            var eligible=new CheckBox{Content="Eligible only",IsChecked=eligibleOnly,VerticalAlignment=VerticalAlignment.Center,Margin=new(12,0,10,0)};
            var total=Txt("",12,Aqua,true);
            void Filter(){
                startupFilter=filter.Text;eligibleOnly=eligible.IsChecked==true;
                var shown=entries.Where(x=>x.MatchesFilter(startupFilter,eligibleOnly)).ToList();
                table.ItemsSource=shown;
                total.Text=shown.Count+" / "+entries.Count;
            }
            filter.TextChanged+=(_,_)=>Filter();
            eligible.Click+=(_,_)=>Filter();
            var reset=Act("Reset",()=>{eligible.IsChecked=false;filter.Clear();Filter();});
            Filter();
            var toolbar=Pair(total,Inline(Symbol("\uE721",Dim,13),filter,eligible,reset));
            toolbar.Margin=new(0,0,0,8);
            Put(toolbar);
            var selected=Txt("",12,Dim);
            void ShowHint(){
                selected.Text=table.Items.Count==0?"No matching entries. Reset to see all registrations.":count==0?
                    "No eligible items. Windows startup opens the system controls.":$"{count} eligible overall   ·   Select a row to review it.";
            }
            filter.TextChanged+=(_,_)=>ShowHint();eligible.Click+=(_,_)=>ShowHint();
            reset.Click+=(_,_)=>ShowHint();ShowHint();
            var approve=Act("Approve",()=>{
                if(table.SelectedItem is StartupItem s&&s.Eligible&&options.Startup.Count<16&&!options.Startup.Contains(s.Name,StringComparer.OrdinalIgnoreCase)){
                    options.Startup.Add(s.Name);SaveOptions();Go(3);
                }
            },"\uE73E","",false);
            table.SelectionChanged+=(_,_)=>{
                var s=table.SelectedItem as StartupItem;
                approve.IsEnabled=s is {Eligible:true}&&options.Startup.Count<16&&!options.Startup.Contains(s.Name,StringComparer.OrdinalIgnoreCase)&&gaming==null;
                selected.Text=s==null?"Select an entry.":$"{s.Name}   ·   {s.Publisher}\n{s.Path}\nAt scan   ·   {s.Observed}\n{s.Advice}   ·   {s.Reason}";
            };
            Put(table,Card(Stack(Pair(selected,approve),
                Note("Filters only change the list. All approvals below remain in scope. An asterisk marks an inferred state. Changes made in Windows are outside K-Optimize backups."))));
        }
        Section("Approved startup changes");
        var approved=Stack(Txt("Current user    ·    Enabled  →  Removed from Run    /    Low risk",12,Purple,true),
            Note("Skipping optional apps at sign-in can reduce background work. Open them manually to resume notifications. Undo with Restore. No reboot required."));
        if(options.Startup.Count==0)approved.Children.Add(Note("No entries approved. Only supported, signed apps can be selected.",Aqua));
        foreach(var name in options.Startup.ToArray()){
            approved.Children.Add(Divider());
            approved.Children.Add(Pair(Txt(name,13,Bright,true),Act("Revoke approval",()=>{
                options.Startup.Remove(name);SaveOptions();Go(3);
            })));
        }
        approved.Children.Add(Divider());
        if(options.Startup.Count>0)
            approved.Children.Add(Spread(9,Act("Preview startup",()=>Preview(false),"\uE9D9"),Act("Disable approved",()=>StartProfile(false),"\uE7E8",Accent,gaming==null)));
        else approved.Children.Add(Act("Back to Optimize",()=>SelectReview(0),"\uE72B"));
        Put(Card(approved));
        var pending=history.SelectMany(s=>s.Changes.Where(c=>c.Target.Kind==Kind.Startup&&c.Pending).Select(c=>(s,c))).ToList();
        if(pending.Count>0){
            Section("Saved startup entries");
            foreach(var (s,c) in pending)Put(Card(Pair(Stack(Txt(c.Target.Name,13,Bright,true),Note(c.Result+"   ·   "+c.Before)),Act("Restore",()=>Restore(s,c),"\uE777"))));
        }
    }
    void CleanupPage(){
        Header(Act("Windows storage",()=>OpenSetting("ms-settings:storagesense")),new Border{Width=8},Act("Scan files",ScanFiles,"\uE721",Accent));
        Put(Card(Stack(Pair(Txt("Memory and scan cache",15,Bright,true),Act("RAM check",()=>SelectReview(6),"\uE7F4")),
            Note("Measure pressure and review applications by private RAM. Windows reuses standby memory as needed."),
            Divider(),Pair(Txt("Discard K-Optimize scan results and temporary comparisons. Settings and saved backups stay intact.",12,Dim),
            Act("Clear app cache",ClearReports,"","",HasReports)))));
        Put(Card(Stack(Pair(Txt("Windows Disk Cleanup",15,Bright,true),Act("Review in Windows",OpenDiskCleanup,"\uE8A7","",CanOpenDiskCleanup())),
            Note("Review temporary files or Delivery Optimization files if offered. Leave Downloads, Recycle Bin, drivers, rollback files and shader caches unchecked. Windows controls deletion. It can be permanent."))));
        Put(Card(Stack(Txt("Old Windows diagnostics",15,Bright,true),Note("Review local crash dumps and Windows Error Reporting temporary files older than 30 days. Locked files, links and unrecognized formats are excluded."),
            Divider(),Txt("Permanent deletion    /    Moderate risk",12,"#F5CB96",true),Note("Free storage at the cost of diagnostic history. Deleted files cannot be restored by K-Optimize. No restart required."))));
        if(cleanup==null){
            Put(Card(Txt("Scan files to estimate reclaimable storage. Scanning is read-only.",12,Aqua)));return;
        }
        Put(Card(Txt(retained,12,Dim)));
        Section($"{cleanup.Count} candidates    ·    {Size(cleanup.Sum(f=>f.Bytes))} logical size");
        if(cleanup.Count==0){Put(Card(Txt("No eligible diagnostic files found.",12,Aqua)));return;}
        var rows=cleanup.OrderByDescending(x=>x.Bytes).Select(x=>new{File=x,Name=Path.GetFileName(x.Path),Category=x.Category,
            SizeText=x.SizeText,Bytes=x.Bytes,Modified=x.Modified.ToLocalTime().ToString("g"),Date=x.Modified,Path=x.Path}).ToList();
        var table=Table(rows,203,("File","Name",196,null),("Size","SizeText",80,"Bytes"),("Category","Category",155,null),("Modified","Modified",135,"Date"),("Path","Path",440,null));
        var files=rows.ToDictionary(x=>(object)x,x=>x.File,ReferenceEqualityComparer.Instance);
        table.SelectionMode=DataGridSelectionMode.Extended;
        var selected=Txt("Use Ctrl or Shift to select files.",12,Dim);
        DisposableFile[] chosen=[];
        var remove=Act("Review deletion",()=>DeleteFiles(chosen),"\uE74D","#964459",false);
        table.SelectionChanged+=(_,_)=>{
            chosen=table.SelectedItems.Cast<object>().Where(files.ContainsKey).Select(x=>files[x]).ToArray();
            selected.Text=chosen.Length==0?"Use Ctrl or Shift to select files.":chosen.Length+" selected   ·   "+Size(chosen.Sum(x=>x.Bytes))+
                (chosen.Length==1?"\n"+chosen[0].Path:"");
            remove.IsEnabled=chosen.Length>0;
        };
        Put(table,Card(Pair(selected,remove)));
    }
    void RestorePage(){
        var pending=history.Where(x=>x.Pending).OrderByDescending(x=>x.Time).ToArray();
        var game=pending.FirstOrDefault(x=>x.Gaming);
        var last=pending.FirstOrDefault();
        Header(Act("Restore all",()=>Restore(),"\uE777",Accent,last!=null));
        if(store.Errors.Count>0)Put(Card(Txt(string.Join("\n",store.Errors.Distinct()),12,"#F0BA97")));
        Put(Card(Stack(Txt(last==null?"No changes pending":$"{pending.Sum(s=>s.Changes.Count(x=>x.Pending))} changes awaiting restore",15,Bright,true),
            Note("Only saved values can be restored. Newer conflicting values are preserved. Review any interrupted session below."),
            Divider(),Spread(9,Act("Undo last optimization",()=>Restore(last),"\uE7A7","",last!=null),
                Act("Restore gaming session",()=>Restore(game),"\uE7FC","",game!=null)))));
        if(history.Count==0)return;
        Section("Session history");
        int visible=0;
        foreach(var s in history.OrderByDescending(x=>x.Pending).ThenByDescending(x=>x.Time)){
            if(!s.Pending&&visible>=historyLimit)continue;
            visible++;
            var section=Stack(Pair(Txt(s.Profile+"   ·   "+s.Time.LocalDateTime.ToString("g"),13,Bright,true),Txt(s.State,12,s.Pending?Purple:Aqua,true)),
                Note("System Restore   ·   "+s.RestorePoint));
            foreach(var c in s.Changes){
                section.Children.Add(Divider());
                string State(string value)=>value==StartupManager.Missing?"Absent":plans.GetValueOrDefault(value,value);
                var identifying=Txt(OptimizationEngine.Label(c)+"   ·   "+c.Result,13,Bright,true);
                identifying.ToolTip=c.Id.ToString();
                var item=Stack(identifying,Note(State(c.Before)+"  →  "+State(c.After),Purple,4),Note(c.Reason+"   ·   "+c.Verification,Dim,4));
                if(c.Result=="Conflict"){
                    var buttons=Stack(Act("Retry restore",()=>Restore(s,c)),new Border{Height=5},Act("Keep current",()=>KeepNewer(s,c)));
                    section.Children.Add(Pair(item,buttons));
                }else section.Children.Add(c.Pending?Pair(item,Act("Restore",()=>Restore(s,c),"\uE777")):item);
            }
            if(s.Before is not null||s.After is not null){
                section.Children.Add(Divider());
                section.Children.Add(Measurements(s.Before,s.After));
            }
            Put(Card(section));
        }
        if(history.Count>visible)Put(Act("Show earlier sessions",()=>{historyLimit+=15;Go(5);}));
    }
    int historyLimit=15;
    static StackPanel Measurements(Measurement? a,Measurement? b){
        var box=new StackPanel();
        void Row(string key,string before,string after,string color=Bright){
            var row=Spread(4,Txt(key,12,Dim),Txt(before,12,color,true),Txt(after,12,color,true));
            row.Margin=new(0,2,0,2);box.Children.Add(row);
        }
        Row("Sample","Before","After",Aqua);
        Row("Mean CPU",F(a?.Cpu),F(b?.Cpu));
        Row("Background CPU",F(a?.Background),F(b?.Background));
        if(a?.Gpu!=null||b?.Gpu!=null)Row("Busiest GPU engine",F(a?.Gpu),F(b?.Gpu));
        Row("Memory used",Size(a?.Used),Size(b?.Used));
        Row("Available memory",Size(a?.Available),Size(b?.Available));
        Row("Disk activity",F(a?.Disk),F(b?.Disk));
        Row("Processes",a?.Processes.ToString()??"—",b?.Processes.ToString()??"—");
        Row("Startup apps",a?.Startup?.ToString()??"—",b?.Startup?.ToString()??"—");
        box.Children.Add(Note("10-second samples. Background CPU estimates accessible processes outside the foreground and K-Optimize. A dash means unavailable. Workload changes affect results.",Faint));
        return box;
    }
    void LogsPage(){
        Header(Act("Refresh",()=>Go(7),"\uE72C"));
        if(store.Errors.Count>0)Put(Card(Txt(string.Join("\n",store.Errors.Distinct()),12,"#F0BA97")));
        if(report?.Warnings.Count>0)Put(Card(Stack(Txt("Scan notices",13,Bright,true),Note(string.Join("\n",report.Warnings.Distinct())))));
        if(!string.IsNullOrWhiteSpace(summary))Put(Card(Txt(summary,12,Aqua)));
        Section("Recent activity",Act("View sessions",()=>Go(5),"\uE81C"));
        var logs=new TextBox{IsReadOnly=true,Text=string.IsNullOrWhiteSpace(logText)?"No activity recorded.":logText,FontSize=12,
            Background=Paint(Tile),Foreground=Paint(Dim),BorderThickness=new(0),TextWrapping=TextWrapping.Wrap,Height=335,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Put(Card(logs));
    }
}
