using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Xingyu {
    static partial class UI {
        internal static ContextMenu MenuInTest{get{return activeMenu;}}
    }
    sealed partial class DockDrag {
        // Use actual arranged control positions and the same preview and commit
        // paths as the captured gesture. Never reposition the system cursor.
        internal static void DragInTest(Button source,Button destination,double fraction,bool abort=false){
            var drag=(DockDrag)source.Tag;
            var from=drag.tiles.Single(t=>t.Grip==source);
            var to=drag.tiles.Single(t=>t.Grip==destination);
            if(to.Frame.ActualWidth<=0)throw new InvalidOperationException("Missing drag layout");
            drag.pressed=from;
            var point=new Point(to.Frame.ActualWidth*fraction,to.Frame.ActualHeight*.5);
            drag.Move(target=>to.Frame.TranslatePoint(point,(UIElement)target));
            if(drag.action!=Drop.None&&to.Marker.Visibility!=Visibility.Visible)throw new InvalidOperationException("Missing drop preview");
            if(abort)drag.Cancel();else drag.Finish();
        }
    }
    partial class Preview {
        static Button DockButton(DependencyObject root,string name){
            var b=LogicalTreeHelper.FindLogicalNode(root,name) as Button;
            if(b==null)throw new InvalidOperationException("Missing "+name);
            return b;
        }
        static void DockStorageChecks(Entry[] apps){
            string previous=Files.Data;
            try{
                Files.Data=Path.Combine(target,"folder-profile-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Files.Data);
                File.WriteAllText(Files.Config,"{\"Schema\":3,\"Theme\":8,\"Quality\":4,\"PerformanceMode\":1,\"KeepField\":911,\"PinsSet\":true,\"Pins\":[\"a\",\"b\",\"c\"]}");
                var profile=Files.Settings();
                var plan=new DockLayout(profile,apps);
                bool created=plan.Create("常用工具",apps[0])&&plan.Apply(profile,Files.Save);
                profile=Files.Settings();plan=new DockLayout(profile,apps);
                bool joined=plan.MoveInto(apps[2],profile.DockFolders.Single().Id)&&plan.Apply(profile,Files.Save);
                profile=Files.Settings();plan=new DockLayout(profile,apps);
                Check(created&&joined&&plan.Root().Count==2&&String.Concat(profile.Pins)=="acb"&&
                    profile.PerformanceMode==1&&profile.Quality==4&&profile.Theme==8&&
                    File.ReadAllText(Files.Config).Contains("\"KeepField\":911"),
                    "legacy profile persists folders and unknown fields across two disk reloads");
                using(var hub=new Hub(true){P=profile}){
                    Check(hub.SuggestedFolderName()=="常用工具 2","subsequent folders offer an unused name");
                }
                string before=Json.Write(profile);
                string external=File.ReadAllText(Files.Config).Replace("911","912");
                File.WriteAllText(Files.Config,external);
                Check(plan.Dissolve(profile.DockFolders[0].Id)&&!plan.Apply(profile,Files.Save)&&
                    before==Json.Write(profile)&&external==File.ReadAllText(Files.Config),
                    "simultaneous profile edit rejects a stale folder change in memory and on disk");
            }finally{Files.Data=previous;Files.Settings();}
        }
        static void DockMixChecks(Entry[] apps){
            var p=new Prefs{Pins=apps.Take(8).Select(a=>a.Id).ToList()};
            var rng=new Random(1306);
            int saved=0,refused=0;
            for(int round=0;round<600;round++){
                string before=Json.Write(p);
                var model=new DockLayout(p,apps);
                var expected=new HashSet<string>(p.Pins);
                var app=apps[rng.Next(apps.Length)];
                var group=model.Folders.Count==0?null:model.Folders[rng.Next(model.Folders.Count)];
                int op=rng.Next(8);
                bool changed=false;
                switch(op){
                    case 0:
                        changed=model.Toggle(app);
                        if(!expected.Remove(app.Id))expected.Add(app.Id);
                        break;
                    case 1:
                        changed=model.Create("分组 "+rng.Next(8),app);expected.Add(app.Id);break;
                    case 2:case 3:
                        if(group!=null){changed=model.MoveInto(app,group.Id);expected.Add(app.Id);}
                        break;
                    case 4:changed=model.MoveInto(app,null);break;
                    case 5:if(group!=null)changed=model.Dissolve(group.Id);break;
                    default:
                        string parent=op==6||group==null?null:group.Id;
                        var slots=model.Level(parent);
                        if(slots.Count>0)changed=model.Move(parent,slots[rng.Next(slots.Count)].Key,rng.Next(-5,6));
                        break;
                }
                if(changed&&model.Apply(p,c=>round%19!=0)){
                    saved++;
                    var validated=Files.Validate(p.Clone());
                    var layout=new DockLayout(validated,apps);
                    var members=p.DockFolders.SelectMany(f=>f.Members).ToList();
                    if(p.Pins.Count!=expected.Count||!expected.SetEquals(p.Pins)||members.Count!=members.Distinct().Count()||
                        p.DockFolders.Any(f=>f.Members.Count<1||f.Members.Count>12)||layout.Root().Count>12||
                        !layout.Root().SelectMany(g=>g.Items).Select(a=>a.Id).SequenceEqual(p.Pins)||
                        !new DockState(p).Matches(validated))
                        throw new InvalidOperationException("Inconsistent dock after edit "+round);
                }else{
                    refused++;
                    if(!SameProfile(before,p))throw new InvalidOperationException("Rejected edit mutated profile "+round);
                }
            }
            Check(saved>100&&refused>100,"600 mixed pin, sort, folder and failed-save operations preserve all memberships");
        }
        static void DockDataChecks(){
            var first=Json.Read<object>("[{\"Id\":\"g\",\"Members\":[\"a\",\"b\"]}]");
            Check(SameJson(first,Json.Read<object>("[{\"Members\":[\"a\",\"b\"],\"Id\":\"g\"}]"))&&
                !SameJson(first,Json.Read<object>("[{\"Id\":\"g\",\"Members\":[\"b\",\"a\"]}]"))&&
                !SameJson(first,Json.Read<object>("[{\"Id\":\"h\",\"Members\":[\"a\",\"b\"]}]")),
                "nested JSON comparisons allow field reordering while preserving identifiers and member order");
            var p=Files.Validate(Json.Read<Prefs>("{\"Schema\":3,\"Theme\":8,\"PerformanceMode\":1,\"PinsSet\":true,\"Pins\":[\"a\",\"b\",\"c\",\"d\",\"e\"]}"));
            var apps=Enumerable.Range(0,26).Select(n=>new Entry{Id=((char)('a'+n)).ToString(),Name="App "+n}).ToArray();
            DockStorageChecks(apps);DockMixChecks(apps);
            Func<DockLayout> layout=()=>new DockLayout(p,apps);
            Func<Func<DockLayout,bool>,bool> change=op=>{var d=layout();return op(d)&&d.Apply(p,null);};
            Check(layout().Root().Count==5&&p.DockFolders.Count==0&&String.Concat(p.Pins)=="abcde","1.3.5 flat pins remain in their original order");
            Check(change(x=>x.Create(" 工作 ",apps[1]))&&p.DockFolders[0].Name=="工作","folder is local and anchored at first app");
            string f=p.DockFolders[0].Id;
            Check(change(x=>x.MoveInto(apps[0],f))&&String.Concat(p.Pins)=="bacde"&&layout().Root().Count==4,"moving an earlier pin into a folder preserves target anchor");
            Check(change(x=>x.MoveInto(apps[6],f))&&layout().Root()[0].Items.Length==3,"an unpinned application can join a folder directly");
            Check(!change(x=>x.MoveInto(apps[6],f))&&!change(x=>x.Create("工作",apps[4]))&&!change(x=>x.Create("",apps[4]))&&
                !change(x=>x.Rename(f,new string('长',25))),"duplicate members and invalid names are rejected");
            Check(change(x=>x.Rename(f,"办公"))&&p.DockFolders[0].Name=="办公","folder rename keeps its stable identity");
            Check(change(x=>x.Reorder(null,"g:"+f,"a:d",true))&&String.Concat(p.Pins)=="cdbage","moving a folder moves all children as a unit");
            Check(change(x=>x.Reorder(f,"a:g","a:b",false))&&String.Concat(p.Pins)=="cdgbae","drag within a folder updates flat order");
            p.Hidden.Add("b");
            Check(layout().Level(f).Count==2&&change(x=>x.Move(f,"a:g",1))&&p.Pins.Contains("b")&&layout().Owner("b").Id==f,"hidden members survive visible reordering");
            p.Hidden.Clear();
            Check(layout().Level(f).Count==3&&new DockLayout(p,apps.Where(a=>a.Id!="b")).Level(f).Count==2,
                "missing app is suppressed and can reappear in the same folder");
            Check(change(x=>x.MoveInto(apps[0],null))&&layout().Owner("a")==null&&layout().Root().Count==5,"remove from folder keeps the app pinned");
            Check(change(x=>x.Create("娱乐",apps[2])),"create independent second folder");
            string second=layout().Owner("c").Id;
            Check(change(x=>x.MoveInto(apps[1],second))&&layout().Owner("b").Name=="娱乐"&&layout().Owner("g").Name=="办公","transfer between folders leaves unrelated apps intact");
            string original=Json.Write(p);
            var trial=layout();
            Check(trial.Dissolve(second)&&!trial.Apply(p,x=>false)&&SameProfile(original,p),"unsaved folder edit leaves the running preferences unchanged");
            var copy=Files.Validate(p.Clone());
            Check(new DockState(p).Matches(copy)&&copy.Theme==8&&copy.PerformanceMode==1,"folders round-trip without changing performance or theme");
            var merged=PortableSettings.Merge(p,new Prefs{Theme=9},"");
            Check(merged.Theme==9&&new DockState(p).Matches(merged),
                "appearance transfer retains receiver folders and pins");
            Check(change(x=>x.Toggle(apps[6]))&&layout().ById(f)==null&&!p.Pins.Contains("g"),"last unpin removes only the empty folder");
            Check(change(x=>x.Dissolve(second))&&p.DockFolders.Count==0&&p.Pins.Count==5,"dissolve keeps every application pinned");
            p.DockFolders=new List<DockFolder>{null,new DockFolder{Id=f,Name="合法",Members=new List<string>{"a","a","x",null}},
                new DockFolder{Id=second,Name="独立",Members=new List<string>{"a","c"}},
                new DockFolder{Id=f,Name="重复",Members=new List<string>{"d"}},new DockFolder{Id="error",Name="坏记录",Members=new List<string>{"b"}}};
            Files.Validate(p);
            Check(p.DockFolders.Count==2&&p.DockFolders[0].Members.Single()=="a"&&p.DockFolders[1].Members.Single()=="c"&&
                p.Pins.Count==5&&!p.Pins.Contains("x"),"malformed folders cannot add paths, duplicate members or swallow pins");
            p=new Prefs{Pins=apps.Take(12).Select(x=>x.Id).ToList()};
            Check(!change(x=>x.Toggle(apps[12]))&&p.Pins.Count==12,"flat dock stops at twelve slots");
            Check(change(x=>x.Create("容量",apps[0])),"create folder without a spare root slot");
            f=p.DockFolders[0].Id;
            for(int i=12;i<23;i++)if(!change(x=>x.MoveInto(apps[i],f)))throw new InvalidOperationException("Cannot fill folder");
            Check(layout().Level(f).Count==12&&layout().Root().Count==12&&p.Pins.Count==23,"twelve apps in one folder use one dock slot");
            original=Json.Write(p);
            Check(!change(x=>x.Dissolve(f))&&!change(x=>x.MoveInto(apps[12],null))&&!change(x=>x.MoveInto(apps[23],f))&&Json.Write(p)==original,
                "over-capacity detach, dissolve and join fail without dropping data");
            Check(!change(x=>x.Reorder(f,"a:b","a:m",true))&&!change(x=>x.Reorder(null,"a:m","a:c",true)),
                "stale cross-level gestures cannot reorder unrelated pins");
            Check(!DockDrag.Changed(new Point(1,1),new Point(1,1))&&DockDrag.Changed(new Point(0,0),new Point(100,100))&&
                DockDrag.Destination(true,true,.4)==DockDrag.Drop.None&&DockDrag.Destination(false,true,.5)==DockDrag.Drop.Inside&&
                DockDrag.Destination(false,true,.1)==DockDrag.Drop.Before&&DockDrag.Destination(false,true,.9)==DockDrag.Drop.After&&
                DockDrag.Destination(false,false,Double.NaN)==DockDrag.Drop.None,"drag threshold, insertion edges, folder centre and cancellation");
        }

        static void DockSamples(Hub h){
            Populate(h);h.P.Quality=4;h.P.PerformanceMode=1;h.P.MotionLevel=2;
            var apps=h.Data.Entries;
            h.EditDock(x=>x.Create("影音娱乐",apps[2]));
            string id=h.P.DockFolders[0].Id;
            foreach(int i in new[]{4,18,22})h.EditDock(x=>x.MoveInto(apps[i],id));
            h.EditDock(x=>x.Create("日常办公",apps[3]));
            string office=h.P.DockFolders[1].Id;
            foreach(int i in new[]{5,9,15})h.EditDock(x=>x.MoveInto(apps[i],office));
            h.Pin(apps[13]);h.Pin(apps[10]);
        }
        static void GroupedDockChecks(){
            var previous=UI.Look;
            try{
                DockDataChecks();DockEditingChecks();
                using(var h=new Hub(true){P=new Prefs{Theme=8},Data=new Snapshot(),Ready=true,Hotkey="Ctrl + Alt + 空格"}){
                    DockSamples(h);UI.ApplyLook(h.P);
                    Check(!PortableSettings.Encode(h.P).Contains("DockFolders")&&!PortableSettings.Encode(h.P).Contains("影音娱乐")&&
                        !PortableSettings.Encode(h.P).Contains("sample-"),"portable appearance excludes local groups and app IDs");
                    var w=h.Window=new Library(h);
                    var root=(FrameworkElement)w.Content;w.Content=null;
                    Action arrange=delegate{
                        root.Measure(new Size(w.Width,w.Height));root.Arrange(new Rect(0,0,w.Width,w.Height));root.UpdateLayout();
                    };
                    w.SelectDockFolder(null);w.Navigate("启动栏");arrange();
                    var initial=Json.Write(h.P);
                    var original=h.DockSlots[0];
                    DockDrag.DragInTest(DockButton(root,"DockGrip0"),DockButton(root,"DockGrip1"),.9,true);
                    Check(Json.Write(h.P)==initial,"cancelling a visible drag restores opacity and keeps the order");
                    DockDrag.DragInTest(DockButton(root,"DockGrip0"),DockButton(root,"DockGrip1"),.9);arrange();
                    Check(h.DockSlots[1].Key==original.Key,"visible manager drag moves one slot across columns");
                    ClickIsland(DockButton(root,"DockLeft1"));arrange();
                    Check(h.DockSlots[0].Key==original.Key,"manager arrow reverses a drag");
                    DockDrag.DragInTest(DockButton(root,"DockGrip0"),DockButton(root,"DockGrip2"),.5);arrange();
                    Check(h.DockSlots.Count==7&&h.DockSlots[1].Items.Length==5,"drop in centre adds to folder");
                    ClickIsland(DockButton(root,"DockGrip1"));arrange();
                    Check(DockButton(root,"BackToPins").IsEnabled&&DockButton(root,"RenameFolder").IsEnabled,
                        "folder manager opens on the existing settings page");
                    DockDrag.DragInTest(DockButton(root,"DockGrip4"),DockButton(root,"DockGrip0"),.1);arrange();
                    Check(h.DockSlots[1].Items[0].Id==original.Items[0].Id,"reorder inside folder using actual card geometry");
                    ClickIsland(DockButton(root,"BackToPins"));arrange();
                    DockDrag.DragInTest(DockButton(root,"DockGrip1"),DockButton(root,"DockGrip2"),.95);arrange();
                    Check(h.DockSlots[2].Items[0].Id==original.Items[0].Id&&h.DockSlots.Count==7,"drag to edge repositions instead of nesting folders");
                    w.Navigate("首页");arrange();
                    DockDrag.DragInTest(DockButton(root,"HomePin2"),DockButton(root,"HomePin0"),.1);arrange();
                    Check(h.DockSlots[0].Items[0].Id==original.Items[0].Id&&h.P.PerformanceMode==1&&h.P.Quality==4,
                        "home shares the same order without changing visual quality");
                    w.SelectDockFolder(null);
                    foreach(int id in UI.ThemeOrder){
                        h.P.Theme=id;UI.ApplyLook(h.P);w.Navigate("启动栏");arrange();
                        var group=h.DockSlots[0];var menu=DockPopup.Build(h,group);
                        bool fits=w.Fits;
                        foreach(double dpi in new[]{1,1.25,1.5,1.75,2,2.25,2.5,3,3.5,4}){
                            VisualTreeHelper.SetRootDpi(menu,new DpiScale(dpi,dpi));
                            menu.Measure(new Size(420,450));menu.Arrange(new Rect(menu.DesiredSize));menu.UpdateLayout();
                            var last=DockButton(menu,"FolderApp4");
                            var rect=last.TransformToAncestor(menu).TransformBounds(new Rect(last.RenderSize));
                            fits&=rect.Right<=menu.ActualWidth+.5&&rect.Bottom<=menu.ActualHeight+.5&&rect.Width>=70;
                        }
                        Check(fits,"dock manager and folder popup fit across ten DPIs, theme "+id);
                    }
                    var max=new DockSlot(h.DockSlots[0].Folder,h.Data.Entries.Take(12).ToArray());
                    var body=DockPopup.Build(h,max);
                    foreach(double dpi in new[]{1,1.25,1.5,1.75,2,2.25,2.5,3,3.5,4}){
                        double width=1920/dpi,height=1080/dpi-48,available=height-78;
                        var host=DockPopup.Fit(body,width,height,available);
                        VisualTreeHelper.SetRootDpi(host,new DpiScale(dpi,dpi));
                        host.Measure(new Size(width,height));host.Arrange(new Rect(host.DesiredSize));host.UpdateLayout();
                        var last=DockButton(host,"FolderApp11");
                        var edge=last.TransformToAncestor(host).TransformBounds(new Rect(last.RenderSize));
                        Check(host.ActualWidth<=width+.5&&host.ActualHeight<=available-13.5&&
                            edge.Right<=host.ActualWidth+.5&&edge.Bottom<=host.ActualHeight+.5&&edge.Height*dpi>=48,
                            "a full folder keeps its last row on a 1080p desktop at "+dpi);
                        host.Child=null;
                    }
                    w.EndTest();h.Window=null;
                    var dock=new Shelf(h);var rail=dock.AttachForLayout(1);
                    foreach(double dpi in new[]{1,1.25,1.5,1.75,2,2.25,2.5,3,3.5,4}){
                        foreach(int size in new[]{0,1,2}){
                            h.P.Size=size;dock.CheckGroupedLayout(rail,dpi,1920/dpi);
                        }
                        Check(true,"group hover remains inside fitted glass, all three icon sizes at "+dpi);
                    }
                    dock.Close();
                }
            }finally{UI.ApplyLook(previous);}
        }
        static void DockFolderPreview(){
            var previous=UI.Look;render=true;Directory.CreateDirectory(target);
            try{
                using(var h=new Hub(true){P=new Prefs{Theme=8},Data=new Snapshot(),Ready=true,Hotkey="Ctrl + Alt + 空格"}){
                    DockSamples(h);UI.ApplyLook(h.P);
                    var w=h.Window=new Library(h);var root=(FrameworkElement)w.Content;w.Content=null;
                    var dock=new Shelf(h);var rail=dock.AttachForLayout(1);
                    foreach(int theme in new[]{8,9,2,3}){
                        h.P.Theme=theme;UI.ApplyLook(h.P);
                        w.SelectDockFolder(null);w.Navigate("启动栏");w.ExampleClock();
                        Save(Paint(root,w.Width,w.Height),"dock-groups-"+theme);
                        ClickIsland(DockButton(root,"NewDockFolder"));
                        Paint(root,w.Width,w.Height);
                        ClickIsland(DockButton(root,"DockChoice0"));
                        ClickIsland(DockButton(root,"DockChoice2"));
                        Save(Paint(root,w.Width,w.Height),"dock-picker-"+theme);
                        ClickIsland(DockButton(root,"CancelDockPicker"));
                        var group=h.DockSlots[2];
                        w.SelectDockFolder(group.Folder.Id);w.Navigate("启动栏");w.ExampleClock();
                        Save(Paint(root,w.Width,w.Height),"dock-children-"+theme);
                        var panel=DockPopup.Build(h,group);
                        panel.Measure(new Size(420,450));
                        Save(Snapshot(panel,(int)Math.Ceiling(panel.DesiredSize.Width),(int)Math.Ceiling(panel.DesiredSize.Height),2),"dock-popup-"+theme);
                        dock.RefreshShelf();
                        Save(Paint(rail,dock.Width,dock.Height),"dock-rail-"+theme);
                    }
                    dock.Close();w.EndTest();
                }
            }finally{UI.ApplyLook(previous);}
        }

        // Local manual pointer exercise with synthetic entries only. Do not start
        // synchronisation, hide the desktop, register shortcuts or launch apps.
        static void DockDemo(){
            if(Displays.SessionInactive()==true||Displays.Fullscreen())throw new InvalidOperationException("Unlocked desktop required");
            using(var h=new Hub(true){P=new Prefs{Theme=8},Data=new Snapshot(),Ready=true}){
                DockSamples(h);UI.ApplyLook(h.P);
                var w=h.Window=new Library(h);
                w.SelectDockFolder(null);w.Navigate("启动栏");
                var root=(FrameworkElement)w.Content;w.Content=null;
                var dock=h.Dock=new Shelf(h);dock.RefreshShelf();
                var panel=(FrameworkElement)dock.Content;dock.Content=null;
                var test=new Window{Title="星屿桌面 · 分组交互验证",ShowActivated=false,WindowStartupLocation=WindowStartupLocation.CenterScreen,
                    Width=1180,Height=930,Content=new Viewbox{Child=UI.Col(UI.Size(root,w.Width,w.Height),UI.Center(panel))},
                    Background=UI.B("#192A44")};
                try{
                    test.Show();
                    Until(()=>!test.IsVisible,180000);
                    Console.WriteLine("Final root count="+h.DockSlots.Count+" sample folder sizes="+String.Join(",",h.P.DockFolders.Select(f=>f.Members.Count)));
                }finally{DockPopup.Close();if(test.IsVisible)test.Close();dock.Close();w.EndTest();}
            }
        }
        static void DockFolderProbe(){
            if(Displays.SessionInactive()==true||Displays.Fullscreen())throw new InvalidOperationException("Unlocked desktop required");
            using(var h=new Hub(true){P=new Prefs{Theme=8},Data=new Snapshot(),Ready=true}){
                DockSamples(h);UI.ApplyLook(h.P);
                var dock=h.Dock=new Shelf(h);
                var foreground=GetForegroundWindow();
                try{
                    dock.RefreshShelf();dock.Left=40;dock.Top=320;dock.Show();Pump(300);
                    var surface=dock.PreviewMenuTarget();
                    var folder=DockButton(surface,"ShelfPin2");
                    ClickIsland(folder);Pump(250);
                    var popup=DockPopup.Active;
                    Check(popup!=null&&popup.IsOpen&&popup.Child.IsVisible&&Native((FrameworkElement)popup.Child)!=IntPtr.Zero,
                        "real shelf button opens a native folder popup");
                    var first=DockButton(popup.Child,"FolderApp0");
                    Check(first.ActualWidth>=70&&first.ActualHeight>=60&&foreground==GetForegroundWindow(),
                        "folder is non-activating with usable child targets");
                    ClickIsland(first);Pump(150);
                    Check(!popup.IsOpen&&DockPopup.Active==null,"choosing a demo app closes the flyout without launching a program");
                    ClickIsland(folder);Pump(180);
                    var before=h.DockSlots[2].Items[0].Id;
                    var body=DockPopup.Active.Child;
                    DockDrag.DragInTest(DockButton(body,"FolderApp0"),DockButton(body,"FolderApp3"),.85);Pump(300);
                    Check(DockPopup.Active!=null&&DockPopup.Active.IsOpen&&h.DockSlots[2].Items[3].Id==before&&
                        foreground==GetForegroundWindow(),"native folder drag keeps popup open and reorders without activating");
                    var moved=DockButton(DockPopup.Active.Child,"FolderApp3");
                    moved.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){
                        RoutedEvent=UIElement.PreviewMouseRightButtonUpEvent,Source=moved});
                    Pump(220);
                    var context=UI.MenuInTest;
                    Check(DockPopup.Active==null&&context!=null&&context.IsOpen&&context.Items.OfType<MenuItem>()
                        .Any(m=>(m.Header as TextBlock)!=null&&((TextBlock)m.Header).Text=="移出文件夹"),
                        "right-click in the popup opens application actions at the surviving anchor");
                    UI.CloseActiveMenu();Pump(120);
                    Check(!UI.MenuWatchActive,"closing a folder quick action releases the menu listener");
                    var original=h.DockSlots[0].Key;
                    DockDrag.DragInTest(DockButton(surface,"ShelfPin0"),DockButton(surface,"ShelfPin1"),.90);Pump(180);
                    Check(h.DockSlots[1].Key==original&&h.DockSlots.Count==8,"native shelf drop changes the correct slot");
                    DockDrag.DragInTest(DockButton(surface,"ShelfPin1"),DockButton(surface,"ShelfPin2"),.5);Pump(180);
                    Check(h.DockSlots[1].Grouped&&h.DockSlots[1].Items.Length==5,"native shelf drop into folder does not launch");
                    ClickIsland(DockButton(surface,"ShelfPin1"));Pump(200);
                    Check(DockPopup.Active!=null&&DockPopup.Active.IsOpen,"fresh folder target remains usable after layout rebuild");
                    CrossWindowChecks(h,surface,foreground);
                    dock.Hide();Pump(150);
                    Check(DockPopup.Active==null&&GetForegroundWindow()==foreground,"hiding shelf dismisses the folder and preserves foreground");
                }finally{UI.CloseActiveMenu();DockPopup.Close();dock.Close();}
            }
        }
    }
    sealed partial class Shelf {
        internal void CheckGroupedLayout(Grid root,double dpi,double available){
            RefreshShelf();FitToWidth(available);
            VisualTreeHelper.SetRootDpi(root,new DpiScale(dpi,dpi));
            root.Measure(new Size(Width,Height));root.Arrange(new Rect(0,0,Width,Height));root.UpdateLayout();
            var glass=BoundsIn(surface,root);
            foreach(int index in Enumerable.Range(0,cells.Count)){
                var cell=cells[index];var rest=BoundsIn(cell.Glyph,root);
                PointAt((index+.5)*pinRow.ActualWidth/cells.Count,true);
                var hover=BoundsIn(cell.Glyph,root);
                if(!glass.Contains(hover)||hover.Width<rest.Width*1.05||hover.Top>=rest.Top)
                    throw new InvalidOperationException("Folder hover outside glass at "+dpi+" size "+hub.P.Size+" index "+index);
                PointAt(-1,true);
            }
        }
    }
}
