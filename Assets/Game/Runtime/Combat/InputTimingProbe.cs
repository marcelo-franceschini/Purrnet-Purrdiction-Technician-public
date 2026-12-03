#if CAPSULE_SMOKE_TESTS
using System;
using System.IO;
using System.Threading;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Explicit smoke-build fixture only. No SDK observers, RPCs or gameplay
    // permissions. Real requests still use the ordinary bounded owner input.
    [DefaultExecutionOrder(32000)]
    public sealed class InputTimingProbe : MonoBehaviour
    {
        [Serializable] public struct Trial
        {
            public int id,stallMs;
            public long before,after,emitted;
            public ulong tickBefore,tickAfter,originalTick;
            public uint actor,life,sequence;
        }
        static InputTimingProbe _active;
        readonly Trial[] _trials=new Trial[32];
        string _directory;
        int _count,_trial=-1,_faults;
        bool _pending;
        public static bool Enabled=>CapsuleSmokeAgent.Argument("-capsuleInputProbe")=="1";
        public static void Begin(string role,string directory)
        {
            if(!Enabled||role!="client1")return;
            var go=new GameObject("Input timing smoke fixture");
            DontDestroyOnLoad(go);
            _active=go.AddComponent<InputTimingProbe>();
            _active._directory=directory;
        }
        public static bool Consume(CombatState state,ulong tick)
        {
            var t=_active;
            if(!t||!t._pending)return false;
            t._pending=false;
            if(!state.Alive||state.equipped!=AbilityId.Bolt||state.phase!=CastPhase.Ready||tick<state.cooldowns.bolt||state.mana<5)
            {
                t._faults++;
                return false;
            }
            return true;
        }
        public static void Captured(CombatCommand command,uint actor)
        {
            var t=_active;
            if(!t||t._trial<0)return;
            ref var row=ref t._trials[t._trial];
            if(row.emitted!=0)
            {
                t._faults++;
                return;
            }
            row.actor=actor;
            row.life=command.life;
            row.sequence=command.sequence;
            row.originalTick=command.tick;
            row.emitted=SmokeMonotonicClock.Timestamp();
        }
        void LateUpdate()
        {
            if(_pending||string.IsNullOrEmpty(_directory))return;
            var pawn=CapsuleMotor.Local;
            if(!pawn||!pawn.predictionManager)return;
            foreach(string file in Directory.GetFiles(_directory,"client1.probe-request-*"))
            {
                string[] parts;
                try
                {
                    parts=File.ReadAllText(file).Split(',');
                }
                catch(IOException)
                {
                    continue;
                }
                if(parts.Length!=2||!int.TryParse(parts[0],out int id)||!int.TryParse(parts[1],out int stall)||stall<0||stall>1000)continue;
                bool seen=false;
                for(int i=0;i<_count;i++)if(_trials[i].id==id)seen=true;
                if(seen)continue;
                if(_count>=_trials.Length)
                {
                    _faults++;
                    return;
                }
                _trial=_count++;
                _trials[_trial]=new Trial{id=id,stallMs=stall,tickBefore=pawn.predictionManager.localTick,before=SmokeMonotonicClock.Timestamp()};
                if(stall>0)Thread.Sleep(stall);
                _trials[_trial].after=SmokeMonotonicClock.Timestamp();
                _trials[_trial].tickAfter=pawn.predictionManager.localTick;
                _pending=true;
                return;
            }
        }
        public static void Save()
        {
            var t=_active;
            if(!t)return;
            File.WriteAllText(Path.Combine(t._directory,"client1.input-probe.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{trialCount=t._count,faults=t
                ._faults,frequency=SmokeMonotonicClock.Frequency,trials=t._trials,
                scope="Smoke-only scheduling fixture;fresh Press captured once through ordinary input;no native SDK trace"},Newtonsoft.Json.Formatting
                .Indented));
        }
        void OnDestroy()
        {
            if(_active==this)_active=null;
        }
    }
}
#endif
