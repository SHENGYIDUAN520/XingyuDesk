using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Xingyu {
    enum IslandCommand { Previous, Pause, Play, Next }

    // UI times are relative to the item. Windows expects absolute 100 ns ticks, and a
    // player may expose only a subrange of its timeline for seeking.
    struct IslandRange {
        public readonly long Start,End,First,Last;
        public IslandRange(long start,long end,long min,long max){
            Start=start;End=end;First=Math.Max(start,min);Last=Math.Min(end,max);
        }
        public bool Valid{get{return First<Last&&(decimal)End-Start<360000m*TimeSpan.TicksPerSecond;}}
        public double Seconds(long ticks){return (double)((decimal)ticks-Start)/TimeSpan.TicksPerSecond;}
        public bool Target(double seconds,out long ticks){
            ticks=0;
            if(!Valid||Double.IsNaN(seconds)||Double.IsInfinity(seconds))return false;
            double value=Math.Max(Seconds(First),Math.Min(Seconds(Last),seconds));
            ticks=Math.Max(First,Math.Min(Last,Start+(long)Math.Round(value*TimeSpan.TicksPerSecond)));
            return true;
        }
    }

    // Only this snapshot crosses to the UI. Nothing about the player goes to preferences,
    // the launch report, or the catalog. An action always belongs to its original session.
    sealed class IslandTrack {
        public bool Playing,CanPrevious,CanNext,CanPause,CanPlay;
        public string Title="",Artist="";
        public IslandSource[] Sources=Empty;
        public static readonly IslandSource[] Empty=new IslandSource[0];
        public IslandSource Source;
        public bool Manual;
        public string Player{get{return Source==null?"":Source.Name;}}
        public BitmapSource Cover;
        public double Position,Duration,Rate=1;
        public DateTimeOffset Updated;
        public Func<IslandCommand,Task<bool>> Send;
        public Func<long,Task<bool>> Seek;
        public IslandRange Range;
        public object Item=new object();
        public bool HasDuration{get{return Duration>0&&Duration<360000;}}
        public bool CanSeek{get{return Playing&&HasDuration&&Range.Valid&&Seek!=null;}}
        public bool SameItem(IslandTrack other){
            return other!=null&&ReferenceEquals(Item,other.Item)&&Range.Start==other.Range.Start&&Range.End==other.Range.End;
        }
        public bool Allows(IslandCommand command){
            switch(command){
                case IslandCommand.Previous:return Playing&&CanPrevious;
                case IslandCommand.Next:return Playing&&CanNext;
                case IslandCommand.Pause:return Playing&&CanPause;
                case IslandCommand.Play:return !Playing&&CanPlay;
                default:return false;
            }
        }
        public double Elapsed(DateTimeOffset now){
            if(!HasDuration||Double.IsInfinity(Position)||Double.IsNaN(Position))return 0;
            double value=Position;
            if(Playing&&Updated!=default(DateTimeOffset)&&Rate>0&&Rate<=32)
                value+=Math.Max(0,(now-Updated).TotalSeconds)*Rate;
            return Math.Min(Duration,Math.Max(0,value));
        }
        internal static string Clean(string value){
            if(String.IsNullOrWhiteSpace(value))return "";
            value=value.Trim();
            int length=Math.Min(256,value.Length);
            if(Char.IsHighSurrogate(value[length-1]))length--;
            return value.Substring(0,length).Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').Replace('\0',' ').Trim();
        }
    }

    interface IIslandMedia {
        Task<IslandTrack> Read();
        void Clear();
    }

    // The system WinMetadata files are split by namespace. Using IAsyncOperation directly
    // keeps the existing desktop compiler and avoids a Windows SDK / NuGet dependency.
    sealed class IslandMedia:IIslandMedia,IIslandSources {
        Manager manager;
        readonly Dictionary<Session,object> sessions=new Dictionary<Session,object>();
        object requested;
        int dirty=1;
        public bool ChangedSinceRead{get{return Volatile.Read(ref dirty)!=0;}}
        public void Choose(object key){
            Interlocked.Exchange(ref requested,key);Interlocked.Exchange(ref dirty,1);
        }
        void SessionsChanged(Manager sender,SessionsChangedEventArgs args){Interlocked.Exchange(ref dirty,1);}
        void CurrentChanged(Manager sender,CurrentSessionChangedEventArgs args){Interlocked.Exchange(ref dirty,1);}
        void PlaybackChanged(Session sender,PlaybackInfoChangedEventArgs args){Interlocked.Exchange(ref dirty,1);}
        Session cached;
        IslandTrack details;
        readonly Stopwatch clock=Stopwatch.StartNew();
        double expires;
        int revision,loaded;
        const uint CoverLimit=2*1024*1024;
        static async Task<BitmapSource> Thumbnail(IRandomAccessStreamReference thumbnail){
            if(thumbnail==null)return null;
            try{
                byte[] bytes;
                using(var stream=await WindowsRead.Result(thumbnail.OpenReadAsync()).ConfigureAwait(false)){
                    ulong size=stream.Size;
                    if(size==0||size>CoverLimit)return null;
                    using(var reader=new DataReader(stream.GetInputStreamAt(0))){
                        if(await WindowsRead.Result(reader.LoadAsync((uint)size)).ConfigureAwait(false)!=size)return null;
                        bytes=new byte[size];
                        reader.ReadBytes(bytes);
                    }
                }
                using(var input=new MemoryStream(bytes,false)){
                    var image=new BitmapImage();image.BeginInit();
                    image.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
                    image.StreamSource=input;image.CacheOption=BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth=160;image.DecodePixelHeight=160;
                    image.EndInit();image.Freeze();return image;
                }
            }catch{return null;}
        }
        // Prefer the current session for ties, but a paused browser must not mask music.
        internal static int Rank(bool current,bool playing,bool resumable,bool music=false){
            return playing?(current?4:3)+(music?2:0):resumable?(current?2:1):0;
        }
        bool IsLive(Session target){
            // Never dispatch through global media keys or a default audio endpoint.
            var m=manager;
            if(m==null||IslandSource.IsWallpaper(target.SourceAppUserModelId))return false;
            foreach(var s in m.GetSessions())if(s==target)return true;
            return false;
        }
        async Task<bool> Control(Session target,IslandCommand command){
            try{
                if(!IsLive(target))return false;
                var info=target.GetPlaybackInfo();
                bool active=info.PlaybackStatus==Status.Playing;
                var controls=info.Controls;
                switch(command){
                    case IslandCommand.Previous:return active&&controls.IsPreviousEnabled&&await WindowsRead.Result(target.TrySkipPreviousAsync());
                    case IslandCommand.Next:return active&&controls.IsNextEnabled&&await WindowsRead.Result(target.TrySkipNextAsync());
                    case IslandCommand.Pause:
                        if(!active)return false;
                        if(controls.IsPauseEnabled)return await WindowsRead.Result(target.TryPauseAsync());
                        return controls.IsPlayPauseToggleEnabled&&await WindowsRead.Result(target.TryTogglePlayPauseAsync());
                    case IslandCommand.Play:
                        if(info.PlaybackStatus!=Status.Paused)return false;
                        if(controls.IsPlayEnabled)return await WindowsRead.Result(target.TryPlayAsync());
                        return controls.IsPlayPauseToggleEnabled&&await WindowsRead.Result(target.TryTogglePlayPauseAsync());
                }
            }catch{}
            return false;
        }
        static IslandRange Bounds(GlobalSystemMediaTransportControlsSessionTimelineProperties timeline){
            return new IslandRange(timeline.StartTime.Ticks,timeline.EndTime.Ticks,
                timeline.MinSeekTime.Ticks,timeline.MaxSeekTime.Ticks);
        }
        async Task<bool> SeekTo(Session target,int version,IslandRange original,long ticks){
            try{
                if(version!=Volatile.Read(ref revision)||!IsLive(target))return false;
                var info=target.GetPlaybackInfo();
                if(info.PlaybackStatus!=Status.Playing||!info.Controls.IsPlaybackPositionEnabled)return false;
                var fresh=Bounds(target.GetTimelineProperties());
                if(!fresh.Valid||original.Start!=fresh.Start||original.End!=fresh.End||
                    ticks<fresh.First||ticks>fresh.Last||version!=Volatile.Read(ref revision))return false;
                return await WindowsRead.Result(target.TryChangePlaybackPositionAsync(ticks)).ConfigureAwait(false);
            }catch{return false;}
        }
        void Changed(Session sender,MediaPropertiesChangedEventArgs args){
            Interlocked.Increment(ref revision);Interlocked.Exchange(ref dirty,1);
        }
        void Watch(Session session){
            if(cached==session)return;
            Interlocked.Increment(ref revision);
            if(cached!=null)try{cached.MediaPropertiesChanged-=Changed;}catch{}
            cached=session;details=null;
            if(cached!=null)try{cached.MediaPropertiesChanged+=Changed;}catch{}
        }
        // Called on one background worker at a time, including the final detach.
        public void Clear(){
            Watch(null);
            foreach(var s in sessions.Keys)try{s.PlaybackInfoChanged-=PlaybackChanged;}catch{}
            sessions.Clear();
            if(manager!=null){
                try{manager.SessionsChanged-=SessionsChanged;}catch{}
                try{manager.CurrentSessionChanged-=CurrentChanged;}catch{}
            }
            manager=null;Choose(null);
        }
        public async Task<IslandTrack> Read(){
            try{
                Interlocked.Exchange(ref dirty,0);
                if(manager==null){
                    manager=await WindowsRead.Result(Manager.RequestAsync()).ConfigureAwait(false);
                    try{manager.SessionsChanged+=SessionsChanged;}catch{}
                    try{manager.CurrentSessionChanged+=CurrentChanged;}catch{}
                }
                Session current=null;
                // The default can disappear between two calls, while the
                // other sessions remain perfectly usable.
                try{current=manager.GetCurrentSession();}catch{}
                var live=new List<Session>();
                var choices=new List<IslandSource>();
                var states=new List<GlobalSystemMediaTransportControlsSessionPlaybackInfo>();
                foreach(var session in manager.GetSessions()){
                    try{
                        string id=session.SourceAppUserModelId;
                        if(String.IsNullOrEmpty(id)||IslandSource.IsWallpaper(id)||live.Contains(session))continue;
                        var candidate=session.GetPlaybackInfo();
                        bool active=candidate.PlaybackStatus==Status.Playing;
                        if(!active&&candidate.PlaybackStatus!=Status.Paused)continue;
                        var flags=candidate.Controls;
                        bool resume=!active&&(flags.IsPlayEnabled||flags.IsPlayPauseToggleEnabled);
                        object key;
                        if(!sessions.TryGetValue(session,out key)){
                            sessions.Add(session,key=new object());
                            try{session.PlaybackInfoChanged+=PlaybackChanged;}catch{}
                        }
                        string label=IslandSource.Display(id);
                        bool music=candidate.PlaybackType==Windows.Media.MediaPlaybackType.Music||
                            label=="QQ 音乐"||label=="酷狗音乐"||label=="网易云音乐"||label=="Spotify"||label=="Apple Music";
                        choices.Add(new IslandSource(key,label,active,resume,session==current,music));
                        live.Add(session);states.Add(candidate);
                    }catch{} // A closing player must not obscure the other sessions.
                }
                foreach(var s in new List<Session>(sessions.Keys)){
                    if(live.Contains(s))continue;
                    try{s.PlaybackInfoChanged-=PlaybackChanged;}catch{}
                    sessions.Remove(s);
                }
                object pin=Volatile.Read(ref requested);
                int index=IslandSource.Pick(choices,pin);
                bool manual=pin!=null&&index>=0&&ReferenceEquals(choices[index].Key,pin);
                if(pin!=null&&!manual)Interlocked.CompareExchange(ref requested,null,pin);
                if(index<0){
                    Watch(null);
                    return choices.Count==0?null:new IslandTrack{Sources=choices.ToArray()};
                }
                Session selected=live[index];
                var info=states[index];var controls=info.Controls;
                bool playing=choices[index].Playing;
                Watch(playing?selected:null);
                var track=new IslandTrack{Playing=playing,CanPlay=choices[index].CanPlay,
                    CanPause=controls.IsPauseEnabled||controls.IsPlayPauseToggleEnabled,
                    CanPrevious=controls.IsPreviousEnabled,CanNext=controls.IsNextEnabled,
                    Source=choices[index],Sources=choices.ToArray(),Manual=manual,
                    Send=command=>Control(selected,command)};
                if(!playing)return track;
                int version=Volatile.Read(ref revision);
                try{
                    var timeline=selected.GetTimelineProperties();
                    track.Duration=(timeline.EndTime-timeline.StartTime).TotalSeconds;
                    track.Position=(timeline.Position-timeline.StartTime).TotalSeconds;
                    track.Rate=info.PlaybackRate??1;track.Updated=timeline.LastUpdatedTime;
                    if(controls.IsPlaybackPositionEnabled&&track.HasDuration){
                        var range=Bounds(timeline);
                        track.Range=range;
                        track.Seek=ticks=>SeekTo(selected,version,range,ticks);
                    }
                }catch{}
                if(details==null||version!=loaded||clock.Elapsed.TotalSeconds>=expires){
                    var next=new IslandTrack();
                    bool fresh=false;
                    try{
                        var meta=await WindowsRead.Result(selected.TryGetMediaPropertiesAsync()).ConfigureAwait(false);
                        next.Title=IslandTrack.Clean(meta.Title);
                        next.Artist=IslandTrack.Clean(meta.Artist);
                        if(next.Artist=="")next.Artist=IslandTrack.Clean(meta.AlbumArtist);
                        // Some players do not signal track changes. Recheck the
                        // text periodically without decoding identical art forever.
                        if(details!=null&&version==loaded&&details.Title==next.Title&&details.Artist==next.Artist){
                            next.Item=details.Item;
                            next.Cover=details.Cover;
                        }
                        if(next.Cover==null)next.Cover=await Thumbnail(meta.Thumbnail).ConfigureAwait(false);
                        fresh=true;
                    }catch{}
                    // A transient timeout on this exact item should not clear
                    // the cover or cancel a drag. Never reuse it after a change.
                    if(fresh||details==null||version!=loaded)details=next;
                    loaded=version;
                    expires=clock.Elapsed.TotalSeconds+(!fresh||details.Title==""?4:20);
                }
                track.Item=details.Item;track.Title=details.Title;track.Artist=details.Artist;track.Cover=details.Cover;
                if(version!=Volatile.Read(ref revision))track.Seek=null;
                return track;
            }catch{Clear();throw;}
        }
    }
}
