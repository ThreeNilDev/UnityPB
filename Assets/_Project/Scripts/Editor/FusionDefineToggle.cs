using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/*
 * Turns the networking code on once Photon Fusion 2 and the Simple KCC addon
 * are imported, and off again if they are removed.
 *
 * The networking scripts are wrapped in #if UNITYPB_FUSION. The Photon SDK
 * isn't committed to this repo, so without the switch a fresh clone would
 * open with compile errors and the single-player arena wouldn't build either.
 */
[InitializeOnLoad]
public static class FusionDefineToggle
{
    public const string Define = "UNITYPB_FUSION";

    private static readonly NamedBuildTarget[] Targets =
    {
        NamedBuildTarget.Standalone,
        NamedBuildTarget.Android,
        NamedBuildTarget.iOS,
        NamedBuildTarget.Server,
    };

    static FusionDefineToggle()
    {
        bool present = TypeExists("Fusion.NetworkRunner") && TypeExists("Fusion.Addons.SimpleKCC.SimpleKCC");

        foreach (NamedBuildTarget target in Targets)
            SetDefine(target, present);
    }

    private static bool TypeExists(string fullName) =>
        AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(fullName, false) != null);

    private static void SetDefine(NamedBuildTarget target, bool on)
    {
        string current = PlayerSettings.GetScriptingDefineSymbols(target);
        string[] symbols = current.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();
        bool has = symbols.Contains(Define);
        if (has == on)
            return;

        string[] updated = on ? symbols.Append(Define).ToArray() : symbols.Where(s => s != Define).ToArray();
        PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", updated));
        Debug.Log(on
            ? $"FusionDefineToggle: Photon Fusion and Simple KCC found, networking code switched on ({target.TargetName})."
            : $"FusionDefineToggle: Photon Fusion or Simple KCC missing, networking code switched off ({target.TargetName}).");
    }
}
