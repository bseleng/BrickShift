// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Reflection;
using System.Linq;
using System.Net;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace BrickShift {
internal class Medium {
    public string name {get;set;}
    public string os {get;set;}
    public string id {get;set;}
    public string device {get;set;}
    public string volume {get;set;}
    public string token {get;set;}
    public string version {get;set;}
    public string handheld {get;set;}
    public long size_bytes {get;set;}
    public bool locked {get;set;}
    public bool flash_drive {get;set;}
    public bool Update {get{return device=="brick" && handheld==null && (os=="TortOS" || os=="ZyperOS");}}
    public bool Fresh {get{return os==null && device==null;}}
    public override string ToString() {
        return (volume??id)+"   "+name+"  "+version+"   ·   "+(size_bytes/1e9).ToString("0.#")+" GB";
    }
}
internal sealed class Firmware : IDisposable {
    readonly string engine,dir;
    readonly Action<string> status;
    internal Firmware(string cache,Action<string> callback) {
        dir=cache; status=callback;
        Directory.CreateDirectory(dir);
        engine=Path.Combine(dir,"engine-"+Guid.NewGuid().ToString("N")+".exe");
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("engine"))
        using(var f=new FileStream(engine,FileMode.CreateNew,FileAccess.Write,FileShare.None)) s.CopyTo(f);
    }
    public void Dispose(){File.Delete(engine);}
    static string Args(params string[] args){
        return string.Join(" ",args.Select(a=>"\""+a.TrimEnd('\\')+"\""));
    }
    internal async Task<string> Run(params string[] args) {
        var info=new ProcessStartInfo(engine,Args(args)){UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        using(var p=Process.Start(info)){
            Task<string> err=p.StandardError.ReadToEndAsync();
            string line,last=null;
            while((line=await p.StandardOutput.ReadLineAsync())!=null) {
                last=line;
                if(args[0]!="list" && !line.StartsWith("SHA "))status(line);
            }
            await Task.Run(()=>p.WaitForExit());
            string detail=await err;
            if(p.ExitCode!=0) throw new IOException("Ошибка сборки: "+detail);
            return last;
        }
    }
    internal async Task<Medium[]> List() {
        var json=await Run("list");
        return new JavaScriptSerializer().Deserialize<Medium[]>(json)
            .Where(m=>!m.locked && !m.flash_drive && (m.Fresh || m.Update) && m.size_bytes>=4000000000L).ToArray();
    }
    internal async Task Get(string url,string path,string sha,string label) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if(!File.Exists(path)){
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var web=new WebClient()){
                    web.Headers[HttpRequestHeader.UserAgent]="BrickShift/0.4";
                    int previous=-1;
                    web.DownloadProgressChanged+=(s,e)=>{if(e.ProgressPercentage!=previous) {
                        previous=e.ProgressPercentage;status(label+"   "+previous+"%");}};
                    await web.DownloadFileTaskAsync(new Uri(url),temp);
                }
                await Task.Run(()=>Card.VerifyFile(temp,sha));
                File.Move(temp,path);
            } finally {if(File.Exists(temp))File.Delete(temp);}
        }
        await Task.Run(()=>Card.VerifyFile(path,sha));
    }
    internal async Task<string> Prepare(string mode,string output){
        status("Проверка драйверов Brick");
        using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("drivers"))){
            int i=0;
            while(!r.EndOfStream){
                string[] f=r.ReadLine().Split(' ');
                await Get(f[4],Path.Combine(dir,"driver",f[3]),f[1],"Драйверы  "+(++i)+" / 14");
            }
        }
        string stage=Path.Combine(dir,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        string file=Path.Combine(stage,"source.img.xz");
        try {
            status("Проверка встроенного образа BrickShift");
            var asm=Assembly.GetExecutingAssembly();
            await Task.Run(()=>{
                using(var data=asm.GetManifestResourceStream("source"))
                using(var dst=new FileStream(file,FileMode.CreateNew,FileAccess.Write))data.CopyTo(dst);
                using(var h=new StreamReader(asm.GetManifestResourceStream("source.sha256")))Card.VerifyFile(file,h.ReadToEnd().Trim());
            });
            string msg=await Run("prepare",stage,mode,output,dir);
            if(msg==null || !msg.StartsWith("SHA ") || msg.Length!=68) throw new IOException("Образ не проверен.");
            return msg.Substring(4);
        } finally {
            File.Delete(file);
            File.Delete(Path.Combine(stage,"source.img"));
            Directory.Delete(stage);
        }
    }
    internal async Task Flash(Medium card,string file,string sha) {
        // Reconfirm the physical identity after preparing the image. UAC only for raw I/O.
        if(!(await List()).Any(m=>m.token==card.token)) throw new IOException("Карта изменилась. Выберите заново.");
        var psi=new ProcessStartInfo(engine,Args("flash",file,sha,card.token,card.Update?"update":"fresh","gui")){
            UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory};
        using(var p=Process.Start(psi)){
            await Task.Run(()=>p.WaitForExit());
            if(p.ExitCode!=0)throw new IOException("Запись не подтверждена. Проверьте сообщение модуля записи.");
        }
    }
}
}
