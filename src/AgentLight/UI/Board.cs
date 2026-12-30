using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace TaskLight {
class Board {
    public int Filter=-1;
    public double Scroll,MaxList=362;
    public bool Privacy,Quiet,Pinned;
    public string FocusKey="";
    public Action<bool> PinChanged;
    public HashSet<string> Unseen=new HashSet<string>();
    public Action Close,ToggleQuiet,Menu,Acknowledge,Manage,Detect,QueryChanged;
    public string[] Tools=new string[0];
    public Action<int> Select;
    public Action<Item> Jump,More,ReadOne;
    public ScrollViewer View;
    public TextBox Search {get;private set;}
    Border root,head,tabs,body,footer;
    bool dark,transparent,setup,privateView;
    double searchHeight;
    public string Query {get{return Search==null?"":Search.Text.Trim();}}
    public void ClearSearch(){
        if(Search!=null && Search.Text.Length>0)Search.Clear();
    }
    public void Reset(){
        Filter=-1;Scroll=0;FocusKey="";Search=null;root=null;searchHeight=0;
    }
    public Border Create(Snapshot s){
        bool welcome=Tools.Length==0&&s.Items.Count==0;
        // Keep the text box in the visual tree while a snapshot or an IME composition updates.
        if(root==null || dark!=V.Dark || transparent!=V.Transparent || setup!=welcome || privateView!=Privacy){
            string prior=Privacy==privateView?Query:"";
            dark=V.Dark;transparent=V.Transparent;setup=welcome;privateView=Privacy;
            Search=null;searchHeight=0;
            head=new Border();tabs=new Border();body=new Border();
            footer=welcome?new Border():SearchBar(prior);
            root=V.Shell(V.Col(head,tabs,body,footer).Margin(14,0,14,14),29);
        }
        head.Child=V.SectionTitle("任务灯",null,Pinned,PinChanged,ToggleQuiet,Quiet,Menu,Close);
        if(welcome){
            var mark=V.Box(V.Glyph("scan",V.Blue,35),V.Active,33);mark.Width=mark.Height=66;
            var intro=V.Col(mark,V.Text("添加第一个工具",19,V.Ink,true).Margin(0,14),
                V.Text("目前没有监测任何工具",13,V.Muted).Margin(0,7),
                V.Text("检测后，勾选你想添加的工具",13,V.Muted).Margin(0,4,0,18),
                V.ActionButton("DetectTools","检测工具",Detect));
            foreach(FrameworkElement e in intro.Children)e.HorizontalAlignment=HorizontalAlignment.Center;
            body.Child=V.Box(intro,V.Card,21,0,28);
            return root;
        }
        tabs.Child=Filters(s);
        var list=CreateRows(s);
        var viewer=new ScrollViewer{Content=list,MaxHeight=MaxList,MinHeight=Math.Min(searchHeight,MaxList),
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,PanningMode=PanningMode.VerticalOnly,Focusable=false};
        View=viewer;
        double offset=Scroll;
        viewer.Loaded+=(o,e)=>viewer.ScrollToVerticalOffset(offset);
        body.Child=V.WithScroll(viewer,y=>{if(View==viewer)Scroll=y;});
        return root;
    }
    Border SearchBar(string prior){
        var glass=V.Frame(null,23);glass.Margin=new Thickness(0,12,0,0);
        glass.Padding=new Thickness(4,4,9,4);
        var input=new TextBox{Name="TaskSearch",Text=prior,Foreground=V.B(V.Ink),CaretBrush=V.B(V.Blue),
            Background=Brushes.Transparent,BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,
            FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),FontSize=12.5,MaxLength=120,Padding=new Thickness(0),Height=30};
        Search=input;
        System.Windows.Automation.AutomationProperties.SetName(input,"搜索任务或工具");
        var placeholder=V.Text("搜索任务或工具",12.5,V.Muted).Margin(2);
        placeholder.IsHitTestVisible=false;
        var field=new Grid();field.Children.Add(placeholder);field.Children.Add(input);
        var clear=V.Button("close","清空搜索",()=>{input.Clear();input.Focus();});
        clear.Width=clear.Height=22;
        var well=V.Box(V.Split(V.Glyph("search",V.Muted,16).Margin(0,0,5),field,clear),V.Well,17,9,0);
        well.Height=34;well.BorderThickness=new Thickness(1);
        input.GotKeyboardFocus+=(s,e)=>well.BorderBrush=V.B(V.Blue);
        input.LostKeyboardFocus+=(s,e)=>well.BorderBrush=Brushes.Transparent;
        well.MouseLeftButtonDown+=(s,e)=>{if(!input.IsKeyboardFocusWithin)input.Focus();};
        Action hint=()=>{
            bool empty=input.Text.Length==0;
            placeholder.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
            clear.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
        };
        hint();
        input.TextChanged+=(s,e)=>{
            if(input!=Search)return;
            hint();Scroll=0;FocusKey="";
            if(Query=="")searchHeight=0;
            else if(searchHeight==0 && View!=null)searchHeight=View.ActualHeight;
            if(QueryChanged!=null)QueryChanged();
        };
        var manage=V.Click(V.Box(V.H(V.Glyph("grid",V.Blue,16),V.Text("管理工具",12.5,V.Blue,true).Margin(6)),"Transparent",16,9,7),Manage,"检测、暂停、移除工具或切换窗口");
        glass.Child=V.Split(null,well,manage.Margin(7));
        return glass;
    }
    Border Filters(Snapshot s){
        var grid=new Grid();int[] ns=V.Counts(s);
        for(int i=0;i<4;i++){
            int id=i;grid.ColumnDefinitions.Add(new ColumnDefinition());
            if(i>0&&Filter!=i&&Filter!=i-1){
                var rule=new Border{Height=24,Width=1,Background=V.B(V.Line),HorizontalAlignment=HorizontalAlignment.Left};
                Grid.SetColumn(rule,i);grid.Children.Add(rule);
            }
            var count=V.H(V.Glyph(V.Icons[i],V.TabColor(i),17),V.Text(V.Count(ns[i]),17,V.Ink,true).Margin(6));
            var label=V.Text(V.Groups[i],12,V.Ink).Margin(0,1);
            count.HorizontalAlignment=label.HorizontalAlignment=HorizontalAlignment.Center;
            var center=V.Col(count,label);center.VerticalAlignment=VerticalAlignment.Center;
            var tab=V.Box(center,Filter==i?(V.Dark?"#455367":"White"):"Transparent",15);
            tab.Height=51;
            V.Click(tab,()=>Select(Filter==id?-1:id),V.Groups[i]+" · 再次点击恢复全部任务");
            Grid.SetColumn(tab,i);grid.Children.Add(tab);
        }
        return V.Box(grid,V.Well,18,3,3).Margin(0,0,0,11);
    }
    public static bool Matches(Item item,string query,bool privacy){
        return String.IsNullOrWhiteSpace(query) || item.App.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
            !privacy && (item.Short.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 || item.Question.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0);
    }
    StackPanel CreateRows(Snapshot s){
        string query=Query;
        var rows=s.Items.Where(x=>Matches(x,query,Privacy)&&(Filter<0 || Filter==0&&V.Attention(x)
            || Filter==1&&x.State==Stage.Running || Filter==2&&x.PendingResult || Filter==3&&x.State==Stage.Done&&!x.PendingResult))
            .OrderByDescending(x=>x.Key==FocusKey)
            .ThenBy(x=>x.State==Stage.Waiting?0:x.State==Stage.Error?1:x.State==Stage.Unclear?2:3)
            .ThenByDescending(x=>x.At).ToList();
        var stack=V.Col();
        int start=rows.TakeWhile(x=>x.State==Stage.Waiting || (x.Key==FocusKey && V.Attention(x))).Count();
        for(int i=0;i<rows.Count;i++){
            var x=rows[i];
            string title=Privacy?"会话 "+(s.Items.IndexOf(x)+1):x.Short;
            var row=i<start?V.Decision(x,Privacy,title,()=>Jump(x)):
                V.TaskRow(x,Privacy,title,Unseen.Contains(x.Key),i==start,i==rows.Count-1,()=>Jump(x),()=>ReadOne(x));
            row.MouseRightButtonUp+=(sender,e)=>{e.Handled=true;if(More!=null)More(x);};
            if(i<start&&i>0)row.Margin(0,7);
            if(i!=start){stack.Children.Add(row);continue;}
            var label=V.Text(query!=""?"搜索结果":Filter<0?"最近任务":V.Groups[Filter],12,V.Muted,true);
            Border action;
            if(query=="" && (Filter==-1||Filter==2) && (Unseen.Count>0 || rows.Any(t=>t.PendingResult)))
                action=V.Click(V.Box(V.H(V.Glyph("seen",V.Blue,15),V.Text("全部已读",12,V.Blue).Margin(5)),"Transparent",12,6,4),Acknowledge,"标记已完成的任务为已读，待决定项仍保留");
            else if(Filter>=0)action=V.Click(V.Box(V.Text("显示全部",12,V.Blue),"Transparent",12,6,4),()=>Select(-1),"取消筛选");
            else action=V.Box(V.Text(query==""?"近 24 小时":rows.Count+" 项",12,V.Muted),"Transparent",4,4,0);
            var bar=V.Split(label,null,action).Margin(6);bar.Height=40;
            stack.Children.Add(V.Col(bar,row));
        }
        if(rows.Count==0){
            string text=query!=""?"没有找到相关任务":Filter<0?"等待新的任务":"暂无"+V.Groups[Filter]+"的任务";
            var empty=V.Col(V.Glyph(query==""?"done":"search",V.Blue,27),V.Text(text,14,V.Ink,true).Margin(0,8));
            if(query!="" || Filter>=0)empty.Children.Add(V.Click(V.Box(V.Text("查看全部",12,V.Blue),"Transparent",12,8,5),()=>{ClearSearch();Select(-1);},"清除搜索和筛选").Margin(0,6));
            foreach(FrameworkElement e in empty.Children)e.HorizontalAlignment=HorizontalAlignment.Center;
            stack.Children.Add(V.Box(empty,V.Card,20,0,32));
        }
        return stack;
    }
}
}
