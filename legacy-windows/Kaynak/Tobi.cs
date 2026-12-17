using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Reflection;
using System.Collections.Generic;
using Timer=System.Windows.Forms.Timer;

namespace TobiDesk {
    internal sealed partial class Tobi : Overlay {
        readonly Art art=new Art();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Timer timer=new Timer();
        static EventWaitHandle openSignal;
        readonly NotifyIcon tray=new NotifyIcon();
        readonly Random rand=new Random();
        readonly bool testing;
        long Now {get{return clock.ElapsedMilliseconds;}}
        long typed=-5000, swat=-5000, love=-5000, lastWalk, lastAction, nextWalk, nextPaw, blink=3300, nextCheck;
        int side=1, scale=150;
        int testStage;
        int exitStatus;
        bool drag, moved, walking, roaming=true, paws=true, snooze, input=true, hidden;
        Point offset, anchor, down, previous;
        IntPtr perch;
        double x, distance;
        int floor;
        int frameId=-1;
        Point lastPos;
        readonly List<Track> trail=new List<Track>();
        class Track:IDisposable {
            public Overlay win;
            public long birth;
            public Point at;
            public Bitmap ink;
            public void Dispose(){win.Dispose();ink.Dispose();}
        }
        void Plan(){nextWalk=Now+rand.Next(18000,34000);}
        static int Limit(int v,int a,int b){return Math.Max(a,Math.Min(v,b));}
        Rectangle Work {get{return Screen.FromPoint(anchor).WorkingArea;}}
        int HeightPx {get{return (int)(scale*1.12);}}
        void Ground(){
            var a=Work;
            anchor.X=Limit(anchor.X,a.Left+scale/2,a.Right-scale/2);
            anchor.Y=Limit(anchor.Y,a.Top+HeightPx,a.Bottom);
            x=anchor.X;floor=anchor.Y;
        }
        void Home(Screen s){
            walking=false;Clear();var a=s.WorkingArea;
            anchor=new Point(a.Left+scale/2+28,a.Bottom-3); Ground();Plan();
        }
        void Wake(){
            snooze=false;lastAction=Now;Plan();
        }
        void StopWalk(){
            if(!walking)return;
            walking=false;anchor=new Point((int)x,floor);Ground();Plan();
        }
        void ListenWhenVisible(){
            ObserveKeyboard(input&&!hidden&&!snooze);

        }
        void Toggle(){
            hidden=!hidden;StopPurr();Clear();
            if(hidden){activity=null;StopWalk();Hide();}else{Wake();frameId=-1;Show();Tick();}
            ListenWhenVisible();
        }
        public Tobi(bool test){
            testing=test; Text="Tobi";
            if(!testing)ReadPrefs();
            Home(Screen.PrimaryScreen);previous=Cursor.Position;ReadSound();
            tray.Text="Tobi  •  Paneli aç";tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.MouseClick+=delegate{Panel();};
            timer.Tick+=delegate{Tick();};
        }
        protected override void OnShown(EventArgs e){
            base.OnShown(e);tray.Visible=!testing;ListenWhenVisible();timer.Interval=15;timer.Start();Tick();
            if(!testing)BeginInvoke(new Action(()=>{PlaceDesktopIcon();Panel();}));
        }
        protected override void OnFormClosed(FormClosedEventArgs e){
            closing=true;timer.Stop();if(!testing)SavePrefs();if(Cleaning)CancelClean();StopPurr();if(panel!=null)panel.Dispose();timer.Dispose();if(Listen)ObserveKeyboard(false);
            Clear();tray.Visible=false;tray.Dispose();art.Dispose();base.OnFormClosed(e);
        }
        protected override void KeyActivity(){
            if(!Airborne&&activity!="pounce"&&!drag&&!snooze&&!hidden&&!Cleaning&&!busy&&Now-love>1050){typed=Now;activity=null;}
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            if(e.Clicks==2){Panel();return;}
            if(Cleaning||busy)return;
            InterruptFlight();activity=null;
            StopWalk();Wake();ListenWhenVisible();drag=true;Capture=true;moved=false;
            down=Cursor.Position;offset=new Point(down.X-(int)x,down.Y-floor);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(!drag)return;
            Point p=Cursor.Position;
            if(Math.Abs(p.X-down.X)+Math.Abs(p.Y-down.Y)>4)moved=true;
            if(moved){Detach();x=p.X-offset.X;floor=p.Y-offset.Y;anchor=new Point((int)x,floor);}
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(!drag)return;
            drag=false;Capture=false;DropPet();if(!moved)React("pet");
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            if(drag&&!Capture){drag=false;DropPet();}
        }
        void BeginWalk(){
            if(drag||snooze||hidden)return;
            if(Airborne)return;
            Clear();
            var area=perch==IntPtr.Zero?Work:rail;
            side=x<area.Left+area.Width/2?1:-1;
            StartStride(area);
            lastWalk=Now;nextPaw=Now;walking=true;distance=0;
        }
        void Clear(){
            foreach(var t in trail)t.Dispose();trail.Clear();

        }
        void Tracks(long t){
            for(int j=trail.Count-1;j>=0;j--){
                Track mark=trail[j];
                long age=t-mark.birth;
                if(age>=1650){mark.Dispose();trail.RemoveAt(j);}
                else if(age>1150)mark.win.Present(mark.ink,mark.at,(byte)Math.Round(150*Smooth((1650-age)/500.0)));
            }
            if(!walking||!paws||t<nextPaw)return;
            nextPaw=t+(walkStyle==Pose.Trot?170:walkStyle==Pose.Sniff?420:340);
            var print=new Overlay{PassThrough=true};
            print.Show(this);
            int size=Math.Max(11,scale/10);
            var at=new Point((int)x-side*scale*53/100-size/2,floor-size-((int)(distance/(scale*.23))%2)*4);
            var markNew=new Track{win=print,birth=t,at=at,ink=Art.Print(size,side)};
            trail.Add(markNew);
            print.Present(markNew.ink,at,150);
        }
        void Walk(long t){
            var r=perch==IntPtr.Zero?Work:rail;
            double left=routeLength-distance;
            double ramp=Math.Min(1,Math.Min(distance,left)/(scale*.23));
            double rate=Math.Sqrt(.08+.92*Math.Max(0,ramp));
            double delta=Math.Min(Math.Max(0,t-lastWalk),48)*scale*.001*walkSpeed*rate;lastWalk=t;
            int pad=(int)(scale*.8);
            double room=side>0?r.Right-pad-x:x-r.Left-pad;
            delta=Math.Max(0,Math.Min(delta,Math.Min(room,left)));
            distance+=delta;x+=side*delta;
            if(room<=delta||distance>=routeLength-.001){StopWalk();NewSeat(t);}
        }
        void Verify(bool ok,int error){
            if(!ok&&exitStatus==0)exitStatus=error;
        }
        void TestStep(long t){
            // Exercise the actual app without injecting keyboard input into Windows.
            if(testStage==0){
                Verify(Listen,10);Verify(Active!=Handle,11);
                KeyActivity();testStage=1;
            }else if(testStage==1&&t-typed>150){
                Verify(frameId/10000000==(int)Pose.Type,12);testStage=2;
            }else if(testStage==2&&t-typed>980){
                BeginWalk();testStage=3;
            }else if(testStage==3&&distance>scale*.25){
                Verify(trail.Count>0,13);
                Verify(Active!=Handle&&trail.TrueForAll(p=>p.win.Handle!=Active),14);
                StopWalk();snooze=true;ListenWhenVisible();testStage=4;
            }else if(testStage==4&&trail.Count==0){
                Verify(!Listen&&frameId/10000000==(int)Pose.Sleep,15);
                Verify(OwnedForms.Length==0,16);
                Wake();ListenWhenVisible();Verify(Listen,17);
                React("roll");testStage=6;
            }else if(testStage==6&&t-activityStart>=200){
                Verify(OwnedForms.Length==0&&Active!=Handle&&frameId/10000000==(int)Pose.Roll,18);testStage=5;
            }
            if(t>7600&&testStage!=5){Verify(false,20+testStage);testStage=5;}
        }
        void Tick(){
            long t=Now;
            if(testing){TestStep(t);if(testStage==5){Close();return;}}
            if(openSignal!=null&&openSignal.WaitOne(0))Panel();
            if(purrEnd>0&&t>=purrEnd)StopPurr();
            if(Cleaning){CarryTick(t);return;}
            if(hidden){timer.Interval=250;return;}
            if(!testing)CheckWindow(t);
            if(Airborne){FlyToLedge(t);return;}
            Point p=Cursor.Position;
            if(t>nextCheck&&!drag){
                nextCheck=t+1500;
                if(!Work.Contains(new Point(anchor.X,anchor.Y-1)))Ground();
            }
            if(busy){lastWalk=t;return;}
            if(t-typed<850){lastAction=t;StopWalk();Plan();}
            if(!drag&&!walking&&!snooze&&activity==null&&t-love>950&&p!=previous&&t-swat>1400&&t-typed>950&&
                Math.Abs(p.X-x)<scale*.93 && Math.Abs(p.Y-(floor-scale*.56))<scale*.55){
                swat=t;side=p.X>x?1:-1;lastAction=t;Plan();
            }
            previous=p;
            if(!walking&&!drag&&roaming&&activity==null&&!snooze&&t>nextWalk&&t-lastAction<85000)BeginWalk();
            if(walking)Walk(t);
            Tracks(t);

            if(t>blink+180)blink=t+rand.Next(2600,6900);
            bool sleeping=snooze||(!drag&&!walking&&activity==null&&t-lastAction>85000);
            Pose pose=Pose.Sit;int step=0;bool flip=false;
            Point motion=Point.Empty;
            if(!testing&&!sleeping&&!drag&&!walking&&activity==null&&t>another&&t-typed>2500&&t-swat>1500&&t-love>1500){
                if(rand.Next(3)==0)NewSeat(t);
                else{activity=moods[rand.Next(moods.Length)];activityStart=t;another=t+rand.Next(10500,19500);}
                side=x<Work.Left+Work.Width/2?1:-1;
            }
            if(drag)pose=Pose.Sit;
            else if(sleeping)pose=Pose.Sleep;
            else if(walking){pose=walkStyle;step=Art.WalkStep(distance,scale,walkStyle);flip=side<0;}
            else if(Act(t,ref pose,ref step,ref flip,ref motion)){ /* sequence sets the pose */ }
            else if(t-typed<850){pose=Pose.Type;step=t-typed<320?(int)(t/105%2):2;}
            else if(t-swat<530){pose=Pose.Swat;flip=side<0;step=(t-swat<90||t-swat>390)?0:1;}
            else Sitting(t,ref pose,ref step,ref flip);
            if(t-arranged>540&&t-arranged<620)love=t;int heart=t-love<950?(int)((t-love)/16.667):-1;
            PaintPose(pose,step,flip,heart,motion,walking||drag||activity!=null||heart>=0||trail.Count>0||t-typed<850||t-swat<530?15:(sleeping?130:45));
            if(!walking&&!drag&&!sleeping&&activity==null&&!testing)art.Warm();
        }
        [STAThread] static int Main(string[] args){
            try{SetProcessDpiAwarenessContext((IntPtr)(-4));}catch(EntryPointNotFoundException){SetProcessDPIAware();}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool test=args.Length>0&&args[0]=="--test";
            if(test)Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            if(args.Length>0&&args[0]=="--preview"){using(var a=new Art())a.Preview(args[1]);return 0;}
            if(args.Length==2&&args[0]=="--story"){using(var a=new Art())a.Story(args[1]);return 0;}
            if(args.Length==2&&args[0]=="--panel"){
                using(var cat=new Tobi(true)){
                    cat.Panel();Application.DoEvents();
                    using(var b=new Bitmap(cat.panel.Width,cat.panel.Height)){
                        cat.panel.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);
                    }
                    cat.panel.Dispose();cat.art.Dispose();cat.tray.Dispose();
                }
                return 0;
            }
            bool first;
            using(openSignal=new EventWaitHandle(false,EventResetMode.AutoReset,test?null:@"Local\Tobi.Studio.Paw4",out first)){
                if(!first&&!test){openSignal.Set();return 0;}
                using(var cat=new Tobi(test)){
                    Application.Run(cat);
                    return cat.exitStatus;
                }
            }
        }
    }
}
