using System;
using System.Linq;
using System.IO;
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
    static AbilityDefinitionId _definition;
    static double _start,_blackoutStart,_blackoutEnd;
    static bool _armed,_outage,_loss,_restored,_selectionReady,_positionReady;
    static float _attackDistance;
    static CapsuleInputReader _reader;
    static CombatInputCapture.CaptureDiagnostics _inputBaseline;
    static InputPulse _pulse;
    static StreamWriter _inputTrace;
    static int _traceFrame,_traceSamples;
    public static string InputTracePath {get;private set;}
    public static int InputTraceDrops {get;private set;}
    public static bool Busy => _scope != null;
    public static string RunId {get;private set;}
    public static string ReceiptPath {get;private set;}
    static float _holdOverride;
    public static string Result {get;private set;}="Not run";
    // One synthetic gesture. A delayed callback starts the pulse late rather
    // than skipping it. Release requires proof that capture created its Press.
    internal sealed class InputPulse
    {
        readonly double _hold;
        public bool Started,Released,TimedOut;
        public double StartedAt;
        public InputPulse(double hold)
        {
            _hold=hold;
        }
        public bool Sample(double elapsed,bool captured)
        {
            if(Released||TimedOut)return false;
            if(!Started)
            {
                if(elapsed<.5)return false;
                Started=true;
                StartedAt=elapsed;
            }
            if(!captured&&elapsed-StartedAt>=1)
            {
                TimedOut=true;
                return false;
            }
            if(captured&&elapsed-StartedAt>=_hold)
            {
                Released=true;
                return false;
            }
            return true;
        }
    }
    [Serializable] sealed class InputTraceSample
    {
        public string utc,stage,runId,result;
        public int frame,samples,drops;
        public bool terminal,focused,left,keyboardBlocked,pointerBlocked,serverFresh;
        public CombatInputCapture.CaptureDiagnostics local;
        public uint serverConsumed,serverRejections,serverCasts;
        public CombatFailure serverFailure;
    }
    public static void Begin(AbilityId ability,bool outage=false)
    {
        if(Busy||NetworkProbeScope.Busy)throw new InvalidOperationException("Wait for the active probe to finish before starting another.");
        if(!CombatContract.Known(ability))throw new ArgumentException("Known ability required.");
        if(Mouse.current==null)throw new InvalidOperationException("Mouse device required.");
        _scope=new NetworkProbeScope("combat-"+ability+(outage?"-blackout":""));
        RunId=_scope.Id;
        ReceiptPath=_scope.ResultPath;
        try
        {
            _scope.IsolateInputDevices();
            var target=GameObject.Find(NetworkManager.main.isServer?"Near Target A":"Near Target B");
            _target=target?target.GetComponent<CombatActor>():null;
            if(!_target)throw new InvalidOperationException("Combat probe target is missing.");
            _reader=CapsuleMotor.Local.GetComponent<CapsuleInputReader>();
            InputTracePath=ReceiptPath.Replace(".result.json",".input.jsonl");
            _inputTrace=new StreamWriter(new FileStream(InputTracePath,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
            _traceFrame=-1;
            _traceSamples=0;
            InputTraceDrops=0;
            _pulse=null;
        }
        catch
        {
            _scope.Dispose();
            _scope=null;
            throw;
        }
        _ability=ability;
        _outage=outage;
        _armed=_loss=_restored=_selectionReady=_positionReady=false;
        _attackDistance=0;
        _holdOverride=-1;
        _blackoutEnd=0;
        _start=EditorApplication.timeSinceStartup;
        _definition=AbilityDefinitionId.None;
        Result="Waiting for authoritative combat baseline";
        EditorApplication.update-=Feed;
        EditorApplication.update+=Feed;
    }
    public static void BeginDefinition(AbilityDefinitionId definition,float holdSeconds=-1)
    {
        var d=AbilityDefinitions.Get(definition);
        Begin(d.spec.id);
        _definition=definition;
        _holdOverride=holdSeconds;
    }
    // Independent expectation from measured authoritative charge duration, not
    // wall-clock holdSeconds or the implementation's pendingDamage payload.
    internal static int ExpectedChargedDamage(int maximumDamage,ulong chargeTicks)
    {
        if(chargeTicks<CombatContract.MinChargeTicks)return 0;
        float fraction=Mathf.Clamp01((chargeTicks-CombatContract.MinChargeTicks)/(float)(CombatContract.MaxChargeTicks-CombatContract.MinChargeTicks));
        return Mathf.RoundToInt(Mathf.Lerp(10,maximumDamage,fraction));
    }
    internal static float ProbeApproachDistance(AbilityDefinition selected)
        =>selected.key==AbilityDefinitionId.ConeBreath?Mathf.Min(4f,selected.spec.range*.75f):Mathf.Min(1.25f,selected.spec.range*.7f);
    static void Feed()
    {
        try
        {
            if(!EditorApplication.isPlaying||!_scope.OwnsSamePawn||!_target)
            {
                Finish("FAIL session/ownership ended");
                return;
            }
            double now=EditorApplication.timeSinceStartup;
            var server=_scope.ReadServer();
            TraceInput("sample",server);
            if(!_armed)
            {
                var target=server?.targets?.FirstOrDefault(t=>t.id==_target.ObjectId);
                if(target==null||target.health<=0||server.phase!=CastPhase.Ready)
                {
                    if(now-_start>8)Finish("FAIL baseline/target not ready");
                    return;
                }
                if(!Application.isFocused)
                {
                    if(now-_start>8)Finish("FAIL application not focused");
                    return;
                }
                _baseline=target;
                _start=now;
                _armed=true;
                Result="Running "+_ability;
            }
            double elapsed=now-_start;
            if(!Application.isFocused&&elapsed>.2)
            {
                Finish("FAIL application focus lost");
                return;
            }
            // The host's observation file can briefly be stale between Editor
            // updates. Wait for the next server sample instead of dereferencing
            // a null snapshot while selection is being acknowledged.
            if(server==null&&!_positionReady)return;
            var selected=AbilityDefinitions.Get(_ability,_definition);
            if(!_selectionReady)
            {
                InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
                InputSystem.QueueStateEvent(Mouse.current,new MouseState());
                if(_definition!=AbilityDefinitionId.None)CapsuleMotor.Local.GetComponent<CapsuleInputReader>().RequestDefinition(_definition);
                else CapsuleMotor.Local.GetComponent<CapsuleInputReader>().RequestWeapon(_ability);
                var equipped=CapsuleMotor.Local.Snapshot.combat;
                if(server.equipped==_ability&&equipped.equipped==_ability&&
                    (_definition==AbilityDefinitionId.None||server.equippedDefinition==_definition&&equipped.equippedDefinition==_definition))
                {
                    _selectionReady=true;
                    _start=now;
                }
                else if(elapsed>3)Finish("FAIL equipment selection not acknowledged");
                return;
            }
            bool approach=_ability==AbilityId.Strike||selected.EmissionCount>1;
            if(!_positionReady)
            {
                var approachVictim=server?.targets?.FirstOrDefault(t=>t.id==_target.ObjectId);
                if(server==null||approachVictim==null)return;
                if(server.casts!=_scope.Baseline.casts)
                {
                    Finish("FAIL unexpected cast during selection/approach");
                    return;
                }
                Vector3 delta=approachVictim.position-server.position;
                delta.y=0;
                Vector3 localDelta=_target.transform.position-CapsuleMotor.Local.transform.position;
                localDelta.y=0;
                float safeDistance=approach?ProbeApproachDistance(selected):selected.spec.range;
                bool inRange=!approach||delta.magnitude<=safeDistance&&localDelta.magnitude<=safeDistance;
                if(inRange&&Vector3.Distance(CapsuleMotor.Local.transform.position,server.position)<.05f&&
                    server.phase==CastPhase.Ready&&server.tick>=server.cooldownUntil)
                {
                    InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
                    InputSystem.QueueStateEvent(Mouse.current,new MouseState());
                    _baseline=approachVictim;
                    _attackDistance=delta.magnitude;
                    _positionReady=true;
                    _start=now;
                    _inputBaseline=_reader.CombatDiagnostics;
                    _pulse=new InputPulse(_holdOverride>=0?_holdOverride:selected.charged?1.1:_ability==AbilityId.Channel?(selected.Area==AreaMode.Sustained?
                        3.8:_outage?3.0:.65):.12);
                    Result="Running "+_ability+"; confirmed distance="+_attackDistance.ToString("F3");
                    return;
                }
                if(approach&&!inRange)
                {
                    Vector3 d=_target.transform.position-CapsuleMotor.Local.transform.position;
                    d.y=0;
                    Vector3 forward=GameCamera.Main.transform.forward;
                    forward.y=0;
                    forward.Normalize();
                    Vector3 right=Vector3.Cross(Vector3.up,forward);
                    var keys=new System.Collections.Generic.List<Key>();
                    float f=Vector3.Dot(d.normalized,forward),r=Vector3.Dot(d.normalized,right);
                    if(Mathf.Abs(f)>.25f)keys.Add(f>0?Key.W:Key.S);
                    if(Mathf.Abs(r)>.25f)keys.Add(r>0?Key.D:Key.A);
                    InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(keys.ToArray()));
                }
                else InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
                InputSystem.QueueStateEvent(Mouse.current,new MouseState());
                if(elapsed>12)Finish($"INCOMPLETE approach/cooldown not ready; server/local distance={delta.magnitude:F3}/{localDelta.magnitude:F3}, required<={safeDistance:F3}; no attack sent");
                return;
            }
            var keyboard=new KeyboardState();
            InputSystem.QueueStateEvent(Keyboard.current,keyboard);
            Vector3 aim=_target.transform.position;
            // The ring's center is safe. Put the stationary victim in its travelling band.
            if(selected.Area==AreaMode.Ring)
            {
                var away=aim-CapsuleMotor.Local.transform.position;
                away.y=0;
                aim+=away.normalized*1.5f;
            }
            var point=GameCamera.Main.WorldToScreenPoint(aim);
            if(!_pulse.Started&&elapsed>=.5&&
                (point.z<=0||point.x<0||point.x>=Screen.width||point.y<0||point.y>=Screen.height||
                 LabUiInput.KeyboardBlocked||LabUiInput.PointerBlocked(new Vector2(point.x,point.y))))
            {
                Finish("INCOMPLETE aim/input fixture is blocked or offscreen before Press; trace="+InputTracePath);
                return;
            }
            bool hold=_pulse.Sample(elapsed,_reader.CombatDiagnostics.pressCommands>_inputBaseline.pressCommands);
            if(_pulse.TimedOut)
            {
                Finish("INCOMPLETE synthetic Press was not captured within one second; trace="+InputTracePath);
                return;
            }
            var mouse=new MouseState {position=new Vector2(point.x,point.y)};
            if(hold)mouse=mouse.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(Mouse.current,mouse);
            if(_outage&&!_loss&&_pulse.Started&&elapsed-_pulse.StartedAt>.22)
            {
                var loss=NetworkSimulation.@default;
                loss.simulatePacketLoss=true;
                loss.packetLossChance=100;
                _scope.SetSimulation(loss);
                _blackoutStart=now;
                _loss=true;
            }
            if(_loss&&!_restored&&now-_blackoutStart>=2.4)
            {
                _scope.RestoreSimulation();
                _blackoutEnd=now;
                _restored=true;
            }
            if(!_pulse.Released||elapsed-_pulse.StartedAt<2.5)return;
            server=_scope.ReadServer();
            if(server==null)return;
            var victim=server.targets?.FirstOrDefault(t=>t.id==_target.ObjectId);
            var local=CapsuleMotor.Local.Snapshot.combat;
            uint castDelta=server.casts-_scope.Baseline.casts;
            uint damage=victim==null?0:victim.received-_baseline.received;
            int expected=selected.spec.damage*(selected.Area==AreaMode.Periodic||selected.Area==AreaMode.Sustained?selected.spec.duration/selected.spec.pulse:
                1);
            ulong actualChargeTicks=0;
            bool chargeValid=true;
            if(selected.charged&&castDelta==1)
            {
                bool paidRelease=server.cooldownUntil>=(ulong)selected.spec.cooldown&&
                    server.cooldownUntil-(ulong)selected.spec.cooldown>=server.castStartTick;
                ulong releaseTick=paidRelease?server.cooldownUntil-(ulong)selected.spec.cooldown:server.phaseUntil;
                chargeValid=releaseTick>=server.castStartTick;
                actualChargeTicks=chargeValid?releaseTick-server.castStartTick:0;
                expected=ExpectedChargedDamage(selected.spec.damage,actualChargeTicks);
                chargeValid&=paidRelease?actualChargeTicks>=CombatContract.MinChargeTicks&&server.pendingDamage==expected:
                    actualChargeTicks<CombatContract.MinChargeTicks&&server.lastFailure==CombatFailure.Cancelled;
            }
            if(selected.Area==AreaMode.Sustained&&_holdOverride>=0)
                expected=selected.spec.damage*Mathf.Clamp(Mathf.FloorToInt((_holdOverride*60-selected.spec.windup-selected.warningTicks)/selected.spec.pulse),0,
                    selected.spec.duration/selected.spec.pulse);
            if(selected.EmissionCount>1)expected*=selected.EmissionCount;
            if(selected.projectileMotion==ProjectileMotion.Returning)expected*=2;
            expected=Mathf.Min(expected,_baseline.health+_baseline.shield);
            bool damagePass=
                _ability==AbilityId.Channel?selected.Area==AreaMode.Sustained?damage==(uint)expected:damage>0&&server.pulses>_scope.Baseline.pulses:
                    damage==(uint)expected;
            bool pass=castDelta==1&&chargeValid&&local.activations==server.casts&&damagePass&&(_definition==AbilityDefinitionId.None||server
                .equippedDefinition==_definition)&&
                Vector3.Distance(CapsuleMotor.Local.transform.position,server.position)<.05f&&(!_outage||_restored&&server.phase!=CastPhase.Channel);
            if(selected.Area==AreaMode.Sustained&&_holdOverride>=0)pass&=server.phase==CastPhase.Ready&&server.pulses-_scope.Baseline
                .pulses==(uint)(expected/selected.spec.damage);
            if(pass||elapsed-_pulse
                .StartedAt>7)Finish($"{(pass?"PASS":"FAIL")} {_ability}/{_definition}: server casts={castDelta}, target damage={damage}, expected={expected}, charge ticks={actualChargeTicks}, charge valid={chargeValid}, start distance={_attackDistance:F3}, pulses={server.pulses-_scope.Baseline.pulses}, local/server casts={local.activations}/{server.casts}, phase={server.phase}, equipped={server.equippedDefinition}, pose error={Vector3.Distance(CapsuleMotor.Local.transform.position,server.position):F4}, hold override={_holdOverride}, press commands={_reader.CombatDiagnostics.pressCommands-_inputBaseline.pressCommands}, reads with press={_reader.CombatDiagnostics.readsWithPress-_inputBaseline.readsWithPress}, server consumed={server.consumed}, server rejections={server.rejections}, trace={InputTracePath}");
        }
        catch(Exception e)
        {
            Finish("FAIL "+e);
        }
    }
    static void Finish(string result)
    {
        EditorApplication.update-=Feed;
        Result=result;
        var scope=_scope;
        _scope=null;
        try
        {
            TraceInput("end",scope?.ReadServer(),true);
        }
        catch(Exception error)
        {
            Result=result="INCOMPLETE input trace finalization failed: "+error.Message;
        }
        finally
        {
            _inputTrace?.Dispose();
            _inputTrace=null;
            scope?.Finish(result,_loss?(float)((_restored?_blackoutEnd:EditorApplication.timeSinceStartup)-_blackoutStart):0);
        }
    }
    static void TraceInput(string stage,NetworkProbeScope.ServerSample server,bool terminal=false)
    {
        if(_inputTrace==null)return;
        if(!terminal&&_traceFrame==Time.frameCount)return;
        if(!terminal&&_traceSamples>=2048)
        {
            InputTraceDrops++;
            return;
        }
        _traceFrame=Time.frameCount;
        var mouse=Mouse.current;
        _inputTrace.WriteLine(JsonUtility.ToJson(new InputTraceSample {
            utc=DateTime.UtcNow.ToString("O"),stage=stage,runId=RunId,frame=Time.frameCount,
            terminal=terminal,samples=_traceSamples++,drops=InputTraceDrops,result=terminal?Result:null,
            focused=Application.isFocused,left=mouse!=null&&mouse.leftButton.isPressed,
            keyboardBlocked=LabUiInput.KeyboardBlocked,pointerBlocked=mouse!=null&&LabUiInput.PointerBlocked(mouse.position.ReadValue()),
            local=_reader?_reader.CombatDiagnostics:default,serverFresh=server!=null,
            serverConsumed=server?.consumed??0,serverRejections=server?.rejections??0,serverCasts=server?.casts??0,
            serverFailure=server?.lastFailure??CombatFailure.None }));
    }
    public static void Abort()=>Finish("INCOMPLETE probe cancelled");
}
