// Local single-thread thumbnail bake. Diffuse key, rim light, per-pixel AO.
// Input mesh and RGB charts in the existing Foundry orientation, +Z towards camera.
const fs=require('fs');
function render(input,w,h,key,px,py,W,H) {
const pack=key%10===1 && (key>=200 || key<90);


const texture=input.subarray(0,w*h*3),geo=input.subarray(w*h*3);
const n=geo.readInt32LE(0),m=geo.readInt32LE(4), data=Buffer.from(geo);
const v=new Float32Array(data.buffer,data.byteOffset+8,n*5), f=new Int32Array(data.buffer,data.byteOffset+8+n*20,m*3);
const V=new Float32Array(3*n),N=new Float32Array(3*n),dep=new Float32Array(W*H).fill(-10000);
const col=new Uint8ClampedArray(W*H*4);
const {PI,cos,sin,max,min,sqrt,hypot,abs,pow}=Math;
const radians=PI/180;
const a=px*radians,b=py*radians,c=0;
let l=999,r=-999,t=999,d=-999;
for(let i=0;i<n;i++){
 const x=v[5*i],y=v[5*i+1],z=v[5*i+2];
 const x1=cos(b)*x+sin(b)*z,z1=cos(b)*z-sin(b)*x;
 const y1=cos(a)*y-sin(a)*z1,z2=cos(a)*z1+sin(a)*y;
 const X=V[i*3]=cos(c)*x1-sin(c)*y1,Y=V[i*3+1]=cos(c)*y1+sin(c)*x1;V[3*i+2]=z2;
 l=min(l,X);r=max(r,X);t=min(t,Y);d=max(d,Y);
}
const zoom=min(W*.919/(r-l),H*.905/(d-t));
for(let i=0;i<n;i++){
 V[3*i]=(V[3*i]-(l+r)*.5)*zoom+W*.5;V[3*i+1]=(V[3*i+1]-(t+d)*.5)*zoom+H*.5;
 V[3*i+2]*=zoom;
}
for(let i=0;i<m*3;i+=3){
 const A=f[i]*3,B=f[i+1]*3,C=f[i+2]*3;
 const x=V[B]-V[A],y=V[B+1]-V[A+1],z=V[B+2]-V[A+2];
 const u=V[C]-V[A],v1=V[C+1]-V[A+1],w1=V[C+2]-V[A+2];
 const nx=y*w1-z*v1,ny=z*u-x*w1,nz=x*v1-y*u;
 if(nz<=0)continue;
 const factor=1/max(1e-8,hypot(nx,ny,nz));
 for (let j=i;j<i+3;j++){const o=f[j]*3;N[o]+=nx*factor;N[o+1]+=ny*factor;N[o+2]+=nz*factor;}
}
for(let i=0;i<n;i++){
 const j=i*3,s=max(.0001,hypot(N[j],N[j+1],N[j+2])); N[j]/=s;N[j+1]/=s;N[j+2]/=s;
}
for(let i=0;i<m*3;i+=3){
 const A=f[i]*3,B=f[i+1]*3,C=f[i+2]*3,au=f[i]*5+3,bu=f[i+1]*5+3,cu=f[i+2]*5+3;
 const x=V[B]-V[A],y=V[B+1]-V[A+1],z=V[B+2]-V[A+2];
 const u=V[C]-V[A],v1=V[C+1]-V[A+1],w1=V[C+2]-V[A+2];
 const det=x*v1-y*u;if(det<=1e-8)continue;
 const x0=V[A],y0=V[A+1],z0=V[A+2];
 const left=Math.floor(x0+min(x,u,0)),right=Math.ceil(x0+max(x,u,0));
 const bot=Math.floor(y0+min(y,v1,0)),top=Math.ceil(y0+max(y,v1,0));
 for(let iy=bot;iy<=top;iy++)for(let ix=left;ix<=right;ix++){
  const s=((ix-x0)*v1-(iy-y0)*u)/det,t=((iy-y0)*x-(ix-x0)*y)/det,j=1-s-t;
  if(s<0||t<0||j<0)continue;
  const dz=z0+s*z+t*w1,q=(H-1-iy)*W+ix;
  if(dz<dep[q])continue;dep[q]=dz;
  const tx=(v[au]*j+v[bu]*s+v[cu]*t)*(w-1),ty=(1-(v[au+1]*j+v[bu+1]*s+v[cu+1]*t))*(h-1);
  const tc=(max(0,min(h-1,Math.round(ty)))*w+max(0,min(w-1,Math.round(tx))))*3;
  const nx=N[A]*j+N[B]*s+N[C]*t,ny=N[A+1]*j+N[B+1]*s+N[C+1]*t,nz=N[A+2]*j+N[B+2]*s+N[C+2]*t;
  const mag=max(1e-5,hypot(nx,ny,nz));
  const diffuse=max(0,(-nx*.49+ny*.62+nz*.61)/mag),rim=max(0,(nx*.78+ny*.56-nz*.2)/mag);
  const spec=pow(max(0,(-nx*.291+ny*.34+nz*.894)/mag),34);
  const highlight=spec*(pack?6:45)+pow(rim,5)*36;
  const brightness=(pack?.735:.49)+(.58*diffuse+.104*rim)+.095*nz;
  col[q*4]=texture[tc]*brightness*1.045+highlight;col[q*4+1]=texture[tc+1]*brightness+highlight;
  col[q*4+2]=texture[tc+2]*brightness*.976+highlight;col[q*4+3]=255;
 }
}
const dirs=[];for(let i=0;i<36;i++){
 const phi=i*2.3999,r=2+pow((i+.3)/36,1.5)*29;
 dirs.push([Math.round(cos(phi)*r)+W*Math.round(sin(phi)*r),r]);
}
for(let i=0;i<W*H;i++)if(col[4*i+3]){
 let oc=0;
 for(const [o,radius] of dirs){
  const dz=dep[i+o]-dep[i];if(dz>0)oc+=Math.min(.94,dz/radius)*Math.min(1,66/dz);
 }
 const amount=1-Math.max(0,oc/36-.018)*.79;
 for(let k=0;k<3;k++)col[4*i+k]*=amount;
}
return Buffer.from(col.buffer);
}
const [W,H]=process.argv.slice(2).map(Number), input=fs.readFileSync(0);
const angles=[[0,0],[25,-42],[0,90],[-21,136],[0,180],[0,-90],[90,0],[-90,0]];
for(let pos=0;pos<input.length;){
 const key=input.readInt32LE(pos), tw=input.readInt32LE(pos+4), th=input.readInt32LE(pos+8);
 const len=input.readInt32LE(pos+12);pos+=16;
 const payload=input.subarray(pos,pos+len);pos+=len;
 for(const [a,b] of angles)process.stdout.write(render(payload,tw,th,key,a,b,W,H));
}
