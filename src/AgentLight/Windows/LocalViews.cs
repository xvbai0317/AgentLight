using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace TaskLight {
// Passive verification only. Never invoke or select an element here. Match against
// all recent rows for an app, including already read, running and stopped sessions.
sealed class LocalViews {
    readonly DshVisits dsh=new DshVisits();
    sealed class Folder {
        public string Name,Host,File,Uri;
    }
    readonly Dictionary<string,List<Folder>> folders=new Dictionary<string,List<Folder>>(StringComparer.OrdinalIgnoreCase);
    DateTime refresh;
    static string HostName(string encoded){
        if(!Regex.IsMatch(encoded,@"^7[bB][a-fA-F0-9]{2,2046}$") || encoded.Length%2!=0)return encoded;
        var bytes=new byte[encoded.Length/2];
        for(int i=0;i<bytes.Length;i++)bytes[i]=Convert.ToByte(encoded.Substring(2*i,2),16);
        return Util.Parse(Encoding.UTF8.GetString(bytes)).V("hostName");
    }
    static Folder ReadFolder(string uri,string file){
        if(String.IsNullOrEmpty(uri))return null;
        string value=Uri.UnescapeDataString(uri),host="";
        var ssh=Regex.Match(value,@"^vscode-remote://ssh-remote\+([^/]+)/",RegexOptions.IgnoreCase);
        if(ssh.Success){
            host=HostName(ssh.Groups[1].Value);
            if(host=="")return null;
        }else if(!value.StartsWith("file://",StringComparison.OrdinalIgnoreCase))return null;
        string name=Path.GetFileName(value.TrimEnd('/'));
        return name==""?null:new Folder{Name=name,Host=host,File=file,Uri=value};
    }
    static bool Matches(Folder f,string caption){
        string place=f.Name+(f.Host==""?"":" [SSH: "+f.Host+"]");
        return Regex.IsMatch(caption,@"(?:^| - | — )"+Regex.Escape(place)+@"(?:$| - | — )",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    internal static bool Matches(string uri,string caption){
        var f=ReadFolder(uri,"");
        return f!=null && Matches(f,caption);
    }
    List<Folder> Projects(string profile){
        if(DateTime.UtcNow>=refresh){folders.Clear();refresh=DateTime.UtcNow.AddSeconds(20);}
        List<Folder> known;
        if(folders.TryGetValue(profile,out known))return known;
        known=new List<Folder>();
        var root=Path.Combine(profile,@"User\workspaceStorage");
        if(Directory.Exists(root))foreach(var dir in Directory.EnumerateDirectories(root)){
            try{
                var meta=new FileInfo(Path.Combine(dir,"workspace.json"));
                if(!meta.Exists || meta.Length>16384)continue;
                var f=ReadFolder(Util.Parse(File.ReadAllText(meta.FullName)).V("folder"),Path.Combine(dir,"state.vscdb"));
                if(f!=null && File.Exists(f.File))known.Add(f);
            }catch{}
        }
        return folders[profile]=known;
    }
    internal static string CursorSelection(string json){
        var state=Util.Parse(json);object a,b;
        if(!state.TryGetValue("selectedComposerIds",out a)||!state.TryGetValue("lastFocusedComposerIds",out b))return "";
        var selected=a as System.Collections.IList;var focused=b as System.Collections.IList;
        if(selected==null || focused==null || focused.Count!=1)return "";
        var id=focused[0] as string;
        return !String.IsNullOrEmpty(id) && selected.Contains(id)?id:"";
    }
    internal string ProjectId(string profile,string caption,bool cursor){
        var choices=Projects(profile).Where(f=>Matches(f,caption)).ToArray();
        if(choices.Length>1){
            // Several old workspaces can share a basename and an SSH host. Never
            // resolve by recency. Require the exact folder URI in the open window list.
            var file=new FileInfo(Path.Combine(profile,@"User\globalStorage\storage.json"));
            if(!file.Exists || file.Length>4000000)return "";
            var state=Util.Parse(File.ReadAllText(file.FullName)).Child("windowsState");
            object opened;
            if(state==null || !state.TryGetValue("openedWindows",out opened) || !(opened is System.Collections.IList))return "";
            var open=((System.Collections.IList)opened).Cast<object>()
                .Select(v=>Uri.UnescapeDataString((v as Dictionary<string,object>).V("folder"))).ToArray();
            choices=choices.Where(f=>open.Contains(f.Uri)).ToArray();
        }
        if(choices.Length!=1)return "";
        var sql=cursor?"SELECT value FROM ItemTable WHERE key='composer.composerData' AND length(value)<1048576":
            "SELECT value FROM ItemTable WHERE key='ai-chat-v2.lastActiveSessionId' AND length(value)<100";
        var res=LocalDb.Query(choices[0].File,sql);
        if(res.Count!=1)return "";
        return cursor?CursorSelection(res[0][0]):res[0][0];
    }
    static Item Only(IEnumerable<Item> items){
        var found=items.Take(2).ToArray();return found.Length==1?found[0]:null;
    }
    internal static Item ByTitle(Item[] rows,string label){
        if(String.IsNullOrWhiteSpace(label))return null;
        return Only(rows.Where(r=>r.Title!="" && !r.Title.EndsWith("…") && Navigation.IsDshTitle(label,r.Title)));
    }
    internal static Item ByCaption(Item[] rows,string caption){
        if(rows.Length==0 || caption=="")return null;
        var app=rows[0].App;
        if(app=="TRAE" || app==Agents.Cursor)return null; // The editor's filename is not a chat title.
        string[] brands=app=="DSH"?new[]{"DeepSeek Harness","DSH"}:app==Agents.Raccoon?new[]{"商汤小浣熊","办公小浣熊"}:
            app=="WorkBuddy"?new[]{"WorkBuddy","WorkBuddy AI"}:new[]{app};
        return Only(rows.Where(r=>{
            if(r.Id.Length>=16 && Regex.IsMatch(caption,@"(?<![\w-])"+Regex.Escape(r.Id)+@"(?![\w-])"))return true;
            if(r.Title.Length<2 || r.Title.EndsWith("…") || brands.Contains(r.Title))return false;
            if(app!=Agents.Claude && app!=Agents.Gemini && caption==r.Title)return true;
            foreach(string brand in brands)foreach(string sep in new[]{" - "," — "," | "," · ",": "})
                if(caption==r.Title+sep+brand || caption==brand+sep+r.Title)return true;
            return false;
        }));
    }
    sealed class Selection {
        public bool ChatVisible,HasSelection;
        public string Label="";
    }
    // Restrict reads to visible chat controls. Never use an arbitrary editor tab
    // or the presence of a sole unfinished/unread task as proof of a visit.
    static Selection Controls(IntPtr window,string app){
        var result=new Selection();
        var root=AutomationElement.FromHandle(window);
        if(root==null)return result;
        if(app=="TRAE"){
            var visibleChat=new AndCondition(
                new PropertyCondition(AutomationElement.ClassNameProperty,"virtualized-message-list-view"),
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
            result.ChatVisible=root.FindFirst(TreeScope.Descendants,visibleChat)!=null;
            return result;
        }
        var types=new List<Condition>();
        foreach(var type in new[]{ControlType.TreeItem,ControlType.ListItem,ControlType.TabItem})
            types.Add(new PropertyCondition(AutomationElement.ControlTypeProperty,type));
        if(app==Agents.Cursor)foreach(var type in new[]{ControlType.Edit,ControlType.Group})
            types.Add(new PropertyCondition(AutomationElement.ControlTypeProperty,type));
        var filter=new AndCondition(new OrCondition(types.ToArray()),new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
        var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None,TreeScope=TreeScope.Element};
        cache.Add(AutomationElement.ClassNameProperty);cache.Add(AutomationElement.AutomationIdProperty);
        cache.Add(AutomationElement.NameProperty);cache.Add(SelectionItemPattern.IsSelectedProperty);
        var names=new List<string>();
        using(cache.Activate()){
            foreach(AutomationElement el in root.FindAll(TreeScope.Descendants,filter)){
                var kind=el.Cached.ClassName+" "+el.Cached.AutomationId;
                if(app==Agents.Cursor && Regex.IsMatch(kind,@"composer-(?:bar|input|container)|chat-input|chat-messages",RegexOptions.IgnoreCase))result.ChatVisible=true;
                bool chatRow=app=="DSH"?kind.Contains("_sessionRow"):Regex.IsMatch(kind,@"session|conversation|thread|chat[-_]?item|composer|cascade",RegexOptions.IgnoreCase);
                if(!chatRow)continue;
                object state=el.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true);
                if((state is bool && (bool)state) || (app=="DSH" && kind.Contains("_selected")))names.Add(el.Cached.Name);
            }
        }
        result.HasSelection=names.Count>0;
        if(names.Count==1)result.Label=names[0];
        return result;
    }
    internal Item Find(AppWindow window,Item[] rows,bool single){
        string app=window.App,caption=Desktop.Caption(window.Hwnd);
        if(rows.Length==0 || caption=="")return null;
        var title=ByCaption(rows,caption);
        if(app==Agents.Claude || app==Agents.Gemini)return title;
        var controls=Controls(window.Hwnd,app);
        if(controls.HasSelection){
            var selected=ByTitle(rows,controls.Label);
            if(selected!=null)return title==null || title==selected?selected:null;
            if(app!="DSH" || controls.Label=="")return null;
        }
        if(app=="DSH"){
            if(!controls.HasSelection && title!=null)return title;
            if(!single)return null;
            return Only(rows.Where(r=>(!controls.HasSelection || r.Title=="") && dsh.Current(r.Id)));
        }
        if(app=="TRAE" || app==Agents.Cursor){
            if(!controls.ChatVisible)return null;
            if(app==Agents.Cursor){
                string id=ProjectId(Path.Combine(Util.Roam,"Cursor"),caption,true);
                return Only(rows.Where(r=>id!="" && r.Id==id));
            }
            var candidates=rows.Where(r=>r.Id.Contains("/") && (r.TargetPid==0 || r.TargetPid==window.Pid)
                && (r.Window==IntPtr.Zero || r.Window==window.Hwnd)).GroupBy(r=>r.Id.Substring(0,r.Id.LastIndexOf('/')));
            var hits=new List<Item>();
            foreach(var group in candidates){
                var id=ProjectId(group.Key,caption,false);
                if(id!="")hits.AddRange(group.Where(r=>Navigation.TraeSession(r)==id));
            }
            return Only(hits);
        }
        if(title!=null)return title;
        if(app=="Codex" && single){
            string key=Navigation.SelectedCodex();
            return Only(rows.Where(r=>key!="" && r.Id==key));
        }
        return null;
    }
    internal static bool SameResult(Item first,Item next){
        return first!=null && next!=null && first.Key==next.Key && first.At==next.At &&
            first.State==Stage.Done && next.State==Stage.Done && first.PendingResult && next.PendingResult;
    }
}
}
