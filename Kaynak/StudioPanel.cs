using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TobiDesk {
    internal sealed partial class Tobi {
        static readonly Color StudioIvory=Color.FromArgb(249,247,240);
        static readonly Color StudioPaper=Color.FromArgb(255,253,248);
        static readonly Color StudioInk=Color.FromArgb(37,51,44);
        static readonly Color StudioMuted=Color.FromArgb(79,94,83);
        static readonly Color StudioSage=Color.FromArgb(223,232,216);
        static readonly Color StudioGreen=Color.FromArgb(35,83,62);
        static readonly Color StudioLine=Color.FromArgb(214,220,207);

        void Panel(){
            if(panel!=null&&!panel.IsDisposed){
                if(!panel.Visible)panel.Show();
                if(panel.WindowState==FormWindowState.Minimized)panel.WindowState=FormWindowState.Normal;
                panel.Activate();
                return;
            }

            var form=panel=new Form();
            form.SuspendLayout();
            form.AutoScaleDimensions=new SizeF(96,96);
            form.AutoScaleMode=AutoScaleMode.Dpi;
            form.AutoScroll=true;
            form.Text="Tobi • Ofis";
            form.Icon=tray.Icon;
            form.BackColor=StudioIvory;
            form.ClientSize=new Size(614,665);
            form.StartPosition=FormStartPosition.CenterScreen;
            form.FormBorderStyle=FormBorderStyle.FixedSingle;
            form.MaximizeBox=false;
            var fonts=new List<Font>();
            Func<string,float,FontStyle,Font> font=(name,points,style)=>{
                var result=new Font(name,points,style,GraphicsUnit.Point);
                fonts.Add(result);
                return result;
            };
            Font titleFont=font("Georgia",25,FontStyle.Regular);
            Font sectionFont=font("Georgia",15,FontStyle.Regular);
            Font bodyFont=font("Segoe UI",10,FontStyle.Regular);
            Font buttonFont=font("Segoe UI",9.5f,FontStyle.Bold);
            Font primaryFont=font("Segoe UI",11,FontStyle.Bold);

            Func<Control,string,Rectangle,Font,Color,Label> label=(owner,caption,box,fnt,ink)=>{
                var item=new Label{Text=caption,Bounds=box,Font=fnt,ForeColor=ink,BackColor=Color.Transparent,
                    TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
                owner.Controls.Add(item);
                return item;
            };
            Func<string,string,Rectangle,Action,StudioButton> button=(caption,glyph,box,action)=>{
                var item=new StudioButton{Text=caption,Glyph=glyph,Bounds=box,Font=buttonFont};
                item.Click+=delegate{action();};
                form.Controls.Add(item);
                return item;
            };

            var hero=new System.Windows.Forms.Panel{Bounds=new Rectangle(22,17,570,111),BackColor=StudioIvory};
            form.Controls.Add(hero);
            var portrait=art.Frame(188,Pose.Swat,1,false,-1);
            hero.Paint+=(sender,e)=>{
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.ScaleTransform(hero.Width/570f,hero.Height/111f);
                using(var path=StudioRound(new RectangleF(0,0,569,110),18))
                using(var tint=new LinearGradientBrush(new Rectangle(0,0,570,111),Color.FromArgb(233,240,222),Color.FromArgb(203,219,195),0f)){
                    g.FillPath(tint,path);
                    g.SetClip(path);
                    using(var glow=new SolidBrush(Color.FromArgb(90,255,253,235)))
                        g.FillEllipse(glow,397,-11,151,140);
                    using(var ring=new Pen(Color.FromArgb(108,255,253,235),1.4f))
                        g.DrawEllipse(ring,392,-16,161,150);
                    g.DrawImage(portrait,new Rectangle(315,-67,320,231));
                }
            };
            label(hero,"Tobi",new Rectangle(19,12,245,53),titleFont,StudioGreen);
            label(hero,"Ofis  /  Altı raf",new Rectangle(22,65,287,25),bodyFont,StudioMuted);

            var start=button("Tobi toplasın","spark",new Rectangle(410,139,182,47),()=>{
                message=null;
                StartClean();
            });
            Action refreshLayouts=null;
            var setup=button("Odayı sığdır ve raflara diz","shelf",new Rectangle(22,139,376,47),()=>{
                if(Cleaning||busy)return;
                busy=true;
                try{
                    StopWalk();Clear();message=Office.Apply();Wake();arranged=Now;
                }catch(Exception ex){
                    message="Düzen uygulanamadı.";
                    MessageBox.Show(form,ex.Message,"Tobi • Ofis",MessageBoxButtons.OK,MessageBoxIcon.Information);
                }finally{busy=false;refreshLayouts();form.Activate();}
            });
            setup.Font=primaryFont;
            setup.Primary=true;
            start.Font=primaryFont;
            var stop=button("Temizliği durdur","stop",new Rectangle(22,139,279,47),CancelClean);
            var skip=button("Animasyonu atla","play",new Rectangle(313,139,279,47),FinishClean);
            var status=label(form,"",new Rectangle(24,190,565,39),bodyFont,StudioMuted);
            status.AccessibleName="Tobi’nin durumu";

            label(form,"Masaüstü düzeni",new Rectangle(22,231,282,30),sectionFont,StudioInk);
            var placeComputer=button("Bu Bilgisayar’ı masaya koy","home",new Rectangle(311,228,281,34),()=>{
                if(Cleaning||busy)return;
                busy=true;
                try{
                    StopWalk();Clear();message=Office.PlaceComputer();Wake();arranged=Now;
                }catch(Exception ex){
                    message="Windows masaüstünü kontrol et.";
                    MessageBox.Show(form,ex.Message,"Tobi • Ofis",MessageBoxButtons.OK,MessageBoxIcon.Information);
                }finally{busy=false;refreshLayouts();form.Activate();}
            });
            var roomActions=new List<StudioButton>();
            roomActions.Add(placeComputer);
            StudioButton undoButton=null, firstButton=null, savedButton=null;
            refreshLayouts=()=>{
                bool available=!Cleaning&&!busy;
                foreach(var item in roomActions)item.Enabled=available;
                undoButton.Enabled=available&&IconLayout.Exists("last");
                firstButton.Enabled=available&&IconLayout.Exists("first");
                savedButton.Enabled=available&&IconLayout.Exists("saved");
            };
            Action<string> arrange=action=>{
                message=null;
                Room(action);
                refreshLayouts();
            };
            roomActions.Add(button("Mevcut düzen","grid",new Rectangle(22,269,182,35),()=>arrange("look")));
            roomActions.Add(button("Rafları önizle","shelf",new Rectangle(216,269,182,35),()=>arrange("preview")));
            roomActions.Add(button("Düzeni hatırla","save",new Rectangle(410,269,182,35),()=>arrange("save")));
            roomActions.Add(undoButton=button("Son düzeni geri al","undo",new Rectangle(22,310,182,35),()=>arrange("last")));
            roomActions.Add(firstButton=button("İlk düzene dön","undo",new Rectangle(216,310,182,35),()=>arrange("first")));
            roomActions.Add(savedButton=button("Hatırlanan düzen","save",new Rectangle(410,310,182,35),()=>arrange("saved")));

            label(form,"Tobi ile vakit geçir",new Rectangle(22,354,460,30),sectionFont,StudioInk);
            string[] poses={"Sev","Pati ver","Gerin","Patini yala","Yuvarlan","Atla","Gezdir","Uyut"};
            string[] reactions={"pet","play","stretch","groom","roll","pounce","walk","sleep"};
            string[] symbols={"heart","paw","spark","spark","undo","paw","paw","moon"};
            var reactionButtons=new List<StudioButton>();
            for(int n=0;n<reactions.Length;n++){
                string reaction=reactions[n];
                reactionButtons.Add(button(poses[n],symbols[n],new Rectangle(22+n%4*145,389+n/4*41,135,35),()=>React(reaction)));
            }
            var sleepButton=reactionButtons[reactionButtons.Count-1];

            label(form,"Tercihler",new Rectangle(22,474,440,30),sectionFont,StudioInk);
            Action togglePaws=()=>{paws=!paws;if(!paws)Clear();};
            var auto=button("Serbest dolaş","check",new Rectangle(22,508,182,34),()=>{roaming=!roaming;if(!roaming)StopWalk();Plan();});
            var prints=button("Pati izi bırak","check",new Rectangle(216,508,182,34),togglePaws);
            var keyboard=button("Yazarken eşlik et","check",new Rectangle(410,508,182,34),()=>{input=!input;typed=-5000;ListenWhenVisible();});
            var show=button("Tobi’yi gizle","eye",new Rectangle(22,548,182,34),Toggle);
            var home=button("Bu ekrana çağır","home",new Rectangle(216,548,182,34),()=>{
                Recall(Screen.FromControl(form));Meow(true);
                if(hidden)Toggle();
                Wake();
                ListenWhenVisible();
            });
            label(form,"Boyut",new Rectangle(410,548,46,34),bodyFont,StudioMuted);
            var sizeText=label(form,"",new Rectangle(491,548,66,34),buttonFont,StudioInk);
            sizeText.TextAlign=ContentAlignment.MiddleCenter;
            sizeText.Name="CurrentSize";
            StudioButton smaller=null,bigger=null;
            Action refreshSize=()=>{
                sizeText.Text=scale+" px";
                smaller.Enabled=!Cleaning&&scale>PetSizes[0];
                bigger.Enabled=!Cleaning&&scale<PetSizes[PetSizes.Length-1];
            };
            Action<int> changeSize=delta=>{
                int index=Array.IndexOf(PetSizes,scale);
                SetScale(PetSizes[Limit(index+delta,0,PetSizes.Length-1)]);
                refreshSize();
            };
            smaller=button("−",null,new Rectangle(456,548,35,34),()=>changeSize(-1));
            bigger=button("+",null,new Rectangle(557,548,35,34),()=>changeSize(1));
            smaller.Name="Smaller";bigger.Name="Bigger";
            smaller.AccessibleName="Tobi’yi küçült";bigger.AccessibleName="Tobi’yi büyüt";
            smaller.Font=bigger.Font=font("Segoe UI",14,FontStyle.Regular);
            refreshSize();

            var purr=button("Sesler açık","check",new Rectangle(22,588,182,34),TogglePurr);
            button("Mırlama sesi seç","music",new Rectangle(216,588,182,34),PickPurr);
            var recording=button("Miyavla","music",new Rectangle(410,588,182,34),()=>{
                if(recordingPath!=null){StopPurr();cooldown=0;recordingPath=null;SaveSound();message="Tobi’nin kendi mırlamasına döndük.";Purr();}
                else Meow();
            });

            var purrInfo=new ToolTip();
            purrInfo.SetToolTip(auto,"Açıkken Tobi uygun pencereye 2 saniye sonra zıplar. Yer yoksa görev çubuğuna iner.");
            purrInfo.SetToolTip(home,"Tobi bu ekranın sol alt köşesine zıplar.");

            var hide=button("Paneli gizle","minus",new Rectangle(22,628,153,32),()=>form.Hide());
            hide.Quiet=true;
            var seat=button("Oturuş değiştir","paw",new Rectangle(216,628,182,32),()=>React("rest"));
            reactionButtons.Add(seat);
            purrInfo.SetToolTip(seat,"Dik oturuş, ekmek, tek pati ve meraklı bakış arasında geç.");
            purrInfo.SetToolTip(reactionButtons[6],"Her gezintide yürüyüş, koklama ve kısa koşu arasından seçim yapar.");
            var exit=button("Tobi’den çık","exit",new Rectangle(448,628,144,32),()=>{
                Close();
                if(!form.IsDisposed)form.Dispose();
            });
            exit.Quiet=true;
            form.FormClosing+=(sender,e)=>{
                if(e.CloseReason==CloseReason.UserClosing&&Visible&&tray.Visible){
                    e.Cancel=true;
                    form.Hide();
                }
                else if(e.CloseReason==CloseReason.UserClosing&&hidden&&tray.Visible){
                    e.Cancel=true;
                    form.Hide();
                }
            };
            form.Resize+=delegate{
                if(form.WindowState==FormWindowState.Minimized&&tray.Visible){
                    form.Hide();
                    form.WindowState=FormWindowState.Normal;
                }
            };

            bool? wasCleaning=null;
            Action update=()=>{
                bool cleaning=Cleaning;
                setup.Visible=start.Visible=!cleaning;setup.Enabled=!busy;
                stop.Visible=skip.Visible=cleaning;
                if(wasCleaning!=cleaning){
                    wasCleaning=cleaning;
                    refreshLayouts();

                }
                foreach(var item in reactionButtons)item.Enabled=!cleaning&&!Airborne;
                string statusText=cleaning?cleanStatus:Airborne?"Tobi zıplıyor…":walking?WalkLabel:
                    restSince>0&&Now-restSince<4200&&!hidden&&!snooze&&activity==null&&message==null?restingNames[resting]+".":
                    (message??cleanStatus??"Serbest dolaş açıksa Tobi, 2 saniye aktif kalan uygun pencerenin üstüne zıplar.");
                if(status.Text!=statusText)status.Text=statusText;
                auto.Selected=roaming;
                prints.Selected=paws;
                keyboard.Selected=input;
                purr.Selected=purrEnabled;
                recording.Enabled=purrEnabled||recordingPath!=null;
                purr.Text=purrEnabled?"Sesler açık":"Sesler kapalı";
                string recordingName=recordingPath==null?"Miyavla":"Kendi sesine dön";
                if(recording.Text!=recordingName){
                    recording.Text=recordingName;
                    purrInfo.SetToolTip(recording,PurrLabel);
                }
                show.Text=hidden?"Tobi’yi göster":"Tobi’yi gizle";
                sleepButton.Text=snooze?"Uyandır":"Uyut";
                home.Enabled=show.Enabled=!cleaning;
                hide.Visible=tray.Visible;
                refreshSize();
            };
            var refresh=new System.Windows.Forms.Timer{Interval=120};
            refresh.Tick+=delegate{if(form.Visible)update();};
            form.Activated+=delegate{refreshLayouts();update();};
            form.VisibleChanged+=delegate{if(form.Visible)update();};
            form.Disposed+=delegate{
                refresh.Dispose();
                purrInfo.Dispose();
                portrait.Dispose();
                foreach(var item in fonts)item.Dispose();
            };
            form.ResumeLayout(false);
            form.PerformLayout();
            var working=Screen.FromPoint(Cursor.Position).WorkingArea;
            form.Size=new Size(Math.Min(form.Width,working.Width),Math.Min(form.Height,working.Height));
            refresh.Start();
            form.Show();
        }

        static GraphicsPath StudioRound(RectangleF rect,float radius){
            var path=new GraphicsPath();
            float curve=radius*2;
            path.AddArc(rect.Left,rect.Top,curve,curve,180,90);
            path.AddArc(rect.Right-curve,rect.Top,curve,curve,270,90);
            path.AddArc(rect.Right-curve,rect.Bottom-curve,curve,curve,0,90);
            path.AddArc(rect.Left,rect.Bottom-curve,curve,curve,90,90);
            path.CloseFigure();
            return path;
        }

        sealed class StudioButton : Button {
            public string Glyph;
            public bool Primary,Quiet;
            bool selected,hover,pressed;
            public bool Selected{
                get{return selected;}
                set{if(selected!=value){selected=value;Invalidate();}}
            }
            public StudioButton(){
                FlatStyle=FlatStyle.Flat;
                FlatAppearance.BorderSize=0;
                BackColor=StudioIvory;
                UseVisualStyleBackColor=false;
                Cursor=Cursors.Hand;
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
            }
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=pressed=false;Invalidate();}
            protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=e.Button==MouseButtons.Left;Invalidate();}
            protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;
                g.Clear(StudioIvory);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                float dpi=g.DpiX/96f;
                var rect=new RectangleF(.75f,.75f,Width-1.5f,Height-1.5f);
                Color fill=Quiet?StudioIvory:StudioPaper;
                Color ink=StudioGreen;
                if(Selected||hover)fill=StudioSage;
                if(Primary){
                    ink=Color.FromArgb(255,253,245);
                    fill=hover?Color.FromArgb(48,106,77):StudioGreen;
                }
                if(!Enabled){fill=StudioIvory;ink=Color.FromArgb(118,126,117);}
                if(pressed)fill=ControlPaint.Dark(fill,.17f);
                using(var path=StudioRound(rect,10*dpi))
                using(var brush=new SolidBrush(fill))
                using(var pen=new Pen(Focused?StudioGreen:StudioLine,Focused?1.9f*dpi:1f)){
                    g.FillPath(brush,path);
                    if((!Quiet&&!Primary)||Focused)g.DrawPath(pen,path);
                }
                if(Glyph==null){
                    TextRenderer.DrawText(g,Text,Font,ClientRectangle,ink,TextFormatFlags.HorizontalCenter|
                        TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
                    return;
                }
                var measured=TextRenderer.MeasureText(g,Text,Font,new Size(int.MaxValue,Height),
                    TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
                int icon=(int)(15*dpi), padding=(int)(9*dpi);
                int x=Math.Max(padding,(Width-measured.Width-icon-padding)/2);
                var state=g.Save();
                g.TranslateTransform(x,(Height-icon)*.5f);
                g.ScaleTransform(dpi,dpi);
                DrawStudioGlyph(g,Glyph,ink,Selected);
                g.Restore(state);
                int left=x+icon+padding;
                TextRenderer.DrawText(g,Text,Font,new Rectangle(left,0,Math.Max(0,Width-left-padding/2),Height),ink,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
                    TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
            }
        }

        static void DrawStudioGlyph(Graphics g,string id,Color color,bool selected){
            using(var pen=new Pen(color,1.45f))
            using(var brush=new SolidBrush(color)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                pen.LineJoin=LineJoin.Round;
                switch(id){
                    case "spark":
                        g.DrawPolygon(pen,new[]{new PointF(7,1),new PointF(8.4f,5.6f),new PointF(13,7),
                            new PointF(8.4f,8.4f),new PointF(7,13),new PointF(5.6f,8.4f),new PointF(1,7),new PointF(5.6f,5.6f)});
                        g.DrawLine(pen,13,1,13,4);g.DrawLine(pen,11.5f,2.5f,14.5f,2.5f);
                        break;
                    case "heart":
                        using(var heart=new GraphicsPath()){
                            heart.AddBezier(7.5f,13,1,8,0,6,2.7f,3);
                            heart.AddBezier(2.7f,3,4.5f,1.5f,6.5f,2.5f,7.5f,4);
                            heart.AddBezier(7.5f,4,8.5f,2.5f,10.5f,1.5f,12.3f,3);
                            heart.AddBezier(12.3f,3,15,6,14,8,7.5f,13);
                            g.DrawPath(pen,heart);
                        }
                        break;
                    case "moon":
                        using(var moon=new GraphicsPath()){
                            moon.AddBezier(11.7f,10.9f,4.8f,12.6f,2.7f,6.6f,6.1f,2.1f);
                            moon.AddBezier(6.1f,2.1f,-3.3f,6.1f,3.4f,17.8f,11.7f,10.9f);
                            g.DrawPath(pen,moon);
                        }
                        break;
                    case "paw":
                        g.FillEllipse(brush,4,7,8,6);
                        g.FillEllipse(brush,1.6f,4.4f,3,3.2f);g.FillEllipse(brush,5.4f,2,3,3.7f);
                        g.FillEllipse(brush,9.4f,2,3,3.7f);g.FillEllipse(brush,12.1f,5.3f,2.7f,3.3f);
                        break;
                    case "grid":
                        for(int y=2;y<14;y+=7)for(int x=2;x<14;x+=7)g.DrawRectangle(pen,x,y,4,4);
                        break;
                    case "shelf":
                        g.DrawRectangle(pen,2,2,11,11);g.DrawLine(pen,2,7,13,7);
                        g.DrawLine(pen,5,4,8,4);g.DrawLine(pen,6,10,10,10);
                        break;
                    case "save":
                        g.DrawPolygon(pen,new[]{new Point(4,2),new Point(11,2),new Point(11,13),
                            new Point(7,10),new Point(4,13)});
                        break;
                    case "undo":
                        g.DrawLines(pen,new[]{new Point(6,1),new Point(2,5),new Point(6,9)});
                        g.DrawLine(pen,3,5,9,5);g.DrawArc(pen,5,5,8,8,270,180);
                        break;
                    case "play":
                        g.DrawPolygon(pen,new[]{new Point(4,2),new Point(12,7),new Point(4,12)});
                        break;
                    case "stop":
                        g.DrawRectangle(pen,3,3,9,9);
                        break;
                    case "check":
                        if(selected){
                            g.FillEllipse(brush,1,1,13,13);
                            using(var light=new Pen(StudioPaper,1.35f))
                                g.DrawLines(light,new[]{new Point(4,7),new Point(7,10),new Point(11,5)});
                        }else g.DrawEllipse(pen,1,1,13,13);
                        break;
                    case "eye":
                        using(var eye=new GraphicsPath()){
                            eye.AddBezier(1,7,4.5f,1.7f,10.5f,1.7f,14,7);
                            eye.AddBezier(14,7,10.5f,12.3f,4.5f,12.3f,1,7);
                            g.DrawPath(pen,eye);
                        }
                        g.FillEllipse(brush,5.7f,5.2f,3.6f,3.6f);
                        break;
                    case "home":
                        g.DrawLines(pen,new[]{new Point(1,7),new Point(7,2),new Point(14,7)});
                        g.DrawLines(pen,new[]{new Point(3,6),new Point(3,13),new Point(12,13),new Point(12,6)});
                        break;
                    case "minus":
                        g.DrawLine(pen,2,8,13,8);
                        break;
                    case "music":
                        g.DrawLines(pen,new[]{new Point(6,11),new Point(6,3),new Point(13,1),new Point(13,9)});
                        g.FillEllipse(brush,1,9,6,4);g.FillEllipse(brush,8,7,6,4);
                        break;
                    case "exit":
                        g.DrawLines(pen,new[]{new Point(6,2),new Point(2,2),new Point(2,13),new Point(6,13)});
                        g.DrawLine(pen,6,7,13,7);
                        g.DrawLines(pen,new[]{new Point(10,4),new Point(13,7),new Point(10,10)});
                        break;
                }
            }
        }
    }
}
