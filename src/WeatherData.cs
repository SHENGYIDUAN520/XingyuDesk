using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace Xingyu {
    public sealed class WeatherCity {
        public string Name="",Region="";
        public double Latitude=999,Longitude=999;
        internal static bool ValidText(string value,int max){
            return value!=null&&value.Length<=max&&!value.Any(c=>Char.IsControl(c)||
                c=='\u2028'||c=='\u2029'||c>='\u202a'&&c<='\u202e'||c>='\u2066'&&c<='\u2069');
        }
        internal static WeatherCity Validate(WeatherCity city){
            if(city==null||!ValidText(city.Name,70)||String.IsNullOrWhiteSpace(city.Name)||
                !ValidText(city.Region,145)||!(Math.Abs(city.Latitude)<=90)||!(Math.Abs(city.Longitude)<=180))return null;
            city.Name=city.Name.Trim();city.Region=city.Region.Trim();
            // Request a city forecast only. Keep two decimal places even when a locator returns more.
            city.Latitude=Math.Round(city.Latitude,2);city.Longitude=Math.Round(city.Longitude,2);
            return city;
        }
        internal string Key {get{return Format(Latitude)+","+Format(Longitude);}}
        internal static string Format(double coordinate){return coordinate.ToString("0.00",CultureInfo.InvariantCulture);}
        internal string Label {get{return Region==""?Name:Name+"  ·  "+Region;}}
        internal static bool Same(WeatherCity a,WeatherCity b){
            return a==b||a!=null&&b!=null&&a.Latitude==b.Latitude&&a.Longitude==b.Longitude&&a.Name==b.Name&&a.Region==b.Region;
        }
        static WeatherCity Known(string name,string area,double lat,double lon){
            return new WeatherCity{Name=name,Region=area+" · 中国",Latitude=lat,Longitude=lon};
        }
        // Rounded city centres from GeoNames via Open-Meteo. No IP, GPS or OS location lookup.
        internal static WeatherCity[] Popular(){
            return new[]{Known("北京","北京市",39.91,116.40),Known("上海","上海市",31.22,121.46),
                Known("广州","广东",23.12,113.25),Known("深圳","广东",22.55,114.07),
                Known("杭州","浙江",30.29,120.16),Known("成都","四川",30.67,104.07),
                Known("武汉","湖北",30.58,114.27),Known("重庆","重庆市",29.56,106.56)};
        }
    }

    sealed class WeatherDay {
        internal DateTime Date;
        internal int Code;
        internal double Low,High;
        internal int? Rain;
    }
    sealed class WeatherReport {
        internal DateTime ReceivedUtc,LocalTime;
        internal TimeSpan Offset;
        internal double Temperature,Feels,Wind;
        internal int Humidity,Code;
        internal bool Daylight;
        internal WeatherDay[] Days;
        internal DateTime NextUpdate {
            get{
                var halfHour=ReceivedUtc.AddMinutes(30);
                var midnight=DateTime.SpecifyKind(LocalTime.Date.AddDays(1)-Offset,DateTimeKind.Utc);
                return midnight>ReceivedUtc&&midnight<halfHour?midnight:halfHour;
            }
        }
        internal static string Description(int code){
            switch(code){
                case 0:return "晴";case 1:return "少云";case 2:return "多云";case 3:return "阴";
                case 45:return "雾";case 48:return "雾凇";
                case 51:case 53:case 55:return "毛毛雨";case 56:case 57:case 66:case 67:return "冻雨";
                case 61:return "小雨";case 63:return "中雨";case 65:return "大雨";
                case 71:return "小雪";case 73:return "中雪";case 75:return "大雪";case 77:return "米雪";
                case 80:case 81:return "阵雨";case 82:return "强阵雨";case 85:case 86:return "阵雪";
                case 95:return "雷雨";case 96:case 99:return "雷雨冰雹";
                default:return "未知天气";
            }
        }
        internal static string Degrees(double celsius,bool fahrenheit){
            return Math.Round(fahrenheit?celsius*1.8+32:celsius,MidpointRounding.AwayFromZero)
                .ToString("0",CultureInfo.InvariantCulture)+"°";
        }
    }

    // Open-Meteo forecast and geocoding. The UI never supplies an address or request parameters.
    static class OpenMeteo {
        internal const int MaxBytes=64*1024;
        internal const string Site="https://open-meteo.com/",GeoNames="https://www.geonames.org/",
            License="https://creativecommons.org/licenses/by/4.0/";
        static string Get(string url,CancellationToken token){
            token.ThrowIfCancellationRequested();
            // Match ReleaseChecker on the legacy Framework runtime. Keep Windows certificate validation.
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.Method="GET";request.AllowAutoRedirect=false;request.UseDefaultCredentials=false;
            request.KeepAlive=false;request.Accept="application/json";request.UserAgent="XingyuDesk-Weather/"+Files.Version;
            request.Timeout=10000;request.ReadWriteTimeout=6000;
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(token.Register(request.Abort))
            using(var response=(HttpWebResponse)request.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>MaxBytes)throw new InvalidDataException();
                using(var body=response.GetResponseStream())
                using(var buffer=new MemoryStream()){
                    int count;var block=new byte[4096];
                    while((count=body.Read(block,0,block.Length))!=0){
                        token.ThrowIfCancellationRequested();
                        if(count+buffer.Length>MaxBytes)throw new InvalidDataException();
                        buffer.Write(block,0,count);
                    }
                    return new UTF8Encoding(false,true).GetString(buffer.ToArray());
                }
            }
        }
        internal static string ForecastUrl(WeatherCity city){
            return "https://api.open-meteo.com/v1/forecast?latitude="+WeatherCity.Format(city.Latitude)+
                "&longitude="+WeatherCity.Format(city.Longitude)+
                "&current=temperature_2m,apparent_temperature,relative_humidity_2m,is_day,weather_code,wind_speed_10m"+
                "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max"+
                "&timezone=auto&forecast_days=3&wind_speed_unit=ms";
        }
        internal static string Forecast(WeatherCity city,CancellationToken token){return Get(ForecastUrl(city),token);}
        internal static string SearchUrl(string query){
            if(!WeatherCity.ValidText(query,60)||query.Trim().Length<2)throw new ArgumentException();
            return "https://geocoding-api.open-meteo.com/v1/search?name="+Uri.EscapeDataString(query.Trim())+
                "&count=8&language=zh&format=json";
        }
        internal static WeatherCity[] Search(string query,CancellationToken token){
            return ParseCities(Get(SearchUrl(query),token));
        }
        static Dictionary<string,object> ObjectData(string payload){
            if(String.IsNullOrWhiteSpace(payload)||payload.Length>MaxBytes)throw new InvalidDataException();
            var data=Json.Read<Dictionary<string,object>>(payload);
            if(data==null||data.ContainsKey("error"))throw new InvalidDataException();
            return data;
        }
        static double Number(object value,double min,double max){
            if(!(value is int||value is double||value is decimal||value is long))throw new InvalidDataException();
            double n=Convert.ToDouble(value,CultureInfo.InvariantCulture);
            if(!(n>=min&&n<=max))throw new InvalidDataException();
            return n;
        }
        static int Whole(object value,int min,int max){
            double number=Number(value,min,max);
            if((int)number!=number)throw new InvalidDataException();
            return (int)number;
        }
        static string Text(Dictionary<string,object> row,string key){
            object value;return row.TryGetValue(key,out value)?value as string??"":"";
        }
        internal static WeatherCity[] ParseCities(string payload){
            var root=ObjectData(payload);
            if(!root.ContainsKey("results"))return new WeatherCity[0];
            var rows=root["results"] as IList;
            if(rows==null||rows.Count>100)throw new InvalidDataException();
            var results=new List<WeatherCity>();
            foreach(var row in rows.OfType<Dictionary<string,object>>()){
                if(!row.ContainsKey("latitude")||!row.ContainsKey("longitude"))continue;
                try{
                    var region=new[]{Text(row,"admin1"),Text(row,"country")}.Where(s=>s!="").Distinct();
                    var place=WeatherCity.Validate(new WeatherCity{Name=Text(row,"name"),Region=String.Join(" · ",region),
                        Latitude=Number(row["latitude"],-90,90),Longitude=Number(row["longitude"],-180,180)});
                    if(place!=null&&!results.Any(x=>x.Key==place.Key))results.Add(place);
                }catch(InvalidDataException){}
                if(results.Count>=8)break;
            }
            return results.ToArray();
        }
        static DateTime ParseTime(object value,string format){
            DateTime date;
            if(!DateTime.TryParseExact(value as string,format,CultureInfo.InvariantCulture,DateTimeStyles.None,out date))
                throw new InvalidDataException();
            return date;
        }
        static IList Values(Dictionary<string,object> daily,string key){
            object data;
            var values=daily.TryGetValue(key,out data)?data as IList:null;
            if(values==null||values.Count!=3)throw new InvalidDataException();
            return values;
        }
        internal static WeatherReport Parse(string payload,DateTime utc){
            var root=ObjectData(payload);
            var current=(Dictionary<string,object>)root["current"];
            var daily=(Dictionary<string,object>)root["daily"];
            var units=(Dictionary<string,object>)root["current_units"];
            if(Text(units,"temperature_2m")!="°C"||Text(units,"wind_speed_10m")!="m/s")throw new InvalidDataException();
            var r=new WeatherReport{
                ReceivedUtc=utc,
                Offset=TimeSpan.FromSeconds(Whole(root["utc_offset_seconds"],-43200,50400)),
                LocalTime=ParseTime(current["time"],"yyyy-MM-dd'T'HH:mm"),
                Temperature=Number(current["temperature_2m"],-100,70),
                Feels=Number(current["apparent_temperature"],-150,120),
                Humidity=Whole(current["relative_humidity_2m"],0,100),
                Wind=Number(current["wind_speed_10m"],0,150),
                Code=Whole(current["weather_code"],0,99),
                Daylight=Whole(current["is_day"],0,1)==1,
                Days=new WeatherDay[3]
            };
            var age=utc-(r.LocalTime-r.Offset);
            if(age.TotalMinutes>120||age.TotalMinutes< -15)throw new InvalidDataException();
            var times=Values(daily,"time");var codes=Values(daily,"weather_code");
            var max=Values(daily,"temperature_2m_max");var min=Values(daily,"temperature_2m_min");
            var rain=daily.ContainsKey("precipitation_probability_max")?Values(daily,"precipitation_probability_max"):new object[3];
            for(int i=0;i<3;i++){
                var d=new WeatherDay{Date=ParseTime(times[i],"yyyy-MM-dd"),Code=Whole(codes[i],0,99),
                    Low=Number(min[i],-100,70),High=Number(max[i],-100,70),
                    Rain=rain[i]==null?(int?)null:Whole(rain[i],0,100)};
                if(d.Date!=r.LocalTime.Date.AddDays(i)||d.High<d.Low)throw new InvalidDataException();
                r.Days[i]=d;
            }
            return r;
        }
    }
}
