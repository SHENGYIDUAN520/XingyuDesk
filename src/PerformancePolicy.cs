using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Xingyu {
    // Runtime-only budget. No saved density, theme, refresh, or global motion settings are changed.
    struct PerformanceBudget {
        public readonly int Frames,Density;
        public readonly string Label;
        public PerformanceBudget(int frames,int density,string label){Frames=frames;Density=density;Label=label;}
    }
    static class PerformancePolicy {
        public const int Smart=0,Visual=1,Eco=2;
        public static int Normalize(int mode){return mode>=Smart&&mode<=Eco?mode:Smart;}
        internal static bool FullQuality(int mode,bool desktop){return Normalize(mode)==Visual||desktop;}
        internal static uint IdleAge(uint now,uint last){return unchecked(now-last);}
        internal static PerformanceBudget Select(int mode,bool desktop,bool game,uint idle){
            mode=Normalize(mode);
            if(mode!=Visual&&game)return new PerformanceBudget(0,0,"游戏保护");
            if(mode==Visual)return new PerformanceBudget(240,100,"画质优先");
            if(!desktop)return new PerformanceBudget(mode==Eco?6:15,mode==Eco?20:35,"后台降载");
            if(idle>=300000)return new PerformanceBudget(mode==Eco?4:8,20,"深度闲置");
            if(idle>=45000)return new PerformanceBudget(mode==Eco?12:24,mode==Eco?28:45,"闲置节能");
            return new PerformanceBudget(mode==Eco?60:240,mode==Eco?65:100,mode==Eco?"节能模式":"桌面高刷");
        }
    }
    // Keep known windowed games protected through a short Alt+Tab transient.
    sealed class GameGrace {
        double until=-1;
        internal bool Active(int mode,bool game,double now){
            if(PerformancePolicy.Normalize(mode)==PerformancePolicy.Visual){until=-1;return false;}
            if(game){until=now+1.2;return true;}
            return now<until;
        }
    }
    // Only the foreground executable is queried, and only when its PID changes or
    // the short cache expires. No process inventory, title, or input history.
    sealed class ForegroundPerformance {
        [StructLayout(LayoutKind.Sequential)] struct LastInput {public uint Size,Tick;}
        [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastInput info);
        [DllImport("kernel32.dll")]static extern uint GetTickCount();
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint id);
        [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr handle,uint flags,StringBuilder path,ref uint count);
        [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
        static readonly uint SelfPid=CurrentId();
        static uint CurrentId(){using(var p=Process.GetCurrentProcess())return (uint)p.Id;}
        uint lastPid;
        Snapshot snapshot;
        double expires;
        bool previous;
        internal static uint IdleMilliseconds(){
            var info=new LastInput{Size=(uint)Marshal.SizeOf(typeof(LastInput))};
            try{return GetLastInputInfo(ref info)?PerformancePolicy.IdleAge(GetTickCount(),info.Tick):0;}
            catch{return 0;}
        }
        static bool Rooted(string path){
            try{return !String.IsNullOrWhiteSpace(path)&&Path.IsPathRooted(path)&&!String.Equals(Files.Norm(path),Files.Norm(Path.GetPathRoot(path)),StringComparison.Ordinal);}
            catch{return false;}
        }
        internal static bool IsGamePath(string path,Snapshot data,Prefs prefs){
            if(!Rooted(path)||data==null||prefs==null||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return false;
            var exe=Files.Norm(path);
            // An explicitly classified non-game executable takes precedence over a
            // nearby game folder. Launcher and utility entries remain ordinary apps.
            foreach(var entry in data.Entries){
                if(Rooted(entry.Exe)&&Files.Norm(entry.Exe)==exe)return entry.Game(prefs);
            }
            foreach(var entry in data.Entries){
                if(!entry.Game(prefs)||!Rooted(entry.Folder))continue;
                var folder=Files.Norm(entry.Folder);
                if(data.GameRoots.Exists(root=>Rooted(root)&&Files.Norm(root)==folder))continue;
                if(Files.Under(path,entry.Folder))return true;
            }
            return false;
        }
        internal bool Game(Snapshot data,Prefs prefs,double now){
            uint pid=0;
            try{var hwnd=GetForegroundWindow();if(hwnd!=IntPtr.Zero)GetWindowThreadProcessId(hwnd,out pid);}catch{}
            if(pid==0||pid==SelfPid)return false;
            if(pid==lastPid&&ReferenceEquals(data,snapshot)&&now<expires)return previous;
            lastPid=pid;snapshot=data;expires=now+4;previous=false;
            IntPtr handle=IntPtr.Zero;
            try{
                handle=OpenProcess(0x1000,false,pid); // PROCESS_QUERY_LIMITED_INFORMATION
                if(handle==IntPtr.Zero)return false;
                var path=new StringBuilder(32768);uint n=(uint)path.Capacity;
                previous=QueryFullProcessImageName(handle,0,path,ref n)&&IsGamePath(path.ToString(),data,prefs);
            }catch{}
            finally{if(handle!=IntPtr.Zero)CloseHandle(handle);}
            return previous;
        }
    }
}
