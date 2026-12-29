using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace TaskLight {
enum Stage { Waiting, Error, Running, Unclear, Done, Stopped }
class Item {
    public string App, Id, Title="", Hint="", Question="";
    public Stage State=Stage.Unclear;
    public DateTime At=DateTime.MinValue, Start=DateTime.MinValue;
    public IntPtr Window;
    public int TargetPid;
    public string Project="";
    public string Account="";
    public string ResultTurn="";
    public bool? NativeUnread;
    public bool PendingResult;
    public DateTime ReceiptAt=DateTime.MinValue;
    public string Key {get{return App+"/"+Id;}}
    public string Label {get{return State==Stage.Done && PendingResult?"已完成 · 未读":new[]{"待决定","出错","执行中","待核实","已结束","已停止"}[(int)State];}}
    public string Short {get{return (Project==""?"":Project+" · SSH · ")+(String.IsNullOrWhiteSpace(Title) ? "会话 "+Id.Substring(Math.Max(0,Id.Length-6)) : Title);}}
    public Item(string app,string id){App=app;Id=id;}
    public Item Copy(){return (Item)MemberwiseClone();}
    public void Set(Stage state, DateTime at,string hint) {
        if(state!=Stage.Done){PendingResult=false;ResultTurn="";}
        if(state==Stage.Running && State!=Stage.Running){NativeUnread=null;ReceiptAt=DateTime.MinValue;}
        State=state;At=at;Hint=hint;
        if(state!=Stage.Waiting){Question="";Pending.Clear();}
    }
    public HashSet<string> Pending=new HashSet<string>();
    public void Ask(string id,DateTime at,string question,string reason) {
        Set(Stage.Waiting,at,reason);Pending.Add(id);Question=question;
    }
    public void Answer(string id,DateTime at) {
        if(State==Stage.Waiting && Pending.Remove(id) && Pending.Count==0)
            Set(Stage.Running,at,"已收到选择");
    }
    public static Stage Classify(string v) {
        switch((v??"").ToLowerInvariant().Replace("-","_")){
            case "completed":case "done":case "success":case "succeeded":case "finished":return Stage.Done;
            case "cancelled":case "canceled":case "aborted":case "interrupted":case "stopped":case "terminated":return Stage.Stopped;
            case "failed":case "error":case "failure":return Stage.Error;
            case "pending_approval":case "pending_input":case "waiting_for_user":case "waiting_for_input":case "awaiting_approval":case "waiting_for_approval":case "needs_input":case "waiting_for_permission":case "awaiting_input":case "awaiting_user_input":case "waiting_input":case "waiting_approval":case "requires_action":case "waiting":return Stage.Waiting;
            case "working":case "running":case "in_progress":case "active_turn":case "executing":case "streaming":case "processing":case "generating":return Stage.Running;
            default:return Stage.Unclear;
        }
    }
}
static class Util {
#if FIXTURES
    public static readonly string Home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-profile");
    public static readonly string Roam=Path.Combine(Home,"Roaming");
    public static readonly string Settings=Path.Combine(Home,"TaskLight");
#else
    public static readonly string Home=Environment.GetEnvironmentVariable("USERPROFILE")??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static readonly string Roam=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public static readonly string Settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TaskLight");
#endif
    public static readonly string[] Names={"Codex","TRAE","DSH","WorkBuddy"};
    public static DateTime Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
    public static DateTime Date(string v){
        long n; DateTime t;
        if(long.TryParse(v,out n) && n>0 && n<3000000000000L)return Epoch.AddMilliseconds(n<30000000000L?n*1000:n);
        return DateTime.TryParse(v,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out t)?t:DateTime.MinValue;
    }
    public static string Clean(string text,int limit=100){
        if(String.IsNullOrWhiteSpace(text))return "";
        text=Regex.Replace(text.Substring(0,Math.Min(text.Length,600)),@"[\s\p{C}]+"," ").Trim();
        return text.Length>limit?text.Substring(0,limit)+"…":text;
    }
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=4194304,RecursionLimit=70};}
    public static Dictionary<string,object> Parse(string line){return Json().Deserialize<Dictionary<string,object>>(line);}
    public static string V(this IDictionary<string,object> obj,string key) {
        object value;return obj!=null && obj.TryGetValue(key,out value) && value!=null?Convert.ToString(value,CultureInfo.InvariantCulture):"";
    }
    public static Dictionary<string,object> Child(this IDictionary<string,object> obj,string key){
        object value;return obj!=null && obj.TryGetValue(key,out value)?value as Dictionary<string,object>:null;
    }
    public static string Question(string args){
        try{
            var d=Parse(args);var q=d["questions"] as System.Collections.IList;
            var z=q[0] as Dictionary<string,object>;
            return Clean(z.V("title")+z.V("question"),95);
        }catch{return "";}
    }
    public static string Fallback(string text,string other){return String.IsNullOrWhiteSpace(text)?other:text;}
    public static string Ago(DateTime t){
        var s=DateTime.UtcNow-t;
        if(s.TotalSeconds<60)return "刚刚";
        if(s.TotalMinutes<60)return (int)s.TotalMinutes+" 分钟前";
        if(s.TotalHours<24)return (int)s.TotalHours+" 小时前";
        return t.ToLocalTime().ToString("MM-dd HH:mm");
    }
}
sealed class LocalDb {
    const string Lib="winsqlite3.dll";
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] query,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text16(IntPtr stmt,int i);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    public static List<string[]> Query(string file,string sql) {
        var result=new List<string[]>();IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
        try{
            if(sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,1,IntPtr.Zero)!=0)throw new IOException("只读连接失败");
            sqlite3_busy_timeout(db,120);
            if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out stmt,IntPtr.Zero)!=0)throw new InvalidDataException("索引结构不兼容");
            int n=sqlite3_column_count(stmt),rc;
            while((rc=sqlite3_step(stmt))==100) {
                string[] row=new string[n];
                for(int i=0;i<n;i++)row[i]=Marshal.PtrToStringUni(sqlite3_column_text16(stmt,i))??"";
                result.Add(row);
            }
            if(rc!=101)throw new IOException("索引忙");
        }finally{if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);if(db!=IntPtr.Zero)sqlite3_close(db);}
        return result;
    }
}
// Commit offsets only at a complete line or Zstandard frame. Live writers can append mid-read.
class Tail {
    public long Offset;public DateTime Modified,Created; public Item Card;public string Remainder="";
    public void Read(FileInfo f,bool compressed,Action<string> receive,Action reset){
        if(!f.Exists)return;
        if(Offset==f.Length && Modified==f.LastWriteTimeUtc && Created==f.CreationTimeUtc)return;
        if(Offset>f.Length || Created!=f.CreationTimeUtc || (Offset==f.Length && Modified!=f.LastWriteTimeUtc)){
            Offset=0;Remainder="";reset();
        }
        Created=f.CreationTimeUtc;Modified=f.LastWriteTimeUtc;
        using(var fs=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan)){
            if(!compressed && Offset==0 && fs.Length>24*1024*1024){
                Offset=fs.Length-24*1024*1024;fs.Position=Offset;
                while(fs.Position<fs.Length && fs.ReadByte()!=10){}Offset=fs.Position;
            }
            fs.Position=Offset;
            if(compressed){Zstd.Read(fs,this,receive);return;}
            byte[] buffer=new byte[65536];int read;long absolute=Offset;
            using(var part=new MemoryStream()){
                while((read=fs.Read(buffer,0,buffer.Length))>0){
                    int begin=0;
                    for(int i=0;i<read;i++)if(buffer[i]==10){
                        if(part.Length<4194304){
                            if(part.Length==0)receive(Encoding.UTF8.GetString(buffer,begin,i-begin));
                            else{part.Write(buffer,begin,i-begin);receive(Encoding.UTF8.GetString(part.GetBuffer(),0,(int)part.Length));}
                        }
                        part.SetLength(0);part.Position=0;begin=i+1;Offset=absolute+begin;
                    }
                    if(begin<read && part.Length<4194304)part.Write(buffer,begin,read-begin);
                    absolute+=read;
                }
            }
        }
    }
}
static class Zstd {
    const string Lib="libzstd.dll";
    [StructLayout(LayoutKind.Sequential)]struct Buf {public IntPtr data;public UIntPtr size,pos;}
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr ZSTD_createDStream();
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern UIntPtr ZSTD_freeDStream(IntPtr ptr);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern UIntPtr ZSTD_initDStream(IntPtr ptr);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern UIntPtr ZSTD_decompressStream(IntPtr ptr,ref Buf output,ref Buf input);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern uint ZSTD_isError(UIntPtr rc);
    public static void Read(Stream s,Tail t,Action<string> receive){
        var decoder=ZSTD_createDStream();if(decoder==IntPtr.Zero)throw new OutOfMemoryException();
        var a=new byte[131072];var b=new byte[131072];
        GCHandle ha=GCHandle.Alloc(a,GCHandleType.Pinned),hb=GCHandle.Alloc(b,GCHandleType.Pinned);
        try{
            ZSTD_initDStream(decoder);
            using(var frame=new MemoryStream()){
                int n;
                while((n=s.Read(a,0,a.Length))>0){
                    Buf input=new Buf{data=ha.AddrOfPinnedObject(),size=(UIntPtr)n};
                    while(input.pos.ToUInt64()<(ulong)n){
                        Buf output=new Buf{data=hb.AddrOfPinnedObject(),size=(UIntPtr)b.Length};
                        var old=input.pos;UIntPtr rc=ZSTD_decompressStream(decoder,ref output,ref input);
                        if(ZSTD_isError(rc)!=0 || (old==input.pos && output.pos==UIntPtr.Zero))throw new InvalidDataException();
                        if(frame.Length>33554432)throw new InvalidDataException();
                        frame.Write(b,0,(int)output.pos.ToUInt32());
                        if(rc==UIntPtr.Zero){
                            string text=t.Remainder+Encoding.UTF8.GetString(frame.GetBuffer(),0,(int)frame.Length);
                            int j=0,k;while((k=text.IndexOf('\n',j))!=-1){receive(text.Substring(j,k-j));j=k+1;}
                            t.Remainder=text.Substring(j);
                            if(t.Remainder.Length>4194304)t.Remainder="";
                            t.Offset=s.Position-n+(long)input.pos.ToUInt64();
                            frame.SetLength(0);frame.Position=0;
                        }
                    }
                }
            }
        }finally{ha.Free();hb.Free();ZSTD_freeDStream(decoder);}
    }
}
}
