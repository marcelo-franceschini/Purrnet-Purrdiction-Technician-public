using System;
using System.Linq;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEngine;

public static class AbilityMotionAuthoring
{
    // Generic clips with explicit root Transform position curves. Humanoid deltaPosition
    // is intentionally not sampled from a live Animator or used as a gameplay clock.
    public static AbilityMotionProfile Bake(AnimationClip clip,string rootPath,string assetPath)
    {
        if(EditorApplication.isPlaying||!clip||clip.length<=0)throw new InvalidOperationException("Use a nonempty clip in Edit Mode.");
        if(string.IsNullOrEmpty(assetPath)||!assetPath.StartsWith("Assets/Game/",StringComparison.Ordinal)||!assetPath.EndsWith(".asset",StringComparison
            .Ordinal))
            throw new ArgumentException("Create the profile under Assets/Game with an .asset extension.");
        var bindings=AnimationUtility.GetCurveBindings(clip);
        AnimationCurve Curve(string property)
        {
            var matches=bindings.Where(b=>b.type==typeof(Transform)&&b.path==rootPath&&b.propertyName==property).ToArray();
            return matches.Length==1?AnimationUtility.GetEditorCurve(clip,matches[0]):null;
        }
        var x=Curve("m_LocalPosition.x");
        var z=Curve("m_LocalPosition.z");
        if(x==null&&
            z==null)throw new InvalidOperationException("Clip has no explicit horizontal root Transform position curves; export a supported generic motion " +
            "curve first.");
        Vector2 Position(float time)=>new Vector2(x?.Evaluate(time)??0,z?.Evaluate(time)??0);
        Vector2 start=Position(0),end=Position(clip.length)-start;
        float length=end.magnitude;
        if(length<.01f)throw new InvalidOperationException("Clip has no useful forward root displacement.");
        Vector2 direction=end/length;
        var samples=new float[13];
        for(int i=0;i<samples.Length;i++)
        {
            var delta=Position(clip.length*i/(samples.Length-1))-start;
            float forward=Vector2.Dot(delta,direction);
            if((delta-direction*forward).magnitude>.05f*length)
                throw new InvalidOperationException("Curved/sideways root paths are outside the forward lunge contract.");
            samples[i]=forward/length;
        }
        samples[0]=0;
        samples[samples.Length-1]=1;
        var profile=ScriptableObject.CreateInstance<AbilityMotionProfile>();
        try
        {
            profile.progress=samples;
            profile.sourceClipGuid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(clip));
            profile.Validate();
            if(AssetDatabase.LoadMainAssetAtPath(assetPath)
                )throw new InvalidOperationException("Choose an unused asset path; do not overwrite a motion profile implicitly.");
            AssetDatabase.CreateAsset(profile,assetPath);
            AssetDatabase.SaveAssets();
            return profile;
        }
        catch
        {
            UnityEngine.Object.DestroyImmediate(profile);
            throw;
        }
    }
}
