using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Optional labels for the six sample bottles on CleanBench's bottom tray.
    // The white sleeve underneath is still visible if the atlas is missing.
    private void ReagentMarks(){
        Texture2D atlas;
        try{atlas=Albedo("vial");}
        catch(Exception ex) when(ex is IOException or InvalidDataException){
            Info("Blank sample labels: "+ex.Message);
            return;
        }
        var paper=Finish("sample stock",Color.white);
        paper.mainTexture=atlas;
        var mesh=Batch(paper);
        void Wrap(int id,float x,float z,float size,int yawStep){
            // Follow the sleeve's exact 20-sided tessellation. Using whole
            // 18-degree rotations keeps the two sets of facet planes parallel.
            float u0=(id%2)*512+12, top=768-(id/2)*256-12;
            float radius=.05572f*size;
            for(int j=0;j<=8;j++){
                float a=(j-4+yawStep)*MathF.Tau/20;
                V n=new(MathF.Sin(a),0,-MathF.Cos(a));
                V t=new(-n.Z,0,n.X);
                V p=new V(x,.921f,z)+radius*n;
                float u=(u0+488f*j/8)/1024;
                int k=mesh.positions.Count;
                mesh.Put(p+V.UnitY*(.045f*size),n,t,-1,u,(top-232)/768);
                mesh.Put(p+V.UnitY*(.111f*size),n,t,-1,u,top/768);
                if(j>0)mesh.Quad(k-2,k-1,k+1,k);
            }
        }
        Wrap(0,10.309f,16.053f,1.26f,1);
        Wrap(1,10.474f,16.053f,1.44f,0);
        Wrap(2,10.635f,16.053f,1.12f,1);
        Wrap(3,10.38f,15.921f,.82f,0);
        Wrap(4,10.51f,15.919f,.85f,1);
        Wrap(5,10.629f,15.923f,.72f,0);
    }
}