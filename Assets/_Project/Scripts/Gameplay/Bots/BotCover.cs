using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/*
 * Finds cover. Does not decide when to use it — that is BotDecision's job.
 */
public class BotCover : MonoBehaviour
{
    [SerializeField, Required]
    private Combatant self;

    [SerializeField]
    private float searchRadius = 25f;

    // Was advanceWeight, which read like a twin of BotDecision's pushWeight.
    // FormerlySerializedAs keeps the values already set in the scene and prefabs.
    [Tooltip("Which bunker, not whether to move (that's Push on BotDecision). " +
             "Metres of extra running the whole length of the field is worth: " +
             "low hops to the nearest bunker ahead, high makes long runs to deep ones.")]
    [SerializeField, FormerlySerializedAs("advanceWeight")]
    private float forwardPreference = 8f;

    [SerializeField]
    private float occupiedRadius = 1.5f;

    [Header("Lanes")]
    [Tooltip("Which side of the field this bot plays, seen from its own end. Any turns lanes off. " +
             "Overwritten by the spawn point's lane each round while Spawner applies role presets.")]
    [SerializeField]
    private Lane lane = Lane.Any;

    [Tooltip("Metres of extra running a bunker one whole lane outside this bot's lane counts as. " +
             "A cost, not a ban: if its own lane has nothing ahead, the bot still crosses over.")]
    [SerializeField, Min(0f)]
    private float offLaneCost = 15f;

    public float ForwardPreference
    {
        get => forwardPreference;
        set => forwardPreference = Mathf.Max(0f, value);
    }

    public Lane Lane
    {
        get => lane;
        set => lane = value;
    }

    public float OffLaneCost
    {
        get => offLaneCost;
        set => offLaneCost = Mathf.Max(0f, value);
    }

    /// Best cover within reach that is further up the field than minAdvance,
    /// ignoring the one already occupied (exclude) and one that failed (avoid).
    public CoverSegment FindCover(CoverSegment exclude, CoverSegment avoid, float minAdvance)
    {
        IReadOnlyList<CoverSegment> all = CoverSegment.All;
        FieldLayout field = FieldLayout.Current;

        CoverSegment best = null;
        float bestScore = float.MinValue;
        float bestSide = 0f;

        int tooFar = 0;
        int taken = 0;
        int behind = 0;
        int offLane = 0;

        for (int i = 0; i < all.Count; i++)
        {
            CoverSegment segment = all[i];
            if (segment == exclude || segment == avoid)
                continue;

            float t = segment.ClosestT(transform.position);
            Vector3 facing = segment.ChooseFacing(self.TeamId, transform.position);
            Vector3 stand = segment.StandPosition(t, facing);
            Vector3 onLine = segment.PositionAt(t);

            float distance = Vector3.Distance(transform.position, stand);
            float advance = AdvanceOf(onLine);

            if (distance > searchRadius) { tooFar++; continue; }
            if (advance <= minAdvance)   { behind++; continue; }
            if (IsOccupied(stand))       { taken++;  continue; }

            // Measured on the cover line, like advance, so the side we
            // approach from doesn't move a bunker between lanes.
            float miss = field != null ? field.LaneMiss(onLine, self.TeamId, lane) : 0f;
            if (miss > 0f)
                offLane++;

            float score = advance * forwardPreference - distance - miss * offLaneCost;

            if (score > bestScore)
            {
                bestScore = score;
                best = segment;
                bestSide = field != null ? field.Side(onLine, self.TeamId) : 0f;
            }
        }

        ReportPick(best, bestSide, all.Count, tooFar, behind, taken, offLane);
        return best;
    }

    /// e.g. "Bunker_Snake  side -0.72  [Left lane, 3 off]". Side is -1 at our
    /// left side line, +1 at our right.
    [
        System.Diagnostics.Conditional("UNITY_EDITOR"),
        System.Diagnostics.Conditional("DEVELOPMENT_BUILD")
    ]
    private void ReportPick(CoverSegment best, float side, int count, int tooFar, int behind, int taken, int offLane)
    {
        if (best == null)
        {
            DebugHud.Set(name, "pick", $"none ({count} segs, {tooFar} far, {behind} back, {taken} taken)");
            return;
        }

        // Segments are all called "CoverSegment"; the bunker they sit on is the useful name.
        string bunker = best.transform.parent != null ? best.transform.parent.name : best.name;
        string lanes = lane == Lane.Any ? "no lane" : $"{lane} lane, {offLane} off";

        DebugHud.Set(name, "pick", $"{bunker}  side {side:+0.00;-0.00}  [{lanes}]");
    }

    /// How far up the field a segment is, 0 at our end, 1 at theirs.
    ///
    /// Measured on the cover line, not the stand position. The stand position
    /// is on whichever side we approach from, so two bunkers at the same depth
    /// each looked further forward than the other, and bots ping-ponged.
    public float AdvanceOf(CoverSegment segment)
    {
        if (segment == null)
            return 0f;

        return AdvanceOf(segment.PositionAt(segment.ClosestT(transform.position)));
    }

    private float AdvanceOf(Vector3 position)
    {
        return FieldLayout.Current != null
            ? FieldLayout.Current.Advance(position, self.TeamId)
            : 0f;
    }

    /// Someone standing there now, or a bot already running there. Without the
    /// second check two bots pick the same bunker in the same instant and
    /// arrive on top of each other.
    private bool IsOccupied(Vector3 stand)
    {
        float sqrRadius = occupiedRadius * occupiedRadius;

        IReadOnlyList<Combatant> all = Combatant.All;
        for (int i = 0; i < all.Count; i++)
        {
            Combatant c = all[i];
            if (c == self || c.IsEliminated)
                continue;
            if ((c.transform.position - stand).sqrMagnitude < sqrRadius)
                return true;
        }

        IReadOnlyList<BotDecision> bots = BotDecision.All;
        for (int i = 0; i < bots.Count; i++)
        {
            BotDecision other = bots[i];
            if (other.gameObject == gameObject || other.IsEliminated)
                continue;

            Vector3? heading = other.StateMachine.CoverDestination;
            if (heading.HasValue && (heading.Value - stand).sqrMagnitude < sqrRadius)
                return true;
        }

        return false;
    }
}