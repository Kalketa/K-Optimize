using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace KOptimize;

public partial class MainWindow
{
    bool CanStart=>gaming==null&&!blocked&&!HasRecovery;
    string openCategory="";
    bool returningToMenu;

    void BackToMenu(object sender,RoutedEventArgs e){
        if(page==7){Go(6);return;}
        openCategory=page switch{
            2=>"Gaming",3=>"Startup",4=>"Cleanup",
            _=>reviewTab switch{3 or 7=>"Desktop",6=>"Cleanup",_=>"System insights"}
        };
        returningToMenu=true;
        try{SelectReview(0);}finally{returningToMenu=false;}
    }

    void SimpleHome(){
        var dry=Act("Dry run",()=>QuickRun(true),"\uE9D9",Accent);
        dry.MinHeight=38;
        dry.ToolTip="Check desktop effects and sample background CPU for 3 seconds. Nothing changes.";
        var apply=Act("Optimize",()=>QuickRun(false),"\uE945","#3D355B",CanStart);
        apply.ToolTip="Review and confirm desktop changes. Restore them at any time.";
        var quick=Stack(Pair(Txt("Quick desktop",17,Bright,true),Txt("Reversible",12,Aqua,true)),
            Note("Reduce window, menu and control animations. Startup apps stay unchanged.",Dim,4),
            new Border{Height=13},Spread(8,dry,apply));
        if(!CanStart){
            var note=gaming is {} session
                ?Pair(Txt("Gaming session active",12,Aqua),Act("End and restore",()=>Restore(session)))
                :Pair(Txt("Resolve recovery or backup errors before applying.",12,"#F5CB96"),Act("Restore",()=>Go(5)));
            note.Margin=new(0,10,0,0);
            quick.Children.Add(note);
        }
        var top=Card(quick,15,12);
        top.Background=Paint("#211F31");
        top.BorderBrush=Paint("#423B5D");
        Put(top);
        if(!string.IsNullOrWhiteSpace(quickResult)){
            var reportPanel=Stack();
            var result=Txt(quickResult,13,Aqua,true);
            if(quickDetails.Length==0)reportPanel.Children.Add(result);
            else{
                var details=Note(string.Join("\n",quickDetails),Dim,8);
                details.Visibility=Visibility.Collapsed;
                var toggle=new Button{Content="Details",FontSize=12};
                AutomationProperties.SetName(toggle,"Details");
                toggle.Click+=(_,_)=>{
                    bool show=details.Visibility==Visibility.Collapsed;
                    details.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                    var label=show?"Hide details":"Details";
                    toggle.Content=label;
                    AutomationProperties.SetName(toggle,label);
                };
                reportPanel.Children.Add(Pair(result,toggle));
                reportPanel.Children.Add(details);
            }
            Put(Card(reportPanel,10));
        }

        var list=Stack();
        Expander? expanded=null;
        void Category(string name,string icon,string hint,StackPanel content){
            var glyph=Symbol(icon,Purple,17);
            glyph.Width=20;
            var section=new Expander{
                Style=(Style)FindResource("Category"),
                Header=Pair(Inline(glyph,Txt(name,14,Bright,true)),Txt(hint,12,Dim)),
                Content=content,IsExpanded=openCategory==name
            };
            AutomationProperties.SetName(section,name);
            AutomationProperties.SetHelpText(section,hint);
            if(section.IsExpanded)expanded=section;
            section.Collapsed+=(_,_)=>{if(expanded==section){expanded=null;openCategory="";}};
            section.Expanded+=(_,_)=>{
                if(expanded!=null&&expanded!=section)expanded.IsExpanded=false;
                expanded=section;openCategory=name;
                if(IsLoaded&&SystemParameters.ClientAreaAnimation){
                    var transform=new TranslateTransform();
                    content.RenderTransform=transform;
                    transform.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-7,0,TimeSpan.FromMilliseconds(135)));
                    content.BeginAnimation(OpacityProperty,new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(135)));
                }
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{if(section.IsLoaded&&section.IsExpanded)section.BringIntoView();});
            };
            if(list.Children.Count!=0)list.Children.Add(new Border{Height=1,Margin=new(12,0,12,0),Background=Paint(Edge)});
            list.Children.Add(section);
        }

        Category("Desktop","\uE7F8","Motion and visual effects",Stack(
            Txt("Light desktop draws outlines while dragging and reduces list scrolling effects and legacy shadows.",12,Dim),
            new Border{Height=9},
            Spread(7,Act("Preview light",()=>LightRun(true)),Act("Light desktop",()=>LightRun(false),"","#3D355B",CanStart)),
            new Border{Height=7},Spread(7,Act("Custom effects",()=>SelectReview(7)),Act("Windows settings",()=>SelectReview(3)))));
        Category("Gaming","\uE7FC",gaming==null?"Quiet utility and overlays":"Session active",Stack(
            Txt("Quiet utility pauses charts and requests efficient scheduling for K-Optimize only, where supported.",12,Dim),
            new Border{Height=9},
            Spread(7,Act("Preview",()=>QuietRun(true)),
                gaming is {} active?Act("End and restore",()=>Restore(active),"",Accent):Act("Quiet utility",()=>QuietRun(false),"","#3D355B",CanStart)),
            new Border{Height=7},Spread(7,Act("My session",()=>GamingTab(0)),Act("All overlays",()=>GamingTab(1)),
                Act("Windows",()=>GamingTab(2)),Act("Quick actions",()=>GamingTab(3)))));
        var startup=Stack(Pair(Txt("Only approved apps can be skipped at sign-in.",12,Dim),Act("Manage startup",()=>Go(3),"\uE8B7")));
        if(options.Startup.Count>0){
            startup.Children.Add(new Border{Height=8});
            startup.Children.Add(Spread(7,Act("Preview approved",()=>Preview(false)),Act("Disable approved",()=>StartProfile(false),"","#3D355B",CanStart)));
        }
        Category("Startup","\uE768",options.Startup.Count>0?$"{options.Startup.Count} approved":"Optional",startup);
        Category("Cleanup","\uE74D","Storage and memory",Stack(
            Txt("Review old diagnostics before deleting files. Check memory without clearing RAM.",12,Dim),
            new Border{Height=9},Spread(7,Act("Review storage",()=>Go(4)),Act("RAM check",()=>SelectReview(6)))));
        Category("System insights","\uE9D2","Usage and comparisons",Stack(
            Spread(7,Act("Processes",()=>SelectReview(1)),Act("Apps",()=>SelectReview(5)),
                Act("Device",()=>SelectReview(2)),Act("Compare",()=>SelectReview(4)))));
        Put(Card(list,5,0));
        if(expanded is {} restored&&IsLoaded&&(returningToMenu||quickResult.Length==0))
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{if(restored.IsLoaded&&restored.IsExpanded)restored.BringIntoView();});
    }
}
