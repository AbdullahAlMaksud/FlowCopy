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
    static void Click(Window w,string name){
        ((Button)w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.UpdateLayout();
    }
    static void Light(Window w,int index){
        var lights=(StackPanel)w.FindName("lights");
        ((Button)lights.Children[index]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.UpdateLayout();
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp);
    static void CheckFrame(Window w){
        var lights=(StackPanel)w.FindName("lights");
        var hwnd=new WindowInteropHelper(w).Handle;
        if(w.WindowStyle!=WindowStyle.None||!lights.IsVisible||lights.Children.Count!=3)
            throw new Exception("Missing custom window controls");
        var right=lights.TranslatePoint(new Point(lights.ActualWidth,0),w).X;
        if(Math.Abs(w.ActualWidth-right-16)>1)throw new Exception("Controls must be on the right");
        foreach(Button button in lights.Children){
            var icon=(System.Windows.Shapes.Path)button.Content;
            var bounds=icon.Data.Bounds;
            var center=icon.TranslatePoint(new Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2),button);
            if(Math.Abs(center.X-button.ActualWidth/2)>.1||Math.Abs(center.Y-button.ActualHeight/2)>.1)
                throw new Exception("Off-center window icon at "+center);
        }
        // Exercise the template without moving the user's pointer over the hidden test window.
        var hoverKey=(DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
        foreach(Button hovered in lights.Children){
            lights.SetValue(hoverKey,true);
            hovered.SetValue(hoverKey,true);
            foreach(Button button in lights.Children){
                var symbol=(ContentPresenter)button.Template.FindName("symbol",button);
                if(symbol.Opacity!=(button==hovered?1:0))
                    throw new Exception("Only the hovered button should show its icon");
            }
            hovered.ClearValue(hoverKey);
        }
        lights.ClearValue(hoverKey);
        Console.WriteLine("PASS right-aligned controls, centered icons and individual hover");
        foreach(FrameworkElement element in new FrameworkElement[]{(Button)lights.Children[0],(FrameworkElement)w.FindName("brand"),(Button)w.FindName("settings")}){
            if(!element.IsVisible)continue;
            var p=element.PointToScreen(new Point(element.ActualWidth/2,element.ActualHeight/2));
            var result=SendMessage(hwnd,0x84,IntPtr.Zero,new IntPtr(((int)p.X&65535)|((int)p.Y<<16)));
            if(result.ToInt32()!=(element.Name=="brand"?2:1))
                throw new Exception("Caption hit test failed for "+element.Name+" ("+result+")");
        }
    }
    static void CheckCompact(Window w){
        var mini=(FrameworkElement)w.FindName("mini");
        Console.WriteLine("Compact window: "+w.ActualWidth+" x "+w.ActualHeight);
        if(!mini.IsVisible||w.ActualWidth>425||w.ActualHeight>280||mini.ActualHeight<170)
            throw new Exception("Compact view sizing failed");
    }
    static void FinishCopy(Type main,object ui,object transfer){
        if(transfer==null)throw new Exception("Copy did not start");
        if(!SpinWait.SpinUntil(()=>(bool)transfer.GetType().GetField("Finished").GetValue(transfer),15000))
            throw new Exception("Copy timeout");
        main.GetMethod("Tick",flags).Invoke(ui,new object[]{true});
    }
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
            w.ShowInTaskbar=false;w.ShowActivated=false;w.Opacity=0;
            Directory.CreateDirectory(dir);
            var fileDrop=new DataObject(DataFormats.FileDrop,new[]{Path.GetFullPath("Engine.cs")});
            var pasteFiles=main.GetMethod("PasteFiles",flags);
            var explorerPaste=main.GetMethod("PasteFromExplorer",flags);
            var current=main.GetField("t",flags);
            new WindowInteropHelper(w).EnsureHandle();
            explorerPaste.Invoke(ui,new object[]{dir,fileDrop});
            var direct=current.GetValue(ui);
            if(direct==null)throw new Exception("Direct paste did not start");
            w.Show();w.UpdateLayout();CheckCompact(w);
            FinishCopy(main,ui,direct);
            if(!File.ReadAllBytes("Engine.cs").SequenceEqual(File.ReadAllBytes(Path.Combine(dir,"Engine.cs"))))
                throw new Exception("Direct copy mismatch");
            CheckFrame(w);
            Light(w,2);
            if(w.ActualWidth<676||w.ActualHeight<568)throw new Exception("Expand failed");
            CheckFrame(w);
            Light(w,2);
            if(w.WindowState!=WindowState.Maximized)throw new Exception("Maximize failed");
            var root=(FrameworkElement)w.Content;
            var top=root.PointToScreen(new Point());
            var bottom=root.PointToScreen(new Point(root.ActualWidth,root.ActualHeight));
            var area=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(w).Handle).WorkingArea;
            Console.WriteLine("Maximized: "+top+" to "+bottom+" work area "+area);
            if(top.X<area.Left-1||top.Y<area.Top-1||bottom.X>area.Right+1||bottom.Y>area.Bottom+1)
                throw new Exception("Maximized content outside work area");
            Click(w,"compact");CheckCompact(w);
            Light(w,2);
            if(w.WindowState!=WindowState.Maximized)throw new Exception("Lost maximized state after expansion");
            Light(w,2);
            if(w.WindowState!=WindowState.Normal)throw new Exception("Restore failed");
            Light(w,1);
            if(w.WindowState!=WindowState.Minimized)throw new Exception("Minimize failed");
            w.WindowState=WindowState.Normal;w.UpdateLayout();
            Console.WriteLine("PASS custom title bar, drag region, expand, maximize, restore and minimize");
            Click(w,"compact");CheckCompact(w);
            if(current.GetValue(ui)!=direct)throw new Exception("Switching views changed transfer");
            Click(w,"miniPause");
            if(current.GetValue(ui)!=null||!((FrameworkElement)w.FindName("setup")).IsVisible)
                throw new Exception("New transfer failed");
            string existing=Path.Combine(dir,"Engine.cs");
            File.WriteAllText(existing,"keep this");
            ((ComboBox)w.FindName("policy")).SelectedIndex=1;
            w.Hide();
            explorerPaste.Invoke(ui,new object[]{dir,fileDrop});
            w.Show();w.UpdateLayout();CheckCompact(w);
            FinishCopy(main,ui,current.GetValue(ui));w.UpdateLayout();
            if(File.ReadAllText(existing)!="keep this"||!((Button)w.FindName("miniReport")).IsVisible)
                throw new Exception("Direct paste did not skip and report an existing file");
            Click(w,"miniPause");
            var cut=new DataObject(DataFormats.FileDrop,new[]{existing});
            cut.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes(2)));
            string moved=Directory.CreateDirectory(Path.Combine(dir,"moved")).FullName;
            string target=Path.Combine(moved,"Engine.cs");
            bool prompted=false;
            Action decline=delegate{
                foreach(Window dialog in w.OwnedWindows){
                    prompted=true;dialog.DialogResult=false;break;
                }
            };
            var guard=w.Dispatcher.BeginInvoke(decline);
            explorerPaste.Invoke(ui,new object[]{moved,cut});
            guard.Abort();
            if(prompted)throw new Exception("Explorer move prompted");
            FinishCopy(main,ui,current.GetValue(ui));w.UpdateLayout();CheckCompact(w);
            if(File.Exists(existing)||File.ReadAllText(target)!="keep this")throw new Exception("Move failed");
            main.GetMethod("Reset",flags).Invoke(ui,null);
            pasteFiles.Invoke(ui,new object[]{fileDrop,false});
            ((ComboBox)w.FindName("policy")).SelectedIndex=2;
            w.Dispatcher.BeginInvoke(decline);
            main.GetMethod("Start",flags).Invoke(ui,null);
            if(!prompted||current.GetValue(ui)!=null||File.ReadAllText(target)!="keep this")
                throw new Exception("Replace must wait for confirmation");
            main.GetMethod("Reset",flags).Invoke(ui,null);
            var manualCut=new DataObject(DataFormats.FileDrop,new[]{target});
            manualCut.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes(2)));
            pasteFiles.Invoke(ui,new object[]{manualCut,false});
            ((TextBox)w.FindName("dest")).Text=dir;
            prompted=false;
            guard=w.Dispatcher.BeginInvoke(decline);
            main.GetMethod("Start",flags).Invoke(ui,null);
            guard.Abort();
            if(prompted)throw new Exception("Manual move prompted");
            FinishCopy(main,ui,current.GetValue(ui));
            if(File.Exists(target)||File.ReadAllText(existing)!="keep this")throw new Exception("Manual move failed");
            main.GetMethod("Reset",flags).Invoke(ui,null);
            File.Delete(existing);
            Console.WriteLine("PASS automatic and manual moves, skip existing, explicit replacement confirmation");
            ((TextBox)w.FindName("dest")).Text=dir;
            explorerPaste.Invoke(ui,new object[]{"",fileDrop});
            if(current.GetValue(ui)!=null||((TextBox)w.FindName("dest")).Text!=""||!((FrameworkElement)w.FindName("setup")).IsVisible)
                throw new Exception("Unresolved Explorer folder must wait for a destination");
            main.GetMethod("Reset",flags).Invoke(ui,null);
            ((TextBox)w.FindName("dest")).Text=dir;
            pasteFiles.Invoke(ui,new object[]{fileDrop,false});
            if(current.GetValue(ui)!=null||((ListBox)w.FindName("items")).Items.Count!=1)
                throw new Exception("Review paste must wait for Start");
            Console.WriteLine("PASS direct paste, view switching, missing destination and manual in-app paste");
            var hwnd=new WindowInteropHelper(w).EnsureHandle();
            Console.WriteLine("Window handle ready: "+(hwnd!=IntPtr.Zero));
            var paste=a.GetType("FlowCopy.ExplorerPaste");
            using((IDisposable)Activator.CreateInstance(paste,w,new Action<string>(p=>{}))){
                Console.WriteLine("Explorer handler ready");
            }
            using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(Path.GetFullPath("FlowCopy.exe")))
                Console.WriteLine("Tray icon: "+icon.Size);
            main.GetMethod("Add",flags).Invoke(ui,new object[]{new[]{"Window.xaml"}});
            ((TextBox)w.FindName("dest")).Text=dir;
            ((CheckBox)w.FindName("verify")).IsChecked=true;
            main.GetMethod("Start",flags).Invoke(ui,null);
            var transfer=main.GetField("t",flags).GetValue(ui);
            FinishCopy(main,ui,transfer);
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
            Light(w,0);
            if(w.IsVisible)throw new Exception("Close failed");
            return 0;
        }catch(Exception e){Console.WriteLine(e.GetBaseException());return 1;}
        finally{
            if(Directory.Exists(dir)){
                string moved=Path.Combine(dir,"moved");
                if(Directory.Exists(moved)){
                    File.Delete(Path.Combine(moved,"Engine.cs"));
                    Directory.Delete(moved);
                }
                foreach(var f in new[]{"Engine.cs","Window.xaml"})File.Delete(Path.Combine(dir,f));
                Directory.Delete(dir);
            }
        }
    }
}
