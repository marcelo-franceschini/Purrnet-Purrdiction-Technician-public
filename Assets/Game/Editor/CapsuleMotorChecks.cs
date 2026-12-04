using System;
using System.Collections.Generic;
using CapsuleGame;
using UnityEditor;
using UnityEngine;

// Editor-only behavioral checks. No runtime input/teleport cheat API is shipped.
public static class CapsuleMotorChecks
{
    public static string Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run behavioral checks in Edit Mode.");
        System.IO.Directory.CreateDirectory("TestResults");
        System.IO.File.Delete("TestResults/motor-checks.xml");
        System.IO.File.Delete("TestResults/motor-checks.txt");
        try
        {
            return RunChecks();
        }
        catch (Exception e)
        {
            if (!System.IO.File.Exists("TestResults/motor-checks.xml"))
            {
                System.IO.File.WriteAllText("TestResults/motor-checks.txt", "ERROR setup/runtime: " + e);
                using var xml = System.Xml.XmlWriter.Create("TestResults/motor-checks.xml");
                xml.WriteStartElement("testsuite");
                xml.WriteAttributeString("name", "CapsuleRegression");
                xml.WriteAttributeString("tests", "1");
                xml.WriteAttributeString("errors", "1");
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name", "setup-runtime");
                xml.WriteElementString("error", e.ToString());
                xml.WriteEndElement();
                xml.WriteEndElement();
            }
            throw;
        }
    }

    static string RunChecks()
    {
        ControllerContractValidator.ValidateLab();
        MotorFixture fixture = null;
        GameObject go = null;
        var authoredScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEngine.SceneManagement.Scene fixtureScene = default;
        try
        {
            fixtureScene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor
                .SceneManagement.NewSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(fixtureScene);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ControllerContractValidator.PrefabPath);
            go = new GameObject("Temporary motor verification");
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
            var start = new Vector3(-15, .04f, -12);
            fixture = new MotorFixture(go, controller, start, prefab);
            fixture.SpeedAndInputChecks();
            fixture.DashAndJumpChecks();
            fixture.RampAndStairChecks();
            fixture.CeilingAndContactChecks();
            fixture.ActionAdmissionChecks();
            fixture.SurfaceSpeedChecks();
            fixture.FallRecoveryAndAdmissionChecks();
            fixture.PrefabContractChecks();
            fixture.PartialTickChecks();
            fixture.AirAndBufferChecks();
            fixture.ReplayAndApplicationChecks();
        }
        finally
        {
            if (go) UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(authoredScene);
            if (fixtureScene.IsValid() && fixtureScene.isLoaded) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fixtureScene, true);
        }
        var messages = fixture.Messages;
        int failed = fixture.Failed;
        string report = $"{messages.Count - failed}/{messages.Count} checks passed\n" + string.Join("\n", messages);
        System.IO.Directory.CreateDirectory("TestResults");
        System.IO.File.WriteAllText("TestResults/motor-checks.txt", report);
        using (var xml = System.Xml.XmlWriter.Create("TestResults/motor-checks.xml", new System.Xml.XmlWriterSettings { Indent = true }))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name", "CapsuleRegression");
            xml.WriteAttributeString("tests", messages.Count.ToString());
            xml.WriteAttributeString("failures", failed.ToString());
            xml.WriteStartElement("properties");
            xml.WriteStartElement("property");
            xml.WriteAttributeString("name", "release");
            xml.WriteAttributeString("value", ControllerContract.Release);
            xml.WriteEndElement();
            xml.WriteStartElement("property");
            xml.WriteAttributeString("name", "configuration");
            xml.WriteAttributeString("value", ControllerContract.Fingerprint);
            xml.WriteEndElement();
            xml.WriteStartElement("property");
            xml.WriteAttributeString("name", "utc");
            xml.WriteAttributeString("value", DateTime.UtcNow.ToString("O"));
            xml.WriteEndElement();
            xml.WriteEndElement();
            foreach (var message in messages)
            {
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name", message.Substring(5).Split(new[] { ": " }, StringSplitOptions.None)[0]);
                xml.WriteElementString("system-out", message);
                if (message.StartsWith("FAIL")) xml.WriteElementString("failure", message);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        RequireSuccess(failed, report);
        return report;
    }

    public static void RequireSuccess(int failures, string report)
    {
        if (failures != 0) throw new InvalidOperationException(report);
    }

    public static void RunBatch()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch entry point requires a dedicated batch Editor.");
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ControllerSceneBuilder.ScenePath);
        Debug.Log(Run());
    }

    // The sections share one fixture and run in the original order. Later checks depend on the
    // state the earlier ones leave behind, so they must not be reordered or run separately.
    sealed class MotorFixture
    {
        readonly GameObject go;
        readonly CharacterController controller;
        readonly Vector3 start;
        readonly GameObject prefab;
        readonly List<string> messages = new List<string>();
        CapsuleMotor.MoveState state;
        int failed;

        public MotorFixture(GameObject go, CharacterController controller, Vector3 start, GameObject prefab)
        {
            this.go = go;
            this.controller = controller;
            this.start = start;
            this.prefab = prefab;
            state = default;
        }

        public List<string> Messages => messages;
        public int Failed => failed;

        void Check(string name, bool pass, string detail)
        {
            messages.Add((pass ? "PASS " : "FAIL ") + name + ": " + detail);
            if (!pass) failed++;
        }

        void Reset(Vector3 position)
        {
            controller.enabled = false;
            go.transform.position = position;
            controller.enabled = true;
            Physics.SyncTransforms();
            state = new CapsuleMotor.MoveState { spawn = position, facing = Vector3.forward };
        }
        void Step(CapsuleMotor.MoveInput input)
        {
            input.hasSample = true; // This helper represents an actual neutral or active sample.
            CapsuleSimulation.Step(controller, input, ref state, 1f / 60, 1);
            Physics.SyncTransforms();
        }
        void WalkTo(float targetZ)
        {
            for (int i = 0; i < 180 && go.transform.position.z < targetZ; i++)
                Step(new CapsuleMotor.MoveInput { move = Vector2.up });
        }

        public void SpeedAndInputChecks()
        {
            var bad = CapsuleMotor.Validate(new CapsuleMotor.MoveInput { hasSample = true, move = new Vector2(float.NaN, float.PositiveInfinity) });
            Check("malformed input", bad.move == Vector2.zero, bad.move.ToString());
            var huge = CapsuleMotor.Validate(new CapsuleMotor.MoveInput { hasSample = true, move = new Vector2(9999, 9999) });
            Check("input magnitude cap", huge.move.magnitude <= 1.00001f, huge.move.magnitude.ToString("F4"));
            foreach (float yaw in new[] { 0f, 45f, 90f, 180f })
            {
                var rotation = Quaternion.Euler(45, yaw, 0);
                foreach (var keys in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                {
                    var world = CapsuleMotor.CameraRelativeInput(keys, rotation);
                    var flatRotation = Quaternion.Euler(0, yaw, 0);
                    var expected = flatRotation * new Vector3(keys.x, 0, keys.y);
                    Check($"camera mapping {yaw} / {keys}", Vector2.Distance(world, new Vector2(expected.x, expected.z)) < .0001f,
                        world.ToString("F3"));
                }
            }
            var cameraDiagonal = CapsuleMotor.CameraRelativeInput(Vector2.one, Quaternion.Euler(45, 45, 0));
            Check("camera diagonal speed cap", Mathf.Abs(cameraDiagonal.magnitude - 1) < .0001f, cameraDiagonal.ToString("F3"));
            foreach (var running in new[] { false, true })
            {
                Reset(start);
                for (int i = 0; i < 60; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.right, run = running });
                float distance = go.transform.position.x - start.x;
                Check(running ? "run 6.5 m/s" : "walk 5 m/s", Mathf.Abs(distance - (running ? 6.5f : 5f)) < .03f, distance.ToString("F3"));
            }
            Reset(start);
            for (int i = 0; i < 60; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.one });
            float diagonal = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(go.transform.position.x, go.transform.position.z));
            Check("diagonal normalized", Mathf.Abs(diagonal - 5f) < .03f, diagonal.ToString("F3"));
        }

        public void DashAndJumpChecks()
        {
            Reset(start);
            Step(new CapsuleMotor.MoveInput { move = Vector2.right, dashSequence = 1 });
            for (int i = 1; i < 9; i++) Step(default);
            float dashDistance = go.transform.position.x - start.x;
            Check("dash distance 1.5 m", Mathf.Abs(dashDistance - 1.5f) < .03f, dashDistance.ToString("F3"));
            for (int i = 9; i < 119; i++) Step(new CapsuleMotor.MoveInput { dashSequence = 1 });
            Check("dash spam rejected before 2 s", state.dashLeft <= 0 && state.cooldown < .05f && state.cooldown > 0,
                $"dash={state.dashLeft:F3}, cooldown={state.cooldown:F3}");
            Reset(start);
            Step(default);
            Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            float maxY = go.transform.position.y;
            for (int i = 0; i < 90; i++)
            {
                Step(default);
                maxY = Mathf.Max(maxY, go.transform.position.y);
            }
            Check("jump apex", Mathf.Abs(maxY - start.y - CapsuleMotor.JumpHeight) < .05f, (maxY - start.y).ToString("F3"));
            Check("landed", state.grounded && Mathf.Abs(go.transform.position.y - .04f) < .05f, go.transform.position.ToString());
        }

        public void RampAndStairChecks()
        {
            Reset(new Vector3(-4, .04f, -3));
            for (int i = 0; i < 60; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.up, dashSequence = 1 });
            Check("dash wall collision", go.transform.position.z < -1.4f, go.transform.position.ToString());
            Reset(new Vector3(-7, .04f, -.6f));
            for (int i = 0; i < 90; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.up });
            Check("25 degree ramp climbed", go.transform.position.y > 2f, go.transform.position.ToString());
            WalkTo(7);
            Check("25 degree crest crossed", go.transform.position.z > 6.5f && state.grounded, go.transform.position.ToString());
            Reset(new Vector3(0, .04f, 1.7f));
            for (int i = 0; i < 90; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.up });
            Check("40 degree ramp climbed", go.transform.position.y > 3f, go.transform.position.ToString());
            WalkTo(8.5f);
            Check("40 degree crest crossed", go.transform.position.z > 8f && state.grounded, go.transform.position.ToString());
            for (int i = 0; i < 120; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.down });
            Check("ramp descent remains attached", state.grounded && go.transform.position.y < .5f, go.transform.position.ToString());
            Reset(new Vector3(7, .04f, 5.5f));
            for (int i = 0; i < 120; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.up });
            Check("60 degree slope blocks uphill", go.transform.position.y < .8f, go.transform.position.ToString());
            Reset(new Vector3(7, .04f, -3.2f));
            for (int i = 0; i < 90; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.up });
            Check("ramp-backed visual stairs", go.transform.position.y > 2.3f, go.transform.position.ToString());
            WalkTo(4);
            Check("stair ramp crest crossed", go.transform.position.z > 3.5f && state.grounded, go.transform.position.ToString());
        }

        public void CeilingAndContactChecks()
        {
            Reset(new Vector3(-12, .04f, -5));
            Step(default);
            Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            float ceilingPeak = go.transform.position.y;
            for (int i = 0; i < 90; i++)
            {
                Step(default);
                ceilingPeak = Mathf.Max(ceilingPeak, go.transform.position.y);
            }
            Check("ceiling cancels upward motion", ceilingPeak < .65f && state.grounded, ceilingPeak.ToString("F3"));
            Check("no stair assistance", controller.stepOffset == 0, controller.stepOffset.ToString());

            Reset(start + Vector3.up * .06f);
            var near = CapsuleSimulation.Probe(controller, 1);
            Check("nearby floor is not contact", near.found && !near.contact, near.separation.ToString("F3"));
            Step(new CapsuleMotor.MoveInput { jumpSequence = 1, dashSequence = 1 });
            Check("no ground actions before contact", !state.grounded && state.jumpActivations == 0 && state.dashActivations == 0, state.grounded.ToString());
        }

        public void ActionAdmissionChecks()
        {
            Reset(start);
            Step(default);
            for (int i = 0; i < 180; i++) Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            Check("reused jump input admitted once", state.jumpActivations == 1 && state.grounded, state.jumpActivations.ToString());
            Reset(start);
            Step(default);
            for (int i = 0; i < 180; i++) Step(new CapsuleMotor.MoveInput { dashSequence = 1 });
            Check("reused dash input admitted once after cooldown", state.dashActivations == 1, state.dashActivations.ToString());
            Step(new CapsuleMotor.MoveInput { dashSequence = 2 });
            Check("fresh dash accepted after cooldown", state.dashActivations == 2, state.dashActivations.ToString());
            Reset(start);
            Step(default);
            state.cooldown = .5f;
            for (int i = 0; i < 60; i++) Step(new CapsuleMotor.MoveInput { dashSequence = 1 });
            Check("rejected dash is consumed", state.dashActivations == 0 && state.dashConsumed == 1, state.dashActivations.ToString());
            uint consumed = uint.MaxValue;
            Check("sequence wrap accepted once", CapsuleSimulation.ConsumeAction(0, ref consumed) && !CapsuleSimulation.ConsumeAction(0, ref consumed), consumed
                .ToString());
            Check("stale sequence rejected", !CapsuleSimulation.ConsumeAction(uint.MaxValue, ref consumed), consumed.ToString());
            Check("sequence jump rejected", !CapsuleSimulation.ConsumeAction(5000, ref consumed), consumed.ToString());
        }

        public void SurfaceSpeedChecks()
        {
            foreach (int rate in new[] { 30, 60, 120 })
            foreach (float angle in new[] { 25f, 40f })
            foreach (bool running in new[] { false, true })
            foreach (float sign in new[] { -1f, 1f })
            {
                float x = angle == 25 ? -7 : 0, z = angle == 25 ? 2.5f : 5;
                if (!Physics.Raycast(new Vector3(x, 10, z), Vector3.down, out var rampHit, 20, 1))
                    throw new InvalidOperationException("Ramp test surface missing.");
                float y = rampHit.point.y + (controller.radius + controller.skinWidth) / rampHit.normal.y - controller.radius;
                Reset(new Vector3(x, y, z));
                var begin = go.transform.position;
                var tangent = Vector3.ProjectOnPlane(Vector3.forward * sign, rampHit.normal).normalized;
                int count = rate / 5;
                for (int i = 0; i < count; i++)
                {
                    CapsuleSimulation.Step(controller, new CapsuleMotor.MoveInput { hasSample = true, move = Vector2.up * sign, run = running }, ref state,
                        1f / rate, 1);
                    Physics.SyncTransforms();
                }
                float speed = Vector3.Dot(go.transform.position - begin, tangent) / (count / (float)rate);
                Check($"surface speed {angle} / {rate} Hz / run={running} / dir={sign}", Mathf.Abs(speed - (running ? 6.5f : 5)) < .05f,
                    speed.ToString("F3"));
            }
        }

        public void FallRecoveryAndAdmissionChecks()
        {
            Reset(start);
            state.cooldown = 1;
            state.jumpConsumed = 7;
            controller.enabled = false;
            go.transform.position = new Vector3(-15, -16, -12);
            controller.enabled = true;
            Physics.SyncTransforms();
            Step(new CapsuleMotor.MoveInput { jumpSequence = 7 });
            Check("fall recovery preserves cooldown and consumed input", state.cooldown > .9f && state.jumpConsumed == 7 && state.recoverySequence == 1,
                $"cooldown={state.cooldown:F3}, recovery={state.recoverySequence}");
            Check("fall recovery restores spawn", Vector3.Distance(go.transform.position, start) < .001f, go.transform.position.ToString());
            Check("loopback admission", LocalLabAuthenticator.Permits(System.Net.IPAddress.Loopback) && LocalLabAuthenticator.Permits(System.Net.IPAddress
                .IPv6Loopback), "IPv4 and IPv6");
            Check("remote admission denied", !LocalLabAuthenticator.Permits(System.Net.IPAddress.Parse("192.0.2.1")) && !LocalLabAuthenticator.Permits(null),
                "remote and unknown");
            bool failGate = false;
            try
            {
                RequireSuccess(1, "Expected failure-gate test");
            }
            catch (InvalidOperationException)
            {
                failGate = true;
            }
            Check("failure gate throws", failGate, failGate.ToString());
        }

        public void PrefabContractChecks()
        {
            Check("actual prefab contract", ControllerContractValidator.PrefabErrors(prefab).Length == 0, "all settings validated");
            var copy = UnityEngine.Object.Instantiate(prefab);
            try
            {
                copy.name = "Temporary invalid contract";
                var copied = copy.GetComponent<CharacterController>();
                Check("nominal prefab copy valid", ControllerContractValidator.PrefabErrors(copy).Length == 0, "mutation baseline");
                copied.stepOffset = .1f;
                Check("detect real step offset regression", ControllerContractValidator.PrefabErrors(copy).Length != 0, "invalid copy rejected");
                copied.stepOffset = 0;
                copied.minMoveDistance = .1f;
                Check("detect move threshold regression", ControllerContractValidator.PrefabErrors(copy).Length != 0, "invalid copy rejected");
                copied.minMoveDistance = 0;
                copy.transform.localScale = Vector3.one * 2;
                Check("detect unsupported scale", ControllerContractValidator.PrefabErrors(copy).Length != 0, "invalid copy rejected");
                copy.transform.localScale = Vector3.one;
                copy.transform.rotation = Quaternion.Euler(10, 0, 0);
                Check("detect unsupported tilt", ControllerContractValidator.PrefabErrors(copy).Length != 0, "invalid copy rejected");
                copy.transform.rotation = Quaternion.identity;
                var poseData = new SerializedObject(copy.GetComponent<PurrNet.Prediction.PredictedTransform>());
                var graphics = poseData.FindProperty("_graphics").objectReferenceValue;
                poseData.FindProperty("_characterControllerPatch").boolValue = false;
                poseData.ApplyModifiedPropertiesWithoutUndo();
                Check("detect disabled controller patch", ControllerContractValidator.PrefabErrors(copy).Length != 0, "invalid copy rejected");
                poseData.FindProperty("_characterControllerPatch").boolValue = true;
                poseData.ApplyModifiedPropertiesWithoutUndo();
                poseData.FindProperty("_graphics").objectReferenceValue = null;
                poseData.ApplyModifiedPropertiesWithoutUndo();
                Check("detect missing graphics", ControllerContractValidator.PrefabErrors(copy).Length != 0, "invalid copy rejected");
                poseData.FindProperty("_graphics").objectReferenceValue = graphics;
                poseData.ApplyModifiedPropertiesWithoutUndo();
                var motorData = new SerializedObject(copy.GetComponent<CapsuleMotor>());
                motorData.FindProperty("worldLayers").intValue = 1 << LayerMask.NameToLayer("Player");
                motorData.ApplyModifiedPropertiesWithoutUndo();
                Check("detect player support mask", ControllerContractValidator.PrefabErrors(copy).Length != 0, "invalid copy rejected");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        public void PartialTickChecks()
        {
            Reset(start);
            for (int i = 0; i < 8; i++) CapsuleSimulation.Step(controller, new CapsuleMotor.MoveInput { hasSample = true, move = Vector2.right,
                dashSequence = 1 }, ref state, .02f, 1);
            Check("dash partial tick preserves ordered remainder", Mathf.Abs(go.transform.position.x - start.x - 1.55f) < .01f, (go.transform.position.x - start
                .x).ToString("F3"));
            Reset(start);
            Step(default);
            state.jumpConsumed = state.dashConsumed = uint.MaxValue;
            CapsuleSimulation.Step(controller, default, ref state, 1f / 60, 1);
            Check("missing sample cannot wrap actions", state.jumpConsumed == uint.MaxValue && state.dashConsumed == uint.MaxValue && state
                .jumpActivations == 0 && state.dashActivations == 0, "default stays inert");
            Step(new CapsuleMotor.MoveInput { jumpSequence = 0 });
            Check("real wrapped jump admitted", state.jumpActivations == 1 && state.jumpConsumed == 0, "one real sample");
            Reset(start);
            Step(default);
            state.dashConsumed = uint.MaxValue;
            Step(new CapsuleMotor.MoveInput { dashSequence = 0 });
            Check("real wrapped dash admitted", state.dashActivations == 1, "one real sample");
            foreach (int rate in new[] { 30, 60, 120 })
            {
                Reset(start);
                CapsuleSimulation.Step(controller, new CapsuleMotor.MoveInput { hasSample = true, move = Vector2.right, run = true }, ref state, 1f / rate, 1);
                var began = go.transform.position;
                for (int i = 0; i < rate; i++) CapsuleSimulation.Step(controller, default, ref state, 1f / rate, 1);
                float drift = go.transform.position.x - began.x;
                Check($"missing input bounded {rate} Hz", drift <= 6.5f * (ControllerContract.MissingGrace + 1f / rate) + .001f && state.velocity
                    .sqrMagnitude < .001f, drift.ToString("F3"));
            }
        }

        public void AirAndBufferChecks()
        {
            Reset(start);
            Step(new CapsuleMotor.MoveInput { run = true, move = Vector2.right, jumpSequence = 1 });
            float airX = go.transform.position.x;
            for (int i = 0; i < 10; i++) Step(new CapsuleMotor.MoveInput { run = true, move = Vector2.right, jumpSequence = 1 });
            Check("shift run preserved in air", Mathf.Abs(go.transform.position.x - airX - 6.5f / 6) < .01f && !state.grounded, state.velocity.ToString());
            Reset(start);
            Step(default);
            Step(new CapsuleMotor.MoveInput { jumpSequence = 1, dashSequence = 1 });
            Check("jump wins simultaneous dash", state.jumpActivations == 1 && state.dashActivations == 0 && state.dashConsumed == 1, "both requests consumed");
            Reset(start + Vector3.up * .5f);
            state.coyote = .05f;
            Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            Check("coyote within window", state.jumpActivations == 1, "accepted");
            Reset(start + Vector3.up * .5f);
            state.coyote = .01f;
            Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            Check("coyote outside window", state.jumpActivations == 0, "expired");
            Reset(start + Vector3.up * .06f);
            Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            for (int i = 0; i < 12; i++) Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            Check("buffered landing jump", state.jumpActivations == 1, state.jumpActivations.ToString());
            Reset(start + Vector3.up * 2);
            Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            for (int i = 0; i < 90; i++) Step(new CapsuleMotor.MoveInput { jumpSequence = 1 });
            Check("expired jump buffer", state.jumpActivations == 0 && state.grounded, "no late jump");
        }

        public void ReplayAndApplicationChecks()
        {
            Reset(start);
            Step(default);
            var saved = state;
            var savedPose = go.transform.position;
            for (int i = 0; i < 20; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.right, jumpSequence = 1 });
            var replayPose = go.transform.position;
            var replayState = state;
            controller.enabled = false;
            go.transform.position = savedPose;
            controller.enabled = true;
            state = saved;
            Physics.SyncTransforms();
            for (int i = 0; i < 20; i++) Step(new CapsuleMotor.MoveInput { move = Vector2.right, jumpSequence = 1 });
            Check("pose and state replay", Vector3.Distance(replayPose, go.transform.position) < .0001f && state.jumpActivations == replayState
                .jumpActivations && Mathf.Abs(state.vertical - replayState.vertical) < .0001f, go.transform.position.ToString());
            var admission = LabAdmission.Current;
            Check("matching application admission", admission.Check() == LabDenial.None, ControllerContract.Fingerprint);
            admission.protocol++;
            Check("application protocol mismatch", admission.Check() == LabDenial.Protocol, "denied");
            admission = LabAdmission.Current;
            admission.configuration = "other";
            Check("movement config mismatch", admission.Check() == LabDenial.Configuration, "denied");
            admission = LabAdmission.Current;
            admission.content = "other";
            Check("content mismatch", admission.Check() == LabDenial.Content, "denied");
            var huge = CapsuleMotor.Validate(new CapsuleMotor.MoveInput { hasSample = true, move = new Vector2(float.MaxValue, float.MaxValue) });
            Check("large finite intent normalized", float.IsFinite(huge.move.sqrMagnitude) && Mathf.Abs(huge.move.magnitude - 1) < .001f, huge.move.ToString());
        }
    }
}
