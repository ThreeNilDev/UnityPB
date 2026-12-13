using TMPro;
using UnityEngine;

/*
 * The screen beside the firing line: what the last shot hit, what it took
 * off, how far it flew, and the tally since the last reset.
 *
 * Two readouts, because one cannot be in both places at once. The board is at
 * the firing line, where the shooter is standing and can read small text; the
 * far label is one word in half-metre letters on the wall behind the target,
 * readable at 45 m, where a line of statistics would be a grey smudge. Same
 * data, picked for the distance it is read from.
 *
 * Colours match HitboxView's zone draw on purpose: if the zone view is on,
 * the box that lit up and the word on the board are the same colour, so the
 * two confirm each other at a glance instead of having to be cross-read.
 *
 * Text is rewritten only when something changes, never per frame, because
 * setting a TMP string rebuilds the mesh. TargetDummy.Hits is the one number
 * watched for that; it is why it exists.
 */
public class RangeBoard : MonoBehaviour
{
    [SerializeField] private TargetDummy dummy;
    [SerializeField] private ShootingRange range;

    [Header("At the firing line")]
    [SerializeField] private TMP_Text zoneLabel;
    [SerializeField] private TMP_Text shotLabel;
    [SerializeField] private TMP_Text healthLabel;
    [SerializeField] private TMP_Text tallyLabel;

    [Header("On the far wall")]
    [SerializeField] private TMP_Text farLabel;

    [SerializeField] private Color headColour = new Color(1f, 0.35f, 0.35f);
    [SerializeField] private Color torsoColour = new Color(1f, 0.76f, 0.26f);
    [SerializeField] private Color legColour = new Color(0.45f, 0.72f, 1f);
    [SerializeField] private Color armColour = new Color(0.45f, 0.92f, 0.56f);
    [SerializeField] private Color idleColour = new Color(0.55f, 0.58f, 0.62f);

    private int shownHits = -1;
    private float shownHealth = -1f;
    private float shownDistance = -1f;
    private bool shownOut;

    private void Start() => Redraw();

    private void Update()
    {
        if (dummy == null)
            return;

        bool down = dummy.Health != null && dummy.Health.IsEliminated;
        float hp = dummy.Health != null ? dummy.Health.Current : 0f;
        float set = range != null ? range.Distance : 0f;

        if (dummy.Hits == shownHits && hp == shownHealth && down == shownOut && set == shownDistance)
            return;

        shownHits = dummy.Hits;
        shownHealth = hp;
        shownOut = down;
        shownDistance = set;
        Redraw();
    }

    private void Redraw()
    {
        if (dummy == null)
            return;

        bool any = dummy.Hits > 0;
        Color colour = any ? ColourFor(dummy.LastZone) : idleColour;

        if (zoneLabel != null)
        {
            zoneLabel.SetText(any ? Word(dummy.LastZone) : "NO HITS");
            zoneLabel.color = colour;
        }

        if (farLabel != null)
        {
            farLabel.SetText(any ? Word(dummy.LastZone) : "READY");
            farLabel.color = colour;
        }

        // The two numbers that say what the shot was worth. Damage to one
        // decimal because falloff makes it fractional — 20 at the line, about
        // 11 at the far corner — and rounding it to 20 and 11 would hide the
        // slope that is the whole reason for the lane.
        if (shotLabel != null)
        {
            shotLabel.SetText(any
                ? $"{dummy.LastDamage:0.#} damage at {dummy.LastDistance:0.#} m"
                : $"target at {shownDistance:0.#} m");
        }

        if (healthLabel != null)
        {
            Health h = dummy.Health;
            healthLabel.SetText(h == null
                ? string.Empty
                : h.IsEliminated ? "OUT" : $"{h.Current:0} / {h.Max:0}");
            healthLabel.color = h != null && h.IsEliminated ? headColour : idleColour;
        }

        if (tallyLabel != null)
        {
            tallyLabel.SetText(
                $"{dummy.Hits} hits, {dummy.TotalDamage:0.#} total\n" +
                $"head {dummy.HitsOn(HitZone.Head)}   " +
                $"torso {dummy.HitsOn(HitZone.Torso)}   " +
                $"arm {dummy.HitsOn(HitZone.Arm)}   " +
                $"legs {dummy.HitsOn(HitZone.Legs)}");
        }
    }

    private static string Word(HitZone zone)
    {
        switch (zone)
        {
            case HitZone.Head: return "HEAD";
            case HitZone.Legs: return "LEGS";
            case HitZone.Arm: return "ARM";
            default: return "TORSO";
        }
    }

    private Color ColourFor(HitZone zone)
    {
        switch (zone)
        {
            case HitZone.Head: return headColour;
            case HitZone.Legs: return legColour;
            case HitZone.Arm: return armColour;
            default: return torsoColour;
        }
    }
}
