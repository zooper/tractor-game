using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        // Sub-column contact wedge. Its volume is taken from the displaced terrain,
        // not inferred from the render mesh. Height queries and rendering share the profile.
        const float BowLength=.49f,BowHalf=1.12f,BowArea=BowHalf*BowLength*.5f;
        float bowVolume;
        readonly bool bucketLipBaseline=Boot.Arg("-autotest")=="volvo-snow-work"&&Boot.Flag("-qa-no-bow");
        Vector3 bowOrigin,bowForward,bowAcross;
        Mesh bowMesh;
        Transform bowObject;
        readonly Vector3[] bowVertices=new Vector3[33*13];
        float BowDepth(float x,float z)
        {
            if(bowVolume<=0)return 0;
            var d=new Vector3(x-bowOrigin.x,0,z-bowOrigin.z);
            float u=Vector3.Dot(d,bowForward),v=Mathf.Abs(Vector3.Dot(d,bowAcross));
            return u<0||u>=BowLength||v>=BowHalf?0:bowVolume/BowArea*(1-u/BowLength)*(1-v/BowHalf);
        }
        float FeedBucketBow(float available,Vector3 lip,Vector3 forward)
        {
            if(bucketLipBaseline||(available<=0&&bowVolume<=0)||NearLoaderBoard(loader.x,loader.z))return 0;
            var origin=lip+forward*.065f;
            if(bowVolume>0&&(Vector3.Distance(origin,bowOrigin)>.40f||Vector3.Dot(forward,bowForward)<.965f))SettleBucketBow();
            float take=Mathf.Min(available,Mathf.Max(0,.12f-bowVolume));
            bowVolume+=take;bowOrigin=origin;bowForward=forward;bowAcross=new Vector3(forward.z,0,-forward.x);
            return take;
        }
        internal void SettleBucketBow()
        {
            if(bowVolume<=0)return;
            float volume=bowVolume;bowVolume=0;
            var target=bowOrigin+bowForward*(BowLength*.45f);
            DepositSnowWithCapacity(bowOrigin.x,bowOrigin.z,target.x,target.z,volume);
            if(bowObject)bowObject.gameObject.SetActive(false);
        }
        void RenderBucketBow()
        {
            if(bowVolume<=0)return;
            if(!bowMesh)
            {
                bowMesh=new Mesh{name="Bucket contact snow"};bowMesh.MarkDynamic();
                bowObject=MB.Obj(bowMesh,Mats.New(SnowLoadColor,.95f),world,"Bucket contact snow").transform;
                int[] tri=new int[32*12*6];int p=0;
                for(int j=0;j<12;j++)for(int i=0;i<32;i++)
                {int k=j*33+i;tri[p++]=k;tri[p++]=k+33;tri[p++]=k+1;tri[p++]=k+1;tri[p++]=k+33;tri[p++]=k+34;}
                bowMesh.vertices=bowVertices;bowMesh.triangles=tri;
            }
            bowObject.gameObject.SetActive(true);
            for(int j=0;j<13;j++)for(int i=0;i<33;i++)
            {
                float u=j/12f,v=i/16f-1;
                var p=bowOrigin+bowForward*(u*BowLength)+bowAcross*(v*BowHalf);
                p.y=TerrainMeshHeight(p.x,p.z)+bowVolume/BowArea*(1-u)*(1-Mathf.Abs(v))+.001f;
                bowVertices[j*33+i]=p;
            }
            bowMesh.vertices=bowVertices;bowMesh.RecalculateNormals();bowMesh.RecalculateBounds();
        }
        float TerrainMeshHeight(float x,float z)
        {
            float fx=(x+HALF)/CS,fz=(z+HALF)/CS;
            int i=Mathf.Clamp((int)fx,0,N-1),j=Mathf.Clamp((int)fz,0,N-1),k=idx(i,j);
            float u=Mathf.Clamp01(fx-i),v=Mathf.Clamp01(fz-j);
            return u+v<=1?h[k]*(1-u-v)+h[k+1]*u+h[k+ROW]*v:
                h[k+1]*(1-v)+h[k+ROW]*(1-u)+h[k+ROW+1]*(u+v-1);
        }
    }
}
