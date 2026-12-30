using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Xingyu {
    // In-memory mono spectrum. No audio file, microphone, network or playback.
    sealed class SpectrumAnalyzer {
        internal const int Bands=48, Size=4096;
        readonly double[] ring=new double[Size], re=new double[Size], im=new double[Size], window=new double[Size];
        int write,count;
        public SpectrumAnalyzer(){for(int n=0;n<Size;n++)window[n]=.5-.5*Math.Cos(2*Math.PI*n/(Size-1));}
        public void Add(double value){ring[write]=Math.Max(-1,Math.Min(1,double.IsNaN(value)?0:value));write=(write+1)%Size;count=Math.Min(count+1,Size);}
        public void Clear(){Array.Clear(ring,0,ring.Length);write=count=0;}
        internal static double Edge(int n,int rate){return 45*Math.Pow(Math.Min(16000,rate*.46)/45.0,n/(double)Bands);}
        public double[] Measure(int rate){
            var result=new double[Bands];if(count<Size/2||rate<8000)return result;
            int start=(write-count+Size)%Size,offset=Size-count;
            for(int i=0;i<Size;i++){re[i]=(i<offset?0:ring[(start+i-offset)%Size])*window[i];im[i]=0;}
            for(int i=1,j=0;i<Size;i++){
                int bit=Size>>1;for(; (j&bit)!=0;bit>>=1)j^=bit;j^=bit;
                if(i<j){double t=re[i];re[i]=re[j];re[j]=t;}
            }
            for(int len=2;len<=Size;len<<=1){
                double a=-2*Math.PI/len,cr=Math.Cos(a),ci=Math.Sin(a);
                for(int i=0;i<Size;i+=len){
                    double wr=1,wi=0;
                    for(int j=0;j<len/2;j++){
                        int u=i+j,v=u+len/2;double x=re[v]*wr-im[v]*wi,y=re[v]*wi+im[v]*wr;
                        re[v]=re[u]-x;im[v]=im[u]-y;re[u]+=x;im[u]+=y;
                        double t=wr*cr-wi*ci;wi=wr*ci+wi*cr;wr=t;
                    }
                }
            }
            for(int n=0;n<Bands;n++){
                int lo=Math.Max(1,(int)Math.Floor(Edge(n,rate)*Size/rate));
                int hi=Math.Min(Size/2-1,Math.Max(lo,(int)Math.Ceiling(Edge(n+1,rate)*Size/rate)-1));
                double maximum=0;
                for(int k=lo;k<=hi;k++)maximum=Math.Max(maximum,Math.Sqrt(re[k]*re[k]+im[k]*im[k])*4/Size);
                // Logarithmic falloff gives quiet music a visible response; reject inaudible noise.
                result[n]=Math.Max(0,Math.Min(1,(20*Math.Log10(Math.Max(1e-7,maximum))+56)/50));
            }
            return result;
        }
    }
    sealed partial class AudioSpectrum:IDisposable {
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Devices {
            [PreserveSig]int EnumAudioEndpoints(int flow,uint mask,out IntPtr collection);
            [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out Device device);
        }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device {
            [PreserveSig]int Activate(ref Guid iid,uint clsctx,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object result);
            [PreserveSig]int OpenPropertyStore(uint access,out IntPtr store);
            [PreserveSig]int GetId(out IntPtr id);
        }
        [ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Client {
            [PreserveSig]int Initialize(int mode,uint flags,long duration,long period,IntPtr format,IntPtr session);
            [PreserveSig]int GetBufferSize(out uint frames);
            [PreserveSig]int GetStreamLatency(out long latency);
            [PreserveSig]int GetCurrentPadding(out uint frames);
            [PreserveSig]int IsFormatSupported(int mode,IntPtr format,out IntPtr closest);
            [PreserveSig]int GetMixFormat(out IntPtr format);
            [PreserveSig]int GetDevicePeriod(out long standard,out long minimum);
            [PreserveSig]int Start();
            [PreserveSig]int Stop();
            [PreserveSig]int Reset();
            [PreserveSig]int SetEventHandle(IntPtr h);
            [PreserveSig]int GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object result);
        }
        [ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Capture {
            [PreserveSig]int GetBuffer(out IntPtr data,out uint frames,out uint flags,out ulong devicePosition,out ulong time);
            [PreserveSig]int ReleaseBuffer(uint frames);
            [PreserveSig]int GetNextPacketSize(out uint frames);
        }
        // Read-only volume/mute query. The setter slots are never called.
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Volume {
            [PreserveSig]int Register(IntPtr callback);
            [PreserveSig]int Unregister(IntPtr callback);
            [PreserveSig]int ChannelCount(out uint channels);
            [PreserveSig]int SetMaster(float level,IntPtr context);
            [PreserveSig]int SetMasterScalar(float level,IntPtr context);
            [PreserveSig]int GetMaster(out float level);
            [PreserveSig]int GetMasterScalar(out float level);
            [PreserveSig]int SetChannel(uint channel,float level,IntPtr context);
            [PreserveSig]int SetChannelScalar(uint channel,float level,IntPtr context);
            [PreserveSig]int GetChannel(uint channel,out float level);
            [PreserveSig]int GetChannelScalar(uint channel,out float level);
            [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool muted,IntPtr context);
            [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
        }
        static readonly Guid EnumeratorId=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        static readonly double[] Silent=new double[SpectrumAnalyzer.Bands];
        volatile bool stop,connected;
        volatile double[] latest=Silent;
        readonly Thread worker;
        public bool Connected{get{return connected;}}
        internal bool WorkerReleased{get{return !worker.IsAlive;}}
        public double[] Levels{get{return latest;}}
        public AudioSpectrum(bool meterOnly=false,bool trueSpectrum=false){
            forceMeter=meterOnly;preferSpectrum=trueSpectrum;
            worker=new Thread(Work){IsBackground=true,Name="Audio spectrum",Priority=ThreadPriority.BelowNormal};
            worker.SetApartmentState(ApartmentState.MTA);worker.Start();
        }
        static void OK(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
        static void Release(object value){if(value!=null&&Marshal.IsComObject(value))try{Marshal.ReleaseComObject(value);}catch{}}
        static string Id(Device device){
            IntPtr p;OK(device.GetId(out p));try{return Marshal.PtrToStringUni(p);}finally{Marshal.FreeCoTaskMem(p);}
        }
        void Run(WallpaperAudio engine,bool meter){
            Devices devices=null;Device device=null;Client client=null;Capture capture=null;Volume volume=null;
            IntPtr format=IntPtr.Zero;bool started=false;
            SpectrumAnalyzer fft=null;byte[] packet=new byte[0];
            try{
                devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(EnumeratorId,true));
                OK(devices.GetDefaultAudioEndpoint(0,1,out device)); // render / multimedia
                string id=Id(device);object obj;Guid iid;
                try{iid=typeof(Volume).GUID;OK(device.Activate(ref iid,23,IntPtr.Zero,out obj));volume=(Volume)obj;}catch{}
                if(stop)return;
                if(meter){ReadPeaks(devices,device,id,volume,engine);return;}
                iid=typeof(Client).GUID;
                OK(device.Activate(ref iid,23,IntPtr.Zero,out obj));client=(Client)obj;
                OK(client.GetMixFormat(out format));
                int tag=Marshal.ReadInt16(format,0)&65535,channels=Marshal.ReadInt16(format,2)&65535,
                    rate=Marshal.ReadInt32(format,4),align=Marshal.ReadInt16(format,12)&65535,bits=Marshal.ReadInt16(format,14)&65535;
                if(tag==65534&&Marshal.ReadInt16(format,16)>=22)tag=Marshal.ReadInt32(format,24);
                int bytes=bits/8;
                if(channels<1||channels>32||rate<8000||rate>384000||align<channels*bytes||
                    !((tag==3&&bits==32)||(tag==1&&(bits==16||bits==24||bits==32||bits==8))))
                    throw new NotSupportedException("Unsupported playback format");
                // Shared playback endpoint, loopback, 100ms buffer. No input endpoint is opened.
                OK(client.Initialize(0,0x00020000,1000000,0,format,IntPtr.Zero));
                iid=typeof(Capture).GUID;OK(client.GetService(ref iid,out obj));capture=(Capture)obj;
                OK(client.Start());started=true;connected=true;
                fft=new SpectrumAnalyzer();
                var watch=System.Diagnostics.Stopwatch.StartNew();long last=-1000,nextDevice=1800;
                while(!stop){
                    uint ready;int drained=0;bool updated=false;
                    while(!stop&&drained++<128){
                        OK(capture.GetNextPacketSize(out ready));if(ready==0)break;
                        IntPtr data;uint frames,flags;ulong pos,time;
                        OK(capture.GetBuffer(out data,out frames,out flags,out pos,out time));
                        try{
                            if(frames==0)continue;
                            bool silent=(flags&2)!=0||data==IntPtr.Zero;
                            int total=checked((int)frames*align);
                            if(total>16*1024*1024)throw new InvalidOperationException("Audio packet too large");
                            if(!silent){if(packet.Length<total)packet=new byte[total];Marshal.Copy(data,packet,0,total);}
                            for(int n=0;n<(int)frames;n++){
                                double sample=0;
                                if(!silent){
                                    int first=n*align;
                                    for(int c=0;c<channels;c++)sample+=ReadSample(packet,first+c*bytes,tag,bits);
                                    sample/=channels;
                                }
                                fft.Add(sample);
                            }
                            last=watch.ElapsedMilliseconds;updated=true;
                        }finally{OK(capture.ReleaseBuffer(frames));}
                    }
                    if(watch.ElapsedMilliseconds-last>180){
                        if(latest!=Silent){fft.Clear();latest=Silent;}
                    }else if(updated)latest=Muted(volume)?Silent:fft.Measure(rate);
                    if(watch.ElapsedMilliseconds>=nextDevice){
                        nextDevice=watch.ElapsedMilliseconds+1800;
                        if((!preferSpectrum&&engine.Present())||EndpointChanged(devices,id))break;
                    }
                    Wait(updated?28:55);
                }
            }finally{
                Array.Clear(packet,0,packet.Length);if(fft!=null)fft.Clear();
                if(started)try{client.Stop();}catch{}
                if(format!=IntPtr.Zero)Marshal.FreeCoTaskMem(format);
                Release(capture);Release(volume);Release(client);Release(device);Release(devices);
            }
        }
        internal static double ReadSample(byte[] b,int offset,int tag,int bits){
            if(tag==3)return BitConverter.ToSingle(b,offset);
            if(bits==8)return (b[offset]-128)/128.0;
            if(bits==16)return BitConverter.ToInt16(b,offset)/32768.0;
            if(bits==32)return BitConverter.ToInt32(b,offset)/2147483648.0;
            int n=b[offset]|(b[offset+1]<<8)|(b[offset+2]<<16);if((n&0x800000)!=0)n|=unchecked((int)0xFF000000);
            return n/8388608.0;
        }
        public void Dispose(){lock(wake){stop=true;Monitor.PulseAll(wake);}connected=false;latest=Silent;}
    }
    // One lightweight drawing surface and cached vector brushes. No effects on a full-screen layer.
    sealed class AudioStrip:FrameworkElement,IDisposable {
        readonly double[] visual=new double[SpectrumAnalyzer.Bands],peak=new double[SpectrumAnalyzer.Bands],hold=new double[SpectrumAnalyzer.Bands];
        const int PaletteSteps=144;
        readonly Brush[] fill=new Brush[PaletteSteps],halo=new Brush[PaletteSteps],caps=new Brush[PaletteSteps];
        bool cycle;double phase;internal int PalettePhase{get{return (int)phase;}}
        readonly DispatcherTimer pulse=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(80)};
        readonly FramePacer smooth=new FramePacer();
        AudioSpectrum feed,retiring; bool alive,trueSpectrum; int style=-1; double sensitivity=1;
        public bool Connected{get{return feed!=null&&feed.Connected;}}
        internal bool MeterOnly{get{return feed!=null&&feed.MeterOnly;}}
        internal static bool Allowed(Prefs p,bool fullscreen,bool saving,bool motion){return p.AudioBars&&p.Quality>0&&p.MotionLevel<2&&!fullscreen&&!saving&&motion;}
        internal static double TopInset(bool enabled,int height){return enabled?Math.Max(28,Math.Max(18,Math.Min(80,height))+6):28;}
        public AudioStrip(){
            IsHitTestVisible=false;Focusable=false;Configure(0,100);
            pulse.Tick+=delegate{
                if(feed==null)StartFeedWhenReady();if(feed==null||smooth.Running)return;
                var levels=feed.Levels;
                bool sound=levels.Any(v=>v>=.025);
                int ms=sound?33:80;
                if(pulse.Interval.TotalMilliseconds!=ms)pulse.Interval=TimeSpan.FromMilliseconds(ms);
                if(sound&&Motion.Full&&Motion.Quality==EffectField.HighRefresh){
                    pulse.Stop();smooth.Start(Motion.RateFor(this),true);
                }else if(sound||visual.Any(v=>v>0)||peak.Any(v=>v>0))ShowLevels(levels,false,ms*.001,feed.MeterOnly);
            };
            smooth.Tick+=delegate(double dt){
                if(feed==null||!Motion.Full||Motion.Quality!=EffectField.HighRefresh){
                    smooth.Stop();if(feed!=null)pulse.Start();return;
                }
                ShowLevels(feed.Levels,false,dt,feed.MeterOnly);
                if(!visual.Any(v=>v>0)&&!peak.Any(v=>v>0)){smooth.Stop();pulse.Start();}
            };
        }
        // A color cycle moves within each style's own palette, not one shared rainbow.
        static readonly Color[][] palettes=new[]{
            new[]{"#B7F5FF","#66D8FF","#4D94F3","#B9DFFF","#EAFBFF","#83D9F2","#B7F5FF"}.Select(UI.Parse).ToArray(),
            new[]{"#4CFFD3","#58CDEB","#8C99FF","#DD8BFF","#8EE6F9","#4CFFD3"}.Select(UI.Parse).ToArray(),
            new[]{"#27DFFF","#356BFF","#B747FF","#FF337F","#FF8A29","#F4E947","#25E9A3","#27DFFF"}.Select(UI.Parse).ToArray()
        };
        static readonly Brush iceEdge=UI.Paint(Color.FromArgb(134,255,255,255));
        static Color Palette(int style,double fraction){
            var colors=palettes[Math.Max(0,Math.Min(2,style))];
            double t=Math.Max(0,Math.Min(1,fraction))*(colors.Length-1);
            int k=Math.Min(colors.Length-2,(int)t);
            return UI.Mix(colors[k],colors[k+1],t-k);
        }
        static Color Tone(int n,int style){return Palette(style,n/(double)(SpectrumAnalyzer.Bands-1));}
        internal static Color CycleTone(int n,int style){return Palette(style,(n%PaletteSteps+PaletteSteps)%PaletteSteps/(double)PaletteSteps);}
        public void Configure(int look,int gain,bool animateColors=false){
            sensitivity=Math.Max(0.5,Math.Min(2.0,gain/100d));
            look=Math.Max(0,Math.Min(2,look));if(look==style&&cycle==animateColors)return;
            style=look;cycle=animateColors;
            for(int n=0;n<(cycle?PaletteSteps:SpectrumAnalyzer.Bands);n++){
                Color c=cycle?CycleTone(n,style):Tone(n,style);
                var top=UI.Mix(c,Colors.White,style==0?.87:style==1?.38:.10);
                var bottom=style==0?UI.Mix(c,UI.Parse("#2867C6"),.38):style==2?UI.Mix(c,Colors.Black,.13):c;
                var brush=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(UI.Alpha(top,style==0?252:248),0),
                    new GradientStop(UI.Alpha(c,style==2?249:209),style==0?.24:.45),
                    new GradientStop(UI.Alpha(bottom,style==2?235:style==0?172:145),1)},new Point(.5,0),new Point(.5,1));
                brush.Freeze();fill[n]=brush;
                halo[n]=UI.Paint(UI.Alpha(c,style==2?39:style==0?13:24));
                caps[n]=UI.Paint(UI.Alpha(UI.Mix(c,Colors.White,style==0?.94:style==2?.16:.58),245));
            }
            InvalidateVisual();
        }
        void Clear(){Array.Clear(visual,0,visual.Length);Array.Clear(peak,0,peak.Length);Array.Clear(hold,0,hold.Length);InvalidateVisual();}
        void StartFeedWhenReady(){
            if(!alive||feed!=null)return;
            // Let the previous meter/capture release its COM endpoint first,
            // without blocking the UI or launching overlapping readers.
            if(retiring!=null){if(!retiring.WorkerReleased)return;retiring=null;}
            feed=new AudioSpectrum(false,trueSpectrum);
        }
        public void SetActive(bool enable,bool preferSpectrum=false){
            if(alive==enable&&(!enable||trueSpectrum==preferSpectrum))return;
            pulse.Stop();smooth.Stop();if(feed!=null){retiring=feed;feed.Dispose();feed=null;}
            alive=enable;trueSpectrum=preferSpectrum;Clear();
            if(enable){StartFeedWhenReady();pulse.Start();}
        }
        internal void FollowScreen(int hz){
            if(smooth.Running&&Motion.Full&&Motion.Quality==EffectField.HighRefresh)smooth.Start(hz,true);
        }
        internal double PeakAt(int n){return peak[n];}
        internal double CurrentAt(int n){return visual[n];}
        internal static double DisplayLevel(double raw,double sensitivity,bool meterOnly){
            if(Double.IsNaN(raw)||raw<.025)return 0;
            raw=Math.Min(1,raw);
            // Meter history carries sqrt(peak), not FFT bins. Strong music on
            // a boosted endpoint often peaks at .7-.99 continuously. Give it
            // a monotonic soft ceiling, even at 200% gain, without inventing
            // frequency detail or flattening all loud samples to the same 1.
            if(meterOnly)return 1-Math.Exp(-1.5*Math.Pow(raw,4)*sensitivity);
            return Math.Min(1,Math.Pow(raw,1.22)*sensitivity);
        }
        internal void ShowLevels(double[] levels,bool immediate=false,double elapsed=.033,bool meterOnly=false){
            bool changed=false;
            double steps=Math.Max(.001,Math.Min(.13,elapsed))/.033;
            double attack=1-Math.Pow(.28,steps),release=1-Math.Pow(.76,steps);
            for(int n=0;n<visual.Length;n++){
                double raw=n<levels.Length?Math.Max(0,Math.Min(1,levels[n])):0;
                double v=DisplayLevel(raw,sensitivity,meterOnly),old=visual[n],before=peak[n];
                visual[n]=immediate?v:old+(v-old)*(v>old?attack:release);
                // A small first rise at 240 Hz must accumulate instead of being
                // reset by the silence threshold on every frame.
                if(v==0&&visual[n]<.012)visual[n]=0;
                if(immediate){peak[n]=visual[n];hold[n]=0;}
                else if(visual[n]>=peak[n]){peak[n]=visual[n];hold[n]=.18;}
                else if(hold[n]>0)hold[n]-=.033*steps;
                else peak[n]=Math.Max(visual[n],peak[n]-.038*steps);
                if(peak[n]<.015)peak[n]=0;
                changed|=Math.Abs(old-visual[n])>.0002||Math.Abs(before-peak[n])>.0002||
                    (old>.025)!=(visual[n]>.025)||(before>.06)!=(peak[n]>.06);
            }
            // Do not spin the palette or render anything when the spectrum is silent.
            if(cycle&&!immediate&&(visual.Any(v=>v>=.025)||peak.Any(v=>v>=.025))){
                int previous=PalettePhase;phase=(phase+.85*steps)%PaletteSteps;changed|=previous!=PalettePhase;
            }
            if(changed||immediate)InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc){
            if(ActualWidth<8||ActualHeight<3||visual.All(v=>v<.025)&&peak.All(v=>v<.025))return;
            double pitch=ActualWidth/visual.Length,w=Math.Max(.7,pitch*(style==0?.44:style==2?.74:.62)),radius=Math.Min(w/2,style==0?1.2:3.3),hmax=Math.Max(1,ActualHeight-3);
            for(int n=0;n<visual.Length;n++){
                double v=visual[n],p=peak[n],x=(n+.5)*pitch-w/2;
                int colorIndex=cycle?(PalettePhase+n*PaletteSteps/visual.Length)%PaletteSteps:n;
                if(style==1){
                    double center=ActualHeight*.5, half=hmax*.5;
                    if(v>.025){double extend=Math.Max(.5,v*half);dc.DrawRoundedRectangle(halo[colorIndex],null,new Rect(x-1,center-extend-.6,w+2,2*extend+1.2),radius,radius);dc.DrawRoundedRectangle(fill[colorIndex],null,new Rect(x,center-extend,w,2*extend),radius,radius);}
                    if(p>.06){double q=p*half;dc.DrawRoundedRectangle(caps[colorIndex],null,new Rect(x,Math.Max(0,center-q-1.5),w,1.5),.75,.75);dc.DrawRoundedRectangle(caps[colorIndex],null,new Rect(x,Math.Min(ActualHeight-1.5,center+q),w,1.5),.75,.75);}
                }else{
                    if(v>.025){
                        double h=1+v*hmax,y=ActualHeight-h;
                        dc.DrawRoundedRectangle(halo[colorIndex],null,new Rect(x-.8,Math.Max(0,y-.8),w+1.6,ActualHeight-Math.Max(0,y-.8)),radius,radius);
                        dc.DrawRoundedRectangle(fill[colorIndex],null,new Rect(x,y,w,h),radius,radius);
                        if(style==0&&w>=2&&h>=5)dc.DrawRectangle(iceEdge,null,new Rect(x+.6,y+1,Math.Min(1,w*.24),h-2));
                    }
                    if(p>.06){double y=Math.Max(0,ActualHeight-2-p*hmax);dc.DrawRoundedRectangle(caps[colorIndex],null,new Rect(x,y,w,1.6),.8,.8);}
                }
            }
        }
        public void Dispose(){SetActive(false);}
    }
}
