using System.Windows;
using System.Windows.Controls;

namespace KOptimize;

record CpuContributor(string Name,int Pid,double Cpu,double Peak,int Active,int Observed)
{
    public string Activity=>$"Peak {F(Peak,"%","0.00")}   ·   Active in {Active}/{Observed} samples";
}
sealed class BackgroundSamples
{
    readonly Dictionary<(int Pid,long Created,string Name),(double Sum,double Peak,int Active,int Observed)> totals=[];
    internal int Intervals {get;private set;}
    public double? Add(Dictionary<int,Sample> before,Dictionary<int,Sample> after,double elapsed,int foreground,int previous){
        if(elapsed<=0||foreground<=0||foreground!=previous)return null;
        double total=0;
        bool measured=false;
        foreach(var p in after.Values){
            if(p.Id<=0||p.Id==foreground||p.Id==Environment.ProcessId)continue;
            if(SystemScanner.Usage(p,before,elapsed) is not double cpu)continue;
            measured=true;total+=cpu;
            var key=(p.Id,p.Start,p.Name);
            var old=totals.GetValueOrDefault(key);
            totals[key]=(old.Sum+cpu,Math.Max(old.Peak,cpu),old.Active+(cpu>0?1:0),old.Observed+1);
        }
        if(!measured)return null;
        Intervals++;return total;
    }
    public List<CpuContributor> Top()=>totals.Where(x=>x.Value.Active>0).OrderByDescending(x=>x.Value.Sum).Take(3)
        .Select(x=>new CpuContributor(x.Key.Name,x.Key.Pid,x.Value.Sum/Intervals,x.Value.Peak,x.Value.Active,x.Value.Observed)).ToList();
}
record Reading(DateTimeOffset Completed,Measurement Metrics,List<CpuContributor> Leaders,int Intervals);
sealed class Comparison
{
    public void Clear(){A=null;B=null;}
    public Reading? A {get;private set;}
    public Reading? B {get;private set;}
    public void Record(bool baseline,Reading value){
        if(baseline){A=value;B=null;}
        else{Require(A!=null,"Capture the first sample before comparing.");B=value;}
    }
    public static string Delta(double? a,double? b,string suffix="",string format="0.0"){
        if(a==null||b==null||!double.IsFinite(b.Value-a.Value))return "—";
        double d=b.Value-a.Value;
        if(suffix=="bytes")return (d>0?"+":d<0?"−":"")+Size(Math.Abs(d));
        return F(d,suffix,"+"+format+";−"+format+";"+format);
    }
}
public partial class MainWindow
{
    readonly Comparison measurements=new();

    async void CaptureReading(bool baseline)=>await Work(baseline?"Measure baseline":"Measure comparison",async (p,t)=>{
        var contributors=new BackgroundSamples();
        var result=await Task.Run(()=>Measurement.Take(p,baseline?"Baseline":"Comparison",t,contributors),t);
        t.ThrowIfCancellationRequested();
        measurements.Record(baseline,new(DateTimeOffset.Now,result,contributors.Top(),contributors.Intervals));
        summary="Measurement complete. No Windows settings changed.";
        p.Note(summary);
        reviewTab=4;lastReview=report;page=1;
    });

    void ComparePage(){
        var left=measurements.A;var right=measurements.B;
        string At(Reading? point)=>point==null?"Awaiting sample":point.Completed.ToLocalTime().ToString("HH:mm:ss");
        var buttons=Spread(10,
            Act(left==null?"Measure baseline":"Replace baseline",()=>CaptureReading(true),"\uE916",left==null?Accent:""),
            Act(right==null?"Measure again":"Repeat comparison",()=>CaptureReading(false),"\uE916",left!=null?Accent:"",left!=null));
        Put(Card(Stack(Pair(Txt("Compare system load",15,Bright,true),Txt("Read-only   ·   10 s each",12,Aqua,true)),
            Note("Keep the workload and foreground app the same for both runs. Replacing the baseline clears the comparison. Results stay in memory until you exit."),
            Divider(),buttons)));
        if(left==null)return;
        var a=left.Metrics;var b=right?.Metrics;
        var rows=Stack();
        void Line(string title,string first,string second,string diff,bool heading=false){
            var grid=new Grid{Margin=new Thickness(0,3,0,3)};
            string[] cells=[title,first,second,diff];
            for(int i=0;i<4;i++){
                grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(i==0?1.38:1,GridUnitType.Star)});
                var cell=Txt(cells[i],12,heading?Aqua:i==0?Dim:i==3?Purple:Bright,heading||i==3);
                if(i!=0)cell.HorizontalAlignment=HorizontalAlignment.Right;
                Grid.SetColumn(cell,i);grid.Children.Add(cell);
            }
            rows.Children.Add(grid);
        }
        Line("Sample completed",At(left),At(right),"Change",true);rows.Children.Add(Divider());
        Line("Mean CPU",F(a.Cpu),F(b?.Cpu),Comparison.Delta(a.Cpu,b?.Cpu," pp"));
        Line("Background CPU",F(a.Background),F(b?.Background),Comparison.Delta(a.Background,b?.Background," pp"));
        Line("Memory used",Size(a.Used),Size(b?.Used),Comparison.Delta(a.Used,b?.Used,"bytes"));
        Line("Available RAM",Size(a.Available),Size(b?.Available),Comparison.Delta(a.Available,b?.Available,"bytes"));
        Line("Disk activity",F(a.Disk),F(b?.Disk),Comparison.Delta(a.Disk,b?.Disk," pp"));
        Line("Processes",a.Processes.ToString(),b?.Processes.ToString()??"—",Comparison.Delta(a.Processes,b?.Processes,"","0"));
        Line("Startup apps",a.Startup?.ToString()??"—",b?.Startup?.ToString()??"—",Comparison.Delta(a.Startup,b?.Startup,"","0"));
        rows.Children.Add(Note("pp = percentage points. A dash means no comparable reading.",Faint));
        Put(Card(rows));
        Section("Largest measured background CPU contributions");
        StackPanel Leaders(Reading reading){
            var group=Stack(Txt(At(reading)+"   ·   "+reading.Intervals+" valid intervals",12,Aqua,true));
            foreach(var leader in reading.Leaders){
                var name=Txt(leader.Name+"  ·  "+leader.Pid,12,Dim);
                name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
                var row=Pair(name,Txt(F(leader.Cpu,"%","0.00"),12,Bright,true));row.Margin=new(0,6,0,0);
                group.Children.Add(row);
                group.Children.Add(Note(leader.Activity,Faint,2));
            }
            if(reading.Leaders.Count==0)group.Children.Add(Note("No positive CPU contribution measured."));
            return group;
        }
        Put(Card(Stack(right==null?Leaders(left):Spread(15,Leaders(left),Leaders(right)),
            Note("Only accessible processes outside the stable foreground app and K-Optimize are counted. A high reading alone does not mean an app is safe to close.",Faint,12))));
    }

    internal FrameworkElement RenderComparison(Reading first,Reading next){
        measurements.Record(true,first);measurements.Record(false,next);
        SelectReview(4);
        Surface.Measure(new Size(794,568));Surface.Arrange(new Rect(0,0,794,568));Surface.UpdateLayout();
        return Surface;
    }
}
