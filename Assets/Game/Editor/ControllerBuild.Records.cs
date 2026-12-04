using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CapsuleGame;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class ControllerBuild
{
    [Serializable]
    public sealed class BuildState
    {
        public string status, target, kind, artifact, release, configuration, sourceDigest, unity, utc, error, provenanceScope;
        public bool smokeHooks;
        public bool diagnosticHooks;
        public int schemaVersion = 2;
        public string runId, sourceCommit;
        public BuildFile[] files = Array.Empty<BuildFile>();
    }

    [Serializable]
    public sealed class BuildFile
    {
        public string path, sha256;
        public long bytes;
    }
}
