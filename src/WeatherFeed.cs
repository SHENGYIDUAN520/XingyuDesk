using System;
using System.IO;
using System.Threading;
using System.Windows.Threading;

namespace Xingyu {
    // One in-flight operation per slot. A cancelled city's late response cannot
    // publish into another city, even if the network stack ignored cancellation.
    sealed class WeatherJob<T> where T:class {
        readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
        CancellationTokenSource active;
        internal bool Busy {get{return active!=null;}}
        internal void Cancel(){
            var old=active;active=null;
            if(old!=null)try{old.Cancel();}catch(ObjectDisposedException){}
        }
        internal void Start(Func<CancellationToken,T> worker,Action<T> finish){
            Cancel();
            var job=active=new CancellationTokenSource(TimeSpan.FromSeconds(16));
            var token=job.Token;
            ThreadPool.QueueUserWorkItem(delegate{
                T value=null;
                try{token.ThrowIfCancellationRequested();value=worker(token);}catch{}
                if(dispatcher.HasShutdownStarted){job.Dispose();return;}
                try{
                    dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                        bool current=job==active;
                        if(current)active=null;
                        bool expired=token.IsCancellationRequested;
                        job.Dispose();
                        if(current)finish(expired?null:value);
                    }));
                }catch(InvalidOperationException){job.Dispose();}
            });
        }
    }
    sealed class WeatherFeed:IDisposable {
        sealed class Cache {
            public int Version {get;set;}
            public string City {get;set;}
            public long Utc {get;set;}
            public string Payload {get;set;}
        }
        sealed class Download {
            internal WeatherReport Report;
            internal string Payload;
        }
        readonly WeatherJob<Download> job=new WeatherJob<Download>();
        readonly string path;
        readonly Action changed;
        internal Func<WeatherCity,CancellationToken,string> Fetch;
        internal Func<DateTime> Now=()=>DateTime.UtcNow;
        internal WeatherCity City {get;private set;}
        internal WeatherReport Report {get;private set;}
        internal DateTime NextUtc {get;private set;}
        internal bool Active {get;private set;}
        internal bool Busy {get{return job.Busy;}}
        internal bool Failed {get{return failures!=0;}}
        internal bool Cached {get;private set;}
        int failures;
        bool disposed;
        DateTime attempted,previous;

        internal WeatherFeed(string cachePath,Func<WeatherCity,CancellationToken,string> fetch,Action refresh){
            path=cachePath;Fetch=fetch;changed=refresh;
        }
        WeatherReport ReadCache(){
            if(path==null||City==null)return null;
            try{
                string text=Files.Read(path,OpenMeteo.MaxBytes*3);
                if(text=="")return null;
                var saved=Json.Read<Cache>(text);
                if(saved.Version!=1||saved.City!=City.Key)return null;
                var received=new DateTime(saved.Utc,DateTimeKind.Utc);
                if(received>Now()||Now()-received>=TimeSpan.FromDays(1))return null;
                return OpenMeteo.Parse(saved.Payload,received);
            }catch{return null;}
        }
        void SaveCache(Download result){
            if(path==null)return;
            try{Files.Write(path,Json.Write(new Cache{Version=1,City=City.Key,Utc=result.Report.ReceivedUtc.Ticks,
                Payload=result.Payload}),false);}
            catch{} // A read-only cache must not hide a valid forecast from the user.
        }
        internal bool ClearCache(){
            if(path==null)return true;
            try{File.Delete(path);return true;}catch{return false;}
        }
        internal void Select(WeatherCity city){
            if(disposed||WeatherCity.Same(City,city))return;
            job.Cancel();
            City=city;attempted=DateTime.MinValue;failures=0;
            Report=ReadCache();Cached=Report!=null;
            NextUtc=Report==null?DateTime.MinValue:Report.NextUpdate;
        }
        internal void SetActive(bool active){
            if(disposed||Active==active)return;
            Active=active;
            if(!active&&Busy){
                job.Cancel();
                // A rapidly covered/uncovered desktop should not generate a burst of requests.
                NextUtc=attempted.AddSeconds(20);
            }
        }
        internal string Update(bool manual=false){
            if(disposed||!Active||City==null||Fetch==null)return "显示在桌面后自动更新";
            if(Busy)return "天气正在更新";
            var now=Now();
            if(previous-now>TimeSpan.FromMinutes(2)){
                attempted=NextUtc=DateTime.MinValue;
                if(Report!=null&&Report.ReceivedUtc>now)Report=null;
            }
            previous=now;
            if(Report!=null&&now-Report.ReceivedUtc>=TimeSpan.FromDays(1)){
                Report=null;Cached=false;changed();
            }
            if(!manual&&now<NextUtc)return "";
            if(manual&&now<attempted.AddMinutes(1))return "刚刚请求过天气，请稍后再试";
            var city=City;
            attempted=now;
            job.Start(token=>{
                string raw=Fetch(city,token);
                token.ThrowIfCancellationRequested();
                return new Download{Payload=raw,Report=OpenMeteo.Parse(raw,Now())};
            },result=>{
                if(disposed||!Active||!WeatherCity.Same(city,City))return;
                if(result==null){
                    failures=Math.Min(3,failures+1);
                    NextUtc=Now().AddMinutes(failures==1?5:failures==2?15:30);
                }else{
                    failures=0;Report=result.Report;Cached=false;
                    NextUtc=Report.NextUpdate;
                    SaveCache(result);
                }
                changed();
            });
            changed();return "";
        }
        public void Dispose(){disposed=true;Active=false;job.Cancel();}
    }
}
