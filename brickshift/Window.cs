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
[assembly: AssemblyVersion("0.3.2.0")]
namespace BrickShift {
internal class Window : Form {
    readonly ComboBox drives = new ComboBox(), profile=new ComboBox();
    readonly Button install=new Button();
    Medium CardSlot {get{return drives.SelectedItem as Medium;}}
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
        Box(new Label {Text=t, ForeColor=color, Font=new Font("Segoe UI",size,FontStyle.Bold)},28,y,594,36);
    }
    void ButtonAt(string title,int x,int y,int w,Action action,bool primary=false) {
        var b = new Button {Text=title,FlatStyle=FlatStyle.Flat, BackColor=primary?mint:Color.FromArgb(48,64,84),
            ForeColor=primary?ink:Color.White,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;
        b.Click += delegate { if(!busy) action(); };
        Box(b,x,y,w,42);
    }
    internal Window() {
        Text="BrickShift 0.3.2   /   TrimUI Brick"; StartPosition=FormStartPosition.CenterScreen;
        AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(650,634); FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        BackColor=ink; ForeColor=Color.White; Font=new Font("Segoe UI",10);
        TextAt("BRICKSHIFT    /    TRIMUI BRICK   TG3040                          0.3.2   BETA",22,10,mint);
        TextAt("Установка системы",54,22,Color.White);
        TextAt("01    Карта microSD",115,11,mint);
        drives.DropDownStyle=ComboBoxStyle.DropDownList; Box(drives,28,155,435,36);
        ButtonAt("Найти карты",475,147,147,()=>Run(0));
        TextAt("02    Эмулятор Dreamcast",212,11,mint);
        profile.DropDownStyle=ComboBoxStyle.DropDownList;
        profile.Items.AddRange(new string[]{"Flycastrophe   ·   скорость","Flycastrophe + Flycast2021   ·   выбор на консоли","Flycast2021   ·   совместимость"});
        profile.SelectedIndex=0;
        Box(profile,28,249,594,36);
        Box(status,28,301,594,79);status.ForeColor=Color.FromArgb(210,222,235);
        Box(bar,28,384,594,6);
        install.BackColor=mint;install.ForeColor=ink;install.FlatStyle=FlatStyle.Flat;install.FlatAppearance.BorderSize=0;
        install.Font=new Font("Segoe UI",11,FontStyle.Bold);install.Click+=delegate {if(!busy)Run(1);};
        Box(install,28,406,379,48);
        ButtonAt("Только образ…",418,409,204,()=>Run(2));
        ButtonAt("Кнопки Dreamcast",28,475,284,()=>Run(7));
        ButtonAt("BIOS и обложки…",324,475,298,()=>Run(6),true);
        ButtonAt("Копия TortOS на ПК",28,527,284,()=>Run(4));
        ButtonAt("Вернуть данные из копии",324,527,298,()=>Run(5));
        TextAt("BIOS, игры и сохранения остаются на месте при обновлении.",587,9,Color.Silver);
        FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
        drives.SelectedIndexChanged+=delegate{Hint();};
        Shown+=delegate{Run(0);};
        Hint();
    }
    void Hint(){
        Medium m=CardSlot;
        install.Enabled=m!=null;
        install.Text=m==null?"Выберите карту":m.Update?"Обновить без форматирования":"Установить со стиранием";
        status.Text=m==null?"Подключите microSD через картридер или соберите образ на ПК.":m.Update?
            "Обновление "+m.os+" на "+m.volume+". Сохраните копию данных. Для TortOS оставьте 1,5 ГБ свободного места на карте.":
            "Чистая установка удалит все разделы и файлы выбранной карты. Проверьте устройство и размер.";
    }
    static bool IsTort(string root) { return Directory.Exists(Path.Combine(root,"TortOS")) && !Directory.Exists(Path.Combine(root,"ZyperOS")); }
    async Task Migrate(string root,bool restore) {
        if(restore) {
            if(!Directory.Exists(Path.Combine(root,"ZyperOS")))throw new IOException("Сначала запустите BrickShift на новой карте.");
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
                MessageBox.Show(this,report+"\n"+backup+"\n"+(restore?"Можно безопасно извлечь карту.":"Не стирайте исходную карту. Теперь можно установить систему."),Text);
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
            web.Headers[HttpRequestHeader.UserAgent]="BrickShift/0.3";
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
    internal static string DreamcastLayout(string root) {
        string dir=Path.Combine(root,"ZyperOS"),path=Path.Combine(dir,"systems.cfg");
        if(!File.Exists(Path.Combine(dir,"BRICKSHIFT")) || !File.Exists(path) ||
            (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0 || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Выберите установленную карту BrickShift.");
        var utf=new System.Text.UTF8Encoding(false,true);
        byte[] original=File.ReadAllBytes(path);
        string text=utf.GetString(original);
        const string oldMap="map|DC|a:b,b:a,x:y,y:x,l1:l2,l2:l1,r1:r2,r2:r1";
        const string newMap="map|DC|l1:l2,l2:l1,r1:r2,r2:r1";
        string[] lines=text.Split('\n');
        int at=-1;
        for(int i=0;i<lines.Length;i++)if(lines[i].StartsWith("map|DC|",StringComparison.Ordinal)){
            if(at!=-1)throw new IOException("Несколько раскладок DC. Изменения не внесены.");
            at=i;
        }
        if(at<0)throw new IOException("В файле нет раскладки Dreamcast.");
        if(lines[at].TrimEnd('\r')==newMap)return "Уже установлена раскладка Dreamcast.";
        if(lines[at].TrimEnd('\r')!=oldMap)throw new IOException("Обнаружена пользовательская раскладка. Она сохранена.");
        lines[at]=newMap+(lines[at].EndsWith("\r")?"\r":"");
        byte[] next=utf.GetBytes(string.Join("\n",lines));
        string suffix=Guid.NewGuid().ToString("N");
        string backup=path+".before-dc-"+suffix, temp=path+"."+suffix+".tmp";
        using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){f.Write(next,0,next.Length);f.Flush(true);}
        if(!Equal(next,File.ReadAllBytes(temp)) || !Equal(original,File.ReadAllBytes(path)))
            throw new IOException("Содержимое карты изменилось. Файл не заменён.");
        File.Move(path,backup);
        try { File.Move(temp,path); }
        catch {if(!File.Exists(path))File.Move(backup,path);throw;}
        if(!Equal(next,File.ReadAllBytes(path)))throw new IOException("Ошибка проверки. Копия сохранена в "+backup);
        return "Dreamcast   ·   A внизу, B справа, X слева, Y сверху.\nКопия сохранена в "+backup;
    }
    static bool Equal(byte[] a,byte[] b){return System.Linq.Enumerable.SequenceEqual(a,b);}
    bool Confirm(Medium m){
        string message=m.Update?"Обновить загрузчик и систему? Игры, BIOS и сохранения останутся на месте. Не извлекайте карту до конца проверки.":
            "Все разделы и данные на карте будут удалены. Убедитесь, что выбрана нужная microSD.";
        if(MessageBox.Show(this,m.ToString()+"\n"+m.id+"\n"+profile.Text+"\n\n"+message,"BrickShift",MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return false;
        if(m.Update)return true;
        using(var d=new Form {Text="Чистая установка",ClientSize=new Size(460,160),StartPosition=FormStartPosition.CenterParent,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog}){
            d.Controls.Add(new Label{Text=m.ToString()+"\nВведите СТЕРЕТЬ для подтверждения",Left=16,Top=12,Width=430,Height=54});
            var field=new TextBox{Left=16,Top=69,Width=428};d.Controls.Add(field);
            d.Controls.Add(new Button{Left=16,Top=110,Width=428,Height=36,Text="Подтвердить стирание",DialogResult=DialogResult.OK});
            return d.ShowDialog(this)==DialogResult.OK && field.Text=="СТЕРЕТЬ";
        }
    }
    async void Run(int mode){
        if(busy)return;
        busy=true;bar.Style=ProgressBarStyle.Marquee;drives.Enabled=profile.Enabled=install.Enabled=false;
        string temp=null;
        try {
            using(var fw=new Firmware(Cache,s=>status.Text=s)){
                if(mode==0){
                    drives.Items.Clear();status.Text="Поиск съёмных карт…";
                    foreach(var item in await fw.List())drives.Items.Add(item);
                    if(drives.Items.Count==1)drives.SelectedIndex=0;
                    Hint();return;
                }
                var m=CardSlot;
                if(mode==6){
                    if(m!=null && (String.IsNullOrEmpty(m.volume) || !m.Update))
                        throw new IOException("Укажите карту с установленной системой.");
                    using(var dialog=new BiosDialog(m==null?null:m.volume,async ()=>Array.Exists(await fw.List(),d=>d.token==m.token)))
                        dialog.ShowDialog(this);
                    return;
                }
                if(mode!=2 && m==null)throw new IOException("Выберите карту.");
                if(mode==7){
                    if(!m.Update || string.IsNullOrEmpty(m.volume))throw new IOException("Выберите карту BrickShift.");
                    if(MessageBox.Show(this,m.volume+"   Вернуть расположение кнопок Dreamcast?\nA внизу, B справа, X слева, Y сверху. L1 и R1 остаются триггерами. Остальные системы не изменятся.",
                       "BrickShift",MessageBoxButtons.OKCancel)!=DialogResult.OK){Hint();return;}
                    if(!Array.Exists(await fw.List(),d=>d.token==m.token))throw new IOException("Карта изменилась.");
                    status.Text=DreamcastLayout(m.volume);
                    MessageBox.Show(this,status.Text,"BrickShift");return;
                }
                if(mode==4 || mode==5){
                    if(String.IsNullOrEmpty(m.volume)) throw new IOException("Не найден раздел с играми.");
                    await Migrate(m.volume,mode==5);return;
                }
                string kind=new[]{"speed","both","stock"}[profile.SelectedIndex];
                string file=null;
                if(mode==2)using(var d=new SaveFileDialog {FileName="BrickShift-0.3.2-"+kind+".img",Filter="Образ microSD|*.img"}){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    if(File.Exists(d.FileName) || new DriveInfo(Path.GetPathRoot(d.FileName)).DriveType!=DriveType.Fixed)
                        throw new IOException("Выберите новое имя на локальном диске ПК.");
                    file=d.FileName;
                }
                if(mode==1 && !Confirm(m)){Hint();return;}
                var feed=Cached();
                if(kind!="stock"){
                    status.Text="Проверка обновлений Flycastrophe…";
                    try{feed=await Latest();}catch(WebException){
                        if(MessageBox.Show(this,"Каталог недоступен. Использовать версию "+feed.Version+"?",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes){Hint();return;}
                    }
                }
                temp=Path.Combine(file==null?Cache:Path.GetDirectoryName(file),Guid.NewGuid().ToString("N")+".img");
                string digest=await fw.Prepare(kind,feed,temp);
                if(file!=null) {
                    File.Move(temp,file);temp=null;
                    status.Text="Готово. Локальный образ с выбранным ядром и драйверами:\n"+file;
                    return;
                }
                status.Text="Подтвердите доступ Windows. Идёт запись с проверкой. Не извлекайте карту.";
                await fw.Flash(m,temp,digest);
                drives.Items.Clear();
                status.Text="Запись проверена. Безопасно извлеките карту и включите Brick. Дождитесь окончания первой настройки. Ядро Dreamcast уже встроено.";
            }
        } catch(Exception ex) {
            status.Text="Операция остановлена. "+ex.Message;
            MessageBox.Show(this,ex.Message,"BrickShift",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        } finally {
            busy=false;bar.Style=ProgressBarStyle.Blocks;drives.Enabled=profile.Enabled=true;
            install.Enabled=CardSlot!=null;
            if(temp!=null && File.Exists(temp))try{File.Delete(temp);}catch(IOException ex){status.Text+="\n"+ex.Message;}
        }
    }
}
}
