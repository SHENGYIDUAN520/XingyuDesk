using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
namespace Xingyu {
    public static class Mark {
        public static GraphicsPath Round(float x,float y,float w,float h,float r){
            GraphicsPath p=new GraphicsPath();
            p.AddArc(x,y,r,r,180,90);p.AddArc(x+w-r,y,r,r,270,90);p.AddArc(x+w-r,y+h-r,r,r,0,90);p.AddArc(x,y+h-r,r,r,90,90);p.CloseFigure();return p;
        }
        public static void Draw(Graphics g,int size) {
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.ScaleTransform(size/256f,size/256f);
            using(var bg=Round(5,5,246,246,119))using(var gradient=new LinearGradientBrush(new Point(12,0),new Point(220,264),Color.FromArgb(101,223,249),Color.FromArgb(94,64,222))){
                var stops=new ColorBlend(4);
                stops.Colors=new[]{Color.FromArgb(126,232,251),Color.FromArgb(78,162,255),Color.FromArgb(92,97,248),Color.FromArgb(99,58,216)};
                stops.Positions=new[]{0f,.39f,.7f,1f};gradient.InterpolationColors=stops;
                g.FillPath(gradient,bg);
                g.SetClip(bg);
                using(var shine=new SolidBrush(Color.FromArgb(36,255,255,255)))g.FillEllipse(shine,-70,-150,300,295);
                using(var ice=new SolidBrush(Color.FromArgb(120,166,246,255))){
                    var crest=new GraphicsPath();
                    crest.AddBezier(-3,212,69,204,148,131,266,167);crest.AddLine(266,167,265,274);crest.AddLine(265,274,0,267);crest.CloseFigure();
                    g.FillPath(ice,crest);crest.Dispose();
                }
                using(var blue=new SolidBrush(Color.FromArgb(178,63,62,208))){
                    var wave=new GraphicsPath();
                    wave.AddBezier(-8,207,81,136,147,229,270,160);wave.AddLine(270,160,270,274);wave.AddLine(270,274,-5,265);wave.CloseFigure();
                    g.FillPath(blue,wave);wave.Dispose();
                }
                using(var star=new GraphicsPath()){
                    star.AddBezier(118,31,129,87,141,99,198,111);
                    star.AddBezier(198,111,142,123,132,133,118,191);
                    star.AddBezier(118,191,106,133,94,123,37,111);
                    star.AddBezier(37,111,94,99,107,87,118,31);
                    star.CloseFigure();
                    g.FillPath(Brushes.White,star);
                }
                if(size>20) {
                    g.FillPolygon(Brushes.White,new[]{new Point(191,39),new Point(197,56),new Point(214,62),new Point(197,68),new Point(191,85),new Point(185,68),new Point(168,62),new Point(185,56)});
                    g.FillEllipse(Brushes.White,53,149,12,12);
                }
                g.ResetClip();using(Pen stroke=new Pen(Color.FromArgb(120,241,253,255),3f))g.DrawPath(stroke,bg);
            }
        }
        public static void Main(string[] args) {
            int[] sizes={16,20,24,32,40,48,64,96,128,256};
            var images=new List<byte[]>();
            foreach(int size in sizes){
                using(var bmp=new Bitmap(size*3,size*3,PixelFormat.Format32bppArgb))
                using(var g=Graphics.FromImage(bmp))using(var small=new Bitmap(size,size,PixelFormat.Format32bppArgb))using(var graphics=Graphics.FromImage(small))using(var data=new MemoryStream()) {
                    Draw(g,size*3);graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;graphics.DrawImage(bmp,0,0,size,size);
                    small.Save(data,ImageFormat.Png);images.Add(data.ToArray());
                    if(size==256)small.Save(Path.Combine(args[0],"Mark.png"),ImageFormat.Png);
                }
            }
            using(var w=new BinaryWriter(File.Create(Path.Combine(args[0],"Xingyu.ico")))){
                w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);int offs=6+sizes.Length*16;
                for(int i=0;i<sizes.Length;i++){
                    w.Write((byte)(sizes[i]%256));w.Write((byte)(sizes[i]%256));w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)32);
                    w.Write(images[i].Length);w.Write(offs);offs+=images[i].Length;
                }
                foreach(var a in images)w.Write(a);
            }
        }
    }
}
