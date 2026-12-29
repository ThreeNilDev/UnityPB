using UnityEngine;

/*
 * Pushes a dissolve amount, and an origin to measure it from, at every
 * renderer under one root.
 *
 * Not a component. It is the four lines that actually talk to the shader,
 * pulled out of BodyDissolve on 2026-12-29 when the casting hand turned out to
 * need the same writing on a completely different clock -- the body dissolves
 * in once, over 0.3 s, where the hand goes out, waits and comes back. Two
 * curves, one way of writing them.
 *
 * Everything goes through a MaterialPropertyBlock, and that is not an
 * optimisation. Bodies share their materials -- one per team colour, not one
 * per player -- so writing to the material would dissolve every body of that
 * colour at once, and assigning to renderer.material in play mode leaks a
 * fresh clone per renderer per cast.
 *
 * _Origin is why anything outside the shader is needed at all. The mannequin
 * is forty-odd primitives parented to bones, each with its own object space,
 * so the shader works in world space minus the body's own origin -- and only
 * something attached to the body knows where that is. It has to be written
 * every frame of the effect, because the body moves.
 *
 * On a material that is not the dissolve shader every write is silently
 * ignored, so this is safe to point at anything.
 */
public sealed class DissolveWriter
{
    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    private static readonly int OriginId = Shader.PropertyToID("_Origin");

    private readonly Renderer[] renderers;
    private MaterialPropertyBlock block;

    /// True while something other than solid has been written, so a caller
    /// knows it still owes one last write of zero. Deliberately not "is an
    /// effect running": an effect that ends on exactly 0 has nothing left to
    /// clear, and one that is interrupted has.
    public bool Dirty { get; private set; }

    /// Collected once, with includeInactive, because both users point this at
    /// something that spends time switched off -- your own body before third
    /// person reveals it, and the casting hand between casts.
    public DissolveWriter(GameObject root)
    {
        renderers = root != null
            ? root.GetComponentsInChildren<Renderer>(true)
            : System.Array.Empty<Renderer>();
    }

    public void Write(Vector3 origin, float dissolve)
    {
        if (renderers == null)
            return;

        block ??= new MaterialPropertyBlock();

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
                continue;

            r.GetPropertyBlock(block);
            block.SetFloat(DissolveId, dissolve);
            block.SetVector(OriginId, new Vector4(origin.x, origin.y, origin.z, 0f));
            r.SetPropertyBlock(block);
        }

        Dirty = dissolve > 0f;
    }
}
