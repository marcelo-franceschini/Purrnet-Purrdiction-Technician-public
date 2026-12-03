using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [RequireComponent(typeof(CapsuleCollider))]
    public sealed class Hurtbox : MonoBehaviour
    {
        public CombatActor Actor { get; private set; }
        public CapsuleCollider Collider { get; private set; }
        void Awake()=>Bind();
        public void Bind()
        {
            Actor=GetComponentInParent<CombatActor>();
            Collider=GetComponent<CapsuleCollider>();
        }
        public CombatShape Shape
        {
            get
            {
                if(!Collider)Bind();
                return At(transform.position,transform.rotation);
            }
        }
        CombatShape At(Vector3 position,Quaternion rotation)
        {
            Vector3 center=position+rotation*Collider.center;
            var offset=rotation*Vector3.up*(Collider.height*.5f-Collider.radius);
            return CombatShape.Capsule(center-offset,center+offset,Collider.radius);
        }
        public bool Historical(PredictionManager manager,double predictionTick,out CombatShape shape,out double colliderTick)
        {
            shape=default;
            colliderTick=0;
            if(!Actor||!Collider||predictionTick<Actor.State.lifeStart||predictionTick>manager.localTickInContext)return false;
            if(!manager.lagCompensation.TryResolve(predictionTick,out var module,out colliderTick)||
                !module.TryGetColliderState(colliderTick,Collider,out var sample)||!sample.enabled)return false;
            shape=At(sample.position,sample.rotation);
            return (sample.scale-Vector3.one).sqrMagnitude<.000001f;
        }
    }
}
