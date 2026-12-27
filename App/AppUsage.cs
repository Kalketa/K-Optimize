using System.Windows;
using System.Windows.Controls;

namespace KOptimize;

// Read-only scan projection. A resource total must never authorize an action.
record AppUsage(string Path,int Count,double? Cpu,long? Private,double? Io,string Groups,string Publisher,int Registrations)
{
    public string Name=>System.IO.Path.GetFileName(Path);
    public string CPUUsage=>F(Cpu);
    public string PrivateWS=>Size(Private);
    public string IOUsage=>Io==null?"—":Size(Io)+"/s";
    public string Startup=>Registrations==0?"—":Registrations.ToString();
    public static List<AppUsage> Group(IEnumerable<ProcessRow> rows,IEnumerable<StartupItem> startup){
        var matches=startup.ToLookup(x=>x.Path,StringComparer.OrdinalIgnoreCase);
        List<AppUsage> result=[];
        foreach(var group in rows.GroupBy(r=>r.Path,StringComparer.OrdinalIgnoreCase)){
            if(!Executable(group.Key))continue;
            var publishers=group.Select(r=>r.Publisher).Distinct().ToArray();
            result.Add(new(group.Key,group.Count(),
                group.All(x=>x.Cpu.HasValue)?group.Sum(x=>x.Cpu):null,
                group.All(x=>x.Private.HasValue)?group.Sum(x=>x.Private):null,
                group.All(x=>x.Io.HasValue)?group.Sum(x=>x.Io):null,
                string.Join(", ",group.Select(r=>r.Category).Distinct().Order()),
                publishers.Length==1?publishers[0]:"Mixed",matches[group.Key].Count()));
        }
        return result.OrderByDescending(x=>x.Cpu).ThenByDescending(x=>x.Private).ThenBy(x=>x.Name).ToList();
    }
}

public partial class MainWindow
{
    internal FrameworkElement RenderApps(){
        SelectReview(5);
        Surface.Measure(new Size(794,568));Surface.Arrange(new Rect(0,0,794,568));Surface.UpdateLayout();
        return Surface;
    }
    string startupFilter="";
    bool eligibleOnly;
    static TextBox SearchBox(string label,string term=""){
        var input=new TextBox{Text=term,ToolTip=label,Background=Paint(Tile),Foreground=Paint(Bright),
            BorderBrush=Paint(Edge),Padding=new(8,5,8,5),Width=182,FontSize=12};
        System.Windows.Automation.AutomationProperties.SetName(input,label);
        return input;
    }
    void AppsPage(){
        if(report==null){Put(Card(Txt("Scan the system to group processes by executable path.",12,Dim)));return;}
        var apps=AppUsage.Group(report.Processes,report.Startup);
        var filter=SearchBox("Search by executable, group or publisher");
        Section($"Apps   ·   {apps.Count}",Inline(Symbol("\uE721",Dim,13),filter));
        var table=Table(apps,210,("Application","Name",147,null),("PIDs","Count",54,null),("CPU","CPUUsage",63,"Cpu"),
            ("Private","PrivateWS",86,"Private"),("Read + write","IOUsage",106,"Io"),("Startup","Startup",77,"Registrations"),
            ("Groups","Groups",170,null),("Publisher","Publisher",170,null),("Path","Path",460,null));
        filter.TextChanged+=(_,_)=>{
            var term=filter.Text.Trim();
            table.ItemsSource=apps.Where(x=>x.Path.Contains(term,StringComparison.OrdinalIgnoreCase)||
                x.Groups.Contains(term,StringComparison.OrdinalIgnoreCase)||x.Publisher.Contains(term,StringComparison.OrdinalIgnoreCase)).ToList();
        };
        var details=Txt("Select an app to review its identity and startup entries.",12,Dim);
        var review=Act("Review startup",()=>{
            if(table.SelectedItem is AppUsage app&&app.Registrations>0){
                startupFilter=app.Path;eligibleOnly=false;Go(3);
            }
        },"\uE8B7","",false);
        table.SelectionChanged+=(_,_)=>{
            var app=table.SelectedItem as AppUsage;
            review.IsEnabled=app?.Registrations>0;
            details.Text=app==null?"Select an app.":$"{app.Groups}   ·   {app.Publisher}\n{app.Path}";
        };
        int omitted=report.Processes.Count-apps.Sum(a=>a.Count);
        Put(table,Card(Stack(Pair(details,review),Divider(),
            Txt($"Three-second scan by local executable path. {omitted} processes without a usable path excluded. Incomplete totals show a dash.",12,Dim),
            Note("Private memory excludes shared pages. I/O includes traffic beyond disk. Startup counts matching registrations, including disabled ones. High usage alone is no reason to disable an app."))));
    }
}
