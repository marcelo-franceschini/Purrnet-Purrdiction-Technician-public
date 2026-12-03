using UnityEngine;

namespace CapsuleGame
{
    // The one place game code reads Camera.main. The lookup searches by tag, so the result is kept until the cached
    // camera is destroyed (scene unload or a new camera tagged MainCamera). The cache is cleared on every play start,
    // so with domain reload disabled a camera from an earlier play session is never returned.
    public static class GameCamera
    {
        static Camera _main;

        public static Camera Main
        {
            get
            {
                if (!_main) _main = Camera.main;
                return _main;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => _main = null;
    }
}
