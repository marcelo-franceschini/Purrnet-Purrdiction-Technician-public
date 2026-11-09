using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame.Combat
{
    public struct CombatContact
    {
        public Collider collider;
        public CombatActor actor;
        public Vector3 point,normal;
        public float distance;
        public bool world;
    }
    public static class CombatQueries
    {
        static readonly Collider[] SmallOverlaps=new Collider[64], LargeOverlaps=new Collider[CombatContract.QueryCapacity];
        static readonly RaycastHit[] SmallHits=new RaycastHit[64], LargeHits=new RaycastHit[CombatContract.QueryCapacity];
        static readonly CombatContact[] Contacts=new CombatContact[CombatContract.QueryCapacity];
        public static int Work {get;private set;}
        public static int Overflows {get;private set;}
        public static void BeginPass(){Work=0;Overflows=0;}
        static bool Budget(){if(++Work<=CombatContract.QueryBudget)return true;Overflows++;return false;}
        static bool Add(ref int count,Collider c,Vector3 point,Vector3 normal,float distance,CombatActor source)
        {
            if(!c)return true;
            var box=c.GetComponent<Hurtbox>();
            var actor=box?box.Actor:null;
            if(actor&&(actor==source||!actor.State.Alive||!CombatContract.CanTarget(source,actor)))return true;
            bool world=(ControllerContract.WorldMask&(1<<c.gameObject.layer))!=0;
            if(!world&&!actor)return true;
            for(int i=0;i<count;i++)if(Contacts[i].collider==c)
            {if(distance<Contacts[i].distance)Contacts[i]=new CombatContact {collider=c,actor=actor,point=point,normal=normal,distance=distance,world=world};return true;}
            if(count>=Contacts.Length)return false;
            Contacts[count++]=new CombatContact {collider=c,actor=actor,point=point,normal=normal,distance=distance,world=world};return true;
        }
        static int Compare(CombatContact a,CombatContact b)
        {
            int d=a.distance.CompareTo(b.distance);if(d!=0)return d;
            // A coincident solid world face wins over a damageable contact.
            if(a.world!=b.world)return a.world?-1:1;
            uint ai=a.actor?a.actor.ObjectId:0,bi=b.actor?b.actor.ObjectId:0;
            return ai.CompareTo(bi);
        }
        public static CombatContact Contact(int index)=>Contacts[index];
        static Vector3 OverlapPoint(Collider collider,Vector3 origin)
        {
            // Damageable hurtboxes are validated CapsuleColliders. Other overlap
            // candidates are world geometry; their point is descriptive only.
            // Visibility/casts still test the actual collider, never these bounds.
            bool supported=collider is BoxCollider||collider is SphereCollider||collider is CapsuleCollider||collider is MeshCollider mesh&&mesh.convex;
            return supported?collider.ClosestPoint(origin):collider.bounds.ClosestPoint(origin);
        }
        public static int Query(CombatShape shape,CombatActor source,PredictionManager manager,double historicalTick,out CombatFailure failure)
        {
            failure=CombatFailure.None;int count=0;
            if(!shape.Valid||!double.IsFinite(historicalTick)){failure=CombatFailure.Malformed;return 0;}
            bool history=historicalTick>=0;
            if(history)
            {
                if(shape.kind!=ShapeKind.Ray){failure=CombatFailure.Malformed;return 0;}
                if(!manager||!manager.lagCompensation.TryResolve(historicalTick,out _,out _))
                {failure=CombatFailure.HistoryUnavailable;return 0;}
            }
            if(shape.kind!=ShapeKind.Ray)
            {
                if(!Budget()){failure=CombatFailure.QueryLimit;return 0;}
                var overlaps=SmallOverlaps;int n=Overlap(shape,overlaps);
                if(n>=overlaps.Length)
                {if(!Budget()){failure=CombatFailure.QueryLimit;return 0;}overlaps=LargeOverlaps;n=Overlap(shape,overlaps);}
                if(n>=overlaps.Length){Overflows++;failure=CombatFailure.QueryLimit;return 0;}
                for(int i=0;i<n;i++)if(!Add(ref count,overlaps[i],OverlapPoint(overlaps[i],shape.origin),Vector3.zero,0,source))
                {Overflows++;failure=CombatFailure.QueryLimit;return 0;}
            }
            if(shape.swept&&shape.Distance>.000001f)
            {
                if(!Budget()){failure=CombatFailure.QueryLimit;return 0;}
                var hits=SmallHits;int n=Cast(shape,hits,manager,history?historicalTick:-1);
                if(n>=hits.Length)
                {if(!Budget()){failure=CombatFailure.QueryLimit;return 0;}hits=LargeHits;n=Cast(shape,hits,manager,history?historicalTick:-1);}
                if(n>=hits.Length){Overflows++;failure=CombatFailure.QueryLimit;return 0;}
                for(int i=0;i<n;i++)if(!Add(ref count,hits[i].collider,hits[i].point,hits[i].normal,hits[i].distance,source))
                {Overflows++;failure=CombatFailure.QueryLimit;return 0;}
            }
            // Bounded insertion sort avoids comparer/delegate allocations and unstable query order.
            for(int i=1;i<count;i++){var x=Contacts[i];int j=i-1;while(j>=0&&Compare(Contacts[j],x)>0){Contacts[j+1]=Contacts[j];j--;}Contacts[j+1]=x;}
            // Only the first eligible ray contact can affect this attack. A fresh actor
            // elsewhere must not globally disable rays, while a missing-history contact
            // must never be accepted from the rollback module's possible live fallback.
            if(history&&count>0&&Contacts[0].actor)
            {
                var target=Contacts[0].actor;
                if(!target.hurtbox||!target.hurtbox.Historical(manager,historicalTick,out _,out _))
                {failure=CombatFailure.HistoryUnavailable;return 0;}
            }
            return count;
        }
        static int Overlap(CombatShape s,Collider[] results)
        {
            return s.kind switch
            {
                ShapeKind.Box=>Physics.OverlapBoxNonAlloc(s.origin,s.extents,results,s.rotation,s.mask,QueryTriggerInteraction.Collide),
                ShapeKind.Capsule=>Physics.OverlapCapsuleNonAlloc(s.origin,s.end,s.radius,results,s.mask,QueryTriggerInteraction.Collide),
                _=>Physics.OverlapSphereNonAlloc(s.origin,s.radius,results,s.mask,QueryTriggerInteraction.Collide)
            };
        }
        static int Cast(CombatShape s,RaycastHit[] results,PredictionManager manager,double history)
        {
            Vector3 d=s.end-s.origin;float length=d.magnitude;d/=length;
            if(history>=0)return manager.lagCompensation.Raycast(history,new Ray(s.origin,d),results,length,s.mask,QueryTriggerInteraction.Collide);
            if(s.kind==ShapeKind.Box)return Physics.BoxCastNonAlloc(s.origin,s.extents,d,results,s.rotation,length,s.mask,QueryTriggerInteraction.Collide);
            if(s.kind==ShapeKind.Ray)return Physics.RaycastNonAlloc(s.origin,d,results,length,s.mask,QueryTriggerInteraction.Collide);
            return Physics.SphereCastNonAlloc(s.origin,s.radius,d,results,length,s.mask,QueryTriggerInteraction.Collide);
        }
        public static bool Visible(Vector3 origin,CombatActor target,out CombatFailure failure)
        {
            failure=CombatFailure.None;
            if(!Budget()){failure=CombatFailure.QueryLimit;return false;}
            Vector3 p=target.hurtbox?target.hurtbox.Collider.ClosestPoint(origin):target.transform.position+Vector3.up;
            Vector3 d=p-origin;
            return d.sqrMagnitude<.000001f||!Physics.Raycast(origin,d.normalized,d.magnitude,ControllerContract.WorldMask,QueryTriggerInteraction.Ignore);
        }
    }
}
