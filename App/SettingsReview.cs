namespace KOptimize;
static class SettingsReview
{
    public static List<(string Title,string State,string Advice,string Uri)> Inspect(Hardware device){
        string Flag(string key,string name)=>TryRead(()=>Reg(Registry.CurrentUser,key,name) switch{"0"=>"Off*","1"=>"On*",_=>"System default"},"Unavailable");
        string Hags()=>TryRead(()=>Reg(Registry.LocalMachine,@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers","HwSchMode") switch{"2"=>"On*","1"=>"Off*",_=>"Driver default"},"Unavailable");
        return [
            ("Game Mode",Flag(@"Software\Microsoft\GameBar","AutoGameModeEnabled"),"Review Windows game prioritization. Verify with a matching scene.","ms-settings:gaming-gamemode"),
            ("Background recording",Flag(@"Software\Microsoft\Windows\CurrentVersion\GameDVR","HistoricalCaptureEnabled"),"If you never save recent gameplay, review continuous capture.","ms-settings:gaming-gamedvr"),
            ("Game Bar captures",Flag(@"Software\Microsoft\Windows\CurrentVersion\GameDVR","AppCaptureEnabled"),"Keep clips, shortcuts and audio capture available if needed.","ms-settings:gaming-gamedvr"),
            ("GPU scheduling",Hags(),"Results depend on drivers. Compare manually after restarting.","ms-settings:display-advancedgraphics"),
            ("Windowed games","Per game","Check flip presentation compatibility and overlay behavior.","ms-settings:display-advancedgraphics"),
            ("Display refresh",device.Refresh,"Confirm your display's native resolution and supported refresh rate.","ms-settings:display-advanced"),
            ("Graphics preference","Per app","Check GPU assignment on systems with multiple adapters.","ms-settings:display-advancedgraphics"),
            ("Background permissions","Per app","Preserve messaging, sync and capture apps.","ms-settings:appsfeatures"),
            ("Transparency",Flag(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency"),"Optional appearance preference. No expected FPS gain.","ms-settings:colors"),
            ("Visual effects",TryRead(()=>new WindowsOptimization(new(Kind.Animation),new(),false).GetCurrentState(),"Unavailable"),"Review motion and accessibility before reducing animations.","ms-settings:easeofaccess-visualeffects"),
            ("Notifications",Flag(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications","ToastEnabled"),"Silence individual sources while keeping important alerts.","ms-settings:notifications"),
            ("Do not disturb","Review rules","Check the automatic rule for playing a game.","ms-settings:notifications"),
            ("Power plan",TryRead(()=>PowerPlanManager.Plans().GetValueOrDefault(PowerPlanManager.Current(),"Unknown"),"Unavailable"),"Balanced is a sensible baseline. Test other plans on AC only.","ms-settings:powersleep")
        ];
    }
}
