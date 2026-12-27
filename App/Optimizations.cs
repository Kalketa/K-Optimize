namespace KOptimize;

record Effect(Kind Id,string Label,string Benefit,string Cost,uint Get,uint Set)
{
    internal static readonly Effect[] All=[
        new(Kind.Animation,"Control animations","Reduce motion in desktop controls.","Some transitions disappear.",0x1042,0x1043),
        new(Kind.WindowMotion,"Minimize and restore animations","Show the final window state immediately.","Less visual context when switching windows.",0x48,0x49),
        new(Kind.Menu,"Menu animations","Open menus without slide or fade effects.","Fewer opening cues.",0x1002,0x1003),
        new(Kind.SelectionFade,"Menu selection fade","Remove the delay as a selected menu item fades.","Selection feedback ends sooner.",0x1014,0x1015),
        new(Kind.Combo,"Drop-down animations","Open supported lists without sliding.","Abrupt list opening.",0x1004,0x1005),
        new(Kind.ListScroll,"Smooth list scrolling","Avoid drawing intermediate list positions.","Movement may feel less fluid.",0x1006,0x1007),
        new(Kind.Tooltip,"Tooltip animations","Display tooltips without a transition.","Hints appear more abruptly.",0x1016,0x1017),
        new(Kind.WindowDrag,"Window contents during drag","Redraw only an outline while dragging supported windows.","Contents no longer follow the pointer.",0x26,0x25)
    ];
    public static bool Known(Kind id)=>All.Any(x=>x.Id==id);
    public static Effect Find(Kind id)=>All.Single(x=>x.Id==id);

    [StructLayout(LayoutKind.Sequential)] struct AnimationInfo {public uint Size;public int Enabled;}
    [DllImport("user32",EntryPoint="SystemParametersInfoW",SetLastError=true)]
    static extern bool ReadBool(uint action,uint arg,out int result,uint flags);
    [DllImport("user32",EntryPoint="SystemParametersInfoW",SetLastError=true)]
    static extern bool SetBool(uint action,uint arg,nint value,uint flags);
    [DllImport("user32",EntryPoint="SystemParametersInfoW",SetLastError=true)]
    static extern bool Animate(uint action,uint size,ref AnimationInfo info,uint flags);
    static AnimationInfo Animation(bool enabled)=>new(){Size=(uint)Marshal.SizeOf<AnimationInfo>(),Enabled=enabled?1:0};
    public string Read(){
        int value;
        if(Id==Kind.WindowMotion){
            var info=Animation(false);
            if(!Animate(Get,info.Size,ref info,0))throw new Win32Exception();
            value=info.Enabled;
        }else if(!ReadBool(Get,0,out value,0))throw new Win32Exception();
        Require(value is 0 or 1,"Unsupported effect state");
        return value==1?"On":"Off";
    }
    public void Write(bool enabled,bool temporary){
        uint flags=temporary?2u:3u;
        uint value=enabled?1u:0u;
        if(Id==Kind.WindowMotion){
            var info=Animation(enabled);
            if(!Animate(Set,info.Size,ref info,flags))throw new Win32Exception();
        }else if(!SetBool(Set,Id==Kind.WindowDrag?value:0,Id==Kind.WindowDrag?0:(nint)value,flags))throw new Win32Exception();
    }
}

record GamePreferences
{
    public bool PerformancePlan {get;set;}
    public bool PauseCharts {get;set;}
    public List<Kind> Effects {get;init;}=[];
    public void Validate()=>Options.ValidateEffects(Effects);
}
static class DashboardSampling
{
    // This state lives only inside this process. A restart is already a rollback.
    public static volatile bool Paused;
}

record StartupRule(string Name,string Path,string[] Args,string[] Publishers,string Purpose)
{
    static StartupRule Opera(bool gx,bool assistant){
        string folder=gx?"Opera GX":"Opera";
        return new(folder+(assistant?" Browser Assistant":" Stable"),
            System.IO.Path.Combine(Local,"Programs",folder,assistant?@"assistant\browser_assistant.exe":"opera.exe"),
            [" --autostart"],["Opera Norway AS"],
            assistant?"Skip the optional browser tray helper. Tray shortcuts may be unavailable.":"Skip browser launch at sign-in. Open the browser manually to restore tabs.");
    }
    public static readonly StartupRule[] Rules=[
        new("Spotify",System.IO.Path.Combine(Roaming,@"Spotify\Spotify.exe"),[""," --autostart"," --autostart --minimized"],["Spotify AB"],"Skip music player launch. Playback controls may appear later."),
        new("Zoom",System.IO.Path.Combine(Roaming,@"Zoom\bin\Zoom.exe"),[" /min"," /background"],["Zoom Video Communications, Inc.","Zoom Communications, Inc."],"Skip the meeting tray app. Open Zoom manually to receive calls."),
        Opera(true,false),Opera(true,true),Opera(false,false),Opera(false,true),
        new("Telegram Desktop",System.IO.Path.Combine(Roaming,@"Telegram Desktop\Telegram.exe"),[" -autostart"],["Telegram FZ-LLC","Telegram Messenger Inc."],"Skip messenger startup. Notifications may wait until you open it."),
        new("Viber",System.IO.Path.Combine(Local,@"Viber\Viber.exe"),[" StartMinimized"," -StartMinimized"],["Viber Media S.a r.l.","Viber Media S.à r.l."],"Skip messenger startup. Incoming call alerts may be delayed."),
        new("Signal",System.IO.Path.Combine(Local,@"Programs\signal-desktop\Signal.exe"),[""," --start-in-tray"],["Signal Messenger, LLC"],"Skip messenger startup. New message alerts may be delayed.")
    ];
    public static StartupRule? Find(string name)=>Rules.SingleOrDefault(r=>r.Name==name);
    public bool Matches(string command)=>Args.Any(s=>Same(command,'"'+Path+'"'+s));
    public bool Accepts(string? signer,Options options,bool undo){
        if(!Publishers.Contains(signer,StringComparer.Ordinal))return false;
        if(undo)return true;
        return !options.Protected.Concat(options.Games).Any(p=>Same(p,Path));
    }
}
