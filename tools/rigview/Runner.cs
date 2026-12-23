using System; using System.Collections.Generic; using System.IO; using Godot;
namespace Tobi;
sealed class Runner
{
    readonly RigData data; readonly RigProtoSettings tun; readonly RigSettings rig;
    static readonly bool Plain=System.Environment.GetEnvironmentVariable("PLAIN")!=null;
    static readonly string BGCOL=System.Environment.GetEnvironmentVariable("BGCOL");
    static void Back(Raster ras,int gy){if(BGCOL!=null){float v=float.Parse(BGCOL);ras.Clear(v,v,v);}else if(Dark){ras.Clear(28,28,30);if(!Plain)ras.Line(gy,52,52,56);}else{ras.Clear(236,232,224);if(!Plain)ras.Line(gy,200,194,180);}}
    static readonly bool Dark=System.Environment.GetEnvironmentVariable("DARK")!=null;
    public Runner(RigData d,RigProtoSettings t,RigSettings r){data=d;tun=t;rig=r;}
    // run mode: walk  args: walk out W H fps size bones speeds "t:speed,t:speed" dur camfollow(0/1)
    public void Run(string[] a){
        if(a[0]=="check"){Check(a);return;}
        if(a[0]=="time"){Time();return;}
        if(a[0]=="pose"){Poses(a);return;}
        if(a[0]=="posture"){Postures(a);return;}
        if(a[0]=="climb"){Climb(a);return;}
        string outp=a[1];int W=int.Parse(a[2]),H=int.Parse(a[3]);double fps=double.Parse(a[4]);int size=int.Parse(a[5]);bool bones=a[6]=="1";
        var keys=new List<(double,double)>();foreach(var k in a[7].Split(',')){var q=k.Split(':');keys.Add((double.Parse(q[0]),double.Parse(q[1])));}
        double dur=double.Parse(a[8]);bool follow=a.Length>9&&a[9]=="1";
        var actor=new RigActor(data,tun,rig);var ras=new Raster(W,H);float k0=(float)(size*rig.CanvasToSize);ras.Prepare(data,k0);
        using var fs=new BufferedStream(File.Create(outp),1<<20);var buf=new byte[W*H*3];
        double speed=0,x=follow?0:size*0.9;int n=(int)(dur*fps);int sub=Math.Max(1,(int)Math.Round(120/fps));double dt=1/(fps*sub);
        float gy=H-size*0.22f;
        for(int f=0;f<n;f++){
            for(int s=0;s<sub;s++){double t=(f+s/(double)sub)/fps;double want=0;foreach(var(q,v) in keys)if(t>=q)want=v;
                double acc=3.0;speed+=Math.Clamp(want-speed,-acc*dt,acc*dt);
                actor.Advance(dt,speed,0,default,0.05);x+=speed*size*dt;}
            float sx=follow?W*0.5f:(float)((x%(W+size*2.4))-size*0.6);
            if(Dark){ras.Clear(28,28,30);if(!Plain)ras.Line((int)gy,52,52,56);}else{ras.Clear(236,232,224);if(!Plain)ras.Line((int)gy,200,194,180);}
            float off=follow?(float)(x%(size*0.25)):0;for(float m=-off;m<W;m+=size*0.25f)ras.Rect((int)m,(int)gy,2,6,170,160,140);
            actor.Place(size,false,0);
            foreach(var L in actor.DebugLayers)ras.Layer(L,new Vector2(sx,gy),data.Layers[L.Name].Width,data.Layers[L.Name].Height);
            if(bones){foreach(var b in actor.Cat.Skeleton.Bones)ras.Seg(actor.Local(b.Pos)+new Vector2(sx,gy),actor.Local(b.End)+new Vector2(sx,gy),30,60,240);
                foreach(var l in actor.Cat.Legs){var p=actor.Local(l.Toe)+new Vector2(sx,gy);ras.Rect((int)p.X-3,(int)p.Y-3,6,6,l.Planted?255:120,l.Planted?130:120,l.Planted?0:120);}}
            for(int i=0;i<buf.Length;i++)buf[i]=(byte)Math.Clamp(ras.Frame[i]+.5f,0,255);fs.Write(buf);
        }
        Console.WriteLine(n+" frames");
    }

    // time: how long one frame of him takes (milliseconds), without the drawing itself
    void Time(){
        var actor=new RigActor(data,tun,rig);var hull=new RigHull();int points=0;foreach(var L in actor.DebugLayers)points+=L.Screen.Length;
        var all=new System.Text.Json.JsonSerializerOptions{PropertyNameCaseInsensitive=true};var sit=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,RigPosture>>(PosturesOfSettings(),all)["sit"].ToPose();
        actor.Head.TurnGoal=1;double[] sum=new double[4];int n=3000;for(int i=0;i<n+300;i++){if(i==300){Array.Clear(sum);GC.Collect();}
            long t0=System.Diagnostics.Stopwatch.GetTimestamp();actor.Advance(1/60.0,0,0,sit,0.05);long t1=System.Diagnostics.Stopwatch.GetTimestamp();actor.Place(150,false,0);long t2=System.Diagnostics.Stopwatch.GetTimestamp();hull.Begin();actor.AddPoints(hull);
            long t3=System.Diagnostics.Stopwatch.GetTimestamp();actor.Ordered();long t4=System.Diagnostics.Stopwatch.GetTimestamp();sum[0]+=t1-t0;sum[1]+=t2-t1;sum[2]+=t3-t2;sum[3]+=t4-t3;}
        double k=1000.0/System.Diagnostics.Stopwatch.Frequency/n;Console.WriteLine($"{points} points; move {sum[0]*k:0.000}, skin {sum[1]*k:0.000}, outline {sum[2]*k:0.000}, order {sum[3]*k:0.000} ms");
    }

    // check "t:speed,.." dur : foot slide and jerks at 60 fps, size 200
    void Check(string[] a){
        var keys=new List<(double,double)>();foreach(var k in a[1].Split(',')){var q=k.Split(':');keys.Add((double.Parse(q[0]),double.Parse(q[1])));}
        double dur=double.Parse(a[2]);int size=200;var actor=new RigActor(data,tun,rig);double x=0,speed=0,dt=1/60.0;
        Vector2[][] p1=null,p2=null;double worstSlide=0;var log=new List<(double,string)>();var footPrev=new Vector2[4];var was=new bool[4];
        for(int f=0;f<dur*60;f++){double t=f*dt,want=0;foreach(var(q,v) in keys)if(t>=q)want=v;speed+=Math.Clamp(want-speed,-3*dt,3*dt);
            actor.Advance(dt,speed,0,default,0.05);x+=speed*size*dt;actor.Place(size,false,0);
            var now=new Vector2[actor.DebugLayers.Count][];double jerk=0;string who="";
            for(int l=0;l<now.Length;l++){now[l]=(Vector2[])actor.DebugLayers[l].Screen.Clone();
                if(p2!=null)for(int i=0;i<now[l].Length;i++){double j=(now[l][i]-2*p1[l][i]+p2[l][i]).Length();if(j>jerk){jerk=j;who=actor.DebugLayers[l].Name;}}}
            if(a.Length>3){int q=int.Parse(a[3]);var lg=actor.Cat.Legs[q];var df=actor.Cat.Skeleton.Legs[q];var bn=actor.Cat.Skeleton.Bones;var tp=bn[df.Upper].Pos;Console.WriteLine($"{t:0.00} {(lg.Planted?"P":"s")} u={lg.U:0.00} roll={Mathf.RadToDeg(lg.Roll):0} toe={Mathf.RadToDeg(lg.ToeRoll):0} ball=({lg.Ball.X:0},{lg.Ball.Y:0}) top=({tp.X:0},{tp.Y:0}) ext={(lg.Ankle-tp).Length()/(df.L1+df.L2):0.000} up={Mathf.RadToDeg(bn[df.Upper].Angle):0} lo={Mathf.RadToDeg(bn[df.Lower].Angle):0} jerk={jerk:0.0} {who}");}
            p2=p1;p1=now;
            string slide="";
            for(int i=0;i<4;i++){var b=actor.Cat.Skeleton.Bones[actor.Cat.Skeleton.Legs[i].Toes];var w=actor.Local(b.Pos)+new Vector2((float)x,0);
                if(actor.Cat.Legs[i].Planted&&was[i]){double s=(w-footPrev[i]).Length();if(s>worstSlide){worstSlide=s;Console.WriteLine($"  slide {s:0.00} leg {i} t {t:0.00}");}if(s>0.6)slide+=$" {i}:{s:0.0}";}
                was[i]=actor.Cat.Legs[i].Planted;footPrev[i]=w;}
            log.Add((jerk,$"{t:0.00} v={speed:0.00} {who}"));if(slide!="")Console.WriteLine($"{t:0.00} v={speed:0.00} {actor.Cat.GaitName} jerk {jerk:0.0} {who} slide{slide}");
        }
        log.Sort((q,r)=>r.Item1.CompareTo(q.Item1));for(int i=0;i<14&&i<log.Count;i++)Console.WriteLine($"{log[i].Item1:0.0} {log[i].Item2}");Console.WriteLine($"median jerk {log[log.Count/2].Item1:0.0}; worst slide {worstSlide:0.00}px/frame");
    }

    // pose out W H fps size script  script: Kind:from:to:seconds[:speed[:height]],...
    void Poses(string[] a){
        int W=int.Parse(a[2]),H=int.Parse(a[3]);double fps=double.Parse(a[4]);int size=int.Parse(a[5]);
        var actor=new RigActor(data,tun,rig);var ras=new Raster(W,H);ras.Prepare(data,(float)(size*rig.CanvasToSize));
        using var fs=new BufferedStream(File.Create(a[1]),1<<20);var buf=new byte[W*H*3];float gy=H-size*0.22f;int frames=0;
        foreach(var part in a[6].Split(',')){var q=part.Split(':');bool sniff=q[0]=="Sniff";var kind=sniff?SidePose.Walk:Enum.Parse<SidePose>(q[0]);
            float u0=float.Parse(q[1]),u1=float.Parse(q[2]);double dur=double.Parse(q[3]),speed=q.Length>4?double.Parse(q[4]):0,height=q.Length>5?double.Parse(q[5]):0;
            int n=Math.Max(1,(int)Math.Round(dur*fps));
            for(int f=0;f<n;f++){for(int s=0;s<4;s++){float u=u0+(u1-u0)*(f+(s+1)/4f)/n;double blend=kind==SidePose.SlapRaise||kind==SidePose.SlapHit?rig.Slap.BlendSec:kind==SidePose.Air||kind==SidePose.Land?rig.AirBlendSec:rig.PoseBlendSec;
                    float e=kind==SidePose.Air||kind==SidePose.Land?u:RigMath.Smooth01(u);actor.Advance(1/(fps*4),speed,0,RigPoses.For(rig,kind,e,sniff),blend);}
                float uu=u0+(u1-u0)*(f+1f)/n;float lift=(float)(height*size*4*uu*(1-uu));
                if(Dark){ras.Clear(28,28,30);if(!Plain)ras.Line((int)gy,52,52,56);}else{ras.Clear(236,232,224);if(!Plain)ras.Line((int)gy,200,194,180);}actor.Place(size,false,0);var at=new Vector2(W*0.5f,gy-lift);
                foreach(var L in actor.Ordered())ras.Layer(L,at,data.Layers[L.Name].Width,data.Layers[L.Name].Height);
                var m=actor.Mouth+at;if(System.Environment.GetEnvironmentVariable("MARK")!=null)ras.Rect((int)m.X-2,(int)m.Y-2,4,4,220,40,40);
                for(int i=0;i<buf.Length;i++)buf[i]=(byte)Math.Clamp(ras.Frame[i]+.5f,0,255);fs.Write(buf);frames++;}
        }
        Console.WriteLine(frames+" frames");
    }

    // type@text@keysPerSecond: types this text (lower case, _ = space, ^ = Shift held for the next key, < = left arrow); the last second is a pause
    int typed;string lastPlace="";double typeUntil=1e9;
    void TypeKeys(RigActor actor,ref RigPose p,string life,double t,double dt,int size,bool mir){
        if(actor.Typing==null)return;bool on=life.StartsWith("type");string at=life.StartsWith("type")&&life.Split('@').Length>3?life.Split('@')[3]:"";if(at!="")lastPlace=at;bool facing=lastPlace is "front" or "low",types=on&&t<typeUntil;var place=lastPlace=="side"?RigTypePlace.Side:lastPlace=="lie"?RigTypePlace.Lie:RigTypePlace.Front;if(actor.Typing.Shown<=0)actor.Typing.At=place;bool toFront=types&&facing||actor.Typing.Shown>0&&actor.FrontThere;actor.StepFront(dt,toFront);if(actor.Front!=null&&types){actor.Front.Low=lastPlace=="low";actor.Front.View=actor.Typing.SinceKey<900?RigFrontView.Keys:RigFrontView.You;}else if(actor.Front!=null)actor.Front.View=RigFrontView.You;actor.Typing.Wanted=types&&(facing?actor.FrontThere:!actor.FrontOn&&t>0.45)&&actor.Typing.At==place;
        if(on){if(t<=dt*1.5){typed=0;typeUntil=t+double.Parse(life.Split('@')[1].Length.ToString())/double.Parse(life.Split('@')[2])+2.2;}var z=life.Split('@');double each=1/double.Parse(z[2]);
            while(typed<z[1].Length&&t>0.8+typed*each){char ch=z[1][typed];if(typed>0&&z[1][typed-1]!='^')actor.Typing.ReleaseAll();
                actor.Typing.Press(actor.Typing.Find(ch=='_'?"space":ch=='^'?"lshift":ch=='<'?"left":ch=='!'?"enter":ch=='E'?"esc":ch=='D'?"del":ch=='R'?"right":ch=='C'?"lctrl":ch=='T'?"f12":ch.ToString()));typed++;}
            if(typed==z[1].Length&&t>0.8+typed*each)actor.Typing.ReleaseAll();
            float x=actor.Typing.LooksAt*(mir?-1:1);actor.Head.GazeGoal=new Vector2(x,0.7f);if(!(lastPlace is "front" or "low"))actor.Head.TurnGoal=1-x*0.1f;}
        actor.Type(ref p,dt,size,mir);
    }

    // climb out W H fps size height hangSeconds [mirrored]: jumps at a wall, climbs, hangs, slides down and sits
    void Climb(string[] a){
        int W=int.Parse(a[2]),H=int.Parse(a[3]);double fps=double.Parse(a[4]);int size=int.Parse(a[5]);float height=float.Parse(a[6]);double hang=double.Parse(a[7]);bool mir=a.Length>8;
        var opt=new System.Text.Json.JsonSerializerOptions{PropertyNameCaseInsensitive=true};var all=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,RigPosture>>(PosturesOfSettings(),opt);var sit=all["sit"].ToPose();
        var actor=new RigActor(data,tun,rig);var climb=new RigClimb(rig.Climb);var ras=new Raster(W,H);ras.Prepare(data,(float)(size*rig.CanvasToSize));
        using var fs=new BufferedStream(File.Create(a[1]),1<<20);var buf=new byte[W*H*3];float gy=H-size*0.22f,wall=mir?size*0.25f:W-size*0.25f;int dir=mir?-1:1,frames=0;
        bool begun=false;double t=0,over=-1,dt=1/(fps*4);RigPose pose=default,last=default;float away=0.72f;
        while(over<0||t<over+1.6){
            for(int s=0;s<4;s++){t+=dt;Array.Clear(actor.Cat.LegMove);pose=RigPose.Lerp(sit,default,(float)RigMath.Smooth01((t-0.7)/0.5));
                if(over>=0)pose=RigPose.Lerp(default,sit,(float)RigMath.Smooth01((t-over-0.15)/0.7));
                if(!begun&&t>1.25){begun=true;climb.Begin(away,height);}
                if(climb.On){climb.Step(dt,ref pose,actor.Cat.LegMove);away=climb.Away;if(!climb.On)over=t;}
                bool hung=climb.Stage==RigClimbStage.Hang;double h=climb.HangSec;if(hung&&h>hang)climb.LetSlide();
                var hd=actor.Head;hd.LidsGoal=0;bool you=hung&&h>1.1&&h<hang-0.7||over>=0&&t>over+0.7;hd.TurnGoal=you?1:climb.Stage==RigClimbStage.Slide?0.5f:0;hd.TiltGoal=climb.Turn*(float)Math.PI/2*Math.Clamp(hd.Turn*2-0.2f,0,1)*0.88f;hd.PupilGoal=climb.On?0.75f:0.3f;hd.EarNearGoal=hd.EarFarGoal=climb.Stage==RigClimbStage.Slide?0.35f:0;
                actor.Advance(dt,0,0,pose,0.03);}
            Back(ras,(int)gy);ras.Rect((int)(mir?0:wall),0,mir?(int)wall:W,(int)gy,70,74,84);
            actor.WallTurn=climb.On?climb.Turn:0;actor.WallAt=new Vector2(0,-climb.Height*size)*(climb.On?1:0);actor.Place(size,mir,0);var at=new Vector2(wall-dir*away*size,gy);
            foreach(var L in actor.Ordered())ras.Layer(L,at,data.Layers[L.Name].Width,data.Layers[L.Name].Height);
            for(int i=0;i<buf.Length;i++)buf[i]=(byte)Math.Clamp(ras.Frame[i]+.5f,0,255);fs.Write(buf);frames++;if(frames%6==0)Console.Write($"{frames}:{climb.Stage}:{climb.Height:0.00} ");}
        Console.WriteLine(frames+" frames");
    }

    readonly AliveSettings alive=new();
    void Life(RigActor actor,ref RigPose p,string what,double sec,double t,double dur,int hits,Vector2 aim,ref Vector2 aimed){
        var paws=actor.Cat.LegMove;Array.Clear(paws);var head=actor.Head;head.Shake=head.ShakeX=head.EarDrag=0;actor.Cat.Puffed=what=="puffed"?1:0;actor.Cat.TailPuff=what=="scared"?1:0;
        float on=RigMath.Smooth01((float)Math.Min(t/0.4,(dur-t)/0.3));
        actor.NeckShown=what=="asleep"?1-RigMath.Smooth01((float)((t/dur-0.45)/0.4)):what=="dream"?0:1;RigLife.Still(ref p,alive.Body,sec,what=="turn"?0:1);
        switch(what){
            case "shake":{float s=RigLife.ShakeStrength(t/dur);head.EarNearGoal=head.EarFarGoal=0;RigLife.ShakeHead(head,alive.Shake,t,s);RigLife.ShakeBody(ref p,alive.Shake,t,s);break;}
            case "lash":case "angry":RigLife.Lash(ref p,alive.Temper,sec,on);break;
            case "happy":RigLife.Quiver(ref p,alive.Tail,sec,on);break;
            case "knead":RigLife.Knead(ref p,paws,alive.Knead,sec,on);break;
            case "nuzzle":RigLife.Nuzzle(ref p,alive.Nuzzle,sec,on);head.TiltGoal=RigLife.NuzzleTilt(alive.Nuzzle,sec);break;
            case "dream":RigLife.Dream(ref p,paws,alive.Dream,sec,on);break;
            case "tap":{float b=Mathf.Sin(Mathf.Pi*(float)RigMath.Frac(t/0.5));p.TailTip+=Mathf.DegToRad(30)*b*b;break;}
            case "paw":paws[(int)(t/0.5)%2==0?1:3].Y-=(float)alive.Body.PawPx*Mathf.Sin(Mathf.Pi*(float)RigMath.Frac(t/0.5));break;
            case "strike":RigLife.Strike(ref p,actor.Cat.Skeleton,alive.Swat,t*1000,hits,actor.ToCanvas(aim),ref aimed);break;
        }
    }

    static string PosturesOfSettings(){string at=System.AppContext.BaseDirectory;while(!File.Exists(Path.Combine(at,"app","content","settings.json")))at=Path.GetDirectoryName(at);
        using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(at,"app","content","settings.json")));return doc.RootElement.GetProperty("rig").GetProperty("postures").GetRawText();}
    // posture out W H fps size file.json "name:seconds,name:seconds,..."   postures as in settings.json rig.postures; "stand" = none, "turn" = he turns around.
    // Blends from one to the next over the first 0.6 s (all of it with a smooth ease). A part may go on ":blend:speed:head", head =
    // turn/gazeX/gazeY/lids/mouth/tilt/tongue/pitchDeg/pupil/earNearDeg/earFarDeg (turn 0..1.5, mouth 0..2, tilt in degrees), for example sit:2:0.6:0:1/0.5/0 .
    void Postures(string[] a){
        int W=int.Parse(a[2]),H=int.Parse(a[3]);double fps=double.Parse(a[4]);int size=int.Parse(a[5]);
        var opt=new System.Text.Json.JsonSerializerOptions{PropertyNameCaseInsensitive=true,AllowTrailingCommas=true,ReadCommentHandling=System.Text.Json.JsonCommentHandling.Skip};
        var all=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,RigPosture>>(a[6]=="settings"?PosturesOfSettings():File.ReadAllText(a[6]),opt);
        bool bones=System.Environment.GetEnvironmentVariable("BONES")!=null;
        var actor=new RigActor(data,tun,rig);var ras=new Raster(W,H);ras.Prepare(data,(float)(size*rig.CanvasToSize));
        using var fs=new BufferedStream(File.Create(a[1]),1<<20);var buf=new byte[W*H*3];float gy=H-size*0.22f;int frames=0;float lids=0,look=0;bool mir=false;string lastPosture="stand";RigPose from=default;double lifeT=0;double speed=0;
        foreach(var part in a[7].Split(',')){var q=part.Split(':');bool standing=q[0]=="stand"||q[0]=="turn";RigPosture post=standing?null:all[q[0]];RigPose to=q[0]=="turn"?from:post==null?default:post.ToPose();double dur=double.Parse(q[1]);
            double blend=q.Length>2?double.Parse(q[2]):0.6;double go=q.Length>3?double.Parse(q[3]):0;int n=(int)Math.Round(dur*fps);
            // The fifth part may be followed by ":life" = shake | lash | angry | happy | knead | nuzzle | dream | asleep | tap | paw | puffed | strikeN@x@y (sizes from the ground point)
            string life=q.Length>5?q[5]:"";Vector2 aim=default,aimed=default;int hits=1;if(life.StartsWith("strike")){var z=life.Split('@');hits=int.Parse(z[0].Substring(6));aim=new Vector2(float.Parse(z[1]),float.Parse(z[2]))*size;life="strike";}
            if(q.Length>4){var h=q[4].Split('/');float G(int i)=>h.Length>i?float.Parse(h[i]):0;var H1=actor.Head;H1.TurnGoal=G(0);H1.GazeGoal=new Vector2(G(1),G(2));lids=G(3);H1.Mouth=(RigMouth)(int)G(4);H1.TiltGoal=Mathf.DegToRad(G(5));actor.Cat.Tongue=G(6);look=Mathf.DegToRad(G(7));H1.PupilGoal=h.Length>8?G(8):0.25f;H1.EarNearGoal=Mathf.DegToRad(G(9));H1.EarFarGoal=Mathf.DegToRad(G(10));}
            else {actor.Head.TurnGoal=0;actor.Head.Mouth=RigMouth.Closed;lids=0;actor.Head.TiltGoal=0;actor.Cat.Tongue=0;look=0;actor.Head.PupilGoal=0.25f;actor.Head.EarNearGoal=actor.Head.EarFarGoal=0;}
            bool turning=q[0]=="turn",was=mir;if(turning)actor.BeginTurn(System.Environment.GetEnvironmentVariable("OLDTURN")!=null?null:lastPosture=="sit"?"sit":"stand",dur*1000,mir);else lastPosture=q[0];
            for(int f=0;f<n;f++){for(int s=0;s<4;s++){actor.Head.LidsGoal=lids;actor.EyesShut=post!=null&&post.EyesClosed&&(f/fps)>blend*0.8;double t=(f+(s+1)/4.0)/fps;float u=(float)RigMath.Smooth01(Math.Min(1,t/blend));speed+=Math.Clamp(go-speed,-0.0125,0.0125)*60/fps;var now=RigPose.Lerp(from,to,u);actor.Look(ref now,look);Life(actor,ref now,life,lifeT+=1/(fps*4),t,dur,hits,aim,ref aimed);if(turning){double tu=Math.Min(1,t/dur);mir=actor.StepTurn(tu)?!was:was;now.Drop+=(float)(rig.FlipDrop*Math.Sin(Math.PI*tu));}TypeKeys(actor,ref now,life,t,1/(fps*4),size,mir);actor.Advance(1/(fps*4),speed,0,now,life.StartsWith("type")?rig.Type.BlendSec:0);}
                Back(ras,(int)gy);
                if(life.StartsWith("hang")){var z=life.Split('@');var g=Enum.Parse<RigGrip>(z[0].Substring(4));if(f==0)actor.Hang.Begin(g,z.Length>1?int.Parse(z[1]):0);actor.Hang.To=new Vector2(0,-size*(float)rig.Hang.Heights[g==RigGrip.Body?0:(int)g-2]);actor.Hang.Swing(1/fps,z.Length>2?float.Parse(z[2])*(float)Math.Sin(f/fps*4):0,rig.Hang);}else actor.Hang.Weight=0;
                actor.Place(size,mir,0);var at=new Vector2(W*0.5f,gy);
                foreach(var L in actor.Ordered()){ras.Layer(L,at,data.Layers[L.Name].Width,data.Layers[L.Name].Height);}if(System.Environment.GetEnvironmentVariable("TOP")!=null)Console.WriteLine($"top {part.Split(':')[0]} {actor.HeadTop.X+at.X:0.0} {actor.HeadTop.Y+at.Y:0.0} {(mir?-1:1)}");
                if(bones)foreach(var b in actor.Cat.Skeleton.Bones)ras.Seg(actor.Local(b.Pos)+at,actor.Local(b.End)+at,30,60,240);
                for(int i=0;i<buf.Length;i++)buf[i]=(byte)Math.Clamp(ras.Frame[i]+.5f,0,255);fs.Write(buf);frames++;}
            if(turning){mir=!was;actor.EndTurn();}from=to;
        }
        Console.WriteLine(frames+" frames");
    }
}
