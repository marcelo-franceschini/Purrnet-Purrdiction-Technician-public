#if UNITY_EDITOR || !UNITY_SERVER
using CapsuleGame.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace CapsuleGame
{
    // Local, bounded presentation of acknowledged damage. A snapshot can combine
    // multiple hits; show the actual total rather than inventing individual events.
    public sealed class DummyDamageNumbers
    {
        const int Capacity=24;
        const float Lifetime=.9f;
        readonly VisualElement _layer;
        readonly CombatActor[] _targets=new CombatActor[CombatContract.MaxActors];
        readonly uint[] _received=new uint[CombatContract.MaxActors];
        readonly bool[] _seeded=new bool[CombatContract.MaxActors];
        readonly Label[] _labels=new Label[Capacity];
        readonly CombatActor[] _sources=new CombatActor[Capacity];
        readonly Vector3[] _positions=new Vector3[Capacity];
        readonly float[] _until=new float[Capacity];
        int _next;

        public DummyDamageNumbers(VisualElement root)
        {
            _layer=new VisualElement{name="damage-numbers",pickingMode=PickingMode.Ignore};
            _layer.style.position=Position.Absolute;
            _layer.style.left=_layer.style.right=_layer.style.top=_layer.style.bottom=0;
            root.Insert(0,_layer);
            for(int i=0;i<Capacity;i++)
            {
                var label=new Label{pickingMode=PickingMode.Ignore};
                label.AddToClassList("damage-number");
                label.style.display=DisplayStyle.None;
                _labels[i]=label;
                _layer.Add(label);
            }
        }
        public void Update(Camera camera)
        {
            var actors=CombatActor.Actors;
            // Registry size is bounded by the validated world actor budget.
            for(int i=0;i<_targets.Length;i++)
                if(!_targets[i]||!_targets[i].isActiveAndEnabled)
                {
                    _targets[i]=null;
                    _seeded[i]=false;
                }
            for(int a=0;a<actors.Count;a++)
            {
                var actor=actors[a];
                if(!actor||actor.IsPlayer)continue;
                var verified=actor.VerifiedTargetState;
                if(!verified.HasValue||!verified.Value.initialized)continue;
                int slot=-1;
                for(int i=0;i<_targets.Length;i++)if(_targets[i]==actor)
                {
                    slot=i;
                    break;
                }
                if(slot<0)
                    for(int i=0;i<_targets.Length;i++)if(!_targets[i])
                    {
                        slot=i;
                        _targets[i]=actor;
                        _seeded[i]=false;
                        break;
                    }
                if(slot<0)continue;
                uint total=verified.Value.damageReceived;
                if(_seeded[slot])
                {
                    uint amount=unchecked(total-_received[slot]);
                    if(amount>0)Show(actor,amount);
                }
                _received[slot]=total;
                _seeded[slot]=true;
            }
            float now=Time.unscaledTime;
            float scale=Screen.width>0?_layer.parent.worldBound.width/Screen.width:0;
            for(int i=0;i<Capacity;i++)
            {
                if(_until[i]==0)continue;
                float remaining=_until[i]-now;
                if(remaining<=0)
                {
                    _until[i]=0;
                    _sources[i]=null;
                    _labels[i].style.display=DisplayStyle.None;
                    continue;
                }
                if(_sources[i])_positions[i]=_sources[i].transform.position+Vector3.up*2.15f;
                if(!camera||scale<=0)continue;
                var screen=camera.WorldToScreenPoint(_positions[i]);
                var label=_labels[i];
                label.style.display=screen.z>0?DisplayStyle.Flex:DisplayStyle.None;
                label.style.left=screen.x*scale-28;
                label.style.top=(Screen.height-screen.y)*scale-42*(1-remaining/Lifetime);
                label.style.opacity=Mathf.Clamp01(remaining/.25f);
            }
        }
        void Show(CombatActor actor,uint amount)
        {
            int slot=_next;
            _next=(_next+1)%Capacity;
            _labels[slot].text=amount.ToString();
            _sources[slot]=actor;
            _positions[slot]=actor.transform.position+Vector3.up*2.15f;
            _until[slot]=Time.unscaledTime+Lifetime;
        }
    }
}
#endif
