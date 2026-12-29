using System.Text;
using UnityEngine;

/*
 * The abilities one body is carrying, and the thing that runs them.
 *
 * Split deliberately down the middle:
 *
 *   Simulate(presses, move, deltaTime) is the whole of the gameplay. It takes
 *   its input and its delta as arguments, touches no Unity time, allocates
 *   nothing, and is the only thing that changes state. Under Fusion this is
 *   called from FixedUpdateNetwork with the tick's buttons and
 *   Runner.DeltaTime by NetAbilityLoadout, which also mirrors the state it
 *   leaves behind across the wire.
 *
 *   FixedUpdate and Update are the adapter that feeds it in TestArena.
 *   FixedUpdate hands it the latched presses; Update only writes the HUD.
 *   A networked body disables this component so FixedUpdate does not run, and
 *   calls Simulate from the tick instead -- the component stays a plain
 *   MonoBehaviour because TestArena has no runner in it, which is Chris's
 *   standing decision about where a mechanic gets proved.
 *
 * That is why presses are latched rather than read. The press lands in Update,
 * which does not line up with the fixed step, so a tap between two steps would
 * otherwise be dropped. Fusion delivers the same bits in its tick input, so
 * over there the latch is NetInputCollector's rather than this one's.
 *
 * It knows nothing about what kind of body it is on. Everything it needs from
 * one is behind IAbilityBody, which is what lets the same loadout and the same
 * ability assets drive a CharacterController in TestArena and a Simple KCC
 * over the wire.
 *
 * The number of slots is the length of the array and nothing else — no
 * constant, no enum. The original gave three; the design here calls for four;
 * neither is baked into any code.
 */
public class AbilityLoadout : MonoBehaviour
{
    [Tooltip("What is assigned, in slot order. The length of this array is the number of slots.")]
    [SerializeField]
    private AbilityData[] slots = new AbilityData[4];

    [SerializeField, Required]
    private Essence essence;

    private IAbilityBody body;
    private bool[] active;

    /// Seconds left on each running timed ability, or 0 for one that runs
    /// until it is switched off. Per body, so it lives here rather than on
    /// the asset, which every body on both teams shares.
    private float[] remaining;
    private int pressed;
    private Vector2 moveInput;

    /// Why the last attempt did nothing, for the HUD. Presentation only:
    /// nothing reads it back, so it never affects the simulation.
    private string lastRefusal;

    public int SlotCount => slots != null ? slots.Length : 0;

    /// How many casts have gone through on this body, ever. Presentation
    /// watches it change rather than subscribing to an event, which is the
    /// shape a [Networked] counter will have under Fusion: a client that
    /// missed a tick still sees the number move, and nothing in the
    /// simulation has to know anybody is watching. CharacterAnimator plays a
    /// cast gesture off it.
    public int Activations { get; private set; }

    /// What the most recent successful cast was, for choosing its gesture.
    public AbilityKind LastActivatedKind { get; private set; }

    /// Which slot the most recent successful cast came out of, or -1 before
    /// anything has been cast. Presentation reads it to find out which
    /// *effect* to play, where the kind only says which gesture.
    public int LastActivatedSlot { get; private set; } = -1;
    public Essence Essence => essence;

    public AbilityData Slot(int index) =>
        slots != null && index >= 0 && index < slots.Length ? slots[index] : null;

    public bool IsActive(int index) =>
        active != null && index >= 0 && index < active.Length && active[index];

    /// Seconds left on a running timed ability, 0 for a toggle or an idle
    /// slot. Read by NetAbilityLoadout to publish it, and by the HUD.
    public float Remaining(int index) =>
        remaining != null && index >= 0 && index < remaining.Length ? remaining[index] : 0f;

    private void Awake()
    {
        body = GetComponent<IAbilityBody>();
        if (body == null)
            Debug.LogError($"{name}: AbilityLoadout has no IAbilityBody beside it, so nothing can be cast.", this);

        EnsureSlotState();
    }

    private void OnEnable() => EventBus<RoundStarted>.Subscribe(HandleRoundStarted);

    private void OnDisable()
    {
        EventBus<RoundStarted>.Unsubscribe(HandleRoundStarted);
        StopEverything();
    }

    // ------------------------------------------------------------- adapter

    /// Ask for a slot. Latched until the next simulation step consumes it, so
    /// a press between two fixed steps is not thrown away.
    public void RequestActivate(int index)
    {
        // A disabled loadout is one something else is driving from a tick, and
        // its FixedUpdate is not running to consume this. Latching a press
        // nobody reads would leave the bit set for ever and fire the moment
        // the component was ever enabled. Over the wire the press travels as
        // a button on the tick's input instead -- see NetAbilityLoadout.
        if (!enabled)
            return;

        if (index >= 0 && index < SlotCount)
            pressed |= 1 << index;
    }

    public void SetMoveInput(Vector2 input) => moveInput = input;

    private void FixedUpdate()
    {
        int presses = pressed;
        pressed = 0;
        Simulate(presses, moveInput, Time.fixedDeltaTime);
    }

    private void Update() => WriteHud();

    // ---------------------------------------------------------- simulation

    /// Re-apply this tick's passives and nothing else: no regeneration, no
    /// spending, no expiry, no activation. Safe on a machine that is not
    /// simulating, which over the wire is every client for every body.
    ///
    /// It exists because the passives scale *movement*, and a client predicts
    /// the movement of the body it owns. If only the host applied them, a body
    /// carrying Wired Reflexes would move at 1.15x on the host and 1x on the
    /// client predicting it, and the two would disagree about where it is on
    /// every tick for as long as it was carried.
    ///
    /// It is safe precisely because passives are re-applied rather than
    /// remembered. WhileAssigned is a function of what is in the slots, which
    /// is on the prefab and identical everywhere, and Sustain is a function of
    /// which slots are running, which a client is told. An ability whose
    /// WhileAssigned did something to the world rather than scaling a value
    /// would break this -- which is one more reason not to write one.
    public void ApplyScales(Vector2 move, float deltaTime)
    {
        if (body == null)
            return;

        EnsureSlotState();

        AbilityContext context = BuildContext(move, deltaTime);
        body.ResetAbilityScales();

        if (!body.CanAct)
            return;

        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] != null)
                slots[i].WhileAssigned(ref context);
        }

        for (int i = 0; i < SlotCount; i++)
        {
            if (IsActive(i) && slots[i] != null)
                slots[i].Sustain(ref context);
        }
    }

    /// One step. `presses` is a bitmask, one bit per slot, of the slots asked
    /// for this step.
    public void Simulate(int presses, Vector2 move, float deltaTime)
    {
        if (essence == null || body == null)
            return;

        // Resized here as well as in Awake because the slot array is an
        // inspector field, and changing it mid-play while tuning is exactly
        // what it is for. Without this that is an index out of range.
        EnsureSlotState();

        essence.Regenerate(deltaTime);

        AbilityContext context = BuildContext(move, deltaTime);

        // Back to neutral before the passives re-apply. Everything an
        // ability can scale is derived from what is assigned *this* tick,
        // so unassigning one simply stops it and nothing has to be undone.
        body.ResetAbilityScales();

        // A body that is out stops everything it was running and takes no new
        // orders, but its pool keeps filling, so it comes back ready.
        if (!body.CanAct)
        {
            StopEverything();
            PushReserves();
            return;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] != null)
                slots[i].WhileAssigned(ref context);
        }

        // Timed abilities run out on their own, before Sustain so an expired
        // one does not get one last tick of effect. Counted down from the
        // tick's delta rather than measured against a clock: same number of
        // ticks on every machine, and nothing to be [Networked] but this
        // array.
        ExpireTimed(ref context);

        for (int i = 0; i < SlotCount; i++)
        {
            if (IsActive(i) && slots[i] != null)
                slots[i].Sustain(ref context);
        }

        for (int i = 0; i < SlotCount; i++)
        {
            if ((presses & (1 << i)) != 0)
                TryActivate(i, ref context);
        }

        PushReserves();
    }

    /// Tick down anything running on a clock, and switch off whatever has
    /// run out.
    ///
    /// A remaining of 0 means "no duration", not "expired", which is why
    /// only entries above 0 are touched: a toggle and a burst share this
    /// array and a toggle must never be ended by it.
    private void ExpireTimed(ref AbilityContext context)
    {
        if (active == null || remaining == null)
            return;

        for (int i = 0; i < active.Length; i++)
        {
            if (!active[i] || remaining[i] <= 0f)
                continue;

            remaining[i] -= context.DeltaTime;
            if (remaining[i] > 0f)
                continue;

            remaining[i] = 0f;
            Deactivate(i, ref context);
        }
    }

    private void TryActivate(int index, ref AbilityContext context)
    {
        AbilityData ability = slots[index];
        if (ability == null)
        {
            lastRefusal = "empty slot";
            return;
        }

        // A second press on something already running switches it off, and
        // costs nothing: you are not charged to stop.
        if (ability.Sustained && active[index])
        {
            Deactivate(index, ref context);
            return;
        }

        // Reserving essence means holding it, so it has to be in hand
        // first: you cannot invest what you have already spent. Without
        // this a sustained ability starts on an empty pool and the reserve
        // eats the ceiling out from under whatever is left.
        float needed = ability.EssenceCost + ability.EssenceInvested;
        if (!essence.CanAfford(needed))
        {
            lastRefusal = $"{ability.DisplayName}: needs {needed:F0}";
            return;
        }

        essence.Spend(ability.EssenceCost);

        // Refused, so it never happened and the cost goes straight back.
        // Charging for a cast that visibly did nothing is the worst way to
        // lose a pool.
        if (!ability.Activate(ref context))
        {
            essence.Refund(ability.EssenceCost);
            lastRefusal = $"{ability.DisplayName}: nowhere to go";
            return;
        }

        lastRefusal = null;
        Activations++;
        LastActivatedKind = ability.Kind;
        LastActivatedSlot = index;

        if (!ability.Sustained)
            return;

        active[index] = true;
        remaining[index] = ability.Duration;
    }

    private void Deactivate(int index, ref AbilityContext context)
    {
        if (!active[index])
            return;

        active[index] = false;
        remaining[index] = 0f;
        if (slots[index] != null)
            slots[index].Deactivate(ref context);
    }

    /// Recomputed from scratch every step rather than adjusted as things
    /// change. It is four elements and it can never drift out of step with
    /// what is assigned and running, which an incremental total can.
    private void PushReserves()
    {
        float locked = 0f;
        float invested = 0f;
        float regenScale = 1f;

        for (int i = 0; i < SlotCount; i++)
        {
            AbilityData ability = slots[i];
            if (ability == null)
                continue;

            locked += ability.EssenceLocked;
            regenScale *= ability.AssignedRegenScale;

            if (IsActive(i))
                invested += ability.EssenceInvested;
        }

        essence.SetLocked(locked);
        essence.SetInvested(invested);
        essence.SetRegenScale(regenScale);
    }

    /// Keeps the per-slot runtime state the same length as the slot array.
    private void EnsureSlotState()
    {
        if (active == null || active.Length != SlotCount)
            active = new bool[SlotCount];

        if (remaining == null || remaining.Length != SlotCount)
            remaining = new float[SlotCount];
    }

    private AbilityContext BuildContext(Vector2 move, float deltaTime) =>
        new AbilityContext
        {
            Body = body,
            Essence = essence,
            MoveInput = move,
            DeltaTime = deltaTime,
        };

    private void StopEverything()
    {
        // A disabled or eliminated body must not keep a passive running.
        if (body != null)
            body.ResetAbilityScales();

        if (active == null)
            return;

        AbilityContext context = BuildContext(Vector2.zero, 0f);
        for (int i = 0; i < active.Length; i++)
            Deactivate(i, ref context);
    }

    /// Client side: adopt the host's view of which slots are running, and
    /// work out what that reserves. The rules have already run on the host,
    /// so nothing is re-run here -- the same arrangement Health and NetHealth
    /// use, and for the same reason.
    ///
    /// Deactivate is deliberately not called for a slot the host has switched
    /// off. Deactivate undoes what Activate did to the *world*, and on a
    /// client the world was never changed: only the host ran Activate.
    ///
    /// Only the mask travels. Everything else the HUD wants -- what is
    /// locked, what is invested, how fast the pool refills -- is a function
    /// of the mask and of what is in the slots, and the slots are on the
    /// prefab and therefore identical on every machine. So the client works
    /// them out rather than being told, which keeps three floats a tick off
    /// the wire for no loss at all.
    public void WriteActiveMask(int mask)
    {
        EnsureSlotState();

        for (int i = 0; i < active.Length; i++)
            active[i] = (mask & (1 << i)) != 0;

        PushReserves();
    }

    /// The cast counter and the slot it came from, as the host has them.
    ///
    /// Needed because only the host runs TryActivate: on a client the counter
    /// never moved, so everything watching it saw nothing. That is not only
    /// the new effects -- CharacterAnimator's cast gesture has been written
    /// since 2026-12-06 and had never once played on a client, including for
    /// your own body, because a client does not simulate its own casts
    /// either. An animation nobody watching you ever sees is the whole of
    /// what Chris meant by it not feeling like a feature.
    ///
    /// The kind is derived rather than sent: the slot indexes an array that
    /// is on the prefab, so every machine already has the ability and can ask
    /// it. Same bargain WriteActiveMask strikes.
    ///
    /// Assigns rather than increments, so a client that missed ticks lands on
    /// the right number instead of accumulating its own.
    public void WriteCasts(int count, int slot)
    {
        Activations = count;
        LastActivatedSlot = slot;

        AbilityData ability = Slot(slot);
        if (ability != null)
            LastActivatedKind = ability.Kind;
    }

    /// The running slots as a bitmask, for whoever has to put it on a wire.
    public int ActiveMask()
    {
        int mask = 0;
        for (int i = 0; i < SlotCount; i++)
        {
            if (IsActive(i))
                mask |= 1 << i;
        }

        return mask;
    }

    /// Round start is already "health back, components back on, everyone on
    /// their marks" everywhere else, so the pool comes back with them.
    private void HandleRoundStarted(RoundStarted e)
    {
        if (essence == null)
            return;

        StopEverything();
        PushReserves();
        essence.ResetPool();
        pressed = 0;
    }

    // -------------------------------------------------------- presentation

    private static readonly StringBuilder line = new StringBuilder();

    private void WriteHud()
    {
        if (essence == null)
            return;

        DebugHud.Set(
            name,
            "essence",
            $"{essence.Available:F0}/{essence.Capacity:F0}" +
            $"  spent {essence.Depleted:F0}" +
            $"  locked {essence.Reserved:F0}" +
            $"  +{essence.RegenPerSecond:F0}/s");

        line.Clear();
        for (int i = 0; i < SlotCount; i++)
        {
            AbilityData ability = slots[i];
            if (ability == null)
                continue;

            if (line.Length > 0)
                line.Append("  ");

            line.Append(i + 1).Append(' ').Append(ability.DisplayName);
            line.Append(' ').Append(ability.EssenceCost.ToString("F0"));

            if (IsActive(i))
                line.Append(" ON");
            else if (!essence.CanAfford(ability.EssenceCost))
                line.Append(" --");
        }

        if (line.Length > 0)
            DebugHud.Set(name, "slots", line.ToString());

        // Written every frame, including when there is nothing to report.
        // Skipping it on success left the last refusal on the screen for
        // ever, so the line still said "nowhere to go" long after the next
        // cast had gone through -- which is a HUD that invents a bug.
        DebugHud.Set(name, "cast", string.IsNullOrEmpty(lastRefusal) ? "ready" : lastRefusal);
    }
}
