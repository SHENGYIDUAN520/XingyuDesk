using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Xingyu {
    sealed partial class Library {
        internal FrameworkElement TodoMarksRow(){
            var toggle=Switch(!P.Widgets.HideTodoMarks,"标记有未完成待办的日期",
                ()=>hub.Widgets.Change(s=>s.HideTodoMarks=!s.HideTodoMarks));
            toggle.Name="ShowTodoMarks";
            return WidgetRow("\uE787","日历标记","在有待办的日期下显示圆点",toggle);
        }

        // Text entry belongs in the regular, keyboard-accessible main window.
        // Desktop tool windows never take foreground focus for a checkbox click.
        static TextBox WidgetInput(string name,string hint,string initial,int limit){
            var input=new TextBox{Name=name,Text=initial,MaxLength=limit,ToolTip=hint,FontFamily=UI.Han,
                FontSize=14,Foreground=UI.B(UI.Ink),Background=UI.B("#0C1A32"),BorderThickness=new Thickness(0),
                Padding=new Thickness(6,6,6,6),CaretBrush=UI.B(UI.Blue),VerticalContentAlignment=VerticalAlignment.Center};
            System.Windows.Automation.AutomationProperties.SetName(input,hint);
            return input;
        }
        static Border Field(TextBox input){return UI.Box(input,"#0C1A32",10,4,"#587ABA");}
        Action WidgetDialog(FrameworkElement form,TextBox first,Action accept,Action closed=null,double width=470){
            var surface=UI.Box(form,"#1A2943",20,24,"#516588");surface.Width=width;surface.Effect=UI.Shadow();
            var shade=UI.Layers(UI.Center(surface));shade.Background=UI.B("#B6050C1D");
            KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(shade,KeyboardNavigationMode.Contained);
            modal=shade;ask=true;stage.Children.Add(shade);
            Action dismiss=delegate{
                if(modal!=shade)return;
                stage.Children.Remove(shade);modal=null;ask=false;query.Focus();
                if(closed!=null)closed();
            };
            shade.PreviewKeyDown+=delegate(object s,KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;dismiss();}
                else if(e.Key==Key.Enter&&Keyboard.FocusedElement is TextBox){
                    e.Handled=true;if(!e.IsRepeat)accept();
                }
            };
            Motion.PageIn(surface);first.Focus();Keyboard.Focus(first);
            return dismiss;
        }
        FrameworkElement TodoPicker(TextBox input,DateTime? initial,DateTime today){
            var cursor=new CalendarCursor(initial??today);
            var panel=UI.Col();
            Action redraw=null;
            redraw=delegate{
                panel.Children.Clear();
                DateTime? chosen;
                TodoItem.ParseDay(input.Text,out chosen);
                var back=UI.IconBtn(UI.Back,"上个月",()=>{cursor.Step(-1);redraw();},26);
                var forward=UI.IconBtn(UI.Right,"下个月",()=>{cursor.Step(1);redraw();},26);
                back.Name="DuePrevious";forward.Name="DueNext";
                back.IsEnabled=cursor.Month>CalendarCursor.First;forward.IsEnabled=cursor.Month.AddMonths(1)<=CalendarCursor.Last;
                var bar=UI.Columns(30,-1,30);
                UI.Place(bar,back);UI.Place(bar,forward,2);
                UI.Place(bar,UI.Center(UI.T(cursor.Date.Year+" 年 "+cursor.Date.Month+" 月",13,UI.Ink,true)),1);
                panel.Children.Add(bar);
                bool sunday=P.Widgets.SundayFirst;
                var cells=new UniformGrid{Columns=7,Rows=7,Height=189};
                KeyboardNavigation.SetTabNavigation(cells,KeyboardNavigationMode.Once);
                for(int i=0;i<7;i++)
                    cells.Children.Add(UI.Center(UI.T("日一二三四五六"[(i+(sunday?0:1))%7].ToString(),11.5,UI.Soft)));
                var start=CalendarCursor.GridStart(cursor.Month,sunday);
                for(int i=0;i<42;i++){
                    var d=start.AddDays(i);
                    var b=UI.Btn(UI.Center(UI.Num(d.Day.ToString(),13,chosen==d||d==today?UI.Blue:
                        d.Month==cursor.Date.Month?UI.Ink:UI.Mute,chosen==d||d==today)),()=>input.Text=TodoItem.Day(d),TodoItem.Day(d));
                    b.Name="Pick"+TodoItem.Day(d).Replace("-","");
                    b.IsEnabled=CalendarCursor.Supported(d);
                    if(chosen==d)b.Background=DesktopWidget.Tint(40);
                    cells.Children.Add(b);
                }
                panel.Children.Add(cells);
            };
            input.TextChanged+=delegate{
                DateTime? date;
                if(!TodoItem.ParseDay(input.Text,out date))return;
                if(date.HasValue)cursor.Select(date.Value);
                redraw();
            };
            redraw();return UI.Box(panel,"#16233C",12,9);
        }
        internal void EditTodo(TodoWidget widget,TodoItem original,DateTime? initial){
            if(ask)return;
            var title=WidgetInput("TodoInput","待办内容",original==null?"":original.Text,TodoStore.MaxLength);
            var day=WidgetInput("TodoDate","可选日期，格式为 yyyy-MM-dd",TodoItem.Day(initial),10);
            var hint=UI.T("最多 120 个字符，仅保存在这台电脑上",12.5,UI.Soft);
            Action<string> warn=message=>{hint.Text=message;hint.Foreground=UI.B(UI.IsLightPalette?UI.Blue:UI.Yellow);};
            var shortcuts=UI.Row();
            foreach(int offset in new[]{-1,0,1}){
                string label=offset<0?"无日期":offset==0?"今天":"明天";
                var jump=DesktopWidget.ActionButton(label,offset<0?"NoDue":offset==0?"DueToday":"DueTomorrow",label,
                    ()=>day.Text=offset<0?"":TodoItem.Day(widget.Today.AddDays(offset)));
                shortcuts.Children.Add(UI.Margin(jump,6));
            }
            var dateBar=UI.Columns(-1,0);UI.Place(dateBar,Field(day));UI.Place(dateBar,shortcuts,1);
            Action close=null;
            Action<bool> submit=delegate(bool remove){
                DateTime? due=null;
                if(!remove&&!TodoItem.ParseDay(day.Text.Trim(),out due)){
                    warn("请点选有效日期，或输入 1900 至 2199 年的 yyyy-MM-dd");
                    day.Focus();day.SelectAll();return;
                }
                string result=widget.Submit(original,title.Text,due,remove);
                if(result!=""){warn(result);return;}
                close();
            };
            var save=DesktopWidget.LabelButton(UI.Check,original==null?"添加":"保存",()=>submit(false),true);save.Name="SaveTodo";
            var cancel=DesktopWidget.LabelButton(null,"取消",()=>close());cancel.Name="CancelTodo";
            var buttons=UI.Columns(-1,0,0);UI.Place(buttons,cancel,1);UI.Place(buttons,UI.Margin(save,9),2);
            if(original!=null){
                var confirm=DesktopWidget.LabelButton(UI.Delete,"确认删除",()=>submit(true));
                confirm.Name="ConfirmDeleteTodo";confirm.HorizontalAlignment=HorizontalAlignment.Left;
                confirm.Visibility=Visibility.Collapsed;UI.Place(buttons,confirm);
                Button remove=null;
                remove=DesktopWidget.LabelButton(UI.Delete,"删除",delegate{
                    remove.Visibility=Visibility.Collapsed;confirm.Visibility=Visibility.Visible;
                    warn("再次确认才会删除此项，点取消可保留原内容");
                });
                remove.Name="DeleteTodo";remove.HorizontalAlignment=HorizontalAlignment.Left;UI.Place(buttons,remove);
                confirm.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){if(e.ClickCount>1)e.Handled=true;};
            }
            var form=UI.Col(UI.T(original==null?"添加待办":"编辑待办",20,UI.White,true),UI.Margin(hint,0,5,0,15),
                Field(title),UI.Margin(UI.T("日期（可选）",13,UI.Ink,true),0,15,0,7),dateBar,
                UI.Margin(TodoPicker(day,initial,widget.Today),0,10),UI.Margin(buttons,0,19));
            form.Name="TodoEditor";
            close=WidgetDialog(form,title,()=>submit(false));
            title.SelectAll();
        }
    }
}
