using System;
using System.IO;
using System.Management;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace TaskLight {
sealed class TraeInstances {
    public static readonly string[] DefaultNames={"Trae CN","Trae","TRAE SOLO CN","TRAE SOLO"};
    class Profile {public string Root;public DateTime Checked;public bool Known;}
    readonly Dictionary<int,Profile> profiles=new Dictionary<int,Profile>();
    public bool Incomplete;
    public int Added;
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CommandLineToArgvW(string line,out int count);
    [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr ptr);
    public static string Argument(string line){
        if(String.IsNullOrWhiteSpace(line))return "";
        int count;var ptr=CommandLineToArgvW(line,out count);
        if(ptr==IntPtr.Zero)return "";
        try{
            bool next=false;
            for(int i=1;i<count;i++){
                var part=Marshal.PtrToStringUni(Marshal.ReadIntPtr(ptr,i*IntPtr.Size));
                if(next)return part;
                if(part.Equals("--user-data-dir",StringComparison.OrdinalIgnoreCase))next=true;
                if(part.StartsWith("--user-data-dir=",StringComparison.OrdinalIgnoreCase))return part.Substring(16);
            }
        }finally{LocalFree(ptr);}
        return "";
    }
    static Profile Lookup(int pid){
        var entry=new Profile{Checked=DateTime.UtcNow};
        try{
            var options=new EnumerationOptions{Timeout=TimeSpan.FromSeconds(2),ReturnImmediately=true,Rewindable=false};
            var query=new ObjectQuery("SELECT Name,CommandLine FROM Win32_Process WHERE ProcessId="+pid);
            using(var lookup=new ManagementObjectSearcher(new ManagementScope(@"\\.\root\cimv2"),query,options))
            using(var rows=lookup.Get()){
                foreach(ManagementObject row in rows)using(row){
                    string variant=Path.GetFileNameWithoutExtension(Convert.ToString(row["Name"]));
                    if(!DefaultNames.Contains(variant,StringComparer.OrdinalIgnoreCase))continue;
                    string line=Convert.ToString(row["CommandLine"]);
                    if(String.IsNullOrWhiteSpace(line))continue;
                    string folder=Argument(line);
                    if(folder=="")folder=Path.Combine(Util.Roam,variant);
                    if(!Regex.IsMatch(folder,@"^[A-Za-z]:[\\/]"))continue;
                    folder=Path.GetFullPath(folder).TrimEnd('\\');
                    var drive=new DriveInfo(Path.GetPathRoot(folder));
                    if(drive.DriveType!=DriveType.Fixed && drive.DriveType!=DriveType.Removable)continue;
                    entry.Root=folder;entry.Known=true;
                }
            }
        }catch{}
        return entry;
    }
    public HashSet<string> Discover(List<AppWindow> windows){
        Incomplete=false;
        var defaults=new HashSet<string>(DefaultNames.Select(n=>Path.Combine(Util.Roam,n)),StringComparer.OrdinalIgnoreCase);
        var roots=new HashSet<string>(defaults,StringComparer.OrdinalIgnoreCase);
        int[] pids=windows.Where(w=>w.App=="TRAE").Select(w=>w.Pid).Distinct().ToArray();
        foreach(var pid in profiles.Keys.Except(pids).ToList())profiles.Remove(pid);
        foreach(int pid in pids){
            Profile pr;
            if(!profiles.TryGetValue(pid,out pr) || pr.Checked<DateTime.UtcNow.AddSeconds(pr.Known?-120:-12)){
                var current=Lookup(pid);
                if(!current.Known && pr!=null && pr.Known){Incomplete=true;current=pr;}
                profiles[pid]=pr=current;
            }
            if(!pr.Known){Incomplete=true;continue;}
            if(!Directory.Exists(Path.Combine(pr.Root,"logs")))Incomplete=true;
            roots.Add(pr.Root);
        }
        Added=roots.Count-defaults.Count;return roots;
    }
    public void Bind(Item x,string folder,List<AppWindow> windows,string metadata){
        var candidates=windows.Where(w=>w.App=="TRAE" && profiles.ContainsKey(w.Pid) &&
            string.Equals(profiles[w.Pid].Root,folder,StringComparison.OrdinalIgnoreCase)).ToList();
        int[] pids=candidates.Select(w=>w.Pid).Distinct().ToArray();
        x.TargetPid=pids.Length==1?pids[0]:0;
        if(metadata!=null){
            // Only compare reference path components with existing workspace captions.
            // Never store prompts, host names, complete paths or raw event lines.
            string project=Workspace(metadata,candidates);
            if(project!="")x.Project=project;
        }
        var matching=candidates.Where(w=>x.Project!="" && Project(w.Title).Equals(x.Project,StringComparison.OrdinalIgnoreCase)).ToList();
        if(matching.Count==1)x.Window=matching[0].Hwnd;
        else if(candidates.Count==1 && x.Project=="")x.Window=candidates[0].Hwnd;
        else x.Window=IntPtr.Zero;
    }
    static string Project(string title){
        var m=Regex.Match(title,@"(?:^| - )([^\[\]]{1,90}?)\s*\[SSH\s*:",RegexOptions.IgnoreCase|RegexOptions.RightToLeft);
        if(!m.Success)return "";
        string s=m.Groups[1].Value.Trim();
        int split=s.LastIndexOf(" - ",StringComparison.Ordinal);
        return split<0?s:s.Substring(split+3).Trim();
    }
    public static string Workspace(string metadata,List<AppWindow> candidates){
        int start=metadata.IndexOf("\"references\":[",StringComparison.Ordinal);
        if(start<0)return "";
        int end=metadata.IndexOf(']',start);
        if(end<=start)return "";
        string paths=metadata.Substring(start,Math.Min(end-start,12000)).Replace(@"\/","/").Replace(@"\\","/");
        var names=candidates.Select(w=>Project(w.Title)).Where(n=>n.Length>0).Distinct(StringComparer.OrdinalIgnoreCase);
        var found=names.Where(n=>paths.IndexOf("/"+n+"/",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        return found.Length==1?found[0]:"";
    }
}
}
