// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Security.Cryptography;

namespace BrickShift {
internal static class Transfer {
    internal const string States=@".userdata\shared\.tortos";
    internal const string Target=@".userdata\shared\.zyperos";
    internal const string Index="BrickShift.sha256";
    internal static readonly string[] Groups={"Bios","Saves",States,"Roms","Music","Audiobooks"};
    static void CheckPath(string path) {
        for(var p=new DirectoryInfo(path); p!=null; p=p.Parent)
            if((Directory.Exists(p.FullName)||File.Exists(p.FullName)) &&
                    (File.GetAttributes(p.FullName)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Ссылка в пути: "+p.FullName);
    }
    static string Hash(string path) {
        using(var s=File.OpenRead(path)) using(var h=SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");
    }
    static IEnumerable<string> Walk(string dir) {
        CheckPath(dir);
        foreach(string f in Directory.EnumerateFiles(dir)) {CheckPath(f); yield return f;}
        foreach(string sub in Directory.EnumerateDirectories(dir))
            foreach(string f in Walk(sub)) yield return f;
    }
    static bool State(string f) {
        return f.EndsWith(".state",StringComparison.OrdinalIgnoreCase) || f.EndsWith(".bmp",StringComparison.OrdinalIgnoreCase);
    }
    static bool Candidate(string file,string relative) {
        string state=Path.ChangeExtension(file,".state");
        if(!File.Exists(state)) return false;
        CheckPath(state);
        string system=relative.Substring(States.Length+1).Split('\\')[0];
        string name=system=="Game Boy Advance"?"mGBA":system=="Genesis"?"Genesis Plus GX":system=="SNES"?"Snes9x 2010":"";
        using(var f=new BinaryReader(File.OpenRead(state))) {
            byte[] b=f.ReadBytes(120);
            if(name=="" || b.Length<120 || Encoding.ASCII.GetString(b,0,8)!="DIATOMST" ||
                Encoding.ASCII.GetString(b,16,64).TrimEnd('\0')!=name) return false;
            uint ver=BitConverter.ToUInt32(b,8);
            long n=ver==1?BitConverter.ToUInt32(b,12):BitConverter.ToUInt32(b,116);
            return (ver==1 || (ver==2 && BitConverter.ToUInt32(b,112)<=1)) && n>0 &&
                   n+(ver==1?112:120)<=f.BaseStream.Length;
        }
    }
    static void Copy(string from,string to,string digest) {
        CheckPath(to);
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        string part=to+"."+Guid.NewGuid().ToString("N")+".part";
        try {
            File.Copy(from,part,false);
            if(Hash(part)!=digest) throw new IOException("Ошибка SHA-256: "+to);
            File.Move(part,to);
        } finally {if(File.Exists(part)) File.Delete(part);}
    }
    internal static string Run(string card,string backup,bool restore,IEnumerable<string> chosen,Action<string> progress) {
        card=Path.GetFullPath(card); backup=Path.GetFullPath(backup);
        CheckPath(card); CheckPath(backup);
        if(String.Equals(Path.GetPathRoot(card),Path.GetPathRoot(backup),StringComparison.OrdinalIgnoreCase)
                && Path.GetPathRoot(card)==card)
            throw new IOException("Выберите резервную копию на другом диске.");
        if(!restore && !Directory.Exists(Path.Combine(card,"TortOS"))) throw new IOException("Нужна карта TortOS.");
        if(!restore && Directory.Exists(backup)) throw new IOException("Выберите новую папку.");
        string index=Path.Combine(backup,Index);
        var hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        if(restore) {
            CheckPath(index);
            foreach(string line in File.ReadLines(index)) hashes.Add(line.Substring(66),line.Substring(0,64));
        }
        var groups=Groups.Where(g=>chosen.Contains(g)).ToArray();
        var files=new List<string>();
        string source=restore?backup:card;
        foreach(string group in groups) {
            string path=Path.Combine(source,group);
            if(!Directory.Exists(path))continue;
            foreach(string file in Walk(path)) {
                if(group==States && !State(file)) continue;
                files.Add(file.Substring(source.TrimEnd('\\').Length+1));
            }
        }
        if(files.Count==0) throw new IOException("Нет выбранных файлов.");
        if(restore && hashes.Keys.Count(k=>groups.Any(g=>k.StartsWith(g+"\\")))!=files.Count)
            throw new IOException("Состав копии изменён.");
        int copied=0, skipped=0, conflicts=0;
        if(!restore) {
            long bytes=files.Sum(rel=>new FileInfo(Path.Combine(source,rel)).Length);
            if(new DriveInfo(Path.GetPathRoot(backup)).AvailableFreeSpace<bytes)
                throw new IOException("Недостаточно места на ПК. Нужно минимум "+((bytes+1048575)/1048576)+" МБ.");
        }
        var items=new List<Tuple<string,string,string>>();
        foreach(string rel in files) {
            string from=Path.Combine(source,rel);
            progress.ShowText("Проверка "+(items.Count+skipped+1)+" / "+files.Count+"   "+Path.GetFileName(from));
            string hash=Hash(from);
            if(restore && (!hashes.ContainsKey(rel) || hashes[rel]!=hash)) throw new IOException("Повреждена копия: "+rel);
            if(!restore) hashes.Add(rel,hash);
            string dest=rel;
            if(restore && rel.StartsWith(States+"\\")) {
                if(!Candidate(from,rel)) {skipped++;continue;}
                dest=Target+rel.Substring(States.Length);
            }
            items.Add(Tuple.Create(from,Path.Combine(restore?card:backup,dest),hash));
        }
        foreach(var item in items) {
            progress.ShowText("Перенос "+(copied+conflicts+1)+" / "+items.Count+"   "+Path.GetFileName(item.Item1));
            if(restore && File.Exists(item.Item2)){conflicts++; continue;}
            Copy(item.Item1,item.Item2,item.Item3); copied++;
        }
        if(!restore) {
            File.WriteAllLines(index+".tmp",hashes.Select(h=>h.Value+"  "+h.Key),new UTF8Encoding(false));
            File.Move(index+".tmp",index);
        }
        return "Скопировано: "+copied+". Уже были: "+conflicts+". Пропущено состояний и превью: "+skipped+".";
    }
    static void ShowText(this Action<string> action,string s) {if(action!=null) action(s);}
}
}
