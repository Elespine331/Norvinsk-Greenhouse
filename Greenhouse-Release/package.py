"""Build-tool only. Ship the explicit release files, never an entire development tree."""
from pathlib import Path
import hashlib, json, os, re, shutil, struct, subprocess, sys, uuid, zipfile
from xml.etree import ElementTree
dev=Path(__file__).resolve().parent
root=dev.parent
spec=json.loads((dev/'forge.json').read_text(encoding='utf-8'))
ver=spec['version']
game=Path(os.environ.get('GREENHOUSE_SPT_ROOT') or root).resolve()
surfaces=dev/'Surfaces'
if not surfaces.is_dir():surfaces=root/'LabControl/Greenhouse/Surfaces'
gh=root/'LabControl/Greenhouse'
if not __debug__:raise RuntimeError('Run without -O to keep all verification gates.')
if len(sys.argv)<2 or sys.argv[1] not in ('runtime','release','build'):raise SystemExit('package.py build [path-to-dotnet] | runtime | release')
fresh=sys.argv[1]=='build'
rel=dev/'build'/uuid.uuid4().hex if fresh else gh/('Release'+ver.replace('.',''))
stage=rel/'Stage'
docs=stage/'NorvinskGreenhouse'
c=stage/'BepInEx/plugins/NorvinskGreenhouse'
s=stage/'SPT_Runtime/user/mods/Norvinsk-Harvest'
out=(rel if fresh else dev)/'dist'
base='NorvinskGreenhouse-'+ver+'-r3-SPT5.0-EFT48982'
assert (root/'Greenhouse/Greenhouse.csproj').is_file() and (root/'Greenhouse-Server/Harvest.csproj').is_file()
assert surfaces.is_dir() and (game/'SPT_Runtime/SPTarkov.Server.Core.dll').is_file()
def check_identity():
    # Check the published identity, source declarations and both project versions before staging.
    a=spec['guid']
    assert re.fullmatch(r'[a-z][a-z0-9]*(?:\.[a-z0-9]+){2,}',a)
    assert re.fullmatch(r'\d+\.\d+\.\d+',ver)
    assert re.fullmatch(r'[A-Za-z0-9]+-[A-Za-z0-9]+',spec['pluginName'])
    assert spec['pluginName'].split('-')[0]==re.sub('[^A-Za-z0-9]','',spec['profile'])
    assert all(re.fullmatch('[A-Za-z0-9]+',spec[k]) for k in ('serverName','serverAuthor'))
    assert spec['sptRange']=='~'+spec['testedSpt'] and spec['eftBuild']==48982
    for f in ['Greenhouse/Greenhouse.csproj','Greenhouse-Server/Harvest.csproj']:
        tree=ElementTree.parse(root/f)
        assert tree.findtext('PropertyGroup/Version')==ver,f
    server=(root/'Greenhouse-Server/Mod.cs').read_text(encoding='utf-8-sig')
    for field,key in [('ModGuid','guid'),('Name','serverName'),('Author','serverAuthor'),('License','license'),('Version','version'),('SptVersion','sptRange')]:
        match=re.search(r'\b'+field+r'\s*\{[^\n]*?\}\s*=\s*(?:new\()?"([^"]+)"',server)
        assert match and match[1]==spec[key],field
    for f in ['README.md','README-en.md','Tools/Manage.ps1']:
        assert ver in (dev/f).read_text(encoding='utf-8-sig'),f
    assert spec['license'] in (dev/'LICENSE.md').read_text(encoding='utf-8')
    print('Release identity verified',a,ver)
check_identity()
def checked(f):
    assert f.resolve()==f and root in f.parents and not f.is_symlink(),f
    return f
def sha(f):
    return hashlib.sha256(f.read_bytes()).hexdigest()
def stagefile(f,dest):
    checked(f);checked(dest)
    assert f.is_file() and stage in dest.parents and not dest.exists(),dest
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(f,dest)
    assert sha(f)==sha(dest)
def manifest(entries,where):
    checked(where)
    where.parent.mkdir(parents=True,exist_ok=True)
    where.write_text(''.join(sha(f)+'  '+f.relative_to(stage).as_posix()+'\n' for f in sorted(entries)),encoding='ascii')
def bake_crops(sdk):
    # Build-time only. Never ship the baker, its build tree or source overrides.
    baker=checked(root/'Greenhouse-Baker')
    dest=checked(c/'Resources/Crops')
    assert not dest.exists()
    command=[sdk,'run','--project',str(checked(baker/'Baker.csproj')),'-c','Release','--',str(dest)]
    overrides=checked(baker/'Overrides')
    if overrides.is_dir():command.append(str(overrides))
    subprocess.run(command,check=True,cwd=root,env=dict(os.environ,DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1'))
    assert len(list((dest/'Full').glob('*.glb')))==165
    assert len(list((dest/'Low').glob('*.glb')))==89
    assert len(list(dest.glob('*.rgba')))==4

def runtime(sdk=None):
    assert not stage.exists(),'Stage already exists. Archive it before staging a replacement.'
    for part,dll,target in [('Greenhouse','NorvinskGreenhouse.dll',c),('Greenhouse-Server','Norvinsk.Harvest.dll',s)]:
        f=root/part/'bin/Release/net10.0'/dll
        data=f.read_bytes()
        for flag in ['local.norvinsk.','Norvinsk Lab','请检查 Lab','LabControl','SPT5-Lab','probe.txt','LabCheck','HomeFastClock','G:\\SPT','C:\\Users\\']:
            for enc in ('utf-8','utf-16le'):assert flag.encode(enc) not in data,flag
        assert ver.encode() in data
        if target==c:
            fields=[x.encode('ascii') for x in (spec['guid'],spec['pluginName'],ver)]
            assert all(len(x)<128 for x in fields)
            assert b'\x01\x00'+b''.join(bytes([len(x)])+x for x in fields) in data,'BepInPlugin mismatch'
        else:
            for key in ('guid','serverName','serverAuthor','version','license','sptRange'):
                assert spec[key].encode('utf-16le') in data,key
        stagefile(f,target/dll)
    assert (c/'NorvinskGreenhouse.dll').stat().st_size>26000000
    stagefile(root/'Greenhouse/JRS-LICENSE.txt',c/'JRS-LICENSE.txt')
    for name in ['G02-loot.json','Harvest-market.json']:
        json.loads((dev/name).read_text(encoding='utf-8'))
        stagefile(dev/name,s/name)
    maps=sorted(surfaces.glob('*.rgba'))
    assert len(maps)==75
    for f in maps:
        with f.open('rb') as fp:w,h=struct.unpack('<ii',fp.read(8))
        assert 0<w<=2048 and 0<h<=1024 and f.stat().st_size==w*h*4+8,f
        stagefile(f,c/'Resources/Surfaces'/f.name)
    bake_crops(sdk or os.environ.get('GREENHOUSE_DOTNET','dotnet'))
    manifest([f for folder in (c,s) for f in folder.rglob('*') if f.is_file()],docs/'Runtime.sha256')
    print('Runtime verified. 2 plugins, 2 configs, 75 room maps, 254 plant GLBs, 4 plant maps, JRS notice.')
def release():
    for path in ['README.md','README-en.md','LICENSE.md','NOTICES.md','Tools/Manage.ps1','Tools/Check-Saves.ps1']:
        stagefile(dev/path,docs/path)
    files=sorted(f for f in stage.rglob('*') if f.is_file())
    assert len(files)==345,len(files)
    assert all(f.suffix.lower() in ('.ps1','.md','.json','.txt','.sha256','.dll','.rgba','.glb') for f in files)
    for line in (docs/'Runtime.sha256').read_text().splitlines():
        sig,path=line.split('  ')
        assert sha(stage/path)==sig
    for part,dll,target in [('Greenhouse','NorvinskGreenhouse.dll',c),('Greenhouse-Server','Norvinsk.Harvest.dll',s)]:
        assert sha(root/part/'bin/Release/net10.0'/dll)==sha(target/dll)
    out.mkdir(exist_ok=True)
    dest=checked(out/(base+'.zip'))
    with zipfile.ZipFile(dest,'x',zipfile.ZIP_DEFLATED,compresslevel=5) as z:
        for f in files:
            info=zipfile.ZipInfo(f.relative_to(stage).as_posix(),(2026,12,27,0,0,0))
            z.writestr(info,checked(f).read_bytes(),compress_type=zipfile.ZIP_DEFLATED,compresslevel=5)
    with zipfile.ZipFile(dest) as z:
        assert len(z.infolist())==len(files)
        for f in files:assert z.read(f.relative_to(stage).as_posix())==f.read_bytes()
    dest.with_suffix('.zip.sha256').write_text(sha(dest)+'  '+dest.name+'\n',encoding='ascii')
    print('Package verified',dest.name,len(files),dest.stat().st_size,sha(dest))
def build():
    # A fresh directory prevents a previous release or a live installation
    # from being overwritten. The developer supplies a .NET 10 SDK.
    sdk=sys.argv[2] if len(sys.argv)>2 else os.environ.get('GREENHOUSE_DOTNET','dotnet')
    checked(rel).mkdir(parents=True,exist_ok=False)
    env=dict(os.environ,DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_GENERATE_ASPNET_CERTIFICATE='false')
    for project in ('Greenhouse/Greenhouse.csproj','Greenhouse-Server/Harvest.csproj'):
        subprocess.run([sdk,'build',str(checked(root/project)),'-c','Release','-v:q','--nologo','-p:UseSharedCompilation=false',f'-p:GameRoot={game}'],check=True,env=env,cwd=root)
    runtime(sdk)
    release()
    print(str(out))
if __name__=='__main__':{'runtime':runtime,'release':release,'build':build}[sys.argv[1]]()
