using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Foundation;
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
    sealed class IslandMedia:IIslandMedia {
        Manager manager;
        Session cached;
        IslandTrack details;
        DateTime expires;
        int revision,loaded;
        const uint CoverLimit=2*1024*1024;
        static async Task<T> Result<T>(IAsyncOperation<T> operation){
            var promise=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed=delegate(IAsyncOperation<T> info,AsyncStatus state){
                try{promise.TrySetResult(info.GetResults());}
                catch(Exception e){promise.TrySetException(e);}
                finally{try{info.Close();}catch{}}
            };
            using(var timer=new CancellationTokenSource()){
                if(await Task.WhenAny(promise.Task,Task.Delay(2500,timer.Token)).ConfigureAwait(false)!=promise.Task){
                    promise.TrySetCanceled();
                    try{operation.Cancel();}catch{}
                    throw new TimeoutException();
                }
                timer.Cancel();
                return await promise.Task.ConfigureAwait(false);
            }
        }
        static async Task<BitmapSource> Thumbnail(IRandomAccessStreamReference thumbnail){
            if(thumbnail==null)return null;
            try{
                byte[] bytes;
                using(var stream=await Result(thumbnail.OpenReadAsync()).ConfigureAwait(false)){
                    ulong size=stream.Size;
                    if(size==0||size>CoverLimit)return null;
                    using(var reader=new DataReader(stream.GetInputStreamAt(0))){
                        if(await Result(reader.LoadAsync((uint)size)).ConfigureAwait(false)!=size)return null;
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
        static async Task<bool> Control(Session target,IslandCommand command){
            try{
                var info=target.GetPlaybackInfo();
                bool active=info.PlaybackStatus==Status.Playing;
                var controls=info.Controls;
                switch(command){
                    case IslandCommand.Previous:return active&&controls.IsPreviousEnabled&&await Result(target.TrySkipPreviousAsync());
                    case IslandCommand.Next:return active&&controls.IsNextEnabled&&await Result(target.TrySkipNextAsync());
                    case IslandCommand.Pause:
                        if(!active)return false;
                        if(controls.IsPauseEnabled)return await Result(target.TryPauseAsync());
                        return controls.IsPlayPauseToggleEnabled&&await Result(target.TryTogglePlayPauseAsync());
                    case IslandCommand.Play:
                        if(info.PlaybackStatus!=Status.Paused)return false;
                        if(controls.IsPlayEnabled)return await Result(target.TryPlayAsync());
                        return controls.IsPlayPauseToggleEnabled&&await Result(target.TryTogglePlayPauseAsync());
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
                if(version!=Volatile.Read(ref revision))return false;
                var info=target.GetPlaybackInfo();
                if(info.PlaybackStatus!=Status.Playing||!info.Controls.IsPlaybackPositionEnabled)return false;
                var fresh=Bounds(target.GetTimelineProperties());
                if(!fresh.Valid||original.Start!=fresh.Start||original.End!=fresh.End||
                    ticks<fresh.First||ticks>fresh.Last||version!=Volatile.Read(ref revision))return false;
                return await Result(target.TryChangePlaybackPositionAsync(ticks)).ConfigureAwait(false);
            }catch{return false;}
        }
        void Changed(Session sender,MediaPropertiesChangedEventArgs args){Interlocked.Increment(ref revision);}
        void Watch(Session session){
            if(cached==session)return;
            Interlocked.Increment(ref revision);
            if(cached!=null)try{cached.MediaPropertiesChanged-=Changed;}catch{}
            cached=session;details=null;
            if(cached!=null)try{cached.MediaPropertiesChanged+=Changed;}catch{}
        }
        // Called on one background worker at a time, including the final detach.
        public void Clear(){Watch(null);manager=null;}
        public async Task<IslandTrack> Read(){
            try{
                if(manager==null)manager=await Result(Manager.RequestAsync()).ConfigureAwait(false);
                var current=manager.GetCurrentSession();
                var sessions=new List<Session>();
                if(current!=null)sessions.Add(current);
                foreach(var other in manager.GetSessions())if(other!=current)sessions.Add(other);
                int best=0;Session selected=null;
                GlobalSystemMediaTransportControlsSessionPlaybackInfo info=null;
                foreach(var session in sessions){
                    try{
                        var candidate=session.GetPlaybackInfo();
                        var flags=candidate.Controls;
                        int rank=Rank(session==current,candidate.PlaybackStatus==Status.Playing,
                            candidate.PlaybackStatus==Status.Paused&&(flags.IsPlayEnabled||flags.IsPlayPauseToggleEnabled),
                            candidate.PlaybackType==Windows.Media.MediaPlaybackType.Music);
                        if(rank<=best)continue;
                        best=rank;selected=session;info=candidate;
                        if(rank==6)break;
                    }catch{} // A closing player must not obscure another session.
                }
                bool playing=best>=3;
                Watch(playing?selected:null);
                if(selected==null)return null;
                var controls=info.Controls;
                var track=new IslandTrack{Playing=playing,CanPlay=controls.IsPlayEnabled||controls.IsPlayPauseToggleEnabled,
                    CanPause=controls.IsPauseEnabled||controls.IsPlayPauseToggleEnabled,
                    CanPrevious=controls.IsPreviousEnabled,CanNext=controls.IsNextEnabled,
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
                if(details==null||version!=loaded||DateTime.UtcNow>=expires){
                    var next=new IslandTrack();
                    try{
                        var meta=await Result(selected.TryGetMediaPropertiesAsync()).ConfigureAwait(false);
                        next.Title=IslandTrack.Clean(meta.Title);
                        next.Artist=IslandTrack.Clean(meta.Artist);
                        if(next.Artist=="")next.Artist=IslandTrack.Clean(meta.AlbumArtist);
                        next.Cover=await Thumbnail(meta.Thumbnail).ConfigureAwait(false);
                    }catch{}
                    // Periodic artwork refreshes must not interrupt a drag on the same song.
                    if(details!=null&&version==loaded&&details.Title==next.Title&&details.Artist==next.Artist)
                        next.Item=details.Item;
                    details=next;loaded=version;
                    expires=DateTime.UtcNow.AddSeconds(next.Title==""?4:20);
                }
                track.Item=details.Item;track.Title=details.Title;track.Artist=details.Artist;track.Cover=details.Cover;
                if(version!=Volatile.Read(ref revision))track.Seek=null;
                return track;
            }catch{Clear();throw;}
        }
    }
}
