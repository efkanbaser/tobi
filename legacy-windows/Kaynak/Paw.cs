using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.IO;

namespace TobiDesk {
    // A click-through patch above the desktop, behind normal windows. No file attributes change.
    internal sealed class DesktopPatch : Overlay {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr last,string type,string name);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr handle,uint command);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr handle,IntPtr after,int x,int y,int w,int h,uint flags);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr window,ref Point point);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr window,ref NativeRect rect,IntPtr region,uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect {public int left,top,right,bottom;}
        Rectangle covered;
        public DesktopPatch(){PassThrough=true;TopMost=false;}
        static IntPtr Host(){
            foreach(string type in new[]{"Progman","WorkerW"}){
                IntPtr win=IntPtr.Zero;
                while((win=FindWindowEx(IntPtr.Zero,win,type,null))!=IntPtr.Zero)
                    if(FindWindowEx(win,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)return win;
            }
            return IntPtr.Zero;
        }
        public void Cover(Bitmap bitmap,Point origin){
            covered=new Rectangle(origin,bitmap.Size);
            Present(bitmap,origin,255);
            var host=Host();
            var above=host==IntPtr.Zero?IntPtr.Zero:GetWindow(host,3);
            if(above==Handle)above=GetWindow(Handle,3);
            Show();
            if(above!=IntPtr.Zero&&above!=Handle)
                SetWindowPos(Handle,above,origin.X,origin.Y,bitmap.Width,bitmap.Height,0x10);
        }
        // A position acknowledgement is not a paint acknowledgement. Refresh just
        // the covered cell while the wallpaper is still in front of Explorer.
        public void RepaintSource(){
            var host=Host();
            if(host==IntPtr.Zero)return;
            var view=FindWindowEx(host,IntPtr.Zero,"SHELLDLL_DefView",null);
            if(view==IntPtr.Zero)return;
            var list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
            if(list==IntPtr.Zero)list=view;
            Point p=covered.Location;
            if(!ScreenToClient(list,ref p))return;
            var rect=new NativeRect{left=p.X-2,top=p.Y-2,right=p.X+covered.Width+2,bottom=p.Y+covered.Height+2};
            const uint invalidate=1,erase=4,children=128,updateNow=256;
            RedrawWindow(list,ref rect,IntPtr.Zero,invalidate|erase|children|updateNow);
            DwmFlush();
        }
    }
    sealed partial class Tobi {
        DesktopPatch patch;
        Bitmap backdrop;
        Overlay flying;
        bool strike,usedStrike,usedCarry;
        const int Windup=610;
        void ReadBackdrop(){
            try{
                var file=Wallpaper();
                if(File.Exists(file))using(var src=Image.FromFile(file))backdrop=new Bitmap(src);
            }catch{backdrop=null;}
        }
        Bitmap PatchImage(out Rectangle box){
            Point p=new Point(pickup.X+desk.Virtual.Left,pickup.Y+desk.Virtual.Top);
            Rectangle screen=Screen.FromPoint(new Point(p.X+desk.Size/2,p.Y+desk.Size/2)).Bounds;
            int w=Math.Max(desk.Size+12,desk.Pitch.X);
            int h=Math.Max(desk.Size+14,desk.Pitch.Y);
            int pad=Math.Max(3,(int)(desk.Dpi/24));
            box=Rectangle.Intersect(screen,new Rectangle(p.X+(desk.Size-w)/2,p.Y-pad,w,h));
            if(box.IsEmpty||box.Width<1||box.Height<1)return null;
            var bmp=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(bmp)){
                // Use the same centered Fill projection as Windows.
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                if(backdrop!=null){
                    g.Clear(Color.Black); float z=Math.Max(screen.Width/(float)backdrop.Width,screen.Height/(float)backdrop.Height);
                    float bw=backdrop.Width*z,bh=backdrop.Height*z;
                    g.DrawImage(backdrop,screen.Left-box.Left+(screen.Width-bw)/2,screen.Top-box.Top+(screen.Height-bh)/2,bw,bh);
                }else g.Clear(SystemColors.Desktop);
            }
            return bmp;
        }
        void MaskSource(){
            if(patch!=null)return;
            Rectangle bounds;
            using(var img=PatchImage(out bounds)){
                if(img==null)return;
                patch=new DesktopPatch();
                patch.Cover(img,bounds.Location);
            }
        }
        void ClearEffect(){
            if(flying!=null){flying.Dispose();flying=null;}
            if(patch!=null){patch.Dispose();patch=null;}
        }
        Point PawContact(Point icon){
            // Paw tip in frame 57 is at (341,228) in a 384x256 cell.
            int dx=(int)Math.Round(149*.65*scale/160);
            int dy=(int)Math.Round((4+11*.65)*scale/160);
            int edge=desk.Size/4;
            int grip=face>0?edge:desk.Size-edge;
            return new Point(icon.X+desk.Virtual.Left+grip-face*dx,
                icon.Y+desk.Virtual.Top+desk.Size/2+dy);
        }
        bool ChooseStrike(){
            bool last=queue.Count==1&&qty>1;
            if(last&&!usedStrike)return true;
            if(last&&!usedCarry)return false;
            return rand.Next(3)==0;
        }
        int FlightMs(){
            double route=Gap(pickup,delivery);
            return Limit((int)(300+route*.54),360,1350);
        }
        Point FlightPoint(double u){
            // Low ballistic arc. Ramp down horizontal velocity at the shelf.
            double k=1-(1-u)*(1-u);
            Point p=Mix(pickup,delivery,k);
            double height=Math.Min(scale*.88,Gap(pickup,delivery)*.16);
            double room=Math.Max(0,p.Y-3);
            p.Y-=(int)Math.Round(Math.Min(room,height*4*u*(1-u)));
            return p;
        }
        void Fly(Point p){
            if(flying==null){
                flying=new Overlay{PassThrough=true};
                flying.Present(held.Image,new Point(p.X+desk.Virtual.Left,p.Y+desk.Virtual.Top),255);
                flying.Show(this);
            }else flying.Location=new Point(p.X+desk.Virtual.Left,p.Y+desk.Virtual.Top);
            lastIcon=p;
        }
        void StrikeTick(long t){
            if(phase==1){
                int step=elapsed<100?0:elapsed<210?1:elapsed<315?2:elapsed<520?3:elapsed<Windup?4:5;
                PaintPose(Pose.Strike,step,face<0,-1,Point.Empty,15);
                if(elapsed<Windup)return;
                if(desk.PositionOf(job)!=pickup)throw new InvalidOperationException("Simge yer değiştirdi.");
                MaskSource();Fly(pickup);
            }else if(phase==2){
                double u=Math.Min(1,elapsed/(double)FlightMs());
                Fly(FlightPoint(u));
                PaintPose(Pose.Strike,elapsed<100?5:elapsed<230?6:7,face<0,-1,Point.Empty,15);
                if(u<1)return;
            }else if(phase==3){
                double u=Math.Min(1,elapsed/155.0);
                Fly(new Point(delivery.X,delivery.Y-(int)Math.Round(4*u*(1-u)*Math.Min(9,delivery.Y))));
                if(u<1)return;
            }else if(phase==4){
                if(!Drop(t))return;
            }else if(phase==5){
                if(elapsed<420)return;
                FinishJob(new Point((int)x,floor));return;
            }
            phase++;elapsed=0;
        }
        bool Drop(long t){
            if(!dropSent){
                if(desk.PositionOf(job)!=pickup)throw new InvalidOperationException("Sürüklerken simgenin yeri değişti.");
                desk.MoveOne(job,delivery);
                droppedAt=t;dropSent=true;
                return false;
            }
            if(t-droppedAt<135)return false;
            if(desk.PositionOf(job)!=delivery){
                if(t-droppedAt<1500)return false;
                throw new InvalidOperationException("Windows simgeyi rafa yerleştiremedi.");
            }
            if(patch!=null)patch.RepaintSource();
            ReleaseImage(true);return true;
        }
        void FinishJob(Point feet){
            if(desk.PositionOf(job)!=delivery)throw new InvalidOperationException("Simgenin konumu değişti.");
            ClearEffect();
            queue.Remove(job);
            if(queue.Count>0){NextJob();return;}
            phase=6;elapsed=0;
            startFoot=feet;
            var area=Screen.FromPoint(feet).WorkingArea;
            int pad=(int)(.75*scale);
            sourceFoot=new Point(Limit(feet.X-face*scale/2,area.Left+pad,area.Right-pad),
                Limit(feet.Y,area.Top+HeightPx,area.Bottom));
        }
    }
}
