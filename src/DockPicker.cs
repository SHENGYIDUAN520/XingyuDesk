using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Xingyu {
    sealed partial class Library {
        internal void ChooseDockApps(string parent,bool create,Entry first){
            if(ask)return;
            var layout=hub.DockPlan();
            var folder=layout.ById(parent);
            if(parent!=null&&folder==null){Toast("文件夹已变化，请重新选择");return;}
            int space=DockLayout.Limit-(create?0:folder!=null?folder.Members.Count:layout.Root().Count);
            if(space<=0){Toast(folder==null?"启动栏已满，可将应用加入文件夹":"文件夹已满");return;}
            var picker=new DockPicker(this,layout,folder,create,first,space);
            var shade=UI.Layers(UI.Center(picker));
            shade.Background=UI.B("#B6050C1D");
            KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(shade,KeyboardNavigationMode.Contained);
            modal=shade;ask=true;stage.Children.Add(shade);
            picker.Dismiss=delegate{
                if(modal!=shade)return;
                picker.Release();stage.Children.Remove(shade);modal=null;ask=false;query.Focus();
            };
            Motion.PageIn(picker);
            picker.FocusInput();
        }

        // Results and selection are independent: a search, a filter or scrolling
        // a row out of view must not discard the user's selection or its order.
        sealed class DockPicker:Border {
            readonly Library window;
            readonly Hub hub;
            readonly DockState start;
            readonly DockFolder target;
            readonly int space;
            readonly List<Entry> apps;
            readonly List<string> selected=new List<string>();
            readonly Dictionary<string,DockFolder> owners=new Dictionary<string,DockFolder>();
            readonly Dictionary<string,Action> updateRows=new Dictionary<string,Action>();
            readonly TextBox search,folderName;
            readonly StackPanel filters=UI.Row(),results=UI.Col();
            readonly ScrollViewer scroll;
            readonly Button ok,clear;
            readonly TextBlock status,count,summary;
            List<Entry> matches;
            ViewportRows rows;
            string scope="全部";
            internal Action Dismiss;

            internal DockPicker(Library owner,DockLayout layout,DockFolder folder,bool create,Entry first,int capacity){
                window=owner;hub=owner.hub;target=folder;space=capacity;
                start=new DockState(hub.P);
                Name="DockPicker";Width=664;Padding=new Thickness(24,20,24,22);CornerRadius=new CornerRadius(22);
                Background=UI.Paint(UI.Alpha(UI.B("#192A44").Color,252));BorderBrush=UI.B("#587ABA");BorderThickness=new Thickness(1);Effect=UI.Shadow();
                foreach(var f in layout.Folders)foreach(string id in f.Members)owners[id]=f;
                apps=hub.Visible.Where(e=>create||(folder==null?!e.Pinned(hub.P):!folder.Members.Contains(e.Id)))
                    .OrderBy(e=>owners.ContainsKey(e.Id)?2:e.Pinned(hub.P)?0:1)
                    .ThenBy(e=>e.Pinned(hub.P)?layout.Pins.IndexOf(e.Id):Int32.MaxValue)
                    .ThenBy(e=>e.Title(hub.P),StringComparer.CurrentCultureIgnoreCase).ToList();
                if(first!=null&&apps.Any(a=>a.Id==first.Id))selected.Add(first.Id);
                var header=UI.Columns(-1,0);
                string title=create?"新建启动栏文件夹":folder==null?"固定到启动栏":"添加到「"+folder.Name+"」";
                UI.Place(header,UI.T(title,19,UI.White,true));
                var close=UI.IconBtn(UI.Close,"取消选择  Esc",()=>Dismiss(),30);
                close.Name="CancelDockPicker";UI.Place(header,close,1);
                var panel=UI.Col(header);
                if(create){
                    folderName=Input("DockFolderName","文件夹名称",24);
                    folderName.Text=hub.SuggestedFolderName();
                    folderName.TextChanged+=delegate{Update();};
                    var line=UI.Columns(96,-1);
                    UI.Place(line,UI.T("文件夹名称",13,UI.Soft));
                    UI.Place(line,Frame(folderName),1);
                    panel.Children.Add(UI.Margin(line,0,13,0,0));
                }
                search=Input("DockPickerSearch","搜索应用、分类或拼音首字母",80);
                var hint=UI.T("搜索应用、分类或拼音首字母",13,UI.Mute);hint.IsHitTestVisible=false;
                var find=UI.Columns(26,-1,0);
                UI.Place(find,UI.G(UI.Search,15,UI.Soft));
                UI.Place(find,UI.Layers(hint,search),1);
                count=UI.T("",12,UI.Soft);UI.Place(find,count,2);
                search.TextChanged+=delegate{hint.Visibility=search.Text==""?Visibility.Visible:Visibility.Hidden;Refresh();};
                panel.Children.Add(UI.Margin(Frame(find),0,12,0,11));
                var line2=UI.Columns(-1,0);
                UI.Place(line2,filters);
                clear=owner.SmallLink("清空选择",delegate{selected.Clear();Refresh();},UI.Close);
                clear.Name="ClearDockChoice";UI.Place(line2,clear,1);
                panel.Children.Add(line2);
                scroll=UI.Scroll(results);scroll.Height=248;
                scroll.Style=(Style)Application.Current.FindResource("MainScrollViewer");
                panel.Children.Add(UI.Margin(scroll,-3,4,-3,12));
                panel.Children.Add(UI.Rule(false,"#304260"));
                var footer=UI.Columns(-1,0);
                summary=UI.T("",13.5,UI.Ink,true);summary.Name="DockSelectedCount";
                status=UI.T("",12,UI.Soft);status.Name="DockPickerHint";
                UI.Place(footer,UI.Margin(UI.Col(summary,UI.Margin(status,0,4)),0,0,12));
                ok=UI.LabelBtn(UI.Check,create?"创建文件夹":folder==null?"确认固定":"确认添加",Accept,true);
                ok.Name="CommitDockPicker";ok.ToolTip="Ctrl + Enter";
                UI.Place(footer,UI.Row(UI.LabelBtn(null,"取消",()=>Dismiss()),UI.Margin(ok,9)),1);
                panel.Children.Add(UI.Margin(footer,0,15));
                Child=panel;
                PreviewKeyDown+=Keys;
                Refresh();
            }
            static TextBox Input(string name,string label,int limit){
                var input=new TextBox{Name=name,MaxLength=limit,FontFamily=UI.Han,FontSize=13.5,
                    BorderThickness=new Thickness(0),Padding=new Thickness(0),Foreground=UI.B(UI.White),
                    Background=System.Windows.Media.Brushes.Transparent,CaretBrush=UI.B(UI.Blue),VerticalContentAlignment=VerticalAlignment.Center};
                System.Windows.Automation.AutomationProperties.SetName(input,label);
                return input;
            }
            static Border Frame(FrameworkElement child){
                var frame=UI.Box(child,"#111F37",11,0,"#344565");
                frame.Padding=new Thickness(10,0,10,0);frame.Height=38;
                child.IsKeyboardFocusWithinChanged+=delegate{frame.BorderBrush=UI.B(child.IsKeyboardFocusWithin?UI.Blue:"#344565");};
                return frame;
            }
            internal void FocusInput(){
                var field=folderName??search;field.Focus();field.SelectAll();
            }
            void Keys(object o,KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;Dismiss();return;}
                if(e.Key!=Key.Enter)return;
                if(Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(ok.IsEnabled)Accept();}
                else if(folderName!=null&&folderName.IsKeyboardFocused){e.Handled=true;search.Focus();}
                else if(search.IsKeyboardFocused){e.Handled=true;if(matches.Count>0)Select(matches[0]);}
            }
            void Accept(){
                if(!start.Matches(hub.P)){Error("启动栏已变化，请关闭后重新选择");return;}
                if(hub.EditDock(x=>x.AddSelection(selected,hub.Visible,target==null?null:target.Id,
                    folderName==null?null:folderName.Text),null,Error))Dismiss();
            }
            void Error(string message){status.Text=message;status.Foreground=UI.B(UI.IsLightPalette?UI.Blue:UI.Yellow);status.ToolTip=message;}
            void Update(){
                int n=selected.Count;
                int moved=selected.Count(owners.ContainsKey);
                summary.Text="已选 "+n+" / "+space+(moved>0?"    ·    将从其他文件夹移入 "+moved+" 项":"");
                status.Text="按选择顺序排列，跨搜索保留选择";
                status.Foreground=UI.B(UI.Soft);status.ToolTip=null;
                clear.IsEnabled=n>0;
                ok.IsEnabled=n>0&&(folderName==null||!String.IsNullOrWhiteSpace(folderName.Text));
                foreach(var refresh in updateRows.Values)refresh();
            }
            void Select(Entry app){
                if(!selected.Remove(app.Id)){
                    if(selected.Count>=space){Error("已选满，请先取消一项");return;}
                    selected.Add(app.Id);
                }
                if(scope=="已选")Refresh();else Update();
            }
            internal void Release(){
                if(rows!=null){rows.Dispose();rows=null;}
                updateRows.Clear();results.Children.Clear();
            }
            void Refresh(){
                Release();scroll.ScrollToTop();
                filters.Children.Clear();
                var scopes=target==null&&folderName==null?new[]{"全部","已选"}:new[]{"全部","启动栏","未固定","其他文件夹","已选"};
                foreach(string label in scopes){
                    var button=window.Filter(label,scope==label,delegate{
                        scope=label;
                        if(label=="已选"&&search.Text!="")search.Clear();else Refresh();
                    });
                    button.Name="DockScope"+filters.Children.Count;filters.Children.Add(button);
                }
                string q=TextKey.Clean(search.Text);
                var list=apps.Where(a=>q==""||window.IndexFor(a).Contains(q));
                if(scope=="已选")list=list.Where(a=>selected.Contains(a.Id)).OrderBy(a=>selected.IndexOf(a.Id));
                else if(scope=="启动栏")list=list.Where(a=>a.Pinned(hub.P)&&!owners.ContainsKey(a.Id));
                else if(scope=="其他文件夹")list=list.Where(a=>owners.ContainsKey(a.Id));
                else if(scope=="未固定")list=list.Where(a=>!a.Pinned(hub.P));
                matches=list.ToList();
                count.Text=matches.Count+" 项";
                if(matches.Count==0){
                    string empty=scope=="已选"&&selected.Count==0?"还没有选择应用":"没有匹配的应用";
                    results.Children.Add(UI.Margin(UI.Center(UI.T(empty,14,UI.Soft)),0,104));
                }else{
                    rows=new ViewportRows(scroll,results,(matches.Count+1)/2,62,Row,delegate(int row){
                        for(int i=2*row;i<Math.Min(matches.Count,2*row+2);i++)updateRows.Remove(matches[i].Id);
                    });
                    results.Children.Add(rows);
                }
                Update();
            }
            FrameworkElement Row(int row){
                var pair=UI.Columns(-1,-1);
                for(int i=row*2;i<Math.Min(matches.Count,row*2+2);i++){
                    var app=matches[i];string title=app.Title(hub.P);
                    DockFolder from;
                    string source=owners.TryGetValue(app.Id,out from)?"来自「"+from.Name+"」":app.Pinned(hub.P)?"启动栏":app.Group(hub.P);
                    var line=UI.Columns(42,-1,34);
                    UI.Place(line,UI.Center(UI.AppIcon(app,30)));
                    UI.Place(line,UI.Margin(UI.Col(UI.T(title,13,UI.Ink,true),UI.Margin(UI.T(source,11.5,UI.Soft),0,2)),5,0,4),1);
                    var order=UI.Num("",12,UI.Blue,true);
                    var badge=UI.Size(UI.Box(UI.Center(order),"#243553",11,0,"#577ABC"),22,22);
                    UI.Place(line,UI.Center(badge),2);
                    var b=UI.Btn(line,()=>Select(app),title+"  ·  "+source);
                    b.Name="DockChoice"+i;b.Padding=new Thickness(5,0,6,0);
                    Action refresh=delegate{
                        int n=selected.IndexOf(app.Id);
                        b.Background=n<0?UI.B("#111F37"):UI.B("#243553");
                        b.BorderBrush=UI.B(n<0?"#304260":UI.Blue);
                        order.Text=n<0?"":(n+1).ToString();
                        badge.Background=UI.B(n<0?"#192A44":"#263858");
                        System.Windows.Automation.AutomationProperties.SetItemStatus(b,n<0?"未选":"已选第 "+(n+1)+" 项");
                    };
                    updateRows[app.Id]=refresh;refresh();
                    UI.Place(pair,UI.Margin(b,3,3,3,3),i%2);
                }
                return pair;
            }
        }
    }
}
