using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace Backlot
{
    public partial class Game
    {
        internal readonly struct Control
        {
            public readonly Key key;
            public readonly string label;
            public readonly bool hold;
            public Control(Key key,string label,bool hold=false){this.key=key;this.label=label;this.hold=hold;}
        }
        readonly HashSet<Key> mousePressedKeys=new(), mouseHeldKeys=new();
        internal void PressMouseControl(Key key)=>mousePressedKeys.Add(key);
        internal void HoldMouseControl(Key key,bool held){if(held) mouseHeldKeys.Add(key);else mouseHeldKeys.Remove(key);}
        internal void ClearMouseControls(){mouseHeldKeys.Clear();mousePressedKeys.Clear();}
        internal bool MouseHolding(Key key)=>mouseHeldKeys.Contains(key);
        internal bool MouseQueued(Key key)=>mousePressedKeys.Contains(key);
        internal void DispatchMouseParity()=>Keys();
        internal string MouseControlState => walking?"walk":resurfacing?"ice":active=="loader"?active+loader.tool:active;
        internal string RinkControlStatus=>resurfacing?(iceWater?"Spolning på":"Spolning av"):"";
        internal List<Control> MouseControls()
        {
            var result=new List<Control>();
            void Keyed(Key key,string label)=>result.Add(new Control(key,label));
            void Hold(Key key,string label)=>result.Add(new Control(key,label,true));
            Hold(Key.W,walking?"Framåt":"Kör framåt"); Hold(Key.S,walking?"Bakåt":"Backa");
            Hold(Key.A,"Vänster"); Hold(Key.D,"Höger");
            if(RinkService)
            {
                Keyed(Key.E,resurfacing?"Kliv av":"Kliv i maskinen");
                if(resurfacing){Keyed(Key.N,"Starta/stäng av motorn");Keyed(Key.B,"Spolning av/på");Keyed(Key.C,"Byt kamera");}
                Keyed(Key.Tab,"Surfplatta"); Keyed(Key.P,"Karta"); Keyed(Key.Escape,"Paus");
                return result;
            }
            Keyed(Key.N,"Starta/stäng av motorn"); Keyed(Key.X,"Byt maskin");
            if(active=="loader")
            {
                Hold(Key.I,"Lyft armen"); Hold(Key.K,"Sänk armen");
                bool plow=IsPlow(loader.tool), blowerTool=loader.tool=="blower";
                Hold(Key.J,plow?"Vinkla plog vänster":blowerTool?"Utkast vänster":"Tilta in");
                Hold(Key.L,plow?"Vinkla plog höger":blowerTool?"Utkast höger":"Tilta ut");
                if(SNOW || PIT || RURAL) Keyed(Key.B,SNOW || PIT?"Byt redskap":"Hantera kon");
                if(VILLAGE) Keyed(Key.E,"Kliv ur vid isbanan");
                if(VILLAGE && loader.tool=="bucket") Keyed(Key.F8,"Lastning vid saltlager");
            }
            if(active=="exc" || active=="harv" || active=="fwd")
            {
                Hold(Key.I,"Lyft kran");Hold(Key.K,"Sänk kran");Hold(Key.Q,"Sväng vänster");Hold(Key.E,"Sväng höger");
                Hold(Key.R,"Öka räckvidd");Hold(Key.F,"Minska räckvidd");
                if(active=="exc"){Hold(Key.J,"Tilta in skopan");Hold(Key.L,"Töm skopan");}
                else Keyed(Key.B,active=="harv"?"Fäll/bearbeta":"Lasta/lossa");
            }
            if(active=="salt" || active=="lorry")
            {
                Keyed(Key.B,"Spridare av/på");
                Hold(Key.J,active=="salt"?"Smalare spridning":"Tunnare lager");
                Hold(Key.L,active=="salt"?"Bredare spridning":"Tjockare lager");
                if(active=="salt") Keyed(Key.F8,"Koppla plog vid plogställ");
                else {Hold(Key.I,"Höj flaket");Hold(Key.K,"Sänk flaket");}
            }
            if(active=="blower") {Keyed(Key.B,"Snöslunga av/på");Hold(Key.J,"Utkast vänster");Hold(Key.L,"Utkast höger");}
            for(int i=0;i<4;i++) Keyed((Key)((int)Key.Digit1+i),$"Växel {i+1}");
            Hold(Key.Z,"Titta vänster");Hold(Key.V,"Titta höger");
            Keyed(Key.U,"Arbetsljus");Keyed(Key.Y,"Rotorljus");
            Keyed(Key.Comma,"Blinka vänster");Keyed(Key.Period,"Blinka höger");Keyed(Key.Slash,"Varningsblinkers");
            Keyed(Key.M,"Radio av/på");Keyed(Key.PageUp,"Byt radiokanal");
            if(SNOW){Keyed(Key.O,"Torkare");Keyed(Key.LeftBracket,"Värme");Keyed(Key.RightBracket,"Fläkt");}
            if(SNOW || PIT) Keyed(Key.H,SNOW?"Avsluta pass":"Skicka iväg/summera");
            if(VILLAGE) Keyed(Key.Tab,"Surfplatta");
            Keyed(Key.F10,"Tanka vid pump");
            Keyed(Key.C,"Byt kamera");Keyed(Key.P,"Karta");Keyed(Key.T,"Nästa klockslag");if(HasSimulationClock) Keyed(Key.F9,"Ändra tidshastighet");Keyed(Key.G,"Materialvy");Keyed(Key.Escape,"Paus");
            return result;
        }
    }
}
