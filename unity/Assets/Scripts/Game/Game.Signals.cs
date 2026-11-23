using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        sealed class SignalSet
        {
            public Material left,right;
            public int mode;
        }
        readonly Dictionary<string,SignalSet> signals=new();
        void AddSignals(string key,Transform body,float width,float height,float front,float rear)
        {
            var a=new SignalSet {left=new Material(Mats.Std(0xbd782b)),right=new Material(Mats.Std(0xbd782b))}; signals[key]=a;
            if(key=="salt")
            {
                var housing=Mats.Std(0x25292c);
                for(int side=-1;side<=1;side+=2)
                {
                    var lens=side>0?a.left:a.right;
                    Kit.Box(.208f,.078f,.048f,housing,side*.88f,1.38f,4.550f,body,false);
                    Kit.Box(.178f,.056f,.014f,lens,side*.88f,1.38f,4.580f,body,false);
                    // The lower carrier spans the attached rear lamp housings.
                    Kit.Box(.64f,.11f,.21f,housing,side*.63f,1.31f,-3.41f,body,false);
                    Kit.Box(.118f,.070f,.016f,lens,side*.94f,1.31f,-3.523f,body,false);
                }
                return;
            }
            for(int side=-1;side<=1;side+=2)
                foreach(float end in new[]{front,rear}) Kit.Box(.115f,.08f,.045f,side>0?a.left:a.right,side*width,height,end,body,false);
        }
        void SetSignal(int mode)
        {
            if(IgnitionOn(active) && signals.TryGetValue(active,out var a)) a.mode=a.mode==mode?0:mode;
        }
        bool Signaling=>signals.TryGetValue(active,out var a) && a.mode!=0 && IgnitionOn(active);
        void TickSignals()
        {
            bool flash=((int)(time*2.8f)&1)==0;
            foreach(var e in signals)
            {
                bool on=IgnitionOn(e.Key) && flash; var a=e.Value;
                var color=new Color(2.1f,.66f,.041f);
                a.left.SetColor("_Emission",on && (a.mode==-1 || a.mode==2)?color:Color.black);
                a.right.SetColor("_Emission",on && (a.mode==1 || a.mode==2)?color:Color.black);
            }
        }
    }
}
