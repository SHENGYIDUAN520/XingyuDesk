using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Xingyu {
    partial class Preview {
        static void TodoChecks(){
            string path=Path.Combine(Files.Data,"todo-checks","todos.json");
            var store=new TodoStore(path);
            var day=new DateTime(2028,2,29,15,29,33);
            Check(!store.Loaded&&!File.Exists(path)&&store.Items.Count==0&&!File.Exists(path),
                "initializing a board or viewing an empty list does not create a todo file");
            Check(store.Save(null,"  ",null,false)!=""&&store.Save(null,"a\nb",null,false)!=""&&
                store.Save(null,new string('字',121),null,false)!=""&&store.Save(null,"\ud800",day,false)!=""&&
                store.Save(null,"x",new DateTime(2200,1,1),false)!=""&&store.Items.Count==0&&!File.Exists(path),
                "invalid text, broken surrogate pairs and out-of-range days do not mutate storage");
            Check(store.Save(null,"  带书去公园 📚  ",day,false)==""&&store.Save(null,"无日期",null,false)=="",
                "two independent tasks can be added");
            var original=store.Items.Last();
            Check(original.Due==day.Date&&original.Text=="带书去公园 📚"&&File.Exists(path+".bak")&&
                new TodoStore(path).Items.Select(x=>x.Id).SequenceEqual(store.Items.Select(x=>x.Id))&&
                !File.ReadAllText(Files.Config).Contains("公园")&&!PortableSettings.Encode(new Prefs()).Contains("公园"),
                "Unicode, date-only precision and stable IDs round-trip outside the user settings");
            Check(store.Save(original,"已编辑",day,true)==""&&store.Items.Last().Id==original.Id&&
                store.Remove(original)!=""&&store.Save(original,"旧对话框",null,false)!=""&&store.Items.Last().Done,
                "edits keep identity and stale dialogs cannot overwrite another change");
            var second=new TodoStore(path);
            var entry=second.Items.First();
            Check(second.Remove(entry)==""&&new TodoStore(path).Items.Single().Done,"a deletion survives a clean restart");
            var external=File.ReadAllText(path);
            Check(store.Save(null,"同时新增",null,false)!=""&&store.Items.Count==2&&File.ReadAllText(path)==external,
                "a second writer cannot clobber a newer file");
            store.Reload();
            Check(store.Items.Count==1&&store.Problem==""&&store.Save(store.Items.First(),"已恢复",null,false)==""&&
                !new TodoStore(path).Items.Single().Done,"reload resolves an external write and clearing the due day persists");
            File.WriteAllText(path,"{\"Version\":22,\"Items\":[]}");
            store.Reload();
            Check(!store.CanRecover&&store.Problem!=""&&store.Remove(store.Items.First())!=""&&
                File.ReadAllText(path).Contains("22"),"newer todo formats are protected even with a valid backup");
            File.WriteAllText(path,"broken!");
            var broken=new TodoStore(path);broken.Reload();
            Check(broken.Problem!=""&&broken.CanRecover&&broken.Save(null,"x",null,false)!=""&&File.ReadAllText(path)=="broken!",
                "corruption blocks changes until a deliberate backup recovery");
            Check(broken.Recover()==""&&new TodoStore(path).Items.Single().Done&&
                File.ReadAllText(Directory.GetFiles(Path.GetDirectoryName(path),"todos.json.recovery-*").Single())=="broken!",
                "explicit recovery preserves the damaged source and restores the last known good state");
            var id=Guid.NewGuid().ToString("N");
            var part="{\"Id\":\""+id+"\",\"Text\":\"abc\",\"Due\":\"2024-02-29\",\"Done\":false}";
            foreach(string bad in new[]{part+","+part,part.Replace("2024","2025"),part.Replace("false","\"no\""),part.Replace(id,"")})
                if(!InvalidTodos(path,"{\"Version\":1,\"Items\":["+bad+"]}"))throw new Exception("Malformed todo accepted");
            Check(InvalidTodos(path,new string(' ',800*1024)), "oversize files, duplicate IDs, impossible dates and invalid fields are read-only");
            var full=new TodoStore(null);
            for(int i=0;i<TodoStore.MaxItems;i++)full.Save(null,"任务 "+i,null,false);
            Check(full.Items.Count==TodoStore.MaxItems&&full.Save(null,"超限",null,false)!=""&&full.Remove(full.Items[0])=="",
                "capacity protects the local list while still allowing deletion");
            TodoInteractionChecks();
        }
        static bool InvalidTodos(string path,string raw){
            File.WriteAllText(path,raw);
            var store=new TodoStore(path);store.Reload();
            return store.Problem!=""&&store.Save(null,"",null,false)!=""&&File.ReadAllText(path)==raw;
        }
        static void TodoInteractionChecks(){
            using(var s=new WidgetScene()){
                var board=s.H.Widgets;var todo=board.Todo;var cal=board.Calendar;
                var day=new DateTime(2028,2,29);todo.Tick(day);cal.Cursor.Rollover(day);
                s.Go("桌面组件");s.Click("DateTodos");s.Click("TodoEmptyAdd");
                var title=(TextBox)s.Find("TodoInput");var date=(TextBox)s.Find("TodoDate");
                Check(title!=null&&date.Text=="2028-02-29"&&todo.Mode==TodoWidget.ListMode.Day&&!board.HasWindows,
                    "a calendar date opens the matching list and preselects its date in the editor with widgets off");
                title.Text="  ";s.Click("SaveTodo");title.Text="带相机去公园";date.Text="2028-02-31";s.Click("SaveTodo");
                Check(todo.Store.Items.Count==0&&s.Find("TodoEditor")!=null,"empty and invalid dates stay in the editor without data loss");
                s.Click("DueToday");s.Click("DueNext");s.Click("Pick20280311");s.Click("DuePrevious");s.Click("Pick20280229");
                s.Click("SaveTodo");
                var item=todo.Store.Items.Single();
                Check(item.Text=="带相机去公园"&&item.Due==day&&s.Find("TodoEditor")==null&&
                    ((UniformGrid)s.Find("TodoRows")).Children.Count==1,"inline month picker and add button create one task on leap day");
                s.Click("WidgetTab_calendar");
                Check(s.Find("Due20280229")!=null&&s.Find("Due20280301")==null,"calendar marks only pending dated items");
                s.Click("ShowTodoMarks");
                Check(s.Find("Due20280229")==null&&todo.Store.Items.Count==1,"hiding calendar dots leaves the list intact");
                s.Click("ShowTodoMarks");s.Click("DateTodos");s.Click("ToggleTodo_"+item.Id);
                Check(todo.Store.Items.Single().Done&&s.Find("TodoRows")==null&&todo.DueCounts().Count==0,
                    "completion updates the day, count and calendar together");
                s.Click("TodosDone");s.Click("ToggleTodo_"+item.Id);s.Click("TodosToday");
                Check(!todo.Store.Items.Single().Done&&todo.Filtered().Single().Text==item.Text,"restoration returns the same item to today");
                s.Click("EditTodo_"+item.Id);((TextBox)s.Find("TodoInput")).Text="改到明天";s.Click("DueTomorrow");s.Click("SaveTodo");
                Check(todo.Mode==TodoWidget.ListMode.Pending&&todo.Store.Items.Single().Due==day.AddDays(1)&&
                    todo.Store.Items.Single().Id==item.Id,"rescheduling makes the edited task visible in its new view");
                s.Click("TodosToday");todo.Tick(day.AddDays(1));s.Layout();
                Check(todo.Filtered().Count==1&&s.Find("TodoRows")!=null,"today's view advances at midnight");
                s.Click("EditTodo_"+item.Id);s.Click("NoDue");s.Click("SaveTodo");
                Check(todo.Store.Items.Single().Due==null&&todo.DueCounts().Count==0,"no-date action removes the calendar association");
                s.Click("EditTodo_"+item.Id);s.Click("DeleteTodo");s.Click("CancelTodo");
                Check(todo.Store.Items.Count==1&&s.Find("TodoEditor")==null,"first delete click and dismissal leave the item intact");
                s.Click("EditTodo_"+item.Id);s.Click("DeleteTodo");s.Click("ConfirmDeleteTodo");
                Check(todo.Store.Items.Count==0,"explicit confirmation deletes only the chosen item");
                for(int n=0;n<9;n++)todo.Store.Save(null,"事项 "+n,n==0?(DateTime?)null:day.AddDays(n),false);
                todo.Refresh();s.Layout();
                s.Click("TodoNext");s.Click("TodoNext");
                Check(todo.Page==2&&todo.Filtered().Last().Text=="事项 0"&&((UniformGrid)s.Find("TodoRows")).Children.Count==1,
                    "pagination sorts by due day with undated items last");
                s.Click("ToggleTodo_"+todo.Filtered().Last().Id);
                Check(todo.Page==1&&((UniformGrid)s.Find("TodoRows")).Children.Count==4,"completion on the last page clamps the page index");
                s.Click("TodoPrevious");
                s.Click("ShowWidget_todo");s.Click("LockWidget");
                Check(todo.Enabled&&todo.Placement.Locked&&!cal.Enabled&&!cal.Placement.Locked,
                    "todo has its own visibility and lock state");
                foreach(int theme in UI.ThemeOrder){
                    s.H.P.Theme=theme;UI.ApplyLook(s.H.P);s.Go("桌面组件");
                    var rows=(UniformGrid)s.Find("TodoRows");s.Click("AddTodo");
                    var editor=s.Find("TodoEditor");
                    var rect=editor.TransformToAncestor(s.Root).TransformBounds(new Rect(editor.RenderSize));
                    Check(s.W.Fits&&rows.ActualHeight>=160&&rect.Top>0&&rect.Bottom<s.Root.ActualHeight&&
                        s.Find("SaveTodo").ActualHeight>=30,"task list and date editor fit theme "+theme);
                    s.Click("CancelTodo");
                }
            }
        }
        static void TodoSample(TodoWidget todo,DateTime sample){
            todo.Tick(sample);
            todo.Store.Save(null,"整理周末的旅行照片",null,false);
            todo.Store.Save(null,"检查阳台的绿植",sample.AddDays(1),false);
            todo.Store.Save(null,"去图书馆还书",sample,false);
            todo.Store.Save(null,"把新画册带给小林",sample,false);
            todo.Store.Save(null,"预约体检",sample.AddDays(5),false);
            todo.Store.Save(null,"准备春节贺卡",sample.AddDays(12),false);
            todo.Store.Save(null,"选好新台灯",sample.AddDays(-1),true);
        }
    }
}
