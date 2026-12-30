using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Xingyu {
    sealed partial class AudioSpectrum {
        internal bool Released(int timeout){return worker.Join(timeout)&&!Connected&&Levels==Silent;}
    }
    // Optional live, read-only probe. No title, artwork, session ID, sound or
    // user profile is written. Does not call any transport or global action.
    static class MediaSoak {
        [MTAThread]public static int Main(string[] args){
            int seconds;
            if(args.Length!=1||!Int32.TryParse(args[0],out seconds)||seconds<10||seconds>7200)return 2;
            Files.Data=Path.Combine(Path.GetTempPath(),"Xingyu-soak-"+Guid.NewGuid().ToString("N"));
            try{
                if(!Reopen())return 4;
                return Probe(seconds).GetAwaiter().GetResult();
            }
            catch(Exception error){Console.WriteLine("Probe failure "+error.GetType().Name);return 1;}
        }
        static bool Reopen(){
            // Close both during initialization and after real samples. Never
            // switch the user's endpoint, stop a player or change system volume.
            int arrived=0,released=0,verified=0;
            var clock=Stopwatch.StartNew();
            for(int i=0;i<32;i++){
                using(var detector=new WallpaperAudio()){
                    detector.Present();if(detector.Confirmed)verified++;
                }
                var audio=new AudioSpectrum(true);
                try{
                    if(i%2==0&&SpinWait.SpinUntil(()=>audio.MeterOnly,1500))arrived++;
                }finally{audio.Dispose();}
                if(audio.Released(2000))released++;
            }
            Console.WriteLine("Reopen sample={0}/16, released={1}/32, verified wallpaper={2}/32, elapsed={3}ms",
                arrived,released,verified,clock.ElapsedMilliseconds);
            return arrived==16&&released==32;
        }
        static async Task<int> Probe(int seconds){
            var clock=Stopwatch.StartNew();
            var feed=new IslandMedia();
            int reads=0,failed=0,signals=0,playing=0,connected=0,wallpaper=0,cycles=0;
            using(var process=Process.GetCurrentProcess())
            using(var detector=new WallpaperAudio())
            using(var audio=new AudioSpectrum(true)){
                try{
                    long next=0;
                    double nextRead=0;
                    Console.WriteLine("pid={0} logical={1}",process.Id,Environment.ProcessorCount);
                    Console.WriteLine("seconds,cpu_ms,ws_mib,private_mib,managed_mib,handles,threads,reads,failures,playing,wallpaper,meter,signal,samples");
                    while(true){
                        if(clock.Elapsed.TotalSeconds>=nextRead||feed.ChangedSinceRead){
                            try{
                                var track=await feed.Read().ConfigureAwait(false);
                                if(track!=null&&track.Playing)playing++;
                            }catch{failed++;}
                            reads++;nextRead=clock.Elapsed.TotalSeconds+2.85;
                        }
                        if(audio.Connected&&audio.MeterOnly)connected++;
                        if(audio.Levels.Any(x=>x>.005))signals++;
                        detector.Present();if(detector.Confirmed)wallpaper++;
                        cycles++;
                        if(clock.ElapsedMilliseconds>=next||clock.Elapsed.TotalSeconds>=seconds){
                            process.Refresh();
                            Console.WriteLine(String.Format(CultureInfo.InvariantCulture,
                                "{0:F2},{1:F2},{2:F2},{3:F2},{4:F2},{5},{6},{7},{8},{9},{10},{11},{12},{13}",
                                clock.Elapsed.TotalSeconds,process.TotalProcessorTime.TotalMilliseconds,
                                process.WorkingSet64/1048576d,process.PrivateMemorySize64/1048576d,GC.GetTotalMemory(false)/1048576d,
                                process.HandleCount,process.Threads.Count,reads,failed,playing,wallpaper,connected,signals,cycles));
                            next+=15000;
                            if(clock.Elapsed.TotalSeconds>=seconds)break;
                        }
                        await Task.Delay(1000).ConfigureAwait(false);
                    }
                }finally{feed.Clear();}
            }
            return failed==0&&connected>0?0:3;
        }
    }
}
