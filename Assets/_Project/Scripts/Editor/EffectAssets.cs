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
    private const string HandPath = "Assets/_Project/Materials/Hand.mat";
    private const string SkinPath = "Assets/_Project/Materials/HandSkin.mat";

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

    /// The casting hand's, on the dissolve shader and tuned for something the
    /// size of a hand.
    ///
    /// A separate material rather than a body one, because every number in the
    /// dissolve is in metres and the two are an order of magnitude apart. At
    /// the body's `_NoiseScale` of 6 one noise cell is about 17 cm, so a whole
    /// hand sits inside one and simply pops; and `_SweepTop` of 1.8 is a
    /// person's height, which across 10 cm of palm is no sweep at all. So the
    /// noise goes fine enough to break up a finger and the sweep is set to the
    /// hand's own span.
    ///
    /// Two of them, not one: the glove and the skin. Chris, on the first
    /// version: "its so dark it doesnt really look like a hand". It was one
    /// near-black material over the whole thing, so a hand-shaped silhouette
    /// was all there was to go on -- and the reference is a fingerless glove
    /// with bare fingers coming out of it, which is most of what makes it
    /// read as a hand rather than a dark shape. The glove is also a good deal
    /// lighter than it was, because this is lit by whatever the room has and
    /// a first-person hand is usually in its own shadow.
    ///
    /// Shared by every body, unlike the per-team body ones: there is only
    /// ever one casting hand on screen, your own.
    public static Material HandMaterial() => CastHandMaterial(HandPath, new Color(0.34f, 0.35f, 0.39f));

    /// The bare fingers coming out of the glove. See HandMaterial.
    public static Material SkinMaterial() => CastHandMaterial(SkinPath, new Color(0.82f, 0.66f, 0.56f));

    private static Material CastHandMaterial(string path, Color colour)
    {
        // A grey hand beats no hand. If the dissolve shader will not compile
        // the whole effect is broken and the builders already say so loudly;
        // what must not also happen is the gesture drawing in magenta, or not
        // at all, on top of it.
        Shader dissolve = Shader.Find("UnityPB/Dissolve") ?? Shader.Find("Standard");
        if (dissolve == null)
        {
            Debug.LogError(
                "EffectAssets: no UnityPB/Dissolve and no Standard shader, so the casting hand " +
                "has no material at all. Check the console for a compile error in " +
                "Assets/_Project/Shaders/Dissolve.shader.");
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(dissolve);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != dissolve)
        {
            // Reassigned every build, like the builders' MakeBodyMaterial: a
            // material on disk keeps its own shader, so one made before the
            // hand had a dissolve would never pick it up.
            mat.shader = dissolve;
        }

        mat.color = colour;

        mat.SetFloat("_NoiseScale", 55f);
        mat.SetFloat("_Sweep", 0.2f);
        mat.SetFloat("_SweepBottom", -0.06f);
        mat.SetFloat("_SweepTop", 0.1f);

        // Wider than a body's, because the burning band is a fraction of the
        // dissolve rather than a distance: a third of something on screen for
        // a sixth of a second is what makes it register at all.
        mat.SetFloat("_EdgeWidth", 0.3f);
        mat.SetFloat("_Sparkle", 1f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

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
