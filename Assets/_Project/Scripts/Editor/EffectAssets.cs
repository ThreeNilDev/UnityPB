using UnityEditor;
using UnityEngine;

/*
 * The one material the ability effects draw with, generated once and shared
 * by both scenes.
 *
 * It is a generated *asset* rather than a material made at runtime, and that
 * is the whole reason this file exists. A runtime `new Material(Shader.Find(
 * "Sprites/Default"))` works in the editor and comes back null in a build:
 * the shader is only included if something in the build references it, and
 * nothing would. An asset on disk that the prefabs point at is a reference,
 * so the shader ships.
 *
 * Unlit and transparent, because a streak and a trail are light rather than
 * surfaces -- shading them would make them look like painted cardboard
 * standing in the air. The colour comes from the LineRenderer's own gradient
 * as vertex colours, so one material serves every effect and the components
 * decide what colour they are.
 */
public static class EffectAssets
{
    private const string Path = "Assets/_Project/Materials/AbilityEffect.mat";
    private const string PortalPath = "Assets/_Project/Materials/Portal.mat";
    private const string SparkPath = "Assets/_Project/Materials/AbilitySpark.mat";

    /// The spiral tunnel, for the ends of a teleport. Ported from Chris's
    /// price-ceiling portal; see Shaders/Portal.shader.
    ///
    /// Generated as an asset for exactly the reason in this file's header, and
    /// it matters more for a project shader than for a built-in one: nothing
    /// else in the project references UnityPB/Portal, so without a material on
    /// disk pointing at it the shader is stripped from the build and
    /// Shader.Find returns null on the phone while working perfectly in the
    /// editor. That is the hit-zone bug again, which cost a round of
    /// screenshots to find the first time.
    public static Material PortalMaterial() =>
        LoadOrCreate(PortalPath, "UnityPB/Portal");

    /// Additive, for the embers a teleport leaves behind.
    ///
    /// A second material rather than reusing the line one, because the two
    /// want opposite blends. The streak is alpha-blended, which is right for
    /// a solid-looking ribbon; an ember is light, and alpha-blended light
    /// over a dark floor is a grey square. Additive is what makes a spark
    /// read as hot. Chris, from the original: "i also noticed there are these
    /// artifacts/particles after the light".
    ///
    /// Generated as an asset for the reason in this file's header. These are
    /// built-in shaders, but "built-in" does not mean "always in the build":
    /// a legacy particle shader nothing references is stripped exactly like a
    /// project one.
    public static Material SparkMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(SparkPath);
        if (existing != null)
            return existing;

        string[] candidates =
        {
            "Legacy Shaders/Particles/Additive",
            "Particles/Additive",
            "Mobile/Particles/Additive",
        };

        Shader shader = null;
        foreach (string name in candidates)
        {
            shader = Shader.Find(name);
            if (shader != null)
                break;
        }

        if (shader == null)
        {
            Debug.LogWarning(
                "EffectAssets: found no additive particle shader, so a teleport's embers will " +
                "fall back to the alpha-blended line material. They will still be there, just " +
                "duller. Add this pipeline's additive unlit shader to SparkMaterial.");
            return null;
        }

        var material = new Material(shader) { color = Color.white };
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SparkPath));
        AssetDatabase.CreateAsset(material, SparkPath);
        return material;
    }

    // No DissolveMaterial here, deliberately. A body needs a material per team
    // colour rather than one shared one, so the dissolve materials are made by
    // each builder's MakeBodyMaterial instead -- and those are what keep
    // UnityPB/Dissolve referenced by the build, which is the job this file
    // exists to do. One shared dissolve material would have been dead weight
    // and a second place to look.

    private static Material LoadOrCreate(string path, string shaderName)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;

        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError(
                $"EffectAssets: no shader named {shaderName}, so {path} cannot be made. " +
                "It should be under Assets/_Project/Shaders; check the console for a " +
                "compile error in it, since a shader that fails to compile is not found.");
            return null;
        }

        var material = new Material(shader);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// Unlit, transparent, vertex-coloured. Loaded if it is already there, so
    /// rebuilding a scene does not hand out a new GUID and break the other
    /// scene's reference to it -- the same trap CharacterBuilder.LoadAvatar
    /// exists to avoid.
    public static Material LineMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(Path);
        if (existing != null)
            return existing;

        Shader shader = FindShader();
        if (shader == null)
        {
            Debug.LogError(
                "EffectAssets: found none of the built-in transparent shaders, so ability effects " +
                "will draw in magenta. This project is built-in render pipeline; if that has " +
                "changed, add the pipeline's unlit shader to FindShader.");
            return null;
        }

        var material = new Material(shader) { color = Color.white };
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
        AssetDatabase.CreateAsset(material, Path);
        return material;
    }

    /// In order of preference. Sprites/Default is first because it is the one
    /// that is present in every Unity install and every pipeline, multiplies
    /// vertex colour by tint, and writes no depth -- which is what stops two
    /// crossing trails from cutting holes in each other.
    private static Shader FindShader()
    {
        string[] candidates =
        {
            "Sprites/Default",
            "Particles/Standard Unlit",
            "Legacy Shaders/Particles/Alpha Blended",
            "Unlit/Transparent",
        };

        foreach (string name in candidates)
        {
            Shader shader = Shader.Find(name);
            if (shader != null)
                return shader;
        }

        return null;
    }
}
