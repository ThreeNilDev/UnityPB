using System.Collections.Generic;
using UnityEngine;

/*
 * Chooses what this bot is trying to do by scoring its options and running
 * the winner. Sets intent only — the cover states do the actual work, the
 * same way PlayerInputReader does for a human.
 *
 * Registers itself in Awake/OnDestroy rather than OnEnable/OnDisable: a bot
 * that has been eliminated is still a bot, and the tuning panel should keep
 * showing it.
 */
[RequireComponent(typeof(PlayerStateMachine))]
public class BotDecision : MonoBehaviour
{
    private static readonly List<BotDecision> all = new List<BotDecision>();
    public static IReadOnlyList<BotDecision> All => all;

    [SerializeField, Required]
    private PlayerStateMachine stateMachine;

    [SerializeField, Required]
    private BotVision vision;

    [SerializeField, Required]
    private BotHearing hearing;

    [SerializeField, Required]
    private BotCover cover;

    [SerializeField, Required]
    private Combatant self;

    [Header("Timing")]
    [Tooltip("Seconds between decisions. Lower is more reactive and more expensive.")]
    [SerializeField]
    private float evaluateInterval = 0.25f;

    [Tooltip("Bonus given to the action already running, so it does not flip-flop.")]
    [SerializeField]
    private float stickiness = 0.15f;

    [Header("Role weights")]
    [SerializeField]
    private float holdWeight = 1f;

    [SerializeField]
    private float peekWeight = 1f;

    [Tooltip("How keen this bot is to move up. A back anchor wants this low.")]
    [SerializeField]
    private float pushWeight = 3f;

    [Header("Peeking")]
    [Tooltip("Seconds peeked out before the urge to duck back is at full strength.")]
    [SerializeField]
    private float exposureRamp = 2.5f;

    [Tooltip("Seconds of exposure shed per second tucked in. 1 recovers as fast as it builds.")]
    [SerializeField]
    private float exposureRecovery = 1f;

    private BotAction[] actions;
    private float[] scores;
    private BotAction current;
    private float nextEvaluate;

    public PlayerStateMachine StateMachine => stateMachine;
    public BotVision Vision => vision;
    public BotHearing Hearing => hearing;
    public BotCover Cover => cover;
    public TeamId TeamId => self.TeamId;
    public bool IsEliminated => self.IsEliminated;

    public float HoldWeight
    {
        get => holdWeight;
        set => holdWeight = value;
    }
    public float PeekWeight
    {
        get => peekWeight;
        set => peekWeight = value;
    }
    public float PushWeight
    {
        get => pushWeight;
        set => pushWeight = value;
    }
    public float ExposureRamp
    {
        get => exposureRamp;
        set => exposureRamp = Mathf.Max(0.1f, value);
    }
    public float ExposureRecovery
    {
        get => exposureRecovery;
        set => exposureRecovery = Mathf.Max(0f, value);
    }
    public float Stickiness
    {
        get => stickiness;
        set => stickiness = Mathf.Max(0f, value);
    }

    /// Seconds since this bot last actually saw an enemy.
    public float TimeSinceSeen { get; private set; }

    private void Awake()
    {
        all.Add(this);

        actions = new BotAction[] { new HoldAction(), new PeekAction(), new AdvanceAction() };

        scores = new float[actions.Length];
    }

    private void Start()
    {
        // Start, not Awake: Combatant resolves its Team in its own Awake, and
        // component order within a GameObject is undefined.
        DebugHud.Tint(
            name,
            self.TeamId == TeamId.Red ? new Color(1f, 0.55f, 0.5f) : new Color(0.55f, 0.75f, 1f)
        );
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    // Both: a bot alive at round start hears RoundStarted, but an eliminated
    // one is disabled and only comes back on (OnEnable) partway through it.
    private void OnEnable()
    {
        EventBus<RoundStarted>.Subscribe(HandleRoundStarted);
        ResetForRound();
    }

    private void OnDisable() => EventBus<RoundStarted>.Unsubscribe(HandleRoundStarted);

    private void HandleRoundStarted(RoundStarted e) => ResetForRound();

    /// A new round is a clean slate. Without this a bot moved to its spawn
    /// point mid-run read the run as failed, blacklisted that bunker and sat
    /// out a cooldown on the start line; peek exposure and time-since-seen
    /// carried over too. Fresh actions carry no state from the last round.
    private void ResetForRound()
    {
        current?.Exit(this);
        current = null;

        actions = new BotAction[] { new HoldAction(), new PeekAction(), new AdvanceAction() };

        TimeSinceSeen = 0f;
        nextEvaluate = 0f;
    }

    private void Update()
    {
        TimeSinceSeen = vision.CanSeeTarget ? 0f : TimeSinceSeen + Time.deltaTime;

        if (Time.time >= nextEvaluate)
        {
            nextEvaluate = Time.time + evaluateInterval;
            Evaluate();
        }

        current?.Tick(this);
    }

    private void Evaluate()
    {
        BotAction best = null;
        float bestScore = float.MinValue;

        for (int i = 0; i < actions.Length; i++)
        {
            float score = actions[i].Score(this);
            if (actions[i] == current)
                score += stickiness;

            scores[i] = score;

            if (score > bestScore)
            {
                bestScore = score;
                best = actions[i];
            }
        }

        if (best != current)
        {
            current?.Exit(this);
            current = best;
            current?.Enter(this);
        }

        ReportScores();
    }

    public void SetWeights(float hold, float peek, float push)
    {
        holdWeight = hold;
        peekWeight = peek;
        pushWeight = push;
    }

    /// Every live-tunable value, so the tuning panel's copy buttons can't
    /// fall behind when a new one is added. Except the lane: copying that
    /// would stack the whole team in one lane, the opposite of the point.
    public void CopyTuningFrom(BotDecision other)
    {
        SetWeights(other.holdWeight, other.peekWeight, other.pushWeight);
        exposureRamp = other.exposureRamp;
        exposureRecovery = other.exposureRecovery;
        stickiness = other.stickiness;
        cover.ForwardPreference = other.cover.ForwardPreference;
        cover.OffLaneCost = other.cover.OffLaneCost;
    }

    public string TuningLine() =>
        $"hold {holdWeight:F2}  peek {peekWeight:F2}  push {pushWeight:F2}  " +
        $"ramp {exposureRamp:F2}  recovery {exposureRecovery:F2}  sticky {stickiness:F2}  |  " +
        $"BotCover: forward {cover.ForwardPreference:F0}  lane {cover.Lane}  off-lane {cover.OffLaneCost:F0}";

    /// Winner plus every score that lost, e.g. "push h0.40 p0.30 a1.50".
    public string ScoreLine()
    {
        if (actions == null)
            return "not started";

        string line = string.Empty;

        for (int i = 0; i < actions.Length; i++)
            line += $"{(actions[i] == current ? "*" : " ")}{actions[i].Name[0]}{scores[i]:F2}";

        return line;
    }

    /// There is no point peeking at an empty field.
    public bool AnyEnemyAlive()
    {
        IReadOnlyList<Combatant> combatants = Combatant.All;
        for (int i = 0; i < combatants.Count; i++)
            if (!combatants[i].IsEliminated && self.IsEnemyOf(combatants[i]))
                return true;

        return false;
    }

    /// Counting ourselves. Pushing past halfway without this is how you get traded out.
    public bool HasNumbersAdvantage()
    {
        int friends = 0;
        int enemies = 0;

        IReadOnlyList<Combatant> combatants = Combatant.All;
        for (int i = 0; i < combatants.Count; i++)
        {
            Combatant c = combatants[i];
            if (c.IsEliminated)
                continue;

            if (self.IsEnemyOf(c))
                enemies++;
            else
                friends++;
        }

        return friends > enemies;
    }

    [
        System.Diagnostics.Conditional("UNITY_EDITOR"),
        System.Diagnostics.Conditional("DEVELOPMENT_BUILD")
    ]
    private void ReportScores()
    {
        DebugHud.Set(name, "decide", ScoreLine());
    }
}
