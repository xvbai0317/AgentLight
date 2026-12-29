using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;

namespace TaskLight {
// DSH may have no session/title (e.g. an image-only request). The desktop client
// persists the selected ID and an origin timestamp in the same LevelDB write batch.
// Read only the live journal. Never open the database for writing or take its lock.
sealed class DshVisits {
    static readonly byte[] Selection=Encoding.ASCII.GetBytes("_dsh-app://app\0\u0001dsh.sessions.current");
    static readonly byte[] Metadata=Encoding.ASCII.GetBytes("META:dsh-app://app");
    readonly Dictionary<string,DateTime> visits=new Dictionary<string,DateTime>(StringComparer.Ordinal);
    string stamp="",active="";
    const int Block=32768,Limit=8*1024*1024;

    static ulong Number(byte[] bytes,ref int p){
        ulong n=0;
        for(int shift=0;shift<63 && p<bytes.Length;shift+=7){
            byte b=bytes[p++];n|=(ulong)(b&127)<<shift;
            if(b<128)return n;
        }
        throw new InvalidDataException();
    }
    static int Size(byte[] bytes,ref int p){
        ulong n=Number(bytes,ref p);
        if(n>(ulong)(bytes.Length-p))throw new InvalidDataException();
        return (int)n;
    }
    static bool Match(byte[] bytes,int p,int n,byte[] expected){
        if(n!=expected.Length)return false;
        for(int i=0;i<n;i++)if(bytes[p+i]!=expected[i])return false;
        return true;
    }
    static string Session(byte[] bytes,int p,int length){
        if(length<2 || length>1024 || bytes[p]!=1)return "";
        var id=Util.Parse(Encoding.UTF8.GetString(bytes,p+1,length-1)).V("sessionId");
        Guid guid;
        return id.StartsWith("session-",StringComparison.Ordinal) && Guid.TryParseExact(id.Substring(8),"D",out guid)
            && guid!=Guid.Empty ? "session-"+guid.ToString("D") : "";
    }
    void Batch(byte[] bytes){
        if(bytes.Length<12)throw new InvalidDataException();
        uint count=BitConverter.ToUInt32(bytes,8);
        int p=12;string selected=null;DateTime at=DateTime.MinValue;
        for(uint i=0;i<count;i++){
            if(p>=bytes.Length)throw new InvalidDataException();
            int op=bytes[p++];if(op>1)throw new InvalidDataException();
            int n=Size(bytes,ref p);
            bool session=Match(bytes,p,n,Selection),meta=Match(bytes,p,n,Metadata);
            p+=n;
            int length=op==1?Size(bytes,ref p):0;
            if(session)selected=Session(bytes,p,length);
            if(meta && length>1 && bytes[p]==8){
                int pos=p+1;
                ulong micros=Number(bytes,ref pos);
                if(pos>p+length || micros>265046774399999999UL)throw new InvalidDataException();
                at=DateTime.FromFileTimeUtc((long)micros*10);
            }
            p+=length;
        }
        if(p!=bytes.Length)throw new InvalidDataException();
        if(selected==null)return;
        active=selected;
        if(selected!="" && at>DateTime.MinValue && at<=DateTime.UtcNow)visits[selected]=at;
    }
    // A write can span 32 KiB blocks. Ignore partial writes until the next scan.
    void Journal(byte[] bytes){
        int p=0;
        using(var parts=new MemoryStream()){
            while(p<bytes.Length){
                int room=Block-p%Block;
                if(room<7){p+=room;continue;}
                if(bytes.Length-p<7){active="";return;}
                int n=BitConverter.ToUInt16(bytes,p+4),kind=bytes[p+6];p+=7;
                if(n>room-7 || n>bytes.Length-p){active="";return;}
                if(kind==0 && n==0){p+=room-7;continue;}
                if(kind<1 || kind>4 || ((kind==1 || kind==2)!=(parts.Length==0)))throw new InvalidDataException();
                parts.Write(bytes,p,n);p+=n;
                if(kind==1 || kind==4){Batch(parts.ToArray());parts.SetLength(0);}
            }
            if(parts.Length>0)active="";
        }
    }
    void Refresh(){
        try{
            string dir=Path.Combine(Util.Roam,@"@deepseek-ai\dsh-desktop\Local Storage\leveldb");
            var f=new DirectoryInfo(dir).GetFiles("*.log").Where(x=>x.Name.Length>4 && x.Name.Take(x.Name.Length-4).All(Char.IsDigit))
                .OrderByDescending(x=>x.Name.Length).ThenByDescending(x=>x.Name,StringComparer.Ordinal).FirstOrDefault();
            if(f==null || f.Length>Limit)throw new InvalidDataException();
            string key=f.Name+"/"+f.Length+"/"+f.LastWriteTimeUtc.Ticks;
            if(stamp==key)return;
            visits.Clear();active="";
            using(var fs=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new BinaryReader(fs)){
                var bytes=reader.ReadBytes((int)f.Length);
                if(bytes.Length!=f.Length || fs.Length!=f.Length)throw new IOException();
                Journal(bytes);
            }
            stamp=key;
        }catch{visits.Clear();stamp=active="";}
    }
    public bool Current(string id){Refresh();return active!="" && active==id;}
    public void Sync(List<Item> rows){
        if(!rows.Any(r=>r.State==Stage.Done))return;
        Refresh();
        Apply(rows,DateTime.UtcNow);
    }
    internal void Apply(List<Item> rows,DateTime now){
        foreach(var row in rows){
            if(row.App!="DSH" || row.State!=Stage.Done)continue;
            DateTime at;
            // A selection from before the answer does not acknowledge the next turn.
            if(visits.TryGetValue(row.Id,out at) && at>row.At && at<=now){
                row.NativeUnread=false;row.ReceiptAt=at;
            }
        }
    }
}
}
