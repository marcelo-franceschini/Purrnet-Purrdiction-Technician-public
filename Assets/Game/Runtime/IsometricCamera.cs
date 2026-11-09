using UnityEngine;

namespace CapsuleGame
{
    [RequireComponent(typeof(Camera))]
    public sealed class IsometricCamera : MonoBehaviour
    {
        [SerializeField, Range(25, 65)] float elevation = 45;
        [SerializeField, Range(0, 360)] float azimuth = 45;
        [SerializeField, Range(12, 40)] float distance = 24;
        [SerializeField, Range(20, 60)] float fieldOfView = 35;
        [SerializeField, Min(0)] float followSharpness = 15;
        Vector3 _focus;
        bool _initialized;
        bool _lensDirty = true;
        Camera _camera;
        Transform _target;
        void OnValidate() => _lensDirty = true;

        // Called after the predicted graphics update, not from a competing LateUpdate.
        public void Render(Transform target, bool snap = false)
        {
            Vector3 desired = target.position + Vector3.up * .8f;
            float t = 1 - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime);
            _focus = _initialized && !snap && _target == target ? Vector3.Lerp(_focus, desired, t) : desired;
            _target = target;
            _initialized = true;
            Preview(_focus);
        }

        public void Preview(Vector3 focus)
        {
            if (!_camera) _camera = GetComponent<Camera>();
            if (_lensDirty)
            {
                _camera.orthographic = false;
                _camera.fieldOfView = fieldOfView;
                _camera.nearClipPlane = .2f;
                _camera.farClipPlane = 100;
                _lensDirty = false;
            }
            Quaternion rotation = Quaternion.Euler(elevation, azimuth, 0);
            transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        }
    }
}
