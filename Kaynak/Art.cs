using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.IO;

namespace TobiDesk {
    enum Pose { Sit, Blink, Swat, Type, Sleep, Walk, Bend, Jump, Stretch, Groom, Roll, Pounce, Strike, Sniff, Trot, Rest }
    sealed partial class Art:IDisposable {
        readonly Bitmap[] cells=new Bitmap[72];
        public Art(){
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("cat.png"))
            using(var sheet=new Bitmap(stream)){
                // Remove very faint background haze left in the alpha channel.
                var map=sheet.LockBits(new Rectangle(0,0,sheet.Width,sheet.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
                var rgba=new byte[map.Stride*map.Height];
                System.Runtime.InteropServices.Marshal.Copy(map.Scan0,rgba,0,rgba.Length);
                for(int k=3;k<rgba.Length;k+=4)rgba[k]=(byte)Math.Max(0,Math.Min(255,(rgba[k]-32)*255/205));
                System.Runtime.InteropServices.Marshal.Copy(rgba,0,map.Scan0,rgba.Length);
                sheet.UnlockBits(map);
                int[] rows={0,361,707,1024};
                int[,] cols={{0,367,749,1116,1536},{0,367,749,1084,1536},{0,365,731,1101,1536}};
                for(int n=0;n<12;n++){
                    int r=n/4,c=n%4;
                    cells[n]=sheet.Clone(Rectangle.FromLTRB(cols[r,c],rows[r],cols[r,c+1],rows[r+1]),PixelFormat.Format32bppPArgb);
                }
            }
            RestAtlas();
            Atlas("sheet4.png",44,new[]{0,256,512,768,1024});
            Atlas("gait.png",12,new[]{0,256,512,768,1024});
            Atlas("moves.png",28,new[]{0,295,584,771,1024});
            Rig();
        }
        int warmIndex;
        // Fill the cache while the cat is idle. Manual actions can request any
        // frame straight away without waiting for all poses to render.
        internal void Warm(){
            if(warmIndex>=gait.Length)return;
            int index=warmIndex++;
            if(gait[index]==null)WalkFrame(index%Stride,index<Stride?Pose.Walk:index<Stride*2?Pose.Sniff:Pose.Trot);
        }
        public void Dispose(){DisposeGait();foreach(var b in cells)b.Dispose();}
        static void Quality(Graphics g){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        }
        static void Round(Graphics g,Brush brush,float x,float y,float w,float h,float r){
            using(var path=new GraphicsPath()){
                path.AddArc(x,y,r,r,180,90);path.AddArc(x+w-r,y,r,r,270,90);
                path.AddArc(x+w-r,y+h-r,r,r,0,90);path.AddArc(x,y+h-r,r,r,90,90);
                path.CloseFigure();g.FillPath(brush,path);
            }
        }
        static void Keyboard(Graphics g,int key){
            using(var edge=new SolidBrush(Color.FromArgb(255,85,88,102)))
            using(var metal=new LinearGradientBrush(new Point(0,-46),new Point(0,0),Color.WhiteSmoke,Color.FromArgb(183,188,198)))
            using(var ink=new SolidBrush(Color.FromArgb(33,36,44)))
            using(var accent=new SolidBrush(Color.FromArgb(253,161,127))){
                Round(g,edge,-67,-39,134,38,6);
                Round(g,metal,-67,-41,134,38,6);
                for(int r=0;r<4;r++)for(int c=0;c<14;c++){
                    if(r==3&&c>4&&c<10)continue;
                    bool active=r==2&&(key==0&&c==7||key==1&&c==11);
                    Round(g,active?accent:ink,-63+9*c,-38+8.5f*r,(r==3&&c==4)?52:7,6,2);
                }
            }
        }
        public Bitmap Frame(int s,Pose pose,int step,bool flip,int heart){
            int width=s*2+4,height=(int)(s*1.45)+5;
            var frame=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(frame)){
                Quality(g);g.TranslateTransform(width/2,height);g.ScaleTransform(s/160f,s/160f);
                float shadowWidth=(Locomotion(pose)||pose==Pose.Strike||pose==Pose.Bend)?184:pose==Pose.Sleep?194:117;
                for(int i=1;pose!=Pose.Jump&&i<=6;i++)using(var sh=new SolidBrush(Color.FromArgb(9,28,17,16)))
                    g.FillEllipse(sh,-shadowWidth/2-i,-7-i,shadowWidth+2*i,6+i);
                if(flip)g.ScaleTransform(-1,1);
                int index=0;
                float factor=.45f,center=220,baseY=351,foot=-4;
                switch(pose){
                    case Pose.Rest:
                        index=60+step;center=restCenters[step];baseY=restFeet[step];
                        factor=step<4?.45f:step<8?.46f:.47f;break;
                    case Pose.Blink:index=1;center=211;break;
                    case Pose.Swat:index=2+step;center=step==1?209:223;baseY=353;break;
                    case Pose.Sleep:index=7;factor=.49f;center=239;baseY=339;break;
                    case Pose.Type:
                        Keyboard(g,step);
                        index=4+step;factor=.475f;center=new[]{215,217,193}[step];baseY=309;foot=-32;
                        break;
                    case Pose.Strike:index=52+step;factor=gaitScale;center=192;baseY=239;break;
                    case Pose.Walk:case Pose.Sniff:case Pose.Trot:
                        factor=gaitScale;center=192+PadX;baseY=239+PadY;break;
                    case Pose.Bend:case Pose.Jump:
                        index=(pose==Pose.Bend?20:24)+step;
                        factor=gaitScale;center=192;baseY=239;break;
                    case Pose.Stretch:index=28+step;factor=.59f;center=192;baseY=286;break;
                    case Pose.Groom:index=32+step;factor=.59f;center=205;baseY=274;break;
                    case Pose.Roll:index=36+step;factor=.62f;center=192;baseY=step==3?170:160;break;
                    case Pose.Pounce:index=40+step;factor=.61f;center=183;baseY=237;break;
                }
                var img=Locomotion(pose)?WalkFrame(step,pose):cells[index];
                g.DrawImage(img,new RectangleF(-center*factor,foot-baseY*factor,img.Width*factor,img.Height*factor));
                if(flip)g.ScaleTransform(-1,1);
                if(heart>=0){
                    float lift=heart*.602f;
                    g.TranslateTransform(29+(float)Math.Sin(heart*.099)*3,-168-lift);
                    float pop=Math.Min(1,.5f+heart*.066f);g.ScaleTransform(pop,pop);
                    using(var h=new GraphicsPath())
                    using(var brush=new SolidBrush(Color.FromArgb(Math.Min(255,(59-heart)*12),255,88,122)))
                    using(var pen=new Pen(Color.FromArgb(brush.Color.A,255,248,246),2)){
                        h.AddBezier(0,7,-23,-5,-7,-17,0,-8);
                        h.AddBezier(0,-8,7,-17,23,-5,0,7);
                        g.DrawPath(pen,h);g.FillPath(brush,h);
                    }
                }
            }
            return frame;
        }
        public static Bitmap Print(int s,int side){
            var b=new Bitmap(s,s,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(b)){
                Quality(g);g.TranslateTransform(s*.5f,s*.5f);g.RotateTransform(65*side);g.ScaleTransform(s/20f,s/20f);
                using(var ink=new SolidBrush(Color.FromArgb(64,51,60)))
                using(var pen=new Pen(Color.FromArgb(170,255,250,242),1)){
                    foreach(var r in new[]{new Rectangle(-6,0,12,8),new Rectangle(-9,-4,4,5),new Rectangle(-4,-8,4,6),new Rectangle(1,-8,4,6),new Rectangle(6,-4,4,5)}){
                        g.DrawEllipse(pen,r);g.FillEllipse(ink,r);
                    }
                }
            }
            return b;
        }
        public void Preview(string path){
            var poses=new[]{Pose.Sit,Pose.Type,Pose.Type,Pose.Swat,Pose.Blink,Pose.Sleep,Pose.Walk,Pose.Walk};
            var steps=new[]{0,0,1,1,0,0,1,2};
            using(var b=new Bitmap(1000,460))
            using(var g=Graphics.FromImage(b)){
                g.Clear(Color.FromArgb(245,241,234));g.FillRectangle(Brushes.MidnightBlue,0,230,1000,230);
                for(int k=0;k<8;k++)
                    using(var frame=Frame(150,poses[k],steps[k],k==7,k==4?8:-1))g.DrawImageUnscaled(frame,k%4*250+125-frame.Width/2,k/4*230+219-frame.Height);
                b.Save(path,ImageFormat.Png);
            }
        }
    }
}
