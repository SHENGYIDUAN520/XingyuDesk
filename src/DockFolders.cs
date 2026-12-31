using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Xingyu {
    sealed partial class Hub {
        internal DockDrag DockGesture;
        readonly DockHistory dockHistory=new DockHistory();
        internal bool CanRestoreDock(bool redo){return dockHistory.Can(P,redo);}
        internal bool RestoreDock(bool redo){
            if(Ending)return false;
            string error;
            if(!dockHistory.Restore(P,Data.Entries,redo,Demo?null:new Func<Prefs,bool>(Files.Save),out error)){
                if(error!="")Notice(error);
                return false;
            }
            RefreshDock(null);return true;
        }
        internal DockLayout DockPlan(){return new DockLayout(P,Data.Entries);}
        internal List<DockSlot> DockSlots{get{return DockPlan().Root();}}
        internal bool EditDock(Func<DockLayout,bool> edit,string orderedFolder=null,Action<string> onError=null){
            if(Ending)return false;
            dockHistory.Check(P);
            var before=new DockState(P);
            var layout=DockPlan();
            if(!edit(layout)||!layout.Apply(P,Demo?null:new Func<Prefs,bool>(Files.Save))){
                if(layout.Error!=""){
                    if(onError!=null)onError(layout.Error);else Notice(layout.Error);
                }
                return false;
            }
            dockHistory.Record(before,P);
            RefreshDock(orderedFolder);
            return true;
        }
        void RefreshDock(string orderedFolder){
            if(DockGesture!=null)DockGesture.Cancel();
            var reopen=DockPopup.AfterSort(this,orderedFolder);
            DockPopup.Close();
            if(Dock!=null)Dock.RefreshShelf();
            if(Window!=null&&(Demo||Window.IsVisible))Window.Rebuild(true);
            if(reopen!=null)reopen();
        }
        internal void ManagePins(string parent=null){
            if(Window==null)Window=new Library(this);
            Window.SelectDockFolder(parent);
            if(Demo)Window.Navigate("启动栏");else Show("启动栏");
        }
        internal void PickDockApps(string parent,bool create,Entry first=null){
            if(Window==null||!Window.IsVisible&&!Demo)ManagePins(parent);
            Window.ChooseDockApps(parent,create,first);
        }
        internal string SuggestedFolderName(string stem="常用工具"){
            if(String.IsNullOrWhiteSpace(stem)||stem.Length>18)stem="常用工具";
            string name=stem;
            for(int n=2;P.DockFolders.Any(f=>String.Equals(f.Name,name,StringComparison.CurrentCultureIgnoreCase));n++)name=stem+" "+n;
            return name;
        }
        internal void AskFolder(Entry first,DockFolder folder=null){
            if(folder==null){PickDockApps(null,true,first);return;}
            if(Window==null||!Window.IsVisible&&!Demo)ManagePins(folder.Id);
            Window.Ask("重命名文件夹","使用 1 到 24 个字符，保留磁盘文件与应用分类。",
                folder.Name,name=>EditDock(x=>x.Rename(folder.Id,name)),24,name=>{
                    var plan=DockPlan();
                    if(plan.ById(folder.Id)==null)return "文件夹已变化，请重新选择";
                    plan.Rename(folder.Id,name);return plan.Error;
                });
        }
        MenuItem OrderMenu(string parent,string key){
            var order=UI.Item("调整位置",UI.Sort,null);
            var level=DockPlan().Level(parent);
            int i=level.FindIndex(s=>s.Key==key);
            Action<string,string,int> add=(name,icon,step)=>{
                var choice=UI.Item(name,icon,()=>EditDock(x=>x.Move(parent,key,step),parent));
                choice.IsEnabled=i>=0&&(step<0?i>0:i<level.Count-1);
                order.Items.Add(choice);
            };
            add("左移一位",UI.Back,-1);add("右移一位",UI.Right,1);
            add("移到最前",UI.Sort,-level.Count);add("移到最后",UI.Sort,level.Count);
            return order;
        }
        internal MenuItem DockHistoryMenu(){
            var menu=UI.Item("撤销与重做",UI.Undo,null);
            var undo=UI.Item("撤销上次整理",UI.Undo,()=>RestoreDock(false));
            var redo=UI.Item("重做上次整理",UI.Redo,()=>RestoreDock(true));
            undo.IsEnabled=CanRestoreDock(false);redo.IsEnabled=CanRestoreDock(true);
            menu.Items.Add(undo);menu.Items.Add(redo);menu.IsEnabled=undo.IsEnabled||redo.IsEnabled;
            return menu;
        }
        static MenuItem DestinationMenu(DockFolder f,int needed,Action change){
            bool fits=f.Members.Count+needed<=DockLayout.Limit;
            var option=UI.Item(f.Name+"   "+f.Members.Count+"/12"+(fits?"":"  ·  空间不足"),UI.Folder,change);
            option.IsEnabled=fits;((TextBlock)option.Header).MaxWidth=288;option.ToolTip=f.Name;
            return option;
        }
        void AddDockActions(ContextMenu menu,Entry app,bool pinned){
            var parent=P.DockFolders.FirstOrDefault(f=>f.Members.Contains(app.Id));
            if(pinned)menu.Items.Add(OrderMenu(parent==null?null:parent.Id,"a:"+app.Id));
            var move=UI.Item(parent==null?"加入启动栏文件夹":"移到其他文件夹",UI.Folder,null);
            foreach(var f in P.DockFolders){
                if(parent==f)continue;
                move.Items.Add(DestinationMenu(f,1,()=>EditDock(x=>x.MoveInto(app,f.Id))));
            }
            move.Items.Add(UI.Item("新建文件夹…",UI.Plus,()=>AskFolder(app)));
            menu.Items.Add(move);
            if(parent!=null){
                var plan=DockPlan();
                bool fits=plan.Level(parent.Id).Count<=1||plan.Root().Count<DockLayout.Limit;
                var take=UI.Item(fits?"移出文件夹":"移出文件夹（启动栏已满）",UI.Back,()=>EditDock(x=>x.MoveInto(app,null)));
                take.IsEnabled=fits;menu.Items.Add(take);
            }
        }
        internal MenuItem SortDockMenu(DockFolder folder){
            var order=UI.Item("排列文件夹内应用",UI.Sort,null);
            order.Items.Add(UI.Item("按名称排列",UI.List,()=>EditDock(x=>x.SortFolder(folder.Id,P,false),folder.Id)));
            order.Items.Add(UI.Item("按最近打开排列",UI.Clock,()=>EditDock(x=>x.SortFolder(folder.Id,P,true),folder.Id)));
            order.IsEnabled=DockPlan().Level(folder.Id).Count>1;return order;
        }
        internal ContextMenu FolderMenu(DockFolder folder){
            var menu=new ContextMenu();
            menu.Items.Add(UI.Item("管理文件夹",UI.Folder,()=>ManagePins(folder.Id)));
            var add=UI.Item("添加应用…",UI.Plus,()=>PickDockApps(folder.Id,false));
            add.IsEnabled=folder.Members.Count<DockLayout.Limit;menu.Items.Add(add);
            menu.Items.Add(UI.Item("重命名",UI.Edit,()=>AskFolder(null,folder)));
            menu.Items.Add(SortDockMenu(folder));
            menu.Items.Add(OrderMenu(null,"g:"+folder.Id));
            var merge=UI.Item("合并到其他文件夹",UI.AddFolder,null);
            foreach(var other in P.DockFolders.Where(f=>f.Id!=folder.Id)){
                merge.Items.Add(DestinationMenu(other,folder.Members.Count,()=>EditDock(x=>x.Merge(folder.Id,other.Id))));
            }
            if(merge.Items.Count>0)menu.Items.Add(merge);
            UI.Split(menu);
            var layout=DockPlan();
            int more=layout.Level(folder.Id).Count-1;
            bool fits=more<=0||layout.Root().Count+more<=DockLayout.Limit;
            var dissolve=UI.Item(fits?"解散并保留固定应用":"无法解散（启动栏空间不足）",UI.Unpin,()=>EditDock(x=>x.Dissolve(folder.Id)));
            dissolve.IsEnabled=fits;menu.Items.Add(dissolve);
            return menu;
        }
        internal void OpenSlot(DockSlot item,Button owner,bool above){
            if(item.Grouped)DockPopup.Open(this,item,owner,above);
            else Launch(item.Items[0]);
        }
        internal ContextMenu SlotMenu(DockSlot slot){
            return slot.Grouped?FolderMenu(slot.Folder):AppMenu(slot.Items[0]);
        }
    }

    static class DockPopup {
        static Popup active;
        internal static Popup Active{get{return active;}}
        public static void CloseFor(Window owner){
            if(active!=null&&Window.GetWindow(active.PlacementTarget)==owner)Close();
        }
        public static void Close(){
            var old=active;active=null;
            if(old!=null)old.IsOpen=false;
        }
        internal static FrameworkElement Icon(DockSlot slot,double size){
            if(!slot.Grouped)return UI.AppIcon(slot.Items[0],size);
            var mosaic=new UniformGrid{Columns=2,Rows=2};
            foreach(var app in slot.Items.Take(4))mosaic.Children.Add(UI.Center(UI.AppIcon(app,size*.345)));
            var tile=UI.Size(UI.Box(mosaic,"#293E67",size*.25,size*.085,"#577ABC"),size,size);
            tile.Background=UI.Gradient("#3B649E","#203963",60);
            tile.IsHitTestVisible=false;
            return tile;
        }
        internal static Action AfterSort(Hub hub,string id){
            if(id==null||active==null||!active.IsOpen||!Object.Equals(active.Tag,id))return null;
            // Reload rebuilds both the home page and the shelf. Resolve their
            // replacement button instead of retaining a disconnected visual.
            var anchor=active.PlacementTarget as Button;
            if(anchor==null||String.IsNullOrEmpty(anchor.Name))return null;
            string name=anchor.Name;
            bool above=active.Placement==PlacementMode.Top;
            var window=Window.GetWindow(anchor);
            if(window==null)return null;
            return delegate{
                window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(delegate{
                    if(hub.Ending||!window.IsVisible||active!=null)return;
                    var button=LogicalTreeHelper.FindLogicalNode(window,name) as Button;
                    var slot=hub.DockSlots.FirstOrDefault(s=>s.Grouped&&s.Folder.Id==id);
                    if(button!=null&&button.IsVisible&&slot!=null)Open(hub,slot,button,above);
                }));
            };
        }
        static void Actions(Hub hub,Entry app,bool keyboard){
            var anchor=active==null?null:active.PlacementTarget as FrameworkElement;
            if(anchor==null)return;
            Close();
            var current=hub.Data.Entries.FirstOrDefault(x=>x.Id==app.Id&&x.Visible(hub.P));
            if(current!=null)UI.ShowMenu(hub.AppMenu(current),anchor,keyboard?PlacementMode.Top:PlacementMode.MousePoint);
        }
        internal static Border Build(Hub hub,DockSlot item,DockDrag outer=null){
            int count=item.Items.Length;
            int cols=count<=4?2:count<=6||count==9?3:4;
            var header=UI.Columns(-1,0,0,0);
            var title=UI.T(item.Folder.Name,15,UI.White,true);title.ToolTip=item.Folder.Name;
            UI.Place(header,UI.Margin(title,4,0,4));
            UI.Place(header,UI.Center(UI.Margin(UI.Box(UI.Margin(UI.Num(count+"",12,UI.Blue),6,1,6,1),"#243553",8),4,0,8)),1);
            bool full=item.Folder.Members.Count>=DockLayout.Limit;
            var add=UI.IconBtn(UI.Plus,full?"文件夹已满":"添加应用",delegate{Close();hub.PickDockApps(item.Folder.Id,false);},28);
            add.Name="AddFolderApps";add.IsEnabled=!full;ToolTipService.SetShowOnDisabled(add,true);
            UI.Place(header,add,2);
            var manage=UI.IconBtn(UI.Settings,"管理文件夹",delegate{Close();hub.ManagePins(item.Folder.Id);},28);
            manage.Name="ManageFolder";UI.Place(header,manage,3);
            var grid=new UniformGrid{Columns=count==1?1:cols};
            var drag=new DockDrag(hub,item.Folder.Id,outer);
            foreach(var app in item.Items){
                var icon=UI.Center(UI.AppIcon(app,32));
                var name=UI.T(app.Title(hub.P),12,UI.Ink);name.TextAlignment=TextAlignment.Center;
                var marker=DockDrag.Marker();
                var card=UI.Btn(UI.Layers(UI.Col(icon,UI.Margin(name,3,6,3)),marker),delegate{
                    Close();
                    var current=hub.Data.Entries.FirstOrDefault(x=>x.Id==app.Id&&x.Visible(hub.P));
                    if(current!=null)hub.Launch(current);
                },app.Title(hub.P)+"  ·  拖回启动栏移出，拖到其他文件夹换组，右键管理");
                drag.Attach(new DockSlot(null,app),card,card,marker);
                card.PreviewMouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e){
                    e.Handled=true;Actions(hub,app,false);
                };
                card.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                    if(e.Key!=Key.Apps&&(e.Key!=Key.F10||Keyboard.Modifiers!=ModifierKeys.Shift))return;
                    e.Handled=true;Actions(hub,app,true);
                };
                card.Name="FolderApp"+grid.Children.Count;
                card.Height=74;card.Padding=new Thickness(3);
                UI.Animate(card,icon,1.1);grid.Children.Add(card);
            }
            var body=UI.Box(UI.Col(UI.Margin(header,3,0,3,7),UI.Margin(UI.Rule(false,"#304260"),3,0,3,5),grid),"#192A44",18,12,"#587ABA");
            body.Width=Math.Max(224,cols*87+26);
            KeyboardNavigation.SetTabNavigation(body,KeyboardNavigationMode.Cycle);
            return body;
        }
        // A small work area at high DPI may not fit all three rows above
        // the taskbar. Keep the same physical hit areas on ordinary screens.
        internal static Viewbox Fit(Border body,double workWidth,double workHeight,double free){
            return new Viewbox{Child=body,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                MaxWidth=Math.Max(1,workWidth-16),MaxHeight=Math.Max(1,Math.Min(workHeight*.72,free-14))};
        }
        internal static void Open(Hub hub,DockSlot item,Button owner,bool above){
            if(active!=null&&active.PlacementTarget==owner&&active.IsOpen){Close();return;}
            UI.CloseActiveMenu();Close();
            var screen=Displays.ScreenOf(owner);
            var work=screen.WorkingArea;
            double dpi=Displays.Scale(screen);
            var top=owner.PointToScreen(new Point(0,0));
            var bottom=owner.PointToScreen(new Point(0,owner.ActualHeight));
            double free=Math.Max(top.Y-work.Top,work.Bottom-bottom.Y);
            var panel=Fit(Build(hub,item,owner.Tag as DockDrag),work.Width/dpi,work.Height/dpi,free/dpi);
            var popup=new Popup{PlacementTarget=owner,Child=panel,Tag=item.Folder.Id,AllowsTransparency=true,StaysOpen=false,
                Placement=above?PlacementMode.Top:PlacementMode.Bottom,VerticalOffset=above?-8:8};
            var parent=Window.GetWindow(owner);
            RoutedEventHandler unload=delegate{popup.IsOpen=false;};
            EventHandler hidden=delegate{popup.IsOpen=false;};
            owner.Unloaded+=unload;
            if(parent!=null)parent.Deactivated+=hidden;
            panel.PreviewKeyDown+=delegate(object sender,KeyEventArgs args){
                if(args.Key==Key.Escape){
                    args.Handled=true;
                    if(hub.DockGesture!=null)hub.DockGesture.Cancel();else popup.IsOpen=false;
                }
                if(args.Key==Key.F2&&Keyboard.Modifiers==ModifierKeys.None&&hub.DockGesture==null){
                    args.Handled=true;Close();hub.AskFolder(null,item.Folder);
                }
            };
            popup.Closed+=delegate{
                owner.Unloaded-=unload;
                if(parent!=null)parent.Deactivated-=hidden;
                if(active==popup)active=null;
            };
            active=popup;popup.IsOpen=true;
        }
    }

    sealed partial class Library {
        string selectedDockFolder;
        internal void SelectDockFolder(string id){
            pinsTab=2;selectedDockFolder=id;
        }
        void EnterDockFolder(string id){
            SelectDockFolder(id);Rebuild(false);
        }
        Button PinPicker(DockFolder folder,bool create){
            string label=create?"新建文件夹":folder==null?"固定应用":"添加应用";
            var pick=UI.LabelBtn(create?UI.AddFolder:UI.Plus,label,
                ()=>hub.PickDockApps(folder==null?null:folder.Id,create),!create);
            pick.Name=create?"NewDockFolder":"AddDockPin";
            return pick;
        }
        // The strip stays at the top of a folder's editor. It mirrors the
        // actual dock order and provides explicit destinations for moving out.
        DockDrag DockTargets(DockLayout layout,DockFolder current){
            var line=UI.Columns(82,-1);
            UI.Place(line,UI.Center(UI.Col(UI.T("启动栏",13,UI.Ink,true),UI.Margin(UI.T("拖到这里",11,UI.Soft),0,2))));
            var strip=new UniformGrid{Rows=1,HorizontalAlignment=HorizontalAlignment.Left};
            var outer=new DockDrag(hub);
            foreach(var slot in layout.Root()){
                bool here=slot.Grouped&&current.Id==slot.Folder.Id;
                string name=slot.Title(P);
                var text=UI.T(name,11,here?UI.Blue:UI.Soft,here);
                text.TextAlignment=TextAlignment.Center;
                var marker=DockDrag.Marker();
                var target=UI.Btn(UI.Layers(UI.Center(UI.Col(UI.Center(DockPopup.Icon(slot,24)),UI.Margin(text,3,3,3))),marker),delegate{
                    if(slot.Grouped)EnterDockFolder(slot.Folder.Id);else EnterDockFolder(null);
                },name+"  ·  "+(slot.Grouped&&!here?"拖到中央换组，拖到边缘移出":"拖到左侧或右侧移出文件夹"));
                if(here){target.Background=UI.B("#243553");target.BorderBrush=UI.B(UI.Blue);}
                target.Name="DockTarget"+strip.Children.Count;
                target.VerticalContentAlignment=VerticalAlignment.Stretch;
                outer.Target(slot,target,marker);
                strip.Children.Add(UI.Size(target,60,54));
            }
            UI.Place(line,strip,1);
            content.Children.Add(UI.Margin(UI.Box(line,"#192A44",14,5,"#304260"),0,0,0,9));
            return outer;
        }
        void PinOrder(){
            var layout=hub.DockPlan();
            var folder=layout.ById(selectedDockFolder);
            string parent=selectedDockFolder=folder==null?null:folder.Id;
            var slots=layout.Level(parent);
            var bar=UI.Row();
            var pick=PinPicker(folder,false);
            if(folder==null){
                bar.Children.Add(UI.Margin(PinPicker(null,true),0,0,8));
                pick.IsEnabled=slots.Count<DockLayout.Limit;
            }else{
                var back=SmallLink("返回全部",()=>EnterDockFolder(null),UI.Back);back.Name="BackToPins";
                var rename=SmallLink("重命名",()=>hub.AskFolder(null,folder),UI.Edit);rename.Name="RenameFolder";
                Button options=null;
                options=UI.IconBtn(UI.Menu,"文件夹快捷操作",()=>UI.Open(hub.FolderMenu(folder),options),30);
                options.Name="DockFolderOptions";
                bar.Children.Add(back);bar.Children.Add(UI.Margin(rename,6,0,6));bar.Children.Add(UI.Margin(options,0,0,12));
                pick.IsEnabled=folder.Members.Count<DockLayout.Limit;
            }
            bar.Children.Add(pick);
            var caption=UI.Columns(-1,0);
            var title=UI.T(folder==null?"排列顺序":folder.Name,16.5,UI.White,true);
            title.ToolTip=title.Text;title.MaxWidth=252;title.HorizontalAlignment=HorizontalAlignment.Left;
            string detail=folder==null?slots.Count(s=>s.Grouped)+" 个文件夹  ·  "+slots.Sum(s=>s.Items.Length)+" 个应用":
                folder.Members.Count+" / 12"+(folder.Members.Count>slots.Count?"  ·  "+(folder.Members.Count-slots.Count)+" 个隐藏或离线":"");
            UI.Place(caption,UI.Row(UI.Margin(title,1,0,12),UI.T(detail,12,UI.Soft)));UI.Place(caption,bar,1);
            content.Children.Add(UI.Margin(caption,0,0,0,10));
            if(slots.Count==0){
                Empty(folder==null?"尚未固定应用":"暂时没有可见的应用","选择上方的添加按钮来放入应用。",UI.Pin);
                return;
            }
            var drag=new DockDrag(hub,parent,folder==null?null:DockTargets(layout,folder));
            var rows=new UniformGrid{Columns=2,Margin=new Thickness(-5,0,-5,0)};
            for(int index=0;index<slots.Count;index++){
                var slot=slots[index];
                var left=UI.IconBtn(UI.Back,"左移",()=>hub.EditDock(x=>x.Move(parent,slot.Key,-1)),28);
                var right=UI.IconBtn(UI.Right,"右移",()=>hub.EditDock(x=>x.Move(parent,slot.Key,1)),28);
                left.Name="DockLeft"+index;right.Name="DockRight"+index;
                left.IsEnabled=index>0;right.IsEnabled=index<slots.Count-1;
                Button more=null;
                more=UI.IconBtn(UI.Menu,"快捷操作",()=>UI.Open(hub.SlotMenu(slot),more),30);
                more.Name="DockMore"+index;
                var tools=UI.Row(left,UI.Margin(right,4,0,7),more);
                var row=UI.Columns(-1,0);
                var label=UI.Columns(26,28,40,-1,0);
                UI.Place(label,UI.Center(UI.G("\uE700",12,UI.Mute)));
                UI.Place(label,UI.Center(UI.Num((index+1).ToString("00"),12,UI.Mute)),1);
                UI.Place(label,UI.Center(DockPopup.Icon(slot,29)),2);
                UI.Place(label,UI.Margin(UI.T(slot.Title(P),13.5,UI.Ink,true),6,0,4),3);
                if(slot.Grouped){
                    UI.Place(label,UI.Center(UI.Margin(UI.Row(UI.Tag(slot.Items.Length+" 项"),UI.Margin(UI.G(UI.Arrow,11,UI.Blue),4)),0,0,8)),4);
                }
                var grip=UI.Btn(label,delegate{
                    if(slot.Grouped)EnterDockFolder(slot.Folder.Id);
                    else UI.Open(hub.AppMenu(slot.Items[0]),more);
                },slot.Description(P)+(slot.Grouped?"  ·  管理文件夹":"  ·  快捷操作"));
                grip.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                grip.Name="DockGrip"+index;
                UI.Place(row,grip);UI.Place(row,tools,1);
                var marker=DockDrag.Marker();
                var card=UI.Box(UI.Margin(row,4,0,10),"#192A44",12,0,"#304260");
                if(slot.Grouped){
                    card.Background=UI.Paint(UI.Mix(UI.B("#192A44").Color,UI.B(UI.Blue).Color,.075));
                    card.BorderBrush=UI.Paint(UI.Alpha(UI.B(UI.Blue).Color,102));
                }
                var frame=UI.Layers(card,marker);
                frame.Height=folder==null?54:50;
                drag.Attach(slot,frame,grip,marker);
                UI.Context(grip,()=>hub.SlotMenu(slot));
                rows.Children.Add(UI.Margin(frame,5,0,5,8));
            }
            content.Children.Add(rows);
            string hint=folder==null?"拖到边缘排序，拖到文件夹中央加入。在同类图标中央停留可建组或合并。  Ctrl + Z 撤销 · Ctrl + Y 重做":
                "拖到上方启动栏可移出或换组。选中应用后按 Ctrl + ← / → 调整位置，按 Esc 返回全部。";
            content.Children.Add(UI.Margin(UI.T(hint,12,UI.Soft),1,7));
        }
    }
}
