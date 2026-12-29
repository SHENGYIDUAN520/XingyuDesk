// Constants mirror SceneBatch. A whole scene is one instanced triangle strip draw.
// The only CPU-updated arrays are short, bounded pointer traces. Time is in seconds.
cbuffer Scene : register(b0) {
    float4 canvas;   // DIP width, DIP height, simulation time, size
    float4 tint;
    float4 sky;      // snow, stars, petals, fireflies
    float4 extra;    // particles, rain, bubbles, aurora
    float4 ribbon;
    float4 countsA;  // aurora, silk, stars, particles
    float4 countsB;  // snow, petals, fireflies, rain
    float4 countsC;  // bubbles, meteors
    float4 seed[432];
    float4 sparks[200];
};
struct Sprite {
    float4 position:SV_POSITION;
    float2 uv:TEXCOORD0;
    nointerpolation float4 color:COLOR0;
    nointerpolation float2 shape:TEXCOORD1;
};
float2 turn(float2 p,float radians){
    float s,c;
    sincos(radians,s,c);
    return float2(c*p.x-s*p.y,s*p.x+c*p.y);
}
float wave(float x){return 0.5+0.5*sin(x);}
Sprite Vertex(uint vid:SV_VertexID,uint id:SV_InstanceID){
    Sprite o;
    float2 uv=float2(vid&1,vid>>1)*2-1;
    float2 xy=0,size=1;
    float angle=0,shape=0,aux=0;
    float4 c=tint;
    float w=canvas.x,h=canvas.y,t=canvas.z,k=canvas.w;
    float2 target=canvas.xy;
    uint a=(uint)countsA.x,b=a+(uint)countsA.y;
    uint stars=b+(uint)countsA.z,dust=stars+(uint)countsA.w;
    uint snow=dust+(uint)countsB.x,petal=snow+(uint)countsB.y;
    uint fly=petal+(uint)countsB.z,rain=fly+(uint)countsB.w;
    uint bubble=rain+(uint)countsC.x,meteor=bubble+(uint)countsC.y;
    // Mesh strips keep gradients and fine wave lines cheap at 4K.
    if(id<b){
        bool polar=id<a;
        uint li=polar?id:id-a;
        float band=li/80;
        float u=((li%80)+(vid&1))/80.0;
        float f=0.18*t+band*1.6;
        float y,extent;
        if(polar){
            y=h*(0.25+0.11*sin(5.7*u+f)+0.07*cos(9.1*u-f)+0.034*sin(13*u+2*f)+0.04*band);
            extent=h*(0.18+0.035*sin(u*11+f));
            c.rgb=lerp(c.rgb,float3(0.24,1,0.79),0.32+0.17*band);
            c.a*=extra.w*(0.24+0.09*sin(f))*saturate(sin(u*3.14159)*1.5);
            shape=7;
        }else{
            float v=1-u;
            float base=0.53+0.13*sin(t*0.27+band*0.13);
            y=h*(base*v*v*v+3*u*v*v*(base-0.39)+3*u*u*v*(0.8+0.25*sin(t*0.32+band*0.34))+u*u*u*(0.27+0.017*band));
            extent=2.4*k;
            c.a*=ribbon.x*(0.84-band*0.13)*sin(3.14159*u);
            shape=8;
        }
        xy=float2(u*w,y+uv.y*extent);
        size=0;
    }else if(id<meteor){
        uint i;
        if(id<stars)i=id-b;
        else if(id<dust)i=id-stars;
        else if(id<snow)i=id-dust;
        else if(id<petal)i=id-snow;
        else if(id<fly)i=id-petal;
        else if(id<rain)i=id-fly;
        else if(id<bubble)i=id-rain;
        else i=id-bubble;
        uint offset=id<stars?0:id<dust?97:id<snow?22:id<petal?13:id<fly?57:id<rain?73:156;
        float4 s=seed[(i+offset)%432];
        float f=s.z,depth=s.w;
        float q=0.55+frac(s.x*19.75)*0.72;
        float r=k*q;
        if(id<stars){
            float glow=0.19+0.8*wave(t*(0.95+1.34*depth)+f);
            xy=float2(frac(s.x+t*0.0016*depth)*w,s.y*h+sin(0.44*t+f)*3);
            c.a*=glow*sky.y;
            c.rgb=lerp(c.rgb,1.0,(i%3==0)?0.92:0.35);
            if(i%7==0){shape=1;size=(7.0+glow*2.2)*r;angle=0.08;}
            else size=1.45*r;
        }else if(id<dust|| (id>=petal&&id<fly)){
            bool forest=id>=petal;
            float theta=t*(0.43+depth*0.66)+f;
            xy.x=frac(s.x+(sin(theta)*31+t*(frac(s.y*37)-0.5)*14)/(w+32))*(w+32)-16;
            xy.y=forest?s.y*h+cos(theta*1.31)*16:frac(s.y-t*(7+depth*13)/(h+25))*(h+25)-12;
            c.a*=(forest?sky.w:extra.x)*(0.13+0.86*wave(1.9*theta));
            if(forest)c.rgb=lerp(float3(0.7,1,0.44),c.rgb,0.33);
            size=(0.6+1.42*depth)*r;
            if(forest||i%3==0){shape=2;size*=6.5;}
        }else if(id<snow){
            float sway=23*sin(t*(0.28+1.22*depth)+f)+31*sin(t*0.36);
            xy.x=frac(s.x+(sway+t*(7+16*depth))/(w+60))*(w+60)-30;
            xy.y=frac(s.y+(21+depth*69)*t/(h+48))*(h+48)-24;
            size=(0.52+depth*2.28)*r*(0.66+0.34*wave(t*0.46+f));
            c.rgb=lerp(c.rgb,1.0,0.82);
            c.a*=sky.x*(0.29+depth*0.67);
            if(i%6==2){size*=2.35;shape=3;angle=t*(s.x-0.5);}
            else if(i%5==0||depth<0.3){shape=2;size*=2.3;}
        }else if(id<petal){
            xy.x=frac(s.x+(t*27+47*sin(t*0.74+f)+13*sin(t*0.38+s.y))/(w+80))*(w+80)-40;
            xy.y=frac(s.y+t*(18+48*depth)/(h+60))*(h+60)-30;
            float spin=cos(f+t*(1.15+depth));
            size=float2(4.6*max(0.07,abs(spin)),7.4)*(0.44+0.89*depth)*r;
            angle=f+0.56*sin(t+f)+(s.x-0.5)*t*1.7;
            c.rgb=lerp(i%3==1?float3(1,0.94,0.97):float3(1,0.67,0.78),c.rgb,0.14);
            c.a*=sky.z*(0.5+0.49*depth);
            shape=4;aux=spin;
        }else if(id<rain){
            float v=210+395*depth;
            xy=float2(frac(s.x-t*v*0.18/(w+62))*(w+62)-31,frac(s.y+t*v/(h+62))*(h+62)-31);
            size=float2(0.58+0.52*depth,(5+13*depth)*q)*k;
            c.rgb=lerp(c.rgb,1.0,0.44);
            c.a*=extra.y*(0.21+0.5*depth);
            shape=5;angle=0.178;
        }else if(id<bubble){
            xy=float2(frac(s.x+23*sin(t*0.65+f)/w)*w,frac(s.y-t*(13+28*depth)/(h+76))*(h+76)-38);
            size=(6+16*depth)*r;
            c.a*=extra.z*(0.43+0.5*wave(t+f));shape=6;
        }else{
            float cycle=6.7+1.28*i;
            float phase=frac((t+i*3.39+0.16)/cycle)*cycle/1.68;
            float2 head=float2((0.67+0.27*sin(i*1.8+1.2))*w-phase*502,0.05*h+(i%3)*h*0.18+phase*167);
            size=float2(88,9)*k;angle=-0.32175;
            xy=head+turn(float2(size.x-8*k,0),angle);
            c.a*=sky.y*sin(3.14159*saturate(phase));shape=9;
            if(phase>=1)size=0;
        }
    }else{
        uint n=min(99u,id-meteor)*2;
        float4 pos=sparks[n],params=sparks[n+1];
        xy=pos.xy;size=pos.z;c.a*=pos.w;
        shape=params.x;aux=params.y;angle=params.z;
    }
    xy+=turn(uv*size,angle);
    o.position=float4((xy/target*2-1)*float2(1,-1),0,1);
    o.color=c;o.uv=uv;o.shape=float2(shape,aux);
    return o;
}
float4 Pixel(Sprite input):SV_TARGET{
    float2 p=input.uv;
    float4 c=input.color;
    float r=length(p);
    float2 v=abs(p);
    float a=saturate(1.0-r);
    float shape=input.shape.x;
    if(shape==0)a=saturate(2.8*a);
    else if(shape==1){
        float ray=saturate(1-min(v.x,v.y)*(10+38*r));
        a=saturate(0.32*a*a+ray*saturate(1.45-1.75*r)+saturate(1-7*r));
        c.rgb=lerp(c.rgb,1.0,a);
    }else if(shape==2){
        a=saturate(a*a*0.8+saturate(1.25-r*7));
        c.rgb=lerp(c.rgb,1.0,saturate(1-5*r));
    }else if(shape==3){
        float arm=min(v.x,abs(0.5*v.x-0.866025*v.y));
        a=saturate(1.25-arm*9)*saturate((1-r)*7);
    }else if(shape==4){
        float petal=length(float2(p.x*(1+0.34*p.y),p.y-0.04))+max(0,0.27-v.x)*saturate(-p.y*2);
        a=saturate((0.97-petal)*7);
        c.rgb=lerp(c.rgb,input.shape.y<0?float3(0.9,0.45,0.65):1.0,saturate(0.3-p.x-0.27*p.y));
    }else if(shape==5)a=saturate(1.18-v.x)*saturate(0.57+0.54*p.y);
    else if(shape==6){
        float rim=saturate(1-abs(0.922-r)*15);
        float sheen=saturate(1-abs(0.75-r)*11)*saturate((-p.x-p.y-0.67)*3.5);
        a=saturate(rim*0.84+sheen+0.10*saturate(1.1-r));
        c.rgb=lerp(c.rgb,float3(1,0.77,0.94),saturate(p.y+0.24));
        c.rgb=lerp(c.rgb,1.0,sheen);
    }else if(shape==7)a=saturate(1-abs(p.y-0.36)*0.82)*saturate((1-p.y)*1.82);
    else if(shape==8)a=saturate(1-v.y*2.05);
    else if(shape==9){
        float d=length(float2((p.x+0.91)*9,p.y));
        float tail=saturate(1-v.y*7)*saturate(0.5-p.x*0.56)*saturate(50*(p.x+0.91));
        a=saturate(tail+saturate(1-d)*0.65+saturate(1.5-d*6));
        c.rgb=lerp(c.rgb,1.0,a);
    }else if(shape==10){
        float border=input.shape.y;
        a=saturate(1-abs(r-1+border)*0.96/max(border,0.001))+a*0.20;
        c.rgb=lerp(c.rgb,1.0,0.57);
    }
    a=saturate(a*c.a);
    return float4(c.rgb*a,a);
}
