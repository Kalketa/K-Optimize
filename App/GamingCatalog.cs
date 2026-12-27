namespace KOptimize;

enum GameOption { Capture,GameBar,Replay,Filters,Nvidia,Steam,Discord,Ubisoft,Radeon,Obs,Mode,Focus,Graphics,Refresh,Background,Quiet,Power,Both }
record GameGuide(GameOption Key,string Title,string Priority,string Benefit,string Cost,string Steps,
    string Uri="",string? Hint=null,ManualPreset Preset=ManualPreset.None);

static class GamingCatalog
{
    public static readonly GameGuide[] Overlays=[
        new(GameOption.Capture,"Background clips","First if recording",
            "Can avoid a continuous video buffer, encoding and storage traffic.",
            "You lose retrospective Windows clips. Keep on if you rely on them.",
            "Gaming → Captures. Turn off Record what happened or background recording. Leave manual recording and microphone options alone.",
            "ms-settings:gaming-gamedvr","Background recording"),
        new(GameOption.GameBar,"Xbox Game Bar","Check pinned widgets",
            "Unpin unused performance, chat or capture panels to reduce on-screen updates.",
            "You lose pinned information. A controller shortcut switch alone does not disable Game Bar.",
            "Press Win + G, unpin unused widgets, then close the overlay. Review the Game Bar page for available shortcuts. Keep Xbox components installed.",
            "ms-settings:gaming-gamebar"),
        new(GameOption.Replay,"Instant Replay","First if recording",
            "Avoid a second replay buffer if you already record with OBS.",
            "Recent unsaved gameplay can be lost. Save needed clips first.",
            "NVIDIA App → Alt + Z → Instant Replay. Turn it off only after checking that no recording or broadcast needs it. Keep NVENC and drivers installed."),
        new(GameOption.Filters,"NVIDIA filters","Check if GPU-limited",
            "Removing active post-processing can reduce GPU work.",
            "Color, HDR and sharpening may change. Save your preset.",
            "Alt + Z → Game filters. Test the game without active effects, then compare the same scene. Do not change global driver settings."),
        new(GameOption.Nvidia,"NVIDIA overlay","Check after replay",
            "Remove the in-game HUD and optional monitoring if unused.",
            "Overlay shortcuts, clips and filters may become unavailable.",
            "In NVIDIA App settings, review the NVIDIA overlay switch. Save clips first. Leave capture enabled if your stream uses it."),
        new(GameOption.Steam,"Steam","Per game first",
            "Test whether the in-game interface affects frame pacing in one title.",
            "Invites, purchases and overlay features may depend on it.",
            "Steam Library → right-click the game → Properties → General → Steam Overlay. Change only this game. Relaunch the game before testing."),
        new(GameOption.Discord,"Discord","Per game first",
            "Remove message popups and voice widgets drawn over gameplay.",
            "Voice indicators and chat disappear from the game. Keep voice connected.",
            "Discord → User Settings → Game Overlay. Disable the overlay for the game where available. Leave Discord running for calls."),
        new(GameOption.Ubisoft,"Ubisoft Connect","Keep if needed",
            "Test the Ubisoft interface separately from Steam or Discord.",
            "Invites and social features may stop working in some titles.",
            "Ubisoft Connect PC → Settings → in-game overlay. Keep it enabled if multiplayer needs it. Do not stop the launcher or anti-cheat."),
        new(GameOption.Radeon,"AMD Radeon","If installed",
            "Hide the metrics panel or avoid redundant capture work.",
            "Statistics or replay history may disappear. Save clips first.",
            "Review AMD Software → Performance → Metrics and the recording controls. Test one overlay or replay feature at a time. Leave driver services alone."),
        new(GameOption.Obs,"OBS capture","Streaming check",
            "Exclude unneeded third-party overlays from the game capture source.",
            "Changes what viewers see. It does not turn off other apps' overlays.",
            "OBS → Game Capture → Properties → Capture third-party overlays. Check the preview off-air. Keep anti-cheat compatibility, audio and encoding intact.")
    ];
    public static readonly GameGuide[] Windows=[
        new(GameOption.Mode,"Game Mode","Test per workload","Review Windows game prioritization.","Streaming and multitasking results vary.",
            "Gaming → Game Mode. Test On and Off separately. Keep the same scene, drivers and stream settings.","ms-settings:gaming-gamemode","Game Mode"),
        new(GameOption.Focus,"Notifications","Fewer interruptions","Limit distracting notifications while gaming.","You may miss messages. Keep priority alerts.",
            "Review Do not disturb rules or Focus assist during games. Check allowed contacts and alarms before enabling.","ms-settings:notifications"),
        new(GameOption.Graphics,"Graphics preference","Multi-GPU PCs","Choose a suitable adapter per game on hybrid PCs.","Discrete graphics can increase power and temperature.",
            "Display → Graphics. Select only your game and check the GPU named in Options. Restart that game. Leave hardware scheduling unchanged unless separately tested.","ms-settings:display-advancedgraphics"),
        new(GameOption.Refresh,"Refresh rate","Check display setup","Use a supported refresh rate at your intended resolution.","May increase power use. Refresh rate is not rendered FPS.",
            "Advanced display → choose the gaming display → choose a supported refresh rate. Revert if unstable.","ms-settings:display-advanced","Display refresh"),
        new(GameOption.Background,"Background apps","Review per app","Limit supported apps that do not need background activity.","May delay notifications and synchronization.",
            "Installed apps → app options → Background app permissions where available. Keep security, sync, hardware and voice tools unchanged.","ms-settings:appsfeatures")
    ];
    public static readonly GameGuide[] Presets=[
        new(GameOption.Quiet,"Quiet utility","Low risk","Pause K-Optimize graphs. On compatible Windows 11 PCs also request EcoQoS for this utility only.",
            "The utility can respond more slowly. Live graphs stop.","Temporary. Restore to resume the previous behavior. Game detection remains enabled if configured.",Preset:ManualPreset.Quiet),
        new(GameOption.Power,"AC performance","Moderate risk","Test the existing High performance power plan on AC when available.",
            "More heat, fan noise and power use are possible.","Temporary. Restore the original plan after play. Loss of AC requests recovery.",Preset:ManualPreset.Power),
        new(GameOption.Both,"Quiet + AC","Moderate risk","Combine the quiet utility settings with an eligible AC plan.",
            "Slower utility UI and potentially higher system power use.","Review the preview. Unavailable settings are skipped. Restore ends the session.",Preset:ManualPreset.Both)
    ];
    internal static bool IsSetting(string uri)=>!string.IsNullOrEmpty(uri)&&Overlays.Concat(Windows).Any(g=>g.Uri==uri);
    internal static string? Family(GameOption key)=>key switch{
        GameOption.GameBar or GameOption.Capture=>"Game Bar",GameOption.Discord=>"Discord",GameOption.Steam=>"Steam",
        GameOption.Replay or GameOption.Filters or GameOption.Nvidia=>"NVIDIA App",GameOption.Obs=>"OBS",
        GameOption.Ubisoft=>"Ubisoft",GameOption.Radeon=>"AMD Software",_=>null
    };
    // Inventory evidence only. A matching client does not prove an overlay is active.
    internal static string? Identify(ProcessRow p){
        if(!Executable(p.Path))return null;
        bool Is(string suffix,params string[] publishers)=>p.Path.EndsWith(@"\"+suffix,StringComparison.OrdinalIgnoreCase)&&
            publishers.Contains(p.Publisher,StringComparer.OrdinalIgnoreCase);
        if(Is(@"Steam\steam.exe","Valve Corp.","Valve Corporation")||Is(@"Steam\GameOverlayUI.exe","Valve Corp.","Valve Corporation"))return "Steam";
        if(Is("Discord.exe","Discord Inc.","Discord Inc")&&p.Path.Contains(@"\Discord\app-",StringComparison.OrdinalIgnoreCase))return "Discord";
        if(Is("NVIDIA Overlay.exe","NVIDIA Corporation")||Is("NVIDIA app.exe","NVIDIA Corporation"))return "NVIDIA App";
        if(Is("GameBar.exe","Microsoft Corporation","Microsoft Windows")&&p.Path.Contains(@"\Microsoft.XboxGamingOverlay_",StringComparison.OrdinalIgnoreCase))return "Game Bar";
        if(Is(@"64bit\obs64.exe","OBS Project","Wizards of OBS LLC"))return "OBS";
        if(Is("RadeonSoftware.exe","Advanced Micro Devices, Inc."))return "AMD Software";
        if(Is("UbisoftConnect.exe","Ubisoft","Ubisoft Entertainment"))return "Ubisoft";
        return null;
    }
}

record FramePair(Benchmark Before,Benchmark After){
    public static string Percent(double a,double b)=>a>0&&double.IsFinite(a)&&double.IsFinite(b)?F(100*(b-a)/a,"%","+0.0;-0.0;0.0"):"—";
    public string Summary=>$"{System.IO.Path.GetFileName(Before.Application)}   ·   {Before.Seconds:0.0} / {After.Seconds:0.0} s\n"+
        $"Mean FPS   {Before.Fps:0.0} → {After.Fps:0.0}  ({Percent(Before.Fps,After.Fps)})\n"+
        $"1% low   {Before.Low:0.0} → {After.Low:0.0}  ({Percent(Before.Low,After.Low)})\n"+
        $"Frame time SD   {Before.Deviation:0.00} → {After.Deviation:0.00} ms\n"+
        $"Spikes >50 ms/min   {Before.Spikes:0.0} → {After.Spikes:0.0}";
}
