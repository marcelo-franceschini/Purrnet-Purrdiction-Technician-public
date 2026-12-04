using System;
using System.Collections.Generic;
using System.Linq;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The ability catalogue assets are generated from code. CombatContract.Defaults() is the one source of the six reference
/// abilities: RawAbilities.asset holds them as they are, and AbilityExamples.asset holds the same six with the examples
/// enabled. Generate rewrites an asset only where it differs from the code. Verify, run by the AbilityExamples suite,
/// fails when an asset drifts from the code.
/// </summary>
public static class AbilityCatalogueAssets
{
    [MenuItem("Game/Generate Ability Catalogues")]
    public static void Generate()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Generate ability catalogues in Edit Mode.");
        Write(CombatLabAuthoring.CataloguePath, false);
        Write(AbilityExamplesAuthoring.CataloguePath, true);
        AssetDatabase.SaveAssets();
    }

    // Creates the asset when it is missing, and rewrites its definitions only when they differ from the code.
    public static AbilityCatalogue Write(string path, bool includeExamples)
    {
        var catalogue = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>(path);
        if (!catalogue)
        {
            catalogue = ScriptableObject.CreateInstance<AbilityCatalogue>();
            AssetDatabase.CreateAsset(catalogue, path);
        }
        var code = CombatContract.Defaults();
        if (catalogue.includeExamples == includeExamples && Describe(catalogue.definitions).SequenceEqual(Describe(code)))
            return catalogue;
        catalogue.definitions = code;
        catalogue.includeExamples = includeExamples;
        catalogue.Validate();
        EditorUtility.SetDirty(catalogue);
        return catalogue;
    }

    // Each asset is compared with the code; a difference names the first definition that differs.
    public static void Verify(Action<string, bool> check)
    {
        Compare(check, "reference catalogue", CombatLabAuthoring.CataloguePath, false);
        Compare(check, "examples catalogue", AbilityExamplesAuthoring.CataloguePath, true);
    }

    static void Compare(Action<string, bool> check, string label, string path, bool includeExamples)
    {
        var catalogue = AssetDatabase.LoadAssetAtPath<AbilityCatalogue>(path);
        if (!catalogue)
        {
            check(label + " exists at " + path, false);
            return;
        }
        var code = Describe(CombatContract.Defaults()).ToList();
        var asset = Describe(catalogue.definitions).ToList();
        check(label + " matches CombatContract.Defaults()" + FirstDifference(code, asset), code.SequenceEqual(asset));
        check(label + " has includeExamples " + includeExamples, catalogue.includeExamples == includeExamples);
    }

    static string FirstDifference(IList<string> code, IList<string> asset)
    {
        for (int i = 0; i < Math.Max(code.Count, asset.Count); i++)
        {
            string expected = i < code.Count ? code[i] : "(none)";
            string actual = i < asset.Count ? asset[i] : "(none)";
            if (expected != actual) return " (definition " + i + ": asset " + actual + ", code " + expected + ")";
        }
        return string.Empty;
    }

    static IEnumerable<string> Describe(AbilitySpec[] definitions) => (definitions ?? Array.Empty<AbilitySpec>()).Select(d =>
        FormattableString.Invariant($"{(int)d.id}:{d.damage}:{d.cost}:{d.cooldown}:{d.windup}:{d.active}:{d.recovery}:{d.duration}:{d.pulse}:{d.range:R}:{d.radius:R}:{d.speed:R}:{d.halfExtents.x:R},{d.halfExtents.y:R},{d.halfExtents.z:R}"));
}
