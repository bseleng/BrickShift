// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Net;
using System.Threading.Tasks;
using System.Reflection;
[assembly: AssemblyTitle("BrickShift")]
[assembly: AssemblyVersion("0.2.0.0")]
namespace BrickShift {
internal class Window : Form {
    readonly ComboBox drives = new ComboBox();
    readonly Label status = new Label();
    readonly ProgressBar bar = new ProgressBar();
    readonly Color ink = Color.FromArgb(25,34,48), mint = Color.FromArgb(105,235,184);
    bool busy;
    [STAThread] static void Main() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Application.Run(new Window());
    }
    void Box(Control c,int x,int y,int w,int h) {
        c.SetBounds(x,y,w,h); Controls.Add(c);
    }
    void TextAt(string t,int y,int size,Color color) {
        Box(new Label {Text=t, ForeColor=color, Font=new Font("Segoe UI",size,FontStyle.Bold)},28,y,564,42);
    }
    void ButtonAt(string title,int x,int y,int w,Action action,bool primary=false) {
        var b = new Button {Text=title,FlatStyle=FlatStyle.Flat, BackColor=primary?mint:Color.FromArgb(48,64,84),
            ForeColor=primary?ink:Color.White,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;
        b.Click += delegate { if(!busy) action(); };
        Box(b,x,y,w,42);
    }
    internal Window() {
        Text="BrickShift   /   TrimUI Brick"; StartPosition=FormStartPosition.CenterScreen;
        AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(620,642); FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        BackColor=ink; ForeColor=Color.White; Font=new Font("Segoe UI",10);
        TextAt("BRICKSHIFT     /     TG3040                                     0.2.0   BETA",22,10,mint);
        TextAt("Dreamcast на TrimUI Brick",62,21,Color.White);
        TextAt("Карта памяти   /   TortOS или ZyperOS 1.1.2",122,12,Color.White);
        drives.DropDownStyle=ComboBoxStyle.DropDownList; Box(drives,28,173,300,32);
        ButtonAt("Найти карты",340,166,116,Scan);
        ButtonAt("Выбрать…",466,166,126,Browse);
        ButtonAt("Установить / обновить ядро",28,228,286,()=>Run(1),true);
        ButtonAt("Проверить",324,228,128,()=>Run(0));
        ButtonAt("Откатить",462,228,130,()=>Run(2));
        Box(bar,28,294,564,6); status.ForeColor=Color.FromArgb(204,219,235);
        Box(status,28,315,564,92);
        TextAt("Перенос с TortOS",405,11,mint);
        ButtonAt("1   Копия на ПК",28,444,170,()=>Run(4));
        ButtonAt("3   Вернуть данные",414,444,178,()=>Run(5));
        TextAt("Шаг 2 открывает загрузку установщика ZyperOS.",510,11,mint);
        TextAt("Запись базовой системы стирает выбранную карту.",548,11,Color.White);
        ButtonAt("2   Новая карта",209,444,194,()=>Run(3));
        FormClosing += (s,e)=>{ if(busy) e.Cancel=true; };
        drives.SelectedIndexChanged+=delegate{Hint();};
        Scan();
    }
    void Scan() {
        drives.Items.Clear();
        foreach(var d in DriveInfo.GetDrives())
            if ((d.DriveType==DriveType.Removable || d.DriveType==DriveType.Fixed) &&
                (Directory.Exists(Path.Combine(d.Name,"ZyperOS")) || IsTort(d.Name))) drives.Items.Add(d.Name);
        if(drives.Items.Count==1) drives.SelectedIndex=0;
        Hint();
    }
    static bool IsTort(string root) { return Directory.Exists(Path.Combine(root,"TortOS")) && !Directory.Exists(Path.Combine(root,"ZyperOS")); }
    void Hint() {
        string root=drives.SelectedItem as string;
        status.Text=root==null?"Укажите корень карты. Для переноса используйте кнопки ниже.":IsTort(root)?
            "Найдена TortOS на "+root+"   Начните с «1   Копия на ПК». Для установки ZyperOS используйте запасную карту. Исходная карта останется без изменений.":
            "Карта "+root+"   Flycastrophe будет единственным ядром Dreamcast. Обновления проверяются только на ПК.";
    }
    async Task Migrate(string root,bool restore) {
        if(restore) {
            var c=new Card(root); c.Feed=Cached();
            await Task.Run(()=>c.Check());
        } else if(!IsTort(root)) throw new IOException("Выберите исходную карту TortOS.");
        using(var dlg=new Form {Text=restore?"Возврат данных":"Резервная копия",StartPosition=FormStartPosition.CenterParent,
                  FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(500,390),Font=Font,MaximizeBox=false,MinimizeBox=false}) {
            var list=new CheckedListBox {Left=20,Top=15,Width=460,Height=170,CheckOnClick=true};
            string[] labels={"BIOS","Внутриигровые сохранения","Save states и превью","Игры и обложки","Музыка","Аудиокниги"};
            for(int i=0;i<labels.Length;i++) list.Items.Add(labels[i],i!=2 || !restore);
            dlg.Controls.Add(list);
            dlg.Controls.Add(new Label {Left=20,Top=195,Width=460,Height=112,Text=restore?
                "Цель: "+root+"   Существующие файлы останутся на месте. Состояния GBA, Genesis и SNES могут не загрузиться в другой сборке ядра. Включайте их только для проверки. Выберите папку с BrickShift.sha256.":
                "Источник: "+root+"   Выберите папку на ПК. Будет создана отдельная копия с проверкой SHA-256. Ядра, настройки и пароли не переносятся. Это копия игровых данных, не образ всей карты."});
            dlg.Controls.Add(new Button {Left=20,Top=316,Width=460,Height=45,Text="Выбрать папку на ПК…",DialogResult=DialogResult.OK});
            if(dlg.ShowDialog(this)!=DialogResult.OK) return;
            var groups=new System.Collections.Generic.List<string>();
            foreach(int i in list.CheckedIndices) groups.Add(Transfer.Groups[i]);
            using(var folder=new FolderBrowserDialog {Description=restore?"Папка с BrickShift.sha256":"Папка для новой копии на ПК",ShowNewFolderButton=!restore}) {
                if(folder.ShowDialog(this)!=DialogResult.OK)return;
                string backup=folder.SelectedPath;
                if(!restore && new DriveInfo(Path.GetPathRoot(backup)).DriveType!=DriveType.Fixed)
                    throw new IOException("Для копии используйте локальный диск ПК.");
                if(String.Equals(Path.GetPathRoot(root),Path.GetPathRoot(backup),StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Выберите папку на ПК, не на карте.");
                if(!restore) backup=Path.Combine(backup,"BrickShift-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                if(MessageBox.Show(this,(restore?backup+" → "+root:root+" → "+backup)+"\nПродолжить?",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                var progress=new Progress<string>(v=>status.Text=v);
                string report=await Task.Run(()=>Transfer.Run(root,backup,restore,groups,((IProgress<string>)progress).Report));
                status.Text=report;
                MessageBox.Show(this,report+"\n"+backup+"\n"+(restore?"Далее нажмите «Установить / обновить ядро».":"Не стирайте исходную карту. Теперь можно подготовить вторую карту."),Text);
            }
        }
    }
    static string Cache { get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BrickShift","0.1.0");} }
    static Channel Cached() {
        string path=Path.Combine(Cache,"cores.txt");
        return File.Exists(path)?Channel.Parse(File.ReadAllText(path)):new Channel();
    }
    async Task<Channel> Latest() {
        using(var web=new WebClient()) {
            web.Headers[HttpRequestHeader.UserAgent]="BrickShift/0.2";
            string data=await web.DownloadStringTaskAsync(new Uri(Channel.Url));
            Channel c=Channel.Parse(data);
            if(!c.Versions.ContainsKey(Cached().Hash)) throw new InvalidDataException("Каталог устарел.");
            Directory.CreateDirectory(Cache);
            string file=Path.Combine(Cache,"cores.txt");
            string tmp=file+Guid.NewGuid().ToString("N");
            File.WriteAllText(tmp,data);
            if(File.Exists(file)) File.Replace(tmp,file,null); else File.Move(tmp,file);
            return c;
        }
    }
    void Browse() {
        using(var d=new FolderBrowserDialog {Description="Выберите раздел карты, где находятся Roms и ZyperOS",ShowNewFolderButton=false}) {
            if(d.ShowDialog()!=DialogResult.OK) return;
            drives.SelectedIndex=drives.Items.Add(d.SelectedPath);
        }
    }
    Task<string> Download(bool installer) {
        return Fetch(installer,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BrickShift","0.1.0"),
            n=>status.Text="Загрузка с GitHub   ·   "+n/1000000+" МБ");
    }
    internal static async Task<string> Fetch(bool installer,string dir,Action<long> progress,Channel feed=null) {
        if(feed==null) feed=new Channel();
        string url=installer?Card.BaseUrl:feed.Package;
        string hash=installer?Card.BaseHash:feed.ZipHash;
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,Path.GetFileName(url));
        if(!File.Exists(file)) {
            string temp=file+"."+Guid.NewGuid().ToString("N");
            try {
                using(var web=new WebClient()) {
                    web.Headers[HttpRequestHeader.UserAgent]="BrickShift/0.1";
                    web.DownloadProgressChanged+=(s,e)=>progress(e.BytesReceived);
                    await web.DownloadFileTaskAsync(new Uri(url),temp);
                }
                await Task.Run(()=>Card.VerifyFile(temp,hash));
                File.Move(temp,file);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        await Task.Run(()=>Card.VerifyFile(file,hash));
        return file;
    }
    async void Run(int mode) {
        if(busy)return;
        busy=true; bar.Style=ProgressBarStyle.Marquee; drives.Enabled=false;
        try {
            if(mode==3) {
                status.Text="Получаю установщик…";
                string file=await Download(true);
                status.Text="Файл проверен. Запустите выделенный EXE для новой карты. Запись базовой системы стирает карту. После первого запуска Brick вернитесь сюда.";
                Process.Start("explorer.exe","/select,\""+file+"\"");
                return;
            }
            if(drives.SelectedItem==null) throw new Exception("Сначала выберите карту.");
            string root=drives.SelectedItem.ToString();
            if(mode==4 || mode==5) { await Migrate(root,mode==5); return; }
            if(IsTort(root)) { Hint();return; }
            var card=new Card(root);
            card.Feed=Cached();
            if(mode==1) {
                status.Text="Проверяю каталог Flycastrophe…";
                try {card.Feed=await Latest();}
                catch(WebException) {
                    if(MessageBox.Show(this,"Каталог недоступен. Использовать сохранённую версию "+card.Feed.Version+"?",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
                }
            }
            status.Text="Проверяю файлы карты…";
            bool installed=await Task.Run(()=>card.Check());
            if(mode==0) {
                status.Text=!installed?"Подходит. ZyperOS 1.1.2 для Brick.":card.Current?"Dreamcast → Flycastrophe "+card.Feed.Version+". Для проверки обновлений нажмите кнопку установки.":"Нажмите «Установить / обновить ядро» для перехода на новую конфигурацию.";
                return;
            }
            if(mode==1 && card.Current){status.Text="Уже установлена актуальная версия Flycastrophe "+card.Feed.Version+". Карта не изменена.";return;}
            string prompt=mode==1?"Сделать Flycastrophe "+card.Feed.Version+" единственным ядром Dreamcast? Исходная конфигурация сохранится.":"Вернуть исходную конфигурацию и убрать Flycastrophe?";
            if(MessageBox.Show(this,prompt+"\n\n"+root,"BrickShift",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
                status.Text="Отменено. Карта не изменена."; return;
            }
            if(mode==1) {
                string zip=await Fetch(false,Cache,n=>status.Text="Загрузка с GitHub   ·   "+n/1000000+" МБ",card.Feed);
                status.Text="Устанавливаю ядро. Не извлекайте карту.";
                await Task.Run(()=>card.Install(zip));
                status.Text="Готово. Безопасно извлеките карту. Dreamcast уже использует Flycastrophe. Запустите игру с начала кнопкой Y.";
            } else {
                await Task.Run(()=>card.Restore());
                status.Text="Исходная конфигурация восстановлена. Копия systems.cfg.brickshift-original оставлена на карте.";
            }
        } catch(Exception ex) {
            status.Text="Операция остановлена. "+ex.Message;
            MessageBox.Show(this,ex.Message,"BrickShift",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        } finally {busy=false;bar.Style=ProgressBarStyle.Blocks;drives.Enabled=true;}
    }
}
}
