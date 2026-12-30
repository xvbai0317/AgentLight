using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Threading.Tasks;

namespace TaskLight {
partial class Host {
    internal Border PreviewManager(){
        opts=new Options{Added=new[]{Agents.Cursor}};
        data.Notices[Agents.Cursor]="正常";
        detected=new[]{"Codex","TRAE","DSH","WorkBuddy",Agents.Claude,Agents.Cursor};
        selected.UnionWith(new[]{"TRAE",Agents.Claude});
        return Manager(572);
    }
    bool managing,discovering,detectionFailed;
    int detectionId;
    Func<string[]> detector=Agents.Detect;
    string[] detected;
    readonly HashSet<string> selected=new HashSet<string>();
    double managerScroll;
    string[] Candidates {get{return (detected??new string[0]).Except(Sources).ToArray();}}
    string[] Excluded {get{return Agents.Excluded(opts.Added,opts.Disabled);}}
    string[] Sources {get{return opts.Added;}}
    void SyncTools(){
        opts.Save();
        var excluded=Excluded;
        probe.Disabled=excluded;enabledGeneration++;resetSources=true;
        reader=new Reader(opts.Disabled,opts.Added);nextScan=DateTime.MinValue;
        data.Items.RemoveAll(x=>excluded.Contains(x.App));
        data.Windows.RemoveAll(w=>excluded.Contains(w.App));
        board.Unseen.RemoveWhere(k=>!data.Items.Any(i=>i.Key==k));
        if(toastKey!="" && !data.Items.Any(i=>i.Key==toastKey))alert.Hide();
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
    void RemoveSource(string name){
        if(!Sources.Contains(name))return;
        opts.Added=Sources.Where(x=>x!=name).ToArray();
        opts.Disabled=opts.Disabled.Where(x=>x!=name).ToArray();
        SyncTools();
    }
    void AddSelected(){
        var approved=Candidates.Where(selected.Contains).ToArray();
        if(approved.Length==0)return;
        opts.Added=Agents.Monitored(Sources.Concat(approved).ToArray());
        ResetDetection();
        SyncTools();
    }
    void ResetDetection(){
        // A result from a closed picker must never populate a later one.
        detectionId++;discovering=false;detectionFailed=false;detected=null;
        selected.Clear();managerScroll=0;
    }
    void EndManagement(){managing=false;ResetDetection();}
    void Manage(){
        if(!Opened)Reveal();
        ResetDetection();managing=true;alert.Hide();DrawPanel();
    }
    void BackToTasks(){EndManagement();board.Filter=-1;board.Scroll=0;DrawPanel();}
    async void Detect(){
        if(discovering || disposed)return;
        if(!Opened || !managing)Manage();
        ResetDetection();
        int id=detectionId;
        discovering=true;DrawPanel();
        try{
            var found=await Task.Run(detector);
            if(!disposed && id==detectionId)detected=Agents.Monitored(found);
        }catch(Exception){
            if(id==detectionId)detectionFailed=true;
        }finally{
            if(!disposed && id==detectionId){
                discovering=false;
                if(Opened)DrawPanel();
            }
        }
    }
    static Border SmallAction(string label,Action action,bool highlight=false){
        return V.Click(V.Box(V.Text(label,11.7,highlight?V.Mint:V.Muted,true),highlight?"#183F3C":"#27323D",8,10,6),
            action,label,highlight?"#215650":"#354554");
    }
    CheckBox CandidateRow(string agent,Action update){
        var check=V.Box(null,"Transparent",5);
        check.Width=check.Height=18;check.BorderThickness=new Thickness(1);
        string name=agent=="DSH"?"DeepSeek Harness (DSH)":agent;
        var copy=V.Col(V.Text(name,13,V.Ink,true),V.Text(Agents.Info(agent),11,V.Muted).Margin(0,2));
        var row=V.Box(V.Split(check.Margin(0,0,11),copy,null),"#1D2630",10,12,8);
        var choice=new CheckBox{
            Content=row,IsChecked=selected.Contains(agent),Cursor=Cursors.Hand,Tag=agent,
            Template=new ControlTemplate(typeof(CheckBox)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}
        };
        System.Windows.Automation.AutomationProperties.SetName(choice,name);
        Action paint=()=>{
            bool on=choice.IsChecked==true;
            check.Child=on?V.Glyph("done","#0D322E",14):null;
            check.Background=V.B(on?V.Mint:"Transparent");
            check.BorderBrush=V.B(on?V.Mint:V.Low);
            row.Background=V.B(on?(choice.IsMouseOver?"#23504C":"#1B3939"):(choice.IsMouseOver?"#283746":"#1D2630"));
        };
        choice.Checked+=(s,e)=>{selected.Add(agent);paint();update();};
        choice.Unchecked+=(s,e)=>{selected.Remove(agent);paint();update();};
        choice.MouseEnter+=(s,e)=>paint();choice.MouseLeave+=(s,e)=>paint();
        paint();
        return choice.Margin(0,0,0,5);
    }
    Border Manager(double maxRows=0){
        var title=V.Split(V.Brand(29).Margin(0,0,9),V.Text("管理工具",16,V.Ink,true),
            V.H(V.PinButton(opts.Pinned,SetPinned).Margin(0,0,7),SmallAction("返回任务",BackToTasks)));
        var candidates=Candidates;
        var detect=V.ActionButton("DetectTools",discovering?"检测中…":detected!=null || detectionFailed?"重新检测":"检测工具",Detect,candidates.Length==0);
        detect.IsEnabled=!discovering;
        var header=V.Split(null,V.Text("仅监测你已添加的工具",12,V.Muted),detect).Margin(1,14,1,12);
        var list=V.Col();
        var footer=V.Col();
        if(candidates.Length>0){
            var count=V.Text("",12,V.Muted,true);
            var add=V.ActionButton("AddTools","添加所选",AddSelected);
            Action update=()=>{count.Text="已选 "+selected.Count+" 项";add.IsEnabled=selected.Count>0;};
            update();
            list.Children.Add(V.Text("可添加 · "+candidates.Length+" 项",12,V.Muted,true).Margin(2,0,0,7));
            foreach(var name in candidates)list.Children.Add(CandidateRow(name,update));
            footer.Children.Add(new Border{Height=1,Background=V.B("#2B3643")}.Margin(2,5,2,10));
            footer.Children.Add(V.Split(null,count,add).Margin(2,0,1,1));
        }else if(!discovering && (detected!=null || detectionFailed || Sources.Length==0)){
            string note=detectionFailed?"检测失败，请重试":detected==null?"点击「检测工具」选择要监测的工具":
                detected.Length==0?"未检测到支持的工具，请启动工具后重试":"检测到的工具均已添加";
            var text=V.Text(note,12.3,detectionFailed?V.Gold:V.Muted);
            text.HorizontalAlignment=HorizontalAlignment.Center;
            list.Children.Add(V.Box(text,"#1D2630",10,8,18).Margin(0,0,0,5));
        }
        if(Sources.Length>0){
            list.Children.Add(V.Text("已添加 · "+Sources.Length+" 项",12,V.Muted,true).Margin(2,list.Children.Count>0?8:0,0,7));
        }
        foreach(var agent in Sources){
            bool off=opts.Disabled.Contains(agent);
            string state;
            if(!data.Notices.TryGetValue(agent,out state))state="检查中";
            string detail=off?"已暂停":state=="正常"?"监测中":state;
            string color=off?V.Low:state=="正常"?V.Mint:V.Gold;
            var caption=V.H(V.Dot(color,6).Margin(0,0,7),V.Text(agent,13,V.Ink,true));
            var left=V.Col(caption,V.Text(detail+"  ·  "+Agents.Info(agent),10.8,V.Muted).Margin(0,3,4,0));
            left.Cursor=Cursors.Hand;
            left.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;Connections(agent);};
            left.ToolTip=agent+" · "+detail+"\n"+Agents.Info(agent)+"\n点击工具名查看可用窗口";
            var buttons=V.H(SmallAction(off?"恢复":"暂停",()=>ToggleSource(agent),off),
                            SmallAction("移除",()=>RemoveSource(agent)).Margin(5));
            list.Children.Add(V.Box(V.Split(null,left,buttons),"#1D2630",10,10,8).Margin(0,0,0,5));
        }
        var scroll=new ScrollViewer{MaxHeight=maxRows>0?maxRows:Math.Min(572,Math.Max(100,WorkArea().Height-240)),Content=list,
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
        double current=managerScroll;
        scroll.Loaded+=(s,e)=>scroll.ScrollToVerticalOffset(current);
        scroll.ScrollChanged+=(s,e)=>{if(managing && scroll.IsLoaded)managerScroll=scroll.VerticalOffset;};
        return V.Shell(V.Col(title,header,scroll,footer).Margin(14,15,14,12),20);
    }
}
}
