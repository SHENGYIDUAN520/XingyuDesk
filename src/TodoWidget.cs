using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Xingyu {
    sealed class TodoWidget:DesktopWidget {
        internal enum ListMode {Pending,Today,Done,Day}
        internal readonly TodoStore Store;
        internal const int PageSize=4;
        internal ListMode Mode {get;private set;}
        internal DateTime Today {get;private set;}
        internal DateTime Selected {get;private set;}
        internal int Page {get;private set;}
        internal TodoWidget(Hub owner):base(owner,"todo","待办","\uE9D5","本机清单与日历标记",328){
            Store=new TodoStore(owner.Demo?null:Path.Combine(Files.Data,"todos.json"));
            Today=DateTime.Today;
        }
        internal Dictionary<DateTime,int> DueCounts(){
            var items=Store.Items;
            if(Store.Problem!="")return null;
            return items.Where(t=>!t.Done&&t.Due.HasValue).GroupBy(t=>t.Due.Value).ToDictionary(g=>g.Key,g=>g.Count());
        }
        internal override void Tick(DateTime local){
            if(local.Date==Today)return;
            Today=local.Date;
            if(Mode==ListMode.Today)Page=0;
            Refresh();
        }
        DateTime? FilterDate {
            get{return Mode==ListMode.Today?Today:Mode==ListMode.Day?Selected:(DateTime?)null;}
        }
        internal List<TodoItem> Filtered(){
            var day=FilterDate;
            var items=Store.Items.Where(t=>t.Done==(Mode==ListMode.Done));
            if(day.HasValue)items=items.Where(t=>t.Due==day);
            return items.OrderBy(t=>t.Due??DateTime.MaxValue).ToList();
        }
        internal void ShowDay(DateTime date){
            Selected=date.Date;SelectList(ListMode.Day);Manage();
        }
        void SelectList(ListMode mode){
            Mode=mode;Page=0;Refresh();
        }
        void WriteResult(string result,bool refreshCalendar=true){
            if(result!="")Hub.Notice(result);
            Refresh();
            if(refreshCalendar&&!Hub.P.Widgets.HideTodoMarks)Hub.Widgets.Calendar.Refresh();
        }
        internal string Submit(TodoItem original,string title,DateTime? due,bool delete){
            string result=delete?Store.Remove(original):Store.Save(original,title,due,original!=null&&original.Done);
            if(result!=""){if(Store.Problem!="")WriteResult("",false);return result;}
            if(!delete){
                if(original==null||!original.Done){
                    if(Mode==ListMode.Done||FilterDate.HasValue&&FilterDate!=due)Mode=ListMode.Pending;
                }else Mode=ListMode.Done;
                string id=original==null?Store.Items[0].Id:original.Id;
                Page=Math.Max(0,Filtered().FindIndex(x=>x.Id==id))/PageSize;
            }
            WriteResult("");return "";
        }
        void EditItem(TodoItem item){
            if(item==null&&Store.Items.Count>=TodoStore.MaxItems){
                Hub.Notice("已有 500 条待办，请先清理已完成的事项");return;
            }
            Manage();
            Hub.Window.EditTodo(this,item,item==null?FilterDate:item.Due);
        }
        internal override FrameworkElement Tools(){
            var add=UI.IconBtn(UI.Plus,"添加待办",()=>EditItem(null),28,UI.Blue);
            add.Name="AddTodo";add.Background=Tint(22);
            if(Store.Items.Count>=TodoStore.MaxItems)add.ToolTip="已达 500 条，请先清理已完成的事项";
            add.IsEnabled=Store.Problem=="";
            return add;
        }
        string DueLabel(DateTime? due){
            if(!due.HasValue)return "未指定日期";
            var day=due.Value;
            return day==Today?"今天":day==Today.AddDays(1)?"明天":day==Today.AddDays(-1)?"昨天":
                (day.Year==Today.Year?"":day.Year+" 年 ")+day.Month+" 月 "+day.Day+" 日";
        }
        FrameworkElement Row(TodoItem row){
            var content=UI.Columns(32,-1,27);
            var circle=UI.Size(UI.Box(null,null,10),19,19);
            circle.BorderThickness=new Thickness(1.5);circle.BorderBrush=UI.B(row.Done?UI.Blue:UI.Soft);
            if(row.Done){
                circle.Background=UI.Paint(Accent);
                var check=UI.G(UI.Check,11);check.Foreground=OnColor(Accent);circle.Child=check;
            }
            var toggle=UI.Btn(UI.Center(circle),()=>WriteResult(Store.Save(row,row.Text,row.Due,!row.Done)),
                (row.Done?"恢复待办 · ":"标记完成 · ")+row.Text);
            toggle.Name="ToggleTodo_"+row.Id;
            System.Windows.Automation.AutomationProperties.SetItemStatus(toggle,row.Done?"已完成":"未完成");
            UI.Place(content,toggle);
            bool late=!row.Done&&row.Due<Today;
            var title=UI.T(row.Text,13.5,row.Done?UI.Soft:UI.Ink,true);
            if(row.Done)title.TextDecorations=TextDecorations.Strikethrough;
            string label=(late?"已逾期  ·  ":"")+DueLabel(row.Due);
            var due=UI.T(label,11.5,late?(UI.IsLightPalette?UI.Blue:UI.Yellow):row.Due==Today&&!row.Done?UI.Blue:UI.Soft);
            var lines=UI.Margin(UI.Col(title,due),4,0,4);
            lines.VerticalAlignment=VerticalAlignment.Center;
            var edit=UI.Btn(lines,()=>EditItem(row),row.Text+"\n"+label+"  ·  点击编辑");
            edit.Name="EditTodo_"+row.Id;
            UI.Place(content,edit,1);
            UI.Place(content,UI.IconBtn(UI.Edit,"编辑或删除待办",()=>EditItem(row),27,UI.Mute),2);
            return content;
        }
        Button FilterTab(ListMode mode,string text){
            bool on=Mode==mode;
            var button=UI.Btn(UI.Center(UI.T(text,12.5,on?UI.Blue:UI.Soft,on)),()=>SelectList(mode),text);
            button.Name="Todos"+mode;
            if(on){button.Background=Tint(32);System.Windows.Automation.AutomationProperties.SetItemStatus(button,"已选");}
            return button;
        }
        FrameworkElement ProblemView(){
            Action<bool> resolve=restore=>{
                string error="";
                if(restore)error=Store.Recover();else Store.Reload();
                WriteResult(error);
                if(Hub.Window!=null)Hub.Window.RefreshWidgetSettings();
            };
            var retry=ActionButton("重新加载","TodoReload","放弃旧视图，重新读取本机待办",()=>{
                resolve(false);
            });
            Button recover=null;
            if(Store.CanRecover)recover=ActionButton("恢复备份","TodoRecover","保留异常文件并恢复上一次备份",()=>resolve(true));
            return UI.Center(UI.Col(UI.Center(UI.Glyph(UI.Info,26,UI.Blue)),UI.Center(UI.Margin(UI.T(Store.Problem,13,UI.Ink,true),0,12)),
                UI.Center(UI.Margin(UI.Row(retry,recover==null?null:UI.Margin(recover,8)),0,15))));
        }
        internal override FrameworkElement Body(){
            var current=Filtered();
            if(Store.Problem!="")return ProblemView();
            int total=current.Count,pages=Math.Max(1,(total+PageSize-1)/PageSize);
            Page=Math.Min(Page,pages-1);
            var layout=UI.Rows(32,6,-1,5,1,6,26);
            var tabs=new UniformGrid{Rows=1};
            tabs.Children.Add(FilterTab(ListMode.Pending,"未完成"));
            tabs.Children.Add(FilterTab(ListMode.Today,"今天"));
            if(Mode==ListMode.Day)tabs.Children.Add(FilterTab(ListMode.Day,Selected.Month+"/"+Selected.Day));
            tabs.Children.Add(FilterTab(ListMode.Done,"已完成"));
            UI.Place(layout,UI.Box(tabs,"#16233C",10,2));
            if(total==0){
                string hint=Mode==ListMode.Done?"勾选完成的事项会收在这里":Mode==ListMode.Pending?"清单空了，享受片刻闲暇":
                    Mode==ListMode.Today?"今天的待办都清空了":"当天暂无待办";
                var empty=UI.Col(UI.Center(UI.Glyph(UI.Check,25,UI.Mint)),UI.Center(UI.Margin(UI.T(hint,13,UI.Soft),0,9)));
                if(Mode!=ListMode.Done)empty.Children.Add(UI.Center(UI.Margin(ActionButton("添加待办","TodoEmptyAdd","添加待办",()=>EditItem(null)),0,12)));
                UI.Place(layout,UI.Center(empty),0,2);
            }else{
                var list=new UniformGrid{Columns=1,Rows=PageSize,Name="TodoRows"};
                foreach(var row in current.Skip(Page*PageSize).Take(PageSize))list.Children.Add(Row(row));
                UI.Place(layout,list,0,2);
            }
            UI.Place(layout,UI.Rule(false,"#304260"),0,4);
            var footer=UI.Columns(-1,0);
            int overdue=current.Count(t=>!t.Done&&t.Due<Today);
            string status=(Mode==ListMode.Day?Selected.Year+" 年  ·  ":"")+total+" 项"+(overdue>0?"   ·   "+overdue+" 项逾期":"");
            var count=UI.T(status,12,UI.Soft);count.Name="TodoCount";UI.Place(footer,count);
            if(pages>1){
                var prev=UI.IconBtn(UI.Back,"上一页",()=>{Page--;Refresh();},26);
                var next=UI.IconBtn(UI.Right,"下一页",()=>{Page++;Refresh();},26);
                prev.Name="TodoPrevious";next.Name="TodoNext";prev.IsEnabled=Page>0;next.IsEnabled=Page+1<pages;
                UI.Place(footer,UI.Row(prev,UI.Margin(UI.Num((Page+1)+" / "+pages,12,UI.Pale,true),5,0,5),next),1);
            }else UI.Place(footer,UI.T("仅存本机",11.5,UI.Mute),1);
            UI.Place(layout,footer,0,6);
            return layout;
        }
        internal override void Settings(Library library,StackPanel panel){
            var add=LabelButton(UI.Plus,"添加待办",()=>EditItem(null),true);
            add.Name="NewTodo";add.IsEnabled=Store.Problem=="";
            panel.Children.Add(UI.Margin(library.WidgetGroup(
                library.WidgetRow(Glyph,"我的清单","点文字编辑或删除，点圆圈完成",add),
                library.TodoMarksRow()),0,12));
            panel.Children.Add(UI.Margin(UI.T("待办仅保存在这台电脑上，关闭组件后仍会保留。",12,UI.Soft),4,12));
        }
    }
}
