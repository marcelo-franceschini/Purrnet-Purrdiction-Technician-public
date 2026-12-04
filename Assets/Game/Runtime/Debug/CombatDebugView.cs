#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
using System.Collections.Generic;
using CapsuleGame.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace CapsuleGame.Combat
{
    public sealed class CombatDebugView : MonoBehaviour
    {
        readonly List<Vector3> _vertices=new List<Vector3>(32768);
        readonly List<Color> _colors=new List<Color>(32768);
        readonly List<int> _indices=new List<int>(32768);
        Mesh _mesh;
        Material _material;
        Camera _camera;
        bool _visible=true,_frozen;
        int _mode,_selected;
        CombatTraceRecord _selection;
        Color _color;
        const int Segments=24;
        public bool Visible {get=>_visible;set=>_visible=value;}
        public bool Frozen=>_frozen;
        public string SourceLabel=>_mode==0?"Both":_mode==1?"Prediction":"Server";
        public void CycleSource()=>_mode=(_mode+1)%3;
        public void ToggleFreeze()
        {
            _frozen=!_frozen;
            _selected=0;
            if(_frozen&&CombatTraceHub.Count>0)_selection=CombatTraceHub.Newest(0);
        }
        public void Older()
        {
            if(_frozen&&CombatTraceHub.Count>0)
            {
                _selected=(_selected+1)%CombatTraceHub.Count;
                _selection=CombatTraceHub.Newest(_selected);
            }
        }
        void Awake()
        {
            _mesh=new Mesh {name="Combat query lines",indexFormat=IndexFormat.UInt32};
            _mesh.MarkDynamic();
            var shader=CombatWorld.Current?CombatWorld.Current.diagnosticShader:null;
            if(!shader)shader=Shader.Find("CapsuleGame/CombatDebugLines");
            if(shader)_material=new Material(shader);
        }
        void Update()
        {
            var k=Keyboard.current;
            if(k==null||!Application.isFocused||CapsuleGame.LabUiInput.KeyboardBlocked)return;
            if(k.f2Key.wasPressedThisFrame)CycleSource();
            if(k.f3Key.wasPressedThisFrame)ToggleFreeze();
            if(k.f4Key.wasPressedThisFrame)Older();
        }
        void LateUpdate()
        {
            if(!_visible||!_material)return;
            if(!_camera)_camera=GameCamera.Main;
            if(!_camera||!_camera.isActiveAndEnabled)return;
            _vertices.Clear();
            _colors.Clear();
            _indices.Clear();
            if(_frozen)
            {
                Record(_selection);
                if(CombatTraceHub.TryCounterpart(_selection,out var paired))Record(paired);
            }
            else
            {
                for(int i=0;i<CombatActor.Actors.Count;i++)
                {
                    var actor=CombatActor.Actors[i];
                    if(!actor||!actor.hurtbox||!actor.Manager)continue;
                    _color=Color.gray;
                    Shape(actor.hurtbox.Shape);
                }
                var manager=CombatWorld.Current?CombatWorld.Current.predictionManager:null;
                for(int i=0;i<Mathf.Min(CombatTraceHub.Count,48);i++)
                {
                    var record=CombatTraceHub.Newest(i);
                    if(manager&&(record.session!=manager.sessionSeed||record.tick>manager.localTick||manager.localTick-record.tick>18))continue;
                    if(_mode==1&&record.server||_mode==2&&!record.server)continue;
                    Record(record);
                }
                for(int i=0;i<CombatArea.Instances.Count;i++)
                {
                    var area=CombatArea.Instances[i];
                    if(!area||!area.Snapshot.initialized)continue;
                    _color=area.predictionManager&&area.predictionManager.localTick>=area.Snapshot.activated?new Color(.35f,.8f,1):Color.yellow;
                    Shape(area.Shape);
                }
                CommittedWarnings();
                Preview();
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetIndices(_indices,MeshTopology.Lines,0);
            _mesh.RecalculateBounds();
            Graphics.DrawMesh(_mesh,Matrix4x4.identity,_material,0,_camera,0,null,ShadowCastingMode.Off,false);
        }
        void Preview()
        {
            var local=CapsuleMotor.Local;
            if(!local||Mouse.current==null||CapsuleGame.LabUiInput.KeyboardBlocked||CapsuleGame.LabUiInput.PointerBlocked(Mouse.current.position.ReadValue())
                )return;
            var ray=_camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if(!Physics.Raycast(ray,out var hit,200,ControllerContract.WorldMask,QueryTriggerInteraction.Ignore))return;
            _color=Color.yellow;
            var state=local.Snapshot.combat;
            var id=state.equipped;
            var definition=AbilityDefinitions.Get(id,state.equippedDefinition);
            var spec=definition.spec;
            Vector3 origin=local.transform.position+Vector3.up,direction=AbilitySimulation.Direction(local.transform.position,hit.point);
            if(definition.projectileMotion==ProjectileMotion.Ballistic)
            {
                if(!AbilitySimulation.ValidPlacement(local.transform.position,hit.point,spec.range))_color=Color.red;
                var target=hit.point;
                var offset=target-local.transform.position;
                if(offset.magnitude>spec.range)target=local.transform.position+offset.normalized*spec.range;
                var velocity=CombatProjectile.BallisticVelocity(origin,target,definition.ProjectileLifetime/60f);
                Vector3 previous=origin;
                float travelled=0;
                for(int i=1;i<=definition.ProjectileLifetime;i++)
                {
                    var next=CombatProjectile.BallisticPosition(origin,velocity,i/60f);
                    var segment=next-previous;
                    float length=Mathf.Min(segment.magnitude,definition.TravelLimit-travelled);
                    next=previous+segment.normalized*length;
                    bool blocked=Physics.SphereCast(previous,spec.radius,segment.normalized,out var contact,length,ControllerContract.WorldMask,
                        QueryTriggerInteraction.Ignore);
                    if(blocked)next=previous+segment.normalized*contact.distance;
                    Shape(CombatShape.Capsule(previous,next,spec.radius));
                    travelled+=Vector3.Distance(previous,next);
                    previous=next;
                    if(blocked||travelled>=definition.TravelLimit)break;
                }
                Shape(CombatShape.Cylinder(previous,2,2));
            }
            else if(definition.Delivery==AbilityDelivery.Area)Shape(AbilityDefinitions.AreaShape(definition,hit.point));
            else if(definition.key==AbilityDefinitionId.ConeBreath)
            {
                for(int i=0;i<definition.EmissionCount;i++)
                {
                    var emission=CombatProjectile.EmissionDirection(direction,definition,i);
                    Shape(CombatShape.Capsule(origin,origin+emission*spec.range,spec.radius));
                }
            }
            else if(definition.arc)
            {
                direction.y=0;
                direction.Normalize();
                for(int i=0;i<=8;i++)
                    Shape(AbilityDefinitions.WeaponShape(definition,origin,direction,i/8f));
            }
            else if(id==AbilityId.Strike)
            {
                direction.y=0;
                direction=direction.sqrMagnitude>.0001f?direction.normalized:Vector3.forward;
                Shape(definition.radial?CombatShape.Cylinder(origin+direction*definition.forwardOffset,spec.radius,definition.areaHeight):CombatShape
                    .Box(origin+direction*definition.forwardOffset,spec.halfExtents,Quaternion.LookRotation(direction,Vector3.up)));
            }
            else Shape(CombatShape.Ray(origin,origin+direction*spec.range,id==AbilityId.Ray?0:spec.radius));
        }
        void CommittedWarnings()
        {
            foreach(var actor in CombatActor.Actors)
            {
                if(!actor||!actor.State.Alive||!CombatContract.Primary(actor.State.ability))continue;
                var s=actor.State;
                var d=AbilityDefinitions.Get(s.ability,s.definition);
                if(d.announced&&s.phase==CastPhase.Windup)
                {
                    _color=new Color(1,.65f,.2f);
                    Shape(CombatShape.Ray(s.castOrigin,s.castOrigin+s.direction*d.spec.range));
                }
            }
        }
        void Record(CombatTraceRecord record)
        {
            _color=record.failure!=CombatFailure.None?Color.red:record.server?Color.magenta:Color.cyan;
            if(!record.effect)Shape(record.shape);
            if(record.hasTargetShape)
            {
                _color=record.historical?new Color(1,.55f,0):Color.green;
                Shape(record.targetShape);
            }
            if(record.hasContact)
            {
                _color=record.target==0?new Color(1,.55f,0):Color.green;
                Cross(record.point,.12f);
                Line(record.point,record.point+record.normal*.5f);
            }
            if(CombatTraceHub.TryCounterpart(record,out var other)&&!CombatTraceHub.Equivalent(record,other))
            {
                _color=new Color(1,.35f,0);
                Cross(record.effect?record.targetShape.origin:record.shape.origin,.25f);
            }
        }
        void Line(Vector3 a,Vector3 b)
        {
            int n=_vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _colors.Add(_color);
            _colors.Add(_color);
            _indices.Add(n);
            _indices.Add(n+1);
        }
        void Cross(Vector3 p,float r)
        {
            Line(p-Vector3.right*r,p+Vector3.right*r);
            Line(p-Vector3.up*r,p+Vector3.up*r);
            Line(p-Vector3.forward*r,p+Vector3.forward*r);
        }
        void Circle(Vector3 center,Vector3 x,Vector3 y,float radius)
        {
            for(int i=0;i<Segments;i++)
            {
                float a=i*(Mathf.PI*2/Segments),b=(i+1)*(Mathf.PI*2/Segments);
                Line(center+(x*Mathf.Cos(a)+y*Mathf.Sin(a))*radius,center+(x*Mathf.Cos(b)+y*Mathf.Sin(b))*radius);
            }
        }
        void Sphere(Vector3 p,float radius)
        {
            Circle(p,Vector3.right,Vector3.forward,radius);
            Circle(p,Vector3.right,Vector3.up,radius);
            Circle(p,Vector3.forward,Vector3.up,radius);
        }
        static Vector3 Corner(CombatShape s,Vector3 center,int i)=>center+s.rotation*Vector3.Scale(s.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?
            -1:1));
        void Box(CombatShape s,Vector3 center)
        {
            for(int i=0;i<8;i++)for(int bit=1;bit<=4;bit*=2)if((i&bit)==0)Line(Corner(s,center,i),Corner(s,center,i|bit));
        }
        public void Shape(CombatShape s)
        {
            if(!s.Valid)return;
            switch(s.kind)
            {
                case ShapeKind.Box:
                    Box(s,s.origin);
                    if(s.swept)
                    {
                        Box(s,s.end);
                        for(int i=0;i<8;i++)Line(Corner(s,s.origin,i),Corner(s,s.end,i));
                    }
                    break;
                case ShapeKind.Ray:Line(s.origin,s.end);break;
                case ShapeKind.Sphere:
                    if(s.swept)Capsule(s);
                    else Sphere(s.origin,s.radius);
                    break;
                case ShapeKind.Capsule:Capsule(s);break;
                case ShapeKind.Cylinder:
                case ShapeKind.Ring:
                    var low=s.origin-Vector3.up*s.extents.y;
                    var high=s.origin+Vector3.up*s.extents.y;
                    Circle(low,Vector3.right,Vector3.forward,s.radius);
                    Circle(high,Vector3.right,Vector3.forward,s.radius);
                    if(s.kind==ShapeKind.Ring)
                    {
                        Circle(low,Vector3.right,Vector3.forward,s.innerRadius);
                        Circle(high,Vector3.right,Vector3.forward,s.innerRadius);
                    }
                    Line(low+Vector3.right*s.radius,high+Vector3.right*s.radius);
                    Line(low-Vector3.right*s.radius,high-Vector3.right*s.radius);
                    Line(low+Vector3.forward*s.radius,high+Vector3.forward*s.radius);
                    Line(low-Vector3.forward*s.radius,high-Vector3.forward*s.radius);
                    break;
                case ShapeKind.Cone:
                    for(int i=0;i<Segments;i++)
                    {
                        float a=Mathf.Lerp(-s.angle*.5f,s.angle*.5f,i/(float)Segments),b=Mathf.Lerp(-s.angle*.5f,s.angle*.5f,(i+1)/(float)Segments);
                        var x=s.rotation*Quaternion.Euler(0,a,0)*Vector3.forward*s.radius;
                        var y=s.rotation*Quaternion.Euler(0,b,0)*Vector3.forward*s.radius;
                        var bottom=s.origin-Vector3.up*s.extents.y;
                        var top=s.origin+Vector3.up*s.extents.y;
                        Line(bottom+x,bottom+y);
                        Line(top+x,top+y);
                        if(i==0)
                        {
                            Line(bottom,bottom+x);
                            Line(top,top+x);
                            Line(bottom+x,top+x);
                        }
                        if(i==Segments-1)
                        {
                            Line(bottom,bottom+y);
                            Line(top,top+y);
                            Line(bottom+y,top+y);
                        }
                    }
                    break;
            }
        }
        void Cap(Vector3 center,Vector3 outward,Vector3 plane,float radius)
        {
            for(int i=0;i<Segments/2;i++)
            {
                float a=i*(Mathf.PI*2/Segments),b=(i+1)*(Mathf.PI*2/Segments);
                Line(center+(plane*Mathf.Cos(a)+outward*Mathf.Sin(a))*radius,center+(plane*Mathf.Cos(b)+outward*Mathf.Sin(b))*radius);
            }
        }
        void Capsule(CombatShape s)
        {
            Vector3 axis=(s.end-s.origin).normalized;
            if(axis.sqrMagnitude<.5f)
            {
                Sphere(s.origin,s.radius);
                return;
            }
            Vector3 x=Vector3.Cross(axis,Mathf.Abs(axis.y)<.9f?Vector3.up:Vector3.right).normalized;
            Vector3 y=Vector3.Cross(axis,x).normalized;
            Circle(s.origin,x,y,s.radius);
            Circle(s.end,x,y,s.radius);
            Cap(s.origin,-axis,x,s.radius);
            Cap(s.origin,-axis,y,s.radius);
            Cap(s.end,axis,x,s.radius);
            Cap(s.end,axis,y,s.radius);
            x*=s.radius;
            y*=s.radius;
            Line(s.origin+x,s.end+x);
            Line(s.origin-x,s.end-x);
            Line(s.origin+y,s.end+y);
            Line(s.origin-y,s.end-y);
        }
        public string Describe()
        {
            string text=$"Sources: {SourceLabel} | {(_visible?"volumes ON":"volumes OFF")}\nGray: hurtbox | yellow: PREVIEW\nCyan: prediction | magenta: SERVER\nRetained {CombatTraceHub.Count}/{CombatTraceHub.Capacity} | drops/evictions {CombatTraceHub.Dropped}";
            if(CombatTraceHub.Count==0)return text+"\nNo query records yet.";
            var r=_frozen?_selection:CombatTraceHub.Newest(0);
            text+=$"\n{(_frozen?"INSPECT ":"")}{(r.server?"SERVER":"PREDICTED")} session {r.session}\nTick {r.tick} | actor {r.actor}/{r.life}\nCast {r.activation} | {r.ability} | query {r.ordinal}\nTarget {r.target}/{r.targetLife} | {r.failure}";
            if(r
                .historical)text+=$"\nHistory tick {r.historyTick:F3}\nCollider query tick {r.colliderTick:F3}\nOutline: native sampled pose; interpolated/nearest by package policy.";
            text+=$"\nDefinition {r.definition} | pulse {r.pulse} | emission {r.emission} | pass {r.pass}";
            if(r.effect)text+=$"\nAPPLIED {r.damage} | target HP {r.health} | shield {r.shield}";
            if(CombatTraceHub.TryCounterpart(r,out var other)
                )text+=CombatTraceHub.Equivalent(r,other)?"\nPAIRED: match within display tolerance.":"\nPAIRED: DIFFERENT; orange marker.";
            else text+="\nNo counterpart retained; timing, delivery or eviction may explain it.";
            return text;
        }
        void OnDestroy()
        {
            if(_mesh)Destroy(_mesh);
            if(_material)Destroy(_material);
        }
    }
}
#endif
