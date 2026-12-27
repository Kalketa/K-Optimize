global using System.IO;
global using System.Diagnostics;
global using System.Runtime.InteropServices;
global using Microsoft.Win32;
global using System.ComponentModel;
global using System.Globalization;
global using System.Text.Json;
global using static KOptimize.Util;
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Tests")]
namespace KOptimize;
static class Util
{
    public static string F(double? n,string suffix="%",string format="0.0")=> n is double d && double.IsFinite(d)?d.ToString(format)+suffix:"—";
    public static string Size(double? b)=>b is null?"—": b>=1073741824? F(b/1073741824," GB","0.00"):b>=1048576?F(b/1048576," MB"):F(b/1024," KB");
    public static string? Reg(RegistryKey root,string path,string name){
        using var key=root.OpenSubKey(path);
        return key?.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
    }
    public static bool Same(string? a,string? b)=>StringComparer.OrdinalIgnoreCase.Equals(a,b);
    public static T TryRead<T>(Func<T> read,T fallback){try{return read();}catch{return fallback;}}
    public static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static readonly string Roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public static readonly string Windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    public static bool LocalPath(string? s){
        if(string.IsNullOrWhiteSpace(s)||s.Length>1024||s.Length<4||s[1]!=':'||s[2]!='\\'||s[2..].IndexOf(':')>=0||s.Any(char.IsControl))return false;
        return TryRead(()=>Same(Path.GetFullPath(s),s)&&new DriveInfo(s[..3]).DriveType==DriveType.Fixed,false);
    }
    public static bool Direct(string path){
        if(!LocalPath(path))return false;
        for(string? p=path;p!=null;p=Path.GetDirectoryName(p))
            if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    public static bool Executable(string? p)=>LocalPath(p)&&Same(Path.GetExtension(p),".exe");
    public static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
}
