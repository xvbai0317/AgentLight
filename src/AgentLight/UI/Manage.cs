using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading.Tasks;

namespace TaskLight {
partial class Host {
    internal Border PreviewManager(){
        opts=new Options();detected=Agents.New;
        foreach(var name in Util.Names)data.Notices[name]="正常";
        return Manager(572);
    }
    bool managing,discovering,invitePending;
    DateTime detectAfter=DateTime.MinValue;
    string[] detected=new string[0];
    double managerScroll;
    string[] PendingTools {get{return detected.Where(n=>!opts.Added.Contains(n)&&!opts.Ignored.Contains(n)).ToArray();}}
    string[] Excluded {get{return Agents.Excluded(opts.Added,opts.Disabled);}}
    string[] Sources {get{return Agents.Monitored(opts.Added);}}
    void SyncTools(){
        opts.Save();
        probe.Disabled=Excluded;enabledGeneration++;resetSources=true;
        reader=new Reader(opts.Disabled,opts.Added);nextScan=DateTime.MinValue;
        data.Items.RemoveAll(x=>Agents.All.Contains(x.App) && Excluded.Contains(x.App));
        board.Unseen.RemoveWhere(k=>!data.Items.Any(i=>i.Key==k));
        foreach(var a in Agents.All){
            if(!Sources.Contains(a))data.Notices.Remove(a);
            else if(opts.Disabled.Contains(a))data.Notices[a]="已暂停";
            else if(!data.Notices.ContainsKey(a)||data.Notices[a]=="已暂停")data.Notices[a]="检查中";
        }
        signature="";Refresh();
    }
    void ToggleSource(string name){
        if(!Sources.Contains(name))return;
        opts.Disabled=opts.Disabled.Contains(name)?opts.Disabled.Where(x=>x!=name).ToArray():opts.Disabled.Concat(new[]{name}).ToArray();
        SyncTools();
    }
    void Decide(string[] names,bool add){
        var valid=Agents.New.Intersect(names).ToArray();
        if(valid.Length==0)return;
        opts.Added=add?opts.Added.Union(valid).ToArray():opts.Added.Except(valid).ToArray();
        opts.Ignored=add?opts.Ignored.Except(valid).ToArray():opts.Ignored.Union(valid).ToArray();
        opts.Disabled=opts.Disabled.Except(valid).ToArray();
        alert.Hide();managerScroll=0;
        SyncTools();
    }
    void Manage(){
        if(!Opened)Reveal();
        managing=true;managerScroll=0;alert.Hide();DrawPanel();
        Detect(true);
    }
    void BackToTasks(){managing=false;board.Filter=-1;board.Scroll=0;DrawPanel();}
    async void Detect(bool manual=false){
        if(discovering || disposed || (!manual && (!opts.Discover || DateTime.UtcNow<detectAfter)))return;
        discovering=true;detectAfter=DateTime.UtcNow.AddSeconds(60);
        string[] found;
        try{found=await Task.Run(()=>Agents.Detect());}
        catch{found=detected;}
        finally{discovering=false;}
        if(disposed)return;
        bool changed=!detected.SequenceEqual(found);
        var before=PendingTools;
        detected=found;
        var pending=PendingTools;
        if(changed || manual)Refresh();
        if(!manual && opts.Discover && !Opened && pending.Except(before).Any())invitePending=true;
        TryInvite();
    }
    void TryInvite(){
        if(!invitePending)return;
        // An open panel already shows the invitation. Never replace a decision alert.
        if(!opts.Discover || Opened || PendingTools.Length==0){invitePending=false;return;}
        if(Quiet || hidden || full || MenuVisible || alert.IsVisible || !pill.IsVisible || drag)return;
        invitePending=false;
        ShowInvite();
    }
    void ShowInvite(){
        var pending=PendingTools;
        if(pending.Length==0||!pill.IsVisible)return;
        string text="发现 "+pending.Length+" 个工具，要添加监测吗？";
        var stack=V.Col(V.Text(text,14,V.Ink,true),V.Text(String.Join("、",pending),11.5,V.Muted).Margin(0,4));
        var choose=V.Click(V.Box(V.Text("选择添加",12,"#102F2C",true),V.Mint,8,14,6),Manage,"查看来源并逐个添加","#9BEFD8");
        var skip=V.Click(V.Box(V.Text("暂不添加",12,V.Muted),"Transparent",8,10,6),()=>Decide(pending,false),"不再询问这批工具，仍可手动添加");
        var later=V.Click(V.Box(V.Glyph("close",V.Muted,15),"Transparent",7,5,4),()=>alert.Hide(),"稍后再选");
        var head=V.Split(null,stack,later);
        var bar=V.H(skip.Margin(0,0,5),choose);bar.HorizontalAlignment=HorizontalAlignment.Right;
        alert.Content=V.Shell(V.Col(head,bar.Margin(0,10)).Margin(14,12,12,11),16,"#446661");
        toastKey="";Place(alert,false);toastEnd=DateTime.UtcNow.AddSeconds(15);alert.Show();
    }
    static Border SmallAction(string label,Action action,bool highlight=false){
        return V.Click(V.Box(V.Text(label,11.7,highlight?V.Mint:V.Muted,true),highlight?"#183F3C":"#27323D",8,10,6),
            action,label,highlight?"#215650":"#354554");
    }
    Border Manager(double maxRows=0){
        var pending=PendingTools;
        var title=V.Split(V.Brand(29).Margin(0,0,9),V.Text("管理工具",16,V.Ink,true),
            V.H(V.PinButton(opts.Pinned,SetPinned).Margin(0,0,7),SmallAction("返回任务",BackToTasks)));
        var header=V.Split(null,V.Text("添加后才读取该工具的本地会话状态",11.6,V.Muted),
            V.Click(V.Box(V.Text("重新检测",11.8,V.Mint),"Transparent",6,5,4),()=>Detect(true),"仅检测已支持的工具")).Margin(0,9,0,6);
        var list=V.Col();
        if(pending.Length>0){
            var actions=V.H(SmallAction("暂不",()=>Decide(pending,false)).Margin(0,0,5),SmallAction("全部添加",()=>Decide(pending,true),true));
            list.Children.Add(V.Box(V.Split(null,V.Text("发现 "+pending.Length+" 个新工具",13,V.Ink,true),actions),"#1C3035",11,10,9).Margin(0,0,0,7));
        }
        var order=pending.Concat(Agents.New.Where(a=>detected.Contains(a)||opts.Added.Contains(a))).Concat(Util.Names).Concat(Agents.New).Distinct();
        foreach(var name in order){
            string agent=name;bool core=Util.Names.Contains(agent),on=Sources.Contains(agent);
            bool off=opts.Disabled.Contains(agent),found=detected.Contains(agent);
            string state;
            if(!data.Notices.TryGetValue(agent,out state))state="检查中";
            string detail=on?(off?"已暂停":state=="正常"?"监测中":state):found?(opts.Ignored.Contains(agent)?"未添加":"已发现"):"未检测到";
            string color=on?(off?V.Low:state=="正常"?V.Mint:V.Gold):found?V.Blue:V.Low;
            var dot=V.Dot(color,6).Margin(0,0,7);
            var caption=V.H(dot,V.Text(agent,13,V.Ink,true));
            var left=V.Col(caption,V.Text(detail+"  ·  "+Agents.Info(agent),10.8,V.Muted).Margin(0,3,4,0));
            var buttons=V.H();
            if(on){
                buttons.Children.Add(SmallAction(off?"恢复":"暂停",()=>ToggleSource(agent),off));
                if(!core)buttons.Children.Add(SmallAction("移除",()=>Decide(new[]{agent},false)).Margin(5));
            }else if(found)buttons.Children.Add(SmallAction("添加",()=>Decide(new[]{agent},true),true));
            else buttons.Children.Add(V.Text("等待安装",11,V.Low).Margin(4));
            var inner=V.Split(null,left,buttons);
            var row=V.Box(inner,pending.Contains(agent)?"#1D2D40":"#1D2630",10,10,8).Margin(0,0,0,5);
            row.ToolTip=agent+" · "+detail+"\n"+Agents.Info(agent)+(on?"\n点击工具名查看可用窗口":"");
            if(on){
                left.Cursor=Cursors.Hand;
                left.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;Connections(agent);};
            }
            list.Children.Add(row);
        }
        var scroll=new ScrollViewer{MaxHeight=maxRows>0?maxRows:Math.Min(572,Math.Max(175,WorkArea().Height-240)),Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
        double current=managerScroll;
        scroll.Loaded+=(s,e)=>scroll.ScrollToVerticalOffset(current);
        scroll.ScrollChanged+=(s,e)=>{if(managing)managerScroll=scroll.VerticalOffset;};
        var auto=V.Click(V.Box(V.H(V.Dot(opts.Discover?V.Mint:V.Low).Margin(0,0,7),V.Text(opts.Discover?"自动检测已开启":"自动检测已关闭",11.5,V.Muted)),"Transparent",6,3,4),ToggleDiscovery,"每分钟检查一次。点击切换");
        var foot=V.Split(auto,null,V.Text("已接入 "+Sources.Length+" 个工具",11,V.Low)).Margin(0,4);
        return V.Shell(V.Col(title,header,scroll,foot).Margin(14,15,14,9),20);
    }
    void ToggleDiscovery(){opts.Discover=!opts.Discover;opts.Save();detectAfter=DateTime.MinValue;alert.Hide();Refresh();if(opts.Discover)Detect();}
}
}
