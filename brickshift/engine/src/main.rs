#![allow(dead_code)]
#[path="../../../installer/src-tauri/src/cards.rs"] mod cards;
#[path="../../../installer/src-tauri/src/device.rs"] mod device;
#[path="../../../installer/src-tauri/src/image.rs"] mod image;
#[path="../../../installer/src-tauri/src/closed.rs"] mod closed;
#[path="../../../installer/src-tauri/src/writer.rs"] mod writer;
#[path="../../../installer/src-tauri/src/drive.rs"] mod drive;
#[path="../../../installer/src-tauri/src/panels.rs"] mod panels;
#[path="../../../installer/src-tauri/src/home.rs"] mod home;
#[path="../../../installer/src-tauri/src/r36s.rs"] mod r36s;
#[path="../../../installer/src-tauri/src/carried.rs"] mod carried;
#[path="../../../installer/src-tauri/src/pico8.rs"] mod pico8;
#[path="../../../installer/src-tauri/src/cardfile.rs"] mod cardfile;
#[path="../../../installer/src-tauri/src/squashfs.rs"] mod squashfs;
#[path="../../../installer/src-tauri/src/install.rs"] mod install;
#[path="../../../installer/src-tauri/src/portmaster.rs"] mod portmaster;
#[path="../../../installer/src-tauri/src/release.rs"] mod release;
mod legacy;
use std::{io::{self,BufReader,Read,Write,Seek,SeekFrom,Cursor},fs::{self,File,OpenOptions},path::Path};
use backhand::{FilesystemReader,FilesystemWriter,InnerNode};
use sha2::{Sha256,Digest};
type Result<T> = std::result::Result<T,Box<dyn std::error::Error>>;
const SEED:&str="/usr/share/zyperos/card/ZyperOS";
const CFG:&str="/usr/share/zyperos/card/ZyperOS/systems.cfg";
const INIT:&str="/etc/init.d/zyperos";
const SO:&str="/usr/share/zyperos/card/ZyperOS/cores/flycastrophe_libretro.so";
fn hash(mut input:impl Read)->Result<String>{
    let mut sha=Sha256::new();
    let mut buf=vec![0;1024*1024];loop {let n=input.read(&mut buf)?; if n==0{break} sha.update(&buf[..n]);}
    Ok(sha.finalize().iter().map(|b|format!("{b:02x}")).collect())
}
fn read(fs:&FilesystemReader,name:&str)->Result<Vec<u8>>{
    let n=fs.files().find(|f| f.fullpath==Path::new(name)).ok_or_else(||format!("Missing {name}"))?;
    if let InnerNode::File(file)=&n.inner {
        let mut b=vec![];
        fs.file(file).reader_checked()?.read_to_end(&mut b)?;
        return Ok(b);
    }
    Err(format!("Not a file: {name}").into())
}
fn expect(ok:bool,why:&str)->Result<()> { if ok{Ok(())}else{Err(why.into())} }
fn rebuild(input:&Path, mode:&str, output:&Path)->Result<()>{
    expect(matches!(mode,"speed"|"both"|"stock"),"Unknown mode")?;
    let (at,len)=closed::span(&mut File::open(input)?,1,"root")?;
    let mut file=File::open(input)?;
    file.seek(SeekFrom::Start(at))?;
    let old=FilesystemReader::from_reader(BufReader::new(Cursor::new({
        let mut buf=Vec::new(); file.take(len).read_to_end(&mut buf)?; buf
    })))?;
    println!("Read {} entries",old.files().count());
    let mut new=FilesystemWriter::from_fs_reader(&old)?;
    let source=String::from_utf8(read(&old,CFG)?)?;
    let from="flycastrophe,flycast2021|DC|";
    expect(source.matches(from).count()==1,"Неизвестный список ядер Dreamcast")?;
    let marker=format!("{SEED}/BRICKSHIFT");
    expect(read(&old,&marker)?.starts_with(b"brickshift-source-"),"Нужна сборка BrickShift из исходников")?;
    let init=read(&old,INIT)?;
    expect(String::from_utf8_lossy(&init).contains("$SEED/ZyperOS/BRICKSHIFT"),"Неизвестный сценарий обновления")?;
    let fingerprint=hash(&read(&old,SO)?[..])?;
    expect(fingerprint=="544927b3eb9ce65f8a2b1aeb61c817754f1cc5cbd3004374c1ce620079ec7388","Контрольная сумма Flycastrophe не совпала")?;
    let line=match mode{"both"=>from,"speed"=>"flycastrophe|DC|",_=>"flycast2021|DC|"};
    let cfg=source.replace(from,line);
    // Restore the physical Dreamcast diamond in images made before this default.
    let cfg=cfg.replace("map|DC|a:b,b:a,x:y,y:x,l1:l2,l2:l1,r1:r2,r2:r1","map|DC|l1:l2,l2:l1,r1:r2,r2:r1");
    expect(cfg.lines().filter(|l|l.starts_with("map|DC|")).eq(["map|DC|l1:l2,l2:l1,r1:r2,r2:r1"]),"Unexpected Dreamcast controls")?;
    new.replace_file(CFG,Cursor::new(cfg.clone()))?;
    let id=format!("brickshift-source-{}-{mode}\n",hash(File::open(input)?)?);
    new.replace_file(&marker,Cursor::new(id.clone()))?;
    let mut packed=Cursor::new(Vec::new());
    new.write(&mut packed)?;
    let data=packed.into_inner();
    println!("Packed {} / {} bytes",data.len(),len);
    expect(data.len() as u64<=len,"System partition too small")?;
    let check=FilesystemReader::from_reader(BufReader::new(Cursor::new(&data[..])))?;
    expect(read(&check,CFG)?==cfg.as_bytes() && read(&check,INIT)?==init && read(&check,&marker)?==id.as_bytes(),"Seed read-back failed")?;
    expect(hash(&read(&check,SO)?[..])?==fingerprint,"Core read-back failed")?;
    expect(check.files().count()==old.files().count(),"Tree size mismatch")?;
    for (a,b) in old.files().zip(check.files()){
        expect(a.fullpath==b.fullpath && a.header==b.header,"Metadata changed")?;
        if let InnerNode::Symlink(link)=&a.inner {
            expect(matches!(&b.inner,InnerNode::Symlink(v) if link.link.as_os_str()==v.link.as_os_str()),"Symlink changed")?;
        }
    }
    let mut dst=OpenOptions::new().create_new(true).write(true).open(output)?;
    let mut src=File::open(input)?;
    io::copy(&mut (&mut src).take(at),&mut dst)?;
    dst.write_all(&data)?;
    dst.seek(SeekFrom::Start(at+len))?;
    src.seek(SeekFrom::Start(at+len))?;
    io::copy(&mut src,&mut dst)?;
    dst.sync_all()?;
    Ok(())
}
// Driver files stay on the user's computer. Read the actual root's list again
// before adding them to the boot FAT, as the original installer does.
fn prepare(drivers_dir:&Path,cache:&Path, mode:&str, output:&Path)->Result<()> {
    let source=cache.join("source.img.xz");
    let base=cache.join("source.img");
    println!("Распаковка встроенной системы BrickShift");
    let mut f=OpenOptions::new().create_new(true).write(true).open(&base)?;
    io::copy(&mut image::open(&source)?,&mut f)?;
    f.sync_all()?;drop(f);
    expect(image::device_of(&base)?.map(|d|d.id())==Some("brick"),"Образ для другой модели")?;
    println!("Проверка ядра и настройка Dreamcast");
    rebuild(&base,mode,output)?;
    let open=||image::open(output);
    let list=closed::of_image(&open,&mut |_,_|{},&||false)?;
    expect(list.len()==14,"Unexpected driver list")?;
    let paths:Vec<_>=list.iter().map(|f|drivers_dir.join("driver").join(&f.name)).collect();
    let drivers=closed::load_checked(&list,&paths)?;
    let (at,boot)=closed::boot_of(&open)?;
    let data=closed::into_boot(boot,&[(closed::FOLDER,&drivers)])?;
    let mut img=OpenOptions::new().write(true).open(output)?;
    img.seek(SeekFrom::Start(at))?;img.write_all(&data)?;img.sync_all()?;drop(img);
    let (_,actual)=closed::boot_of(&open)?;
    expect(actual==data,"Boot FAT read back failed")?;
    expect(image::device_of(output)?.map(|d|d.id())==Some("brick"),"Not a Brick image")?;
    println!("SHA {}",hash(File::open(output)?)?);
    Ok(())
}
fn progress(p:writer::Progress){
    match p {
        writer::Progress::Writing{done,total}=>println!("Запись {}%",done*100/total.max(1)),
        writer::Progress::Checking{done,total}=>println!("Проверка {}%",done*100/total.max(1)),
        _=>{}
    }
}
impl writer::Card for File {fn sync(&mut self)->io::Result<()> {self.sync_all()}}
fn bench(path:&Path, disk:&Path)->Result<()> {
    let open=||image::open(path);
    let mut file=OpenOptions::new().read(true).write(true).create_new(true).open(disk)?;
    let len=fs::metadata(path)?.len();
    let capacity=len+(16<<20);
    file.set_len(capacity)?;
    writer::fresh(&mut file,&open,len,capacity,&mut |_|{},&||false)?;
    file.seek(SeekFrom::Start(len))?;
    file.write_all(b"unchanged")?;
    writer::update(&mut file,&open,len,128*1024,2,&mut |_|{},&||false)?;
    let mut probe=[0;9];file.seek(SeekFrom::Start(len))?;file.read_exact(&mut probe)?;
    expect(&probe==b"unchanged","Update exceeded system area")?;
    println!("PASS fresh + update + read-back");
    Ok(())
}
fn identity(c:&cards::Card)->String {
    hash(&serde_json::to_vec(c).unwrap()[..]).unwrap()
}
fn flash(a:&[String])->Result<()> {
    let source=Path::new(&a[2]);
    use std::os::windows::fs::OpenOptionsExt;
    let locked=OpenOptions::new().read(true).share_mode(1).open(source)?;
    expect(hash(&locked)?==a[3] && image::device_of(source)?.map(|d|d.id())==Some("brick"),"Image changed")?;
    let c=cards::list().into_iter().find(|c|identity(c)==a[4]).ok_or("Card changed")?;
    let mode=install::Action::parse(&a[5]).ok_or("Unknown mode")?;
    expect(!c.locked && !c.flash_drive && c.size_bytes>=4_000_000_000,"Not a writable card")?;
    let known=c.device.map(|d|d.id())==Some("brick") && c.handheld.is_none()
        && matches!(c.os.as_deref(),Some("TortOS")|Some("ZyperOS"));
    if mode==install::Action::Update {expect(known,"Unknown update target")?;}
    else {expect(c.os.is_none() && c.device.is_none(),"Use non-destructive update on recognized cards")?;}
    let update_head=if mode==install::Action::Update {
        let mut reader=OpenOptions::new().read(true).share_mode(3).open(&c.id)?;
        let head=legacy::head(&mut reader)?;
        if legacy::compatible(&head){Some(head)}else{
            let root=writer::gpt_partitions(&head).and_then(|v|v.get(1).copied().flatten());
            expect(root==Some(writer::Partition{kind:0,start:68*2048,sectors:512*2048}),
                   "Неизвестная разметка системы. Карта не изменена.")?;
            None
        }
    }else{None};
    if let Some(head)=update_head{
        let games=Path::new(c.volume.as_deref().ok_or("Games volume missing")?);
        expect(legacy::recognized(games),"Не найдена установка TortOS или BrickShift на старой разметке")?;
        cards::writable(&c.id,c.size_bytes)?;
        let bytes=legacy::build(source,&head,games)?;
        expect(cards::list().iter().any(|d|identity(d)==a[4]),"Target changed")?;
        let mut dev=device::open(&c.id)?;
        let done=legacy::apply(&mut dev,&bytes);
        device::close(dev,&c.id);
        done?;
    }else{
    install::run(&c.id,mode,source,c.size_bytes,&closed::Fetched::default(),None,None,None,&[],&mut progress,&std::sync::atomic::AtomicBool::new(false))?;
    }
    drop(locked);
    if let Err(e)=device::eject(&c.id){println!("Запись проверена. Извлеките карту вручную: {e}");}
    Ok(())
}
fn run()->Result<()>{
    let a:Vec<String>=std::env::args().collect();
    match a.get(1).map(String::as_str) {
        Some("list")=>{let mut all=vec![];for c in cards::list(){let mut v=serde_json::to_value(&c)?;v["token"]=identity(&c).into();all.push(v);}println!("{}",serde_json::to_string(&all)?);},
        Some("prepare") if a.len()==6=>prepare(Path::new(&a[5]),Path::new(&a[2]),&a[3],Path::new(&a[4]))?,
        Some("flash") if a.len()==6 || (a.len()==7 && a[6]=="gui")=>flash(&a)?,
        Some("legacy-test") if a.len()==5=>legacy::bench(Path::new(&a[2]),Path::new(&a[3]),Path::new(&a[4]))?,
        Some("bench") if a.len()==4=>bench(Path::new(&a[2]),Path::new(&a[3]))?,
        Some("build") if a.len()==5=>rebuild(Path::new(&a[2]),&a[3],Path::new(&a[4]))?,
        _=>return Err("Invalid operation".into())
    }
    Ok(())
}
fn main(){
    if let Err(e)=run(){
        eprintln!("{e}");
        if std::env::args().nth(6).as_deref()==Some("gui"){
            use windows::{core::{w,HSTRING},Win32::UI::WindowsAndMessaging::{MessageBoxW,MB_ICONERROR}};
            unsafe {let _=MessageBoxW(None,&HSTRING::from(e.to_string()),w!("BrickShift"),MB_ICONERROR);}
        }
        std::process::exit(1)
    }
}
