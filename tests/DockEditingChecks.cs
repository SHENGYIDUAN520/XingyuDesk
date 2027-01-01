using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Xingyu {
    sealed partial class DockDrag {
        internal static void AimInTest(Button source,Button destination,double fraction){
            var drag=(DockDrag)source.Tag;
            var from=drag.tiles.Single(t=>t.Grip==source);
            var to=drag.tiles.Single(t=>t.Grip==destination);
            drag.pressed=from;
            var screen=to.Frame.PointToScreen(new Point(to.Frame.ActualWidth*fraction,to.Frame.ActualHeight*.5));
            drag.Move(el=>((FrameworkElement)el).PointFromScreen(screen));
        }
        internal Drop TestAction{get{return action;}}
        internal void CommitInTest(){Finish();}
        internal static void MoveInTest(Button source,Button destination,double fraction,bool hold=false,bool abort=false){
            var drag=(DockDrag)source.Tag;
            var from=drag.tiles.Single(t=>t.Grip==source);
            var to=drag.tiles.Concat(drag.outer==null?Enumerable.Empty<Tile>():drag.outer.tiles).Single(t=>t.Frame==destination||t.Grip==destination);
            if(to.Frame.ActualWidth<=0)throw new InvalidOperationException("Target is not arranged");
            drag.pressed=from;
            Point p=new Point(to.Frame.ActualWidth*fraction,to.Frame.ActualHeight*.5);
            if(PresentationSource.FromVisual(to.Frame)==null)drag.Move(el=>to.Frame.TranslatePoint(p,(UIElement)el));
            else{
                var screen=to.Frame.PointToScreen(p);
                drag.Move(el=>((FrameworkElement)el).PointFromScreen(screen));
            }
            if(hold){
                if(drag.dwell==null||!drag.dwell.IsEnabled)throw new InvalidOperationException("Expected a pending merge");
                drag.Arm(null,EventArgs.Empty);
            }
            if(abort)drag.Cancel();else drag.Finish();
        }
        internal static bool KeyInTest(Button b,Key key){
            var drag=(DockDrag)b.Tag;
            return drag.Shortcut(drag.tiles.First(t=>t.Grip==b),key,ModifierKeys.Control);
        }
    }
    partial class Preview {
        static void CrossWindowChecks(Hub h,DependencyObject shelf,IntPtr foreground){
            var before=new DockState(h.P);
            Func<int,Button> pin=i=>DockButton(shelf,"ShelfPin"+i);
            Func<Button> child=()=>DockButton(DockPopup.Active.Child,"FolderApp0");
            var app=h.DockSlots[1].Items[0];
            Check(Native(child())!=Native(pin(2)),"popup and shelf targets have independent native handles");
            Check(DockButton(DockPopup.Active.Child,"AddFolderApps").IsEnabled,"folder header offers direct multi-select when there is room");
            DockDrag.MoveInTest(child(),pin(2),.5);Pump(160);
            Check(h.DockSlots[2].Items.Last().Id==app.Id&&h.DockSlots.Count==7&&DockPopup.Active==null,
                "screen coordinates move a popup child to a second folder");
            h.RestoreDock(false);Pump(120);
            ClickIsland(pin(1));Pump(140);
            DockDrag.MoveInTest(child(),pin(0),.09);Pump(120);
            Check(h.DockSlots[0].Items[0].Id==app.Id&&h.DockSlots.Count==8&&DockPopup.Active==null,
                "dragging to the outside left edge detaches the correct child");
            h.RestoreDock(false);Pump(120);
            Check(before.Matches(h.P),"popup transfers undo cleanly");
            Check(GetForegroundWindow()==foreground,"popup transfers preserve foreground");
            DockDrag.AimInTest(pin(0),pin(3),.50);
            var drag=h.DockGesture;
            Check(drag!=null&&drag.TestAction==DockDrag.Drop.After,"initial drag over an app only previews insertion");
            Pump(560);
            Check(drag.TestAction==DockDrag.Drop.Group,"420 ms timer turns the insert preview into a group preview");
            DockDrag.AimInTest(pin(0),pin(3),.12);
            Check(drag.TestAction==DockDrag.Drop.Before,"leaving the centre disarms grouping");
            drag.Cancel();Pump(60);
            Check(h.DockGesture==null&&before.Matches(h.P),"cancelled timer cannot edit after capture release");
            DockDrag.AimInTest(pin(0),pin(3),.5);
            h.Reload();Pump(510);
            Check(h.DockGesture==null&&before.Matches(h.P),"refresh during hover cancels the detached controls and timer");
            DockDrag.AimInTest(pin(0),pin(3),.5);Pump(530);h.DockGesture.CommitInTest();Pump(170);
            Check(h.P.DockFolders.Count==3&&h.DockSlots.Count==6&&GetForegroundWindow()==foreground,
                "deliberate timer-based group commit has a single effect");
            h.RestoreDock(false);Pump(130);
            var menu=h.AppMenu(h.DockSlots[0].Items[0]);menu.MaxHeight=164;
            UI.Open(menu,pin(0),true);Pump(180);
            var scroll=menu.Template.FindName("MenuScroll",menu) as ScrollViewer;
            Check(scroll!=null&&scroll.ScrollableHeight>40&&menu.ActualHeight<=165,"short work area activates the scrollable quick menu");
            scroll.ScrollToEnd();Pump(120);
            Check(scroll.VerticalOffset>0&&Math.Abs(scroll.ScrollableHeight-scroll.VerticalOffset)<1,
                "last quick action remains reachable on high-DPI screens");
            UI.CloseActiveMenu();Pump(150);ClickIsland(pin(1));Pump(150);
            Check(before.Matches(h.P)&&DockPopup.Active!=null&&DockPopup.Active.IsOpen,"popup opens after undo restores the folder");
        }
        // Framework reflection may enumerate fields in a different order
        // after collecting its member cache. Compare every key and value,
        // retaining array order (in particular pins and folder membership).
        static bool SameProfile(string before,Prefs p){
            var after=Json.Write(p);
            if(before==after)return true;
            return SameJson(Json.Read<object>(before),Json.Read<object>(after));
        }
        // Framework reflection can enumerate fields in a different order after GC,
        // including inside a list. Array order and every key/value still matter.
        static bool SameJson(object left,object right){
            var a=left as Dictionary<string,object>;var b=right as Dictionary<string,object>;
            if(a!=null||b!=null)return a!=null&&b!=null&&a.Count==b.Count&&
                a.All(k=>b.ContainsKey(k.Key)&&SameJson(k.Value,b[k.Key]));
            var x=left as System.Collections.IList;var y=right as System.Collections.IList;
            if(x!=null||y!=null)return x!=null&&y!=null&&x.Count==y.Count&&
                Enumerable.Range(0,x.Count).All(i=>SameJson(x[i],y[i]));
            return Object.Equals(left,right);
        }
        static void DockEditingChecks(){
            var previous=UI.Look;
            try{BatchChecks();HistoryChecks();EditorChecks();EditorScaleChecks();}
            finally{UI.ApplyLook(previous);}
        }
        static Entry[] EditApps(){
            return Enumerable.Range(0,26).Select(n=>new Entry{Id=((char)('a'+n)).ToString(),Name="App "+(25-n),Category="办公"}).ToArray();
        }
        static void BatchChecks(){
            var apps=EditApps();
            var p=new Prefs{PinsSet=true,Pins=apps.Take(8).Select(app=>app.Id).ToList()};
            Func<DockLayout> layout=()=>new DockLayout(p,apps);
            Func<Func<DockLayout,bool>,bool> change=op=>{var x=layout();return op(x)&&x.Apply(p,null);};
            Check(change(x=>x.AddSelection(new[]{"i","d","a"},apps,null," 办公 "))&&String.Concat(p.Pins)=="bcidaefgh"&&
                p.DockFolders.Single().Name=="办公","multi-select anchors the new group at the first selected standalone pin");
            string a=p.DockFolders.Single().Id;
            Check(change(x=>x.AddSelection(new[]{"f","g","j"},apps,null,"工具"))&&layout().Root().Count==6,
                "a second selection includes pinned and new apps");
            string b=p.DockFolders[1].Id;
            Check(change(x=>x.AddSelection(new[]{"g","b","k"},apps,a,null))&&
                String.Concat(layout().ById(a).Members)=="idagbk"&&String.Concat(layout().ById(b).Members)=="fj",
                "selection can span multiple folders and the catalogue without duplicate pins");
            string same=Json.Write(p);
            Check(!change(x=>x.AddSelection(new[]{"i","l"},apps,a,null))&&
                !change(x=>x.AddSelection(new[]{"l","l"},apps,a,null))&&
                !change(x=>x.AddSelection(new[]{"l","gone"},apps,a,null))&&
                !change(x=>x.AddSelection(new[]{"l"} ,apps,"gone",null))&&
                !change(x=>x.AddSelection(new[]{"l"},apps,null," 工具 "))&&Json.Write(p)==same,
                "repeated, missing and stale selections are all-or-nothing");
            Check(change(x=>x.TakeOut(a,"a:i","a:c",false))&&layout().Root()[0].Key=="a:i"&&layout().Owner("i")==null,
                "pulling the first member onto a standalone pin uses its left edge");
            Check(change(x=>x.TakeOut(b,"a:f","g:"+a,true))&&layout().Root().FindIndex(s=>s.Key=="a:f")==layout().Root().FindIndex(s=>s.Key=="g:"+a)+1,
                "pulling a child out onto a different folder edge inserts beside it");
            Check(change(x=>x.TakeOut(b,"a:j","g:"+b,false))&&layout().ById(b)==null&&p.Pins.Contains("j"),
                "last member can replace its former folder without losing the anchor");
            Check(change(x=>x.AddSelection(new[]{"f","h","l"},apps,null,"临时")),"build a group with offline members");
            string c=layout().Owner("f").Id;
            p.Hidden.Add("h");
            var missing=new DockLayout(p,apps.Where(x=>x.Id!="l"));
            Check(missing.Merge(c,a)&&missing.Apply(p,null)&&String.Concat(layout().ById(a).Members)=="dagbkfhl"&&p.DockFolders.Count==1,
                "merge retains hidden and offline members at the end in source order");
            p.Recent["k"]=501;p.Recent["f"]=990;
            Check(change(x=>x.SortFolder(a,p,true))&&String.Concat(layout().ById(a).Members)=="fkdagbhl",
                "recent sort is stable and keeps the hidden member's slot");
            Check(change(x=>x.SortFolder(a,p,false))&&layout().ById(a).Members[6]=="h"&&
                layout().Level(a).Select(s=>s.Title(p)).SequenceEqual(layout().Level(a).Select(s=>s.Title(p)).OrderBy(t=>t)),
                "name sort respects hidden slots");
            p.Hidden.Clear();
            Check(change(x=>x.AddSelection(new[]{"m","n","o","p","q"},apps,null,"图像")),"build a second group for capacity checks");
            same=Json.Write(p);
            Check(!change(x=>x.Merge(x.Owner("m").Id,a))&&!change(x=>x.Merge(a,a))&&!change(x=>x.Merge(a,"gone"))&&
                !change(x=>x.AddSelection(new[]{"r","s","t","u","v"},apps,a,null))&&same==Json.Write(p),
                "overflow and missing merges cannot remove a source folder");
            var plan=layout();
            Check(plan.AddSelection(new[]{"r","s"},apps,a,null)&&!plan.Apply(p,x=>false)&&same==Json.Write(p),
                "failed batch persistence retains every original field");
        }
        static void HistoryChecks(){
            var apps=EditApps();
            var p=new Prefs{PinsSet=true,Pins=new List<string>{"a","b","c","d"},AudioSensitivity=115};
            using(var h=new Hub(true){P=p,Data=new Snapshot{Entries=apps.ToList()}}){
                var initial=new DockState(p);
                Check(!h.CanRestoreDock(false)&&!h.CanRestoreDock(true)&&!h.RestoreDock(false),
                    "a new session never imports personal undo history");
                Check(h.EditDock(x=>x.AddSelection(new[]{"a","b","e"},apps,null,"试验"))&&h.CanRestoreDock(false),
                    "a batch of three apps creates one undo point");
                var grouped=new DockState(p);
                p.Theme=9;p.PerformanceMode=1;p.AudioTrueSpectrum=true;p.Recent["a"]=125;p.Stars.Add("b");p.Hidden.Add("e");
                Check(h.RestoreDock(false)&&initial.Matches(p)&&p.Theme==9&&p.PerformanceMode==1&&p.AudioTrueSpectrum&&
                    p.Stars.Single()=="b"&&p.Recent["a"]==125&&p.Hidden.Single()=="e"&&!h.CanRestoreDock(false),
                    "undo restores just the dock and leaves intervening settings, favourites and launches intact");
                Check(h.RestoreDock(true)&&grouped.Matches(p)&&h.DockSlots[0].Items.Length==2&&p.Pins.Count==5,
                    "redo restores original folder identity, order and hidden pins");
                Check(h.RestoreDock(false)&&!h.EditDock(x=>x.Move(null,"a:a",-1))&&h.CanRestoreDock(true),
                    "a no-op does not replace redo history");
                Check(h.EditDock(x=>x.Move(null,"a:a",1))&&!h.CanRestoreDock(true)&&h.CanRestoreDock(false),
                    "editing after undo starts a new history branch");
                p.Pins.Reverse();
                var other=new DockState(p);
                Check(!h.RestoreDock(false)&&!h.CanRestoreDock(true)&&other.Matches(p),"out-of-band layout changes invalidate stale history");
                for(int i=0;i<27;i++)if(!h.EditDock(x=>x.Move(null,"a:d",i%2==0?1:-1)))throw new Exception("history seed");
                int steps=0;while(h.RestoreDock(false))steps++;
                int redo=0;while(h.RestoreDock(true))redo++;
                Check(steps==20&&redo==20,"history is bounded to the most recent 20 successful edits");
            }
            var history=new DockHistory();
            var baseline=new DockState(p);
            p.Pins.Reverse();history.Record(baseline,p);
            var latest=new DockState(p);string error;
            Check(!history.Restore(p,apps,false,c=>false,out error)&&error!=""&&latest.Matches(p)&&
                history.Can(p,false)&&history.Restore(p,apps,false,null,out error)&&baseline.Matches(p),
                "failed undo can be retried without changing memory or consuming a step");
            Check(!history.Restore(p,apps,true,c=>false,out error)&&history.Can(p,true)&&baseline.Matches(p),
                "failed redo also keeps its place");
            var many=new Prefs{PinsSet=true,Pins=apps.Take(13).Select(v=>v.Id).ToList(),Hidden=new List<string>{"m"}};
            var before=new DockState(many);
            var model=new DockLayout(many,apps);
            model.AddSelection(new[]{"a","b"},apps,null,"收纳");model.Apply(many,null);
            var limit=new DockHistory();limit.Record(before,many);
            many.Hidden.Clear();
            Check(!limit.Restore(many,apps,false,null,out error)&&error!=""&&many.DockFolders.Count==1&&many.Pins.Count==13,
                "undo refuses overflow when a previously hidden pin has returned");
            string data=Files.Data;
            try{
                Files.Data=Path.Combine(target,"edits-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Files.Data);
                File.WriteAllText(Files.Config,"{\"Schema\":3,\"PinsSet\":true,\"Theme\":9,\"Pins\":[\"a\",\"b\",\"c\"],\"Keep\":{\"token\":717}}");
                var old=Files.Settings();var original=new DockState(old);
                var edit=new DockLayout(old,apps);
                var journal=new DockHistory();
                bool saved=edit.AddSelection(new[]{"b","a","z"},apps,null,"保存测试")&&edit.Apply(old,Files.Save);
                journal.Record(original,old);
                string raw=File.ReadAllText(Files.Config);
                var fresh=Files.Settings();
                Check(saved&&new DockState(old).Matches(fresh)&&fresh.DockFolders.Count==1&&raw.Contains("\"token\":717"),
                    "1.3.6-compatible disk profile retains unknown fields after a batch and restart");
                fresh.AudioSensitivity=144;
                Check(journal.Restore(fresh,apps,false,Files.Save,out error)&&original.Matches(Files.Settings())&&
                    Files.Settings().AudioSensitivity==144&&File.ReadAllText(Files.Config).Contains("\"token\":717"),
                    "persisted undo preserves a later non-layout preference and unrecognised fields");
                string conflict=File.ReadAllText(Files.Config).Replace("717","848");
                File.WriteAllText(Files.Config,conflict);
                Check(!journal.Restore(fresh,apps,true,Files.Save,out error)&&original.Matches(fresh)&&
                    File.ReadAllText(Files.Config)==conflict&&journal.Can(fresh,true),
                    "concurrent save blocks redo on disk and keeps the live dock");
            }finally{Files.Data=data;Files.Settings();}
        }
        static MenuItem DockCommand(ItemsControl root,string label){
            return root.Items.OfType<MenuItem>().Single(m=>((TextBlock)m.Header).Text.StartsWith(label,StringComparison.Ordinal));
        }
        static void PickCommand(MenuItem choice){
            if(!choice.IsEnabled)throw new InvalidOperationException("Expected an enabled dock command");
            choice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        static void EditorScaleChecks(){
            using(var h=new Hub(true){P=new Prefs{Theme=8},Data=new Snapshot(),Ready=true}){
                Populate(h);
                var ids=h.Data.Entries.Select(a=>a.Id).ToArray();
                h.EditDock(x=>x.AddSelection(ids.Take(12).ToList(),h.Visible,null,new string('组',24)));
                h.EditDock(x=>x.AddSelection(ids.Skip(12).Take(11).ToList(),h.Visible,null,null));
                var folder=h.P.DockFolders.Single();
                Check(h.DockSlots.Count==12&&h.DockSlots[0].Items.Length==12&&h.P.Pins.Count==23,"full folder and full dock arranged together");
                var menu=h.FolderMenu(folder);
                Check(!DockCommand(menu,"添加应用").IsEnabled&&!DockCommand(menu,"无法解散").IsEnabled&&
                    !DockCommand(h.AppMenu(h.Data.Entries[1]),"移出文件夹").IsEnabled&&
                    !DockCommand(h.AppMenu(h.Data.Entries.Last()),"固定到启动栏").IsEnabled,
                    "capacity-sensitive quick actions explain a full dock or folder");
                var panel=DockPopup.Build(h,h.DockSlots[0]);
                Check(!DockButton(panel,"AddFolderApps").IsEnabled,"full folder popup disables addition");
                var w=h.Window=new Library(h);var root=(FrameworkElement)w.Content;w.Content=null;
                Action arrange=delegate{
                    root.Measure(new Size(w.Width,w.Height));root.Arrange(new Rect(0,0,w.Width,w.Height));root.UpdateLayout();
                };
                int themeIndex=0;
                foreach(int theme in UI.ThemeOrder){
                    double scale=new[]{1,1.25,1.5,1.75,2,2.25,2.5,3,3.5,4}[themeIndex++];
                    h.P.Theme=theme;UI.ApplyLook(h.P);
                    VisualTreeHelper.SetRootDpi(root,new DpiScale(scale,scale));
                    w.SelectDockFolder(null);w.Navigate("启动栏");arrange();
                    var group=DockButton(root,"DockGrip0");
                    var card=(Border)((Grid)LogicalTreeHelper.GetParent(group)).Parent;
                    double contrast=PaletteContrast.Ratio(((SolidColorBrush)card.Background).Color,UI.B(UI.Ink).Color);
                    Check(w.Fits&&contrast>=4.5&&DockButton(root,"UndoDock").IsEnabled&&!DockButton(root,"AddDockPin").IsEnabled,
                        "full root, folder label contrast and capacity in theme "+theme+" at "+scale+" ratio "+contrast.ToString("F2"));
                    ClickIsland(group);arrange();
                    var last=DockButton(root,"DockGrip11");
                    var destination=DockButton(root,"DockTarget11");
                    var edge=destination.TransformToAncestor(root).TransformBounds(new Rect(destination.RenderSize));
                    Check(w.Fits&&edge.Right<=root.ActualWidth&&last.ActualWidth>100&&last.ActualHeight>=36&&
                        !DockButton(root,"AddDockPin").IsEnabled,"12th transfer target and 12th row fit in theme "+theme+" at "+scale);
                    var old=new DockState(h.P);
                    DockDrag.MoveInTest(last,destination,.5);
                    Check(old.Matches(h.P)&&h.DockGesture==null,"full transfer refuses overflow at "+scale);
                    w.SelectDockFolder(null);w.Navigate("启动栏");arrange();
                    ClickIsland(DockButton(root,"NewDockFolder"));arrange();
                    var picker=(FrameworkElement)LogicalTreeHelper.FindLogicalNode(root,"DockPicker");
                    var area=picker.TransformToAncestor(root).TransformBounds(new Rect(picker.RenderSize));
                    Check(area.Left>=0&&area.Top>=0&&area.Right<=root.ActualWidth&&area.Bottom<=root.ActualHeight&&
                        DockButton(root,"DockChoice0").ActualHeight>42,"multi-selector fits in theme "+theme+" at "+scale);
                    ClickIsland(DockButton(root,"CancelDockPicker"));arrange();
                }
                w.EndTest();
            }
        }
        static void EditorChecks(){
            using(var h=new Hub(true){P=new Prefs{Theme=8},Data=new Snapshot(),Ready=true}){
                DockSamples(h);UI.ApplyLook(h.P);
                var w=h.Window=new Library(h);var root=(FrameworkElement)w.Content;w.Content=null;
                Action arrange=delegate{
                    root.Measure(new Size(w.Width,w.Height));root.Arrange(new Rect(0,0,w.Width,w.Height));root.UpdateLayout();
                };
                Func<string,Button> button=name=>DockButton(root,name);
                Func<string,DependencyObject> find=name=>LogicalTreeHelper.FindLogicalNode(root,name);
                Action<string> click=name=>{ClickIsland(button(name));arrange();};
                Action<string> search=value=>{((TextBox)find("DockPickerSearch")).Text=value;arrange();};
                var initial=new DockState(h.P);
                w.SelectDockFolder(null);w.Navigate("启动栏");arrange();
                DockDrag.MoveInTest(button("DockGrip0"),button("DockGrip1"),.5,true,true);arrange();
                Check(initial.Matches(h.P)&&h.DockGesture==null&&button("DockGrip0").IsEnabled,
                    "cancel after arming a new group restores the controls without a write");
                DockDrag.MoveInTest(button("DockGrip0"),button("DockGrip1"),.5);arrange();
                Check(h.DockSlots[1].Key=="a:sample-0"&&h.P.DockFolders.Count==2,"passing quickly over an icon still reorders");
                click("UndoDock");
                Check(initial.Matches(h.P)&&button("RedoDock").IsEnabled,"undo button restores the exact flat order");
                DockDrag.MoveInTest(button("DockGrip0"),button("DockGrip1"),.5,true);arrange();
                Check(h.DockSlots[0].Grouped&&h.DockSlots.Count==7&&h.DockSlots[0].Folder.Members.SequenceEqual(new[]{"sample-1","sample-0"})&&
                    !button("RedoDock").IsEnabled,"a deliberate hold groups two apps at the target");
                click("UndoDock");click("RedoDock");click("UndoDock");
                DockDrag.MoveInTest(button("DockGrip2"),button("DockGrip3"),.5,true);arrange();
                Check(h.P.DockFolders.Count==1&&h.P.DockFolders.Single().Name=="日常办公"&&h.P.DockFolders[0].Members.Count==8,
                    "centre dwell merges folders into the named destination");
                click("UndoDock");click("DockGrip2");
                DockDrag.MoveInTest(button("DockGrip0"),button("DockTarget3"),.5);arrange();
                Check(h.DockSlots[3].Items.Last().Id=="sample-2"&&h.DockSlots[2].Items.Length==3,
                    "transfer strip moves between folders without changing dock length");
                click("UndoDock");
                DockDrag.MoveInTest(button("DockGrip0"),button("DockTarget1"),.12);arrange();
                Check(h.DockSlots[1].Key=="a:sample-2"&&h.DockSlots.Count==9,
                    "transfer strip inserts a detached app precisely at the left edge");
                click("UndoDock");click("BackToPins");
                DockDrag.KeyInTest(button("DockGrip0"),Key.End);arrange();
                Check(h.DockSlots.Last().Key=="a:sample-0","Ctrl+End moves an item to the final position");
                DockDrag.KeyInTest(button("DockGrip7"),Key.Home);arrange();
                DockDrag.KeyInTest(button("DockGrip0"),Key.Right);arrange();
                DockDrag.KeyInTest(button("DockGrip1"),Key.Left);arrange();
                Check(initial.Matches(h.P),"Ctrl+Home and Ctrl+arrows work in both directions");
                DockDrag.MoveInTest(button("DockGrip4"),button("DockGrip1"),-.007);arrange();
                Check(h.DockSlots[1].Key=="a:sample-6","dragging into the card gutter inserts at its nearest edge");
                click("UndoDock");click("DockGrip2");click("RenameFolder");
                var nameBox=(TextBox)find("PromptInput");nameBox.Text="日常办公";click("PromptSave");
                Check(nameBox.MaxLength==24&&find("PromptInput")==nameBox&&initial.Matches(h.P),
                    "rename keeps the text box open on an existing folder name");
                nameBox.Text="修改名称";click("PromptSave");
                Check(h.P.DockFolders[0].Name=="修改名称"&&find("PromptInput")==null,"successful rename closes the editor");
                click("UndoDock");click("BackToPins");
                click("NewDockFolder");
                Check(!button("CommitDockPicker").IsEnabled&&find("DockChoice0")!=null,"new picker opens empty with no premature save");
                search("hallq");click("DockChoice0");search("星图工坊");click("DockChoice0");
                click("DockScope4");
                Check(find("DockChoice1")!=null&&find("DockChoice2")==null&&((TextBlock)find("DockSelectedCount")).Text.Contains("2 / 12"),
                    "initials and Chinese search share the selection across filters");
                ((TextBox)find("DockFolderName")).Text="日常办公";click("CommitDockPicker");
                Check(initial.Matches(h.P)&&((TextBlock)find("DockPickerHint")).Text.Contains("同名"),
                    "duplicate name keeps the draft open without changing the layout");
                ((TextBox)find("DockFolderName")).Text="新的组合";click("CommitDockPicker");
                Check(find("DockPicker")==null&&h.DockSlots[1].Folder.Members.SequenceEqual(new[]{"sample-1","sample-6"}),
                    "picker commits the exact click sequence as a single operation");
                click("UndoDock");Check(initial.Matches(h.P),"undoing a multi-select restores all affected slots");
                click("AddDockPin");click("DockChoice0");click("DockChoice1");click("ClearDockChoice");
                Check(!button("CommitDockPicker").IsEnabled&&initial.Matches(h.P),"clearing a multi-select makes no profile change");
                click("DockChoice0");click("DockChoice1");click("CommitDockPicker");
                Check(h.DockSlots.Count==10&&h.P.Pins.Count==16,"add multiple standalone pins in one commit");
                click("UndoDock");click("DockGrip2");click("AddDockPin");click("DockScope3");click("DockChoice0");
                Check(((TextBlock)find("DockSelectedCount")).Text.Contains("移入 1 项"),"moving a member from another group is made explicit");
                click("CommitDockPicker");
                Check(h.DockSlots[2].Items.Length==5&&h.DockSlots[3].Items.Length==3,"folder picker transfers without duplicating an entry");
                click("UndoDock");click("BackToPins");
                click("NewDockFolder");click("DockChoice0");
                var removed=h.Data.Entries[0];h.Data.Entries.RemoveAt(0);click("CommitDockPicker");
                Check(initial.Matches(h.P)&&((TextBlock)find("DockPickerHint")).Text.Contains("离线"),
                    "an app removed during selection cannot be resurrected by the picker");
                h.Data.Entries.Insert(0,removed);click("CancelDockPicker");
                var menu=h.FolderMenu(h.P.DockFolders[0]);
                PickCommand(DockCommand(DockCommand(menu,"合并到"),"日常办公"));arrange();
                Check(h.P.DockFolders.Count==1&&h.P.DockFolders[0].Members.Count==8,"folder quick menu merges in one transaction");
                PickCommand(DockCommand(h.DockHistoryMenu(),"撤销"));arrange();
                var office=h.P.DockFolders.Single(f=>f.Name=="日常办公");
                h.P.Recent[office.Members.Last()]=DateTime.MaxValue.Ticks;
                var first=office.Members.Last();
                PickCommand(DockCommand(h.SortDockMenu(office),"按最近"));arrange();
                Check(h.DockPlan().ById(office.Id).Members.First()==first,"quick sort uses real usage order");
                click("UndoDock");Check(initial.Matches(h.P)&&h.P.Recent[first]==DateTime.MaxValue.Ticks,"quick menu undo does not change tracking data");
                w.EndTest();
            }
        }
    }
}
