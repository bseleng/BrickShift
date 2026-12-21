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
use backhand::{FilesystemReader,FilesystemWriter,NodeHeader,InnerNode};
use sha2::{Sha256,Digest};
type Result<T> = std::result::Result<T,Box<dyn std::error::Error>>;
const SEED:&str="/usr/share/zyperos/card/ZyperOS";
const CFG:&str="/usr/share/zyperos/card/ZyperOS/systems.cfg";
const INIT:&str="/etc/init.d/zyperos";
const SO:&str="/usr/share/zyperos/card/ZyperOS/cores/flycastrophe_libretro.so";
const BASE:&str="1cf860079b4ec29b8876334c6747365839bdd8781c10a4f795683d8e6ae3b74c";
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
fn rebuild(input:&Path, mode:&str, core:&Path, output:&Path)->Result<()>{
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
    let from="flycast2021,run:Emulators/Flycast/Flycast.sh|DC|";
    expect(source.matches(from).count()==1,"Unexpected stock core list")?;
    let line=match mode{"both"=>"flycastrophe,flycast2021|DC|","speed"=>"flycastrophe|DC|",_=>"flycast2021|DC|"};
    let cfg=source.replace(from,line).replace("takes|DC|run:Emulators/Flycast/Flycast.sh|chd,cdi,gdi,cue\n","");
    // Restore the physical Dreamcast diamond in images made before this default.
    let cfg=cfg.replace("map|DC|a:b,b:a,x:y,y:x,l1:l2,l2:l1,r1:r2,r2:r1","map|DC|l1:l2,l2:l1,r1:r2,r2:r1");
    expect(cfg.lines().filter(|l|l.starts_with("map|DC|")).eq(["map|DC|l1:l2,l2:l1,r1:r2,r2:r1"]),"Unexpected Dreamcast controls")?;
    new.replace_file(CFG,Cursor::new(cfg.clone()))?;
    let header=NodeHeader::new(0o644,0,0,old.mod_time);
    let mut fingerprint=String::from("stock");
    if mode!="stock" {
        let bytes=fs::read(core)?;
        fingerprint=hash(&bytes[..])?;
        expect(bytes.starts_with(b"\x7fELF\x02\x01") && bytes.get(16..20)==Some(&[3,0,183,0]),"Not an ARM64 core")?;
        new.push_file(Cursor::new(bytes),SO,header)?;
        new.push_file(Cursor::new(fs::read(core.with_file_name("LICENSE-flycastrophe.txt"))?),format!("{SEED}/LICENSE-flycastrophe.txt"),header)?;
    }
    let id=format!("brickshift-{}-{mode}-{}-{}","0.3.0",&fingerprint[..12.min(fingerprint.len())],&hash(cfg.as_bytes())?[..12]);
    new.push_file(Cursor::new(format!("{id}\n")),format!("{SEED}/BRICKSHIFT"),header)?;
    let init=String::from_utf8(read(&old,INIT)?)?;
    expect(init.contains("newer_seed() {"),"Unknown init version")?;
    let init=init.replace("newer_seed() {",&format!("newer_seed() {{\n\tlocal bs_id=\n\tif [ -f \"$CARD/ZyperOS/BRICKSHIFT\" ]; then read -r bs_id < \"$CARD/ZyperOS/BRICKSHIFT\"; fi\n\t[ \"$bs_id\" = '{id}' ] || return 0"));
    new.replace_file(INIT,Cursor::new(init.clone()))?;
    // Keep TortOS states and settings intact; users can explicitly import compatible slots.
    let launch=format!("{SEED}/launch.sh");
    let mut script=String::from_utf8(read(&old,&launch)?)?;
    let first=script.find("# A card from before ZyperOS").ok_or("Missing migration hook")?;
    let end=script.find("# The Dreamcast's two cores").ok_or("Missing VMU hook")?;
    script.replace_range(first..end,"# BrickShift keeps the TortOS library separate.\n");
    new.replace_file(&launch,Cursor::new(script))?;
    let mut packed=Cursor::new(Vec::new());
    new.write(&mut packed)?;
    let data=packed.into_inner();
    println!("Packed {} / {} bytes",data.len(),len);
    expect(data.len() as u64<=len,"System partition too small")?;
    let check=FilesystemReader::from_reader(BufReader::new(Cursor::new(&data[..])))?;
    expect(read(&check,CFG)?==cfg.as_bytes() && read(&check,INIT)?==init.as_bytes(),"Seed read-back failed")?;
    if mode!="stock" {expect(hash(&read(&check,SO)?[..])?==fingerprint,"Core read-back failed")?;}
    expect(check.files().count()==old.files().count()+if mode=="stock"{1}else{3},"Tree size mismatch")?;
    for (a,b) in old.files().zip(check.files().filter(|n|!n.fullpath.ends_with("BRICKSHIFT") && !n.fullpath.ends_with("LICENSE-flycastrophe.txt") && !n.fullpath.ends_with("flycastrophe_libretro.so"))){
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
fn prepare(cache:&Path, mode:&str, output:&Path)->Result<()> {
    let source=cache.join("base.img.xz");
    let base=cache.join("base.img");
    if !base.is_file() || hash(File::open(&base)?)?!="a293a422daa708786b21f477d6bd715673110ae3936c67334637aea843475f60" {
        println!("Распаковка базового образа");
        expect(hash(File::open(&source)?)?==BASE,"Base image checksum")?;
        let tmp=cache.join(format!("base.img.{}.partial",std::process::id()));
        let mut f=OpenOptions::new().create_new(true).write(true).open(&tmp)?;
        io::copy(&mut image::open(&source)?,&mut f)?;
        f.sync_all()?;drop(f);
        expect(hash(File::open(&tmp)?)?=="a293a422daa708786b21f477d6bd715673110ae3936c67334637aea843475f60","Raw image checksum")?;
        fs::rename(tmp,&base)?;
    }
    println!("Сборка Linux и встроенных ядер");
    rebuild(&base,mode,&cache.join("flycastrophe_libretro.so"),output)?;
    let open=||image::open(output);
    let list=closed::of_image(&open,&mut |_,_|{},&||false)?;
    expect(list.len()==14,"Unexpected driver list")?;
    let paths:Vec<_>=list.iter().map(|f|cache.join("driver").join(&f.name)).collect();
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
    if mode==install::Action::Update && c.name.eq_ignore_ascii_case("TORTOS"){
        let mut reader=OpenOptions::new().read(true).share_mode(3).open(&c.id)?;
        let head=legacy::head(&mut reader)?;
        drop(reader);
        expect(legacy::compatible(&head),"This version requires a 256 MiB TortOS 2.x system partition. Nothing was written.")?;
        let games=Path::new(c.volume.as_deref().ok_or("Games volume missing")?);
        expect(games.join("TortOS").is_dir(),"TortOS data folder missing")?;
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
        Some("prepare") if a.len()==5=>prepare(Path::new(&a[2]),&a[3],Path::new(&a[4]))?,
        Some("flash") if a.len()==6 || (a.len()==7 && a[6]=="gui")=>flash(&a)?,
        Some("legacy-test") if a.len()==5=>legacy::bench(Path::new(&a[2]),Path::new(&a[3]),Path::new(&a[4]))?,
        Some("bench") if a.len()==4=>bench(Path::new(&a[2]),Path::new(&a[3]))?,
        Some("build") if a.len()==6=>rebuild(Path::new(&a[2]),&a[3],Path::new(&a[4]),Path::new(&a[5]))?,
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
