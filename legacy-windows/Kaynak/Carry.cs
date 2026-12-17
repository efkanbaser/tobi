using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

namespace TobiDesk {
    sealed partial class Tobi {
        Desktop desk;
        Point[] goals,original;
        uint oldFlags;
        List<int> queue;
        int job,qty,phase,face;
        long phaseTime;
        Point lastIcon;
        Point startFoot,sourceFoot,targetFoot,homePos;
        IntPtr homeWindow;
        Rectangle homeRail;
        string cleanStatus;
        bool Cleaning {get{return desk!=null;}}
        void StartClean(){
            if(Cleaning||busy||drag)return;
            try{
                if(!Office.IsRoom(Wallpaper())
                    &&MessageBox.Show(panel,"Duvar kâğıdı değişmiş. Eski rafları kullanayım mı?","Tobi",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                var d=new Desktop();
                try{
                    var target=Shelves.Arrange(d.Items,d.Bounds,d.Virtual,d.Size,d.Pitch);
                    var pending=Enumerable.Range(0,target.Length).Where(i=>target[i]!=d.Items[i].At).ToList();
                    if(pending.Count==0){message="Her şey yerli yerinde. Taşınacak simge yok.";React("stretch");return;}
                    if(hidden)Toggle();StopWalk();Clear();Wake();StopPurr();activity=null;typed=swat=love=-5000;
                    if(Airborne){homePos=landing;homeWindow=landingWindow;homeRail=landingRail;flightTotal=0;}
                    else{homePos=anchor;homeWindow=perch;homeRail=rail;}
                    goals=target;queue=pending;qty=queue.Count;
                    original=d.Items.ConvertAll(e=>e.At).ToArray();oldFlags=d.Flags&5;
                    var snap=new IconLayout(d);
                    if(!IconLayout.Exists("first"))snap.Save("first");
                    snap.Save("last");
                    desk=d;desk.SetLayoutFlags(0);
                    Detach();usedStrike=usedCarry=false;ReadBackdrop();
                    if(panel!=null)panel.Hide();
                    timer.Interval=15;NextJob();
                }finally{if(desk!=d)d.Dispose();}
            }catch(Exception ex){if(Cleaning)FailClean(ex);else message="Düzenleme başlayamadı. "+ex.Message;}
        }
        static double Gap(Point a,Point b){double dx=a.X-b.X,dy=a.Y-b.Y;return Math.Sqrt(dx*dx+dy*dy);}
        static Point Mix(Point a,Point b,double k){
            return new Point((int)Math.Round(a.X+(b.X-a.X)*k),(int)Math.Round(a.Y+(b.Y-a.Y)*k));
        }
        // Explorer positions use virtual-screen coordinates. Overlay positions are screen pixels.
        int Grip(Point icon){return Limit(scale-icon.Y-10,held.Bite,desk.Size-4);}
        Point Contact(Point icon){
            PointF lip=Art.Mouth(scale,Pose.Bend,3,face);
            return new Point(icon.X+desk.Virtual.Left+desk.Size/2-(int)Math.Round(lip.X),
                icon.Y+desk.Virtual.Top+Grip(icon)-(int)Math.Round(lip.Y));
        }
        Point pickup,delivery;
        int elapsed;
        bool inTick;
        void NextJob(){
            startFoot=new Point((int)x,floor);
            job=queue.OrderBy(i=>Gap(startFoot,new Point(original[i].X+desk.Virtual.Left,original[i].Y+desk.Virtual.Top))).First();
            pickup=desk.PositionOf(job);delivery=goals[job];
            face=pickup.X<delivery.X?1:-1;
            if(Math.Min(pickup.X,delivery.X)+desk.Size/2<scale*.80)face=-1;
            else if(Math.Max(pickup.X,delivery.X)+desk.Size/2>desk.Virtual.Width-scale*.80)face=1;
            strike=ChooseStrike();
            if(strike)usedStrike=true;else usedCarry=true;
            held=new DragImage(desk.Items[job],desk.Size);
            lastIcon=pickup;sourceFoot=strike?PawContact(pickup):Contact(pickup);targetFoot=Contact(delivery);
            phaseTime=Now;phase=elapsed=0;
            cleanStatus=(qty-queue.Count+1)+" / "+qty+(strike?"   ·   Pati vuruşu   ·   ":"   ·   Ağızda taşıma   ·   ")+desk.Items[job].Name;
            tray.Text="Tobi  •  "+(qty-queue.Count+1)+" / "+qty+"   •   Paneli aç";
        }
        // A short acceleration and braking interval with steady footfalls between them.
        static double Pace(double t){
            const double ramp=.15;
            if(t<ramp)return t*t/(2*ramp*(1-ramp));
            if(t>1-ramp)return 1-Pace(1-t);
            return (t-ramp/2)/(1-ramp);
        }
        Point WalkLine(Point a,Point b,bool carrying,out int step,out int look,out bool done){
            double dist=Gap(a,b);
            double speed=Math.Max(155,scale*(carrying?1.40:1.77));
            double duration=Math.Max(240,1000*dist/(speed*.85));
            double u=Math.Min(1,elapsed/duration);
            done=u>=1;
            double k=Pace(u);
            look=carrying?face:(a.X==b.X?face:a.X<b.X?1:-1);
            step=Art.ApproachStep(dist,scale,k);
            if((b.X-a.X)*look<0)step=(Art.Stride-step)%Art.Stride;
            return Mix(a,b,k);
        }
        static double Smooth(double u){
            u=Math.Max(0,Math.Min(1,u));return u*u*(3-2*u);
        }
        // Approach, bite, lift, walk, drop, release, and step clear.
        void CarryTick(long t){
            if(inTick)return;
            inTick=true;
            try{
                if(desk.Bounds!=Screen.PrimaryScreen.Bounds||desk.Virtual!=SystemInformation.VirtualScreen)
                    throw new InvalidOperationException("Ekran boyutu değişti.");
                // A stalled Explorer call must slow the walk, never skip the intervening distance.
                elapsed+=(int)Math.Max(0,Math.Min(32,t-phaseTime));
                phaseTime=t;
                if(strike&&phase>=1&&phase<=5){StrikeTick(t);return;}
                bool done=false;
                int step=0,look=face;
                Point feet;
                Pose pose;
                if(phase==0||phase==3||phase==6){
                    bool carrying=phase==3;
                    pose=Pose.Walk;
                    feet=WalkLine(carrying?sourceFoot:startFoot,carrying?targetFoot:sourceFoot,carrying,out step,out look,out done);
                }else{
                    pose=Pose.Bend;
                    feet=phase<=2?sourceFoot:targetFoot;
                    if(phase==1||phase==5){
                        // Wait for the bite before lifting. Keep the head down briefly after release.
                        bool grab=phase==1;
                        double u=grab?(elapsed-120)/440.0:1-(elapsed-210)/410.0;
                        step=(int)Math.Round(3*Smooth(u));
                        done=elapsed>=(grab?745:620);
                    }else{
                        double u=Smooth(elapsed/530.0);
                        double bend=phase==2?1-u:u;
                        step=(int)Math.Round(bend*3);
                        done=elapsed>=530;
                    }
                }
                if(phase>=2&&phase<=4){
                    MaskSource();
                    var lip=Art.Mouth(scale,pose,step,face);
                    int reach=Grip(phase==4?delivery:pickup);
                    Point wanted;
                    if(phase==3){
                        reach=held.Bite;
                        wanted=new Point(feet.X+(int)Math.Round(lip.X)-desk.Virtual.Left-desk.Size/2,
                            feet.Y+(int)Math.Round(lip.Y)-desk.Virtual.Top-reach);
                    }else{
                        // Interpolate the muzzle path even between discrete crouch frames.
                        bool lift=phase==2;
                        Point rest=lift?pickup:delivery;
                        double up=Smooth(elapsed/530.0);
                        if(!lift)up=1-up;
                        var high=Art.Mouth(scale,Pose.Walk,0,face);
                        Point raised=new Point(feet.X+(int)Math.Round(high.X)-desk.Virtual.Left-desk.Size/2,
                            feet.Y+(int)Math.Round(high.Y)-desk.Virtual.Top-held.Bite);
                        wanted=Mix(rest,raised,up);
                        reach+=(int)Math.Round((held.Bite-reach)*up);
                    }
                    wanted.X=Limit(wanted.X,0,desk.Virtual.Width-desk.Size);
                    wanted.Y=Limit(wanted.Y,0,desk.Virtual.Height-desk.Size);
                    lastIcon=wanted;
                    feet=new Point(lastIcon.X+desk.Virtual.Left+desk.Size/2-(int)Math.Round(lip.X),
                        lastIcon.Y+desk.Virtual.Top+reach-(int)Math.Round(lip.Y));
                }
                x=feet.X;floor=feet.Y;
                if(phase>=2&&phase<=4)PresentDrag(pose,step,feet);
                else PaintPose(pose,step,look<0,-1,Point.Empty,15);
                if(!done)return;
                if(phase==1&&desk.PositionOf(job)!=pickup)
                    throw new InvalidOperationException("Simge taşımadan önce yer değiştirdi.");
                if(phase==4&&!Drop(t))return;
                if(phase==6){Complete(false);return;}
                if(phase==5){FinishJob(feet);return;}
                phase++;elapsed=0;
            }catch(Exception ex){FailClean(ex);}
            finally{inTick=false;}
        }
        void FinishClean(){if(Cleaning)try{Complete(true);}catch(Exception ex){FailClean(ex);}}
        void Complete(bool skip){
            if(skip)desk.Move(goals);
            if(!desk.Current().SequenceEqual(goals))throw new InvalidOperationException("Windows konumları doğrulamadı.");
            EndClean("Temizlik bitti. "+qty+" simge yerine yerleşti.",true);
        }
        void CancelClean(){if(Cleaning)FailClean(null);}
        void FailClean(Exception error){
            string note=error==null?"Temizlik durduruldu. ":error.Message+" ";
            try{
                if(!desk.Current().SequenceEqual(original))desk.Move(original);
                desk.SetLayoutFlags(oldFlags);
                note+=desk.Current().SequenceEqual(original)?"Önceki düzen geri geldi.":"Önceki düzen için Geri al’ı kullan.";
            }catch{try{desk.SetLayoutFlags(oldFlags);}catch{}note+="Önceki düzen için Geri al’ı kullan.";}
            EndClean(note,false);
        }
        void EndClean(string note,bool completed){
            ReleaseImage();
            if(backdrop!=null){backdrop.Dispose();backdrop=null;}
            var d=desk;desk=null;d.Dispose();
            tray.Text="Tobi  •  Paneli aç";
            cleanStatus=message=note;
            Wake();ListenWhenVisible();
            if(!closing){
                ForgetFocus();
                if(homeWindow!=IntPtr.Zero){
                    var edge=Usable(homeWindow);
                    if(edge.IsEmpty){
                        homeWindow=IntPtr.Zero;homePos.Y=Work.Bottom-3;
                    }else homePos=OnRail(edge,homePos.X+edge.Left-homeRail.Left);
                    homeRail=edge;
                }
                Launch(homePos,homeWindow,homeRail,Now);
            }
            typed=-5000;frameId=-1;another=Now+8000;
            if(completed){love=Now;Meow();}
            if(!closing&&!testing)tray.ShowBalloonTip(2200,"Tobi",note,ToolTipIcon.Info);
        }
        bool closing;
        void PaintPose(Pose pose,int step,bool flip,int heart,Point motion,int ms){
            int key=(int)pose*10000000+step*1000+(flip?500:0)+heart+1;
            int width=scale*2+4,height=(int)(scale*1.45)+5;
            var pos=new Point((int)Math.Round(x)-width/2+motion.X,floor-height+motion.Y);
            timer.Interval=ms;
            if(frameId==key&&pos==lastPos)return;
            if(frameId==key)Location=pos;
            else using(var frame=art.Frame(scale,pose,step,flip,heart))Present(frame,pos,255);
            lastPos=pos;frameId=key;
        }
    }
}
