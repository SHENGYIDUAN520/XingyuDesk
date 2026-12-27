using System;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Reflection;
using System.Windows.Threading;
namespace Xingyu {
    static class Icons {
        [StructLayout(LayoutKind.Sequential)]
        struct SizePair { public int X,Y; public SizePair(int s){X=Y=s;} }
        [ComImport,Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory {
            [PreserveSig]int GetImage(SizePair size,int flags,out IntPtr bitmap);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]
        static extern int SHCreateItemFromParsingName(string name,IntPtr bind,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IShellItemImageFactory factory);
        [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint PrivateExtractIcons(string path,int index,int width,int height,IntPtr[] handles,uint[] ids,uint count,uint flags);
        [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
        static BitmapSource mark;
        public static BitmapSource Logo {
            get{
                if(mark==null){
                    using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Mark.png")){
                        var decoder=new PngBitmapDecoder(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                        mark=decoder.Frames[0];mark.Freeze();
                    }
                }
                return mark;
            }
        }
        public static BitmapSource Load(string icon) {
            if(String.IsNullOrWhiteSpace(icon))return null;
            if(icon.EndsWith(".ico",StringComparison.OrdinalIgnoreCase))try{
                using(var s=new FileStream(icon,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    var ico=new IconBitmapDecoder(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    var best=ico.Frames.OrderByDescending(x=>x.PixelWidth).ThenByDescending(x=>x.Format.BitsPerPixel).FirstOrDefault();
                    if(best!=null){best.Freeze();return best;}
                }
            }catch{}
            IntPtr handle=IntPtr.Zero;
            IShellItemImageFactory factory=null;
            try {
                Guid iid=typeof(IShellItemImageFactory).GUID;
                if(SHCreateItemFromParsingName(icon,IntPtr.Zero,ref iid,out factory)==0&&factory!=null&&factory.GetImage(new SizePair(80),5,out handle)==0&&handle!=IntPtr.Zero) {
                    var raw=Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                    int w=raw.PixelWidth,h=raw.PixelHeight;
                    if(w>0&&h>0&&w<=1024&&h<=1024&&raw.Format.BitsPerPixel==32) {
                        byte[] bytes=new byte[w*h*4];raw.CopyPixels(bytes,w*4,0);
                        bool alpha=false;
                        for(int i=3;i<bytes.Length;i+=4)if(bytes[i]>0){alpha=true;break;}
                        if(alpha) {
                            BitmapSource b=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,bytes,w*4);
                            if(w>112)b=new TransformedBitmap(b,new ScaleTransform(96d/w,96d/h));
                            b.Freeze();return b;
                        }
                    }
                    if(icon.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)) {raw.Freeze();return raw;}
                }
            }catch{}finally{
                if(handle!=IntPtr.Zero)DeleteObject(handle);Files.Release(factory);
            }
            if(Files.LocalPath(icon)&&File.Exists(icon)){
                var hs=new IntPtr[1];
                try{
                    if(PrivateExtractIcons(icon,0,64,64,hs,null,1,0)>0&&hs[0]!=IntPtr.Zero) {
                        var b=Imaging.CreateBitmapSourceFromHIcon(hs[0],Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());b.Freeze();return b;
                    }
                }catch{}finally{if(hs[0]!=IntPtr.Zero)DestroyIcon(hs[0]);}
            }
            return null;
        }
        // UI-thread LRU. Decoded art is bounded by both count and estimated pixel storage;
        // stale entries and failed reads age out even if an installer emits no file events.
        internal sealed class CacheStore {
            sealed class Record {
                public BitmapSource Source;
                public long Bytes;
                public DateTime Expires;
                public LinkedListNode<string> Node;
            }
            readonly Dictionary<string,Record> map=new Dictionary<string,Record>(StringComparer.OrdinalIgnoreCase);
            readonly LinkedList<string> order=new LinkedList<string>();
            readonly int capacity;
            readonly long budget;
            public long Bytes {get;private set;}
            public int Count {get{return map.Count;}}
            public CacheStore(int entries,long limit){capacity=entries;budget=limit;}
            public void Remove(string key){
                Record r;if(!map.TryGetValue(key,out r))return;
                map.Remove(key);order.Remove(r.Node);Bytes-=r.Bytes;
            }
            public void Trim(IEnumerable<string> keep,int limit){
                var set=new HashSet<string>(keep,StringComparer.OrdinalIgnoreCase);
                foreach(var k in map.Keys.ToArray())if(!set.Contains(k)||map[k].Expires<=DateTime.UtcNow)Remove(k);
                while(Count>limit&&order.Last!=null)Remove(order.Last.Value);
            }
            public bool TryGet(string key,out BitmapSource source){
                source=null;Record r;if(!map.TryGetValue(key,out r))return false;
                if(r.Expires<=DateTime.UtcNow){Remove(key);return false;}
                order.Remove(r.Node);order.AddFirst(r.Node);source=r.Source;return true;
            }
            public BitmapSource this[string key] {
                get{BitmapSource s;TryGet(key,out s);return s;}
                set{
                    Remove(key);
                    long size=value==null?32:Math.Max(4,value.Format.BitsPerPixel/8)*(long)value.PixelWidth*value.PixelHeight;
                    if(size>budget)return;
                    var r=new Record{Source=value,Bytes=size,Expires=DateTime.UtcNow.AddSeconds(value==null?40:900),Node=order.AddFirst(key)};
                    map[key]=r;Bytes+=size;
                    while((map.Count>capacity||Bytes>budget)&&order.Last!=null)Remove(order.Last.Value);
                }
            }
        }
        internal const int Capacity=160;
        public static readonly CacheStore Images=new CacheStore(Capacity,8L*1024*1024);
        static readonly HashSet<string> stale=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static void Invalidate(IEnumerable<string> paths){
            foreach(string path in paths){
                if(String.IsNullOrEmpty(path))continue;
                Images.Remove(path);
                if(queued.Contains(path))stale.Add(path);
            }
        }
        public static void Retain(IEnumerable<Entry> active,bool idle){
            Images.Trim(active.Select(x=>x.Icon),idle?36:Capacity);
            foreach(var key in update.Keys.ToArray()){
                update[key].RemoveAll(w=>!w.IsAlive);
                if(update[key].Count==0)update.Remove(key);
            }
        }
        static readonly HashSet<string> queued=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string,List<WeakReference>> update=new Dictionary<string,List<WeakReference>>(StringComparer.OrdinalIgnoreCase);
        static readonly Queue<string> jobs=new Queue<string>();
        static readonly AutoResetEvent ready=new AutoResetEvent(false);
        static bool started;
        public static bool Synchronous=false;
        public static Dispatcher UIThread;
        // Give dark transparent glyphs a porcelain tile, independent of vendor or file name.
        static BitmapSource OnDarkSurface(BitmapSource source) {
            if(source==null||source.PixelWidth>512||source.PixelHeight>512)return source;
            try{
                int w=source.PixelWidth,h=source.PixelHeight;
                var converted=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
                byte[] bytes=new byte[w*h*4];converted.CopyPixels(bytes,w*4,0);
                int solid=0,bright=0,clear=0;
                for(int i=0;i<bytes.Length;i+=4){
                    if(bytes[i+3]<48){clear++;continue;}
                    if(bytes[i+3]<150)continue;
                    solid++;
                    if(bytes[i+2]*.21+bytes[i+1]*.72+bytes[i]*.07>109)bright++;
                }
                if(solid==0||clear<w*h*.12||bright>solid*.26)return source;
                const int side=112;
                var v=new DrawingVisual();
                using(var d=v.RenderOpen()){
                    d.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(240,246,255)),null,new Rect(1,1,110,110),25,25);
                    double scale=84d/Math.Max(w,h);
                    d.DrawImage(source,new Rect((side-w*scale)/2,(side-h*scale)/2,w*scale,h*scale));
                }
                var image=new RenderTargetBitmap(side,side,96,96,PixelFormats.Pbgra32);
                image.Render(v);image.Freeze();return image;
            }catch{return source;}
        }
        public static Image For(Entry e,double size) {
            var image=Image(null,size);
            string icon=e.Icon??"";
            if(icon==""){image.Source=Logo;return image;}
            BitmapSource cached;
            if(Images.TryGet(icon,out cached)){image.Source=cached??Logo;return image;}
            if(Synchronous){Images[icon]=OnDarkSurface(Load(icon));image.Source=Images[icon]??Logo;return image;}
            image.Source=Logo;
            if(!update.ContainsKey(icon))update[icon]=new List<WeakReference>();
            if(update[icon].Count>=16)update[icon].RemoveAll(w=>!w.IsAlive||!(w.Target is Image));
            update[icon].Add(new WeakReference(image));
            Request(icon);
            return image;
        }
        public static Image Image(ImageSource source,double size){
            Image i=new Image {Width=size,Height=size,Source=source,Stretch=Stretch.Uniform,SnapsToDevicePixels=true};
            RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.HighQuality);return i;
        }
        public static void Request(string icon){
            BitmapSource readyImage;
            if(String.IsNullOrEmpty(icon)||Images.TryGet(icon,out readyImage)||queued.Contains(icon))return;
            if(queued.Count>=384){update.Remove(icon);return;}
            if(!started){
                started=true;UIThread=Dispatcher.CurrentDispatcher;var t=new Thread(LoadThread){IsBackground=true,Name="应用图标",Priority=ThreadPriority.BelowNormal};
                t.SetApartmentState(ApartmentState.STA);t.Start();
            }
            queued.Add(icon);
            lock(jobs)jobs.Enqueue(icon);
            ready.Set();
        }
        static void LoadThread(){
            while(true){
                string key=null;
                lock(jobs)if(jobs.Count>0)key=jobs.Dequeue();
                if(key==null){ready.WaitOne();continue;}
                BitmapSource icon=null;
                try{
                    if(Files.LocalPath(key)||(key.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase)&&Catalog.AppId(key.Substring(17))))
                        icon=Load(key);
                    if(icon!=null&&Math.Max(icon.PixelWidth,icon.PixelHeight)>128){
                        double scale=112d/Math.Max(icon.PixelWidth,icon.PixelHeight);
                        icon=new TransformedBitmap(icon,new ScaleTransform(scale,scale));icon.Freeze();
                    }
                }catch(Exception ex){Files.Log("读取图标",ex);icon=null;}
                if(UIThread.HasShutdownStarted)return;
                UIThread.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                    queued.Remove(key);
                    if(stale.Remove(key)){Request(key);return;}
                    icon=OnDarkSurface(icon);Images[key]=icon;
                    List<WeakReference> refs;
                    if(update.TryGetValue(key,out refs)){
                        foreach(var r in refs){var target=r.Target as Image;if(target!=null)target.Source=icon??Logo;}
                        update.Remove(key);
                    }
                }));
            }
        }
    }
}
