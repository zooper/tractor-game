using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        bool[] shelteredSnow;
        // These are the clear opening and wall lines already used by the shed collision.
        const float ShedInsideHalfWidth=1.52f,ShedInsideBack=-2.04f,ShedDoorLine=2.16f;
        bool ShedSnowBlocked(float x,float z)
        {
            if(!RinkShed||Mathf.Abs(x-RinkShed.position.x)>2.5f||Mathf.Abs(z-RinkShed.position.z)>2.5f)return false;
            var p=RinkShed.InverseTransformPoint(new Vector3(x,RinkShed.position.y,z));
            return Mathf.Abs(p.x)<ShedInsideHalfWidth&&p.z>ShedInsideBack&&p.z<ShedDoorLine;
        }
        void BuildSnowShelters(SaveCore save)
        {
            shelteredSnow=new bool[NV];
            for(int k=0;k<NV;k++)
            {
                // Closed buildings are already excluded by kind; the depot has its existing floor mask.
                if(markS[k]==8)
                {
                    shelteredSnow[k]=true;
                    if(save!=null&&save.shelteredSnowVersion==0&&dist[k]<.01f&&h[k]-gnd[k]<=.251f)
                    {h[k]=gnd[k];dirtyCell(k);}
                    continue;
                }
                if(!ShedSnowBlocked(wx(k%ROW),wz(k/ROW)))continue;
                shelteredSnow[k]=true;
                float original=Mathf.Max(0,orig[k]-gnd[k]);orig[k]=gnd[k];
                // Old saves have no source tags. Only migrate untouched columns in the old
                // ambient range; keep disturbed, piled or otherwise ambiguous snow intact.
                bool oldAmbient=save!=null&&save.shelteredSnowVersion==0&&dist[k]<.01f&&h[k]-gnd[k]<=original+.07f;
                if(save==null||oldAmbient){h[k]=gnd[k];dirtyCell(k);}
            }
        }
        int ShedTestCell(float x,float z)
        {
            var p=RinkShed.TransformPoint(new Vector3(x,0,z));
            return idx(Mathf.RoundToInt((p.x+HALF)/CS),Mathf.RoundToInt((p.z+HALF)/CS));
        }
        internal void StageShedSave()
        {
            int k=ShedTestCell(0,-.75f);
            float x=wx(k%ROW),z=wz(k/ROW);
            var doorway=RinkShed.TransformPoint(new Vector3(0,0,2.59f));
            // Exercise the real pushed-snow deposit and its worked-column marker.
            pushTo(doorway.x,doorway.z,x,z,.22f*A,-1);
        }
        bool CheckSavedShed()=>!VILLAGE||Mathf.Abs(h[ShedTestCell(0,-.75f)]-gnd[ShedTestCell(0,-.75f)]-.22f)<.001f&&CheckSnowShelter();
        bool CheckLegacyShed(Save.Loaded old)
        {
            if(!VILLAGE)return true;
            int cleared=0,retained=0;
            for(int k=0;k<NV;k++)if(shelteredSnow[k]&&markS[k]!=8&&old.h[k]-gnd[k]>.01f)
            {
                if(old.dist[k]>=.01f){if(Mathf.Abs(old.h[k]-h[k])>.001f)return false;retained++;}
                else if(h[k]-gnd[k]<.001f)cleared++;
            }
            Debug.Log($"TEST old shelter: {cleared} untouched columns cleared, {retained} disturbed columns preserved");
            return cleared>0;
        }
        internal bool CheckSnowShelter()
        {
            if(!RinkShed)return false;
            var inner=RinkShed.TransformPoint(new Vector3(0,0,.55f));
            var outer=RinkShed.TransformPoint(new Vector3(0,0,3.1f));
            int Cell(Vector3 p)=>idx(Mathf.RoundToInt((p.x+HALF)/CS),Mathf.RoundToInt((p.z+HALF)/CS));
            int a=Cell(inner),b=Cell(outer);
            float inside=h[a]-gnd[a],outside=h[b]-gnd[b];
            float threshold=RinkShed.TransformPoint(new Vector3(0,0,ShedDoorLine)).z;
            bool mask=shelteredSnow[a]&&!shelteredSnow[b]&&ShedSnowBlocked(inner.x,threshold+.08f)&&!ShedSnowBlocked(inner.x,threshold-.08f);
            shift.started=true;shift.n=2;shift.clock=scheduledSnowStart();shift.snowRate=.02f;
            for(int i=0;i<145;i++)AccumulateSnow(.02f);
            float da=h[a]-gnd[a]-inside,db=h[b]-gnd[b]-outside;
            Debug.Log($"TEST shed: initial inside/outside {inside:F3}/{outside:F3} m; snowfall delta {da:F4}/{db:F4} m; doorway mask {mask}");
            return mask&&inside<.001f&&outside>.10f&&Mathf.Abs(da)<.0001f&&db>.0002f;
        }
        float scheduledSnowStart()=>SnowForecast(2).start+5;
    }
}
