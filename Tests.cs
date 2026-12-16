using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlowCopy;
class Tests {
    static void Assert(bool ok,string text){Console.WriteLine((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    static Transfer Run(string src,string dest,bool move=false,Collision policy=Collision.Skip,bool verify=false,bool force=false,int workers=6){
        var t=new Transfer(new Job{Sources=new[]{src},Target=dest,Move=move,Verify=verify,ForceCopy=force,Workers=workers,Policy=policy});
        t.Run();
        Console.WriteLine("{0} files in {1:0.000}s ({2:0} files/s), {3} errors, {4} skipped",t.Done,t.Time.Elapsed.TotalSeconds,t.Done/t.Time.Elapsed.TotalSeconds,t.Errors,t.Skipped);
        foreach(var line in t.Notes.Take(2))Console.WriteLine(line);
        return t;
    }
    static int Main(){
        AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
        AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
        string root=Path.GetFullPath("work\\run-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            string a=root+@"\উৎস",b=root+@"\dest",c=root+@"\more";
            Directory.CreateDirectory(a+@"\empty");Directory.CreateDirectory(b);Directory.CreateDirectory(c);
            var buf=new byte[2048];var r=new Random(42);
            for(int i=0;i<3000;i++){r.NextBytes(buf);File.WriteAllBytes(a+"\\"+i+".bin",buf);}
            var t=Run(a,b);
            Assert(t.Done==3000&&t.Bytes==6144000&&Directory.Exists(b+@"\উৎস\empty"),"parallel copy");
            Assert(Directory.GetFiles(a).All(p=>File.ReadAllBytes(p).SequenceEqual(File.ReadAllBytes(b+@"\উৎস\"+Path.GetFileName(p)))),"all bytes equal");
            t=Run(a,c,false,Collision.Skip,false,false,1);
            Assert(t.Done==3000,"one worker");
            t=Run(a,b,true);
            Assert(t.Skipped==3000&&File.Exists(a+@"\0.bin"),"skip keeps source");
            t=Run(a,a);
            Assert(t.Errors==1,"subfolder blocked");
            t=Run(a,root,true);
            Assert(t.Errors==1,"same folder blocked");
            string f=a+@"\0.bin",target=b+@"\0.bin";
            File.WriteAllText(target,"old");
            t=Run(f,b,false,Collision.Both,true);
            Assert(t.Done==1&&File.Exists(b+@"\0 (2).bin")&&File.ReadAllText(target)=="old","keep both");
            using(var l=File.Open(f,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
                t=Run(f,b,false,Collision.Replace);
                Assert(t.Errors==1&&File.ReadAllText(target)=="old","failed overwrite safe");
            }
            t=Run(f,b,true,Collision.Replace,true,true);
            Assert(t.Done==1&&!File.Exists(f)&&new FileInfo(target).Length==2048,"verified copy-delete path");
            t=Run(a,b,true,Collision.Replace);
            Assert(t.Done==2999&&!Directory.Exists(a),"merge move");
            Directory.CreateDirectory(a);File.WriteAllText(f,"1234");
            t=Run(a,c+@"\উৎস",true);
            Assert(t.Fast==1&&!Directory.Exists(a),"folder rename");
            File.WriteAllBytes(root+@"\large.bin",new byte[12*1024*1024]);
            t=Run(root+@"\large.bin",c,false,Collision.Skip,true);
            Assert(t.Done==1&&t.Bytes==12582912,"large verified");
            var cancel=new Transfer(new Job{Sources=new[]{c},Target=b});
            var task=Task.Run(()=>cancel.Run());
            SpinWait.SpinUntil(()=>cancel.Done>=5||cancel.Finished,5000);
            cancel.Pause(true);Thread.Sleep(50);
            long n=cancel.Done;Thread.Sleep(80);
            Assert(!cancel.Finished && cancel.Done==n,"paused");
            cancel.Cancel();Assert(task.Wait(5000)&&cancel.Cancelled&&!Directory.EnumerateFiles(root,"*.part",SearchOption.AllDirectories).Any(),"cancel clean");
            string deep=root;
            for(int i=0;i<12;i++)deep+=@"\1234567890123456789012345";
            Directory.CreateDirectory(deep);
            File.WriteAllText(deep+@"\deep.txt","abc");
            t=Run(deep+@"\deep.txt",c);
            Assert(t.Done==1,"long path");
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
        finally{if(root.StartsWith(Path.GetFullPath("work")+@"\run-",StringComparison.OrdinalIgnoreCase)) Directory.Delete(root,true);}
    }
}
