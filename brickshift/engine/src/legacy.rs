// SPDX-License-Identifier: GPL-3.0-only
// TortOS 2.x TG3040. The games partition starts where newer images still have
// their first root. Keep both GPTs, the state partition and the entire games
// volume. The first-boot seed is another ordinary directory on the exFAT.
use super::*;
const M:usize=1024*1024;
const CARD:&str="/usr/share/zyperos/card";
const DATA:&str="/etc/init.d/datapart";
pub fn recognized(games:&Path)->bool {
    if games.join("TortOS/VERSION").is_file(){return true;}
    // zyperos.init renames TortOS to ZyperOS on the first successful migration.
    let z=games.join("ZyperOS");
    ["VERSION","systems.cfg","launch.sh"].iter().all(|n|z.join(n).is_file()) &&
        fs::read_to_string(z.join("BRICKSHIFT")).is_ok_and(|s|s.starts_with("brickshift-"))
}
pub fn compatible(head:&[u8])->bool{
    let Some(t)=writer::gpt_partitions(head) else{return false};
    if t.len()!=4 || head[584..592]!=2_u64.to_le_bytes() || head[596..600]!=128_u32.to_le_bytes(){return false;}
    for (i,(start,size,name)) in [(4,64,"boot"),(68,256,"plastron-root"),(324,16,"plastron-state"),(340,0,"tortos")].into_iter().enumerate(){
        let Some(p)=t[i] else{return false};
        if p.start!=start*2048 || (size!=0 && p.sectors!=size*2048) || p.sectors==0{return false;}
        let offset=1024+i*128+56;
        let actual:Vec<_>=head[offset..offset+72].chunks_exact(2)
            .map(|pair|u16::from_le_bytes([pair[0],pair[1]])).take_while(|v|*v!=0).collect();
        if String::from_utf16_lossy(&actual)!=name{return false;}
    }
    true
}
pub fn head(dev:&mut (impl Read+Seek))->Result<Vec<u8>>{
    dev.seek(SeekFrom::Start(0))?;
    let mut b=vec![0;writer::HEAD];dev.read_exact(&mut b)?;Ok(b)
}
pub fn build(path:&Path, original:&[u8], games:&Path)->Result<Vec<u8>>{
    expect(compatible(original),"Unsupported TortOS layout")?;
    let mut f=File::open(path)?;
    let mut out=vec![0u8;68*M]; f.read_exact(&mut out)?;
    expect(writer::gpt_partitions(&out).and_then(|v|v.get(1).copied().flatten())
        ==Some(writer::Partition{kind:0,start:68*2048,sectors:512*2048}),"Wrong image layout")?;
    // The writer checks the exact target layout before touching sector 256.
    // Nothing from these first 34 sectors is written.
    out[..writer::HEAD].copy_from_slice(original);
    let fs=FilesystemReader::from_reader(BufReader::new(Cursor::new({
        let mut b=vec![0;512*M];f.read_exact(&mut b)?;b
    })))?;
    let mut new=FilesystemWriter::from_fs_reader(&fs)?;
    let stamp=hash(&read(&fs,&format!("{SEED}/BRICKSHIFT"))?[..])?;
    let folder=format!(".brickshift-{}",&stamp[..16]);
    let seed=games.join(&folder);
    let existing=seed.try_exists()?;
    let stage=if existing{seed.clone()}else{games.join(format!("{folder}.tmp-{}",std::process::id()))};
    if !existing{fs::create_dir(&stage)?;}
    expect(!stage.symlink_metadata()?.is_symlink(),"Refusing a linked seed")?;
    let mut count=0;
    for node in fs.files(){
        let Ok(rel)=node.fullpath.strip_prefix(CARD) else{continue};
        if rel.as_os_str().is_empty(){continue;}
        expect(rel.components().all(|c|matches!(c,std::path::Component::Normal(_))) &&
               !rel.to_string_lossy().contains(':'),"Invalid seed path")?;
        let dst=stage.join(rel);
        if dst.try_exists()?{expect(!dst.symlink_metadata()?.is_symlink(),"Refusing a linked file")?;}
        match &node.inner{
            InnerNode::File(file)=>{
                let mut reader=fs.file(file).reader_checked()?;
                if !existing{
                    let mut target=OpenOptions::new().create_new(true).write(true).open(&dst)?;
                    io::copy(&mut reader,&mut target)?;
                    target.flush()?;
                }
                expect(hash(fs.file(file).reader_checked()?)?==hash(File::open(&dst)?)?,"Seed file mismatch")?;
                if file.file_len()>100_000 && node.fullpath!=Path::new(SO) {
                    new.replace_file(&node.fullpath,Cursor::new(Vec::<u8>::new()))?;
                }
                count+=1;
                if count%250==0 {println!("Проверено файлов системы: {count}");}
            },
            InnerNode::Dir(_)=>{if !existing{fs::create_dir_all(&dst)?;}else{expect(dst.is_dir(),"Missing directory")?;}},
            _=>return Err("Unsupported seed entry".into()),
        }
    }
    expect(count>100,"Missing seed")?;
    if !existing{fs::rename(stage,&seed)?;}
    let init=String::from_utf8(read(&fs,INIT)?)?;
    let data=String::from_utf8(read(&fs,DATA)?)?;
    let start=data.find("\tgames=$(part zyperos)").ok_or("Missing games lookup")?;
    let end=data[start..].find("\tif [ -n \"$games\" ]; then").ok_or("Missing mount")?+start;
    let data=format!("{}\tgames=$(part tortos)\n{}",&data[..start],&data[end..]);
    let init=init.replace("SEED=/usr/share/zyperos/card",&format!("SEED=$CARD/{folder}"));
    expect(init.contains(&format!("SEED=$CARD/{folder}")) && !data.contains("games=$(games_create)"),"Unsafe boot layout")?;
    new.replace_file(INIT,Cursor::new(init.clone()))?;
    new.replace_file(DATA,Cursor::new(data.clone()))?;
    let mut dst=Cursor::new(Vec::new());
    new.write(&mut dst)?;
    let bytes=dst.into_inner();
    expect(bytes.len()<=256*M,"Compact system too large")?;
    let verify=FilesystemReader::from_reader(BufReader::new(Cursor::new(&bytes[..])))?;
    expect(read(&verify,INIT)?==init.as_bytes() && read(&verify,DATA)?==data.as_bytes(),"Boot scripts mismatch")?;
    println!("Компактная система: {} МиБ, {count} файлов проверено",bytes.len()/M);
    out.extend_from_slice(&bytes);
    out.resize(324*M,0);
    Ok(out)
}
pub fn apply(target:&mut dyn writer::Card,bytes:&[u8])->Result<()> {
    expect(bytes.len()==324*M && compatible(bytes),"Invalid compact layout")?;
    let open=||->io::Result<Box<dyn Read+Send>>{Ok(Box::new(Cursor::new(bytes.to_vec())))};
    let mut actual=vec![0u8;writer::HEAD];
    target.seek(SeekFrom::Start(0))?;
    target.read_exact(&mut actual)?;
    expect(actual==bytes[..writer::HEAD],"Target partition table changed")?;
    writer::update(target,&open,bytes.len() as u64,128*1024,2,&mut progress,&||false)?;
    Ok(())
}
pub fn bench(source:&Path,old:&Path,dir:&Path)->Result<()> {
    fs::create_dir(dir)?;
    let mut disk=OpenOptions::new().read(true).write(true).create_new(true).open(dir.join("disk.bin"))?;
    io::copy(&mut File::open(old)?,&mut disk)?;
    let first=head(&mut disk)?;
    let compact=build(source,&first,dir)?;
    apply(&mut disk,&compact)?;
    expect(head(&mut disk)?==first,"GPT changed")?;
    let mut orig=File::open(old)?;
    orig.seek(SeekFrom::Start(324*M as u64))?;
    disk.seek(SeekFrom::Start(324*M as u64))?;
    expect(hash(orig)?==hash(disk)?,"State partition changed")?;
    println!("PASS compact update, unchanged GPT and state partition");Ok(())
}
