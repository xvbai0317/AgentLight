using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
namespace TaskLight {
// Optional, local event input. The monitor never executes event contents or opens links.
static class Extra {
    static string Folder {get{return Path.Combine(Util.Settings,"events");}}
    static readonly string[] states={"running","waiting","done","failed","stopped","clear"};
    public static int Report(string[] argv,string root=null){
        if(argv.Length<5 || argv.Length>6)return 3;
        string app=argv[1],id=argv[2],state=argv[3].ToLowerInvariant(),title=Util.Clean(argv[4],92);
        int pid=0;
        if(!Regex.IsMatch(app,@"^[\p{L}\d_. -]{1,25}$") || string.IsNullOrWhiteSpace(app) || Agents.All.Contains(app,StringComparer.OrdinalIgnoreCase) ||
           !Regex.IsMatch(id,@"^[a-zA-Z0-9_-]{1,62}$") || !states.Contains(state) ||
           (argv.Length==6 && (!int.TryParse(argv[5],out pid) || pid<=0)))return 3;
        var folder=root??Folder;
        Directory.CreateDirectory(folder);
        var path=Path.Combine(folder,"job-"+app.Length+"-"+app+"-"+id+".json");
        var temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        var data=new Dictionary<string,object>{{"app",app},{"id",id},{"state",state},{"title",state=="clear"?"":title},{"pid",pid}};
        try{
            File.WriteAllText(temp,Util.Json().Serialize(data),new UTF8Encoding(false));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
        return 0;
    }
    public static IEnumerable<Item> Read(string root=null){
        var list=new Dictionary<string,Item>();
        var folder=root??Folder;if(!Directory.Exists(folder))return list.Values;
        foreach(var file in new DirectoryInfo(folder).EnumerateFiles("job-*.json").Where(f=>f.Length<=4096 && f.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-2)).OrderByDescending(f=>f.LastWriteTimeUtc).Take(150)){
            try{
                var d=Util.Parse(File.ReadAllText(file.FullName,Encoding.UTF8));
                var app=d.V("app");string state=d.V("state"),id=d.V("id");
                if(!states.Contains(state)||state=="clear" || Agents.All.Contains(app,StringComparer.OrdinalIgnoreCase)||
                    !Regex.IsMatch(app,@"^[\p{L}\d_. -]{1,25}$")||!Regex.IsMatch(id,@"^[a-zA-Z0-9_-]{1,62}$"))continue;
                int pid;int.TryParse(d.V("pid"),out pid);
                var x=new Item(app,id){Title=Util.Clean(d.V("title"),92),TargetPid=pid};
                x.Set(Item.Classify(state),file.LastWriteTimeUtc,"外部工具上报");
                if(x.State==Stage.Running && x.At<DateTime.UtcNow.AddMinutes(-20)){x.State=Stage.Unclear;x.Hint="超过 20 分钟没有新状态";}
                if(Reader.Fresh(x) && !list.ContainsKey(x.Key))list[x.Key]=x;
            }catch{}
        }
        return list.Values;
    }
    public static IntPtr Target(Item row){
        if(row.TargetPid<=0)return IntPtr.Zero;
        try{
            using(var p=Process.GetProcessById(row.TargetPid)){
                if(p.StartTime.ToUniversalTime()>row.At.AddSeconds(1))return IntPtr.Zero;
                return p.MainWindowHandle;
            }
        }catch{return IntPtr.Zero;}
    }
}
}
