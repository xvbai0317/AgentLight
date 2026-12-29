using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;

namespace TaskLight {
// Keep result receipts separate from execution and approval state. One slot per conversation.
// A mark made from the UI only applies to that precise completion, never the next turn.
sealed class ResultBook {
    public sealed class Receipt {
        public long Completed;
        public bool Pending;
        public bool Manual;
        public long MarkedAt;
        public bool? NativeAtMark;
        public bool Confirmed;
    }
    public sealed class Store {
        public long Started;
        public Dictionary<string,Receipt> Results=new Dictionary<string,Receipt>();
    }
    readonly string file;
    Store store;
    bool dirty;
    public ResultBook(string path){
        file=path;
        try{
            if(file!=null && File.Exists(file))store=Util.Json().Deserialize<Store>(File.ReadAllText(file,Encoding.UTF8));
        }catch{}
        if(store==null || store.Results==null || store.Started<=0){
            store=new Store{Started=DateTime.UtcNow.Ticks};
            dirty=true;
        }
    }
    static string Key(Item row){
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(row.Key)));
    }
    static bool Same(Receipt seen,Item row){
        if(seen==null)return false;
        if(seen.Completed==row.At.Ticks)return true;
        // Different TRAE windows may report the same event a few milliseconds apart.
        return row.App=="TRAE" && row.Start.Ticks<=seen.Completed &&
            Math.Abs(seen.Completed-row.At.Ticks)<3*TimeSpan.TicksPerSecond;
    }
    public bool Apply(Item row,bool finishedLive){
        row.PendingResult=false;
        if(row.State!=Stage.Done)return false;
        string key=Key(row);Receipt r;
        bool exists=store.Results.TryGetValue(key,out r);
        bool prior=exists && r!=null && r.Pending;
        bool same=Same(r,row);
        if(!same){
            bool pending=row.NativeUnread??(finishedLive||row.At.Ticks>=store.Started);
            store.Results[key]=r=new Receipt{Completed=row.At.Ticks,Pending=pending};
            dirty=true;
        }else if(r.Pending && row.NativeUnread==false && (!r.Manual ||
            (r.MarkedAt>0 && (r.NativeAtMark==true || row.ReceiptAt.Ticks>r.MarkedAt)))){
            // Never let a delayed "unread" echo re-open an acknowledged completion.
            // A later visit, unlike a cached read flag, can consume a manual reminder.
            r.Pending=false;r.Manual=false;r.Confirmed=true;dirty=true;
        }else if(!r.Pending && !r.Manual && !r.Confirmed && row.NativeUnread==true){
            // An initial list snapshot can arrive before the first real unread flag.
            r.Pending=true;dirty=true;
        }
        row.PendingResult=r.Pending;
        return row.PendingResult && (!prior || !same);
    }
    public void Mark(Item row,bool pending,bool manual=true){
        if(row.State!=Stage.Done)return;
        Receipt r;
        if(!store.Results.TryGetValue(Key(row),out r) || !Same(r,row))return;
        r.Pending=row.PendingResult=pending;r.Manual=manual;r.Confirmed=!pending;
        r.MarkedAt=pending?DateTime.UtcNow.Ticks:0;
        r.NativeAtMark=pending?row.NativeUnread:null;dirty=true;
    }
    public bool Save(){
        if(!dirty||file==null)return true;
        try{
            var cutoff=DateTime.UtcNow.AddDays(-2).Ticks;
            foreach(var key in store.Results.Where(e=>e.Value==null||e.Value.Completed<cutoff).Select(e=>e.Key).ToArray())store.Results.Remove(key);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp=file+".tmp";
            File.WriteAllText(tmp,Util.Json().Serialize(store),new UTF8Encoding(false));
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
            dirty=false;return true;
        }catch{return false;}
    }
}
}
