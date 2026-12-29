using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Xingyu {
    // The desktop renderer is optional. Its COM interfaces and immediate context are
    // created, used and released on one worker thread, never on the WPF dispatcher.
    sealed partial class GpuCanvas:IDisposable {
        [DllImport("d3d11.dll",ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr software,uint flags,IntPtr levels,uint count,
            uint sdk,out IntPtr device,out uint level,out IntPtr context);
        [DllImport("dcomp.dll",ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int DCompositionCreateDevice(IntPtr dxgi,ref Guid iid,out IntPtr device);
        [DllImport("d3dcompiler_47.dll",ExactSpelling=true,CharSet=CharSet.Ansi)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int D3DCompile(byte[] data,UIntPtr size,string name,IntPtr defs,IntPtr files,string entry,string target,
            uint options,uint effectOptions,out IntPtr code,out IntPtr errors);
        [StructLayout(LayoutKind.Sequential)]
        struct SwapDesc {
            public uint Width,Height,Format,Stereo,SampleCount,Quality,Usage,Buffers,Scaling,Effect,Alpha,Flags;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct BufferDesc { public uint Size,Usage,Bind,Access,Misc,Stride; }
        [StructLayout(LayoutKind.Sequential)]
        struct Viewport { public float X,Y,Width,Height,MinZ,MaxZ; }
        [StructLayout(LayoutKind.Sequential)]
        struct Matrix { public float Xx,Xy,Yx,Yy,X,Y; }
        [StructLayout(LayoutKind.Sequential)]
        internal struct Statistics {public uint Presents,Refresh,SyncRefresh;public long SyncTime,GpuTime;}
        delegate int GetObject(IntPtr self,out IntPtr result);
        delegate int GetParent(IntPtr self,ref Guid iid,out IntPtr result);
        delegate int SwapCreate(IntPtr self,IntPtr device,ref SwapDesc desc,IntPtr output,out IntPtr swap);
        delegate int BufferGet(IntPtr self,uint index,ref Guid iid,out IntPtr texture);
        delegate int ViewCreate(IntPtr self,IntPtr texture,IntPtr desc,out IntPtr view);
        delegate int BufferCreate(IntPtr self,ref BufferDesc desc,IntPtr initial,out IntPtr buffer);
        delegate int ShaderCreate(IntPtr self,IntPtr bytes,UIntPtr length,IntPtr linkage,out IntPtr shader);
        delegate int BlendCreate(IntPtr self,[In] uint[] desc,out IntPtr state);
        delegate int TargetCreate(IntPtr self,IntPtr hwnd,int above,out IntPtr target);
        delegate int SetObject(IntPtr self,IntPtr value);
        delegate int SetValue(IntPtr self,uint value);
        delegate int Transform(IntPtr self,ref Matrix value);
        delegate int Commit(IntPtr self);
        delegate IntPtr GetPointer(IntPtr self);
        delegate UIntPtr GetSize(IntPtr self);
        delegate void ShaderBind(IntPtr self,IntPtr shader,IntPtr classes,uint count);
        delegate void BufferBind(IntPtr self,uint first,uint count,ref IntPtr buffer);
        delegate void TargetBind(IntPtr self,uint count,ref IntPtr view,IntPtr depth);
        delegate void BlendBind(IntPtr self,IntPtr state,IntPtr factor,uint mask);
        delegate void SetViewport(IntPtr self,uint count,ref Viewport rect);
        delegate void SetTopology(IntPtr self,uint topology);
        delegate void Upload(IntPtr self,IntPtr to,uint index,IntPtr box,IntPtr from,uint row,uint depth);
        delegate void Clear(IntPtr self,IntPtr view,IntPtr color);
        delegate void Draw(IntPtr self,uint vertices,uint instances,uint first,uint start);
        delegate int PresentFrame(IntPtr self,uint interval,uint flags);
        delegate int FrameStats(IntPtr self,out Statistics output);
        static T Method<T>(IntPtr instance,int slot) where T:class {
            var fn=Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn,typeof(T));
        }
        readonly Stack<IntPtr> owned=new Stack<IntPtr>();
        static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr,new IntPtr(-1));}
        void Keep(int hr,IntPtr obj){
            Check(hr);
            if(obj==IntPtr.Zero)throw new InvalidOperationException("Graphics object unavailable.");
            owned.Push(obj);
        }
        IntPtr Query(IntPtr obj,string id){
            Guid iid=new Guid(id);IntPtr result;
            Keep(Marshal.QueryInterface(obj,ref iid,out result),result);
            return result;
        }
        static byte[] Compile(byte[] source,string entry,string target){
            IntPtr blob,errors;
            int hr=D3DCompile(source,(UIntPtr)source.Length,"Scenes.hlsl",IntPtr.Zero,IntPtr.Zero,
                entry,target,0x8000,0,out blob,out errors);
            try{
                if(hr<0&&errors!=IntPtr.Zero)throw new InvalidDataException(Marshal.PtrToStringAnsi(Method<GetPointer>(errors,3)(errors)));
                Check(hr);
                var code=new byte[checked((int)Method<GetSize>(blob,4)(blob).ToUInt64())];
                Marshal.Copy(Method<GetPointer>(blob,3)(blob),code,0,code.Length);
                return code;
            }finally{
                if(blob!=IntPtr.Zero)Marshal.Release(blob);
                if(errors!=IntPtr.Zero)Marshal.Release(errors);
            }
        }
        // Only the bundled shader is compiled. There is no external code or shader cache on disk.
        static readonly Lazy<byte[][]> programs=new Lazy<byte[][]>(delegate{
            using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Scenes.hlsl"))
            using(var reader=new StreamReader(input,true)){
                var source=System.Text.Encoding.UTF8.GetBytes(reader.ReadToEnd());
                return new[]{Compile(source,"Vertex","vs_4_0"),Compile(source,"Pixel","ps_4_0")};
            }
        });
        internal static int ShaderBytes {get{return programs.Value[0].Length+programs.Value[1].Length;}}
        IntPtr Shader(IntPtr device,int slot,byte[] program){
            var bytes=GCHandle.Alloc(program,GCHandleType.Pinned);
            try{
                IntPtr shader;
                Keep(Method<ShaderCreate>(device,slot)(device,bytes.AddrOfPinnedObject(),(UIntPtr)program.Length,IntPtr.Zero,out shader),shader);
                return shader;
            }finally{bytes.Free();}
        }
        sealed class LatencyEvent:WaitHandle {
            public LatencyEvent(IntPtr handle){SafeWaitHandle=new SafeWaitHandle(handle,true);}
        }
        internal WaitHandle Ready{get;private set;}
        IntPtr context,swap,view,constants,zero;
        GCHandle pin;
        IntPtr data;
        TargetBind bind;
        Upload upload;
        Draw draw;
        Clear clear;
        PresentFrame present;
        FrameStats stats;
        public GpuCanvas(IntPtr hwnd,int width,int height,int logicalWidth,int logicalHeight,float[] values){
            try{
                if(width<1||height<1||values.Length!=SceneBatch.FloatCount)throw new ArgumentException("Invalid render surface.");
                IntPtr device;
                uint level;
                Check(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out device,out level,out context));
                owned.Push(device);owned.Push(context);
                if(level<0xa000)throw new NotSupportedException("Direct3D feature level 10 required.");
                var dxgi=Query(device,"54ec77fa-1377-44e6-8c32-88fd5f44c84c"); // IDXGIDevice
                IntPtr adapter,factory;
                Keep(Method<GetObject>(dxgi,7)(dxgi,out adapter),adapter);
                var id=new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"); // IDXGIFactory2
                Keep(Method<GetParent>(adapter,6)(adapter,ref id,out factory),factory);
                var desc=new SwapDesc{Width=(uint)width,Height=(uint)height,Format=87,SampleCount=1,
                    Usage=32,Buffers=2,Effect=3,Alpha=1,Flags=64}; // BGRA, flip sequential, premultiplied, waitable
                Keep(Method<SwapCreate>(factory,24)(factory,device,ref desc,IntPtr.Zero,out swap),swap);
                var chain=Query(swap,"a8be2ac4-199f-4946-b331-79599fb98de7"); // IDXGISwapChain2
                Check(Method<SetValue>(chain,31)(chain,1));
                var wait=Method<GetPointer>(chain,33)(chain);
                if(wait==IntPtr.Zero||wait==new IntPtr(-1))throw new InvalidOperationException("Frame wait unavailable.");
                Ready=new LatencyEvent(wait);
                if(width!=logicalWidth||height!=logicalHeight){
                    var scale=new Matrix{Xx=logicalWidth/(float)width,Yy=logicalHeight/(float)height};
                    Check(Method<Transform>(chain,34)(chain,ref scale));
                }
                IntPtr texture;
                id=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                Keep(Method<BufferGet>(swap,9)(swap,0,ref id,out texture),texture);
                Keep(Method<ViewCreate>(device,9)(device,texture,IntPtr.Zero,out view),view);
                var buffer=new BufferDesc{Size=(uint)(values.Length*4),Bind=4};
                Keep(Method<BufferCreate>(device,3)(device,ref buffer,IntPtr.Zero,out constants),constants);
                var vertex=Shader(device,12,programs.Value[0]);
                var pixel=Shader(device,15,programs.Value[1]);
                Method<ShaderBind>(context,11)(context,vertex,IntPtr.Zero,0);
                Method<ShaderBind>(context,9)(context,pixel,IntPtr.Zero,0);
                Method<BufferBind>(context,7)(context,0,1,ref constants);
                Method<SetTopology>(context,24)(context,5); // triangle strip
                IntPtr blend;
                var modes=new uint[66];
                // Source is already premultiplied. Blend both RGB and alpha with ONE, INV_SRC_ALPHA.
                for(int i=2;i<66;i+=8){
                    modes[i]=1;modes[i+1]=modes[i+4]=2;modes[i+2]=modes[i+5]=6;
                    modes[i+3]=modes[i+6]=1;modes[i+7]=15;
                }
                Keep(Method<BlendCreate>(device,20)(device,modes,out blend),blend);
                Method<BlendBind>(context,35)(context,blend,IntPtr.Zero,0xffffffff);
                var viewport=new Viewport{Width=width,Height=height,MaxZ=1};
                Method<SetViewport>(context,44)(context,1,ref viewport);
                bind=Method<TargetBind>(context,33);
                upload=Method<Upload>(context,48);
                clear=Method<Clear>(context,50);
                draw=Method<Draw>(context,21);
                present=Method<PresentFrame>(swap,8);
                stats=Method<FrameStats>(swap,16);
                pin=GCHandle.Alloc(values,GCHandleType.Pinned);
                data=pin.AddrOfPinnedObject();
                zero=Marshal.AllocHGlobal(16);
                Marshal.WriteInt64(zero,0);Marshal.WriteInt64(zero,8,0);
                // Commit once. Subsequent frames present directly to the compositor.
                IntPtr composition,target,visual;
                id=new Guid("c37ea93a-e7aa-450d-b16f-9746cb0407f3");
                Keep(DCompositionCreateDevice(dxgi,ref id,out composition),composition);
                Keep(Method<TargetCreate>(composition,6)(composition,hwnd,1,out target),target);
                Keep(Method<GetObject>(composition,7)(composition,out visual),visual);
                Check(Method<SetObject>(visual,15)(visual,swap));
                Check(Method<SetObject>(target,3)(target,visual));
                Check(Method<Commit>(composition,3)(composition));
            }catch{Dispose();throw;}
        }
        public bool TryStatistics(out Statistics value){return stats(swap,out value)==0;}
        void Render(int instances){
            bind(context,1,ref view,IntPtr.Zero);
            clear(context,view,zero);
            if(instances>0){
                upload(context,constants,0,IntPtr.Zero,data,0,0);
                draw(context,4,(uint)instances,0,0);
            }
        }
        public bool Submit(int instances){
            Render(instances);
            int result=present(swap,1,8); // DXGI_PRESENT_DO_NOT_WAIT
            if(result==unchecked((int)0x887a000a))return false;
            Check(result);return result==0;
        }
        public void Dispose(){
            if(Ready!=null){Ready.Dispose();Ready=null;}
            if(pin.IsAllocated)pin.Free();
            if(zero!=IntPtr.Zero){Marshal.FreeHGlobal(zero);zero=IntPtr.Zero;}
            while(owned.Count!=0)Marshal.Release(owned.Pop());
        }
    }
}
