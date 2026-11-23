using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        void MountExtraCabKeys(string machine, Transform panel,bool mounted)
        {
            void Button(float x,float y,string label,System.Action action,System.Func<bool> state)
            {
                var material=new Material(Mats.Std(0x304147));
                var key=Kit.Box(mounted?.056f:.027f,mounted?.031f:.024f,.011f,material,x,y,.017f,panel,false);
                var tex=TextTex.Sign(new[]{new TextTex.Line(label,170,.50f)},1,1,bg:0x304147,ink:0xe6eef4,border:false);
                Kit.Mesh(new MB().Plane(mounted?.052f:.023f,mounted?.026f:.020f).Mesh("Cab control legend"),Mats.Std(0xffffff,tex:tex,twoSided:true),key,0,0,.006f,false);
                // Smaller caps retain separate hitboxes even in a compact switch bank.
                key.localScale=Vector3.one*(mounted?1:.65f);
                cabKeys[machine].Add((key,material,action,state));
            }
            bool Signal(int mode)=>signals.TryGetValue(machine,out var s) && s.mode==mode && IgnitionOn(machine) && ((int)(time*2.8f)&1)==0;
            float lower=mounted?-.025f:.058f, upper=mounted?.025f:.090f, gap=mounted?.066f:.04f;
            Button(-gap,lower,"‹",()=>SetSignal(-1),()=>Signal(-1));
            Button(0,lower,"△",()=>SetSignal(2),()=>Signal(2));
            Button(gap,lower,"›",()=>SetSignal(1),()=>Signal(1));
            if(!SNOW) return;
            Button(-gap,upper,mounted?"TORK":"T",()=>ClimateAction(0),()=>Climate(machine).wiper && IgnitionOn(machine));
            Button(0,upper,mounted?"VÄRME":"V",()=>ClimateAction(1),()=>Climate(machine).heat>0 && IgnitionOn(machine));
            Button(gap,upper,mounted?"FLÄKT":"F",()=>ClimateAction(2),()=>Climate(machine).fan>0 && IgnitionOn(machine));
        }
    }
}
