// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

namespace BrickShift {
internal sealed class GameLibrary : Form {
    internal sealed class Game {
        internal string SystemName, FileName, Cover;
        internal bool HasArt;
    }
    static bool Folder(string path) {
        return Directory.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
    }
    static bool Regular(string path) {
        return File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
    }
    internal static List<Game> Scan(string root) {
        string roms=Path.Combine(root,"Roms"), os=Path.Combine(root,"ZyperOS");
        string cfg=Path.Combine(os,"systems.cfg");
        if(!Folder(roms)||!Folder(os)||!Regular(cfg))
            throw new IOException("Не найдены папки игр и настройки системы. Сначала запустите BrickShift на консоли.");
        var result=new List<Game>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string row in File.ReadLines(cfg)) {
            string[] s=row.Split('|');
            if(s.Length<8 || s[0]!="sys" || String.IsNullOrWhiteSpace(s[1]) ||
               s[1].StartsWith(".") || s[1].IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
            string folder=Path.Combine(roms,s[1]);
            if(!Folder(folder))continue;
            var ext=new HashSet<string>(s[7].Split(','),StringComparer.OrdinalIgnoreCase);
            var todo=new Stack<string>();
            todo.Push(folder);
            while(todo.Count>0) {
                string dir=todo.Pop(), media=Path.Combine(dir,".media");
                bool hasMedia=Folder(media);
                foreach(string sub in Directory.EnumerateDirectories(dir))
                    if(!Path.GetFileName(sub).StartsWith(".") && Folder(sub))todo.Push(sub);
                foreach(string file in Directory.EnumerateFiles(dir)) {
                    if(Path.GetFileName(file).StartsWith(".") ||
                       !ext.Contains(Path.GetExtension(file).TrimStart('.')) || !Regular(file) || !seen.Add(file))continue;
                    string art=Path.Combine(media,Path.GetFileNameWithoutExtension(file)+".png");
                    result.Add(new Game {SystemName=s[1],FileName=file,Cover=art,HasArt=hasMedia && Regular(art)});
                }
            }
        }
        return result.OrderBy(g=>g.SystemName).ThenBy(g=>g.FileName).ToList();
    }
    readonly PictureBox image=new PictureBox {SizeMode=PictureBoxSizeMode.Zoom};
    readonly Label caption=new Label {AutoEllipsis=true,UseMnemonic=false};
    void Preview(Game game) {
        var old=image.Image; image.Image=null;
        if(old!=null)old.Dispose();
        caption.Text=game==null?"":Path.GetFileName(game.FileName);
        if(game==null)return;
        if(!game.HasArt){caption.Text+="\nНет обложки";return;}
        try {
            using(var f=File.OpenRead(game.Cover)) {
                if(f.Length>12*1024*1024)throw new IOException();
                using(var picture=Image.FromStream(f,false,true)) {
                    if((long)picture.Width*picture.Height>16000000)throw new IOException();
                    image.Image=new Bitmap(picture);
                }
            }
        } catch(Exception) {caption.Text+="\nНе удалось прочитать обложку";}
    }
    internal GameLibrary(List<Game> games,Func<Task<bool>> same) {
        Text="BrickShift   /   Игры и обложки";
        StartPosition=FormStartPosition.CenterParent;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Font=new Font("Segoe UI",10); BackColor=Color.FromArgb(25,34,48); ForeColor=Color.White;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;ClientSize=new Size(880,534);
        var systems=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
        systems.Items.Add("Все системы");
        foreach(var name in games.Select(g=>g.SystemName).Distinct()) systems.Items.Add(name);
        systems.SelectedIndex=0;
        var query=new TextBox();
        var missing=new CheckBox {Text="Без обложки"};
        var count=new Label {ForeColor=Color.FromArgb(105,235,184)};
        var list=new ListView {View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
        list.Columns.Add("Система",134);list.Columns.Add("Файл игры",336);list.Columns.Add("PNG",62);
        var open=new Button {Text="Открыть папку игры",FlatStyle=FlatStyle.Flat,Enabled=false};
        var search=new Label {Text="Поиск"};
        Controls.AddRange(new Control[]{systems,query,missing,count,list,image,caption,open,search});
        systems.SetBounds(18,18,208,32);search.SetBounds(242,20,60,26);query.SetBounds(300,18,276,30);
        missing.SetBounds(598,17,210,28);list.SetBounds(18,62,558,413);
        image.SetBounds(598,62,264,277);caption.SetBounds(598,350,264,79);
        open.SetBounds(598,435,264,40);count.SetBounds(18,491,840,29);
        Func<Game> selected=()=>list.SelectedItems.Count==0?null:(Game)list.SelectedItems[0].Tag;
        list.SelectedIndexChanged+=delegate{var g=selected();open.Enabled=g!=null;Preview(g);};
        open.Click+=delegate{
            var g=selected(); if(g==null)return;
            try {
                string dir=Path.GetDirectoryName(g.FileName);
                if(!Folder(dir))throw new IOException("Проверьте подключение карты.");
                System.Diagnostics.Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+dir+"\"");
            } catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
        };
        EventHandler filter=delegate{
            Preview(null);open.Enabled=false;
            list.BeginUpdate();list.Items.Clear();
            int absent=0;
            foreach(var g in games) {
                string file=Path.GetFileName(g.FileName);
                if((systems.SelectedIndex>0 && g.SystemName!=systems.Text) ||
                   (missing.Checked && g.HasArt) || file.IndexOf(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
                if(!g.HasArt)absent++;
                list.Items.Add(new ListViewItem(new[]{g.SystemName,file,g.HasArt?"Да":"Нет"}){Tag=g});
            }
            list.EndUpdate();
            count.Text=String.Format("Показано файлов   {0} из {1}      Без обложки   {2}",list.Items.Count,games.Count,absent);
            if(list.Items.Count>0)list.Items[0].Selected=true;
        };
        systems.SelectedIndexChanged+=filter;missing.CheckedChanged+=filter;query.TextChanged+=filter;
        var download=new Button {Text="Скачать обложки",FlatStyle=FlatStyle.Flat,ForeColor=Color.FromArgb(105,235,184)};
        Controls.Add(download);download.SetBounds(598,484,264,38);
        count.Width=555;
        bool busy=false;
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy)e.Cancel=true;};
        download.Click+=async delegate{
            if(busy)return;
            var targets=list.Items.Cast<ListViewItem>().Select(item=>(Game)item.Tag)
                .Where(g=>!g.HasArt && Bios.Repository(g.SystemName)!=null).ToList();
            if(targets.Count==0){
                MessageBox.Show(this,"Нет недостающих обложек для поддерживаемых систем в этом списке.",Text);
                return;
            }
            if(MessageBox.Show(this,"Искать обложки в Libretro для файлов из списка ("+targets.Count+
                ")? GitHub увидит имена запрошенных обложек. Допускаются другие регионы той же игры. Имеющиеся PNG сохранятся. За один раз загружается до 64 МБ.",Text,MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            busy=true;download.Enabled=query.Enabled=systems.Enabled=missing.Enabled=list.Enabled=open.Enabled=false;
            try {
                IProgress<string> progress=new Progress<string>(v=>{if(busy)count.Text=v;});
                var batch=await Task.Run(()=>Bios.Fetch(targets,progress.Report));
                if(!await same())throw new IOException("Карта изменилась. Откройте библиотеку заново.");
                int added=await Task.Run(()=>Bios.SaveCovers(batch));
                MessageBox.Show(this,"Добавлено обложек — "+added+". Остальные можно проверить через фильтр «Без обложки».",Text);
            } catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally {
                busy=false;
                foreach(var g in targets)g.HasArt=File.Exists(g.Cover);
                download.Enabled=query.Enabled=systems.Enabled=missing.Enabled=list.Enabled=true;
                filter(this,EventArgs.Empty);
            }
        };
        Shown+=filter;FormClosed+=delegate{Preview(null);};
    }
}
}
