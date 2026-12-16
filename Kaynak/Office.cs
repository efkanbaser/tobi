using System;
using System.Runtime.InteropServices;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
using System.Linq;
namespace TobiDesk {
[ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IWall {
 void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.LPWStr)]string path);
 [return:MarshalAs(UnmanagedType.LPWStr)]string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string id);
 [return:MarshalAs(UnmanagedType.LPWStr)]string GetMonitorDevicePathAt(uint n);
 uint GetMonitorDevicePathCount();
 void GetMonitorRect();
 void SetBackgroundColor(uint color);
 uint GetBackgroundColor();
 void SetPosition(int p);
 int GetPosition();
}

    internal static class Office {
        internal static string Picture(){
            string path=Path.Combine(Application.StartupPath,"Tobi-Masa.png");
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("office.png")){
                if(File.Exists(path)&&new FileInfo(path).Length==stream.Length)return path;
                string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TobiDesk","Wallpaper");
                Directory.CreateDirectory(dir);
                path=Path.Combine(dir,"Tobi-Masa.png");
                if(!File.Exists(path)){
                    using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))stream.CopyTo(output);
                }
                if(new FileInfo(path).Length!=stream.Length)throw new IOException("Tobi duvar kâğıdını kontrol et.");
                return path;
            }
        }
        // Windows can expose its JPEG cache file instead of the requested PNG.
        internal static bool IsRoom(string file){
            if(String.Equals(Path.GetFileName(file),"Tobi-Masa.png",StringComparison.OrdinalIgnoreCase))return true;
            if(String.IsNullOrEmpty(file)||!File.Exists(file))return false;
            try{
                using(var img=new System.Drawing.Bitmap(file)){
                    if(img.Width!=1671 || img.Height!=941)return false;
                    int[] lines={180,257,337,431,515,595};
                    return lines.All(y=>Enumerable.Range(y-1,3).Any(v=>img.GetPixel(522,v).R>110))
                        && img.GetPixel(0,708).R>80 && img.GetPixel(1670,920).R>80;
                }
            }catch{return false;}
        }
        static bool Matches(IWall wall,string[] ids){
            if(ids.All(id=>IsRoom(wall.GetWallpaper(id))))return true;
            string common=wall.GetWallpaper(null);
            return IsRoom(common);
        }
        [DllImport("shell32.dll")]
        static extern void SHChangeNotify(int change,uint flags,IntPtr first,IntPtr second);
        [DllImport("shell32.dll")]
        static extern int SHGetSpecialFolderLocation(IntPtr owner,int folder,out IntPtr pidl);
        internal static string PlaceComputer(){
            bool found;
            using(var check=new Desktop())found=check.Items.Any(Shelves.IsComputer);
            if(found)return Apply();
            // Show Windows' own desktop object without creating a .lnk.
            using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel")){
                key.SetValue(Shelves.ComputerId,0,Microsoft.Win32.RegistryValueKind.DWord);
            }
            IntPtr desktop;
            if(SHGetSpecialFolderLocation(IntPtr.Zero,0,out desktop)==0){
                try{SHChangeNotify(0x1000,0x1000,desktop,IntPtr.Zero);}
                finally{Marshal.FreeCoTaskMem(desktop);}
            }
            using(var d=new Desktop())d.RefreshIcons();
            for(int n=0;n<18;n++){
                System.Threading.Thread.Sleep(120);
                using(var d=new Desktop())found=d.Items.Any(Shelves.IsComputer);
                if(found)return Apply();
            }
            throw new InvalidOperationException("Bu Bilgisayar etkinleştirildi. Windows masaüstünü yeniledikten sonra tekrar dene.");
        }
        internal static string Apply(){
            string path=Picture();
            using(var before=new Desktop()){
                if(before.Items.Count==0)throw new InvalidOperationException("Görünür masaüstü simgesi yok.");
                Shelves.Arrange(before.Items,before.Bounds,before.Virtual,before.Size,before.Pitch);
                if(!IconLayout.Exists("first"))new IconLayout(before).Save("first");
            }
            var wall=(IWall)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
            try{
                uint count=wall.GetMonitorDevicePathCount();
                int pos=wall.GetPosition();
                uint color=wall.GetBackgroundColor();
                var ids=new string[count];var old=new string[count];
                for(uint i=0;i<count;i++){
                    ids[i]=wall.GetMonitorDevicePathAt(i);old[i]=wall.GetWallpaper(ids[i]);
                }
                try{
                    if(color!=0)wall.SetBackgroundColor(0);
                    const int Fill=4; // DWPOS_FILL (Windows SDK)
                    wall.SetPosition(Fill);
                    wall.SetWallpaper(null,path);
                    if(wall.GetPosition()!=Fill)throw new InvalidOperationException("Windows, Doldur ayarını kabul etmedi.");
                    for(int n=0;n<8 && !Matches(wall,ids);n++)System.Threading.Thread.Sleep(100);
                    if(!Matches(wall,ids))throw new InvalidOperationException("Windows yeni oda görselini henüz doğrulamadı.");
                    using(var d=new Desktop()){
                        var coords=Shelves.Arrange(d.Items,d.Bounds,d.Virtual,d.Size,d.Pitch);
                        IconLayout.Apply(d,"shelves",coords,0);
                    }
                    using(var verify=new Desktop()){
                        var coords=Shelves.Arrange(verify.Items,verify.Bounds,verify.Virtual,verify.Size,verify.Pitch);
                        var actual=verify.Current();
                        if(actual.Where((p,i)=>Math.Abs(p.X-coords[i].X)>2||Math.Abs(p.Y-coords[i].Y)>2).Any())
                            throw new InvalidOperationException("Windows simgeleri yeniden hizaladı. Raf düzenini tekrar dene.");
                        return verify.Items.Count+" simge doğrulandı."+(verify.Items.Any(Shelves.IsComputer)?" Bu Bilgisayar masanın üzerinde.":"");
                    }
                }catch{
                    try{
                        wall.SetPosition(pos);if(color!=0)wall.SetBackgroundColor(color);
                        for(uint i=0;i<count;i++)wall.SetWallpaper(ids[i],old[i]);
                    }catch{}
                    throw;
                }
            }finally{Marshal.ReleaseComObject(wall);}
        }
    }
}
