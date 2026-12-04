using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class GoldenMasterChecks
{
    // ---- motor (real CharacterController physics) ------------------------------------------------------------

    static void CollectMotor(IDictionary<string, string> into)
    {
        var authored = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEngine.SceneManagement.Scene fixture = default;
        GameObject go = null;
        try
        {
            fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(fixture);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ControllerContractValidator.PrefabPath);
            go = new GameObject("Golden master motor");
            go.layer = LayerMask.NameToLayer("Player");
            var controller = go.AddComponent<CharacterController>();
            var template = prefab.GetComponent<CharacterController>();
            controller.height = template.height;
            controller.radius = template.radius;
            controller.center = template.center;
            controller.skinWidth = template.skinWidth;
            controller.stepOffset = template.stepOffset;
            controller.slopeLimit = template.slopeLimit;
            controller.minMoveDistance = template.minMoveDistance;
            foreach (ulong seed in MotorSeeds) into["motor.walk." + seed] = RunMotor(controller, go, seed, new Vector3(-15, .04f, -12), MotorTicks);
            // Far outside the arena nothing supports the capsule: it falls past the kill plane and recovers at its spawn.
            foreach (ulong seed in VoidSeeds) into["motor.void." + seed] = RunMotor(controller, go, seed, new Vector3(500, 5, 500), 900);
            into["alloc.motor.step"] = MeasureMotorAllocation(controller, go).ToString();
        }
        finally
        {
            if (go) UnityEngine.Object.DestroyImmediate(go);
            if (fixture.IsValid()) EditorSceneManager.CloseScene(fixture, true);
            if (authored.IsValid()) UnityEngine.SceneManagement.SceneManager.SetActiveScene(authored);
        }
    }

    static string RunMotor(CharacterController controller, GameObject go, ulong seed, Vector3 start, int ticks)
    {
        var rng = new Rng(seed);
        var chain = new Chain();
        controller.enabled = false;
        go.transform.position = start;
        controller.enabled = true;
        Physics.SyncTransforms();
        var state = new CapsuleMotor.MoveState { spawn = start, facing = Vector3.forward };
        uint jumpSequence = 0, dashSequence = 0;
        Vector2 move = Vector2.up;
        bool run = false;
        for (int i = 0; i < ticks; i++)
        {
            if (rng.Chance(8)) move = new Vector2(rng.Range(-1f, 1f), rng.Range(-1f, 1f));
            if (rng.Chance(4)) run = !run;
            if (rng.Chance(3)) jumpSequence++;
            if (rng.Chance(3)) dashSequence++;
            var input = new CapsuleMotor.MoveInput { move = move, run = run, jumpSequence = jumpSequence, dashSequence = dashSequence, hasSample = !rng
                .Chance(5) };
            if (rng.Chance(1)) input.move = new Vector2(float.NaN, 2);
            // Sequence window edges: advance exactly MaxActionAdvance is legal, one more is not.
            if (rng.Chance(2)) input.jumpSequence = unchecked(state.jumpConsumed + (uint)ControllerContract.MaxActionAdvance + (uint)rng.Next(0, 2));
            if (rng.Chance(2)) input.dashSequence = unchecked(state.dashConsumed + (uint)ControllerContract.MaxActionAdvance + (uint)rng.Next(0, 2));
            var constraint = rng.Chance(10) ? new MovementConstraint { enabled = true, speedScale = .5f, blockActions = rng.Chance(30) } : default;
            CapsuleSimulation.Step(controller, input, ref state, 1f / 60, 1, constraint);
            Physics.SyncTransforms();
            chain.Add(state);
            chain.Add(go.transform.position);
            chain.Add(go.transform.rotation);
        }
        Vector3 end = go.transform.position;
        return chain.Hex() + " end=" + end.x.ToString("R", CultureInfo.InvariantCulture) + "," + end.y.ToString("R", CultureInfo.InvariantCulture) + "," +
               end.z.ToString("R", CultureInfo.InvariantCulture) +
               " jumps=" + state.jumpActivations + " dashes=" + state.dashActivations + " recoveries=" + state.recoverySequence;
    }
}
