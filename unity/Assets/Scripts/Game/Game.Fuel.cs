using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        readonly Dictionary<string,float> fuel=new();
        Transform fuelPump;
        float Fuel(string key)=>fuel.TryGetValue(key,out float v)?v:1;
        bool fuelDepleted => Fuel(active)<=0;
        void BuildFuelService()
        {
            var p=VILLAGE?new Vector2(133,15):SNOW?new Vector2(62,143):FOREST?new Vector2(64,129):RURAL?new Vector2(46,-27):new Vector2(-14,29);
            fuelPump=VILLAGE ? U.Node("Macken pump service",world) : Models.Instance("service_pump");
            if(!fuelPump) return;
            fuelPump.SetParent(world,false);
            fuelPump.position=new Vector3(p.x,heightAt(p.x,p.y),p.y);
        }
        void UpdateFuel(float dt)
        {
            if(RinkService || !IgnitionOn(active) || testEngines) return;
            fuel[active]=Mathf.Max(0,Fuel(active)-dt*(.000022f+Mathf.Abs(Me().v)*.000021f));
            if(fuel[active]<=0) ToggleIgnition();
        }
        void RefuelPrompt()
        {
            var m=Me();
            if(!fuelPump || Vector2.Distance(new Vector2(m.x,m.z),new Vector2(fuelPump.position.x,fuelPump.position.z))>7 || Mathf.Abs(m.v)>.25f)
            {Toast("Stanna vid pumpen");return;}
            string key=active; float price=FuelPrice(key);
            if(price<=0) {Toast("Tanken är full");return;}
            Hud.I.Panel("refuel","Tanka",new[]{$"Fyll tanken · {kr(price)}"},null,("Tanka",()=>{
                if(!BuyFuel(key)) Toast("Inte tillräckligt med pengar");
            },true),("Avbryt",()=>{},false));
        }
        float FuelPrice(string key)=>Mathf.Ceil((1-Fuel(key))*850);
        bool BuyFuel(string key)
        {
            float price=FuelPrice(key);
            var p=Profile.Load();
            if(price<=0 || p.wallet<price) return false;
            p.wallet-=price; Profile.Write(p); fuel[key]=1; Save.Write(this);
            return true;
        }
        void SaveFuel(SaveCore c)
        {
            var keys=new List<string>(fuel.Keys);c.fuelKeys=keys.ToArray();c.fuelValues=keys.ConvertAll(k=>fuel[k]).ToArray();
        }
        void RestoreFuel(SaveCore c)
        {
            if(c.fuelKeys==null || c.fuelValues==null) return;
            for(int i=0;i<Mathf.Min(c.fuelKeys.Length,c.fuelValues.Length);i++) if(c.fuelKeys[i]!=null) fuel[c.fuelKeys[i]]=Mathf.Clamp01(c.fuelValues[i]);
        }
    }
}
