using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TobiDesk {
    // Explorer owns icon positions. Use the desktop shell view, not filesystem moves.
    [ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellWindows {
        void TypeCount(); void TypeInfo(); void Ids(); void Invoke();
        void Count(); void Item(); void Enum(); void Register(); void Pending();
        void Revoke(); void Navigate(); void Activated();
        void FindWindowSW(ref object loc,ref object root,int cls,out int hwnd,int options,[MarshalAs(UnmanagedType.IDispatch)] out object result);
    }
    [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IService {
        void QueryService(ref Guid sid,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IBrowser b);
    }
    [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBrowser {
        void GetWindow(); void Help(); void Insert(); void Menu(); void Remove(); void Status();
        void Modeless(); void Key(); void Browse(); void Stream(); void Control(); void Message();
        void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)]out object view);
    }
    [ComImport,Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IView {
        void Mode(); void SetMode(); void Folder();
        void Item(int i,out IntPtr pidl);
        void Count(uint kind,out int count);
        void Items(); void Mark(); void Focused();
        void Position(IntPtr pidl,out Point pt);
        void Spacing(out Point pt); void DefaultSpacing(); void Auto(); void Select();
        void SelectAndPositionItems(uint count,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] IntPtr[] pidls,
            [In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] Point[] coords,uint flags);
        void Group();void GetGroup();void SetProperty();void Property();void Tile();void MoreTile();void Text();
        void SetFlags(uint mask,uint flags);
        void GetFlags(out uint flags);
        void ColumnCount();void Columns();void GetColumns();void GetItem();void VisibleItem();void Selected();
        void Selection();void State();void Verb();void SetSize();
        void GetSize(out uint mode,out int size);
    }
    [ComImport,Guid("000214E3-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellViewRefresh {
        void GetWindow();void Help();void TranslateAccelerator();void EnableModeless();void UIActivate();
        void Refresh();
    }
    class Entry {
        public string Id,Name;
        public Point At;
        internal IntPtr Pidl;
    }
    sealed class Desktop : IDisposable {
        [DllImport("shell32.dll",PreserveSig=false)]
        static extern void SHGetNameFromIDList(IntPtr pidl,uint format,[MarshalAs(UnmanagedType.LPWStr)]out string result);
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct FileInfoNative {
            public IntPtr Icon;
            public int Index;
            public uint Attr;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Display;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string Type;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SHGetFileInfo(IntPtr pidl,uint attr,out FileInfoNative info,uint length,uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
        public static Bitmap PreviewIcon(Entry item,int size){
            FileInfoNative info;
            if(SHGetFileInfo(item.Pidl,0,out info,(uint)Marshal.SizeOf(typeof(FileInfoNative)),0x108)==IntPtr.Zero||info.Icon==IntPtr.Zero)return SystemIcons.Application.ToBitmap();
            try{using(var icon=Icon.FromHandle(info.Icon))return icon.ToBitmap();}
            finally{DestroyIcon(info.Icon);}
        }
        public readonly List<Entry> Items=new List<Entry>();
        public readonly Point Pitch;
        public readonly int Size;
        public readonly Rectangle Bounds=Screen.PrimaryScreen.Bounds;
        public readonly Rectangle Virtual=SystemInformation.VirtualScreen;
        public readonly uint Dpi=GetDpiForSystem();
        readonly IView view;
        readonly List<object> refs=new List<object>();
        public uint Flags { get {uint f;view.GetFlags(out f);return f;} }
        public void SetLayoutFlags(uint value){
            if((Flags&5)!=(value&5))view.SetFlags(5,value&5);
            if((Flags&5)!=(value&5))throw new InvalidOperationException("Windows otomatik düzeni veya ızgarayı değiştiremedi. Masaüstünde sağ tık → Görünüm’den kontrol et.");
        }
        public Desktop(){
            try{
                var windows=(IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
                refs.Add(windows);
                object loc=0,root=null,dispatch;int hwnd;
                windows.FindWindowSW(ref loc,ref root,8,out hwnd,1,out dispatch);
                if(dispatch==null)throw new InvalidOperationException("Windows masaüstüne erişilemedi.");
                refs.Add(dispatch);
                Guid sid=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"),iid=typeof(IBrowser).GUID;
                IBrowser browser;((IService)dispatch).QueryService(ref sid,ref iid,out browser);
                refs.Add(browser);
                object shell;browser.QueryActiveShellView(out shell);refs.Add(shell);
                view=(IView)shell;
                uint mode;int logical;
                view.GetSize(out mode,out logical);view.Spacing(out Pitch);
                Size=(int)Math.Round(logical*Dpi/96.0);
                int count;view.Count(2,out count);
                var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for(int j=0;j<count;j++){
                    var e=new Entry();view.Item(j,out e.Pidl);Items.Add(e);
                    SHGetNameFromIDList(e.Pidl,0x80028000,out e.Id);
                    SHGetNameFromIDList(e.Pidl,0,out e.Name);
                    if(String.IsNullOrEmpty(e.Id)||!unique.Add(e.Id))throw new InvalidOperationException("İki simge ayırt edilemedi.");
                    view.Position(e.Pidl,out e.At);
                }
            }catch{Dispose();throw;}
        }
        public void RefreshIcons(){((IShellViewRefresh)view).Refresh();}
        public List<Point> Current(){
            var result=new List<Point>();
            foreach(var e in Items){Point p;view.Position(e.Pidl,out p);result.Add(p);}
            return result;
        }
        public Point PositionOf(int index){
            Point point;view.Position(Items[index].Pidl,out point);return point;
        }
        public void MoveOne(int index,Point position){
            view.SelectAndPositionItems(1,new[]{Items[index].Pidl},new[]{position},0x80);
        }
        public void Move(Point[] positions){
            if(positions.Length!=Items.Count||Items.Count==0)throw new InvalidOperationException("Simge sayısı değişti.");
            view.SelectAndPositionItems((uint)positions.Length,Items.ConvertAll(e=>e.Pidl).ToArray(),positions,0x80);
        }
        public void Dispose(){
            foreach(var item in Items)if(item.Pidl!=IntPtr.Zero)Marshal.FreeCoTaskMem(item.Pidl);
            Items.Clear();
            for(int i=refs.Count-1;i>=0;i--)Marshal.ReleaseComObject(refs[i]);
            refs.Clear();
        }
    }
}
