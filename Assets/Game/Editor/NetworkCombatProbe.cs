using System;
using System.Linq;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Transports;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class NetworkCombatProbe
{
    static NetworkProbeScope _scope;
    static CombatActor _target;
    static NetworkProbeScope.ServerTarget _baseline;
    static AbilityId _ability;
    static double _start,_blackoutStart,_blackoutEnd;
    static bool _armed,_outage,_loss,_restored;
    public static string Result {get;private set;}="Not run";
    public static void Begin(AbilityId ability,bool outage=false)
    {
        if(!CombatContract.Known(ability))throw new ArgumentException("Known ability required.");
        if(Mouse.current==null)throw new InvalidOperationException("Mouse device required.");
        _scope=new NetworkProbeScope("combat-"+ability+(outage?"-blackout":""));
        try
        {
            _scope.IsolateInputDevices();
            var target=GameObject.Find(NetworkManager.main.isServer?"Near Target A":"Near Target B");
            _target=target?target.GetComponent<CombatActor>():null;
            if(!_target)throw new InvalidOperationException("Combat probe target is missing.");
        }
        catch { _scope.Dispose();_scope=null;throw; }
        _ability=ability;_outage=outage;_armed=_loss=_restored=false;_blackoutEnd=0;_start=EditorApplication.timeSinceStartup;
        Result="Waiting for authoritative combat baseline";EditorApplication.update+=Feed;
    }
    static void Feed()
    {
        try
        {
            if(!EditorApplication.isPlaying||!_scope.OwnsSamePawn||!_target){Finish("FAIL session/ownership ended");return;}
            double now=EditorApplication.timeSinceStartup;
            var server=_scope.ReadServer();
            if(!_armed)
            {
                var target=server?.targets?.FirstOrDefault(t=>t.id==_target.ObjectId);
                if(target==null||target.health<=0||server.phase!=CastPhase.Ready)
                {if(now-_start>8)Finish("FAIL baseline/target not ready");return;}
                if(!Application.isFocused){if(now-_start>8)Finish("FAIL application not focused");return;}
                _baseline=target;_start=now;_armed=true;Result="Running "+_ability;
            }
            double elapsed=now-_start;
            if(!Application.isFocused&&elapsed>.2){Finish("FAIL application focus lost");return;}
            double press=_ability==AbilityId.Strike?2.0:.5;
            bool hold=elapsed>=press&&elapsed<press+(_ability==AbilityId.Charge?1.1:_ability==AbilityId.Channel?(_outage?3.0:.65):.12);
            var keyboard=new KeyboardState();
            if(elapsed>.1&&elapsed<.23&&CombatContract.Primary(_ability))keyboard=new KeyboardState((Key)((int)Key.Digit1+(int)_ability-1));
            else if(_ability==AbilityId.Strike&&elapsed>.25&&elapsed<1.8)
            {
                Vector3 d=_target.transform.position-CapsuleMotor.Local.transform.position;d.y=0;
                if(d.magnitude>1.9f)
                {
                    Vector3 forward=Camera.main.transform.forward;forward.y=0;forward.Normalize();Vector3 right=Vector3.Cross(Vector3.up,forward);
                    var keys=new System.Collections.Generic.List<Key>{Key.LeftShift};
                    float f=Vector3.Dot(d.normalized,forward),r=Vector3.Dot(d.normalized,right);
                    if(Mathf.Abs(f)>.25f)keys.Add(f>0?Key.W:Key.S);if(Mathf.Abs(r)>.25f)keys.Add(r>0?Key.D:Key.A);
                    keyboard=new KeyboardState(keys.ToArray());
                }
            }
            InputSystem.QueueStateEvent(Keyboard.current,keyboard);
            var point=Camera.main.WorldToScreenPoint(_target.transform.position);
            var mouse=new MouseState {position=new Vector2(point.x,point.y)};
            if(hold)mouse=mouse.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(Mouse.current,mouse);
            if(_outage&&!_loss&&elapsed>press+.22)
            {var loss=NetworkSimulation.@default;loss.simulatePacketLoss=true;loss.packetLossChance=100;_scope.SetSimulation(loss);_blackoutStart=now;_loss=true;}
            if(_loss&&!_restored&&now-_blackoutStart>=2.4){_scope.RestoreSimulation();_blackoutEnd=now;_restored=true;}
            if(elapsed<(_outage?4.2:3.0))return;
            server=_scope.ReadServer();if(server==null)return;
            var victim=server.targets?.FirstOrDefault(t=>t.id==_target.ObjectId);
            var local=CapsuleMotor.Local.Snapshot.combat;
            uint castDelta=server.casts-_scope.Baseline.casts;
            uint damage=victim==null?0:victim.received-_baseline.received;
            int expected=_ability==AbilityId.Charge?40:CombatContract.Get(_ability).damage;
            expected=Mathf.Min(expected,_baseline.health+_baseline.shield);
            bool damagePass=
                _ability==AbilityId.Channel?damage>0&&server.pulses>_scope.Baseline.pulses:damage==(uint)expected;
            bool pass=castDelta==1&&local.activations==server.casts&&damagePass&&
                Vector3.Distance(CapsuleMotor.Local.transform.position,server.position)<.05f&&(!_outage||_restored&&server.phase!=CastPhase.Channel);
            if(pass||elapsed>7)Finish($"{(pass?"PASS":"FAIL")} {_ability}: server casts={castDelta}, target damage={damage}, pulses={server.pulses-_scope.Baseline.pulses}, local/server casts={local.activations}/{server.casts}, phase={server.phase}");
        }
        catch(Exception e){Finish("FAIL "+e);}
    }
    static void Finish(string result)
    {
        EditorApplication.update-=Feed;Result=result;
        _scope?.Finish(result,_loss?(float)((_restored?_blackoutEnd:EditorApplication.timeSinceStartup)-_blackoutStart):0);_scope=null;
    }
}
