using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame
{
    [DisallowMultipleComponent]
    public sealed class CapsulePawnView : MonoBehaviour
    {
        [SerializeField] Transform graphics;
        CapsuleMotor _motor;
        CapsuleInputReader _input;
        PredictedTransform _pose;
        Renderer _renderer;
        MaterialPropertyBlock _color;
        IsometricCamera _camera;
        bool _initialized, _owned;
        uint _lastRecovery;
        public static CapsuleMotor Local { get; private set; }
        void Awake()
        {
            _motor = GetComponent<CapsuleMotor>();
            _input = GetComponent<CapsuleInputReader>();
            _pose = GetComponent<PredictedTransform>();
            if (!graphics) graphics = transform.Find("Graphics");
            _renderer = graphics ? graphics.GetComponentInChildren<Renderer>() : null;
            if (_renderer) _color = new MaterialPropertyBlock();
        }
        public void Render(bool owned, CapsuleMotor.MoveState view, CapsuleMotor.MoveState? verified)
        {
            bool changed = !_initialized || _owned != owned;
            if (changed)
            {
                if (_renderer)
                {
                    _renderer.GetPropertyBlock(_color);
                    _color.SetColor("_BaseColor", owned ? new Color(.15f, .85f, 1) : new Color(1, .6f, .22f));
                    _renderer.SetPropertyBlock(_color);
                }
                if (!owned && Local == _motor) Local = null;
                if (_initialized && !owned && _input) _input.ResetBinding();
                _initialized = true;
                _owned = owned;
            }
            bool recovered = verified.HasValue && _lastRecovery != verified.Value.recoverySequence;
            if (recovered)
            {
                _lastRecovery = verified.Value.recoverySequence;
                _pose.ResetInterpolation();
            }
            if (!owned) return;
            Local = _motor;
            if (!_camera && GameCamera.Main) _camera = GameCamera.Main.GetComponent<IsometricCamera>();
            if (_camera && graphics) _camera.Render(graphics, changed || recovered);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLocal() => Local = null;

        public void Release()
        {
            if (Local == _motor) Local = null;
            if (_input) _input.ResetBinding();
            _initialized = _owned = false;
            _lastRecovery = 0;
            _camera = null;
        }
        void OnDisable() => Release();
    }
}
