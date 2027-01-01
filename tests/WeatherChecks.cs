using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Xingyu {
    partial class Preview {
        static readonly DateTime SampleUtc=new DateTime(2027,1,8,6,30,0,DateTimeKind.Utc);
        static string WeatherSample(DateTime utc,int code=2,bool light=true){
            DateTime local=utc.AddHours(8);
            return Json.Write(new{
                utc_offset_seconds=28800,
                current_units=new{temperature_2m="°C",wind_speed_10m="m/s"},
                current=new{time=local.ToString("yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture),
                    temperature_2m=17.8,relative_humidity_2m=63,apparent_temperature=17.3,is_day=light?1:0,weather_code=code,wind_speed_10m=2.4},
                daily=new{time=Enumerable.Range(0,3).Select(i=>local.AddDays(i).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)).ToArray(),
                    weather_code=new[]{2,61,0},temperature_2m_max=new[]{20,18,21},temperature_2m_min=new[]{12,10,11},
                    precipitation_probability_max=new int?[]{15,65,null}}
            });
        }
        static void AwaitWidget(Func<bool> condition,int milliseconds=4500){
            var watch=Stopwatch.StartNew();
            while(!condition()&&watch.ElapsedMilliseconds<milliseconds)Pump(15);
            if(!condition())throw new TimeoutException("Widget operation timed out.");
        }
        static void WeatherChecks(){
            var sample=WeatherSample(SampleUtc);
            var places=WeatherCity.Popular();
            var city=places[0];
            Check(places.Length==8&&places.Select(x=>x.Key).Distinct().Count()==8&&places.All(x=>WeatherCity.Validate(x)!=null),
                "offline city centres are valid and distinct");
            var p=new Prefs();p.Widgets.City=city;p.Widgets.Fahrenheit=true;p.Widgets.Edit("weather").Enabled=true;
            var copy=Files.Validate(p.Clone());
            Check(WeatherCity.Same(copy.Widgets.City,city)&&copy.Widgets.Fahrenheit&&copy.Widgets.Layout["weather"].Enabled&&
                !PortableSettings.Encode(copy).Contains(city.Name)&&!PortableSettings.Encode(copy).Contains("Latitude"),
                "forecast preferences round-trip locally and never travel in appearance exports");
            Check(WeatherCity.Validate(new WeatherCity{Name="x"})==null&&
                WeatherCity.Validate(new WeatherCity{Name="x",Latitude=Double.NaN,Longitude=0})==null&&
                WeatherCity.Validate(new WeatherCity{Name="a\nb",Latitude=30,Longitude=101})==null&&
                WeatherCity.Validate(new WeatherCity{Name="x",Latitude=20,Longitude=201})==null,
                "invalid, missing and non-finite coordinates cannot start requests");
            string cities=Json.Write(new{results=new[]{
                new{name="北京",admin1="北京市",country="中国",latitude=39.9075,longitude=116.39723},
                new{name="北京",admin1="北京市",country="中国",latitude=39.90749,longitude=116.39723},
                new{name="北京",admin1="重庆市",country="中国",latitude=30.72608,longitude=108.67483},
                new{name="错误",admin1="未知",country="中国",latitude=91.0,longitude=0.0}
            }});
            var parsed=OpenMeteo.ParseCities(cities);
            Check(parsed.Length==2&&parsed[0].Key=="39.91,116.40"&&parsed[1].Label.Contains("重庆市")&&
                OpenMeteo.ParseCities("{}").Length==0,"city names are disambiguated, deduplicated and coarsened before use");
            string query=OpenMeteo.SearchUrl("A&B=北京#");
            Check(new Uri(query).Host=="geocoding-api.open-meteo.com"&&!query.Contains("A&B")&&query.Contains("%23")&&
                OpenMeteo.ForecastUrl(city).StartsWith("https://api.open-meteo.com/v1/forecast?latitude=39.91&longitude=116.40&")&&
                !OpenMeteo.ForecastUrl(city).Contains(city.Name),"search terms are escaped and the forecast receives only city coordinates and fixed fields");
            var r=OpenMeteo.Parse(sample,SampleUtc);
            Check(r.LocalTime.Hour==14&&r.Daylight&&r.Days.Length==3&&r.Days[1].Rain==65&&!r.Days[2].Rain.HasValue&&
                r.NextUpdate==SampleUtc.AddMinutes(30)&&WeatherReport.Degrees(r.Temperature,false)=="18°"&&WeatherReport.Degrees(0,true)=="32°",
                "current, daily, optional precipitation, Celsius and Fahrenheit are interpreted in the city's time zone");
            var evening=SampleUtc.Date.AddHours(15).AddMinutes(56);
            Check(OpenMeteo.Parse(WeatherSample(evening),evening).NextUpdate==evening.Date.AddHours(16),
                "a city day rollover shortens the next automatic update interval");
            foreach(var value in new[]{"{}","[]","not json",sample.Replace("17.8","null"),sample.Replace("17.8","999"),
                sample.Replace("63","200"),sample.Replace("[2,61,0]","[2,61]"),sample.Replace("2027-01-09","2027-01-11"),
                sample.Replace("m/s","km/h"),sample.Replace("28800","190000"),new string('x',OpenMeteo.MaxBytes+1)}){
                bool rejected=false;
                try{OpenMeteo.Parse(value,SampleUtc);}catch{rejected=true;}
                if(!rejected)throw new InvalidOperationException("Malformed forecast accepted.");
            }
            bool stale=false;try{OpenMeteo.Parse(sample,SampleUtc.AddHours(3));}catch{stale=true;}
            Check(stale,"stale, partial, nonsensical, wrong-unit and oversized responses do not produce plausible weather");
            int[] codes={0,1,2,3,45,48,51,53,55,56,57,61,63,65,66,67,71,73,75,77,80,81,82,85,86,95,96,99};
            foreach(var code in codes)foreach(bool light in new[]{true,false}){
                if(WeatherReport.Description(code).Contains("未知")||WeatherArt.Icon(code,light,35).Source.Width<79)
                    throw new InvalidDataException("Invalid weather icon");
            }
            Check(WeatherReport.Description(91)=="未知天气","all 28 documented weather codes have day and night artwork and labels");
            WeatherFeedChecks(places);
            WeatherRaceChecks(places);
            WeatherInteractionChecks(places);
        }
        static void WeatherFeedChecks(WeatherCity[] places){
            var path=Path.Combine(Files.Data,"weather-cache.json");
            var now=SampleUtc;int requests=0,refresh=0;bool offline=false;
            Func<WeatherCity,CancellationToken,string> fake=(city,token)=>{
                Interlocked.Increment(ref requests);
                if(offline)throw new IOException();
                return WeatherSample(now);
            };
            using(var feed=new WeatherFeed(path,fake,()=>refresh++)){
                feed.Now=()=>now;
                feed.SetActive(true);feed.Update();
                feed.SetActive(false);feed.Select(places[0]);feed.Update();feed.Update(true);
                Check(requests==0&&!feed.Busy&&!File.Exists(path),"no city, disabled or paused means no manual or automatic forecast");
                feed.SetActive(true);
                for(int n=0;n<100;n++)feed.Update();
                AwaitWidget(()=>!feed.Busy);
                int rendered=refresh;
                for(int n=0;n<1500;n++)feed.Update();
                Check(requests==1&&feed.Report!=null&&!feed.Failed&&File.Exists(path)&&refresh==rendered,
                    "single-flight fetching and 1500 idle checks avoid further work");
                Check(feed.Update(true)!=""&&requests==1,"a manual refresh also respects the cooldown");
                now=now.AddMinutes(29);feed.Update();
                Check(!feed.Busy&&requests==1,"the half-hour interval is honored");
                feed.SetActive(false);now=now.AddMinutes(2);feed.Update();
                Check(!feed.Busy&&requests==1,"expired data never starts a request while suspended");
                feed.SetActive(true);offline=true;feed.Update();AwaitWidget(()=>!feed.Busy);
                Check(requests==2&&feed.Report!=null&&feed.Failed&&feed.NextUtc==now.AddMinutes(5),
                    "temporary failure retains the last report with an explicit five minute retry");
                foreach(int retry in new[]{15,30,30}){
                    now=feed.NextUtc;feed.Update();AwaitWidget(()=>!feed.Busy);
                    if(feed.NextUtc!=now.AddMinutes(retry))throw new Exception("Unbounded weather retries");
                }
                now=feed.NextUtc;offline=false;feed.Update();AwaitWidget(()=>!feed.Busy);
                Check(!feed.Failed&&feed.Report.ReceivedUtc==now&&feed.NextUtc==now.AddMinutes(30),
                    "retry backoff caps at 30 minutes and successful recovery resets the schedule");
            }
            using(var again=new WeatherFeed(path,fake,delegate{})){
                again.Now=()=>now;again.Select(places[0]);
                Check(again.Cached&&again.Report!=null&&!again.Active,"a matching cache opens without a network request after restart");
                again.Select(places[1]);
                Check(!again.Cached&&again.Report==null,"another city can never display the previous city's forecast");
                now=now.AddHours(25);again.Select(places[0]);
                Check(!again.Cached&&again.Report==null,"forecasts older than 24 hours cannot reappear as current");
                now=now.AddHours(-26);again.Select(null);again.Select(places[0]);
                Check(again.Report==null,"a future cache stamp is ignored");
                File.WriteAllText(path,"garbage");again.Select(null);again.Select(places[0]);
                Check(again.Report==null&&again.ClearCache()&&!File.Exists(path),"corrupt weather cache can be ignored and cleared");
            }
        }
        static void WeatherRaceChecks(WeatherCity[] places){
            var utc=SampleUtc;int cancellations=0;
            using(var started=new ManualResetEventSlim(false))
            using(var release=new ManualResetEventSlim(false))
            using(var completed=new ManualResetEventSlim(false))
            using(var feed=new WeatherFeed(null,(place,token)=>{
                if(place==places[0]){
                    started.Set();release.Wait(3500);
                    if(token.IsCancellationRequested)Interlocked.Increment(ref cancellations);
                    completed.Set();return WeatherSample(utc,95);
                }
                return WeatherSample(utc,0);
            },delegate{})){
                feed.Now=()=>utc;feed.Select(places[0]);feed.SetActive(true);feed.Update();
                AwaitWidget(()=>started.IsSet);
                feed.Select(places[1]);feed.Update();AwaitWidget(()=>feed.Report!=null);
                release.Set();AwaitWidget(()=>completed.IsSet);Pump(40);
                Check(cancellations==1&&!feed.Busy&&feed.Report.Code==0&&feed.City==places[1],
                    "late responses from a previous city are discarded even if transport ignores cancellation");
                started.Reset();release.Reset();completed.Reset();feed.Select(places[0]);feed.Update();
                AwaitWidget(()=>started.IsSet);feed.SetActive(false);release.Set();AwaitWidget(()=>completed.IsSet);Pump(40);
                Check(cancellations==2&&!feed.Busy&&feed.Report==null,"pausing aborts a live operation and rejects its late callback");
                feed.Dispose();feed.SetActive(true);feed.Update();
                Check(!feed.Busy&&!feed.Active,"a disposed feed cannot restart");
            }
        }
        static void WeatherInteractionChecks(WeatherCity[] places){
            using(var s=new WidgetScene()){
                int queries=0,downloads=0;
                var w=s.H.Widgets.Weather;var feed=w.Feed;var now=SampleUtc;
                w.Search=(query,token)=>{Interlocked.Increment(ref queries);return places;};
                feed.Fetch=(city,token)=>{Interlocked.Increment(ref downloads);return WeatherSample(now);};
                feed.Now=()=>now;
                s.Go("桌面组件");s.Click("WidgetTab_weather");s.Click("PickWeatherCity");
                Check(!((Button)s.Find("SearchCity")).IsEnabled&&queries==0&&downloads==0,"offline city selection with networking off by default");
                s.Click("CityPreset2");
                Check(w.City.Name=="广州"&&!w.Enabled&&!feed.Active&&queries==0&&downloads==0&&s.Find("WeatherPicker")==null,
                    "a preset does not turn on the widget or send a request");
                s.Click("ShowWidget_weather");s.Click("WeatherLocation");
                var text=(TextBox)s.Find("CityQuery");text.Text="北";s.Click("SearchCity");
                Check(!w.Lookup.Busy&&queries==0,"short search and typing alone send no data");
                text.Text="北京";s.Click("SearchCity");AwaitWidget(()=>!w.Lookup.Busy);s.Layout();
                Check(queries==1&&s.Find("CityResult7")!=null&&w.City.Name=="广州","geocoding is explicit, bounded and does not silently select a city");
                s.Click("CityResult0");
                Check(w.City.Name=="北京"&&downloads==0,"offscreen preview does not activate the forecast scheduler");
                feed.SetActive(true);feed.Update();AwaitWidget(()=>!feed.Busy);s.Layout();
                var days=(UniformGrid)s.Find("WeatherForecast");
                Check(days.Children.Count==3&&((TextBlock)s.Find("CurrentTemperature")).Text=="18°"&&
                    ((TextBlock)s.Find("WeatherStamp")).Text.Contains("14:30"),"weather card displays three days, degrees and local data time");
                s.Click("WeatherF");
                Check(((TextBlock)s.Find("CurrentTemperature")).Text=="64°"&&downloads==1,"unit changes reuse the same values offline");
                s.Click("WeatherC");
                foreach(int theme in UI.ThemeOrder){
                    s.H.P.Theme=theme;UI.ApplyLook(s.H.P);s.Go("桌面组件");
                    var forecasts=(UniformGrid)s.Find("WeatherForecast");
                    var bottom=s.Find("WeatherSource").TransformToAncestor(s.Root).Transform(new Point(0,23));
                    Check(s.W.Fits&&forecasts.ActualHeight>=60&&forecasts.ActualWidth>=270&&
                        s.Find("CurrentTemperature").ActualHeight>35&&bottom.Y<s.Root.ActualHeight,
                        "weather, temperature, attribution and forecast fit theme "+theme);
                }
                now=now.AddMinutes(33);feed.Fetch=(city,token)=>null;feed.Update();AwaitWidget(()=>!feed.Busy);s.Layout();
                Check(((TextBlock)s.Find("WeatherStamp")).Text.Contains("旧数据")&&s.Find("WeatherForecast")!=null,
                    "offline preview labels old values and avoids relative day labels");
                s.Click("ClearWeatherCity");
                Check(w.City==null&&feed.Report==null&&s.Find("WeatherForecast")==null&&s.Find("PickWeatherCity")!=null,
                    "clearing a city removes the forecast from the view and model");
                s.Click("WeatherLocation");s.Click("CancelCity");s.Click("ShowWidget_weather");
                Check(!w.Enabled&&!feed.Active&&!w.Lookup.Busy&&s.Find("WeatherPicker")==null,
                    "cancelling and disabling release both forecast and search");
            }
        }
        // The live check is opt-in. The regular suite never requests network access.
        static void WeatherLive(){
            using(var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(26)))
            using(var s=new WidgetScene()){
                var places=OpenMeteo.Search("北京",deadline.Token);
                var city=places.FirstOrDefault(x=>x.Key==WeatherCity.Popular()[0].Key);
                Check(city!=null,"live geocoding identifies the public Beijing test city");
                string payload=OpenMeteo.Forecast(city,deadline.Token);
                var report=OpenMeteo.Parse(payload,DateTime.UtcNow);
                Check(report.Days.Length==3&&report.Offset==TimeSpan.FromHours(8)&&report.Days[0].Date==report.LocalTime.Date,
                    "live HTTPS forecast supplies city time, metric conditions and three aligned dates");
                var w=s.H.Widgets.Weather;
                w.Choose(city);w.Edit(x=>x.Enabled=true);
                s.Go("桌面组件");s.Click("WidgetTab_weather");
                w.Feed.SetActive(true);w.Feed.Fetch=(c,t)=>payload;w.Feed.Update();
                AwaitWidget(()=>!w.Feed.Busy);s.Layout();
                Check(s.Find("CurrentTemperature")!=null&&s.Find("WeatherForecast")!=null,"real provider payload renders in the interactive WPF preview");
                Console.WriteLine("Weather sample city="+city.Name+" local data time="+report.LocalTime.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture));
                render=true;Directory.CreateDirectory(target);s.Capture("widgets-weather-live");
            }
        }
    }
}
