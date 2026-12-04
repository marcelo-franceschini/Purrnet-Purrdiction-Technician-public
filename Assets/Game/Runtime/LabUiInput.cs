using System;
using UnityEngine;

namespace CapsuleGame
{
    // Client presentation supplies hit-testing; simulation never consults this local gate.
    public static class LabUiInput
    {
        public static Func<Vector2,bool> PointerBlocker;
        public static Func<bool> KeyboardBlocker;
        public static bool KeyboardBlocked=>KeyboardBlocker?.Invoke()??false;
        public static bool PointerBlocked(Vector2 position)=>PointerBlocker?.Invoke(position)??false;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            PointerBlocker=null;
            KeyboardBlocker=null;
        }
    }
}
