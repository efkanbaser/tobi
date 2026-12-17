using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
namespace TobiDesk {
    sealed partial class Art {
        // Atlas frames are independent full poses. The paws are registered to the floor line.
        void Atlas(string name,int start,int[] cuts){
            using(var raw=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using(var b=new Bitmap(raw)){
                var bits=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
                byte[] px=new byte[bits.Stride*bits.Height];Marshal.Copy(bits.Scan0,px,0,px.Length);
                for(int k=0;k<px.Length;k+=4){
                    int a=px[k+3];
                    if(start==12){
                        // White matte on the running sequence.
                        int dark=Math.Min(px[k],Math.Min(px[k+1],px[k+2]));
                        int coverage=Math.Max(0,Math.Min(255,(242-dark)*255/65));
                        if(coverage>0&&coverage<255)for(int j=k;j<k+3;j++)px[j]=(byte)Math.Max(0,255-(255-px[j])*255/coverage);
                        a=Math.Min(a,coverage);
                    }
                    px[k+3]=(byte)Math.Max(0,Math.Min(255,(a-22)*255/213));
                }
                Marshal.Copy(px,0,bits.Scan0,px.Length);b.UnlockBits(bits);
                for(int n=0;n<16;n++){
                    int r=n/4;
                    cells[n+start]=b.Clone(new Rectangle(n%4*384,cuts[r],384,cuts[r+1]-cuts[r]),PixelFormat.Format32bppPArgb);
                }
            }
        }
        static readonly int[] restCenters={209,200,200,200,189,184,184,184,182,182,182,182};
        static readonly int[] restFeet={326,311,311,311,301,303,303,303,353,353,353,353};
        void RestAtlas(){
            using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("rest.png"))
            using(var sheet=new Bitmap(data)){
                int[] cuts={0,335,657,1024};
                for(int j=0;j<12;j++){
                    int row=j/4;
                    cells[60+j]=sheet.Clone(new Rectangle(j%4*384,cuts[row],384,cuts[row+1]-cuts[row]),PixelFormat.Format32bppPArgb);
                }
            }
        }
        static readonly int[] gaitX={330,321,318,297,328,323,339,340};
        static readonly int[] gaitY={126,176,215,236,134,100,86,125};
        const float gaitScale=.65f;
        public static PointF Mouth(int s,Pose pose,int step,int direction){
            if(Locomotion(pose)){
                Joint lip=new Spine(step,pose).Bite;
                return new PointF((float)(direction*(lip.x-192)*gaitScale*s/160),(float)((-4+(lip.y-239)*gaitScale)*s/160));
            }
            int i=pose==Pose.Jump?4+step:step;
            return new PointF(direction*(gaitX[i]-192)*gaitScale*s/160f,(-4+(gaitY[i]-239)*gaitScale)*s/160f);
        }
        public void Story(string output){
            using(var im=new Bitmap(1200,660))
            using(var g=Graphics.FromImage(im)){
                g.Clear(Color.FromArgb(246,243,232));
                using(var green=new SolidBrush(Color.FromArgb(37,67,54)))g.FillRectangle(green,0,220,1200,220);
                var poses=new[]{Pose.Stretch,Pose.Groom,Pose.Roll,Pose.Pounce,Pose.Walk,Pose.Bend,Pose.Bend,Pose.Jump,Pose.Swat,Pose.Type,Pose.Blink,Pose.Sleep};
                int[] step={2,1,2,2,2,1,3,2,1,0,0,0};
                for(int i=0;i<poses.Length;i++)using(var f=Frame(176,poses[i],step[i],false,i==10?4:-1))
                    g.DrawImageUnscaled(f,(i%4)*300+150-f.Width/2,(i/4+1)*220-8-f.Height);
                im.Save(output,ImageFormat.Png);
            }
        }
    }
}
