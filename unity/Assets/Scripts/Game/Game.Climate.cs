using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        [System.Serializable]
        public sealed class CabClimate
        {
            public string key;
            public float temperature=10, frost, snow, outsideSweep, windshieldHeat;
            public int heat, fan;
            public bool wiper;
        }
        readonly Dictionary<string,CabClimate> climate=new();
        Transform loaderWiper;
        Quaternion wiperRest;
        readonly List<(Renderer renderer,int slot,Color outside)> snowGlass=new();
        CabClimate Climate(string key)
        {
            if(!climate.TryGetValue(key,out var state)) climate[key]=state=new CabClimate{key=key};
            return state;
        }
        void ClimateAction(int control)
        {
            if(!SNOW || !IgnitionOn(active)) return;
            var c=Climate(active);
            if(control==0) { c.wiper=!c.wiper; Toast(c.wiper?"Torkare på":"Torkare av"); }
            if(control==1) { c.heat=(c.heat+1)%4; Toast($"Värme {c.heat}/3"); }
            if(control==2) { c.fan=(c.fan+1)%4; Toast($"Fläkt {c.fan}/3"); }
        }
        float OutdoorTemperature
        {
            get
            {
                float hour=Mathf.Repeat(shift.clock,1440)/60;
                // The same live forecast/precipitation state that drives snowfall feeds the cab's heat loss.
                float daily=Mathf.Cos((hour-14)*Mathf.PI/12)*3.8f;
                return (VILLAGE?-7.5f:-3.5f)+daily+(ActiveSnowfall?2.1f:0);
            }
        }
        string OutdoorTemperatureText=>$"{OutdoorTemperature:0.0} °C";
        string OccupiedCabTemperatureText=>RinkService?null:$"{Climate(active).temperature:0.0} °C";

        void UpdateClimate(float dt)
        {
            if(!SNOW) return;
            float outside=OutdoorTemperature;
            foreach(string key in new[]{"loader",ParkedLoaderKey,"salt","blower"})
            {
                var c=Climate(key); bool powered=IgnitionOn(key);
                float target=powered?outside+5+c.heat*8:outside;
                c.temperature=Mathf.Lerp(c.temperature,target,1-Mathf.Exp(-dt*(powered?.026f:.009f)));
                // The vent warms the glass directly, before the whole cabin warms. A cold
                // pane can still frost briefly; once warm, even level 1 wins over accumulation.
                float ventilation=powered && c.heat>0 && c.fan>0?1+.25f*(c.heat+c.fan-2):0;
                c.windshieldHeat=Mathf.MoveTowards(c.windshieldHeat,ventilation,dt*(ventilation>0?.12f:.055f));
                float warmth=Mathf.Clamp01((c.windshieldHeat-.54f)/.46f);
                float growth=c.temperature<-.7f?.004f*(1-warmth):0;
                c.frost=Mathf.Clamp01(c.frost+dt*(growth-warmth*.047f));
                float fall=ActiveSnowfall?.12f:0, melt=warmth*.19f;
                c.outsideSweep=Mathf.Clamp01(c.outsideSweep+dt*(fall-melt));
                c.snow=Mathf.Clamp01(c.snow+dt*(fall-melt-(powered && c.wiper?.55f:0)));
            }
            var own=Climate("loader");
            if(loaderWiper) loaderWiper.localRotation=wiperRest*Quaternion.Euler(0,0,own.wiper&&IgnitionOn("loader")?Mathf.Sin(time*8)*42:0);
            if(camMode!="cab") return;
            var activeClimate=Climate(active);
            if(active=="loader") ApplyCabSnow(loaderGlass,activeClimate,true);
            else ApplyCabSnow(snowGlass,activeClimate,false);
        }
        void ApplyCabSnow(List<(Renderer renderer,int slot,Color outside)> glass,CabClimate state,bool loaderCab)
        {
            foreach(var (renderer,slot,outside) in glass)
            {
                if(!renderer || !loaderCab && !renderer.transform.IsChildOf(active=="salt"?saltTruck.g:blower.g)) continue;
                renderer.GetPropertyBlock(glassProps,slot);
                var wiperBasis=loaderWiper?loaderWiper.parent:null;
                bool swept=loaderCab && wiperBasis;
                var clear=loaderCab?new Color(.63f,.75f,.82f,.042f):outside;
                glassProps.SetColor("_BaseColor",clear);
                glassProps.SetVector("_WinterGlass",new Vector4(state.frost,swept?state.outsideSweep:state.snow,0,0));
                if(swept)
                {
                    Vector3 p=loaderWiper.position, up=wiperBasis.up, right=wiperBasis.right;
                    glassProps.SetVector("_SweepOrigin",new Vector4(p.x,p.y,p.z,Mathf.Max(0,state.outsideSweep-state.snow)*.38f));
                    glassProps.SetVector("_SweepUp",new Vector4(up.x,up.y,up.z,clear.a));
                    glassProps.SetVector("_SweepRight",right);
                }
                renderer.SetPropertyBlock(glassProps,slot);
            }
        }
        internal bool CheckWindshieldDefrost()
        {
            shift.started=true;shift.n=2;shift.clock=250;shift.snowRate=.012f;
            bool ok=ActiveSnowfall;
            float snowTemp=OutdoorTemperature;
            shift.snowRate=0;float dryTemp=OutdoorTemperature;shift.snowRate=.012f;
            ok &= snowTemp>dryTemp+2 && OutdoorTemperatureText.EndsWith(" °C");
            string loaderReading=null;
            foreach(var key in new[]{"loader","salt","blower"})
            {
                active=key; var c=Climate(key);
                c.heat=c.fan=0;c.wiper=false;c.temperature=-12;c.frost=c.snow=c.outsideSweep=c.windshieldHeat=0;
                for(int i=0;i<100;i++)UpdateClimate(.1f);
                float cold=c.frost, fresh=c.snow;
                ClimateAction(1);ClimateAction(2);
                for(int i=0;i<40;i++)UpdateClimate(.1f);
                float warmup=c.frost;
                for(int i=0;i<600;i++)UpdateClimate(.1f);
                float warm=c.frost, layer=key=="loader"?c.outsideSweep:c.snow;
                for(int i=0;i<300;i++)UpdateClimate(.1f);
                float linger=key=="loader"?c.outsideSweep:c.snow;
                if(key=="loader")loaderReading=OccupiedCabTemperatureText;
                ok &= c.temperature>-2 && OccupiedCabTemperatureText==$"{c.temperature:0.0} °C";
                Debug.Log($"TEST windshield {key}: cold 10 s frost {cold:F3}, outside {fresh:F3}; first 4 s defrost {warmup:F3}; sustained frost {warm:F3}, outside {layer:F3} -> {linger:F3}, heat/fan {c.heat}/{c.fan}");
                ok &= cold>.015f && fresh>.5f && warmup>=cold && warm<.015f && layer<.025f && linger<.025f && c.heat==1 && c.fan==1;
            }
            var salt=Climate("salt");salt.temperature=-6.5f;active="salt";
            string saltReading=OccupiedCabTemperatureText;
            ok &= saltReading=="-6.5 °C" && loaderReading!=saltReading;
            if(VILLAGE){walking=true;ok &= OccupiedCabTemperatureText==null;walking=false;}
            Debug.Log($"TEST temperature: dry {dryTemp:F1} vs snow {snowTemp:F1} °C; warmed loader {loaderReading}, cold salt {saltReading}, on-foot omission {ok}");
            return ok;
        }
        void BuildCabClimate()
        {
            if(!SNOW) return;
            BindLoaderWiper();
            foreach(var root in new[]{saltTruck.g,blower.g})
                foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                    for(int i=0;i<renderer.sharedMaterials.Length;i++)
                    {
                        var mat=renderer.sharedMaterials[i];
                        if(mat && mat.name.ToLowerInvariant().Contains("glass") && mat.HasProperty("_BaseColor")) snowGlass.Add((renderer,i,mat.GetColor("_BaseColor")));
                    }
        }
    }
}
