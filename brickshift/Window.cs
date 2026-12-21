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
[assembly: AssemblyVersion("0.1.0.0")]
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
        ClientSize=new Size(620,520); FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        BackColor=ink; ForeColor=Color.White; Font=new Font("Segoe UI",10);
        TextAt("BRICKSHIFT     /     TG3040                                     0.1.0   BETA",22,10,mint);
        TextAt("Dreamcast на TrimUI Brick",62,21,Color.White);
        TextAt("Карта с ZyperOS 1.1.2",122,12,Color.White);
        drives.DropDownStyle=ComboBoxStyle.DropDownList; Box(drives,28,173,300,32);
        ButtonAt("Обновить",340,166,116,Scan);
        ButtonAt("Выбрать…",466,166,126,Browse);
        ButtonAt("Установить Flycastrophe",28,228,286,()=>Run(1),true);
        ButtonAt("Проверить",324,228,128,()=>Run(0));
        ButtonAt("Откатить",462,228,130,()=>Run(2));
        Box(bar,28,294,564,6); status.ForeColor=Color.FromArgb(204,219,235);
        Box(status,28,315,564,92);
        TextAt("Пустая карта?",414,11,mint);
        ButtonAt("Скачать официальный установщик ZyperOS 1.1.2",28,451,564,()=>Run(3));
        FormClosing += (s,e)=>{ if(busy) e.Cancel=true; };
        Scan();
    }
    void Scan() {
        drives.Items.Clear();
        foreach(var d in DriveInfo.GetDrives())
            if ((d.DriveType==DriveType.Removable || d.DriveType==DriveType.Fixed) &&
                Directory.Exists(Path.Combine(d.Name,"ZyperOS"))) drives.Items.Add(d.Name);
        if(drives.Items.Count==1) drives.SelectedIndex=0;
        status.Text="Выберите корень карты. Игры и сохранения не меняются. Для ядра потребуется загрузка 144 МБ. Проверка на консоли ещё не проведена.";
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
    internal static async Task<string> Fetch(bool installer,string dir,Action<long> progress) {
        string url=installer?Card.BaseUrl:Card.PlorpUrl;
        string hash=installer?Card.BaseHash:Card.PlorpHash;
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
            var card=new Card(root);
            status.Text="Проверяю файлы карты…";
            bool installed=await Task.Run(()=>card.Check());
            if(mode==0) {
                status.Text=installed?"Конфигурация BrickShift обнаружена. Повторная установка восстановит недостающие файлы.":"Подходит. Обнаружена стандартная конфигурация ZyperOS 1.1.2 для Brick.";
                return;
            }
            string prompt=mode==1?"Добавить Flycastrophe и сохранить исходные настройки?":"Вернуть исходные настройки и убрать ядро Flycastrophe? Сначала выберите flycast2021 на консоли.";
            if(MessageBox.Show(this,prompt+"\n\n"+root,"BrickShift",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
                status.Text="Отменено. Карта не изменена."; return;
            }
            if(mode==1) {
                string zip=await Download(false);
                status.Text="Устанавливаю ядро. Не извлекайте карту.";
                await Task.Run(()=>card.Install(zip));
                status.Text="Готово. Безопасно извлеките карту. В меню Dreamcast выберите Core → flycastrophe. Запустите игру с начала кнопкой Y.";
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
