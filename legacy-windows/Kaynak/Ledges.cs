using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TobiDesk {
    internal sealed partial class Tobi {
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
        static extern int WindowBits(IntPtr w,int index);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
        static extern int WindowCloaked(IntPtr w,int key,out int value,int length);

        const int FocusDelay=2000;
        IntPtr candidate,landingWindow;
        Rectangle candidateRect,rail,landingRail;
        long sinceFocus,resumeFocus,flightLast;
        int flightElapsed,flightTotal;
        Point takeoff,landing;
        bool Airborne {get{return flightTotal>0;}}
        Point Feet {get{return new Point((int)Math.Round(x),floor);}}
        bool IsOurs(IntPtr w){
            return w==Handle||(panel!=null&&!panel.IsDisposed&&panel.IsHandleCreated&&w==panel.Handle)
                ||(w!=IntPtr.Zero&&Control.FromHandle(w)!=null);
        }
        Rectangle Usable(IntPtr w){
            if(w==IntPtr.Zero||IsOurs(w))return Rectangle.Empty;
            int style=WindowBits(w,-16);
            if(((style&0xc00000)!=0xc00000&&(style&0x40000)==0)||(WindowBits(w,-20)&128)!=0)return Rectangle.Empty;
            int cloaked;
            if(WindowCloaked(w,14,out cloaked,4)==0&&cloaked!=0)return Rectangle.Empty;
            var r=Rectangle.Intersect(Work,Ledge(w));
            if(r.Width<2*scale||r.Height<64||r.Top<Work.Top+HeightPx)return Rectangle.Empty;
            return r;
        }
        void ForgetFocus(){
            sinceFocus=resumeFocus=Now;candidate=IntPtr.Zero;candidateRect=Rectangle.Empty;
        }
        void Detach(){
            perch=IntPtr.Zero;rail=Rectangle.Empty;
        }
        void InterruptFlight(){
            if(!Airborne)return;
            flightTotal=0;anchor=Feet;Detach();Ground();ForgetFocus();
        }
        Point OnRail(Rectangle edge,int intendedX){
            int pad=(int)(scale*.8);
            return new Point(Limit(intendedX,edge.Left+pad,edge.Right-pad),edge.Top);
        }
        void Launch(Point target,IntPtr window,Rectangle edge,long t){
            StopWalk();Clear();activity=null;
            takeoff=Feet;landing=target;landingWindow=window;landingRail=edge;
            Detach();
            double length=Gap(takeoff,landing);
            if(length<2){Land();return;}
            side=landing.X<takeoff.X?-1:1;
            flightLast=t;flightElapsed=0;
            flightTotal=Limit((int)(270+length*.55),320,1650);
            timer.Interval=15;
        }
        void Land(){
            flightTotal=0;anchor=landing;Ground();
            perch=landingWindow;rail=landingRail;
            frameId=-1;Plan();another=Now+6000;ForgetFocus();
        }
        void FlyToLedge(long t){
            flightElapsed+=(int)Math.Max(0,Math.Min(32,t-flightLast));
            flightLast=t;
            double u=Math.Min(1,flightElapsed/(double)flightTotal);
            Point p=Mix(takeoff,landing,Smooth(u));
            double arc=Math.Min(scale*.64,Gap(takeoff,landing)*.24);
            int room=Math.Max(0,p.Y-Screen.FromPoint(p).WorkingArea.Top-HeightPx);
            p.Y-=Math.Min(room,(int)Math.Round(4*u*(1-u)*arc));
            x=p.X;floor=p.Y;
            PaintPose(Pose.Jump,u<.14?0:u<.43?1:u<.82?2:3,side<0,-1,Point.Empty,15);
            if(u>=1)Land();
        }
        // A new surface must remain eligible for two seconds. A focus blip
        // (including Alt-Tab) never sends the cat via the taskbar.
        void Consider(long t,IntPtr target,Rectangle edge,Rectangle support){
            if(t<resumeFocus)return;
            if(target!=candidate||edge!=candidateRect){
                candidate=target;candidateRect=edge;sinceFocus=t;
            }
            if(perch!=IntPtr.Zero&&!support.IsEmpty){
                Point dest=OnRail(support,Feet.X+support.Left-rail.Left);
                if(rail!=support){
                    StopWalk();Clear();rail=support;
                    if(Gap(Feet,dest)>Math.Max(24,scale*.20)){
                        Launch(dest,perch,support,t);return;
                    }
                    anchor=dest;Ground();
                }
            }
            if(t-sinceFocus<FocusDelay)return;
            if(target==perch&&perch!=IntPtr.Zero&&!support.IsEmpty)return;
            if(target!=IntPtr.Zero&&roaming&&!snooze){
                lastAction=t;
                Launch(OnRail(edge,Feet.X),target,edge,t);
            }else if(perch!=IntPtr.Zero&&(support.IsEmpty||target!=perch)){
                Launch(new Point(Feet.X,Work.Bottom-3),IntPtr.Zero,Rectangle.Empty,t);
            }
        }
        void CheckWindow(long t){
            if(drag||busy||hidden||Airborne||t<resumeFocus)return;
            IntPtr active=Active;
            if(IsOurs(active)){sinceFocus=t;return;}
            Rectangle edge=Usable(active);
            Rectangle support=perch==active?edge:perch==IntPtr.Zero?Rectangle.Empty:Usable(perch);
            Consider(t,edge.IsEmpty?IntPtr.Zero:active,edge,support);
        }
        void DropPet(){
            Ground();Plan();ForgetFocus();
            if(!moved)return;
            IntPtr active=Active;
            Rectangle r=Usable(active);
            if(!r.IsEmpty&&x>=r.Left&&x<r.Right&&Math.Abs(floor-r.Top)<=Math.Max(30,scale/3))
                Launch(OnRail(r,Feet.X),active,r,Now);
        }
        void Recall(Screen s){
            var a=s.WorkingArea;
            var dest=new Point(a.Left+scale/2+28,a.Bottom-3);
            ForgetFocus();
            Launch(dest,IntPtr.Zero,Rectangle.Empty,Now);
        }
    }
}
