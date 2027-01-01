"""Check food against the actual packed container, in local mesh space.
Use open edge counts after welding coincident charts and triangle separation
after conservative box filtering. Keep any exposed handle separate.
Run like review.py with the same first and second arguments.
"""
import numpy as np
from review import entries,itemrow
from collections import Counter

def open_edges(tris):
    _,index=np.unique(tris.reshape(-1,3).round(6),axis=0,return_inverse=True)
    triangles=index.reshape(-1,3)
    edges=np.sort(np.concatenate([triangles[:,[i,(i+1)%3]] for i in range(3)]),axis=1)
    edges=edges[edges[:,0]!=edges[:,1]]
    counts=np.unique(edges,axis=0,return_counts=True)[1]
    return int((counts==1).sum())
def clash(shell,contents):
    def bounds(t):
        return t.min(1),t.max(1)
    lo,hi=bounds(contents)
    indices=[]
    for i,(u,v) in enumerate(zip(*bounds(shell))):
        possible=(lo[:,0]<=v[0]) & (hi[:,0]>=u[0]) & (lo[:,1]<=v[1]) & (hi[:,1]>=u[1]) & (lo[:,2]<=v[2]) & (hi[:,2]>=u[2])
        j=np.flatnonzero(possible)
        if len(j):indices.append(np.column_stack((np.full_like(j,i),j)))
    if not indices:return np.empty((0,2),dtype=int)
    pairs=np.vstack(indices)
    found=[]
    for start in range(0,len(pairs),4096):
        chunk=pairs[start:start+4096]
        a,b=shell[chunk[:,0]],contents[chunk[:,1]]
        ea,eb=np.roll(a,-1,axis=1)-a,np.roll(b,-1,axis=1)-b
        na,nb=np.cross(ea[:,0],ea[:,1]),np.cross(eb[:,0],eb[:,1])
        axes=[na,nb]+[np.cross(ea[:,i],eb[:,j]) for i in range(3) for j in range(3)]
        axes.extend(np.cross(normal,e[:,j]) for normal,e in [(na,ea),(nb,eb)] for j in range(3))
        hits=np.ones(len(chunk),bool)
        for axis in axes:
            u,v=np.einsum('ijk,ik->ij',a,axis),np.einsum('ijk,ik->ij',b,axis)
            hits&=(u.max(1)>=v.min(1)) & (v.max(1)>=u.min(1))
            if not hits.any():break
        if hits.any():found.append(chunk[hits])
    return np.vstack(found) if found else np.empty((0,2),dtype=int)
def check():
    data=entries()
    ok=True
    for k in [201,211,221,231]:
        _,_,_,v,f=itemrow(data,k,'')
        holes=open_edges(v[f,:3])
        print(k,'packet open edges',holes)
        ok &= not holes
    for k in [232,233,108,109,110,111]:
        _,_,_,v,f=itemrow(data,k,'')
        n=53*12 if k>200 else 89*29
        # The pair of handle loops on 110 each has a 15 x 10 grid, and a
        # second set of vertices for its back faces.
        first=n+(300 if k==110 else 0)
        vessel=(f<n).all(1)
        contents=(f>=first).all(1)
        if k==110:
            # Extra back faces for the two loops use the metal band chart.
            tiles=(v[f,3]*4).astype(int)+4*(v[f,4]*4).astype(int)
            contents &= ~(tiles==1).all(1)
        assert vessel.any() and contents.any()
        t=v[f,:3].astype(float)
        shell=t[vessel]
        filling=t[contents]
        holes=open_edges(shell)
        contacts=clash(shell,filling)
        print(k,'hull',len(shell),'triangles, open edges',holes,'serving intersections',len(contacts),flush=True)
        if len(contacts):
            points=v[f[contents][contacts[:,1],0]]
            print('overlap tiles',Counter((points[:,3]*4).astype(int)+4*(points[:,4]*4).astype(int)))
        ok &= not holes and not len(contacts)
    assert ok
if __name__=='__main__':check()
