"""Like review.py, plus a third argument with the directory of exported bite meshes."""
from review import baked,sheet,entries,itemrow,plant
from pathlib import Path
import struct,sys
import numpy as np
from containers import open_edges

def bites(folder):
    items=entries()
    rows=[]
    for k,name in [(202,'Garlic'),(212,'Radish'),(222,'Sweet pepper'),(232,'Strawberry'),
                   (108,'Garlic potatoes'),(109,'Pickled trio'),(110,'Lecho'),(111,'Strawberries\nCondensed milk')]:
        raw=(folder/f'{k}.bin').read_bytes()
        if k>200:assert raw==(folder/f'{k+1}.bin').read_bytes()
        n,m=struct.unpack_from('<ii',raw)
        v=np.frombuffer(raw,'<f4',n*5,8).reshape(-1,5)
        f=np.frombuffer(raw,'<i4',m,8+n*20).reshape(-1,3)
        _,_,tex,original,_=itemrow(items,k,'')
        def charts(x):return set((x[:,3]*4).astype(int)+4*(x[:,4]*4).astype(int))
        assert not charts(v)-charts(original),(k,charts(v))
        assert not open_edges(v[f,:3]),k
        # Positive signed volume verifies that the spoon mesh faces outward.
        a,b,c=v[f[:,0],:3],v[f[:,1],:3],v[f[:,2],:3]
        assert (a*np.cross(b,c)).sum()>0
        rows.append((k,name,tex,v,f))
    sheet('06-spoon','In-hand geometry   /   Spoon portions without the EFT rig',rows,150)

def zoom(row,mask):
    key,label,tex,v,f=row
    f=f[mask[f].all(1)]
    remap,idx=np.unique(f.ravel(),return_inverse=True)
    return key,label,tex,v[remap],idx.reshape(-1,3)

def trays():
    count=0
    for mode in ['Full','Low']:
        rows=[]
        for crop in ['garlic','radish','pepper','strawberry']:
            check=[]
            for p in sorted((baked/mode).glob(crop+'-*.glb')):
                row=plant(p)
                v=row[3]
                x,y,z=v[:,:3].T
                count+=1
                if crop=='strawberry':
                    # HydroRacks.cs. Measurements in metres relative to the lower sockets.
                    assert max(abs(x))<.344 and min(z)>-1.13 and max(z)<1.15
                    tier=np.where(y<.4,0.,.625)
                    assert min(y-tier)>-.00001
                    for h in [0.,.625]:
                        for ex in [-.176,.176]:
                            for i in range(6):
                                ez=-.950+.38*i
                                assert np.any((abs(y-h)<.00001)&(abs(x-ex)<.01)&(abs(z-ez)<.01))
                    # Bottom of the strip housings at 1.209 and 1.972 relative to the room.
                    clearance=np.where(tier==0,1.209,1.972)-.866-y
                    assert min(clearance)>.10
                    check.append(min(clearance))
                    if p.stem.endswith('-ready'):
                        mask=(y<.40)&(x>.0)&(z>-.373)&(z<-.003)
                        q=zoom(row,mask)
                        rows.append((0,crop.title(),*q[2:]))
                else:
                    assert min(y)<.002 and max(abs(x))<.317 and max(y)<.58
                    # Keep the root zone clear of both 16 mm drip lines and tray divider.
                    low=y<.04
                    assert max(abs(x[low]))<.318
                    edge=np.minimum(abs(z[low]+.142),abs(z[low]-.215))-.008
                    assert min(edge)>0,(p,min(edge))
                    check.append(min(edge))
                    if p.stem.endswith('01A-ready'):
                        if crop=='garlic':mask=(abs(x)<.105)&(abs(z+.058)<.083)
                        if crop=='radish':mask=(x>-.151)&(x<0)&(abs(z+.058)<.084)
                        if crop=='pepper':mask=x<0
                        q=zoom(row,mask)
                        rows.append((0,crop.title(),*q[2:]))
            print(mode,crop,len(check),'files, sampled min',( 'lamp' if crop=='strawberry' else 'drip hose'),'clearance %.1f mm'%(min(check)*1000),flush=True)
        sheet('07-detail-'+mode,mode+'   /   One plant from each mature plot   /   Isolated for review',rows,190)
    assert count==124
if __name__=="__main__":
    bites(Path(sys.argv[3]))
    trays()
