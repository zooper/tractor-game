using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using System.Collections.Generic;

namespace Backlot
{
    public partial class Hud
    {
        VisualElement controlDock, controlGrid;
        Label controlStatus;
        string controlState;
        bool controlsExpanded;
        readonly Dictionary<Key,VisualElement> controlButtons=new();
        internal void UpdateMouseControls(Game g)
        {
            if(controlDock==null)
            {
                controlDock=Box(hud); Abs(controlDock,16,52); controlDock.style.width=355;
                controlDock.pickingMode=PickingMode.Ignore;
                var toggle=Btn("Musreglage",()=>{controlsExpanded=!controlsExpanded;g.ClearMouseControls();},false,controlDock);
                toggle.style.alignSelf=Align.FlexStart;
                controlStatus=L("",Bold,14,Ink,controlDock);
                controlGrid=Box(controlDock,FlexDirection.Row); controlGrid.style.flexWrap=Wrap.Wrap;
                controlGrid.style.backgroundColor=PanelBg; Pad(controlGrid,4,4); Round(controlGrid,5);
            }
            var state=g.MouseControlState;
            if(state!=controlState)
            {
                controlState=state;g.ClearMouseControls();controlGrid.Clear();controlButtons.Clear();
                if(g.RinkService) controlsExpanded=true;
                // One pointer can drive and steer together via the two corner controls.
                foreach(var c in g.MouseControls())
                {
                    string shortcut=c.key>=Key.Digit1 && c.key<=Key.Digit9?((int)c.key-(int)Key.Digit1+1).ToString():c.key switch
                    { Key.Comma=>",",Key.Period=>".",Key.Slash=>"/",Key.LeftBracket=>"[",Key.RightBracket=>"]",Key.Escape=>"Esc",Key.PageUp=>"Page Up",_=>c.key.ToString() };
                    var button=Btn($"{c.label}  ·  {shortcut}",()=>{},false,controlGrid);
                    button.focusable=false;
                    button.style.width=171;button.style.height=25;button.style.marginTop=2;button.style.marginRight=2;
                    button.style.fontSize=13;button.style.letterSpacing=0;Pad(button,0,3);
                    int down=-1;
                    void Release(int pointer)
                    {
                        if(down==pointer){down=-1;g.HoldMouseControl(c.key,false);button.RemoveFromClassList("held");button.style.backgroundColor=default;}
                    }
                    button.RegisterCallback<PointerDownEvent>(e=>{
                        if(e.button!=0 || down!=-1) return;
                        down=e.pointerId;button.CapturePointer(down);
                        if(c.hold) g.HoldMouseControl(c.key,true);
                        button.style.backgroundColor=new Color(.38f,.31f,.17f);
                        e.StopImmediatePropagation();
                    },TrickleDown.TrickleDown);
                    button.RegisterCallback<PointerUpEvent>(e=>{
                        if(down!=e.pointerId) return;
                        if(!c.hold && button.worldBound.Contains(e.position)) g.PressMouseControl(c.key);
                        Release(e.pointerId);button.ReleasePointer(e.pointerId);e.StopImmediatePropagation();
                    },TrickleDown.TrickleDown);
                    button.RegisterCallback<PointerCaptureOutEvent>(e=>Release(e.pointerId));
                    controlButtons[c.key]=button;
                }
                foreach(var side in new[]{(-1,Key.A,"vänster"),(1,Key.D,"höger")})
                {
                    var b=Btn($"Framåt {side.Item3}",()=>{},false,controlGrid);
                    b.focusable=false;b.style.width=171;b.style.height=25;b.style.marginTop=2;b.style.marginRight=2;
                    b.style.fontSize=13;b.style.letterSpacing=0;Pad(b,0,3);
                    void Release(int id)
                    {
                        g.HoldMouseControl(Key.W,false);g.HoldMouseControl(side.Item2,false);
                        if(b.HasPointerCapture(id)) b.ReleasePointer(id);
                    }
                    b.RegisterCallback<PointerDownEvent>(e=>{if(e.button!=0)return;b.CapturePointer(e.pointerId);g.HoldMouseControl(Key.W,true);g.HoldMouseControl(side.Item2,true);e.StopImmediatePropagation();},TrickleDown.TrickleDown);
                    b.RegisterCallback<PointerUpEvent>(e=>{Release(e.pointerId);e.StopImmediatePropagation();},TrickleDown.TrickleDown);
                    b.RegisterCallback<PointerCaptureOutEvent>(e=>Release(e.pointerId));
                }
            }
            controlStatus.text=g.RinkControlStatus;
            controlStatus.style.display=g.RinkControlStatus.Length>0?DisplayStyle.Flex:DisplayStyle.None;
            controlGrid.style.display=controlsExpanded?DisplayStyle.Flex:DisplayStyle.None;
            controlDock.style.display=Blocking?DisplayStyle.None:DisplayStyle.Flex;
            if(Blocking || !Application.isFocused && !Boot.Flag("-autotest")) g.ClearMouseControls();
        }
        internal bool OverMouseControls(Vector2 point)
        {
            if(controlDock==null || controlDock.resolvedStyle.display==DisplayStyle.None) return false;
            var panelPoint=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(point.x,Screen.height-point.y));
            return controlDock.worldBound.Contains(panelPoint);
        }
        internal VisualElement MouseControlButton(Key key)=>controlButtons.TryGetValue(key,out var b)?b:null;
        internal void ExpandMouseControls()=>controlsExpanded=true;
        internal bool SendControlPointer(Key key,bool pressed)
        {
            var b=MouseControlButton(key);
            if(b==null || b.worldBound.width<1) return false;
            var p=b.worldBound.center;
            var ev=new Event{type=pressed?EventType.MouseDown:EventType.MouseUp,button=0,mousePosition=p};
            if(pressed){using var e=PointerDownEvent.GetPooled(ev);e.target=b;b.SendEvent(e);}
            else {using var e=PointerUpEvent.GetPooled(ev);e.target=b;b.SendEvent(e);}
            return true;
        }
        void ResetMouseControls()
        {
            controlDock?.RemoveFromHierarchy(); controlDock=null;controlState=null;controlsExpanded=false;controlButtons.Clear();
        }
    }
}
