// SPDX-License-Identifier: GPL-3.0-only
// Only metadata ships. All firmware is read from the user's selected folder.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Net;
using System.Web.Script.Serialization;

namespace BrickShift {
internal static class Bios {
    internal class Rule {
        internal readonly string SystemName, Relative, Digest;
        internal readonly long Size;
        internal string FileName {get{return Path.GetFileName(Relative);}}
        internal Rule(string platform,string name,long size,string digest) {
            SystemName=platform; Relative=name; Size=size; Digest=digest;
        }
    }
    // Known dumps only. MD5 here identifies a ROM in existing platform catalogs.
    static readonly Rule[] Rules={
        new Rule("Dreamcast",@"dc\dc_boot.bin",2097152,"e10c53c2f8b90bab96ead2d368858623"),
        new Rule("Dreamcast",@"dc\dc_flash.bin",131072,"0a93f7940c455905bea6e392dfde92a4"),
        new Rule("NAOMI",@"dc\naomi.zip",9420894,"5f0d2310d42658f2ffe42d2e16d234e0"),
        new Rule("Atomiswave",@"dc\awbios.zip",42687,"d4b795d56182cbc50c7f4e9ec172cff2"),
        new Rule("Neo Geo","neogeo.zip",1861788,"c74b89453a828ba7e434c610214bf6a1"),
        new Rule("Neo Geo CD",@"neocd\neocd.bin",524288,"f39572af7584cb5b3f70ae8cc848aba2"),
        new Rule("PlayStation","scph5501.bin",524288,"490f666e1afb15b7362b406ed1cea246"),
        new Rule("Sega CD","bios_CD_U.bin",131072,"2efd74e3232ff260e371b99f84024f7f"),
        new Rule("Sega CD","bios_CD_E.bin",131072,"e66fa1dc5820d254611fdcdba0662372"),
        new Rule("Sega CD","bios_CD_J.bin",131072,"278a9397d192149e84e820ac621a8edd"),
        new Rule("Saturn","saturn_bios.bin",524288,"af5828fdff51384f99b3c4926be27762"),
        new Rule("Saturn","sega_101.bin",524288,"85ec9ca47d8f6807718151cbcca8b964"),
        new Rule("Saturn","mpr-17933.bin",524288,"3240872c70984b6cbfda1586cab68dbe"),
        new Rule("3DO","panafz10.bin",1048576,"51f2f43ae2f3508a14d9f56597e2d3ce"),
        new Rule("PC Engine CD","syscard3.pce",262144,"38179df8f4ac870017db21ebcbf53114"),
        new Rule("Atari Lynx","lynxboot.img",512,"fcd403db69f54290b51035d82f835e7b"),
        new Rule("Atari 5200","5200.rom",2048,"281f20ea4320404ec820fb7ec0693b38"),
        new Rule("ColecoVision","coleco.rom",8192,"2c66f5911e5b42b8ebe113403548eee7"),
        new Rule("Famicom Disk System","disksys.rom",8192,"ca30b50f880eb660a320674ed365ef7a"),
        new Rule("Game Boy Advance","gba_bios.bin",16384,"a860e8c0b6d573d191e4ec7db1b1e4f6"),
        new Rule("Nintendo DS","bios7.bin",16384,"df692a80a5b1bc90728bc3dfc76cd948"),
        new Rule("Nintendo DS","bios9.bin",4096,"a392174eb3e572fed6447e956bde4b25"),
        new Rule("Nintendo DS","firmware.bin",262144,"e45033d9b0fa6b0de071292bba7c9d13"),
        new Rule("Pokémon Mini","bios.min",4096,"1e4fb124a3a886865acb574f388c803d")
    };
    static string Digest(byte[] bytes) {
        using(var md=MD5.Create())return BitConverter.ToString(md.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }
    static bool Link(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;}
    static IEnumerable<FileInfo> Walk(DirectoryInfo dir) {
        if(Link(dir.FullName))yield break;
        foreach(var f in dir.EnumerateFiles()) if(!Link(f.FullName))yield return f;
        foreach(var d in dir.EnumerateDirectories())foreach(var f in Walk(d))yield return f;
    }
    internal class Item {
        internal Rule Target;
        internal string Source,State;
        internal bool CanAdd;
        public override string ToString(){return Target.SystemName+"   ·   "+Target.Relative+"   ·   "+State;}
    }
    internal static List<Item> Scan(string source,string card) {
        var found=new Dictionary<string,string>();
        var sizes=new HashSet<long>(Rules.Select(r=>r.Size));
        var all=Walk(new DirectoryInfo(source));
        if(card!=null && Directory.Exists(Path.Combine(card,"Bios")))
            all=all.Concat(Walk(new DirectoryInfo(Path.Combine(card,"Bios"))));
        foreach(var f in all){
            if(!sizes.Contains(f.Length))continue;
            string md=Digest(File.ReadAllBytes(f.FullName));
            if(!found.ContainsKey(md))found.Add(md,f.FullName);
        }
        var result=new List<Item>();
        foreach(var r in Rules){
            string src;
            bool available=found.TryGetValue(r.Digest,out src);
            string dst=card==null?null:Path.Combine(card,"Bios",r.Relative);
            bool exists=File.Exists(dst);
            bool ok=exists && !Link(dst) && new FileInfo(dst).Length==r.Size && Digest(File.ReadAllBytes(dst))==r.Digest;
            result.Add(new Item{Target=r,Source=src,CanAdd=available && !exists,
                State=ok?"уже есть":exists?"другая версия, пропуск":available?"найден":"нет совпадения"});
        }
        return result;
    }
    static void Add(string root,string relative,byte[] data) {
        string dst=Path.Combine(root,relative);
        string dir=Path.GetDirectoryName(dst);
        for(var p=new DirectoryInfo(dir);p!=null;p=p.Parent)
            if(p.Exists && Link(p.FullName))throw new IOException("Ссылка в пути назначения.");
        Directory.CreateDirectory(dir);
        string temp=Path.Combine(dir,".brickshift-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){f.Write(data,0,data.Length);f.Flush(true);}
            if(!data.SequenceEqual(File.ReadAllBytes(temp)))throw new IOException("Ошибка проверки "+relative);
            File.Move(temp,dst);
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    internal static int Copy(string card,IEnumerable<Item> items){
        int count=0;
        foreach(var item in items.Where(i=>i.CanAdd)){
            var r=item.Target;
            if(File.Exists(Path.Combine(card,"Bios",r.Relative)))continue;
            var bytes=File.ReadAllBytes(item.Source);
            if(bytes.Length!=r.Size || Digest(bytes)!=r.Digest)throw new IOException("Исходный файл изменился: "+r.FileName);
            Add(card,Path.Combine("Bios",r.Relative),bytes);count++;
        }
        return count;
    }
    const string Repo="libretro-thumbnails/Sega_-_Dreamcast";
    public class Catalog {public Entry[] tree {get;set;}}
    public class Entry {public string path {get;set;}public string sha {get;set;}public int size {get;set;}}
    internal static int Covers(string card){
        var dir=Path.Combine(card,"Roms","Dreamcast");
        if(!Directory.Exists(dir) || Link(dir))return 0;
        var names=Directory.EnumerateFiles(dir).Where(f=>new[]{".chd",".gdi",".cdi",".m3u",".cue"}.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Select(f=>Path.GetFileNameWithoutExtension(f)+".png").Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(n=>!File.Exists(Path.Combine(dir,".media",n))).ToList();
        if(names.Count==0)return 0;
        using(var web=new WebClient()){
            web.Headers[HttpRequestHeader.UserAgent]="BrickShift";
            web.Encoding=System.Text.Encoding.UTF8;
            var index=new JavaScriptSerializer().Deserialize<Catalog>(web.DownloadString("https://api.github.com/repos/"+Repo+"/git/trees/master:Named_Boxarts"));
            int count=0;
            foreach(string name in names){
                string match=name.Replace('&','_');
                var e=index.tree.FirstOrDefault(x=>String.Equals(x.path,match,StringComparison.OrdinalIgnoreCase));
                if(e==null || e.size<=8 || e.size>8388608)continue;
                byte[] data=web.DownloadData("https://raw.githubusercontent.com/"+Repo+"/master/Named_Boxarts/"+Uri.EscapeDataString(e.path));
                if(data.Length!=e.size || !data.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))throw new InvalidDataException(name);
                using(var sha=SHA1.Create()){
                    var header=System.Text.Encoding.ASCII.GetBytes("blob "+data.Length+"\0");
                    if(BitConverter.ToString(sha.ComputeHash(header.Concat(data).ToArray())).Replace("-","").ToLowerInvariant()!=e.sha)
                        throw new InvalidDataException(name);
                }
                Add(dir,Path.Combine(".media",name),data);count++;
            }
            return count;
        }
    }
}
}
