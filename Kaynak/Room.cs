using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace TobiDesk {
    sealed partial class Tobi {

        bool busy;
        string message;
        long arranged=-5000;
        Form panel;
        static string Wallpaper(){
            return Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallPaper","") as string;
        }
        // On first launch from the desktop, place only this executable.
        void PlaceDesktopIcon(){
            try{
                string mine=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"tobi.exe");
                string marker=Path.Combine(settingsDir,"desk-icon.txt");
                if(!String.Equals(mine,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)
                    || !Office.IsRoom(Wallpaper())
                    || File.Exists(marker))return;
                using(var d=new Desktop()){
                    int i=d.Items.FindIndex(e=>String.Equals(e.Id,mine,StringComparison.OrdinalIgnoreCase));
                    if(i<0)return;
                    var point=Shelves.Arrange(d.Items,d.Bounds,d.Virtual,d.Size,d.Pitch)[i];
                    if(d.Items[i].At!=point){
                        if((d.Flags&5)!=0 || d.Items.Any(e=>e!=d.Items[i]&&Math.Abs(e.At.X-point.X)<d.Size+4&&Math.Abs(e.At.Y-point.Y)<d.Size+4)){
                            message="Tobi’nin masa yanına geçmesi için Masaüstünü temizle’ye bas.";
                            return;
                        }
                        d.MoveOne(i,point);
                    }
                    if(d.PositionOf(i)!=point){message="Tobi simgesi masanın yanına taşınamadı.";return;}
                    message="Tobi simgesi sandalyenin solunda.";
                    Directory.CreateDirectory(settingsDir);
                    File.WriteAllText(marker,point.ToString());
                }
            }catch(Exception){message="Tobi simgesinin konumu doğrulanamadı.";}
        }
        void Room(string action){
            if(busy||Cleaning)return;
            busy=true;StopWalk();Clear();
            try{
                using(var d=new Desktop()){
                    if(action=="look"||action=="preview"){
                        ShowRoom(d,action=="preview");return;
                    }
                    if(action=="save"){
                        new IconLayout(d).Save("saved");message="Bu dizilimi hatırlayacağım.";
                    }else{
                        var saved=new IconLayout(action,d);message=IconLayout.Apply(d,action,saved.Resolve(d),saved.flags);
                    }
                }
                if(!Visible&&!hidden)return;
                if(hidden)Toggle();
                Wake();ListenWhenVisible();typed=-5000;swat=arranged=Now;side=1;
                tray.ShowBalloonTip(2500,"Tobi",message,ToolTipIcon.Info);
            }catch(Exception ex){
                MessageBox.Show("Masaüstü işlemi tamamlanamadı.\n\n"+ex.Message+"\n"+ex.HResult.ToString("X"),"Tobi",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }finally{busy=false;}
        }
        void ShowRoom(Desktop d,bool preview){
            Point[] points=preview?Shelves.Arrange(d.Items,d.Bounds,d.Virtual,d.Size,d.Pitch):d.Current().ToArray();
            using(var form=new Form()){
                form.Text=(preview?"Tobi • Raf önizlemesi":"Tobi • Şu anki düzen")+"   |   "+d.Items.Count+" simge";
                var icons=d.Items.Select(e=>Desktop.PreviewIcon(e,d.Size)).ToArray();
                form.Disposed+=delegate{foreach(var image in icons)image.Dispose();};
                form.StartPosition=FormStartPosition.CenterScreen;
                form.TopMost=true;form.MinimizeBox=false;form.BackColor=Color.Black;
                form.ClientSize=new Size(1200,800);
                using(var bg=preview?Image.FromFile(Office.Picture()):(File.Exists(Wallpaper())?Image.FromFile(Wallpaper()):null))
                using(var font=new Font("Segoe UI",12,GraphicsUnit.Pixel))
                using(var fmt=new StringFormat{Alignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.LineLimit}){
                    form.Paint+=(sender,args)=>{
                        var g=args.Graphics;
                        float z=Math.Min(form.ClientSize.Width/(float)d.Bounds.Width,form.ClientSize.Height/(float)d.Bounds.Height);
                        g.TranslateTransform((form.ClientSize.Width-d.Bounds.Width*z)/2,(form.ClientSize.Height-d.Bounds.Height*z)/2);
                        g.ScaleTransform(z,z);g.SetClip(new Rectangle(0,0,d.Bounds.Width,d.Bounds.Height));
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        if(bg!=null){
                            float k=Math.Max(d.Bounds.Width/(float)bg.Width,d.Bounds.Height/(float)bg.Height);
                            g.DrawImage(bg,(d.Bounds.Width-bg.Width*k)/2,(d.Bounds.Height-bg.Height*k)/2,bg.Width*k,bg.Height*k);
                        }
                        for(int i=0;i<points.Length;i++){
                            var e=d.Items[i];var p=points[i];p.Offset(d.Virtual.Left-d.Bounds.Left,d.Virtual.Top-d.Bounds.Top);
                            var box=new Rectangle(p.X,p.Y,d.Size,d.Size);
                            if(String.Equals(Path.GetFileName(e.Id),"hehe.jpeg",StringComparison.OrdinalIgnoreCase)&&File.Exists(e.Id)){
                                try{using(var im=Image.FromFile(e.Id))g.DrawImage(im,box);}catch{g.FillEllipse(Brushes.Coral,box);}
                            }else g.DrawImage(icons[i],box);
                            g.DrawString(e.Name,font,Brushes.White,new RectangleF(p.X+d.Size/2-d.Pitch.X/2,p.Y+d.Size+2,d.Pitch.X,34),fmt);
                        }
                    };
                    form.Resize+=delegate{form.Invalidate();};
                    form.KeyPreview=true;form.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)form.Close();};
                    form.ShowDialog();
                }
            }
        }
    }
}
