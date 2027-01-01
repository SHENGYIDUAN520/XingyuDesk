using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Xingyu {
    sealed class WeatherWidget:DesktopWidget {
        internal readonly WeatherFeed Feed;
        internal readonly WeatherJob<WeatherCity[]> Lookup=new WeatherJob<WeatherCity[]>();
        internal Func<string,CancellationToken,WeatherCity[]> Search;
        internal WeatherCity City {get{return Hub.P.Widgets.City;}}
        bool Fahrenheit {get{return Hub.P.Widgets.Fahrenheit;}}
        internal WeatherWidget(Hub owner):base(owner,"weather","天气","\uE706","手动选城后联网更新，含三日预报",296){
            Feed=new WeatherFeed(owner.Demo?null:Path.Combine(Files.Data,"weather-cache.json"),null,Refresh);
            if(!owner.Demo){Feed.Fetch=OpenMeteo.Forecast;Search=OpenMeteo.Search;}
        }
        internal override string Heading {get{return City==null?Name:City.Name;}}
        internal override void SettingsChanged(){
            if(!Enabled){
                Feed.SetActive(false);
                if(Lookup.Busy&&Hub.Window!=null)Hub.Window.CloseCityPicker();
                Lookup.Cancel();
            }
            if(Feed.City!=null||Visible)Feed.Select(City);
        }
        internal bool Choose(WeatherCity city){
            if(city!=null&&WeatherCity.Validate(city)==null)return false;
            if(!Hub.Widgets.Change(s=>s.City=city))return false;
            if(city==null&&!Feed.ClearCache())Hub.Notice("城市已清除，天气缓存文件暂时无法删除");
            return true;
        }
        internal override void VisibilityChanged(bool active){
            Feed.SetActive(active&&Enabled);
            if(!active)Refresh();
        }
        internal override void Tick(DateTime local){
            if(!Visible||!Enabled)return;
            Feed.Select(City);
            Feed.Update();
        }
        internal override void Dispose(){Lookup.Cancel();Feed.Dispose();}
        void Pick(){
            Manage();
            Hub.Window.ChooseCity(this);
        }
        void UpdateNow(){
            string message=Feed.Update(true);
            if(message!="")Hub.Notice(message);
        }
        internal override FrameworkElement Tools(){
            Feed.Select(City);
            var choose=UI.IconBtn("\uE707","选择天气城市",Pick,28,UI.Blue);
            choose.Name="ChangeWeatherCity";
            if(City==null)return choose;
            choose.ToolTip=City.Label+"  ·  更换城市";
            var update=UI.IconBtn(UI.Refresh,Feed.Busy?"更新中":Enabled?"刷新天气":"开启天气组件后才会联网",UpdateNow,28);
            update.Name="RefreshWeather";update.IsEnabled=Enabled&&!Feed.Busy;
            return UI.Row(choose,update);
        }
        FrameworkElement EmptyState(){
            bool setup=City==null;
            string title=setup?"选一个你关心的城市":Feed.Busy?"正在获取天气":!Enabled?"天气组件已关闭":
                Feed.Failed?"天气暂时无法更新":Visible?"即将更新天气":"桌面恢复可见后更新";
            string detail=setup?"不读取设备位置":!Enabled?"开启显示后按需联网":
                Feed.Failed?"请检查网络，稍后会自动重试":"预报按城市当地时间显示";
            var main=UI.T(title,15,UI.Ink,true);main.Name="WeatherStatus";
            var panel=UI.Col(UI.Center(WeatherArt.Icon(2,true,62)),UI.Center(UI.Margin(main,0,5)),
                UI.Center(UI.Margin(UI.T(detail,12,UI.Soft),0,5)));
            if(setup)panel.Children.Add(UI.Center(UI.Margin(ActionButton("选择城市","PickWeatherCity","选择天气城市",Pick),0,13)));
            else if(Feed.Failed&&Enabled&&!Feed.Busy)panel.Children.Add(UI.Center(UI.Margin(
                ActionButton("重新获取","RetryWeather","重新获取天气",UpdateNow),0,13)));
            return UI.Center(panel);
        }
        string Temp(double value){return WeatherReport.Degrees(value,Fahrenheit);}
        FrameworkElement Day(WeatherDay day,int index,bool absolute){
            var date=absolute?day.Date.Month+"/"+day.Date.Day:index==0?"今天":index==1?"明天":"后天";
            string condition=WeatherReport.Description(day.Code);
            var note=UI.T(condition,11.5,UI.Soft);note.MaxWidth=51;
            var weather=UI.Center(UI.Row(WeatherArt.Icon(day.Code,true,25),UI.Margin(note,2)));
            var range=UI.Center(UI.Row(UI.Num(Temp(day.High),13,UI.Ink,true),UI.Margin(UI.Num(Temp(day.Low),12,UI.Soft),6)));
            var column=UI.Col(UI.Center(UI.T(date,11.5,UI.Ink,true)),weather,range);
            column.VerticalAlignment=VerticalAlignment.Center;
            column.Name="ForecastDay"+index;
            column.ToolTip=day.Date.ToString("M 月 d 日",CultureInfo.InvariantCulture)+"  "+condition+
                (day.Rain.HasValue?"  ·  最高降水概率 "+day.Rain.Value+"%":"");
            return column;
        }
        FrameworkElement Conditions(WeatherReport report,bool stale){
            var grid=UI.Rows(70,24,10,-1);
            var top=UI.Columns(72,0,-1);
            UI.Place(top,WeatherArt.Icon(report.Code,report.Daylight,70));
            var temperature=UI.Num(Temp(report.Temperature),42,UI.White,true);temperature.Name="CurrentTemperature";
            UI.Place(top,UI.Margin(temperature,5,0,8),1);
            var condition=UI.T(WeatherReport.Description(report.Code),15,UI.Ink,true);
            var feels=UI.T("体感 "+Temp(report.Feels)+(Fahrenheit?"F":"C"),12,UI.Soft);
            var desc=UI.Col(condition,UI.Margin(feels,0,3));desc.VerticalAlignment=VerticalAlignment.Center;
            UI.Place(top,desc,2);UI.Place(grid,top);
            var metrics=UI.Columns(-1,-1,0);
            string rain=report.Days[0].Rain.HasValue?report.Days[0].Rain.Value+"%":"暂无";
            UI.Place(metrics,UI.T("湿度 "+report.Humidity+"%",12,UI.Soft));
            UI.Place(metrics,UI.T("降水 "+rain,12,UI.Soft),1);
            UI.Place(metrics,UI.T("风速 "+report.Wind.ToString("0.0",CultureInfo.InvariantCulture)+" m/s",12,UI.Soft),2);
            metrics.ToolTip="相对湿度  ·  当天最高降水概率  ·  10 米风速";
            UI.Place(grid,UI.Margin(metrics,6,0,6),0,1);
            var days=new UniformGrid{Rows=1,Columns=3,Name="WeatherForecast"};
            for(int i=0;i<3;i++)days.Children.Add(Day(report.Days[i],i,stale));
            var forecast=UI.Box(days,null,13,3);forecast.Background=Tint(19);
            UI.Place(grid,forecast,0,3);return grid;
        }
        internal override FrameworkElement Body(){
            var report=Feed.Report;
            if(report!=null&&Feed.Now()-report.ReceivedUtc>=TimeSpan.FromDays(1))report=null;
            bool stale=report!=null&&(Feed.Failed||Feed.Now()>=report.NextUpdate);
            var grid=UI.Rows(-1,8,23);
            UI.Place(grid,report==null?EmptyState():Conditions(report,stale));
            var footer=UI.Columns(-1,0);
            string text=City==null?"预报与气象数据":Feed.Busy?"正在更新…":report==null?Enabled?"城市当地时间":"自动更新已关闭":
                (stale?"旧数据 ":Feed.Cached||!Enabled?"缓存 ":"当地 ")+
                report.LocalTime.ToString(stale?"MM/dd HH:mm":"HH:mm",CultureInfo.InvariantCulture);
            var status=UI.T(text,11.5,stale&&!UI.IsLightPalette?UI.Yellow:UI.Soft);
            status.Name="WeatherStamp";
            if(report!=null)status.ToolTip=(Feed.Failed?"更新失败，保留上次数据\n":"")+"城市当地数据时间 "+
                report.LocalTime.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)+"\n本机更新时间 "+
                report.ReceivedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
            UI.Place(footer,status);
            var source=UI.Btn(UI.Center(UI.T("Open-Meteo ↗",11.5,UI.Blue)),()=>Hub.WeatherSource(OpenMeteo.Site),
                "天气数据来自 Open-Meteo  ·  CC BY 4.0  ·  已翻译和取整");
            source.Name="WeatherSource";UI.Place(footer,source,1);UI.Place(grid,footer,0,2);
            return grid;
        }
        internal override void Settings(Library library,StackPanel panel){
            var units=UI.Row(
                library.WidgetChoice("WeatherC","摄氏度",!Fahrenheit,()=>Hub.Widgets.Change(s=>s.Fahrenheit=false)),
                library.WidgetChoice("WeatherF","华氏度",Fahrenheit,()=>Hub.Widgets.Change(s=>s.Fahrenheit=true)));
            var choose=LabelButton("\uE707",City==null?"选择城市":"更换城市",Pick,City==null);choose.Name="WeatherLocation";
            var clear=UI.IconBtn(UI.Close,"清除所选城市和天气缓存",()=>Choose(null),30);clear.Name="ClearWeatherCity";
            var location=UI.Row(City==null?null:UI.Margin(clear,0,0,6),choose);
            panel.Children.Add(UI.Margin(library.WidgetGroup(
                library.WidgetRow("\uE707","天气城市",City==null?"不读取设备位置":City.Label,location),
                library.WidgetRow(Glyph,"温度单位","桌面可见时约每 30 分钟更新",units)),0,12));
            panel.Children.Add(UI.Margin(UI.T("天气来自 Open-Meteo。地名来自 GeoNames，数据已翻译和取整。",11.5,UI.Soft),4,10));
            panel.Children.Add(UI.Margin(UI.Row(Source("Open-Meteo",OpenMeteo.Site),Source("GeoNames",OpenMeteo.GeoNames),
                Source("CC BY 4.0",OpenMeteo.License)),0,1));
        }
        Button Source(string label,string url){
            var b=UI.Btn(UI.Center(UI.T(label+" ↗",11.5,UI.Blue)),()=>Hub.WeatherSource(url),"打开 "+label+" 网站");
            b.Padding=new Thickness(5,1,9,1);b.Height=24;return b;
        }
    }
}
