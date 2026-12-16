using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Threading;
using System.Linq;
class Smoke {
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    delegate bool Visit(IntPtr h,IntPtr data);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool EnumChildWindows(IntPtr h,Visit cb,IntPtr data);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetParent(IntPtr h);
    const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    [STAThread]
    static int Main(){
        string dir=Path.GetFullPath("smoke-"+Guid.NewGuid().ToString("N"));
        try{
            var app=new Application();
            Assembly a=Assembly.LoadFrom("FlowCopy.exe");
            var main=a.GetType("FlowCopy.App");
            var ui=Activator.CreateInstance(main,true);
            main.GetMethod("Init",flags).Invoke(ui,null);
            Window w=(Window)main.GetField("w",flags).GetValue(ui);
            var hwnd=new WindowInteropHelper(w).EnsureHandle();
            Console.WriteLine("Window handle ready: "+(hwnd!=IntPtr.Zero));
            var paste=a.GetType("FlowCopy.ExplorerPaste");
            using((IDisposable)Activator.CreateInstance(paste,w,new Action<string>(p=>{}))){
                Console.WriteLine("Explorer handler ready");
            }
            using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(Path.GetFullPath("FlowCopy.exe")))
                Console.WriteLine("Tray icon: "+icon.Size);
            Directory.CreateDirectory(dir);
            main.GetMethod("Add",flags).Invoke(ui,new object[]{new[]{"Engine.cs","Window.xaml"}});
            ((TextBox)w.FindName("dest")).Text=dir;
            ((CheckBox)w.FindName("verify")).IsChecked=true;
            main.GetMethod("Start",flags).Invoke(ui,null);
            var transfer=main.GetField("t",flags).GetValue(ui);
            if(!SpinWait.SpinUntil(()=>(bool)transfer.GetType().GetField("Finished").GetValue(transfer),15000))throw new Exception("timeout");
            main.GetMethod("Tick",flags).Invoke(ui,new object[]{true});
            Console.WriteLine(((TextBlock)w.FindName("status")).Text);
            foreach(var f in new[]{"Engine.cs","Window.xaml"})if(!File.ReadAllBytes(f).SequenceEqual(File.ReadAllBytes(Path.Combine(dir,f))))throw new Exception(f);
            Console.WriteLine("PASS UI copy, verify and finish");
            main.GetMethod("Reset",flags).Invoke(ui,null);
            try{
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                int seen=0,found=0,tabs=0,views=0;
                foreach(dynamic win in shell.Windows()){
                    IntPtr h=new IntPtr((long)win.HWND);seen++;
                    var tab=FindWindowEx(h,IntPtr.Zero,"ShellTabWindowClass",null);
                    if(tab!=IntPtr.Zero)tabs++;
                    var cls=paste.GetMethod("Class",BindingFlags.Static|BindingFlags.NonPublic);
                    EnumChildWindows(h,delegate(IntPtr c,IntPtr data){
                        if((string)cls.Invoke(null,new object[]{c})=="SHELLDLL_DefView"){
                            views++;
                            int depth=0;
                            for(IntPtr p=c;p!=h&&p!=IntPtr.Zero&&depth<24;p=GetParent(p),depth++)
                                if(p==tab)Console.WriteLine("List belongs to ShellTabWindowClass");
                            Console.WriteLine("List depth: "+depth);
                        }
                        return true;
                    },IntPtr.Zero);
                    var path=paste.GetMethod("Resolve",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{h,tab}) as string;
                    if(!string.IsNullOrEmpty(path)&&Path.IsPathRooted(path))found++;
                }
                Console.WriteLine("Explorer windows: "+seen+", tabs: "+tabs+", lists: "+views+", resolved: "+found);
            }catch(Exception e){Console.WriteLine("Explorer shell unavailable: "+e.GetBaseException().Message);}
            w.Close();
            return 0;
        }catch(Exception e){Console.WriteLine(e.GetBaseException());return 1;}
        finally{
            if(Directory.Exists(dir)){
                foreach(var f in new[]{"Engine.cs","Window.xaml"})File.Delete(Path.Combine(dir,f));
                Directory.Delete(dir);
            }
        }
    }
}
