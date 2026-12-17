using System;
using System.Drawing;
using System.IO;
using System.Media;
using System.Windows.Forms;
using MediaPlayer=System.Windows.Media.MediaPlayer;
using System.Threading;
namespace TobiDesk {
    sealed partial class Tobi {
        string activity;
        long activityStart,another=6600,purrEnd;
        static readonly string[] moods={"groom","stretch","groom","roll"};
        sealed class Sequence {
            internal Pose Pose; internal int[] Times;
            internal Sequence(Pose p,params int[] times){Pose=p;Times=times;}
        }
        static readonly Sequence stretch=new Sequence(Pose.Stretch,0,330,1,160,2,870,1,185,0,170,3,460);
        static readonly Sequence groom=new Sequence(Pose.Groom,0,280,1,195,0,175,1,250,2,185,3,215,2,145,0,240,1,215,2,165,3,240,2,190,0,250);
        static readonly Sequence roll=new Sequence(Pose.Roll,0,400,1,175,2,540,1,200,2,330,3,540,0,350);
        static readonly Sequence pounce=new Sequence(Pose.Pounce,0,450,1,210,0,105,1,145,2,310,3,140,0,440);
        static readonly Sequence paw=new Sequence(Pose.Swat,0,325,1,245,0,215,1,340,0,210);
        static readonly int[] PetSizes={100,125,150,190,235};
        void SetScale(int pixels){
            if(Cleaning||pixels==scale)return;
            StopWalk();Clear();scale=pixels;if(!Airborne)Ground();frameId=-1;
            if(!testing)SavePrefs();
            if(!hidden&&!testing)Tick();
        }
        void React(string id){
            if(Cleaning||busy||Airborne)return;
            if(hidden)Toggle();
            bool sleeping=snooze;
            StopWalk();Clear();activity=null;Wake();typed=swat=love=-5000;
            side=x<Work.Left+Work.Width/2?1:-1;
            if(id=="sleep"){
                snooze=!sleeping;
                if(snooze)StopPurr();
                else{activityStart=Now;activity="stretch";Meow();}
            }
            else if(id=="pet"){love=Now;Purr();}
            else if(id=="walk"){BeginWalk();}
            else if(id=="rest"){NewSeat(Now);message=null;}
            else{activityStart=Now;activity=id;if(id=="play"||id=="pounce")Meow();}
            ListenWhenVisible();another=Now+rand.Next(9500,18500);frameId=-1;
        }
        bool Act(long t,ref Pose pose,ref int step,ref bool flip,ref Point motion){
            if(activity==null)return false;
            Sequence q=activity=="stretch"?stretch:activity=="groom"?groom:activity=="roll"?roll:activity=="pounce"?pounce:paw;
            int elapsed=(int)(t-activityStart),left=elapsed;
            for(int j=0;j<q.Times.Length;j+=2){
                int duration=q.Times[j+1];
                if(left<duration){
                    pose=q.Pose;step=q.Times[j];flip=side<0;
                    if(q==pounce){
                        double u=Math.Max(0,Math.Min(1,(elapsed-910)/310.0));
                        motion.X=0;
                        motion.Y=(int)(-4*u*(1-u)*Math.Min(scale*.48,Math.Max(0,floor-Work.Top-scale)));
                    }
                    return true;
                }
                left-=duration;
            }
            activity=null;return false;
        }
        static string settingsDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TobiDesk");
        void ReadPrefs(){
            try{
                string path=Path.Combine(settingsDir,"studio.txt");
                if(!File.Exists(path))return;
                var data=File.ReadAllLines(path);
                int value;
                if(data.Length<4||!int.TryParse(data[0],out value))return;
                if(Array.IndexOf(PetSizes,value)>=0)scale=value;
                roaming=data[1]=="1";paws=data[2]=="1";input=data[3]=="1";
            }catch{}
        }
        void SavePrefs(){
            try{
                Directory.CreateDirectory(settingsDir);
                File.WriteAllLines(Path.Combine(settingsDir,"studio.txt"),new[]{scale.ToString(),roaming?"1":"0",paws?"1":"0",input?"1":"0"});
            }catch{}
        }
        string recordingPath;
        bool purrEnabled=true;
        string PurrLabel{get{return String.IsNullOrEmpty(recordingPath)?"Tobi’nin miyavları":Path.GetFileName(recordingPath);}}
        MediaPlayer sample;
        SoundPlayer rumble;
        void ReadSound(){
            try{
                string path=Path.Combine(settingsDir,"purr.txt");
                if(!File.Exists(path))return;
                var data=File.ReadAllLines(path);
                if(data.Length>0)purrEnabled=data[0]!="off";
                if(data.Length>1&&File.Exists(data[1]))recordingPath=data[1];
            }catch{}
        }
        void SaveSound(){
            try{Directory.CreateDirectory(settingsDir);File.WriteAllLines(Path.Combine(settingsDir,"purr.txt"),new[]{purrEnabled?"on":"off",recordingPath??""});}
            catch{message="Mırlama tercihi bu oturumda kullanılacak.";}
        }
        void PickPurr(){
            using(var dlg=new OpenFileDialog{Title="Tobi'nin mırlama kaydını seç",Filter="Ses veya video|*.wav;*.m4a;*.mp3;*.mp4;*.wma;*.mov;*.aac|Tüm dosyalar|*.*",CheckFileExists=true}){
                if(dlg.ShowDialog(panel)!=DialogResult.OK)return;
                StopPurr();recordingPath=dlg.FileName;purrEnabled=true;SaveSound();cooldown=0;message="Kaydı dinliyorum. Tobi’yi sevince de duyacaksın.";Purr();
            }
        }
        void TogglePurr(){purrEnabled=!purrEnabled;if(!purrEnabled)StopPurr();else cooldown=0;SaveSound();}
        void StopPurr(){
            if(sample!=null){sample.Close();sample=null;}
            if(rumble!=null){rumble.Stop();var src=rumble.Stream;rumble.Dispose();if(src!=null)src.Dispose();rumble=null;}
            purrEnd=0;
        }
        void Purr(){
            if(!purrEnabled||testing||Now<cooldown)return;
            StopPurr();cooldown=Now+3000;purrEnd=Now+5600;
            if(!String.IsNullOrEmpty(recordingPath)&&File.Exists(recordingPath)){
                try{
                    var player=sample=new MediaPlayer();
                    player.Volume=.62;
                    player.MediaFailed+=(s,e)=>{if(sample==player)Fallback();};
                    player.MediaOpened+=delegate{if(player==sample&&!player.HasAudio)Fallback();};
                    player.Open(new Uri(recordingPath,UriKind.Absolute));player.Play();return;
                }catch{Fallback();return;}
            }
            Voice(rand.Next(3)==0?"trill":"purr");
        }
        void Fallback(){
            StopPurr();recordingPath=null;SaveSound();message="Kayıt açılamadı. WAV veya MP3 dene. Şimdilik hazır sesi kullanıyorum.";Voice(rand.Next(3)==0?"trill":"purr");
        }
        long cooldown;
        int voiceIndex=-1;
        static readonly string[] voices={"answer","meow","chirp","soft","little","call"};
        void Meow(bool called=false){
            if(!purrEnabled||testing||Now<cooldown)return;
            StopPurr();cooldown=Now+1500;
            voiceIndex=called?0:(voiceIndex+1+rand.Next(voices.Length-1))%voices.Length;
            Voice(voices[voiceIndex]);
        }
        void Voice(string name){
            try{
                var stream=typeof(Tobi).Assembly.GetManifestResourceStream(name+".wav");
                rumble=new SoundPlayer(stream);
                rumble.Load();rumble.Play();
                purrEnd=Now+200+stream.Length/48;
            }catch{StopPurr();message="Ses çıkışını kontrol et.";}
        }
    }
}
