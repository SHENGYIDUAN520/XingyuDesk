using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Xingyu {
    sealed partial class Library {
        Action closeCity;
        readonly Stopwatch lastCitySearch=new Stopwatch();
        internal void CloseCityPicker(){if(closeCity!=null)closeCity();}
        internal void ChooseCity(WeatherWidget widget){
            if(ask)return;
            var input=WidgetInput("CityQuery","输入城市名或拼音","",60);
            var results=UI.Col();results.Name="CityResults";
            string tip=widget.Enabled?"点击搜索后发送城市名，选定后按城市中心坐标更新天气。":
                "可离线选择常用城市。启用天气后可联网搜索其他城市。";
            var hint=UI.T(tip,12,UI.Soft);hint.Name="CitySearchStatus";
            Action<string> status=message=>{hint.Text=message;hint.ToolTip=message;};
            Action<WeatherCity> select=city=>{
                if(!widget.Choose(city)){status("未能保存选择，原城市保持不变");return;}
                CloseCityPicker();
                RefreshWidgetSettings();
            };
            var quick=new UniformGrid{Rows=2,Columns=4,Height=78};
            int index=0;
            foreach(var city in WeatherCity.Popular()){
                var button=WidgetChoice("CityPreset"+index++,city.Name,WeatherCity.Same(city,widget.City),()=>select(city));
                button.ToolTip=city.Label;button.Margin=new Thickness(3,3,3,3);quick.Children.Add(button);
            }
            Action search=delegate{
                if(!widget.Enabled||widget.Search==null||widget.Lookup.Busy)return;
                string name=input.Text.Trim();
                if(name.Length<2||!WeatherCity.ValidText(name,60)){status("请至少输入两个字符，试试城市名或拼音");input.Focus();return;}
                if(lastCitySearch.IsRunning&&lastCitySearch.ElapsedMilliseconds<1200){status("请稍等片刻再搜索");return;}
                results.Children.Clear();lastCitySearch.Restart();status("正在向 Open-Meteo 查询城市…");
                widget.Lookup.Start(token=>widget.Search(name,token),places=>{
                    if(closeCity==null||!widget.Enabled)return;
                    if(places==null){status("城市查询失败，请检查网络，也可直接选用常用城市");return;}
                    if(places.Length==0){status("没有找到匹配的城市，试试拼音或其他写法");return;}
                    status("找到 "+places.Length+" 个匹配地点，请核对所在地区再选择");
                    int n=0;
                    foreach(var place in places){
                        var row=UI.Columns(24,-1,20);
                        UI.Place(row,UI.Glyph("\uE707",14,UI.Blue));
                        UI.Place(row,UI.T(place.Label,13,UI.Ink,true),1);
                        UI.Place(row,UI.Glyph(UI.Right,11,UI.Mute),2);
                        var b=UI.Btn(row,()=>select(place),place.Label+"\n城市中心 "+place.Key);
                        b.Name="CityResult"+n++;b.Height=36;b.Padding=new Thickness(5,0,5,0);
                        results.Children.Add(b);
                    }
                });
            };
            var submit=DesktopWidget.LabelButton(UI.Search,"搜索",search,true);submit.Name="SearchCity";
            input.IsEnabled=submit.IsEnabled=widget.Enabled&&widget.Search!=null;
            input.TextChanged+=delegate{widget.Lookup.Cancel();results.Children.Clear();status(tip);};
            var fields=UI.Columns(-1,0);
            UI.Place(fields,Field(input));UI.Place(fields,UI.Margin(submit,9),1);
            var list=new ScrollViewer{MaxHeight=214,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=results};
            var cancel=DesktopWidget.LabelButton(null,"取消",CloseCityPicker);cancel.Name="CancelCity";
            var footer=UI.Columns(-1,0);
            UI.Place(footer,UI.T("地名来自 GeoNames  ·  不使用设备定位",11.5,UI.Soft));
            UI.Place(footer,cancel,1);
            var panel=UI.Col(UI.T("选择天气城市",20,UI.White,true),UI.Margin(hint,0,6,0,16),fields,
                UI.Margin(list,0,7),UI.Margin(UI.T("常用城市",13,UI.Ink,true),2,11,0,6),quick,UI.Margin(footer,0,17));
            panel.Name="WeatherPicker";
            closeCity=WidgetDialog(panel,input,search,delegate{closeCity=null;widget.Lookup.Cancel();},504);
            if(!input.IsEnabled)quick.Children[0].Focus();
        }
    }
}
