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
