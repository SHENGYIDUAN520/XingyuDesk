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
        internal DockLayout DockPlan(){return new DockLayout(P,Data.Entries);}
        internal List<DockSlot> DockSlots{get{return DockPlan().Root();}}
        internal bool EditDock(Func<DockLayout,bool> edit,string orderedFolder=null){
            if(Ending)return false;
            var layout=DockPlan();
            if(!edit(layout)||!layout.Apply(P,Demo?null:new Func<Prefs,bool>(Files.Save))){
                if(layout.Error!="")Notice(layout.Error);
                return false;
            }
            var reopen=DockPopup.AfterSort(this,orderedFolder);
            DockPopup.Close();Reload();
            if(reopen!=null)reopen();
            return true;
        }
        internal void ManagePins(string parent=null){
            if(Window==null)Window=new Library(this);
            Window.SelectDockFolder(parent);
            if(Demo)Window.Navigate("启动栏");else Show("启动栏");
        }
        internal string SuggestedFolderName(){
            const string stem="常用工具";
            string name=stem;
            for(int n=2;P.DockFolders.Any(f=>f.Name==name);n++)name=stem+" "+n;
            return name;
        }
        internal void AskFolder(Entry first,DockFolder folder=null){
            if(Window==null||!Window.IsVisible&&!Demo)ManagePins();
            bool create=folder==null;
            Window.Ask(create?"新建启动栏文件夹":"重命名文件夹",
                create?"先放入所选应用，其他应用可直接拖进来。":"仅更改启动栏名称，保留磁盘文件与分类。",
                create?SuggestedFolderName():folder.Name,name=>{
                    if(create)EditDock(x=>x.Create(name,first));
                    else EditDock(x=>x.Rename(folder.Id,name));
                });
        }
        MenuItem OrderMenu(string parent,string key){
            var order=UI.Item("调整位置",UI.Sort,null);
            var level=DockPlan().Level(parent);
            int i=level.FindIndex(s=>s.Key==key);
            Action<string,string,int> add=(name,icon,step)=>{
                var choice=UI.Item(name,icon,()=>EditDock(x=>x.Move(parent,key,step)));
                choice.IsEnabled=i>=0&&(step<0?i>0:i<level.Count-1);
                order.Items.Add(choice);
            };
            add("左移一位",UI.Back,-1);add("右移一位",UI.Right,1);
            add("移到最前",UI.Sort,-level.Count);add("移到最后",UI.Sort,level.Count);
            return order;
        }
        void AddDockActions(ContextMenu menu,Entry app,bool pinned){
            var parent=P.DockFolders.FirstOrDefault(f=>f.Members.Contains(app.Id));
            if(pinned)menu.Items.Add(OrderMenu(parent==null?null:parent.Id,"a:"+app.Id));
            var move=UI.Item(parent==null?"加入启动栏文件夹":"移到其他文件夹",UI.Folder,null);
            foreach(var f in P.DockFolders){
                if(parent==f)continue;
                var sub=UI.Item(f.Name,UI.Folder,()=>EditDock(x=>x.MoveInto(app,f.Id)));
                sub.IsEnabled=f.Members.Count<DockLayout.Limit;
                move.Items.Add(sub);
            }
            if(parent==null)move.Items.Add(UI.Item("新建文件夹…",UI.Plus,()=>AskFolder(app)));
            if(move.Items.Count>0)menu.Items.Add(move);
            if(parent!=null)menu.Items.Add(UI.Item("移出文件夹",UI.Back,()=>EditDock(x=>x.MoveInto(app,null))));
        }
        internal ContextMenu FolderMenu(DockFolder folder){
            var menu=new ContextMenu();
            menu.Items.Add(UI.Item("管理文件夹",UI.Folder,()=>ManagePins(folder.Id)));
            menu.Items.Add(UI.Item("重命名",UI.Edit,()=>AskFolder(null,folder)));
            menu.Items.Add(OrderMenu(null,"g:"+folder.Id));
            UI.Split(menu);
            menu.Items.Add(UI.Item("解散并保留固定应用",UI.Unpin,()=>EditDock(x=>x.Dissolve(folder.Id))));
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
        internal static Border Build(Hub hub,DockSlot item){
            int count=item.Items.Length;
            int cols=count<=4?2:count<=6||count==9?3:4;
            var header=UI.Columns(-1,0,0);
            var title=UI.T(item.Folder.Name,15,UI.White,true);title.ToolTip=item.Folder.Name;
            UI.Place(header,UI.Margin(title,4,0,4));
            UI.Place(header,UI.Center(UI.Margin(UI.Box(UI.Margin(UI.Num(count+"",12,UI.Blue),6,1,6,1),"#243553",8),4,0,8)),1);
            var manage=UI.IconBtn(UI.Settings,"管理文件夹",delegate{Close();hub.ManagePins(item.Folder.Id);},28);
            manage.Name="ManageFolder";UI.Place(header,manage,2);
            var grid=new UniformGrid{Columns=count==1?1:cols};
            var drag=new DockDrag(hub,item.Folder.Id);
            foreach(var app in item.Items){
                var icon=UI.Center(UI.AppIcon(app,32));
                var name=UI.T(app.Title(hub.P),12,UI.Ink);name.TextAlignment=TextAlignment.Center;
                var marker=DockDrag.Marker();
                var card=UI.Btn(UI.Layers(UI.Col(icon,UI.Margin(name,3,6,3)),marker),delegate{
                    Close();
                    var current=hub.Data.Entries.FirstOrDefault(x=>x.Id==app.Id&&x.Visible(hub.P));
                    if(current!=null)hub.Launch(current);
                },app.Title(hub.P)+"  ·  拖动排序，右键管理");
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
            body.Width=cols*87+26;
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
            var panel=Fit(Build(hub,item),work.Width/dpi,work.Height/dpi,free/dpi);
            var popup=new Popup{PlacementTarget=owner,Child=panel,Tag=item.Folder.Id,AllowsTransparency=true,StaysOpen=false,
                Placement=above?PlacementMode.Top:PlacementMode.Bottom,VerticalOffset=above?-8:8};
            var parent=Window.GetWindow(owner);
            RoutedEventHandler unload=delegate{popup.IsOpen=false;};
            EventHandler hidden=delegate{popup.IsOpen=false;};
            owner.Unloaded+=unload;
            if(parent!=null)parent.Deactivated+=hidden;
            panel.PreviewKeyDown+=delegate(object sender,KeyEventArgs args){
                if(args.Key==Key.Escape){args.Handled=true;popup.IsOpen=false;}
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
            Button pick=null;
            string label=create?"新建文件夹":folder==null?"固定应用":"添加应用";
            pick=UI.LabelBtn(create?UI.AddFolder:UI.Plus,label,delegate{
                var menu=new ContextMenu();
                var layout=hub.DockPlan();
                var pinned=layout.Root().Where(s=>!s.Grouped).Select(s=>s.Items[0]).ToList();
                Func<Entry,MenuItem> option=app=>{
                    var item=UI.Item(app.Title(P),null,delegate{
                        if(create)hub.AskFolder(app);
                        else if(folder==null)hub.Pin(app);
                        else hub.EditDock(x=>x.MoveInto(app,folder.Id));
                    });
                    item.Icon=UI.AppIcon(app,17);((TextBlock)item.Header).MaxWidth=222;
                    return item;
                };
                if((create||folder!=null)&&pinned.Count>0){
                    var top=UI.Item("已固定的应用",UI.Pin,null);
                    foreach(var app in pinned)top.Items.Add(option(app));
                    menu.Items.Add(top);
                }
                if(folder!=null||layout.Root().Count<DockLayout.Limit){
                    foreach(var cat in hub.Visible.Where(e=>!e.Pinned(P)).GroupBy(e=>e.Group(P)).OrderBy(x=>x.Key)){
                        var sub=UI.Item(cat.Key,UI.Symbol(cat.Key),null,UI.ColorFor(cat.Key));
                        foreach(var app in cat)sub.Items.Add(option(app));
                        menu.Items.Add(sub);
                    }
                }
                if(menu.Items.Count==0){Toast("没有可添加的应用，可在应用库中右键调整分组");return;}
                UI.Open(menu,pick);
            },!create);
            pick.Name=create?"NewDockFolder":"AddDockPin";
            return pick;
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
                bar.Children.Add(back);bar.Children.Add(UI.Margin(rename,6,0,12));
                pick.IsEnabled=folder.Members.Count<DockLayout.Limit;
            }
            bar.Children.Add(pick);
            var caption=UI.Columns(-1,0);
            var title=UI.T(folder==null?"排列顺序":folder.Name,16.5,UI.White,true);
            title.ToolTip=title.Text;
            UI.Place(caption,UI.Margin(title,1,0,6));UI.Place(caption,bar,1);
            content.Children.Add(UI.Margin(caption,0,0,0,10));
            if(slots.Count==0){
                Empty(folder==null?"尚未固定应用":"暂时没有可见的应用","选择上方的添加按钮来放入应用。",UI.Pin);
                return;
            }
            var drag=new DockDrag(hub,parent);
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
                    UI.Place(label,UI.Center(UI.Margin(UI.Row(UI.Num(slot.Items.Length+"",12,UI.Blue),UI.Margin(UI.G(UI.Arrow,11,UI.Blue),4)),0,0,8)),4);
                }
                var grip=UI.Btn(label,delegate{
                    if(slot.Grouped)EnterDockFolder(slot.Folder.Id);
                    else UI.Open(hub.AppMenu(slot.Items[0]),more);
                },slot.Description(P)+(slot.Grouped?"  ·  管理文件夹":"  ·  快捷操作"));
                grip.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                grip.Name="DockGrip"+index;
                UI.Place(row,grip);UI.Place(row,tools,1);
                var marker=DockDrag.Marker();
                var frame=UI.Layers(UI.Box(UI.Margin(row,4,0,10),"#192A44",12,0,"#304260"),marker);
                frame.Height=54;
                UI.Context(grip,()=>hub.SlotMenu(slot));
                drag.Attach(slot,frame,grip,marker);
                rows.Children.Add(UI.Margin(frame,5,0,5,8));
            }
            content.Children.Add(rows);
            string hint=folder==null?"拖动应用或文件夹排序。拖到文件夹中央即可加入，右键查看更多操作。":"拖动调整文件夹内顺序。右键可移出或更换文件夹。";
            content.Children.Add(UI.Margin(UI.T(hint,12,UI.Soft),1,7));
        }
    }
}
