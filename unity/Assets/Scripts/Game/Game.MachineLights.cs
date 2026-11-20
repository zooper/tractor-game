using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        sealed class MachineLights
        {
            public Light front, rear, sweep;
            public Transform rotor;
            public Renderer lens;
            public bool work = true, beacon = true;
            public readonly List<(Renderer renderer,int slot,Color emission)> lamps = new();
            public bool refresh = true;
        }
        readonly Dictionary<string,MachineLights> machineLights = new();
        readonly MaterialPropertyBlock lightProps = new();
        Material beaconBody, beaconLens;

        void BuildMachineLights()
        {
            beaconBody = Mats.Std(0x222b31,.55f);
            beaconLens = Mats.Std(0xe17b16,.37f);
            AddMachineLights("loader",loader.g,0,3.03f,.30f,-2.69f,2.87f,0,3.40f,-.42f,28);
            if (!SNOW) AddMachineLights("exc",exc.house,.68f,2.47f,1.02f,-2.17f,1.02f,.70f,2.69f,.31f,24);
            if (SNOW)
            {
                AddMachineLights("salt",saltTruck.g,0,1.40f,4.54f,-3.9f,2.06f,0,3.25f,2.56f,32);
                AddMachineLights("blower",blower.g,0,2.15f,.74f,-1.65f,1.22f,0,2.54f,.05f,19);
            }
            if (RURAL) AddMachineLights("lorry",lorry.g,0,1.56f,3.55f,-4.25f,2.37f,0,3.28f,2.55f,32);
            if (FOREST)
            {
                AddMachineLights("harv",harv.g,0,3.62f,1.81f,-4.71f,2.61f,0,4.02f,.32f,29);
                AddMachineLights("fwd",fwd.g,0,3.17f,2.60f,-5.58f,2.54f,0,3.60f,1.95f,29);
            }
            UpdateMachineLights();
        }

        void AddMachineLights(string key,Transform parent,float x,float frontY,float frontZ,float rearZ,float rearY,
            float bx,float by,float bz,float range)
        {
            var rig = new MachineLights(); machineLights.Add(key,rig);
            Light Spot(string name,Transform root,Vector3 position,Quaternion aim,float reach,float angle,Color color)
            {
                var node=U.Node(name,root,position.x,position.y,position.z);
                node.localRotation=aim;
                var light=node.gameObject.AddComponent<Light>();
                light.type=LightType.Spot; light.range=reach; light.spotAngle=angle;
                light.innerSpotAngle=angle*.58f; light.color=color; light.shadows=LightShadows.None;
                return light;
            }
            rig.front=Spot("Front work lights",parent,new Vector3(x,frontY,frontZ),Rx(.21f),range,69,Hex(0xffefd8));
            rig.rear=Spot("Rear work lights",parent,new Vector3(x,rearY,rearZ),Ry(Mathf.PI)*Rx(.30f),range*.62f,79,Hex(0xffebd6));
            foreach (var r in parent.GetComponentsInChildren<Renderer>(true))
            {
                var materials=r.sharedMaterials;
                for (int i=0;i<materials.Length;i++)
                {
                    var m=materials[i]; if (!m || !m.HasProperty("_Emission")) continue;
                    string n=m.name.ToLowerInvariant();
                    if (n.Contains("beacon") || n.StartsWith("light_marker")) continue;
                    if (n.StartsWith("light_front") || n.StartsWith("lamp_work") || n.StartsWith("light_rear"))
                        rig.lamps.Add((r,i,m.GetColor("_Emission")));
                }
            }
            var mount=U.Node("Amber warning beacon",parent,bx,by,bz);
            var foot=Kit.Cyl(.104f,.035f,beaconBody,mount,'y',18);
            foot.localPosition=new Vector3(0,-.009f,0);
            var lens=Kit.Cyl(.085f,.101f,beaconLens,mount,'y',20,.074f);
            lens.localPosition=new Vector3(0,.055f,0); rig.lens=lens.GetComponent<Renderer>();
            rig.rotor=U.Node("Rotating reflector",mount,0,.058f,0);
            rig.sweep=Spot("Amber sweep",rig.rotor,new Vector3(0,0,.10f),Rx(.26f),11,92,Hex(0xffa326));
        }

        void ToggleMachineLight(bool beacon)
        {
            if (!machineLights.TryGetValue(active,out var r)) return;
            if (beacon) { r.beacon=!r.beacon; Toast(r.beacon?"Rotorljus på":"Rotorljus av",1.15f); }
            else { r.work=!r.work; r.refresh=true; Toast(r.work?"Arbetsljus på":"Arbetsljus av",1.15f); }
            UpdateMachineLights();
        }

        void UpdateMachineLights()
        {
            var preset=TIMES[timeIdx];
            foreach (var entry in machineLights)
            {
                var r=entry.Value;
                // Up to three real lights on the driven machine; parked vehicles don't compete for URP's light slots.
                bool driven=entry.Key==active;
                r.front.enabled=r.rear.enabled=driven && r.work;
                r.front.intensity=18+85*preset.head;
                r.rear.intensity=8+36*preset.head;
                r.sweep.enabled=driven && r.beacon;
                r.sweep.intensity=3+15*preset.bea;
                float angle=time*8.4f;
                r.rotor.localRotation=Ry(angle);
                float towards=cam ? Vector3.Dot(r.rotor.forward,(cam.transform.position-r.rotor.position).normalized) : 0;
                float pulse=Mathf.Pow(Mathf.Clamp01(towards),5);
                r.lens.GetPropertyBlock(lightProps);
                lightProps.SetColor("_Emission",r.beacon?Hex(0xff8c19).linear*(.38f+4.3f*pulse):Color.black);
                r.lens.SetPropertyBlock(lightProps);
                if (!r.refresh) continue;
                foreach (var (renderer,slot,emission) in r.lamps)
                {
                    renderer.GetPropertyBlock(lightProps,slot);
                    lightProps.SetColor("_Emission",r.work?emission:Color.black);
                    renderer.SetPropertyBlock(lightProps,slot);
                }
                r.refresh=false;
            }
        }

        internal bool CheckMachineLights(bool work,bool beacon) => machineLights.TryGetValue(active,out var r) &&
            r.front.enabled==work && r.rear.enabled==work && r.sweep.enabled==beacon && r.front.intensity>20;
        internal Quaternion ActiveBeaconRotation => machineLights[active].rotor.localRotation;
        internal void TestToggleLight(bool beacon) => ToggleMachineLight(beacon);
    }
}
