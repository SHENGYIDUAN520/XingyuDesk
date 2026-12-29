using System;
using System.Windows.Media;

namespace Xingyu {
    // Read mutable preferences on the UI thread. A render worker observes only immutable snapshots.
    sealed class SceneOptions {
        internal readonly float[] Powers=new float[15];
        internal readonly int Mask,Density,Speed;
        internal readonly Color Color;
        internal readonly float Opacity;
        internal SceneOptions(Prefs p){
            Mask=(int)Atmosphere.Powered(p);Density=p.Density;Speed=p.Speed;
            Opacity=p.FxOpacity*.01f;Color=UI.Parse(UI.Hex(p.ParticleColor,"#98DFFF"));
            for(int i=0;i<Powers.Length;i++){
                var fx=(Fx)(1<<i);
                if((Mask&(int)fx)!=0)Powers[i]=p.Strength(fx)*.01f;
            }
        }
        internal bool Interactive{get{return (Mask&(int)Atmosphere.Interactive)!=0;}}
        internal float Power(Fx fx){
            for(int n=0;n<Powers.Length;n++)if((1<<n)==(int)fx)return Powers[n];
            return 0;
        }
    }
    sealed class SceneBatch {
        const int Seeds=432,Header=8,Capacity=100,SparkBase=(Header+Seeds)*4;
        public const int FloatCount=SparkBase+Capacity*8;
        internal readonly float[] Values=new float[FloatCount];
        struct Spark {
            public Fx Effect;
            public double X,Y,DX,DY,Age,Life,Radius;
        }
        readonly Spark[] sparks=new Spark[Capacity];
        readonly Random rng;
        int next,baseCount;
        double elapsed,lastX,lastY;
        bool pointer,down;
        SceneOptions settings;
        internal int Density{get;private set;}
        internal int BaseCount{get{return baseCount;}}
        internal double Time{get{return elapsed;}}
        public SceneBatch(double width,double height,int index){
            rng=new Random(7103+index);
            Values[0]=(float)Math.Max(1,width);Values[1]=(float)Math.Max(1,height);
            Values[3]=(float)Math.Max(.9,Math.Min(1.45,width/1720));
            for(int i=0;i<Seeds;i++){
                int offset=(Header+i)*4;
                Values[offset]=(float)rng.NextDouble();
                Values[offset+1]=(float)rng.NextDouble();
                Values[offset+2]=(float)(rng.NextDouble()*Math.PI*2);
                Values[offset+3]=(float)(.18+i%3*.32+rng.NextDouble()*.17);
            }
        }
        void Layer(int slot,int count){
            Values[slot]=count;
            baseCount+=count;
        }
        internal void Configure(SceneOptions source,int limit){
            int density=Math.Min(source.Density,limit);
            if(source==settings&&Density==density)return;
            settings=source;Density=density;
            var v=Values;var c=source.Color;
            v[4]=c.R/255f;v[5]=c.G/255f;v[6]=c.B/255f;v[7]=source.Opacity;
            v[8]=source.Power(Fx.Snow);v[9]=source.Power(Fx.Stars);v[10]=source.Power(Fx.Petals);v[11]=source.Power(Fx.Fireflies);
            v[12]=source.Power(Fx.Particles);v[13]=source.Power(Fx.Rain);v[14]=source.Power(Fx.Bubbles);
            v[15]=source.Power(Fx.Aurora);v[16]=source.Power(Fx.Silk);
            double d=.84*Math.Min(2.2,Math.Max(.58,v[0]*v[1]/1600000d))*(.2+density*.017);
            baseCount=0;
            Layer(20,v[15]>0?(d<.7?160:240):0);
            Layer(21,v[16]>0?400:0);
            Layer(22,v[9]>0?(int)(111*d):0);
            Layer(23,v[12]>0?(int)(77*d):0);
            Layer(24,v[8]>0?Math.Min(Seeds,(int)(126*d)):0);
            Layer(25,v[10]>0?(int)(46*d):0);
            Layer(26,v[11]>0?(int)(54*d):0);
            Layer(27,v[13]>0?(int)(98*d):0);
            Layer(28,v[14]>0?(int)(21*d):0);
            Layer(29,v[9]>0?(d>1.1?4:2):0);
            if(!source.Interactive){Forget();Array.Clear(sparks,0,Capacity);}
        }
        void Add(Fx key,double x,double y,double dx,double dy,double life,double radius){
            sparks[next]=new Spark{Effect=key,X=x,Y=y,DX=dx,DY=dy,Life=life,Radius=radius};
            next=(next+1)%Capacity;
        }
        internal void Forget(){pointer=down=false;}
        internal void Point(double x,double y,bool pressed){
            bool click=pointer&&pressed&&!down;
            down=pressed;
            if(click&&settings.Power(Fx.Ripple)>0)Add(Fx.Ripple,x,y,0,0,.70,1);
            if(click&&settings.Power(Fx.Burst)>0){
                int n=6+Density/8;
                for(int i=0;i<n;i++){
                    double a=i*Math.PI*2/n+rng.NextDouble()*.26,f=35+rng.NextDouble()*106;
                    Add(Fx.Burst,x,y,f*Math.Cos(a),f*Math.Sin(a),.4+rng.NextDouble()*.53,1+rng.NextDouble()*2);
                }
            }
            double dx=x-lastX,dy=y-lastY,distance=dx*dx+dy*dy;
            if(!pointer||distance>9){
                if(settings.Power(Fx.Trail)>0){
                    int n=!pointer?1:Math.Min(5,1+(int)(Math.Sqrt(distance)/11));
                    for(int i=0;i<n;i++)Add(Fx.Trail,x-dx*i/n,y-dy*i/n,rng.NextDouble()*21-10,
                        -9-rng.NextDouble()*24,.28+rng.NextDouble()*.36,.6+rng.NextDouble()*1.65);
                }
                lastX=x;lastY=y;
            }
            pointer=true;
        }
        internal int Advance(double dt){
            double step=Math.Min(.13,Math.Max(0,dt))*(.23+settings.Speed*.014);
            elapsed+=step;Values[2]=(float)elapsed;
            int count=0;
            if(settings.Interactive)for(int i=0;i<Capacity;i++){
                var s=sparks[i];if(s.Life<=s.Age)continue;
                s.Age+=step;sparks[i]=s;
                float power=settings.Power(s.Effect);
                if(s.Age>=s.Life||power<=0)continue;
                double u=s.Age/s.Life;
                bool burst=s.Effect==Fx.Burst,ripple=s.Effect==Fx.Ripple;
                int pos=SparkBase+8*count++;
                Values[pos]=(float)(s.X+s.DX*s.Age);
                Values[pos+1]=(float)(s.Y+s.DY*s.Age+(burst?63*s.Age*s.Age:0));
                Values[pos+2]=(float)(ripple?1+64*(1-Math.Pow(1-u,3)):s.Radius*(1-.74*u)*(burst?5:4.2));
                Values[pos+3]=(float)((1-u)*power);
                Values[pos+4]=ripple?10:burst?1:2;
                Values[pos+5]=ripple?1.05f/Values[pos+2]:0;
                Values[pos+6]=burst?(float)(u*1.83):0;
            }
            return baseCount+count;
        }
    }
}
