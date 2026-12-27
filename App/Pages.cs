using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Data;
using System.Windows.Shapes;
using System.Collections;

namespace KOptimize;

public partial class MainWindow
{
    const string Aqua="#61E1DF",Purple="#BBA7FF",Bright="#F2F3FF",Dim="#B2B5CD",Faint="#989DBA",Accent="#7452DA",Edge="#2C2E3A",Tile="#1B1C25";
    static SolidColorBrush Paint(string hex){
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
    static TextBlock Txt(string text,double size=13,string color=Bright,bool bold=false){
        return new(){Text=text,FontSize=size,Foreground=Paint(color),TextWrapping=TextWrapping.Wrap,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
    }
    static TextBlock Symbol(string code,string color,double size=15)=>new(){
        Text=code,FontFamily=new FontFamily("Segoe MDL2 Assets"),Foreground=Paint(color),FontSize=size,
        VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,8,0)};
    static StackPanel Stack(params UIElement[] elements){
        var box=new StackPanel();
        foreach(var element in elements)box.Children.Add(element);
        return box;
    }
    static StackPanel Inline(params UIElement[] elements){
        var box=Stack(elements);box.Orientation=Orientation.Horizontal;return box;
    }
    static DockPanel Pair(FrameworkElement left,FrameworkElement right){
        var panel=new DockPanel();
        right.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(right,Dock.Right);
        panel.Children.Add(right);panel.Children.Add(left);
        return panel;
    }
    static Border Card(UIElement content,double padding=14,double bottom=12)=>new(){
        Background=Paint(Tile),BorderBrush=Paint(Edge),BorderThickness=new(1),
        CornerRadius=new(11),Padding=new(padding),Margin=new(0,0,0,bottom),Child=content};
    static Border Divider()=>new(){Height=1,Background=Paint(Edge),Margin=new(0,9,0,9)};
    static TextBlock Note(string message,string color=Dim,double space=7){
        var t=Txt(message,12,color); t.Margin=new(0,space,0,0);return t;
    }
    static Button Act(string title,Action click,string icon="",string color="",bool enabled=true){
        var button=new Button{FontSize=12,IsEnabled=enabled,MinHeight=33,Padding=new(11,8,11,8)};
        AutomationProperties.SetName(button,title);
        if(icon!=""){
            var label=Txt(title,12,Bright,true);
            button.Content=Inline(Symbol(icon,Bright,14),label);
        }else button.Content=title;
        if(color!="")button.Background=Paint(color);
        button.Click+=(_,_)=>click();
        return button;
    }
    static UniformGrid Spread(double gap,params FrameworkElement[] elements){
        var box=new UniformGrid{Columns=elements.Length,Rows=1,Margin=new(-gap/2,0,-gap/2,0)};
        foreach(var item in elements){
            item.Margin=new(gap/2,item.Margin.Top,gap/2,item.Margin.Bottom);box.Children.Add(item);
        }
        return box;
    }
    CheckBox Choice(string title,bool initial,Action<bool> changed,bool enabled=true){
        var control=new CheckBox{Content=title,IsChecked=initial,IsEnabled=enabled,FontWeight=FontWeights.SemiBold};
        control.Click+=(_,_)=>{changed(control.IsChecked==true);SaveOptions();};
        return control;
    }
    void Put(params UIElement[] items){foreach(var item in items)Body.Children.Add(item);}
    void Header(params UIElement[] items){foreach(var item in items)HeaderTools.Children.Add(item);}
    void Section(string title,FrameworkElement? action=null){
        var t=Txt(title,15,Bright,true);
        FrameworkElement element=action==null?t:Pair(t,action);
        element.Margin=new(0,4,0,11);Put(element);
    }
    static DataGrid Table(IEnumerable data,double height,params (string title,string key,double width,string? order)[] columns){
        var grid=new DataGrid{ItemsSource=data,Height=height,SelectionMode=DataGridSelectionMode.Single,
            Margin=new(0,0,0,10),SelectionUnit=DataGridSelectionUnit.FullRow};
        foreach(var (title,key,width,order) in columns){
            grid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(key){Mode=BindingMode.OneWay},
                Width=width,SortMemberPath=order??key});
        }
        return grid;
    }
    void RenderPage(int page){
        BackButton.Visibility=page is 2 or 3 or 4 or 7||page==1&&reviewTab!=0?Visibility.Visible:Visibility.Collapsed;
        BackButton.ToolTip=page==7?"Back to Settings":"Back to Optimize";
        AutomationProperties.SetName(BackButton,BackButton.ToolTip.ToString());
        switch(page){
            case 0: DashboardPage();break;
            case 1: OptimizePage();break;
            case 2: GamingPage();break;
            case 3: StartupPage();break;
            case 4: CleanupPage();break;
            case 5: RestorePage();break;
            case 6: SettingsPage();break;
            case 7: LogsPage();break;
        }
    }

    // Fixed y-axis and one x-axis slot per sample. Gaps never become zero readings.
    sealed class UsagePlot(string tint):FrameworkElement
    {
        readonly SolidColorBrush stroke=Paint(tint);
        readonly List<double?> readings=[];
        const int Capacity=32;
        public void Add(double? value){
            readings.Add(value);
            if(readings.Count>Capacity)readings.RemoveAt(0);
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc){
            var w=ActualWidth;var h=ActualHeight;
            if(w<2||h<2)return;
            var grid=new Pen(Paint("#303242"),.7);
            for(int j=0;j<=2;j++)dc.DrawLine(grid,new(0,j*h/2),new(w,j*h/2));
            if(readings.Count==0)return;
            var c=stroke.Color;
            var fill=new LinearGradientBrush(Color.FromArgb(110,c.R,c.G,c.B),Color.FromArgb(8,c.R,c.G,c.B),90);
            var line=new Pen(stroke,1.65){LineJoin=PenLineJoin.Round};
            var segment=new List<Point>();
            for(int i=0;i<readings.Count;i++){
                double x=w-2-(readings.Count-i-1)*(w-4)/(Capacity-1);
                if(readings[i] is double v&&double.IsFinite(v))segment.Add(new Point(x,h-2-(h-4)*Math.Clamp(v,0,100)/100));
                if(i!=readings.Count-1&&readings[i]!=null)continue;
                if(segment.Count==0)continue;
                var shape=new StreamGeometry();
                using(var ctx=shape.Open()){
                    ctx.BeginFigure(new(segment[0].X,h),true,true);
                    ctx.LineTo(segment[0],false,false);
                    ctx.PolyLineTo(segment.Skip(1).ToList(),true,true);
                    ctx.LineTo(new Point(segment[^1].X,h),false,false);
                }
                dc.DrawGeometry(fill,line,shape);
                if(i==readings.Count-1&&readings[i]!=null)dc.DrawEllipse(stroke,null,segment[^1],2,2);
                segment.Clear();
            }
        }
    }
    readonly List<(TextBlock Value,UsagePlot Plot)> meters=[];
    TextBlock? freeLabel,processLabel,pressureLabel,liveState;
    Ellipse? signal;
    void DashboardPage(){
        signal=new Ellipse{Width=7,Height=7,Fill=Paint(Faint),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,1,7,0)};
        liveState=Txt(DashboardSampling.Paused?"Paused":"Starting",12,Dim);
        var status=Inline(signal,liveState);
        status.VerticalAlignment=VerticalAlignment.Center;status.Margin=new(0,0,16,0);
        Header(status,Act("Compare",()=>SelectReview(4),"\uE9D2"),new Border{Width=8},Act("Scan system",Scan,"\uE721",Accent));
        meters.Clear();
        Border Meter(string name,string icon,string shade,string tip){
            var val=Txt("—",24,Bright,true);val.Margin=new(0,3,0,5);
            var plot=new UsagePlot(shade){Height=32};
            meters.Add((val,plot));
            var card=Card(Stack(Inline(Symbol(icon,shade,14),Txt(name,12,Dim,true)),val,plot),12);
            card.ToolTip=tip;
            return card;
        }
        Put(Spread(9,
            Meter("CPU","\uE950",Purple,"Total processor time"),
            Meter("RAM","\uE7F4",Aqua,"Physical memory in use. Available memory includes reclaimable standby pages."),
            Meter("GPU","\uE7F8",Purple,"Busiest GPU engine where counters are available"),
            Meter("Disk","\uEDA2",Aqua,"Physical disk activity")));
        TextBlock Stat(string s)=>Txt(s,16,Bright,true);
        freeLabel=Stat("—");processLabel=Stat("—");pressureLabel=Txt("—",12,Dim);
        StackPanel StatCell(string title,TextBlock val){
            var desc=Txt(title,12,Dim);desc.Margin=new(0,0,0,2);
            return Stack(desc,val);
        }
        var stats=Spread(6,StatCell("Available RAM",freeLabel),StatCell("Processes",processLabel),
            StatCell("Startup apps",Stat(startupCount?.ToString()??"—")));
        var details=Act("Details",()=>SelectReview(1),"\uE9D5");
        details.ToolTip="Review processes, memory and device information";
        var statRow=Card(Pair(stats,details),12);
        statRow.ToolTip="Startup count estimates enabled registrations. See Startup Manager for scope.";
        Put(statRow);
        Grid HardwareRow(string name,string code,string? value){
            var row=new Grid{Margin=new(0,5,0,5)};
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new(100)});
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(Inline(Symbol(code,Faint,13),Txt(name,12,Dim)));
            var description=Txt(value??"—",12,Bright,true);
            description.TextTrimming=TextTrimming.CharacterEllipsis;description.TextWrapping=TextWrapping.NoWrap;description.ToolTip=value;
            Grid.SetColumn(description,1);row.Children.Add(description);
            return row;
        }
        Put(Card(Stack(Pair(Txt("System overview",14,Bright,true),pressureLabel),Divider(),
            HardwareRow("Processor","\uE950",device?.CPU),
            HardwareRow("Graphics","\uE7F8",device?.GPU),
            HardwareRow("Windows","\uE770",device?.OS)),13));
        if(live!=null&&!DashboardSampling.Paused)UpdateLive(live);
        if(DashboardSampling.Paused)pressureLabel.Text="Charts paused during play";
        var game=gaming;
        var gameAction=game!=null?Act("End gaming mode",()=>Restore(game),"\uE7FC","#3C365C"):
            Act("Quiet utility",()=>QuietRun(false),"\uE7FC","#3C365C",!blocked&&!HasRecovery);
        if(game==null)gameAction.ToolTip="Pause dashboard charts and use efficient scheduling for K-Optimize where supported.";
        var dry=Act("Dry run",()=>QuickRun(true),"\uE9D9",Accent);
        dry.ToolTip="Preview desktop transitions. No startup selection needed.";
        dry.MinHeight=42;
        Put(Spread(9,dry,Act("Optimize",()=>SelectReview(0),"\uE945"),gameAction));
        var last=history.FirstOrDefault(x=>x.Changes.Any(c=>c.Pending||c.Result=="Restored"));
        var footer=Pair(Txt("Last optimization    "+(last?.Time.LocalDateTime.ToString("g")??"Never"),12,Dim),
            Txt("Review before applying",12,Faint));
        footer.Margin=new(1,13,1,0);Put(footer);
        if(!string.IsNullOrWhiteSpace(summary))Put(Note(summary,Aqua,10));
    }
    internal void UpdateLive(Live value){
        if(meters.Count!=4)return;
        if(liveState!.Text!="Live"){liveState.Text="Live";signal!.Fill=Paint(Aqua);}
        double?[] readings=[value.Cpu,value.Total>0?100*value.Used/value.Total:null,value.Gpu,value.Disk];
        for(int i=0;i<4;i++){
            meters[i].Value.Text=F(readings[i]);
            meters[i].Plot.Add(readings[i]);
        }
        freeLabel!.Text=Size(value.Available);processLabel!.Text=value.Count.ToString("N0");
        pressureLabel!.Text=value.Low switch{true=>"Low memory signal",null=>"Pressure unavailable",_=>""};
        pressureLabel.Foreground=Paint("#F1C58A");
    }
}
