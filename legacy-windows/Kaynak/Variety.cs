using System;
using System.Drawing;
using System.Windows.Forms;

namespace TobiDesk {
    sealed partial class Tobi {
        // Exhaust each shuffled set before refilling. Avoid repeating at the join.
        sealed class Choices {
            readonly int[] order;
            int remaining,last=-1;
            public Choices(int count){
                order=new int[count];for(int i=0;i<count;i++)order[i]=i;
            }
            public int Pick(Random r){
                if(remaining==0)remaining=order.Length;
                int index=r.Next(remaining);
                if(order[index]==last&&remaining>1)index=(index+1+r.Next(remaining-1))%remaining;
                last=order[index];order[index]=order[--remaining];order[remaining]=last;
                return last;
            }
        }
        readonly Choices walkChoices=new Choices(3),rests=new Choices(4);
        bool firstSeat=true;
        static readonly Pose[] locomotion={Pose.Walk,Pose.Sniff,Pose.Trot};
        static readonly string[] restingNames={"Dik oturuyor","Ekmek oldu","Tek patisini uzattı","Merakla sana bakıyor"};
        Pose walkStyle;
        int resting;
        long restSince;
        double routeLength,walkSpeed;
        bool restFlip;
        void NewSeat(long t){
            int previousSeat=resting;
            resting=firstSeat?1:rests.Pick(rand);
            firstSeat=false;
            if(resting==previousSeat)resting=rests.Pick(rand);
            restSince=t;
            restFlip=resting>1&&x>=Work.Left+Work.Width*.5;
            blink=t+rand.Next(2500,4400);
            another=t+rand.Next(9500,18500);
        }
        void Sitting(long t,ref Pose pose,ref int step,ref bool flip){
            bool eyes=t>blink||t-love<600;
            if(resting==0){pose=eyes?Pose.Blink:Pose.Sit;return;}
            long age=t-restSince;
            int frame=age<195?0:age<495?1:eyes?3:2;
            if(frame==2&&resting!=1&&age%6300>5090&&age%6300<5960)frame=1;
            pose=Pose.Rest;step=4*(resting-1)+frame;flip=restFlip;
        }
        void StartStride(Rectangle area){
            walkStyle=locomotion[walkChoices.Pick(rand)];
            walkSpeed=walkStyle==Pose.Trot?1.88:walkStyle==Pose.Sniff?.49:.70;
            double length=walkStyle==Pose.Trot?4.45:walkStyle==Pose.Sniff?2.20:3.6;
            int pad=(int)(scale*.8);
            double room=side>0?area.Right-pad-x:x-area.Left-pad;
            routeLength=Math.Max(0,Math.Min(scale*length,room));
        }
        string WalkLabel {
            get{return walkStyle==Pose.Sniff?"Tobi etrafı kokluyor.":walkStyle==Pose.Trot?"Tobi koşuyor!":"Tobi yürüyüşte.";}
        }
    }
}
