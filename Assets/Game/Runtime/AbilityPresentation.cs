using System.Collections.Generic;
using CapsuleGame.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace CapsuleGame
{
    // Provisional lab visuals reconstructed from tick state. No gameplay writes or replay events.
    public sealed class AbilityPresentation : MonoBehaviour
    {
        readonly List<Vector3> _vertices = new List<Vector3>(8192);
        readonly List<Color> _colors = new List<Color>(8192);
        readonly List<int> _indices = new List<int>(16384);
        readonly RaycastHit[] _contacts = new RaycastHit[CombatContract.QueryCapacity];
        Mesh _mesh;
        Material _material;
        Camera _camera;
        Color _color;

        void Awake()
        {
            var world = CombatWorld.Current;
            var shader = world ? world.abilityShader : null;
            if (!shader) shader = Shader.Find("CapsuleGame/AbilityPreview");
            if (shader) _material = new Material(shader);
            _mesh = new Mesh { name = "Ability lab presentation", indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
        }
        void LateUpdate()
        {
            if (!_material) return;
            if (!_camera) _camera = GameCamera.Main;
            if (!_camera || !_camera.isActiveAndEnabled) return;
            _vertices.Clear();
            _colors.Clear();
            _indices.Clear();
            foreach (var actor in CombatActor.Actors)
            {
                if (!actor || !actor.Manager || !actor.State.Alive || !CombatContract.Primary(actor.State.ability)) continue;
                var s = actor.State;
                var d = AbilityDefinitions.Get(s.ability, s.definition);
                ulong tick = actor.Manager.localTick;
                Vector3 origin = actor.transform.position + Vector3.up;
                _color = new Color(.3f, .8f, 1, .9f);
                if (s.phase == CastPhase.Charging)
                {
                    float charge = Mathf.Clamp01((tick >= s.startTick ? tick - s.startTick : 0) / 60f);
                    _color = Color.Lerp(new Color(.4f, .7f, 1, .8f), new Color(1, .8f, .3f, 1), charge);
                    Orb(origin + s.direction * .6f, .2f + charge * .35f);
                }
                if (d.announced && s.phase == CastPhase.Windup)
                {
                    _color = new Color(1, .65f, .15f, .65f);
                    Stroke(s.castOrigin, BeamEnd(actor, s.castOrigin, s.direction, d.spec.range, 0), .025f);
                }
                if (s.ability == AbilityId.Channel && s.phase == CastPhase.Channel)
                {
                    if (d.Delivery == AbilityDelivery.Line)
                        Stroke(origin, BeamEnd(actor, origin, s.direction, d.spec.range, d.spec.radius,d.contacts==ContactPolicy.Pierce), d.spec.radius * .6f);
                }
                if (s.ability == AbilityId.Ray && s.phase == CastPhase.Recovery &&
                    tick < s.phaseUntil && s.phaseUntil - tick > (ulong)Mathf.Max(0, d.spec.recovery - 6))
                {
                    _color = new Color(.8f, .65f, 1, 1);
                    Vector3 from = d.announced ? s.castOrigin : origin;
                    Stroke(from, BeamEnd(actor, from, s.direction, d.spec.range, 0,d.contacts==ContactPolicy.Pierce), .06f);
                }
                if (s.ability == AbilityId.Strike && (s.phase == CastPhase.Windup || s.phase == CastPhase.Active))
                {
                    Vector3 ground = actor.transform.position + s.direction * d.forwardOffset + Vector3.up * .04f;
                    _color = s.phase == CastPhase.Active ? new Color(1, .8f, .3f, .95f) : new Color(1, .7f, .3f, .5f);
                    if (d.arc)
                    {
                        float progress=s.phase==CastPhase.Active?1-Mathf.Clamp01((s.phaseUntil>tick?s.phaseUntil-tick:0)/(float)d.spec.active):0;
                        var shape=AbilityDefinitions.WeaponShape(d,origin,s.direction,progress);
                        Stroke(shape.origin,shape.end,shape.radius);
                    }
                    else if (d.radial) Ring(ground, Vector3.right, Vector3.forward, d.spec.radius, .04f);
                    else
                    {
                        Vector3 right = Vector3.Cross(Vector3.up, s.direction) * d.spec.halfExtents.x;
                        Vector3 forward = s.direction * d.spec.halfExtents.z;
                        Stroke(ground - right - forward, ground + right - forward, .025f);
                        Stroke(ground + right - forward, ground + right + forward, .025f);
                        Stroke(ground + right + forward, ground - right + forward, .025f);
                        Stroke(ground - right + forward, ground - right - forward, .025f);
                    }
                }
            }
            foreach (var shot in CombatProjectile.Instances)
            {
                if (!shot || !shot.Snapshot.initialized) continue;
                var s = shot.Snapshot;
                var d = AbilityDefinitions.Get(s.ability, s.definition);
                _color = d.key == AbilityDefinitionId.HeavyOrb ? new Color(1, .55f, .25f, 1) : new Color(.35f, .8f, 1, 1);
                if (s.fullCharge) _color = new Color(1, .85f, .35f, 1);
                Orb(shot.transform.position, d.spec.radius);
                Stroke(shot.transform.position, shot.transform.position - s.direction * .5f, .035f);
            }
            foreach (var area in CombatArea.Instances)
            {
                if (!area || !area.Snapshot.initialized || !area.predictionManager) continue;
                var s = area.Snapshot;
                var d = AbilityDefinitions.AreaDefinition(s.definition);
                bool active = (d.Area==AreaMode.Periodic||d.Area==AreaMode.Sustained||d.Area==AreaMode.Ring) && area.predictionManager.localTick >= s.activated;
                _color = active ? new Color(.45f, .8f, 1, .85f) : new Color(1, .65f, .2f, .9f);
                if (d.radial)
                {
                    Vector3 ground = area.transform.position + Vector3.up * .04f;
                    if(d.Area==AreaMode.Ring)
                    {
                        var shape=area.Shape;
                        Ring(ground,Vector3.right,Vector3.forward,shape.radius,.04f);
                        Ring(ground,Vector3.right,Vector3.forward,shape.innerRadius,.04f);
                    }
                    else Ring(ground, Vector3.right, Vector3.forward, d.spec.radius, .045f);
                    if(d.Area==AreaMode.Trap)
                    {
                        _color=s.triggered?Color.red:new Color(1,.8f,.3f,.9f);
                        Ring(ground,Vector3.right,Vector3.forward,1,.025f);
                    }
                    if (active&&d.spec.pulse>0)
                    {
                        Ring(ground + Vector3.up * 1.4f, Vector3.right, Vector3.forward, d.spec.radius * .7f, .025f);
                        float progress = Mathf.Clamp01((s.nextPulse > area.predictionManager.localTick ? s.nextPulse - area.predictionManager.localTick :
                            0) / (float)d.spec.pulse);
                        Ring(ground, Vector3.right, Vector3.forward, d.spec.radius * (1 - progress), .025f);
                    }
                }
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0);
            _mesh.RecalculateBounds();
            Graphics.DrawMesh(_mesh, Matrix4x4.identity, _material, 0, _camera, 0, null, ShadowCastingMode.Off, false);
        }
        Vector3 BeamEnd(CombatActor source, Vector3 origin, Vector3 direction, float range, float radius, bool piercing=false)
        {
            int count = radius > 0
                ? Physics.SphereCastNonAlloc(origin, radius, direction, _contacts, range, CombatContract.HitMask, QueryTriggerInteraction.Collide)
                : Physics.RaycastNonAlloc(origin, direction, _contacts, range, CombatContract.HitMask, QueryTriggerInteraction.Collide);
            // A full visual buffer is treated conservatively; it never affects damage queries.
            if (count == _contacts.Length) return origin;
            float nearest = range;
            for (int i = 0; i < count; i++)
            {
                var hurt = _contacts[i].collider.GetComponent<Hurtbox>();
                if (hurt && (piercing || !hurt.Actor || hurt.Actor == source || !hurt.Actor.State.Alive || !CombatContract.CanTarget(source, hurt.Actor))
                    ) continue;
                nearest = Mathf.Min(nearest, _contacts[i].distance);
            }
            return origin + direction * nearest;
        }
        void Orb(Vector3 center, float radius)
        {
            Ring(center, Vector3.right, Vector3.up, radius, .025f);
            Ring(center, Vector3.right, Vector3.forward, radius, .025f);
            Ring(center, Vector3.up, Vector3.forward, radius, .025f);
        }
        void Ring(Vector3 center, Vector3 x, Vector3 y, float radius, float width)
        {
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI / 16, b = (i + 1) * Mathf.PI / 16;
                Stroke(center + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius,
                    center + (x * Mathf.Cos(b) + y * Mathf.Sin(b)) * radius, width);
            }
        }
        void Stroke(Vector3 a, Vector3 b, float width)
        {
            Vector3 side = Vector3.Cross(b - a, _camera.transform.forward).normalized * width;
            int at = _vertices.Count;
            _vertices.Add(a - side);
            _vertices.Add(a + side);
            _vertices.Add(b + side);
            _vertices.Add(b - side);
            for (int i = 0; i < 4; i++) _colors.Add(_color);
            _indices.Add(at);
            _indices.Add(at + 1);
            _indices.Add(at + 2);
            _indices.Add(at);
            _indices.Add(at + 2);
            _indices.Add(at + 3);
        }
        void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
            if (_material) Destroy(_material);
        }
    }
}
