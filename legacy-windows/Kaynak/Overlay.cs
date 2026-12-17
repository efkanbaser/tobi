using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace TobiDesk {
    // A small, non-activating alpha window. Transparent pixels pass clicks through.
    internal class Overlay : Form {
        [StructLayout(LayoutKind.Sequential, Pack=1)]
        struct Blend { public byte op, flags, alpha, format; }
        [StructLayout(LayoutKind.Sequential)]
        struct Device { public ushort page, usage; public uint flags; public IntPtr target; }
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int l,t,r,b; }
        [DllImport("user32.dll", SetLastError=true)]
        static extern bool UpdateLayeredWindow(IntPtr w,IntPtr screen,ref Point pos,ref Size size,IntPtr dc,ref Point origin,int key,ref Blend blend,int flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Device[] devices,uint count,int size);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out Rect r);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr w);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w,int kind,out Rect rect,int len);
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
        public bool Listen { get; private set; }
        public bool PassThrough;
        protected override bool ShowWithoutActivation { get {return true;} }
        protected override CreateParams CreateParams {
            get {var c=base.CreateParams; c.ExStyle|=0x08080080; if(PassThrough)c.ExStyle|=32; return c;}
        }
        public Overlay(){
            FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
            TopMost=true; StartPosition=FormStartPosition.Manual; AutoScaleMode=AutoScaleMode.None;
            Size=new Size(1,1);
        }
        protected void ObserveKeyboard(bool enable){
            // Register only the keyboard device class. No hook or key codes.
            Device dev=new Device{page=1,usage=6,flags=enable?256u:1u,target=enable?Handle:IntPtr.Zero};
            Listen=RegisterRawInputDevices(new[]{dev},1,Marshal.SizeOf(dev)) && enable;
        }
        protected virtual void KeyActivity(){}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x00FF && Listen) KeyActivity(); // WM_INPUT notification only. Never fetch the payload.
            if(m.Msg==0x0021){m.Result=(IntPtr)3;return;}
            base.WndProc(ref m);
        }
        internal static IntPtr Active {get{return GetForegroundWindow();}}
        internal static Rectangle Ledge(IntPtr h){
            Rect r;
            if(h==IntPtr.Zero||IsIconic(h)||IsZoomed(h)||!IsWindowVisible(h))return Rectangle.Empty;
            if(DwmGetWindowAttribute(h,9,out r,16)!=0 && !GetWindowRect(h,out r))return Rectangle.Empty;
            return Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
        }
        internal void Present(Bitmap frame,Point where,byte opacity){
            IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
            IntPtr image=frame.GetHbitmap(Color.FromArgb(0));
            IntPtr prev=SelectObject(dc,image);
            try{
                var blend=new Blend{alpha=opacity,format=1};
                Point zero=Point.Empty;Size s=frame.Size;
                if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref where,ref s,dc,ref zero,0,ref blend,2))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            } finally { SelectObject(dc,prev); DeleteObject(image); DeleteDC(dc); }
        }
    }
}
