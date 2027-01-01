"""Offline texture packer for the 48982 hand rig. Pillow 13, built-in BCN codec.
Uses only the project's own GHP material channels. No EFT data or Unity editor.
Run from this directory. Rebuild when changing a dish or its UV tiles.
"""
import argparse, io, math, struct, hashlib
from pathlib import Path
from PIL import Image
HERE=Path(__file__).resolve().parent
SRC=HERE.parents[1]/'Greenhouse/Foundry/Produce08'
IDS=(12,22,32,42,52,62,72,82,*range(101,112),202,212,222,232)
FORMATS=(("DXT1",512,8),("BC5",256,16),("DXT5",256,16))
def chart(k):
    # Cut face in the otherwise unused detail tile 10. x and y follow Unity UV.
    out=Image.new("RGB",(64,64))
    samples=[]
    for j in range(64):
        for i in range(64):
            x,y=(i-31.5)/25.6,(j-31.5)/25.6
            r,a=math.hypot(x,y),math.atan2(y,x)
            f=.018*math.sin(2*i+7.3*j)+.013*math.cos(j*2-.65*i)+.018*math.cos(44*r+a)
            core=r<.43+.08*math.cos(3*a)
            pip=.18<r<.50 and math.cos(3*a)>.33 and math.cos(38*r+2*a)>.36
            rgb=(.93,.64 if core else .52,.19) if k==42 else (.90 if pip else .64 if core else .79,.86,.52 if core else .63)
            samples.append(tuple(min(255,round(255*(v+f))) for v in rgb))
    out.putdata(samples)
    return out
def mip(s,kind,side,unit,key):
    image=Image.open(io.BytesIO(s)).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    assert image.mode==('RGBA' if kind=='DXT5' else 'RGB')
    if key in (42,82) and kind=="DXT1":
        assert image.size==(1024,1024)
        image.paste(chart(key),(608,608))
    while side:
        mip=image.resize((max(side,4),)*2,Image.Resampling.BOX)
        dst=io.BytesIO()
        mip.save(dst,format='DDS',pixel_format=kind)
        data=dst.getvalue()[148 if kind=='BC5' else 128:]
        assert len(data)==max(side//4,1)**2*unit
        yield data
        side>>=1
def read():
    found={}
    for name in ('Produce','Borscht','Harvest13'):
        with (SRC/(name+'.ghp')).open('rb') as inp:
            def u():return struct.unpack('<I',inp.read(4))[0]
            assert u()==0x39414847
            for _ in range(u()):
                key=u()
                fields=[inp.read(u()) for _ in range(5)]
                if key in IDS:
                    assert key not in found
                    found[key]=(fields[1],fields[3],fields[4])
            assert not inp.read()
    assert set(found)==set(IDS)
    return found
def pack(only):
    src=read();out=io.BytesIO()
    out.write(b'NGH1')
    for k in IDS:
        if only and k not in only:continue
        out.write(struct.pack('<i',k))
        for dat,(format,side,unit) in zip(src[k],FORMATS):
            for encoded in mip(dat,format,side,unit,k):out.write(encoded)
        print(k,out.tell(),flush=True)
    return out.getvalue()
if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--check',type=int,nargs='*')
    args=parser.parse_args()
    blob=pack(args.check)
    print('SHA256',hashlib.sha256(blob).hexdigest(),len(blob))
    if args.check is None:(SRC/'Meals.ghm').write_bytes(blob)
    elif not args.check:assert (SRC/'Meals.ghm').read_bytes()==blob
