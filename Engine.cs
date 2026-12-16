using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text;
using System.Diagnostics;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace FlowCopy {
public enum Collision { Skip, Both, Replace }
public sealed class Job {
    public string[] Sources;
    public string Target;
    public int Workers = 6;
    public bool Move, Verify;
#if TEST
    public bool ForceCopy;
#endif
    public Collision Policy;
}
public sealed class Transfer {
    readonly Job job;
    readonly CancellationTokenSource stop = new CancellationTokenSource();
    readonly ManualResetEventSlim gate = new ManualResetEventSlim(true);
    readonly BlockingCollection<Entry> pending = new BlockingCollection<Entry>(2048);
    readonly List<string> folders = new List<string>();
    readonly object sync = new object();
    readonly List<string> notes = new List<string>();
    public long Found, Total, Bytes, Done, Skipped, Errors, Fast, Dirs;
    public volatile bool Scanned, Finished, Paused;
    public volatile string Current = "";
    public readonly Stopwatch Time = new Stopwatch();
    public bool Cancelled { get { return stop.IsCancellationRequested; } }
    public string[] Notes { get { lock(sync) return notes.ToArray(); } }
    public Transfer(Job j) { job=j; }
    public void Pause(bool pause) {
        lock(sync) {
            if(Finished || Cancelled) return;
            Paused=pause;
            if(pause){gate.Reset();Time.Stop();} else {Time.Start();gate.Set();}
        }
    }
    public void Cancel(){ stop.Cancel(); gate.Set(); }
    void Check(){ gate.Wait(stop.Token); stop.Token.ThrowIfCancellationRequested(); }
    void Issue(string path, string text, bool skip=false) {
        if(skip) Interlocked.Increment(ref Skipped); else Interlocked.Increment(ref Errors);
        lock(sync) if(notes.Count<1000) notes.Add((skip?"SKIP":"ERROR")+"   "+path+"   —   "+text);
    }
    class Entry { public string From,To; public long Size; }
    static readonly StringComparer Eq=StringComparer.OrdinalIgnoreCase;
    static bool Inside(string child,string parent) {
        return Eq.Equals(child,parent) || child.StartsWith(parent.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    }
    static string Full(string path) {
        if(string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\?\") || path.StartsWith(@"\\.\") ||
            (!path.StartsWith(@"\\") && (path.Length<3 || path[1]!=':' || (path[2]!='\\' && path[2]!='/'))))
            throw new IOException("Choose an absolute folder or file path.");
        string p=Path.GetFullPath(path);
        if(p.Substring(2).Contains(":")) throw new IOException("Unsupported path: "+p);
        return p.Length==Path.GetPathRoot(p).Length?p:p.TrimEnd('\\');
    }
    static void Normal(string path) {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException("Link or cloud placeholder: "+path);
    }
    static void Parents(string path) {
        for(DirectoryInfo d=new DirectoryInfo(path);d!=null;d=d.Parent) Normal(d.FullName);
    }
    static string Native(string p) {return p.StartsWith(@"\\")?@"\\?\UNC\"+p.Substring(2):@"\\?\"+p;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint GetFinalPathNameByHandle(SafeFileHandle h,StringBuilder value,uint size,uint flags);
    static string Actual(string p) {
        using(var h=CreateFile(Native(p),0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
            if(h.IsInvalid) throw new Win32Exception();
            var sb=new StringBuilder(32768);
            uint n=GetFinalPathNameByHandle(h,sb,32768,0);
            if(n==0 || n>=32768) throw new Win32Exception();
            return sb.ToString().TrimEnd('\\');
        }
    }
    List<Entry> Plan(){
        string dest=Full(job.Target);
        if(!Directory.Exists(dest))throw new IOException("Choose an existing destination folder.");
        Parents(dest);
        string realDest=Actual(dest);
        var roots=new List<Entry>();
        var names=new HashSet<string>(Eq);
        var paths=new HashSet<string>(Eq);
        foreach(string raw in job.Sources){
            Check();
            string p=Full(raw);
            if(Path.GetDirectoryName(p)==null) throw new IOException("Select items inside the drive.");
            Normal(p);
            Parents(Path.GetDirectoryName(p));
            string real=Actual(p);
            if(!paths.Add(real))continue;
            string name=Path.GetFileName(p);
            if(!names.Add(name))throw new IOException("Two sources have the same name: "+name);
            string to=Path.Combine(dest,name);
            string mapped=realDest+"\\"+name;
            if(Inside(realDest,real) || Inside(real,mapped) || Inside(mapped,real))
                throw new IOException("Source and destination overlap: "+p);
            roots.Add(new Entry{From=p,To=to});
        }
        if(roots.Count==0)throw new IOException("No sources.");
        foreach(string p in paths){
            for(int i=p.LastIndexOf('\\');i>3;i=p.LastIndexOf('\\',i-1))
                if(paths.Contains(p.Substring(0,i))) throw new IOException("Nested source selection: "+p);
            if(Inside(p,realDest) && names.Contains(p.Substring(realDest.Length+1).Split('\\')[0]))
                throw new IOException("Destination overlaps another source: "+p);
        }
        return roots;
    }
    public void Run(){
        Time.Start();
        try {
            var roots=Plan();
            var tasks=Enumerable.Range(0,Math.Max(1,Math.Min(job.Workers,32))).Select(i=>Task.Factory.StartNew(Consume,CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default)).ToArray();
            try {
                foreach(var e in roots){
                    Check();
                    try {
                        if(Directory.Exists(e.From)) Scan(e);
                        else Add(new FileInfo(e.From),e.To);
                    } catch(OperationCanceledException){throw;} catch(Exception ex){Issue(e.From,ex.Message);}
                }
            } finally { Scanned=true;pending.CompleteAdding();Task.WaitAll(tasks); }
            if(job.Move && Errors==0 && Skipped==0){
                for(int i=folders.Count-1;i>=0;i--){
                    Check();
                    try { Normal(folders[i]); Directory.Delete(folders[i],false); }
                    catch(Exception ex){Issue(folders[i],ex.Message);}
                }
            }
        } catch(OperationCanceledException){} catch(Exception ex){Issue(job.Target,ex.GetBaseException().Message);}
        finally { Time.Stop();Finished=true;pending.Dispose(); }
    }
    void Scan(Entry root){
        var stack=new Stack<Entry>();stack.Push(root);
        while(stack.Count>0){
            Check();
            var d=stack.Pop();
            try{
                Normal(d.From);
                if(job.Move &&
#if TEST
                    !job.ForceCopy &&
#endif
                    !Directory.Exists(d.To) && Rename(Native(d.From),Native(d.To),0)){
                    Interlocked.Increment(ref Fast);continue;
                }
                Directory.CreateDirectory(d.To);
                Normal(d.To);
                Interlocked.Increment(ref Dirs);
                if(job.Move)folders.Add(d.From);
                foreach(var f in new DirectoryInfo(d.From).EnumerateFileSystemInfos()){
                    Check();
                    if((f.Attributes&FileAttributes.ReparsePoint)!=0){Issue(f.FullName,"Link or cloud placeholder",true);continue;}
                    string to=Path.Combine(d.To,f.Name);
                    if(f is DirectoryInfo)stack.Push(new Entry{From=f.FullName,To=to});
                    else Add((FileInfo)f,to);
                }
            }catch(OperationCanceledException){throw;}catch(Exception ex){Issue(d.From,ex.Message);}
        }
    }
    void Add(FileInfo f,string to){
        long size=f.Length;
        Interlocked.Increment(ref Found);Interlocked.Add(ref Total,size);
        pending.Add(new Entry{From=f.FullName,To=to,Size=size},stop.Token);
    }
    void Consume(){
        try{
            foreach(var e in pending.GetConsumingEnumerable(stop.Token)){
                Check();
                Current=e.From;
                try{Send(e);}catch(OperationCanceledException){return;}catch(Exception ex){Issue(e.From,ex.Message);}
            }
        }catch(OperationCanceledException){}
    }
    delegate uint Progress(long total,long copied,long stream,long sent,uint index,uint reason,IntPtr input,IntPtr output,IntPtr data);
    [DllImport("kernel32.dll",EntryPoint="MoveFileExW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool Rename(string from,string to,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CopyFileEx(string from,string to,Progress callback,IntPtr data,IntPtr cancel,uint flags);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle h,int kind,ref int info,int size);
    [StructLayout(LayoutKind.Sequential)]
    struct FileId {public uint attrs,ct1,ct2,at1,at2,wt1,wt2,serial,hi,lo,count,id1,id2;}
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle h,out FileId id);
    static void RemoveOriginal(FileStream original,string path){
        using(var h=CreateFile(Native(path),0x10000,7,IntPtr.Zero,3,0x00200000,IntPtr.Zero)){
            if(h.IsInvalid)throw new Win32Exception();
            FileId a,b;
            if(!GetFileInformationByHandle(original.SafeFileHandle,out a)||!GetFileInformationByHandle(h,out b)
                ||a.serial!=b.serial||a.id1!=b.id1||a.id2!=b.id2||(b.attrs&1024)!=0)
                throw new IOException("Source changed. Both copies retained.");
            int delete=1;
            if(!SetFileInformationByHandle(h,4,ref delete,4))throw new Win32Exception();
        }
    }
    byte[] Hash(Stream f){
        using(var sha=SHA256.Create()){
            var buf=new byte[(int)Math.Min(524288,Math.Max(f.Length,4096))];
            int n;
            while((n=f.Read(buf,0,buf.Length))>0){Check();sha.TransformBlock(buf,0,n,buf,0);}
            sha.TransformFinalBlock(buf,0,0);
            return sha.Hash;
        }
    }
    static string Unique(string file){
        for(int i=2;i<100000;i++){
            string candidate=Path.Combine(Path.GetDirectoryName(file),Path.GetFileNameWithoutExtension(file)+" ("+i+")"+Path.GetExtension(file));
            if(!File.Exists(candidate)&&!Directory.Exists(candidate))return candidate;
        }
        throw new IOException("No available name.");
    }
    void Send(Entry e){
        string dest=e.To;
        if(File.Exists(dest)){
            if(job.Policy==Collision.Skip){Issue(e.From,"Already exists",true);return;}
            if(job.Policy==Collision.Both)dest=Unique(dest);else Normal(dest);
        }
        uint replace=job.Policy==Collision.Replace?1u:0u;
#if TEST
        if(job.ForceCopy){Copy(e,dest,replace);return;}
#endif
        if(job.Move && Rename(Native(e.From),Native(dest),replace)){
            Interlocked.Add(ref Bytes,e.Size);Interlocked.Increment(ref Done);return;
        }
        if(job.Move && Marshal.GetLastWin32Error()!=17)throw new Win32Exception();
        Copy(e,dest,replace);
    }
    void Copy(Entry e,string dest,uint replace){
        string temp=Path.Combine(Path.GetDirectoryName(dest),".flow-"+Guid.NewGuid().ToString("N")+".part");
        long counted=0;
        bool staged=false,committed=false;
        try{
            using(var source=(job.Move||job.Verify)?new FileStream(e.From,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete):null){
                Progress cb=delegate(long total,long copied,long stream,long sent,uint index,uint reason,IntPtr input,IntPtr output,IntPtr data){
                    gate.Wait();
                    if(Cancelled)return 1;
                    long v=Math.Min(e.Size,copied);
                    Interlocked.Add(ref Bytes,v-counted);counted=v;return 0;
                };
                if(!CopyFileEx(Native(e.From),Native(temp),e.Size>=1048576?cb:null,IntPtr.Zero,IntPtr.Zero,1)){
                    int error=Marshal.GetLastWin32Error();
                    staged=error!=80 && error!=183;
                    if(Cancelled)throw new OperationCanceledException();
                    throw new Win32Exception(error);
                }
                staged=true;
                Check();
                if(source!=null){
                    using(var target=File.OpenRead(temp)){
                        if(source.Length!=target.Length || !Hash(source).SequenceEqual(Hash(target)))
                            throw new IOException("SHA-256 mismatch.");
                    }
                }
                Check();
                if(!Rename(Native(temp),Native(dest),replace|(job.Move?8u:0u)))throw new Win32Exception();
                committed=true;
                Interlocked.Add(ref Bytes,e.Size-counted);
                if(job.Move)RemoveOriginal(source,e.From);
                Interlocked.Increment(ref Done);
            }
        } finally {
            if(!committed){
                Interlocked.Add(ref Bytes,-counted);
                if(staged && File.Exists(temp)){
                    try{File.SetAttributes(temp,FileAttributes.Normal);File.Delete(temp);}catch(Exception ex){Issue(temp,ex.Message);}
                }
            }
        }
    }
}
}
