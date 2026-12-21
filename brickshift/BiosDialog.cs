// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BrickShift {
internal class BiosDialog : Form {
    readonly TextBox source=new TextBox();
    readonly CheckedListBox list=new CheckedListBox();
    readonly Label message=new Label();
    readonly CheckBox covers=new CheckBox();
    readonly Button choose=new Button(), scan=new Button(), add=new Button();
    readonly string card;
    readonly Func<Task<bool>> same;
    bool busy;
    void Place(Control c,int x,int y,int w,int h){
        c.SetBounds(x,y,w,h);Controls.Add(c);
    }
    internal BiosDialog(string target,Func<Task<bool>> validate){
        card=target;same=validate;
        Text="BrickShift   /   BIOS и обложки";
        Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterParent;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(650,584);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        BackColor=Color.FromArgb(25,34,48);ForeColor=Color.White;
        Place(new Label {Text="Папка с BIOS на ПК    /    "+(card==null?"просмотр без карты":"карта "+card)},22,18,600,26);
        Place(source,22,51,364,28);
        foreach(var d in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed)){
            string p=Path.Combine(d.Name,"BIOS");
            if(Directory.Exists(p)){source.Text=p;break;}
        }
        choose.Text="Выбрать…";scan.Text="Найти BIOS";add.Text=card==null?"Закрыть":"Добавить на карту";
        foreach(var b in new[]{choose,scan,add}){b.FlatStyle=FlatStyle.Flat;b.BackColor=Color.FromArgb(48,64,84);}
        Place(choose,395,47,105,34);Place(scan,509,47,118,34);
        list.CheckOnClick=true;list.IntegralHeight=false;list.HorizontalScrollbar=true;
        Place(list,22,95,605,326);
        covers.Text="Загрузить недостающие обложки Dreamcast с GitHub Libretro";
        covers.Enabled=card!=null;Place(covers,22,430,605,32);
        Place(message,22,467,606,58);
        add.BackColor=Color.FromArgb(105,235,184);add.ForeColor=BackColor;
        Place(add,22,528,605,40);
        source.TextChanged+=delegate{list.Items.Clear();message.Text="Выберите корневую папку с распакованными файлами BIOS.";};
        choose.Click+=delegate{
            using(var f=new FolderBrowserDialog{ShowNewFolderButton=false,SelectedPath=source.Text}){
                if(f.ShowDialog(this)==DialogResult.OK){source.Text=f.SelectedPath;Run(false);}
            }
        };
        Shown+=delegate{if(Directory.Exists(source.Text))Run(false);else message.Text="Укажите папку с распакованными BIOS.";};
        scan.Click+=delegate{Run(false);};
        add.Click+=delegate{if(card==null)Close();else Run(true);};
        FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
    }
    async void Run(bool save){
        if(busy)return;
        busy=true;
        foreach(Control c in new Control[]{choose,scan,add,source,list,covers})c.Enabled=false;
        try{
            string folder=source.Text.Trim().Trim('"');
            if(card!=null && !await same())throw new IOException("Карта изменилась. Выберите её заново.");
            if(save){
                var files=list.CheckedItems.Cast<Bios.Item>().Where(i=>i.CanAdd).ToList();
                bool art=covers.Checked;
                if(files.Count==0 && !art){message.Text="Нет выбранных файлов для добавления.";return;}
                if(MessageBox.Show(this,"Карта "+card+"   ·   BIOS для добавления — "+files.Count+
                    (art?"\nСкачать обложки Dreamcast из Libretro?":"")+"\nСуществующие файлы останутся на месте.",
                    "BrickShift",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
                if(!await same())throw new IOException("Карта изменилась.");
                message.Text="Проверка и копирование…";
                int n=await Task.Run(()=>Bios.Copy(card,files));
                message.Text="Добавлено BIOS — "+n+".";
                foreach(int i in list.CheckedIndices.Cast<int>().ToArray())list.SetItemChecked(i,false);
                if(art){
                    message.Text+=" Загрузка обложек…";
                    int count=await Task.Run(()=>Bios.Covers(card));
                    message.Text="Добавлено BIOS — "+n+", обложек Dreamcast — "+count+".";
                }
                MessageBox.Show(this,message.Text,"BrickShift");
                return;
            }
            list.Items.Clear();
            if(!Directory.Exists(folder))throw new IOException("Папка не найдена.");
            message.Text="Ищу BIOS во вложенных папках, сверяю контрольные суммы…";
            var found=await Task.Run(()=>Bios.Scan(folder,card));
            foreach(var item in found)list.Items.Add(item,item.CanAdd);
            message.Text="Распознано файлов — "+found.Count(i=>i.Source!=null)+". Для добавления — "+found.Count(i=>i.CanAdd)+
                ".\nСуществующие файлы и сохранения не заменяются.";
        } catch(Exception e){MessageBox.Show(this,message.Text+"\n"+e.Message,"BrickShift",MessageBoxButtons.OK,MessageBoxIcon.Warning);message.Text=e.Message;}
        finally{
            foreach(Control c in new Control[]{choose,scan,add,source,list})c.Enabled=true;
            covers.Enabled=card!=null;busy=false;
        }
    }
}
}
