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
    public class Entry {public string mode {get;set;}public string path {get;set;}public string sha {get;set;}public int size {get;set;}}
    internal sealed class Artwork {
        internal string PathName;
        internal byte[] Bytes;
    }
    internal static string Repository(string system){
        switch(system){
            case "Dreamcast":return Repo;
            case "Master System":return "libretro-thumbnails/Sega_-_Master_System_-_Mark_III";
            case "Game Gear":return "libretro-thumbnails/Sega_-_Game_Gear";
            case "Neo Geo Pocket Color":return "libretro-thumbnails/SNK_-_Neo_Geo_Pocket_Color";
            case "PlayStation":return "libretro-thumbnails/Sony_-_PlayStation";
            case "Genesis":return "libretro-thumbnails/Sega_-_Mega_Drive_-_Genesis";
            case "Game Boy Advance":return "libretro-thumbnails/Nintendo_-_Game_Boy_Advance";
            case "Game Boy":return "libretro-thumbnails/Nintendo_-_Game_Boy";
            case "Game Boy Color":return "libretro-thumbnails/Nintendo_-_Game_Boy_Color";
            case "SNES":return "libretro-thumbnails/Nintendo_-_Super_Nintendo_Entertainment_System";
            case "NES":return "libretro-thumbnails/Nintendo_-_Nintendo_Entertainment_System";
            default:return null;
        }
    }
    static string Inner(GameLibrary.Game game){
        if(!game.FileName.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))return null;
        try{
            using(var f=File.OpenRead(game.FileName))
            using(var zip=new System.IO.Compression.ZipArchive(f,System.IO.Compression.ZipArchiveMode.Read)){
                var rom=zip.Entries.Where(x=>new[]{".gba",".gb",".gbc",".nes",".fds",".sfc",".smc",".md",".gen",".sms",".gg",".ngp",".ngc",".bin"}
                    .Contains(Path.GetExtension(x.Name).ToLowerInvariant())).Take(2).ToArray();
                return rom.Length==1?rom[0].Name:null;
            }
        } catch(InvalidDataException){return null;}
    }
    static string ArtKey(string filename){
        return Path.GetFileNameWithoutExtension(filename).Replace('&','_').Trim().ToLowerInvariant();
    }
    static string TitleKey(string key){
        return System.Text.RegularExpressions.Regex.Replace(key,@" \((?:usa|europe|japan|world|asia|australia|canada|korea|brazil|france|germany|spain|uk|en|rev |v\d|sgb enhanced|gb compatible)[^)]*\)","").Trim();
    }
    static string LooseTitle(string name){
        var key=TitleKey(name);
        key=System.Text.RegularExpressions.Regex.Replace(key,@" \(disc [0-9]+\)$","");
        return key.Replace(" - "," ").Replace(" ","").Replace("'","").Replace(".","");
    }
    static int Rank(string name){
        string key=ArtKey(name);
        return key.Contains("(usa")?0:key.Contains("(world")?1:key.Contains("(europe")?2:3;
    }
    static readonly Dictionary<string,Catalog> catalogues=new Dictionary<string,Catalog>();
    static Catalog LoadCatalogue(WebClient web,string repo){
        lock(catalogues){
            Catalog index;
            if(catalogues.TryGetValue(repo,out index))return index;
            web.Headers[HttpRequestHeader.UserAgent]="BrickShift";
            var json=new JavaScriptSerializer {MaxJsonLength=16*1024*1024};
            index=json.Deserialize<Catalog>(web.DownloadString("https://api.github.com/repos/"+repo+"/git/trees/master:Named_Boxarts"));
            if(index==null || index.tree==null)throw new InvalidDataException("Не удалось прочитать каталог "+repo);
            catalogues.Add(repo,index);
            return index;
        }
    }
    sealed class Request {
        internal string Url,Target;
        internal Entry Item;
    }
    internal static List<Artwork> Fetch(IEnumerable<GameLibrary.Game> games,Action<string> progress){
        var batch=new List<Artwork>();
        var requests=new List<Request>();
        long total=0;
        var pending=games.Where(g=>!g.HasArt && Repository(g.SystemName)!=null)
            .GroupBy(g=>g.Cover,StringComparer.OrdinalIgnoreCase).Select(g=>g.First())
            .Select(g=>new {Game=g,Rom=Inner(g)});
        using(var web=new WebClient()){
            web.Encoding=System.Text.Encoding.UTF8;
            foreach(var group in pending.GroupBy(g=>g.Rom!=null && g.Rom.EndsWith(".fds",StringComparison.OrdinalIgnoreCase)
                ?"libretro-thumbnails/Nintendo_-_Family_Computer_Disk_System":Repository(g.Game.SystemName))){
                string repo=group.Key;
                progress("Поиск обложек · "+group.First().Game.SystemName);
                var index=LoadCatalogue(web,repo);
                // 120000 entries are links, not images. Prefer a verified regular
                // PNG for the same title across regions and revisions.
                var entries=index.tree.Where(e=>e.mode=="100644" && e.size>8 && e.size<=8388608 &&
                    e.path.EndsWith(".png",StringComparison.OrdinalIgnoreCase)).ToList();
                var exact=entries.ToLookup(e=>ArtKey(e.path));
                var sorted=entries.OrderBy(e=>Rank(e.path)).ToList();
                var titles=sorted.ToLookup(e=>TitleKey(ArtKey(e.path)));
                var loose=sorted.ToLookup(e=>LooseTitle(ArtKey(e.path)));
                foreach(var g in group){
                    string raw=ArtKey(g.Game.Cover);
                    string inside=g.Rom==null?raw:ArtKey(g.Rom);
                    var e=exact[inside].FirstOrDefault()??exact[raw].FirstOrDefault()
                        ??titles[TitleKey(inside)].FirstOrDefault()??titles[TitleKey(raw)].FirstOrDefault()
                        ??loose[LooseTitle(inside)].FirstOrDefault()??loose[LooseTitle(raw)].FirstOrDefault();
                    if(e==null || total+e.size>64*1024*1024)continue;
                    requests.Add(new Request{Target=g.Game.Cover,Item=e,
                        Url="https://raw.githubusercontent.com/"+repo+"/master/Named_Boxarts/"+Uri.EscapeDataString(e.path)});
                    total+=e.size;
                }
            }
        }
        int failed=0;
        Parallel.ForEach(requests,new ParallelOptions{MaxDegreeOfParallelism=6},r=>{
            var e=r.Item;
            byte[] data=null;
            for(int attempt=0;attempt<2 && data==null;attempt++){
                try{using(var client=new WebClient())data=client.DownloadData(r.Url);}
                catch(WebException){if(attempt==0)System.Threading.Thread.Sleep(500);}
            }
            if(data!=null && data.Length==e.size && data.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})){
                using(var sha=SHA1.Create()){
                    var header=System.Text.Encoding.ASCII.GetBytes("blob "+data.Length+"\0");
                    if(BitConverter.ToString(sha.ComputeHash(header.Concat(data).ToArray())).Replace("-","").ToLowerInvariant()!=e.sha)
                        data=null;
                }
            }else data=null;
            lock(batch){
                if(data!=null)batch.Add(new Artwork{PathName=r.Target,Bytes=data});
                else failed++;
                progress(String.Format("Обложки   {0} из {1}    Ошибок   {2}",batch.Count+failed,requests.Count,failed));
            }
        });
        if(failed>0 && batch.Count==0)throw new IOException("Не удалось загрузить и проверить PNG. Повторите попытку позже.");
        return batch;
    }
    internal static int SaveCovers(IEnumerable<Artwork> batch){
        int count=0;
        foreach(var art in batch){
            if(File.Exists(art.PathName))continue;
            Add(Path.GetDirectoryName(art.PathName),Path.GetFileName(art.PathName),art.Bytes);
            count++;
        }
        return count;
    }
    internal static int Covers(string card){
        return SaveCovers(Fetch(GameLibrary.Scan(card).Where(g=>g.SystemName=="Dreamcast"),s=>{}));
    }
}
}
