using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace TobiDesk {
    sealed partial class Art {
        // A stride is one full right/left cycle. Pace and the number of poses are independent.
        public const int Stride=96;
        const double CycleLength=.816;
        internal static int ApproachStep(double pixels,int scale,double progress){
            // Arrive at the grip pose on a planted foot, including on reverse trips.
            double cycles=pixels/(scale*CycleLength);
            if(cycles>=.65)cycles=Math.Round(cycles);
            return (int)Math.Round(cycles*Stride*progress)%Stride;
        }
        const int Styles=3;
        const int PadX=52,PadY=30;
        static int Style(Pose pose){return pose==Pose.Sniff?1:pose==Pose.Trot?2:0;}
        static bool Locomotion(Pose pose){return pose==Pose.Walk||pose==Pose.Sniff||pose==Pose.Trot;}
        static double LengthOf(Pose pose){return pose==Pose.Sniff?.683:pose==Pose.Trot?1.09:CycleLength;}
        public static int WalkStep(double pixels,int scale,Pose pose=Pose.Walk){
            return (int)Math.Round(pixels*Stride/(scale*LengthOf(pose)))%Stride;
        }
        readonly Bitmap[] gait=new Bitmap[Stride*Styles];
        struct Joint {
            internal double x,y;
            internal Joint(double x,double y){this.x=x;this.y=y;}
            internal Joint Rotate(double u,double v,double radians){
                double c=Math.Cos(radians),s=Math.Sin(radians);
                return Plus(c*u-s*v,s*u+c*v);
            }
            internal Joint Plus(double u,double v){return new Joint(x+u,y+v);}
        }
        // Texture pieces use the existing Tobi atlas. Only joints move, and feet
        // have a separate ankle so they can lie flat during the stance phase.
        sealed class Part:IDisposable {
            readonly Bitmap texture;
            readonly Point offset;
            readonly Joint pivot;
            readonly double angle,length;
            internal Part(Bitmap sheet,double x,double y,double bx,double by,double feather,params int[] xy){
                pivot=new Joint(x,y);angle=Math.Atan2(by-y,bx-x);
                length=Math.Sqrt((x-bx)*(x-bx)+(y-by)*(y-by));
                var p=new Point[xy.Length/2];
                for(int i=0;i<p.Length;i++)p[i]=new Point(xy[i*2],xy[i*2+1]);
                using(var outline=new GraphicsPath()){
                    outline.AddPolygon(p);
                    var bounds=Rectangle.Ceiling(outline.GetBounds());bounds.Inflate(2,2);
                    offset=bounds.Location;
                    texture=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
                    using(var g=Graphics.FromImage(texture))
                    using(var fill=new TextureBrush(sheet,WrapMode.Clamp)){
                        Quality(g);g.TranslateTransform(-offset.X,-offset.Y);
                        g.FillPath(fill,outline);
                    }
                    Feather(p,feather);
                }
            }
            void Feather(Point[] polygon,double width){
                var bits=texture.LockBits(new Rectangle(Point.Empty,texture.Size),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
                try{
                    byte[] data=new byte[bits.Stride*bits.Height];
                    System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,data,0,data.Length);
                    for(int y=0;y<bits.Height;y++)for(int x=0;x<bits.Width;x++){
                        int idx=y*bits.Stride+4*x;
                        if(data[idx+3]==0)continue;
                        double best=width*width;
                        for(int j=0;j<polygon.Length;j++){
                            var a=polygon[j];var b=polygon[(j+1)%polygon.Length];
                            double dx=b.X-a.X,dy=b.Y-a.Y,px=x+offset.X+.5-a.X,py=y+offset.Y+.5-a.Y;
                            double f=Math.Max(0,Math.Min(1,(px*dx+py*dy)/(dx*dx+dy*dy)));
                            px-=dx*f;py-=dy*f;best=Math.Min(best,px*px+py*py);
                        }
                        double opacity=Math.Min(1,Math.Sqrt(best)/width);
                        for(int j=0;j<4;j++)data[idx+j]=(byte)Math.Round(data[idx+j]*opacity);
                    }
                    System.Runtime.InteropServices.Marshal.Copy(data,0,bits.Scan0,data.Length);
                }finally{texture.UnlockBits(bits);}
            }
            internal void Place(Graphics g,Joint at,double turn=0,double stretch=1){
                var s=g.Save();
                g.TranslateTransform((float)at.x,(float)at.y);
                g.RotateTransform((float)(180*turn/Math.PI));
                if(stretch!=1){
                    float degrees=(float)(180*angle/Math.PI);
                    g.RotateTransform(degrees);g.ScaleTransform((float)stretch,1);g.RotateTransform(-degrees);
                }
                g.DrawImage(texture,(float)(offset.X-pivot.x),(float)(offset.Y-pivot.y),texture.Width,texture.Height);
                g.Restore(s);
            }
            internal void Link(Graphics g,Joint a,Joint b){
                double dx=b.x-a.x,dy=b.y-a.y;
                Place(g,a,Math.Atan2(dy,dx)-angle,Math.Sqrt(dx*dx+dy*dy)/length);
            }
            public void Dispose(){texture.Dispose();}
        }
        // The shoulder and pelvis rise over their own planted feet. The hind
        // contact precedes the fore contact in a walk, but pairs diagonally in a trot.
        struct Spine {
            internal Joint hip,chest,head,tailRoot;
            internal double pitch,pelvic,neckTurn,nod,roll,reach;
            internal Joint Bite {get{return head.Rotate(47,17,nod);}}
            internal Spine(int i,Pose mode){
                double t=i*2*Math.PI/Stride;
                bool trot=mode==Pose.Trot,low=mode==Pose.Sniff;
                double front=2*t-.44,back=front+4*Math.PI*.19;
                double wh=trot? -7+9*Math.Cos(2*t-2.05) : 6.3*Math.Cos(front);
                double rump=trot? -6+9.5*Math.Cos(2*t-1.5) : 6.6*Math.Cos(back);
                roll=Math.Sin(t-.72);
                reach=Math.Sin(2*t-.91);
                hip=new Joint(104+2.7*Math.Sin(back-.2),131+rump+1.9*Math.Sin(t+1.05));
                chest=new Joint(239+2.5*reach,132+wh+1.65*roll+(low?10:0));
                pitch=Math.Atan2(chest.y-hip.y-1,chest.x-hip.x);
                pelvic=.64*pitch+.062*Math.Sin(t+.73);
                tailRoot=hip.Rotate(-23,-26,pelvic);
                neckTurn=low?.94+.117*Math.Sin(t-.5) : trot?.27+.08*Math.Sin(2*t-1.8):.035-.05*Math.Cos(front+.34);
                nod=low?.95+.12*Math.Sin(t-.92)+.04*reach:trot?.16+.064*Math.Sin(2*t-1.8):.048*Math.Sin(front-.95)+.025*roll;
                head=chest.Rotate(49,-32,neckTurn);
                // The neck stabilises the eyes while the shoulder blades roll underneath.
                head.y-=wh*(low?.58:trot?.44:.32);
                head.x+=low?2*Math.Sin(t):1.5*Math.Sin(front+.6);
            }
        }
        Part rump,barrel,neck,head,shoulder,arm,thigh,shin,hock,toes;
        Part[] plume,pieces;
        void Rig(){
            var fur=cells[44];
            rump=new Part(fur,104,131,105,131, 9, 40,132,66,108,86,93,105,79,143,72,165,95,159,180,116,187,82,179,59,169,46,153);
            barrel=new Part(fur,104,131,239,132, 9, 95,90,119,65,220,71,240,81,251,92,262,114,260,159,243,177,212,184,183,200,149,196,109,182,90,140);
            neck=new Part(fur,239,132,288,100, 10, 196,112,212,90,240,76,275,68,297,94,306,126,290,150,269,170,237,167,209,151);
            head=new Part(fur,288,100,289,100, 10, 238,82,265,61,295,23,346,27,365,61,366,142,306,147,282,160,257,151,242,119);
            plume=new[]{
                new Part(fur,81,105,70,90,7, 32,68,82,64,96,89,99,117,69,126,40,112),
                new Part(fur,70,90,65,69,7, 24,59,82,54,92,77,88,95,79,105,37,106),
                new Part(fur,65,69,68,51,7, 23,37,72,27,87,50,84,76,35,90),
                new Part(fur,68,51,79,40,7, 27,47,56,5,83,6,95,48,79,67,40,72),
                new Part(fur,79,40,96,37,6, 48,6,103,2,110,58,78,60,58,47),
                new Part(fur,96,37,113,41,6, 77,6,125,5,141,66,88,61,80,43)
            };
            shoulder=new Part(cells[45],243,131,228,179, 12, 211,112,236,98,258,106,270,119,265,148,250,180,243,194,233,198,217,196,207,176,205,148);
            arm=new Part(cells[45],228,180,229,222, 4, 215,167,236,164,246,174,246,182,242,196,240,219,235,230,217,230,211,210,211,187);
            toes=new Part(cells[45],229,223,239,223, 3, 210,213,237,213,244,223,258,228,259,246,212,246);
            thigh=new Part(cells[46],105,133,137,169, 15, 69,112,87,97,110,94,134,105,151,122,163,145,159,177,146,192,120,192,98,183,82,171,68,149);
            shin=new Part(cells[46],137,166,128,200, 7, 108,149,138,145,156,158,157,182,146,199,141,210,130,216,116,215,108,207,104,194,101,168);
            hock=new Part(cells[44],123,201,141,225, 4, 107,198,116,188,128,187,138,194,141,209,151,224,144,232,127,231,110,219);
            pieces=new[]{rump,barrel,neck,head,shoulder,arm,toes,thigh,shin,hock};
        }
        static Joint Knee(Joint root,Joint end,double top,double low,int sign){
            double dx=end.x-root.x,dy=end.y-root.y,d=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
            double run=(top*top-low*low+d*d)/(2*d);
            double square=top*top-run*run;
            double off=sign*Math.Sqrt((square+Math.Sqrt(square*square+3600))*.5);
            return root.Plus(dx*run/d+dy*off/d,(dy*run-dx*off)/d);
        }
        // Forward kinematics of a tapered, six-link tail. The travelling wave
        // reaches the tip after the tail base, with a small out-of-plane swing.
        static readonly Joint[] links={new Joint(-11,-15),new Joint(-5,-21),new Joint(3,-18),new Joint(11,-11),new Joint(17,-3),new Joint(17,4)};
        void Tail(Graphics g,Joint joint,double t,Pose mode){
            bool trot=mode==Pose.Trot,low=mode==Pose.Sniff;
            for(int j=0;j<plume.Length;j++){
                double q=t-.35-j*.43;
                double angle=(trot?-1.14:low?-.51:-.23)+(trot?.22:.425+.047*j)*Math.Sin(q)
                    +.095*Math.Sin(2*q-.8)+(trot?-.29*j:0);
                double yaw=.43*Math.Sin(t+.9-.27*j);
                plume[j].Place(g,joint,angle,Math.Cos(yaw));
                joint=joint.Rotate(links[j].x*Math.Cos(yaw),links[j].y*Math.Cos(yaw),angle);
            }
        }
        void Leg(Graphics g,double cycle,bool fore,bool far,Spine spine,Pose mode){
            bool trot=mode==Pose.Trot,low=mode==Pose.Sniff;
            double p=cycle+(fore?0:trot?.5:.19)+(far?.5:0);
            p-=Math.Floor(p);
            double contact=trot?.395:low?.61:.565;
            double u=Math.Max(0,(p-contact)/(1-contact));
            double swing=Math.Sin(Math.PI*u);
            double lift=(fore?26:22)*(trot?1.59:low?.79:1)*swing*swing;
            // Smooth lift-off and touchdown. In stance, local X exactly cancels body travel.
            double dx=(contact/2-p+u*u*(3-2*u))*LengthOf(mode)*160/.65;
            double y=223-lift-(far?2:0),curl=swing*swing*(1.32-1.52*u);
            double sway=(far?-1:1)*spine.roll;
            var foot=new Joint((fore?236:98)+dx,y);
            if(fore){
                var socket=spine.chest.Plus(dx*.29+1.7*sway,-2.7*sway-3*swing);
                var elbow=Knee(socket,foot,49,51,-1);
                arm.Link(g,elbow,foot);
                shoulder.Link(g,socket,elbow);
            }else{
                var hip=spine.hip.Plus(dx*.13-1.7*sway,2.3*sway);
                double flex=.45+dx*.006+swing*.33;
                var heel=foot.Plus(-34*Math.Sin(flex),-34*Math.Cos(flex));
                var knee=Knee(hip,heel,48,43,1);
                hock.Link(g,heel,foot);
                shin.Link(g,knee,heel);
                thigh.Link(g,hip,knee);
            }
            toes.Place(g,foot,curl);
        }
        Bitmap WalkFrame(int i,Pose mode=Pose.Walk){
            int idx=Style(mode)*Stride+i;
            if(gait[idx]!=null)return gait[idx];
            if(pieces==null)Rig();
            double cycle=i/(double)Stride,t=cycle*2*Math.PI;
            var spine=new Spine(i,mode);
            var b=new Bitmap(384+PadX,256+PadY,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(b)){
                Quality(g);g.TranslateTransform(PadX,PadY);
                using(var far=new Bitmap(384,256,PixelFormat.Format32bppPArgb))
                using(var bg=Graphics.FromImage(far))
                using(var tone=new ImageAttributes()){
                    Quality(bg);Leg(bg,cycle,false,true,spine,mode);Leg(bg,cycle,true,true,spine,mode);
                    tone.SetColorMatrix(new ColorMatrix{Matrix00=.79f,Matrix11=.78f,Matrix22=.76f});
                    g.DrawImage(far,new Rectangle(0,0,384,256),0,0,384,256,GraphicsUnit.Pixel,tone);
                }
                Tail(g,spine.tailRoot,t,mode);
                rump.Place(g,spine.hip,spine.pelvic);
                barrel.Link(g,spine.hip,spine.chest);
                neck.Link(g,spine.chest,spine.head);
                Leg(g,cycle,false,false,spine,mode);Leg(g,cycle,true,false,spine,mode);
                head.Place(g,spine.head,spine.nod);
            }
            return gait[idx]=b;
        }
        void DisposeGait(){
            if(plume!=null)foreach(var piece in plume)piece.Dispose();
            if(pieces!=null)foreach(var piece in pieces)piece.Dispose();
            foreach(var frame in gait)if(frame!=null)frame.Dispose();
        }
    }
}
