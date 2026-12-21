// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace BrickShift {
internal class Channel {
    internal const string Url="https://raw.githubusercontent.com/bseleng/BrickShift/main/brickshift/cores.txt";
    internal string Version="0.4.0", Package=Card.PlorpUrl, ZipHash=Card.PlorpHash, Hash=Card.Core;
    internal readonly Dictionary<string,string> Versions=new Dictionary<string,string>{{Card.Core,"0.4.0"}};
    internal static Channel Parse(string manifest) {
        var c=new Channel();
        Version previous=null;
        foreach(string raw in manifest.Split('\n')) {
            string s=raw.Trim();
            if(s=="" || s.StartsWith("#")) continue;
            if(!Regex.IsMatch(s,@"^\d{1,4}\.\d{1,4}\.\d{1,4}\|\d{1,4}\.\d{1,4}\.\d{1,4}\|[a-f0-9]{64}\|[a-f0-9]{64}$"))
                throw new InvalidDataException("Неверная запись каталога.");
            var f=s.Split('|');
            var v=new Version(f[0]);
            if(previous==null ? f[0]!="2.0.2" || f[1]!="0.4.0" || f[2]!=Card.PlorpHash || f[3]!=Card.Core :
                    v<=previous || c.Versions.ContainsKey(f[3]) || new Version(f[1])<new Version(c.Version))
                throw new InvalidDataException("Неверный порядок версий.");
            previous=v;
            c.Hash=f[3]; c.ZipHash=f[2]; c.Version=f[1]; c.Versions[c.Hash]=c.Version;
            c.Package=Card.PlorpUrl.Replace("2.0.2",f[0]);
        }
        if(previous==null) throw new InvalidDataException("Пустой каталог обновлений.");
        return c;
    }
}
}
