using System.Reflection;
using UnityEngine;

/*
 * Sets a serialised private field on a component that was built at runtime.
 *
 * The editor builders do this with SerializedObject, which is the right tool
 * there and is known risk 2 in CLAUDE.md: never set a C# *property* by
 * reflection, because Hitbox.Zone is get-only over a `zone` field and that is
 * exactly what broke an earlier builder.
 *
 * This is the runtime version of the same job, and it is narrower on purpose:
 * fields only, never properties, so the risk that rule is about cannot arise
 * here either. SerializedObject is editor-only, and a HUD assembled in a built
 * player has no other way to fill in a [SerializeField] that the inspector
 * would normally have filled in before play.
 *
 * A missing field is an error rather than a silent default, because the whole
 * failure mode of wiring by name is that a rename compiles and then quietly
 * does nothing.
 */
public static class RuntimeWire
{
    public static void Set(Object target, string field, object value)
    {
        if (target == null)
            return;

        FieldInfo info = target.GetType().GetField(field,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        if (info == null)
        {
            Debug.LogError(
                $"RuntimeWire: {target.GetType().Name} has no field '{field}', so it is left at "
                + "its default and whatever depends on it will misbehave. A rename needs "
                + "following through to whoever wired it.", target);
            return;
        }

        info.SetValue(target, value);
    }
}
