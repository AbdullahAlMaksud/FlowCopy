using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.Reflection;

namespace FlowCopy {
static class Preferences {
    const string options=@"Software\FlowCopy";
    const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string verb=@"Software\Classes\Directory\Background\shell\FlowCopy.Paste";
    static string Exe { get {return "\""+Assembly.GetExecutingAssembly().Location+"\"";} }
    static object Value(string key,string name){using(var k=Registry.CurrentUser.OpenSubKey(key))return k==null?null:k.GetValue(name);}
    public static bool Hot {get{return object.Equals(Value(options,"ExplorerPaste"),1);}}
    public static bool English {get{return !object.Equals(Value(options,"English"),0);}set{using(var k=Registry.CurrentUser.CreateSubKey(options)) k.SetValue("English",value?1:0);}}
    public static bool Menu {get{return Value(verb,null)!=null;}}
    public static bool Login {get{return Value(run,"FlowCopy")!=null;}}
    public static void Apply(bool hot,bool menu,bool login){
        if(menu){
            using(var k=Registry.CurrentUser.CreateSubKey(verb)){
                k.SetValue(null,"Paste with FlowCopy");k.SetValue("Icon",Exe+",0");
                using(var c=k.CreateSubKey("command"))c.SetValue(null,Exe+" --paste \"%V\\.\"");
            }
        }else if(Menu)Registry.CurrentUser.DeleteSubKeyTree(verb);
        if(login||Login)using(var k=Registry.CurrentUser.CreateSubKey(run)){
            if(login)k.SetValue("FlowCopy",Exe+" --tray");else k.DeleteValue("FlowCopy",false);
        }
        using(var k=Registry.CurrentUser.CreateSubKey(options))k.SetValue("ExplorerPaste",hot?1:0);
    }
}
class ExplorerPaste : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo {
        public int size,flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public int left,top,right,bottom;
    }
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint id,ref GuiInfo gui);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder name,int n);
    [DllImport("user32.dll")]static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint vk);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")]static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")]static extern uint GetClipboardSequenceNumber();
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Services { [PreserveSig]int QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Browser browser); }
    [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Browser { [PreserveSig]int GetWindow(out IntPtr window); }
    static string Class(IntPtr h){var sb=new StringBuilder(128);GetClassName(h,sb,128);return sb.ToString();}
    static IntPtr Focus(out IntPtr tab){
        tab=IntPtr.Zero;
        if(!IsClipboardFormatAvailable(15))return IntPtr.Zero;
        IntPtr h=GetForegroundWindow();
        if(h==IntPtr.Zero || Class(h)!="CabinetWClass")return IntPtr.Zero;
        GuiInfo info=new GuiInfo();info.size=Marshal.SizeOf(info);
        if(!GetGUIThreadInfo(0,ref info)|| info.active!=h || info.caret!=IntPtr.Zero || info.menu!=IntPtr.Zero)return IntPtr.Zero;
        bool list=false;
        IntPtr p=info.focus;
        for(int i=0;i<24&&p!=IntPtr.Zero&&p!=h;i++,p=GetParent(p)){
            string cls=Class(p);
            if(cls=="Edit"||cls.StartsWith("RichEdit",StringComparison.OrdinalIgnoreCase))return IntPtr.Zero;
            if(cls=="SHELLDLL_DefView")list=true;
            if(cls=="ShellTabWindowClass")tab=p;
        }
        return list&&p==h?h:IntPtr.Zero;
    }
    static string Resolve(IntPtr h,IntPtr tab){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        dynamic windows=shell.Windows();
        string only=null;int matches=0;
        try{
            foreach(dynamic w in windows){
                try{
                    if((long)w.HWND!=h.ToInt64())continue;
                    matches++;
                    string path=w.Document.Folder.Self.Path;
                    only=path;
                    if(tab!=IntPtr.Zero){
                        Guid sid=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"),iid=typeof(Browser).GUID;
                        Browser browser;IntPtr id;
                        if(((Services)w).QueryService(ref sid,ref iid,out browser)==0 && browser.GetWindow(out id)==0 && id==tab)return path;
                    }
                }catch{}finally{if(w!=null&&Marshal.IsComObject(w))Marshal.ReleaseComObject(w);}
            }
            return matches==1?only:null;
        }finally{Marshal.ReleaseComObject(windows);Marshal.ReleaseComObject(shell);}
    }
    readonly IntPtr handle;
    readonly DispatcherTimer timer=new DispatcherTimer();
    readonly Action<string> paste;
    bool bound;
    IntPtr folder,view;
    uint sequence;
    public ExplorerPaste(Window window,Action<string> action){
        handle=new WindowInteropHelper(window).EnsureHandle();paste=action;
        HwndSource.FromHwnd(handle).AddHook(Message);
        timer.Interval=TimeSpan.FromMilliseconds(100);timer.Tick+=Tick;
    }
    public void Enable(bool on){if(on)timer.Start();else Dispose();}
    void Tick(object sender,EventArgs e){
        folder=Focus(out view);
        if(folder!=IntPtr.Zero){
            sequence=GetClipboardSequenceNumber();
            if(!bound)bound=RegisterHotKey(handle,1892,0x4002,0x56);
        }else Release();
    }
    void Release(){if(bound)UnregisterHotKey(handle,1892);bound=false;}
    IntPtr Message(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x312&&wp.ToInt32()==1892){
            handled=true;
            IntPtr tab;
            if(folder!=IntPtr.Zero&&Focus(out tab)==folder&&tab==view&&sequence==GetClipboardSequenceNumber()){
                string path=null;
                try{path=Resolve(folder,tab);}catch{}
                if(sequence==GetClipboardSequenceNumber())paste(path!=null&&Path.IsPathRooted(path)?path:"");
            }
        }
        return IntPtr.Zero;
    }
    public void Dispose(){timer.Stop();Release();}
}
static class Picker {
    [ComImport,Guid("d57c7288-d4ad-4768-be02-9d969532d960"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface OpenDialog {
        [PreserveSig]int Show(IntPtr owner);
        void Types();void Index();void GetIndex();void Advise();void Unadvise();
        void SetOptions(uint v);void GetOptions(out uint v);
        void Default();void Folder();void GetFolder();void Current();void Name();void GetName();
        void Title([MarshalAs(UnmanagedType.LPWStr)]string title);
        void Ok();void Label();void Result(out Item item);
    }
    [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Item {
        void Bind();void Parent();void Display(uint format,[MarshalAs(UnmanagedType.LPWStr)]out string path);
    }
    public static string Choose(Window w,string title){
        var dlg=(OpenDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
        try{
            uint options;dlg.GetOptions(out options);dlg.SetOptions(options|0x60|0x800);dlg.Title(title);
            if(dlg.Show(new WindowInteropHelper(w).Handle)!=0)return null;
            Item i;dlg.Result(out i);string path;i.Display(0x80058000,out path);Marshal.ReleaseComObject(i);return path;
        }finally{Marshal.ReleaseComObject(dlg);}
    }
}
}
