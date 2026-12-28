using System;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Threading;

namespace Xingyu {
    // Read only the official public GitHub latest-release redirect. No API token,
    // credentials, remote executable download, automatic installation or telemetry.
    sealed class ReleaseChecker:IDisposable {
        internal const string Home="https://github.com/SHENGYIDUAN520/XingyuDesk/releases/latest";
        static readonly Uri Endpoint=new Uri(Home);
        static readonly Regex StableTag=new Regex(@"^v?(\d{1,4}\.\d{1,4}\.\d{1,4})$",RegexOptions.CultureInvariant);
        readonly Hub hub;
        readonly Dispatcher dispatcher;
        readonly DispatcherTimer timer;
        bool disposed,busy;
        public bool Busy {get{return busy;}}
        public ReleaseChecker(Hub h){
            hub=h;dispatcher=Dispatcher.CurrentDispatcher;
            timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(12)};
            timer.Tick+=delegate{timer.Interval=TimeSpan.FromMinutes(30);Check(false);};
        }
        public void Start(){if(!disposed)timer.Start();}
        internal static string StableVersion(string value){
            var match=StableTag.Match(value??"");Version v;
            return match.Success&&Version.TryParse(match.Groups[1].Value,out v)?v.ToString(3):"";
        }
        internal static string RedirectVersion(string value){
            Uri uri;
            if(String.IsNullOrWhiteSpace(value)||!Uri.TryCreate(Endpoint,value,out uri))return "";
            if(uri.Scheme!="https"||!String.Equals(uri.Host,Endpoint.Host,StringComparison.OrdinalIgnoreCase)||
                uri.Port!=443||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!="")return "";
            const string prefix="/SHENGYIDUAN520/XingyuDesk/releases/tag/";
            if(!uri.AbsolutePath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return "";
            return StableVersion(uri.AbsolutePath.Substring(prefix.Length));
        }
        internal static bool Newer(string remote,string local){
            Version r,l;return Version.TryParse(StableVersion(remote),out r)&&Version.TryParse(StableVersion(local),out l)&&r>l;
        }
        internal static bool Due(long attempt,DateTime utc,bool manual){
            if(attempt<=0||attempt>utc.Ticks)return true;
            return utc.Ticks-attempt>=(manual?TimeSpan.FromSeconds(10):TimeSpan.FromDays(1)).Ticks;
        }
        internal static string QueryLatest(){
            // The website redirects /releases/latest to the public stable tag.
            // Deliberately do not follow the redirect and do not inspect HTML.
            // The legacy Framework compiler may default to obsolete TLS. Require TLS 1.2 in this process only; Windows trust validation stays intact.
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(Endpoint);
            request.Method="GET";request.AllowAutoRedirect=false;request.Timeout=8000;request.ReadWriteTimeout=5000;
            request.UserAgent="XingyuDesk-UpdateCheck/"+Files.Version;request.Accept="text/html";
            request.UseDefaultCredentials=false;request.KeepAlive=false;
            using(var response=(HttpWebResponse)request.GetResponse()){
                int code=(int)response.StatusCode;
                string latest=code>=300&&code<400?RedirectVersion(response.Headers["Location"]):"";
                if(latest=="")throw new InvalidOperationException("No verified stable release redirect.");
                return latest;
            }
        }
        public static string Status(Prefs p,bool checking){
            if(checking)return "正在后台检查 GitHub 正式版本…";
            string version=StableVersion(p.UpdateLatestVersion);
            string stamp=p.UpdateCheckedUtc>0&&p.UpdateCheckedUtc<=DateTime.MaxValue.Ticks?
                " · "+new DateTime(p.UpdateCheckedUtc,DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm"):"";
            if(p.UpdateCheckFailed)return "上次检查失败"+(version!=""?" · 上次确认 v"+version+stamp:"")+"，可手动重试";
            if(version=="")return "尚未检查 · 当前 v"+Files.Version;
            return (Newer(version,Files.Version)?"发现更新 v"+version:Newer(Files.Version,version)?"当前版本高于最新正式发布 v"+version:"已是最新版本 v"+Files.Version)+stamp;
        }
        public void Check(bool manual){
            if(disposed||hub.Ending||hub.Demo||(!manual&&!hub.P.AutoUpdateCheck))return;
            if(busy){if(manual)hub.Notice("正在检查更新，请稍候");return;}
            if(!Due(hub.P.UpdateAttemptUtc,DateTime.UtcNow,manual)){
                if(manual)hub.Notice(Status(hub.P,false));return;
            }
            busy=true;hub.P.UpdateAttemptUtc=DateTime.UtcNow.Ticks;hub.Save();hub.UpdateReleaseStatus();
            ThreadPool.QueueUserWorkItem(delegate{
                string result="";
                try{result=QueryLatest();}catch{} // Offline/rate-limit/invalid redirects never claim the app is current.
                if(dispatcher.HasShutdownStarted)return;
                try{dispatcher.BeginInvoke(new Action(delegate{Complete(result,manual);}));}catch(InvalidOperationException){}
            });
        }
        void Complete(string result,bool manual){
            if(disposed||hub.Ending)return;
            busy=false;
            result=StableVersion(result);
            hub.P.UpdateCheckFailed=result=="";
            bool notify=false;
            if(result!=""){
                hub.P.UpdateLatestVersion=result;hub.P.UpdateCheckedUtc=DateTime.UtcNow.Ticks;
                if(Newer(result,Files.Version)&&(manual||hub.P.AutoUpdateCheck)&&hub.P.UpdateNotifiedVersion!=result){
                    hub.P.UpdateNotifiedVersion=result;notify=true;
                }
            }
            hub.Save();hub.UpdateReleaseStatus();
            if(manual||notify)hub.Notice(result==""?"未能检查更新，请稍后重试":Status(hub.P,false)+(Newer(result,Files.Version)?" · 设置中查看发布":""));
        }
        public void Dispose(){disposed=true;timer.Stop();}
    }
}