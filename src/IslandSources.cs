using System;
using System.Collections.Generic;

namespace Xingyu {
    // Session keys are opaque per-instance tokens. Two tabs or two instances
    // with the same application ID must never share a transport command.
    sealed class IslandSource {
        public readonly object Key;
        public readonly string Name;
        public readonly bool Playing,CanPlay,Current,Music;
        public IslandSource(object key,string name,bool playing,bool canPlay,bool current=false,bool music=false){
            Key=key;Name=name;Playing=playing;CanPlay=canPlay;Current=current;Music=music;
        }
        internal static bool IsWallpaper(string source){
            if(String.IsNullOrWhiteSpace(source))return false;
            string s=source.ToLowerInvariant().Replace(" ","").Replace("_","").Replace("-","");
            return s.Contains("wallpaperengine")||s.Contains("wallpaper32")||s.Contains("wallpaper64")||
                s.Contains("webwallpaper")||s.Contains("wallpaperservice64")||s.Contains("wallpaperservice32")||
                s.Contains("steam.app.431960")||s=="steamapp431960"||s=="steam://rungameid/431960"||s=="431960";
        }
        internal static string Display(string id){
            string shortName=IslandTrack.Clean(id);
            shortName=shortName.Substring(Math.Max(shortName.LastIndexOf('/'),shortName.LastIndexOf('\\'))+1);
            string match=shortName.ToLowerInvariant().Replace(" ","").Replace("_","");
            if(match.Contains("qqmusic")||match.Contains("qq音乐"))return "QQ 音乐";
            if(match.Contains("kugou")||match.Contains("酷狗"))return "酷狗音乐";
            if(match.Contains("cloudmusic")||match.Contains("netease")||match.Contains("网易云"))return "网易云音乐";
            if(match.Contains("spotify"))return "Spotify";
            if(match.Contains("applemusic"))return "Apple Music";
            if(match.Contains("msedge"))return "Microsoft Edge";
            if(match.Contains("chrome"))return "Google Chrome";
            if(match.Contains("firefox"))return "Firefox";
            if(match.Contains("zunemusic"))return "媒体播放器";
            if(match.Contains("bilibili"))return "哔哩哔哩";
            if(shortName.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))shortName=shortName.Substring(0,shortName.Length-4);
            int package=shortName.IndexOf('_');
            if(package>0&&shortName.Contains("!"))shortName=shortName.Substring(0,package);
            if(shortName.StartsWith("Microsoft.",StringComparison.OrdinalIgnoreCase))shortName=shortName.Substring(10);
            return shortName==""?"媒体播放器":shortName;
        }
        internal static int Pick(IList<IslandSource> items,object pinned){
            int score=0,best=-1;
            for(int i=0;i<items.Count;i++){
                var s=items[i];
                if(pinned!=null&&ReferenceEquals(s.Key,pinned))return i;
                int rank=IslandMedia.Rank(s.Current,s.Playing,s.CanPlay,s.Music);
                if(rank>score){score=rank;best=i;}
            }
            return best;
        }
    }
    interface IIslandSources {
        // Called only with a token from the current dropdown, or null for auto.
        void Choose(object key);
        bool ChangedSinceRead{get;}
    }
}
