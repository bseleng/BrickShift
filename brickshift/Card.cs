// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace BrickShift {
internal sealed class Card {
    internal const string PlorpUrl = "https://github.com/thwonp/plorpOS/releases/download/plorpos-v2.0.2/plorpOS-v2.0.2-brick.zip";
    internal const string BaseUrl = "https://github.com/tarikbc/ZyperOS/releases/download/v1.1.2/ZyperOS-Installer-1.1.2-Windows.exe";
    internal const string BaseHash = "4054d7a02678bb5acc41a3a151701b2e501a21decbc0ff595fc516135a38e9f5";
    internal const string PlorpHash = "90474598163a666ff2c54b160b2b9c77d2701bd0735e1e199b757d9b6656ccc6";
    const string Stock = "443a9efd497c23728dfe2da73d6be8046d8459e629ea0b0bee29ab08d0442ced";
    const string Mod = "d89e371df395a3072e76338541f7498bf38eb149628b55635a62e67d6a80fba1";
    const string Legacy = "ee38835c3d50fa73037b3a1da69064bdfefaa7b1b15892b30a4948f5e7c68aee";
    internal const string Core = "544927b3eb9ce65f8a2b1aeb61c817754f1cc5cbd3004374c1ce620079ec7388";
    internal const string Licence = "8177f97513213526df2cf6184d8ff986c675afb514d4e68a404010521b880643";
    const string Config = "systems.cfg", Backup = "systems.cfg.brickshift-original";
    const string So = "cores/flycastrophe_libretro.so", Txt = "LICENSE-flycastrophe.txt";
    internal Channel Feed = new Channel();
    internal string InstalledHash, ConfigHash;
    internal bool Current {get{return ConfigHash==Mod && InstalledHash==Feed.Hash && Has(Txt,Licence);}}
    static string Digest(string file) {
        using(var s=File.OpenRead(file)) using(var h=SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant();
    }
    readonly string dir;
    internal Card(string root) { dir = Path.Combine(Path.GetFullPath(root), "ZyperOS"); }
    static void Require(bool good, string why) {
        if (!good) throw new InvalidDataException(why);
    }
    static void Plain(string p) {
        if (Directory.Exists(p) || File.Exists(p))
            Require((File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0, "Ссылки не поддерживаются: " + p);
    }
    string P(string rel) {
        string p = Path.Combine(dir, rel);
        Plain(dir); Plain(Path.GetDirectoryName(p)); Plain(p);
        return p;
    }
    internal static void Verify(Stream s, string expected) {
        using (var h = SHA256.Create()) {
            string sha = BitConverter.ToString(h.ComputeHash(s)).Replace("-", "");
            Require(String.Equals(sha, expected, StringComparison.OrdinalIgnoreCase), "Не совпала контрольная сумма SHA-256.");
        }
    }
    internal static void VerifyFile(string p, string hash) {
        try { using (var f = File.OpenRead(p)) Verify(f, hash); }
        catch (InvalidDataException ex) { throw new InvalidDataException(Path.GetFileName(p) + " — " + ex.Message); }
    }
    bool Has(string rel, string hash) {
        if (!File.Exists(P(rel))) return false;
        VerifyFile(P(rel), hash);
        return true;
    }
    internal bool Check() {
        Require(Directory.Exists(dir), "Выберите корень карты с папкой ZyperOS.");
        Require(Has("VERSION","77123b8e4bdbd54505bf6e8021527ac60281602a06fe307564532c4dba39dbca"),
                "Нет VERSION. Нужна ZyperOS 1.1.2.");
        Require(Has("device.sh","9c864401515c89ed1665a302eb0d33cb84e343006a7c25d04b0b13cf16771d65") &&
                Has("portmaster/device.txt","c0a53741461c285b9fdbf6c6df6a763958cc84b62eaf588aecd6f71c76d41cf9") &&
                Has("cores/flycast2021_libretro.so","c5f4d364137785a70fbbd319534c8f31367494a9c1c1cd561e2e3a5793f1b6d7"),
                "Не найдены файлы официальной сборки Brick 1.1.2.");
        bool bak = Has(Backup, Stock);
        InstalledHash=File.Exists(P(So))?Digest(P(So)):null;
        Require(InstalledHash==null || Feed.Versions.ContainsKey(InstalledHash),"Ядро не найдено в каталоге. Проверьте обновления или версию файла.");
        bool corePresent = InstalledHash!=null, licencePresent = Has(Txt, Licence);
        Require(bak || (!corePresent && !licencePresent), "Найдена другая установка Flycastrophe. Исходные файлы оставлены без изменений.");
        Require(File.Exists(P(Config)), "Нет systems.cfg. Восстановите файл из копии " + Backup);
        ConfigHash=Digest(P(Config));
        if(ConfigHash==Stock) return false;
        Require((ConfigHash==Legacy || ConfigHash==Mod) && bak,"Изменённая конфигурация или нет резервной копии. Запись отменена.");
        return true;
    }
    void Write(string rel, Stream input, string hash, string replaceHash = null) {
        if (replaceHash == null && Has(rel, hash)) return;
        string dst = P(rel);
        string tmp = dst + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var f = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                input.CopyTo(f); f.Flush(true);
            }
            VerifyFile(tmp,hash);
            if (replaceHash == null) File.Move(tmp,dst);
            else { VerifyFile(dst,replaceHash); File.Replace(tmp,dst,null); }
        } finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    void Extract(ZipArchive z, string name, string hash) {
        using (Stream stream = z.GetEntry("plorpOS/" + name).Open()) Write(name,stream,hash);
    }
    internal void Install(string archive) {
        using (var source = File.OpenRead(archive)) {
            Verify(source, Feed.ZipHash); source.Position = 0;
            bool installed = Check();
            using (var z = new ZipArchive(source, ZipArchiveMode.Read)) {
                using (var cfg = File.OpenRead(P(Config))) {
                    if (!installed) Write(Backup,cfg,Stock);
                }
                Extract(z,Txt,Licence);
                if(InstalledHash!=Feed.Hash) {
                    using(var stream=z.GetEntry("plorpOS/"+So).Open()) Write(So,stream,Feed.Hash,InstalledHash);
                }
            }
            if (ConfigHash!=Mod) {
                var text = Encoding.UTF8.GetString(File.ReadAllBytes(P(Backup)));
                byte[] data = Encoding.UTF8.GetBytes(text
                    .Replace("flycast2021,run:Emulators/Flycast/Flycast.sh|DC|","flycastrophe|DC|")
                    .Replace("takes|DC|run:Emulators/Flycast/Flycast.sh|chd,cdi,gdi,cue\n",""));
                using (var stream = new MemoryStream(data)) Write(Config,stream,Mod,ConfigHash);
            }
            Require(Check() && Current, "Ошибка проверки установки.");
        }
    }
    internal void Restore() {
        bool installed = Check();
        Require(Has(Backup,Stock), "Нет резервной копии BrickShift.");
        if (installed) using (var f = File.OpenRead(P(Backup))) Write(Config,f,Stock,ConfigHash);
        VerifyFile(P(Config),Stock);
        if (InstalledHash!=null && Has(So,InstalledHash)) File.Delete(P(So));
        if (Has(Txt,Licence)) File.Delete(P(Txt));
    }
}
}
