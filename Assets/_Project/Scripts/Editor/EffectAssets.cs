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
    private const string DissolvePath = "Assets/_Project/Materials/Dissolve.mat";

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

    /// The dissolve. Ported from Chris's price-ceiling item dissolve; see
    /// Shaders/Dissolve.shader. Nothing uses this yet — wiring it to the
    /// teleport means the bodies render with it instead of Standard, which is
    /// a change to how every body looks and so is Chris's call.
    public static Material DissolveMaterial() =>
        LoadOrCreate(DissolvePath, "UnityPB/Dissolve");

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
