using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Xingyu {
    sealed class CalendarCursor {
        internal static readonly DateTime First=new DateTime(1900,1,1);
        internal static readonly DateTime Last=new DateTime(2199,12,31);
        internal DateTime Today {get;private set;}
        internal DateTime Date {get;private set;}
        internal DateTime Month {get{return Date.AddDays(1-Date.Day);}}
        internal CalendarCursor(DateTime today){Date=Today=today.Date;}
        internal static DateTime GridStart(DateTime month,bool sunday){
            var first=month.Date.AddDays(1-month.Day);
            return first.AddDays(-(((int)first.DayOfWeek+(sunday?0:6))%7));
        }
        internal static bool Supported(DateTime date){return date.Date>=First&&date.Date<=Last;}
        internal bool Select(DateTime date){
            if(!Supported(date)||Date==date.Date)return false;
            Date=date.Date;return true;
        }
        internal bool Step(int delta){return Select(Date.AddMonths(delta));}
        internal bool Rollover(DateTime local){
            if(local.Date==Today)return false;
            if(Date==Today)Date=local.Date;
            Today=local.Date;return true;
        }
        internal static string Weekday(DateTime date){return "星期"+"日一二三四五六"[(int)date.DayOfWeek];}
        internal static string Lunar(DateTime date){
            var lunar=new ChineseLunisolarCalendar();
            if(date<lunar.MinSupportedDateTime||date>lunar.MaxSupportedDateTime)return "";
            int month=lunar.GetMonth(date),leap=lunar.GetLeapMonth(lunar.GetYear(date));
            int day=lunar.GetDayOfMonth(date);
            string[] names={"正","二","三","四","五","六","七","八","九","十","冬","腊"};
            string period=(leap==month?"闰":"")+names[month-1-(leap>0&&month>=leap?1:0)]+"月";
            string d=day==10?"初十":day==20?"二十":day==30?"三十":
                (day<10?"初":day<20?"十":"廿")+"一二三四五六七八九"[(day-1)%10];
            return "农历"+period+d;
        }
    }

    sealed class CalendarWidget:DesktopWidget {
        internal readonly CalendarCursor Cursor;
        internal CalendarWidget(Hub owner):base(owner,"calendar","日历","\uE787","本地月历、星期和农历日期",356){
            Cursor=new CalendarCursor(DateTime.Today);
        }
        internal override string Heading {get{return Cursor.Date.Year+" 年 "+Cursor.Date.Month+" 月";}}
        internal override void Tick(DateTime local){
            if(Cursor.Rollover(local))Refresh();
        }
        void Pick(DateTime date){if(Cursor.Select(date))Refresh();}
        internal override FrameworkElement Tools(){
            var prev=UI.IconBtn(UI.Back,"上个月",()=>Pick(Cursor.Date.AddMonths(-1)),27);
            var next=UI.IconBtn(UI.Right,"下个月",()=>Pick(Cursor.Date.AddMonths(1)),27);
            prev.Name="PreviousMonth";next.Name="NextMonth";
            prev.IsEnabled=Cursor.Month>CalendarCursor.First;
            next.IsEnabled=Cursor.Month.AddMonths(1)<=CalendarCursor.Last;
            var today=ActionButton("今天","JumpToday","回到今天",()=>Pick(Cursor.Today));
            return UI.Row(prev,UI.Margin(today,2,0,2),next);
        }
        internal override FrameworkElement Body(){
            bool sunday=Hub.P.Widgets.SundayFirst;
            var stack=UI.Rows(22,-1,5,1,6,40);
            var todos=Hub.Widgets.Todo;
            var marks=Hub.P.Widgets.HideTodoMarks?null:todos.DueCounts();
            var week=new UniformGrid{Rows=1};
            for(int i=0;i<7;i++){
                int n=(i+(sunday?0:1))%7;
                week.Children.Add(UI.Center(UI.T("日一二三四五六"[n].ToString(),11.5,n==0||n==6?UI.Blue:UI.Soft,true)));
            }
            UI.Place(stack,week);
            var days=new UniformGrid{Rows=6,Columns=7,Name="CalendarDays"};
            System.Windows.Input.KeyboardNavigation.SetTabNavigation(days,System.Windows.Input.KeyboardNavigationMode.Once);
            var start=CalendarCursor.GridStart(Cursor.Date,sunday);
            for(int index=0;index<42;index++){
                var day=start.AddDays(index);
                bool now=day==Cursor.Today,picked=day==Cursor.Date;
                bool weekend=day.DayOfWeek==DayOfWeek.Saturday||day.DayOfWeek==DayOfWeek.Sunday;
                var number=UI.Num(day.Day.ToString(CultureInfo.InvariantCulture),14,
                    day.Month!=Cursor.Date.Month?UI.Mute:weekend?UI.Blue:UI.Ink,now||picked);
                if(day.Month!=Cursor.Date.Month&&!now)number.Opacity=.72;
                var dot=UI.Size(UI.Box(UI.Center(number),null,15),30,30);
                if(now){dot.Background=UI.Paint(Accent);number.Foreground=OnColor(Accent);}
                else if(picked){dot.Background=Tint(26);dot.BorderBrush=UI.B(UI.Blue);dot.BorderThickness=new Thickness(1.5);}
                int count=0;
                if(marks!=null)marks.TryGetValue(day,out count);
                if(count>0){
                    var mark=UI.Size(UI.Box(null,null,2),4,4);
                    mark.Name="Due"+day.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
                    mark.Background=now?OnColor(Accent):UI.Paint(Accent);
                    mark.VerticalAlignment=VerticalAlignment.Bottom;mark.HorizontalAlignment=HorizontalAlignment.Center;
                    dot.Child=null;
                    dot.Child=UI.Layers(UI.Center(number),UI.Margin(mark,0,0,0,1));
                }
                var button=UI.Btn(UI.Center(dot),()=>Pick(day),
                    day.ToString("yyyy 年 M 月 d 日",CultureInfo.InvariantCulture)+"  "+CalendarCursor.Weekday(day)+(now?" · 今天":"")+
                    (count>0?" · "+count+" 项待办":""));
                button.Name="Day"+day.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
                button.IsEnabled=CalendarCursor.Supported(day);
                if(picked)System.Windows.Automation.AutomationProperties.SetItemStatus(button,"已选择");
                days.Children.Add(button);
            }
            UI.Place(stack,days,0,1);
            UI.Place(stack,UI.Rule(false,"#304260"),0,3);
            var selected=Cursor.Date;
            var footer=UI.Columns(-1,0);
            string date=selected.Month+" 月 "+selected.Day+" 日";
            var summary=UI.T(date+"  "+CalendarCursor.Weekday(selected),13,UI.Ink,true);
            summary.Name="SelectedDate";
            var lunar=CalendarCursor.Lunar(selected);
            var info=UI.Col(summary,lunar==""?null:UI.T(lunar,11.5,UI.Soft));
            info.VerticalAlignment=VerticalAlignment.Center;UI.Place(footer,info);
            int due=0;
            if(marks!=null)marks.TryGetValue(selected,out due);
            UI.Place(footer,ActionButton(due==0?"当天待办":due+" 项待办","DateTodos","查看或添加所选日期的待办",
                ()=>todos.ShowDay(selected)),1);
            UI.Place(stack,footer,0,5);
            return stack;
        }
        internal override void Settings(Library library,StackPanel panel){
            bool sunday=Hub.P.Widgets.SundayFirst;
            var options=UI.Row(
                library.WidgetChoice("StartMonday","周一",!sunday,()=>Hub.Widgets.Change(s=>s.SundayFirst=false)),
                library.WidgetChoice("StartSunday","周日",sunday,()=>Hub.Widgets.Change(s=>s.SundayFirst=true)));
            panel.Children.Add(UI.Margin(library.WidgetGroup(
                library.WidgetRow(Glyph,"每周第一天","按习惯排列日期",options),
                library.TodoMarksRow()),0,12));
        }
    }
}
