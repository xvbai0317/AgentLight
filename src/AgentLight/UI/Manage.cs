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
        opts=new Options();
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
    void EndManagement(){preferences=false;managing=false;ResetDetection();}
    void Manage(){
        if(!Opened)Reveal();
        preferences=false;ResetDetection();managing=true;alert.Hide();DrawPanel();
    }
    void BackToTasks(){EndManagement();board.Reset();DrawPanel();}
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
    CheckBox CandidateRow(string agent,Action update,bool first,bool last){
        var check=V.Box(null,"Transparent",11);
        check.Width=check.Height=21;check.BorderThickness=new Thickness(1);
        string name=agent=="DSH"?"DeepSeek Harness (DSH)":agent;
        var copy=V.Col(V.Text(name,13,V.Ink,true),V.Text(Agents.Info(agent),11.5,V.Muted).Margin(0,3));
        copy.VerticalAlignment=VerticalAlignment.Center;
        var row=V.GroupRow(V.Split(V.Badge(agent).Margin(0,0,10),copy,check),first,last);
        var choice=new CheckBox{
            Content=row,IsChecked=selected.Contains(agent),Cursor=Cursors.Hand,Tag=agent,
            Template=new ControlTemplate(typeof(CheckBox)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}
        };
        System.Windows.Automation.AutomationProperties.SetName(choice,name);
        Action paint=()=>{
            bool on=choice.IsChecked==true;
            check.Child=on?V.Glyph("done","White",15):null;
            check.Background=V.B(on?V.Primary:"Transparent");
            check.BorderBrush=V.B(on?V.Primary:V.Low);
            row.Background=V.B(choice.IsMouseOver?V.Hover:on?V.Active:V.Card);
        };
        choice.Checked+=(s,e)=>{selected.Add(agent);paint();update();};
        choice.Unchecked+=(s,e)=>{selected.Remove(agent);paint();update();};
        choice.MouseEnter+=(s,e)=>paint();choice.MouseLeave+=(s,e)=>paint();
        paint();
        return choice;
    }
    Border Manager(double maxRows=0){
        var title=Heading("管理工具");
        var candidates=Candidates;
        var detect=V.ActionButton("DetectTools",discovering?"检测中…":detected!=null || detectionFailed?"重新检测":"检测工具",Detect,false);
        detect.IsEnabled=!discovering;
        var header=V.Split(null,V.Text("只监测你添加的工具",12,V.Muted),detect).Margin(1,4,1,8);
        var list=V.Col();var footer=V.Col();
        if(candidates.Length>0){
            var count=V.Text("",12,V.Muted,true);
            var add=V.ActionButton("AddTools","添加所选",AddSelected);
            Action update=()=>{count.Text="已选 "+selected.Count+" 项";add.IsEnabled=selected.Count>0;};
            update();
            list.Children.Add(V.Text("检测到 "+candidates.Length+" 个可添加的工具",12,V.Muted,true).Margin(5,3,0,9));
            for(int i=0;i<candidates.Length;i++)list.Children.Add(CandidateRow(candidates[i],update,i==0,i==candidates.Length-1));
            footer.Children.Add(V.Split(null,count,add).Margin(3,12,0,0));
        }else if(!discovering && (detected!=null || detectionFailed || Sources.Length==0)){
            string note=detectionFailed?"检测失败，请重试":detected==null?"点击「检测工具」选择要监测的工具":
                detected.Length==0?"未检测到支持的工具，请启动工具后重试":"检测到的工具均已添加";
            var text=V.Text(note,12.3,detectionFailed?V.Red:V.Muted);
            text.HorizontalAlignment=HorizontalAlignment.Center;
            list.Children.Add(V.Box(text,V.Card,16,8,18));
        }
        if(Sources.Length>0)list.Children.Add(V.Text("已添加 · "+Sources.Length+" 项",12,V.Muted,true).Margin(5,list.Children.Count>0?14:3,0,9));
        foreach(var agent in Sources){
            bool off=opts.Disabled.Contains(agent);
            string state;
            if(!data.Notices.TryGetValue(agent,out state))state="检查中";
            string detail=off?"已暂停":state=="正常"?"监测中":state;
            string color=off?V.Low:state=="正常"?V.Muted:V.Gold;
            var copy=V.Col(V.Text(agent,13,V.Ink,true),V.Text(detail,11.5,color).Margin(0,3));
            copy.VerticalAlignment=VerticalAlignment.Center;
            var left=V.Click(V.Box(V.Split(V.Badge(agent).Margin(0,0,10),copy,null),"Transparent",10,0,4),()=>Connections(agent),
                agent+" · "+detail+"\n"+Agents.Info(agent)+"\n点击工具名查看可用窗口");
            var buttons=V.H(V.Click(V.Box(V.Text(off?"恢复":"暂停",12,V.Blue,true),"Transparent",13,8,6),()=>ToggleSource(agent),off?"恢复监测":"暂停监测"),
                            V.Button("trash","移除 "+agent,()=>RemoveSource(agent)).Margin(5));
            list.Children.Add(V.GroupRow(V.Split(null,left,buttons),agent==Sources.First(),agent==Sources.Last()));
        }
        var scroll=new ScrollViewer{MaxHeight=maxRows>0?maxRows:Math.Min(535,Math.Max(90,WorkArea().Height-220)),Content=list,
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
        double current=managerScroll;
        scroll.Loaded+=(s,e)=>scroll.ScrollToVerticalOffset(current);
        var frame=V.WithScroll(scroll,y=>{if(managing && scroll.IsLoaded)managerScroll=y;});
        return V.Shell(V.Col(title,header,frame,footer).Margin(14,0,14,14),29);
    }
}
}
