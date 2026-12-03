using PurrNet.Packing;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [System.Serializable]
    public struct CombatShape : IPackedAuto
    {
        public ShapeKind kind;
        public Vector3 origin,end,extents;
        public Quaternion rotation;
        public int mask;
        public float radius;
        public float innerRadius,angle;
        public bool swept;
        public static CombatShape Ray(Vector3 from,Vector3 to,float radius=0)=>new CombatShape { kind=radius>0?ShapeKind.Sphere:ShapeKind.Ray,origin=from,
            end=to,radius=radius,rotation=Quaternion.identity,swept=true,mask=CombatContract.HitMask };
        public static CombatShape Box(Vector3 center,Vector3 half,Quaternion rotation)=>new CombatShape {kind=ShapeKind.Box,origin=center,end=center,
            extents=half,rotation=rotation,mask=CombatContract.HitMask};
        public static CombatShape Capsule(Vector3 bottom,Vector3 top,float radius)=>new CombatShape {kind=ShapeKind.Capsule,origin=bottom,end=top,radius=radius,
            rotation=Quaternion.identity,mask=CombatContract.HitMask};
        public static CombatShape Cylinder(Vector3 center,float radius,float height)=>new CombatShape {kind=ShapeKind.Cylinder,origin=center,end=center,
            radius=radius,extents=new Vector3(radius,height*.5f,radius),rotation=Quaternion.identity,mask=CombatContract.HitMask};
        public static CombatShape Cone(Vector3 center,Vector3 direction,float range,float height,float degrees)
        {
            direction.y=0;
            direction=direction.sqrMagnitude>.0001f?direction.normalized:Vector3.forward;
            var shape=Cylinder(center,range,height);
            shape.kind=ShapeKind.Cone;
            shape.angle=degrees;
            shape.rotation=Quaternion.LookRotation(direction,Vector3.up);
            return shape;
        }
        public static CombatShape Ring(Vector3 center,float inner,float outer,float height)
        {
            var shape=Cylinder(center,outer,height);
            shape.kind=ShapeKind.Ring;
            shape.innerRadius=inner;
            return shape;
        }
        public float Distance=>Vector3.Distance(origin,end);
        public bool Valid=>kind>=ShapeKind.Ray&&kind<=ShapeKind.Ring&&CombatContract.Finite(origin)&&CombatContract.Finite(end)&&CombatContract
            .Finite(extents)&&
            float.IsFinite(radius)&&radius>=0&&radius<=10&&extents.x>=0&&extents.y>=0&&extents.z>=0&&
            float.IsFinite(rotation.x)&&float.IsFinite(rotation.y)&&float.IsFinite(rotation.z)&&float.IsFinite(rotation.w)&&
            Mathf.Abs(rotation.x*rotation.x+rotation.y*rotation.y+rotation.z*rotation.z+rotation.w*rotation.w-1)<.001f&&
            float.IsFinite(innerRadius)&&innerRadius>=0&&float.IsFinite(angle)&&angle>=0&&angle<=180&&
            (kind<ShapeKind.Cylinder||radius>0&&extents.y>0&&!swept)&&
            (kind!=ShapeKind.Ring||innerRadius<=radius)&&(kind!=ShapeKind.Cone||angle>0);
    }
}
