"""Offline turntables from the runtime mesh files. Python 3, NumPy, Pillow and Node.
Usage: python review.py BAKED_DIRECTORY REPORT_DIRECTORY [items|crops]
No Unity process, plugin execution or game data required. Lighting is illustrative.
"""
from pathlib import Path
from io import BytesIO
import json, struct, subprocess, sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

here=Path(__file__).resolve().parent
archive=here.parents[1]/'Greenhouse/Foundry/Produce08'
baked,report=map(Path,sys.argv[1:3])
report.mkdir(parents=True,exist_ok=True)
def font(size):
    for name in ['segoeui.ttf','DejaVuSans.ttf']:
        try:return ImageFont.truetype(name,size)
        except OSError:pass
    return ImageFont.load_default()
def sheet(stem,title,rows,size=172):
    width,height=size,size
    left,top=165,77
    canvas=Image.new('RGB',(left+8*width,top+len(rows)*height),(25,31,34))
    draw=ImageDraw.Draw(canvas)
    draw.text((16,9),title,font=font(21),fill='#fcf2d1')
    for k,name in enumerate(['Front +Z','3/4','Side +90','Rear 3/4','Back -Z','Side -90','Top +Y','Bottom -Y']):
        draw.text((left+(k+.5)*width,54),name,fill='#b5d6b8',font=font(15),anchor='mm')
    chunks=[]
    for key,label,tex,v,f in rows:
        assert v.shape[1]==5 and np.isfinite(v).all() and f.size>0 and f.size%3==0
        assert 0<=f.min() and f.max()<len(v)
        tw,th=tex.shape[1],tex.shape[0]
        mesh=struct.pack('<2i',len(v),f.size//3)+v.astype('<f4').tobytes()+f.astype('<i4').tobytes()
        chunks.extend([struct.pack('<4i',key,tw,th,tex.size+len(mesh)),tex.tobytes(),mesh])
    data=subprocess.run(['node',str(here/'angles.cjs'),str(width),str(height)],input=b''.join(chunks),
        stdout=subprocess.PIPE,check=True,creationflags=(0x08004000 if os.name=='nt' else 0)).stdout
    N=width*height*4
    assert len(data)==N*len(rows)*8
    for j,(_,label,_,v,f) in enumerate(rows):
        y=top+j*height
        draw.text((14,y+height//2-31),label,font=font(15),fill='#f7f4e8',spacing=2)
        draw.text((14,y+height//2+19),f'{f.size//3:,} tris',font=font(13),fill='#b7c4c2')
        for k in range(8):
            x=left+k*width
            bg='#41494b' if (k+j)%2==0 else '#373f42'
            draw.rectangle((x,y,x+width-1,y+height-1),fill=bg)
            off=(j*8+k)*N
            tile=Image.frombytes('RGBA',(width,height),data[off:off+N])
            assert tile.getbbox(),(label,k)
            canvas.paste(tile,(x,y),tile)
    canvas.save(report/(stem+'.png'),compress_level=2)
    print(stem,len(rows),'meshes',8*len(rows),'views',flush=True)

def entries():
    out={}
    for path in sorted(archive.glob('*.ghp')):
        f=BytesIO(path.read_bytes())
        magic,count=struct.unpack('<II',f.read(8))
        assert magic==0x39414847
        for _ in range(count):
            key=struct.unpack('<i',f.read(4))[0]
            assert key not in out
            fields=[]
            for i in range(5):
                n=struct.unpack('<i',f.read(4))[0]
                raw=f.read(n)
                assert n>=0 and len(raw)==n
                fields.append(raw)
            out[key]=fields
        assert not f.read()
    return out
def itemrow(items,key,name):
    icon,atlas,mesh,normal,gloss=items[key]
    if not atlas: _,atlas,other,normal,gloss=items[key-1]
    if not mesh: mesh=other
    tex=np.asarray(Image.open(BytesIO(atlas)).convert('RGB'))
    nv,nf=struct.unpack_from('<II',mesh)
    assert nv>0 and nf%3==0 and len(mesh)==8+21*nv+2*nf
    v=np.frombuffer(mesh,'<f4',nv*5,8).reshape(-1,5)
    f=np.frombuffer(mesh,'<u2',nf,8+20*nv).reshape(-1,3)
    assert v[:,3:].min()>=0 and v[:,3:].max()<=1
    if 201<=key<=233 or key in (108,109,110,111):
        assert Image.open(BytesIO(icon)).size==((126,63) if key in (108,110) else (63,63)),key
        for channel,multiple in [(normal,3),(gloss,2)]:
            assert channel and Image.open(BytesIO(channel)).size==tuple(x*multiple//4 for x in tex.shape[1::-1])
    return key,name,tex,v,f
def items():
    data=entries()
    assert len(data)==54
    crops=['Garlic','Radish','Sweet pepper','Strawberry']
    for group,keys in [('01-seeds',[(201+10*i,x) for i,x in enumerate(crops)]),
        ('02-produce',[(202+10*i+j,x+'\n'+['Standard','Choice'][j]) for i,x in enumerate(crops) for j in (0,1)]),
        ('03-meals',list(enumerate(['Garlic potatoes','Pickled trio','Lecho','Strawberries\nCondensed milk'],108)))]:
        sheet(group,'Harvest 13   /   '+group[3:].title()+'    /    Packed meshes', [itemrow(data,*args) for args in keys],190)
    base=[k for k,row in data.items() if row[2] and not (201<=k<=233 or 108<=k<=111)]
    for i in range(0,len(base),7):
        sheet(f'04-existing-{i//7+1}','Existing items   /   Unmodified meshes',[itemrow(data,k,'Asset '+str(k)) for k in sorted(base)[i:i+7]],144)
    print('Items',len(data),'records,',sum(bool(x[2]) for x in data.values()),'individual meshes')
tints={'Garlic':(1.85,1.47,2.95),'Radish':(.85,.205,1.46),'Pepper':(1.03,.274,.42),'Strawberry':(.916,.152,.678),
    'Beet':(.72,.124,.275),'Carrot':(1.74,.6,.066),'Onion':(1.04,.87,.48)}
surfaces={}
def surface(name):
    if name not in surfaces:
        raw=(baked/('cherries.rgba' if name=='Tomato' else 'foliage.rgba')).read_bytes()
        w,h=struct.unpack_from('<ii',raw)
        rgb=np.frombuffer(raw,np.uint8,offset=8).reshape(h,w,4)[::-1,:,:3]
        if w==256:rgb=rgb.repeat(2,axis=0).repeat(2,axis=1)
        assert rgb.shape==(512,512,3)
        surfaces[name]=np.clip(rgb*np.array(tints.get(name,(1,1,1)),np.float32),0,255).astype(np.uint8)
    return surfaces[name]
def plant(path):
    raw=path.read_bytes()
    magic,ver,n,js=struct.unpack_from('<4I',raw)
    assert magic==0x46546c67 and ver==2 and n==len(raw)
    doc=json.loads(raw[20:20+js])
    def read(i):
        a=doc['accessors'][i]
        view=doc['bufferViews'][a['bufferView']]
        dtype={5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']]
        dim={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]
        values=np.frombuffer(raw,dtype,a['count']*dim,28+js+view.get('byteOffset',0)+a.get('byteOffset',0)).reshape(-1,dim)
        assert np.isfinite(values).all()
        return values
    pr=doc['meshes'][0]['primitives']
    vs=[];fs=[];ts=[];n0=0
    for j,p in enumerate(pr):
        attr=p['attributes']
        positions,uv,norm,tan=(read(attr[k]) for k in ('POSITION','TEXCOORD_0','NORMAL','TANGENT'))
        assert len(positions)==len(uv)==len(norm)==len(tan)
        f=read(p['indices']).astype(np.int32).reshape(-1,3)
        assert f.max()<len(positions) and f.min()>=0
        cross=np.cross(positions[f[:,1]]-positions[f[:,0]],positions[f[:,2]]-positions[f[:,0]])
        assert (cross*norm[f[:,0]]).sum()>=0, (path,j,"reversed primitive")
        ts.append(surface(doc['materials'][p['material']]['name']))
        v=np.column_stack((positions,uv))
        v[:,4]=(len(pr)-1-j+v[:,4])/len(pr)
        vs.append(v);fs.append(f+n0);n0+=len(v)
    return 0,path.stem.split('-',2)[2],np.vstack(ts),np.vstack(vs),np.vstack(fs)
def models():
    count=0
    for mode in ['Full','Low']:
        root=baked/mode
        order=['sprout','leaves','flower','green','ready','rest','repeat-flower','repeat-green']
        keys={x.stem.rsplit('-',1)[0].split('-repeat')[0] for x in root.glob('*.glb')}
        for key in sorted(keys,key=lambda x:(x.split('-')[0] not in ['garlic','radish','pepper','strawberry'],x)):
            paths=[root/(key+'-'+phase+'.glb') for phase in order]
            rows=[plant(path) for path in paths if path.exists()]
            assert rows,key
            count+=len(rows)
            sheet('05-'+mode+'-'+key,f'{mode}   /   {key}   /   Baked stages',rows,164 if key.split('-')[0] in ['garlic','radish','pepper','strawberry'] else 116)
        assert len(list(root.glob('*.glb')))==(245 if mode=='Full' else 133)
    assert count==378,count
    print(count,'stages,',8*count,'views')
if __name__=='__main__':
    if len(sys.argv)<4 or sys.argv[3]=='items':items()
    if len(sys.argv)<4 or sys.argv[3]=='crops':models()
