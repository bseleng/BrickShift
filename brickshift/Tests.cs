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
            card.Install(zip); Assert(card.Check());
            card.Install(zip); Assert(card.Check());
            File.Delete(core); card.Install(zip); Assert(File.Exists(core));
            Console.WriteLine("PASS install, repeat install, repair");
            card.Restore(); Assert(!card.Check() && !File.Exists(core) && File.ReadAllBytes(cfg).SequenceEqual(original));
            card.Restore(); Assert(!card.Check());
            Console.WriteLine("PASS rollback, repeated rollback, byte-exact configuration");
        } finally {Directory.Delete(root,true);}
    }
}
}
