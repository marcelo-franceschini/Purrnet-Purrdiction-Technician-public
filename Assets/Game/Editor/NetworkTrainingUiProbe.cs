using System;
using System.Collections.Generic;
using System.Linq;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton=UnityEngine.InputSystem.LowLevel.MouseButton;

// Real UI pointer events + keyboard samples, ordinary owner upload, independent server observations.
public static class NetworkTrainingUiProbe
{
    static NetworkProbeScope _scope;
    static SessionOverlay _hud;
    static CombatActor _target;
    static double _began,_armed,_focusAt;
    static uint _received;
    static readonly HashSet<int> Checked=new HashSet<int>();
    public static string Result{get;private set;}="Not run";
    public static void Begin()
    {
        if(!EditorApplication.isPlaying||!CapsuleMotor.Local)throw new InvalidOperationException("Connect an owner first.");
        _hud=UnityEngine.Object.FindAnyObjectByType<SessionOverlay>();
        if(!_hud||_hud.Root==null)throw new InvalidOperationException("Rendered HUD required.");
        _scope=new NetworkProbeScope("training-ui-pointer-keyboard");
        try
        {
            _scope.IsolateInputDevices();
            _target=GameObject.Find(NetworkManager.main.isServer?"Near Target A":"Near Target B").GetComponent<CombatActor>();
        }
        catch
        {
            _scope.Dispose();
            _scope=null;
            throw;
        }
        Checked.Clear();
        _armed=_focusAt=0;
        _began=EditorApplication.timeSinceStartup;
        Result="Waiting for fresh server baseline";
        EditorApplication.update+=Feed;
    }
    static Vector2 Point(string name)
    {
        var root=_hud.Root;
        var point=root.Q(name).worldBound.center;
        float scale=Screen.width/root.worldBound.width;
        return new Vector2(point.x*scale,Screen.height-point.y*scale);
    }
    static Vector2 Choice(string text)
    {
        var menu=_hud.Root.panel.visualTree.Q(className:"unity-base-dropdown");
        var label=menu?.Query<Label>().ToList().FirstOrDefault(item=>item.text==text);
        if(label==null)return Point("abilities");
        var point=label.worldBound.center;
        float scale=Screen.width/_hud.Root.worldBound.width;
        return new Vector2(point.x*scale,Screen.height-point.y*scale);
    }
    static void Feed()
    {
        try
        {
            double now=EditorApplication.timeSinceStartup;
            if(!EditorApplication.isPlaying||!_scope.OwnsSamePawn)
            {
                Finish("FAIL session/owner ended");
                return;
            }
            var server=_scope.ReadServer();
            if(_armed==0)
            {
                if(server==null||!Application.isFocused||server.phase!=CastPhase.Ready)
                {
                    _focusAt=0;
                    if(now-_began>8)Finish("FAIL baseline/focus");
                    return;
                }
                if(_focusAt==0)_focusAt=now;
                if(now-_focusAt<.75)return;
                var target=server.targets.First(t=>t.id==_target.ObjectId);
                if(target.health<40)
                {
                    Finish("FAIL fresh target health required");
                    return;
                }
                _received=target.received;
                _armed=now;
            }
            if(!Application.isFocused&&now-_armed>.2)
            {
                Finish("FAIL application focus lost");
                return;
            }
            double t=now-_armed;
            Result="Running UI input segment "+t.ToString("0.0");
            var keys=new KeyboardState();
            var mouse=new MouseState();
            var world=GameCamera.Main.WorldToScreenPoint(_target.transform.position);
            mouse.position=new Vector2(world.x,world.y);
            if(t>.5&&t<.65)
            {
                mouse.position=Point("abilities");
                mouse=mouse.WithButton(MouseButton.Left);
            }
            if(t>=.65&&t<.8)mouse.position=Choice("Precision ray");
            if(t>=.8&&t<.95)
            {
                mouse.position=Choice("Precision ray");
                mouse=mouse.WithButton(MouseButton.Left);
            }
            if(t>=.95&&t<1.1)mouse.position=Choice("Precision ray");
            if(t>1.5&&t<1.65)
            {
                mouse.position=Point("abilities");
                mouse=mouse.WithButton(MouseButton.Left);
            }
            if(t>=1.65&&t<1.8)mouse.position=Choice("Charged orb");
            if(t>=1.8&&t<1.95)
            {
                mouse.position=Choice("Charged orb");
                mouse=mouse.WithButton(MouseButton.Left);
            }
            if(t>=1.95&&t<2.1)mouse=mouse.WithButton(MouseButton.Left); // Drag out while holding.
            if(t>=2.1&&t<2.18)keys=new KeyboardState(Key.Escape); // Dismiss the intentionally unselected drag menu.
            if(t>2.2&&t<2.35)keys=new KeyboardState(Key.Digit2);
            if(t>3&&t<3.15)mouse=mouse.WithButton(MouseButton.Left);
            if(t>4.5&&t<4.65)keys=new KeyboardState(Key.H);
            if(t>4.8&&t<5.2)
            {
                keys=new KeyboardState(Key.W,Key.Space,Key.LeftCtrl);
                mouse=mouse.WithButton(MouseButton.Left);
            }
            if(t>5.3&&t<5.45)
            {
                keys=new KeyboardState(Key.Escape);
                mouse=mouse.WithButton(MouseButton.Left);
            }
            if(t>=5.45&&t<5.7)mouse=mouse.WithButton(MouseButton.Left);
            if(t>6.2&&t<6.35)mouse=mouse.WithButton(MouseButton.Right);
            if(t>7.4&&t<7.55)keys=new KeyboardState(Key.Digit6);
            if(t>8&&t<8.8)mouse=mouse.WithButton(MouseButton.Left);
            if(t>8.5&&t<8.65)keys=new KeyboardState(Key.Digit2);
            InputSystem.QueueStateEvent(Keyboard.current,keys);
            InputSystem.QueueStateEvent(Mouse.current,mouse);
            if(server==null)return;
            uint casts=server.casts-_scope.Baseline.casts;
            void Check(int id,bool pass,string message)
            {
                if(Checked.Contains(id))return;
                if(!pass)throw new InvalidOperationException(message);
                Checked.Add(id);
            }
            if(t>1.2)Check(1,casts==0&&server.equipped==AbilityId.Ray&&server.equippedDefinition==AbilityDefinitionId.PrecisionRay,
                "Dropdown click did not equip Precision ray alone: casts="+casts+", equipped="+server.equippedDefinition);
            if(t>2.1)Check(2,casts==0,"Dragging from UI fired into world");
            if(t>4.1)Check(3,casts==1&&server.targets.First(a=>a.id==_target.ObjectId).received-_received==15,
                "LMB Bolt did not apply exactly15 damage after selection");
            if(t>5.9)Check(4,casts==1&&server.jumps==_scope.Baseline.jumps&&server.dashes==_scope.Baseline.dashes&&Vector3.Distance(server.position,_scope
                .Baseline.position)<.05f,"Help/focus capture leaked movement or attack");
            if(t>7.1)Check(5,casts==1&&server.shield==30,"RMB changed casts or passive shield");
            if(t>9.5)
            {
                Check(6,casts==2&&server.equipped==AbilityId.Bolt&&server.phase==CastPhase.Ready,"Charge switch did not cancel without a new primary");
                Check(7,server.targets.First(a=>a.id==_target.ObjectId).received-_received==15,"Charge switch/release caused extra damage");
                Check(8,UnityEngine.Object.FindObjectsByType<UIDocument>().Length==1&&CapsuleMotor.Local.Snapshot.combat.equipped==server.equipped&&
                    Vector3.Distance(CapsuleMotor.Local.transform.position,server.position)<.05f,"HUD ownership/state did not settle");
                Finish("PASS ability dropdown selection without fire; drag capture; LMB Bolt15; modal help movement/attack capture; RMB inert; passive " +
                    "shield30; charge switch cancellation; one HUD and settled authoritative equipment/pose");
            }
        }
        catch(Exception error)
        {
            Finish("FAIL "+error);
        }
    }
    static void Finish(string message)
    {
        EditorApplication.update-=Feed;
        Result=message;
        _scope?.Finish(message);
        _scope=null;
    }
}
