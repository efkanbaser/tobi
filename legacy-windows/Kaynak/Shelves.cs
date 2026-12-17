using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace TobiDesk {
    static class Shelves {
        // Front edges at x=319 and 724 in Tobi-Masa.png. Windows Fill keeps the lines flush with both edges.
        static readonly int[] fronts={230,309,389,487,570,654};
        static readonly int[] ends={130,206,286,376,461,537};
        internal const string ComputerId="{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
        const string BinId="{645FF040-5081-101B-9F08-00AA002F954E}";
        internal static bool IsComputer(Entry e){return e.Id.IndexOf(ComputerId,StringComparison.OrdinalIgnoreCase)>=0;}
        internal static bool IsBin(Entry e){return e.Id.IndexOf(BinId,StringComparison.OrdinalIgnoreCase)>=0;}
        static readonly string[][] groups={
            new[]{"Dokümanlar","LibreOffice","SumatraPDF","calibre","MPC-BE"},
            new[]{"Visual Studio","Cursor","Antigravity","Notepad++"},
            new[]{"Git Bash","GitHub Desktop","Sourcetree","Postman","SoapUI"},
            new[]{"SQL Server","DBeaver","Another Redis","Oracle VirtualBox"},
            new[]{"Google Chrome","Chrome","Gemini","Mattermost","BiP","Zoom"},
            new[]{"WireGuard","OpenVPN","PuTTY","AnyDesk","AULA"}
        };
        static int Rank(Entry item){
            string name=Path.GetFileNameWithoutExtension(item.Id);
            if(String.IsNullOrEmpty(name))name=item.Name??"";
            for(int r=0;r<groups.Length;r++){
                for(int j=0;j<groups[r].Length;j++){
                    string prefix=groups[r][j];
                    if(name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) ||
                       (prefix=="Chrome" && name.EndsWith(" - Chrome",StringComparison.OrdinalIgnoreCase)))return r*100+j;
                }
            }
            return 600;
        }
        public static Point[] Arrange(List<Entry> items,Rectangle screen,Rectangle virt,int icon,Point pitch){
            double z=Math.Max(screen.Width/1671.0,screen.Height/941.0);
            double left=screen.Left-virt.Left+(screen.Width-1671*z)/2.0,top=screen.Top-virt.Top+(screen.Height-941*z)/2.0;
            if(icon<=0 || icon+38>76*z)throw new InvalidOperationException("Windows masaüstünde küçük veya orta simgeleri seç.");
            int capacity=Math.Min(7,1+(int)Math.Floor(405*z/Math.Max(icon+10,Math.Min(77,Math.Max(70,pitch.X)))));
            if(items.Count(e=>!IsComputer(e)&&!IsBin(e))>capacity*6)throw new InvalidOperationException("Bu boyutta altı rafa en çok "+(capacity*6)+" simge sığıyor.");
            var grid=Enumerable.Range(0,6).Select(x=>new List<int>()).ToArray();
            var target=new Point[items.Count];
            var rest=new List<int>();
            Func<double,double,Point> at=(x,y)=>new Point((int)Math.Round(left+x*z-icon*.5),(int)Math.Round(top+y*z-icon));
            foreach(int i in Enumerable.Range(0,items.Count).OrderBy(i=>Rank(items[i])).ThenBy(i=>items[i].Name,StringComparer.CurrentCultureIgnoreCase)){
                if(IsComputer(items[i])){target[i]=at(1050,594);continue;}
                if(IsBin(items[i])){target[i]=at(1182,753);continue;}
                int r=Rank(items[i])/100;
                if(r<6 && grid[r].Count<capacity)grid[r].Add(i);else rest.Add(i);
            }
            foreach(int i in rest)grid.OrderBy(g=>g.Count).First().Add(i);
            for(int r=0;r<6;r++){
                int n=grid[r].Count;
                double span=Math.Min(n>=6?405:372,114*Math.Max(n-1,0));
                for(int j=0;j<n;j++){
                    double x=icon>40 ? 319+((capacity-n)/2+j)*405.0/Math.Max(1,capacity-1) : 521.5+span*(j/Math.Max(1.0,n-1)-.5);
                    double front=fronts[r]+(x-319)*(ends[r]-fronts[r])/405.0;
                    double label=Math.Min(36,Math.Max(34,pitch.Y-icon+1));
                    target[grid[r][j]]=at(x,front-label/z);
                }
            }
            var area=new Rectangle(screen.X-virt.X,screen.Y-virt.Y,screen.Width,screen.Height);
            for(int k=0;k<target.Length;k++){
                var p=target[k];
                if(!area.Contains(new Rectangle(p.X,p.Y,icon,icon)))throw new InvalidOperationException("Raflar bu ekranın dışında kalıyor.");
                for(int m=0;m<k;m++)
                    if(Math.Abs(target[m].X-p.X)<icon+4 && Math.Abs(target[m].Y-p.Y)<icon+4)
                        throw new InvalidOperationException("Simgeler çakışıyor. Windows’ta daha küçük simgeler seç.");
            }
            return target;
        }
    }
    sealed class IconLayout {
        static readonly string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TobiDesk");
        internal static string FileFor(string name){return Path.Combine(dir,name+".layout");}
        internal static bool Exists(string name){return File.Exists(FileFor(name));}
        internal uint flags;
        internal Dictionary<string,Point> pts=new Dictionary<string,Point>();
        string screen;
        static string Id(Entry e){
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(e.Id.ToUpperInvariant())));
        }
        static string Display(Desktop d){return d.Bounds.ToString()+"|"+d.Virtual+"|"+d.Dpi+"|"+d.Size;}
        public IconLayout(Desktop d){
            flags=d.Flags&5;screen=Display(d);
            foreach(var e in d.Items)pts.Add(Id(e),e.At);
        }
        public void Save(string name){
            Directory.CreateDirectory(dir);
            var path=FileFor(name);
            var temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
            using(var w=new StreamWriter(temp,false,Encoding.UTF8)){
                w.WriteLine(screen);w.WriteLine(flags);
                foreach(var p in pts)w.WriteLine(p.Key+" "+p.Value.X+" "+p.Value.Y);
            }
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }
        public IconLayout(string name,Desktop d){
            using(var r=new StreamReader(FileFor(name),Encoding.UTF8)){
                screen=r.ReadLine();if(screen!=Display(d))throw new InvalidOperationException("Ekran veya simge boyutu değişti. Eski boyuta döndüğünde tekrar deneyebilirsin.");
                flags=uint.Parse(r.ReadLine())&5;
                string line;while((line=r.ReadLine())!=null){
                    var fields=line.Split(' ');pts.Add(fields[0],new Point(int.Parse(fields[1]),int.Parse(fields[2])));
                }
            }
        }
        public Point[] Resolve(Desktop d){
            int found=0;
            var points=d.Items.ConvertAll(e=>{Point p;if(pts.TryGetValue(Id(e),out p)){found++;return p;}return e.At;}).ToArray();
            if(found==0)throw new InvalidOperationException("Kayıttaki simgeler bulunamadı.");
            return points;
        }
        public static string Apply(Desktop d,string action,Point[] target,uint goal){
            var old=new IconLayout(d);
            if(d.Items.Count==0)throw new InvalidOperationException("Görünür masaüstü simgesi yok.");
            var before=d.Items.ConvertAll(e=>e.At).ToArray();
            if(before.SequenceEqual(target)&&old.flags==goal)return "Simgeler zaten yerli yerinde.";
            if(!Exists("first"))old.Save("first");
            old.Save("last");
            try{
                d.SetLayoutFlags(0);
                d.Move(target);
                d.SetLayoutFlags(goal);
                var actual=d.Current();
                int n=actual.Where((p,i)=>Math.Abs(p.X-target[i].X)>2||Math.Abs(p.Y-target[i].Y)>2).Count();
                if(n>0 && (goal&5)==0)throw new InvalidOperationException("Windows "+n+" simgeyi istenen konuma koyamadı. İlk hedef "+target[0]+", sonuç "+actual[0]+".");
                if(n>0)return "Konumlar geri yüklendi. Windows hizalama ayarı "+n+" simgeyi yeniden hizaladı.";
                return action=="shelves"?"Raflar hazır. "+target.Length+" simgenin konumunu kontrol ettim.":"Düzen geri yüklendi. "+target.Length+" simge kontrol edildi.";
            }catch(Exception ex){
                bool restored=false;
                try{
                    if(old.flags!=(d.Flags&5)||!d.Current().SequenceEqual(before)){
                        d.SetLayoutFlags(0);d.Move(before);d.SetLayoutFlags(old.flags);
                    }
                    restored=d.Current().SequenceEqual(before)&&(d.Flags&5)==old.flags;
                }catch{try{d.SetLayoutFlags(old.flags);}catch{}}
                throw new InvalidOperationException(ex.Message+(restored?" Önceki düzen korundu.":" Panelden geri yüklemeyi tekrar dene."));
            }
        }
    }
}
