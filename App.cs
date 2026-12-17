using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using Microsoft.Win32;
[assembly:AssemblyTitle("FlowCopy")]
[assembly:AssemblyProduct("FlowCopy")]
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:AssemblyFileVersion("1.2.0.0")]

namespace FlowCopy {
public class Source {
    public string Full {get;set;}
    public string Name {get{return Path.GetFileName(Full);}}
    public string Glyph {get{return Directory.Exists(Full)?"\uE8B7":"\uE8A5";}}
}
class App {
    const double FullRadius=32,CompactRadius=20;
    // WindowChrome passes this value to the native round region as a diameter.
    static CornerRadius WindowCorners(bool small){
        return new CornerRadius(2*(small?CompactRadius:FullRadius));
    }
    Window w;
    bool en,move,exit,enabled,active,child,compact;
    Size fullSize,fullMinimum;
    Point fullPosition;
    bool wasMaximized;
    List<Source> sources=new List<Source>();
    Job job;
    Transfer t;
    DispatcherTimer timer=new DispatcherTimer();
    ExplorerPaste hot;
    Forms.NotifyIcon tray;
    double lastTime;
    long lastBytes;
    List<double> rates=new List<double>();
    string L(string bn,string eng){return en?eng:bn;}
    T Get<T>(string id) where T:FrameworkElement {return (T)w.FindName(id);}
    Button Btn(string id){return Get<Button>(id);}
    TextBlock Txt(string id){return Get<TextBlock>(id);}
    CheckBox Box(string id){return Get<CheckBox>(id);}
    ComboBox Combo(string id){return Get<ComboBox>(id);}
    TextBox Dest {get{return Get<TextBox>("dest");}}
    ListBox List {get{return Get<ListBox>("items");}}
    void Show(string id,bool on){Get<FrameworkElement>(id).Visibility=on?Visibility.Visible:Visibility.Collapsed;}
    void On(string id,Action a){Btn(id).Click+=delegate{Safe(a);};}
    void Safe(Action action){try{action();}catch(Exception e){Alert(e.GetBaseException().Message);}}
    void Alert(string text){Prompt(text,false);}
    bool Confirm(string text){return Prompt(text,true);}
    void WindowButton(StackPanel group,string color,string icon,Action action,bool filled=false){
        var ink=Brush("#B021211A");
        var symbol=new System.Windows.Shapes.Path{Data=Geometry.Parse(icon),Fill=filled?ink:null,Stroke=filled?null:ink,
            StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        var button=new Button{Style=(Style)w.FindResource("windowButton"),Background=Brush(color),Content=symbol};
        button.Click+=delegate{Safe(action);};
        group.Children.Add(button);
    }
    void UpdateLights(Window window,StackPanel group){
        AutomationProperties.SetName(group.Children[0],L("বন্ধ করুন","Close"));
        if(group.Children.Count<3)return;
        AutomationProperties.SetName(group.Children[1],L("ছোট করে রাখুন","Minimize"));
        AutomationProperties.SetName(group.Children[2],window==w&&compact?L("বড় ভিউ","Expand"):
            window.WindowState==WindowState.Maximized?L("আগের মাপ","Restore"):L("বড় করুন","Maximize"));
    }
    // A borderless window otherwise maximizes behind the taskbar.
    [StructLayout(LayoutKind.Sequential)]
    struct MinMaxInfo {
        public System.Drawing.Point reserved,maxSize,maxPosition,minTrack,maxTrack;
    }
    static IntPtr FitWorkArea(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
        const int WM_GETMINMAXINFO=0x24;
        if(message==WM_GETMINMAXINFO){
            var display=Forms.Screen.FromHandle(hwnd);
            var area=display.WorkingArea;
            var info=(MinMaxInfo)Marshal.PtrToStructure(lp,typeof(MinMaxInfo));
            info.maxPosition=new System.Drawing.Point(area.Left-display.Bounds.Left,area.Top-display.Bounds.Top);
            info.maxSize=new System.Drawing.Point(area.Width,area.Height);
            Marshal.StructureToPtr(info,lp,false);
            handled=true;
        }
        return IntPtr.Zero;
    }
    void Frame(Window window,StackPanel group,int height){
        window.WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(window,new WindowChrome{
            CaptionHeight=height-6,ResizeBorderThickness=new Thickness(window.ResizeMode==ResizeMode.NoResize?0:6),
            GlassFrameThickness=new Thickness(0),CornerRadius=WindowCorners(window!=w),UseAeroCaptionButtons=false});
        WindowChrome.SetIsHitTestVisibleInChrome(group,true);
        WindowButton(group,"#FF605C","M4.4,4.4 L9.6,9.6 M4.4,9.6 L9.6,4.4",window.Close);
        if(window.ResizeMode==ResizeMode.CanResize){
            window.SourceInitialized+=delegate{
                HwndSource.FromHwnd(new WindowInteropHelper(window).Handle).AddHook(FitWorkArea);
            };
            WindowButton(group,"#FFBD44","M3.8,7 H10.2",()=>window.WindowState=WindowState.Minimized);
            WindowButton(group,"#28C840","M3.5,3.5 H9 L3.5,9 Z M10.5,10.5 H5 L10.5,5 Z",delegate{
                if(window==w&&compact)SetCompact(false);
                else window.WindowState=window.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
            },filled:true);
            window.StateChanged+=delegate{UpdateLights(window,group);};
        }
        UpdateLights(window,group);
    }
    void DialogFrame(Window dialog,FrameworkElement body){
        var group=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0),Background=Brushes.Transparent};
        var caption=new Grid{Height=46};
        caption.Children.Add(new TextBlock{Text=dialog.Title,FontWeight=FontWeights.SemiBold,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
        caption.Children.Add(group);
        var panel=new DockPanel{Background=((Grid)w.Content).Background};
        DockPanel.SetDock(caption,Dock.Top);
        panel.Children.Add(caption);panel.Children.Add(body);
        dialog.Content=panel;
        Frame(dialog,group,46);
    }
    bool Prompt(string text,bool confirm){
        if(!w.IsVisible)Foreground();
        var dialog=new Window{Title="FlowCopy",FontFamily=w.FontFamily,FontSize=w.FontSize,Width=460,
            SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brush("#F4F7FB"),Foreground=w.Foreground};
        var panel=new StackPanel{Margin=new Thickness(22,6,22,20)};
        panel.Children.Add(new ScrollViewer{MaxHeight=320,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Content=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap}});
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
        if(confirm){
            var no=new Button{Content=L("না","No"),Style=(Style)w.FindResource(typeof(Button)),IsCancel=true,MinWidth=86,Margin=new Thickness(0,0,8,0)};
            actions.Children.Add(no);dialog.Loaded+=delegate{no.Focus();};
        }
        var accept=new Button{Content=confirm?L("হ্যাঁ","Yes"):L("ঠিক আছে","OK"),Style=(Style)w.FindResource("primary"),MinWidth=86,MinHeight=36,IsDefault=!confirm};
        accept.Click+=delegate{dialog.DialogResult=true;};
        actions.Children.Add(accept);panel.Children.Add(actions);
        DialogFrame(dialog,panel);return dialog.ShowDialog()==true;
    }
    void Translate(DependencyObject root){
        foreach(object item in LogicalTreeHelper.GetChildren(root)){
            FrameworkElement e=item as FrameworkElement;
            if(e==null)continue;
            var tag=e.Tag as string;
            if(tag!=null&&tag.Contains("|")){
                string s=tag.Split('|')[en?1:0];
                if(e is TextBlock)((TextBlock)e).Text=s;
                if(e is ContentControl)((ContentControl)e).Content=s;
            }
            if(!(e is ListBox))Translate(e);
        }
    }
    static SolidColorBrush Brush(string hex){return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);}
    void Refresh(){
        w.FontSize=en?14:16;
        w.Resources["CaptionSize"]=en?13.0:14.5;
        w.Resources["ActionSize"]=en?14.0:16.0;
        w.Resources["TitleSize"]=en?18.0:20.0;
        TextOptions.SetTextFormattingMode(w,en?TextFormattingMode.Display:TextFormattingMode.Ideal);
        Translate(w);
        UpdateLights(w,Get<StackPanel>("lights"));
        if(tray!=null && tray.ContextMenuStrip!=null)tray.ContextMenuStrip.Items[1].Text=L("বন্ধ করুন","Exit");
        Mode(move);
        UpdateList();
        if(t!=null)Tick(false);
    }
    void Mode(bool m){
        move=m;
        foreach(string id in new[]{"copy","move"}){
            bool set=(id=="move")==move;
            Btn(id).Background=set?Brushes.White:Brushes.Transparent;
            Btn(id).BorderBrush=set?Brush("#CBD5D8"):Brushes.Transparent;
            Btn(id).Foreground=set?Brush("#00695E"):Brush("#4E5D66");
            Btn(id).FontWeight=set?FontWeights.SemiBold:FontWeights.Normal;
        }
        Btn("start").Content=move?L("মুভ শুরু করুন","Start move"):L("কপি শুরু করুন","Start copy");
        Txt("help").Text=move?L("অন্য ড্রাইভে মুভের সময় SHA-256 যাচাই করা হবে।","Cross-drive moves always use SHA-256 verification."):L("একই নামের ফোল্ডারের ফাইলগুলো একসঙ্গে রাখা হবে।","Folders with the same name will be merged.");
        Box("verify").IsEnabled=!move;
    }
    void UpdateList(){
        List.ItemsSource=null;List.ItemsSource=sources;
        bool any=sources.Count>0;
        Show("empty",!any);Show("items",any);Show("selectionBar",any);
        Txt("count").Text=any?sources.Count.ToString("N0"):"";
        Show("hint",Dest.Text.Length==0);
    }
    void Add(IEnumerable<string> paths){
        var seen=new HashSet<string>(sources.Select(s=>s.Full),StringComparer.OrdinalIgnoreCase);
        foreach(var path in paths){
            var p=Path.GetFullPath(path);
            if(p.Length==Path.GetPathRoot(p).Length){Alert(L("ড্রাইভের ভেতরের ফাইল বা ফোল্ডার বেছে নিন।","Select files or folders inside the drive."));continue;}
            p=p.TrimEnd('\\');
            if(seen.Add(p))sources.Add(new Source{Full=p});
        }
        UpdateList();
    }
    void Paste(){
        PasteFiles(Clipboard.GetDataObject(),false);
    }
    void PasteFiles(IDataObject data,bool direct){
        string[] paths=data==null?null:data.GetData(DataFormats.FileDrop) as string[];
        if(paths==null||paths.Length==0){Alert(L("আগে Explorer থেকে ফাইল কপি বা কাট করুন।","Copy or cut files in Explorer first."));return;}
        bool cut=false;
        var effect=data.GetData("Preferred DropEffect") as MemoryStream;
        if(effect!=null&&effect.Length>=4)cut=BitConverter.ToUInt32(effect.ToArray(),0)==2;
        if(sources.Count>0&&cut!=move){
            Alert(L("মুভ ও কপির জন্য আলাদা ট্রান্সফার ব্যবহার করুন।","Use separate transfers for copy and move."));return;
        }
        Mode(cut);Add(paths);
        if(direct&&sources.Count==paths.Length&&Directory.Exists(Dest.Text))StartTransfer(true);
    }
    void Foreground(){w.Show();if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;w.Activate();}
    void PasteFromExplorer(string path,IDataObject data){
        Dest.Text=path;
        Combo("policy").SelectedIndex=(int)Collision.Skip;
        PasteFiles(data,true);
    }
    void FromExplorer(string path){
        Safe(delegate{
            if(t!=null||sources.Count>0||Get<Border>("shade").Visibility==Visibility.Visible){
                Process.Start(Assembly.GetExecutingAssembly().Location,"--paste \""+(path.Length>0?path.TrimEnd('\\')+@"\.":"")+"\"");
                return;
            }
            if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
            PasteFromExplorer(path,Clipboard.GetDataObject());
            Foreground();
        });
    }
    void Configure(bool value){
        enabled=value&&!child;
        if(hot!=null)hot.Enable(enabled);
        if(tray!=null)tray.Visible=enabled;
        Get<System.Windows.Shapes.Ellipse>("lamp").Fill=Brush(enabled?"#00A384":"#A4B1BD");
    }
    void Settings(bool show){
        if(show){
            Box("hot").IsChecked=Preferences.Hot;Box("menu").IsChecked=Preferences.Menu;
            Box("login").IsChecked=Preferences.Login;Box("login").IsEnabled=Box("hot").IsChecked==true;
        }
        Show("shade",show);
        Get<Grid>("setup").IsEnabled=!show;Get<Grid>("progress").IsEnabled=!show;
        Btn("settings").IsEnabled=!show;Btn("lang").IsEnabled=!show;
    }
    void Start(){StartTransfer(false);}
    void StartTransfer(bool direct){
        string dest=Dest.Text.Trim().Trim('"');
        if(sources.Count==0){Alert(L("আগে ফাইল বা ফোল্ডার যোগ করুন।","Add files or folders first."));return;}
        if(!Directory.Exists(dest)){Alert(L("সঠিক গন্তব্য ফোল্ডার বেছে নিন।","Choose an existing destination folder."));return;}
        var policy=(Collision)Combo("policy").SelectedIndex;
        if(policy==Collision.Replace&&!Confirm(L("গন্তব্যের একই নামের ফাইল প্রতিস্থাপন করা হবে।","Existing files will be replaced.")+
            "\n\n"+dest+"\n\n"+L("চালিয়ে যাবেন?","Continue?")))return;
        job=new Job{Sources=sources.Select(s=>s.Full).ToArray(),Target=dest,Move=move,Policy=policy,
            Verify=!move&&Box("verify").IsChecked==true,Workers=new[]{6,1,2,4,8,12,16,24}[Combo("threads").SelectedIndex]};
        t=new Transfer(job);active=true;rates.Clear();lastTime=0;lastBytes=0;
        Show("setup",false);Show("progress",true);
        SetCompact(direct);
        Tick(false);timer.Start();var running=t;Task.Run(()=>running.Run());
    }
    static string ShortPath(string path){
        path=path.Length>Path.GetPathRoot(path).Length?path.TrimEnd('\\'):path;
        if(path.Length<=16)return path;
        string parent=Path.GetDirectoryName(path);
        if(String.IsNullOrEmpty(parent))return path;
        string name=Path.GetFileName(path);
        string pair=Path.Combine(Path.GetFileName(parent),name);
        return pair.Length<=16?pair:@"…\"+name;
    }
    void SetCompact(bool value){
        if(compact==value)return;
        compact=value;
        Show("backdrop",!value);Show("tools",!value);Show("progress",!value);Show("mini",value);
        Get<Grid>("header").Height=value?46:68;
        Get<Viewbox>("brand").Height=value?22:28;
        var chrome=WindowChrome.GetWindowChrome(w);
        chrome.CornerRadius=WindowCorners(value);
        chrome.CaptionHeight=value?46:62;
        chrome.ResizeBorderThickness=new Thickness(value?0:6);
        UpdateLights(w,Get<StackPanel>("lights"));
        if(value){
            wasMaximized=w.WindowState==WindowState.Maximized;
            if(wasMaximized)w.WindowState=WindowState.Normal;
            fullSize=new Size(w.Width,w.Height);
            fullMinimum=new Size(w.MinWidth,w.MinHeight);
            fullPosition=new Point(w.Left,w.Top);
            w.MinWidth=w.MinHeight=0;
            w.ResizeMode=ResizeMode.CanMinimize;
            w.Width=420;w.SizeToContent=SizeToContent.Height;
            if(w.IsLoaded){
                w.Left=fullPosition.X+(fullSize.Width-w.Width)/2;
                w.Top=fullPosition.Y+(fullSize.Height-w.Height)/2;
            }
            var source=Txt("miniSource");
            source.Text=job.Sources.Length==1?ShortPath(job.Sources[0]):job.Sources.Length.ToString("N0")+L("টি আইটেম"," items");
            source.ToolTip=String.Join("\n",job.Sources.Take(10))+(job.Sources.Length>10?"\n…":"");
            Txt("miniTarget").Text=ShortPath(job.Target);
        }else{
            w.SizeToContent=SizeToContent.Manual;
            w.ResizeMode=ResizeMode.CanResize;
            w.MinWidth=fullMinimum.Width;w.MinHeight=fullMinimum.Height;
            w.Width=fullSize.Width;w.Height=fullSize.Height;
            var area=SystemParameters.WorkArea;
            w.Left=double.IsNaN(fullPosition.X)?area.Left+(area.Width-w.Width)/2:fullPosition.X;
            w.Top=double.IsNaN(fullPosition.Y)?Math.Max(area.Top,area.Top+(area.Height-w.Height)/2):fullPosition.Y;
            if(wasMaximized)w.WindowState=WindowState.Maximized;
            Plot();
        }
    }
    static string Units(double n){
        int i=0;
        while(n>=1024&&i<4){i++;n/=1024;}
        return n.ToString(i==0?"N0":"0.0")+" "+new[]{"B","KiB","MiB","GiB","TiB"}[i];
    }
    void Plot(){
        var canvas=Get<Grid>("plot");
        double h=canvas.ActualHeight,width=canvas.ActualWidth;
        var points=new PointCollection();
        var geo=new StreamGeometry();
        double peak=Math.Max(1,rates.DefaultIfEmpty(0).Max());
        using(var c=geo.Open()){
            c.BeginFigure(new Point(0,h),true,true);
            for(int i=0;i<rates.Count;i++){
                var p=new Point(width*i/Math.Max(15,rates.Count-1),h-2-(h-7)*rates[i]/peak);
                points.Add(p);c.LineTo(p,true,false);
            }
            if(points.Count>0)c.LineTo(new Point(points.Last().X,h),true,false);
        }
        Get<System.Windows.Shapes.Polyline>("line").Points=points;Get<System.Windows.Shapes.Path>("area").Data=geo;
    }
    void Tick(bool sample){
        bool finished=t.Finished;
        if(finished){timer.Stop();active=false;}
        var time=t.Time.Elapsed;
        double seconds=time.TotalSeconds;
        long b=t.Bytes,total=t.Total;
        if(sample&&!t.Paused&&seconds>lastTime){
            rates.Add(Math.Max(0,b-lastBytes)/(seconds-lastTime));
            if(rates.Count>100)rates.RemoveAt(0);
            lastBytes=b;lastTime=seconds;
        }
        if(!compact)Plot();
        bool issues=t.Errors+t.Skipped>0;
        Txt("status").Text=finished?(t.Cancelled?L("বাতিল হয়েছে","Cancelled"):issues?L("রিপোর্ট দেখুন","Review report"):L("ট্রান্সফার সম্পন্ন","Transfer complete")):
            t.Cancelled?L("বন্ধ হচ্ছে…","Stopping…"):t.Paused?L("বিরতিতে","Paused"):!t.Scanned?L("ফাইল খোঁজা ও ট্রান্সফার চলছে","Scanning and transferring"):job.Move?L("মুভ হচ্ছে…","Moving…"):L("কপি হচ্ছে…","Copying…");
        var bar=Get<ProgressBar>("bar");
        bar.IsIndeterminate=!t.Scanned&&!finished;
        double pct=finished&&!t.Cancelled&&!issues?100:Math.Min(finished?100:99,100.0*(total>0?(double)b/total:(double)t.Done/Math.Max(1,t.Found)));
        bar.Value=pct;Txt("percent").Text=bar.IsIndeterminate?"…":Math.Floor(pct)+"%";
        Txt("speed").Text=Units(finished?b/Math.Max(0.001,seconds):t.Paused?0:rates.LastOrDefault())+"/s";
        Txt("elapsed").Text=String.Format("{0:00}:{1:00}:{2:00}",(int)time.TotalHours,time.Minutes,time.Seconds);
        Txt("done").Text=t.Done.ToString("N0")+" / "+t.Found.ToString("N0")+L(" ফাইল"," files")+(t.Fast>0?"   •   "+t.Fast+L(" ফোল্ডার সরানো হয়েছে"," folders relocated"):"");
        Txt("size").Text=Units(b)+" / "+Units(total);
        Txt("current").Text=finished?L("ফোল্ডার","Folders")+"  "+(t.Dirs+t.Fast)+"    •    "+(seconds>0?(long)(t.Done/seconds):0)+L(" ফাইল/সেকেন্ড"," files/s"):t.Current;
        Txt("to").Text=L("গন্তব্য   ","To   ")+job.Target;Txt("to").ToolTip=job.Target;
        Txt("issues").Text=L("এড়িয়ে যাওয়া  ","Skipped  ")+t.Skipped+"      •      "+L("ত্রুটি  ","Errors  ")+t.Errors;
        Txt("issues").Foreground=Brush(issues?"#A35314":"#53697E");
        Btn("pause").Content=finished?L("নতুন ট্রান্সফার","New transfer"):t.Paused?L("আবার শুরু","Resume"):L("বিরতি","Pause");
        Btn("cancel").Content=finished?L("গন্তব্য খুলুন","Open folder"):L("বাতিল","Cancel");
        Btn("pause").IsEnabled=Btn("cancel").IsEnabled=finished||!t.Cancelled;
        Btn("details").IsEnabled=finished||issues;
        var summary=Txt("status").Text;
        if(!finished&&!t.Cancelled&&!t.Paused&&t.Found>0){
            string count=t.Found.ToString("N0");
            summary=L(count+"টি ফাইল "+(job.Move?"মুভ":"কপি")+" হচ্ছে…",
                (job.Move?"Moving ":"Copying ")+count+(t.Found==1?" file…":" files…"));
        }
        Txt("miniStatus").Text=summary;
        Show("miniReport",issues);
        Btn("miniPause").Content=finished?"\uE710":t.Paused?"\uE768":"\uE769";
        Btn("miniCancel").Content=finished?"\uE8B7":"\uE71A";
    }
    void Reset(){
        SetCompact(false);
        t=null;sources.Clear();Combo("policy").SelectedIndex=0;Mode(false);UpdateList();
        Show("setup",true);Show("progress",false);
    }
    string LocalNote(string note){
        if(en)return note;
        int separator=note.IndexOf("   —   ",StringComparison.Ordinal);
        if(separator<0)return note;
        string prefix=note.Substring(0,separator+7);
        if(prefix.StartsWith("SKIP   "))prefix="এড়িয়ে যাওয়া   "+prefix.Substring(7);
        else if(prefix.StartsWith("ERROR   "))prefix="ত্রুটি   "+prefix.Substring(8);
        string detail=note.Substring(separator+7);
        string[,] messages={
            {"Already exists","একই নামের ফাইল আছে"},
            {"Link or cloud placeholder","লিংক বা ক্লাউড প্লেসহোল্ডার"},
            {"Choose an absolute folder or file path.","ফাইল বা ফোল্ডারের সম্পূর্ণ পাথ দিন।"},
            {"Unsupported path","এই পাথ সমর্থিত নয়"},
            {"Choose an existing destination folder.","বিদ্যমান গন্তব্য ফোল্ডার বেছে নিন।"},
            {"Select items inside the drive.","ড্রাইভের ভেতরের ফাইল বা ফোল্ডার বেছে নিন।"},
            {"Two sources have the same name","দুটি উৎসের নাম এক"},
            {"Source and destination overlap","উৎস ও গন্তব্য মিলে যাচ্ছে"},
            {"No sources.","উৎস বেছে নেওয়া হয়নি।"},
            {"Nested source selection","একটি উৎসের ভেতরে আরেকটি উৎস রয়েছে"},
            {"Destination overlaps another source","গন্তব্য অন্য একটি উৎসের সঙ্গে মিলে যাচ্ছে"},
            {"Source changed. Both copies retained.","উৎস বদলে গেছে। দুটি কপিই রাখা হয়েছে।"},
            {"No available name.","কোনো খালি নাম পাওয়া যায়নি।"},
            {"SHA-256 mismatch.","SHA-256 যাচাইয়ে অমিল পাওয়া গেছে।"}
        };
        for(int i=0;i<messages.GetLength(0);i++){
            string key=messages[i,0];
            if(detail==key||detail.StartsWith(key+": ",StringComparison.Ordinal))
                return prefix+messages[i,1]+detail.Substring(key.Length);
        }
        return prefix+detail;
    }
    void Report(){
        var report=new Window{Title="FlowCopy • "+L("রিপোর্ট","Report"),FontFamily=w.FontFamily,Width=660,Height=400,Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var content=new TextBox{IsReadOnly=true,Padding=new Thickness(18),TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=w.FontSize};
        content.Text=Txt("status").Text+"\r\n"+Txt("done").Text+"    "+Txt("size").Text+"\r\n"+Txt("issues").Text+"\r\n"+Txt("to").Text+"\r\n\r\n"+
            String.Join("\r\n",job.Sources.Take(100))+(job.Sources.Length>100?"\r\n…":"")+"\r\n\r\n"+String.Join("\r\n",t.Notes.Select(LocalNote))+(t.Errors+t.Skipped>1000?"\r\n…":"");
        content.Margin=new Thickness(12,0,12,12);content.Background=Brush("#CAFFFFFF");content.BorderThickness=new Thickness(0);
        DialogFrame(report,content);report.ShowDialog();
    }
    void Init(){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))w=(Window)XamlReader.Load(s);
        var pack=new Uri("pack://application:,,,/"+Assembly.GetExecutingAssembly().GetName().Name+";component/");
        // Resolve by script so mixed names, extensions and numbers keep the same face in either UI language.
        w.FontFamily=new FontFamily(pack,"Segoe UI, ./fonts/#Noto Serif Bengali, Global User Interface");
        Frame(w,Get<StackPanel>("lights"),68);
        WindowChrome.SetIsHitTestVisibleInChrome(Get<DockPanel>("tools"),true);
        On("lang",delegate{en=!en;Refresh();Preferences.English=en;});
        On("copy",()=>Mode(false));On("move",()=>Mode(true));
        On("settings",()=>Settings(true));On("back",()=>Settings(false));
        Box("hot").Checked+=delegate{Box("login").IsEnabled=true;};
        Box("hot").Unchecked+=delegate{Box("login").IsEnabled=false;Box("login").IsChecked=false;};
        On("save",delegate{
            Preferences.Apply(Box("hot").IsChecked==true,Box("menu").IsChecked==true,Box("login").IsChecked==true);
            Configure(Preferences.Hot);Settings(false);
        });
        On("clear",delegate{sources.Clear();UpdateList();});
        On("paste",Paste);
        On("files",delegate{
            var picker=new OpenFileDialog{Title=L("ফাইল বেছে নিন","Select files"),Multiselect=true,CheckFileExists=true,DereferenceLinks=false};
            if(picker.ShowDialog(w)==true)Add(picker.FileNames);
        });
        On("folder",delegate{
            string p=Picker.Choose(w,L("উৎস ফোল্ডার","Source folder"));if(p!=null)Add(new[]{p});
        });
        On("browse",delegate{
            string p=Picker.Choose(w,L("গন্তব্য ফোল্ডার","Destination folder"));if(p!=null)Dest.Text=p;
        });
        Get<Grid>("empty").SizeChanged+=delegate(object sender, SizeChangedEventArgs e){
            Show("folderArt",e.NewSize.Height>=137);
        };
        Get<Grid>("empty").MouseLeftButtonUp+=delegate{Btn("files").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
        Dest.TextChanged+=delegate{Show("hint",Dest.Text.Length==0);};
        List.AddHandler(Button.ClickEvent,new RoutedEventHandler(delegate(object sender,RoutedEventArgs a){
            Button b=a.OriginalSource as Button;if(b==null)return;
            sources.RemoveAll(s=>s.Full==(string)b.Tag);UpdateList();
        }));
        w.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(Get<Border>("shade").IsVisible){if(e.Key==Key.Escape)Settings(false);return;}
            if(t!=null)return;
            if(e.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control&&!Dest.IsKeyboardFocusWithin){
                e.Handled=true;Safe(Paste);
            }
            if(e.Key==Key.Delete&&List.IsKeyboardFocusWithin){
                foreach(Source s in List.SelectedItems.Cast<Source>().ToArray())sources.Remove(s);
                UpdateList();e.Handled=true;
            }
        };
        w.PreviewDragOver+=delegate(object sender,DragEventArgs e){
            e.Effects=t==null&&!Get<Border>("shade").IsVisible&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
        };
        w.PreviewDrop+=delegate(object sender,DragEventArgs e){
            if(t==null&&!Get<Border>("shade").IsVisible&&e.Data.GetDataPresent(DataFormats.FileDrop)){
                Safe(delegate{Add((string[])e.Data.GetData(DataFormats.FileDrop));});e.Effects=DragDropEffects.Copy;
            }else e.Effects=DragDropEffects.None;
            e.Handled=true;
        };
        On("start",Start);
        On("compact",()=>SetCompact(true));On("expand",()=>SetCompact(false));
        Action pause=delegate{if(!active)Reset();else{t.Pause(!t.Paused);Tick(false);}};
        Action cancel=delegate{
            if(!active){
                if(Directory.Exists(job.Target))Process.Start(new ProcessStartInfo(job.Target){UseShellExecute=true});
            }else if(Confirm(L("চলতি কাজ বন্ধ করবেন? সম্পন্ন ফাইলগুলো গন্তব্যে থাকবে।","Stop transferring? Completed items will stay at the destination.")))t.Cancel();
        };
        On("pause",pause);On("miniPause",pause);
        On("cancel",cancel);On("miniCancel",cancel);
        On("details",Report);On("miniReport",Report);
        Get<Grid>("plot").SizeChanged+=delegate{if(t!=null&&!compact)Plot();};
        timer.Interval=TimeSpan.FromMilliseconds(250);timer.Tick+=delegate{Tick(true);};
        en=Preferences.English;Refresh();
    }
    void Run(string[] args){
        bool first;
        using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
            args.Length==0 || args[0]=="--tray" ? @"Local\FlowCopy.Show.9C408DF3" : null,out first)){
            if(!first){
                if(args.Length==0)wake.Set();
                return;
            }
            RunWindow(args,wake);
        }
    }
    void RunWindow(string[] args,System.Threading.EventWaitHandle wake){
        var app=new Application();
        Init();
        child=args.Length>0&&args[0]=="--paste";
        bool hidden=args.Length>0&&args[0]=="--tray"&&Preferences.Hot;
        if(!child){
            hot=new ExplorerPaste(w,FromExplorer);
            tray=new Forms.NotifyIcon{Text="FlowCopy",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("FlowCopy",null,delegate{Foreground();});
            menu.Items.Add(L("বন্ধ করুন","Exit"),null,delegate{exit=true;w.Close();});
            tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{Foreground();};
            Configure(Preferences.Hot);
        }else Btn("settings").Visibility=Visibility.Collapsed;
        w.Closing+=delegate(object sender,CancelEventArgs e){
            if(enabled&&!exit){e.Cancel=true;w.Hide();return;}
            if(active){e.Cancel=true;exit=false;Foreground();Alert(L("আগে ট্রান্সফার শেষ করুন বা বাতিল করুন।","Finish or cancel the transfer first."));return;}
            if(hot!=null)hot.Dispose();if(tray!=null)tray.Dispose();
        };
        app.MainWindow=w;
        if(child)Safe(delegate{
            string path=args.Length>1&&args[1]!=""?Path.GetFullPath(args[1]):"";
            PasteFromExplorer(path,Clipboard.GetDataObject());
        });
        if(!hidden)w.Show();
        if(args.Length>0&&!args[0].StartsWith("--"))Safe(delegate{Add(args);});
        var listener=System.Threading.ThreadPool.RegisterWaitForSingleObject(wake,delegate(object state,bool timeout){
            if(!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(Foreground));
        },null,-1,false);
        try{app.Run();}finally{listener.Unregister(null);}
    }
#if PREVIEW
    void Shot(string file,int width=760,int height=620){
        w.Measure(new Size(width,height));w.Arrange(new Rect(0,0,width,height));w.UpdateLayout();
        var root=(FrameworkElement)w.Content;root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        // Rendering the content alone omits the native window's rounded outline.
        double radius=compact?CompactRadius:FullRadius;
        var preview=new DrawingVisual();
        using(var context=preview.RenderOpen()){
            context.DrawRoundedRectangle(new VisualBrush(root),null,new Rect(0,0,width,height),radius,radius);
        }
        bmp.Render(preview);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(file))encoder.Save(f);
    }
    static void ReadFaces(Drawing drawing,HashSet<string> faces){
        var group=drawing as DrawingGroup;
        if(group!=null)foreach(var child in group.Children)ReadFaces(child,faces);
        var run=drawing as GlyphRunDrawing;
        if(run!=null)faces.Add(run.GlyphRun.GlyphTypeface.FontUri.ToString());
    }
    void CheckType(){
        foreach(var weight in new[]{FontWeights.Normal,FontWeights.SemiBold,FontWeights.Bold}){
            var sample=new TextBlock {FontFamily=w.FontFamily,FontWeight=weight,FontSize=14,Text="Report ১২৩ সংযুক্তি.xlsx"};
            sample.Measure(new Size(500,80));sample.Arrange(new Rect(0,0,500,80));sample.UpdateLayout();
            var faces=new HashSet<string>();
            ReadFaces(VisualTreeHelper.GetDrawing(sample),faces);
            Console.WriteLine(weight+" mixed run: "+string.Join(", ",faces));
            if(!faces.Any(f=>f.ToLowerInvariant().Contains("notoserifbengali"))||!faces.Any(f=>f.ToLowerInvariant().Contains("segoeui") || f.ToLowerInvariant().Contains("seguisb")))
                throw new Exception("Missing typeface for mixed-language text.");
        }
    }
    void PreviewSettings(string file){
        Settings(true);
        foreach(string id in new[]{"hot","menu","login"})Box(id).IsChecked=false;
        Shot(file);
        Settings(false);
    }
    void Preview(){
        new Application();Init();
        Console.WriteLine("Default UI: "+Btn("start").Content);
        CheckType();
        en=true;Refresh();Shot("home.png");
        var content=(FrameworkElement)w.Content;
        double fieldTop=Dest.TransformToAncestor(content).Transform(new Point()).Y;
        var label=Txt("destinationLabel");
        double labelBottom=label.TransformToAncestor(content).Transform(new Point(0,label.ActualHeight)).Y;
        if(Dest.ActualWidth<content.ActualWidth-100 || fieldTop<labelBottom)
            throw new Exception("Destination must span the row below the label.");
        Console.WriteLine("Destination field width: "+Dest.ActualWidth);
        en=false;Refresh();Shot("bn.png");Shot("compact.png",658,524);
        if(LocalNote("SKIP   abc   —   Already exists")!="এড়িয়ে যাওয়া   abc   —   একই নামের ফাইল আছে")throw new Exception("Report localization failed.");
        PreviewSettings("options.png");
        en=true;Refresh();Add(new[]{@"C:\Projects\বার্ষিক প্রতিবেদন ২০২৬.pdf",@"C:\Projects\Invoices.xlsx"});Dest.Text=@"D:\Archive\2026\December\Projects\Documentation\বাংলা নথি\Financial reports";Shot("en.png");
        PreviewSettings("settings.png");
        job=new Job{Sources=new[]{@"C:\Desktop\Project"},Target=@"D:\Projects"};t=new Transfer(job){Done=2000,Found=3000,Bytes=4096000,Total=6144000,Scanned=true,Current=@"C:\Projects\Assets\icons\arrow.svg"};
        Show("setup",false);Show("progress",true);
        rates.AddRange(new double[]{0,4,8,5,8,7,11,6,8,9,7,9,11,9,11,8,7});
        Tick(false);Txt("elapsed").Text="00:00:05";Txt("speed").Text="800 KiB/s";Shot("progress.png");Plot();Shot("progress.png");
        active=true;
        t.Found=23487;t.Bytes=1314260000;t.Total=1932735283;
        SetCompact(true);
        foreach(bool english in new[]{true,false}){
            en=english;Refresh();Txt("elapsed").Text="00:00:42";Txt("speed").Text="24.5 MiB/s";
            var mini=Get<Border>("mini");
            mini.Measure(new Size(w.Width,double.PositiveInfinity));
            Shot(english?"mini.png":"mini-bn.png",(int)w.Width,(int)Math.Ceiling(mini.DesiredSize.Height+Get<Grid>("header").Height));
        }
        Btn("miniPause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!t.Paused||Txt("miniStatus").Text!="বিরতিতে")throw new Exception("Compact pause failed");
        Btn("expand").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(compact||!t.Paused||w.Width!=778||w.MinWidth!=676)throw new Exception("Expanded view was not restored");
        Btn("pause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(t.Paused)throw new Exception("Expanded resume failed");
        SetCompact(true);t.Skipped=1;t.Finished=true;Tick(false);
        if(Btn("miniReport").Visibility!=Visibility.Visible)throw new Exception("Missing compact report");
        Btn("miniPause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(compact||t!=null||Get<Grid>("setup").Visibility!=Visibility.Visible)throw new Exception("Compact reset failed");
        Console.WriteLine("PASS compact view, pause, expand, resume, report and reset");
    }
#endif
    [STAThread]static int Main(string[] args){
        try{
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
#if PREVIEW
            new App().Preview();
#else
            new App().Run(args);
#endif
            return 0;
        }catch(Exception e){
#if PREVIEW
            Console.WriteLine(e);
#else
            MessageBox.Show(e.GetBaseException().Message,"FlowCopy");
#endif
            return 1;
        }
    }
}
}
