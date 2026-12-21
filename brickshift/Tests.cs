// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
namespace BrickShift {
internal class Tests {
    static void Reject(Action a) {
        try {a();} catch(InvalidDataException) { return; }
        throw new Exception("Invalid input accepted");
    }
    static void Assert(bool b) { if (!b) throw new Exception("Failed check"); }
    static void Main(string[] args) {
        // Test in a newly-created disposable directory, never on a card.
        string root=Path.Combine(Path.GetTempPath(), "brickshift-"+Guid.NewGuid().ToString("N"));
        string d=Path.Combine(root,"ZyperOS");
        Directory.CreateDirectory(d);
        try {
            Card.VerifyFile(args[0],"3e7894628d3a08245e540c63d7c51d5f094302671145e996b928307005d4192c");
            string zip=args[1];
            using(var src=File.OpenRead(args[0])) {
                foreach(string row in File.ReadLines(args[2])) {
                    string[] f=row.Split(' ');
                    if(f.Length!=7 || f[0]!="file" || !new[]{"device.sh","VERSION","portmaster/device.txt","cores/flycast2021_libretro.so","systems.cfg"}.Contains(f[6])) continue;
                    src.Position=long.Parse(f[3]);
                    byte[] data=new byte[int.Parse(f[4])];
                    using(var br=new BinaryReader(src,System.Text.Encoding.UTF8,true)) data=br.ReadBytes(data.Length);
                    string dest=Path.Combine(d,f[6]);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using(var output=File.Create(dest)) {
                        if(f[5]=="g") using(var gz=new GZipStream(new MemoryStream(data),CompressionMode.Decompress)) gz.CopyTo(output);
                        else output.Write(data,0,data.Length);
                    }
                }
            }
            var card=new Card(root);
            string cfg=Path.Combine(d,"systems.cfg"), core=Path.Combine(d,"cores/flycastrophe_libretro.so");
            byte[] original=File.ReadAllBytes(cfg);
            Assert(!card.Check());
            Reject(()=>card.Install(cfg));
            File.AppendAllText(cfg,"# custom");
            Reject(()=>card.Check());
            File.WriteAllBytes(cfg,original);
            File.WriteAllText(core,"foreign");
            Reject(()=>card.Check());
            File.Delete(core);
            Assert(!File.Exists(cfg+".brickshift-original"));
            Console.WriteLine("PASS official card, bad ZIP, custom configuration, foreign core");
            string catalog=File.ReadAllText("brickshift/cores.txt");
            Reject(()=>Channel.Parse(catalog+"\nbad"));
            card.Feed=Channel.Parse(catalog);
            card.Install(zip); Assert(card.Check() && card.Current);
            string config=File.ReadAllText(cfg);
            Assert(config.Contains("sys|Dreamcast|Dreamcast|flycastrophe|DC|") && !config.Contains("takes|DC|run:"));
            Assert(config.Contains("sys|NAOMI|NAOMI|flycast2021|") && config.Contains("sys|Atomiswave|Atomiswave|flycast2021|"));
            File.WriteAllBytes(cfg,System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.UTF8.GetString(original)
                .Replace("flycast2021,run:","flycast2021,flycastrophe,run:")));
            Assert(card.Check() && !card.Current);
            card.Install(zip); Assert(card.Check() && card.Current);
            Console.WriteLine("PASS 0.1 migration, DC default, unchanged arcade cores");
            string oldHash="039058c6f2c0cb492c533b0a4d14ef77cc0f78abccced5287d84a1a2011cfb81";
            File.WriteAllBytes(core,new byte[]{1,2,3});
            card.Feed.Versions[oldHash]="test";
            Assert(card.Check() && !card.Current);
            card.Install(zip); Assert(card.Check() && card.Current);
            Console.WriteLine("PASS replace simulated old core with verified release binary");
            card.Install(zip); Assert(card.Check());
            File.Delete(core); card.Install(zip); Assert(File.Exists(core));
            Console.WriteLine("PASS install, repeat install, repair");
            card.Restore(); Assert(!card.Check() && !File.Exists(core) && File.ReadAllBytes(cfg).SequenceEqual(original));
            card.Restore(); Assert(!card.Check());
            Console.WriteLine("PASS rollback, repeated rollback, byte-exact configuration");
            {
            string src=Path.Combine(root,"src"), backup=Path.Combine(root,"backup"), output=Path.Combine(root,"out");
            foreach(string g in new[]{"TortOS","Saves","Bios","Roms",Transfer.States+@"\SNES"})
                Directory.CreateDirectory(Path.Combine(src,g));
            File.WriteAllText(Path.Combine(src,@"Bios\bios.bin"),"bios");
            File.WriteAllText(Path.Combine(src,@"Saves\game.srm"),"save");
            File.WriteAllText(Path.Combine(src,@"Roms\game.zip"),"rom");
            File.WriteAllText(Path.Combine(src,@"TortOS\core.so"),"old");
            File.WriteAllText(Path.Combine(src,Transfer.States,"library.db"),"settings");
            string sub=@"SNES\game.zip.1.state";
            using(var w=new BinaryWriter(File.Create(Path.Combine(src,Transfer.States,sub)))) {
                w.Write(System.Text.Encoding.ASCII.GetBytes("DIATOMST"));w.Write(2);w.Write(8);
                w.Write(System.Text.Encoding.ASCII.GetBytes("Snes9x 2010".PadRight(96,'\0')));w.Write(0);w.Write(8);w.Write(0L);
            }
            File.WriteAllText(Path.Combine(src,Transfer.States,@"SNES\bad.state"),"bad");
            Transfer.Run(src,backup,false,Transfer.Groups,null);
            Assert(!Directory.Exists(Path.Combine(backup,"TortOS")) && !File.Exists(Path.Combine(backup,Transfer.States,"library.db")));
            Transfer.Run(output,backup,true,new[]{"Bios","Saves"},null);
            Assert(!Directory.Exists(Path.Combine(output,"Roms")) && !Directory.Exists(Path.Combine(output,Transfer.Target)));
            File.WriteAllText(Path.Combine(output,@"Saves\game.srm"),"new");
            Transfer.Run(output,backup,true,Transfer.Groups,null);
            Assert(File.ReadAllText(Path.Combine(output,@"Saves\game.srm"))=="new");
            Assert(File.Exists(Path.Combine(output,Transfer.Target,sub)) && !File.Exists(Path.Combine(output,Transfer.Target,@"SNES\bad.state")));
            File.AppendAllText(Path.Combine(backup,@"Bios\bios.bin"),"changed");
            try {Transfer.Run(output,backup,true,Transfer.Groups,null);Assert(false);} catch(IOException) {}
            Console.WriteLine("PASS backup, selective restore, states, conflicts, corruption detection, no old cores");
            }
        } finally {Directory.Delete(root,true);}
    }
}
}
