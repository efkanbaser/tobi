using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace TobiDesk {
    // An Explorer drag image is independent of the final desktop grid position.
    internal sealed class DragImage : IDisposable {
        [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IImageFactory {
            void GetImage(Size requested,uint flags,out IntPtr bitmap);
        }
        [DllImport("shell32.dll",PreserveSig=false)]
        static extern void SHCreateItemFromIDList(IntPtr pidl,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IImageFactory factory);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [StructLayout(LayoutKind.Sequential)]
        struct Info {
            public uint length; public int w,h; public ushort planes,bpp;
            public uint compression,bytes;public int dx,dy; public uint used,important;
        }
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc,IntPtr bmp,uint first,uint lines,byte[] pixels,ref Info header,uint usage);

        static Bitmap ShellBitmap(Entry item,int size){
            IImageFactory factory=null;
            IntPtr h=IntPtr.Zero,dc=IntPtr.Zero;
            try{
                Guid iid=typeof(IImageFactory).GUID;
                SHCreateItemFromIDList(item.Pidl,ref iid,out factory);
                // Use only cached thumbnails, then a Shell icon. Avoid fetching cloud-only file data.
                try{factory.GetImage(new Size(size,size),0x10,out h);}
                catch(COMException){factory.GetImage(new Size(size,size),4,out h);}
                if(h==IntPtr.Zero)return null;
                dc=CreateCompatibleDC(IntPtr.Zero);
                Info header=new Info{length=40};
                if(GetDIBits(dc,h,0,0,null,ref header,0)==0)return null;
                int w=header.w,ht=Math.Abs(header.h);
                if(w<1||ht<1||w>2048||ht>2048)return null;
                header=new Info{length=40,w=w,h=-ht,planes=1,bpp=32};
                byte[] bytes=new byte[w*ht*4];
                if(GetDIBits(dc,h,0,(uint)ht,bytes,ref header,0)!=ht)return null;
                bool visible=false,straight=false;
                for(int i=0;i<bytes.Length;i+=4){
                    int a=bytes[i+3];
                    if(a>64)visible=true;
                    if(a!=0 && (bytes[i]>a||bytes[i+1]>a||bytes[i+2]>a))straight=true;
                }
                if(!visible)return null;
                var format=straight?PixelFormat.Format32bppArgb:PixelFormat.Format32bppPArgb;
                var b=new Bitmap(w,ht,format);
                var map=b.LockBits(new Rectangle(0,0,w,ht),ImageLockMode.WriteOnly,format);
                try{Marshal.Copy(bytes,0,map.Scan0,bytes.Length);}finally{b.UnlockBits(map);}
                return b;
            }finally{
                if(dc!=IntPtr.Zero)DeleteDC(dc);
                if(h!=IntPtr.Zero)DeleteObject(h);
                if(factory!=null)Marshal.ReleaseComObject(factory);
            }
        }
        public readonly Bitmap Image;
        public readonly int Bite;
        public DragImage(Entry item,int size){
            Bitmap source=null;
            try{source=ShellBitmap(item,size);}catch(COMException){}
            if(source==null)source=Desktop.PreviewIcon(item,size);
            Image=new Bitmap(size,size,PixelFormat.Format32bppPArgb);
            using(source)
            using(var g=Graphics.FromImage(Image)){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                double k=size/(double)Math.Max(source.Width,source.Height);
                int w=Math.Max(1,(int)Math.Round(source.Width*k)),h=Math.Max(1,(int)Math.Round(source.Height*k));
                g.DrawImage(source,(size-w)/2,(size-h)/2,w,h);
            }
            // Account for transparent padding (especially wide photo thumbnails).
            int top=0;
            for(;top<size;top++){
                int ink=0;
                for(int i=size*2/5;i<=size*3/5;i++)if(Image.GetPixel(i,top).A>100)ink++;
                if(ink>=Math.Max(1,size/24))break;
            }
            Bite=Math.Min(size-3,(top==size?0:top)+Math.Max(4,size/12));
        }
        public void Dispose(){Image.Dispose();}
    }
    sealed partial class Tobi {
        DragImage held;
        bool dropSent;
        long droppedAt;
        void ReleaseImage(bool keepSource=false){
            if(!keepSource)ClearEffect();
            else if(flying!=null){flying.Dispose();flying=null;}
            if(held!=null){held.Dispose();held=null;}
            frameId=-1;dropSent=false;
        }
        // Put the real Shell thumbnail and the cat in a single layered window. Even when
        // Explorer defers painting the desktop, the two pixels at the bite travel together.
        Bitmap ComposeDrag(Pose pose,int step,bool flip,Point feet,out Point origin){
            int s=desk.Size;
            using(var cat=art.Frame(scale,pose,step,flip,-1)){
                Rectangle body=new Rectangle(feet.X-cat.Width/2,feet.Y-cat.Height,cat.Width,cat.Height);
                Rectangle item=new Rectangle(lastIcon.X+desk.Virtual.Left,lastIcon.Y+desk.Virtual.Top,s,s);
                var bounds=Rectangle.Union(body,item);
                origin=bounds.Location;
                var both=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(both)){
                    g.DrawImageUnscaled(held.Image,item.Left-origin.X,item.Top-origin.Y);
                    g.DrawImageUnscaled(cat,body.Left-origin.X,body.Top-origin.Y);
                }
                return both;
            }
        }
        void PresentDrag(Pose pose,int step,Point feet){
            Point origin;
            using(var frame=ComposeDrag(pose,step,face<0,feet,out origin)){
                Present(frame,origin,255);
            }
            lastPos=origin;frameId=-1;
        }
    }
}
