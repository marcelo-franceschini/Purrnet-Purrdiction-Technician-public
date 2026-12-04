using Unity.Entities;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // The one ECS world of the combat simulation. Actors, bolts, areas, dummies and the step entity live in it, so the
    // systems query a single EntityManager and run in one fixed order. PurrNet still owns identity, prediction, rollback and
    // spawn/delete; the GameObjects still own their transforms and the physics queries, which are documented exceptions.
    public static class CombatEcs
    {
        static World _world;
        static int _generation = 1;

        public static World World
        {
            get
            {
                if (!Alive)
                {
                    _world = new World("Combat");
                    _generation++;
                    CombatStepWorld.CreateSystems(_world);
                    CombatDummyWorld.CreateSystems(_world);
                }
                return _world;
            }
        }

        public static EntityManager Manager => World.EntityManager;

        public static bool Alive => _world != null && _world.IsCreated;

        // True once for each world that replaced the one this caller last saw. The caller then drops its entity references.
        public static bool Replaced(ref int seen)
        {
            if (seen == _generation)
                return false;
            seen = _generation;
            return true;
        }

        // Scene starts and domain reloads drop the world and every registry that points into it.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnRegistration() => Reset();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetBeforeScene() => Reset();

        public static void Reset()
        {
            if (Alive) _world.Dispose();
            _world = null;
            CombatActorWorld.Forget();
            CombatShotWorld.Reset();
            CombatStepWorld.Forget();
        }
    }
}
