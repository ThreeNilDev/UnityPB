using System;
using UnityEngine;

public class PlayerStateMachine : MonoBehaviour
{
    [SerializeField]
    private PlayerMovement movement;

    [SerializeField]
    private Marker marker;

    [SerializeField]
    private PlayerLook look;

    [SerializeField]
    private PlayerStance stance;

    [SerializeField]
    private CoverSettings coverSettings;

    public PlayerMovement Movement => movement;
    public Marker Marker => marker;
    public PlayerLook Look => look;
    public PlayerStance StanceController => stance;

    public event Action<bool> InCoverChanged;

    [SerializeField, Required]
    private Combatant combatant;
    public TeamId TeamId => combatant != null ? combatant.TeamId : TeamId.None;

    public string CurrentStateName => current?.GetType().Name ?? "none";

    public FreeState Free { get; private set; }
    public RunningToCoverState RunningToCover { get; private set; }
    public LateralCoverState LateralCover { get; private set; }
    public ProneCoverState ProneCover { get; private set; }

    public bool InCover => current is CoverStateBase;
    public bool MovingToCover => current == RunningToCover;
    public Vector3? CoverDestination => MovingToCover ? RunningToCover.Destination : (Vector3?)null;
    public CoverSegment CurrentCover => (current as CoverStateBase)?.Cover;

    public Vector3? KnownThreat { get; private set; }

    public void SetKnownThreat(Vector3? position) => KnownThreat = position;

    public Vector3 CurrentCoverFacing => (current as CoverStateBase)?.Facing ?? transform.forward;

    public Vector2 MoveIntent { get; private set; }
    public bool FireIntent { get; private set; }
    public bool StanceButtonPressed { get; private set; }
    public bool StanceButtonHeld { get; private set; }
    public bool JumpPressed { get; private set; }

    /// The jump button right now, as against the press edge. The jump height
    /// is variable, so the state needs the level as well as the edge -- the
    /// same pair the stance button has carried all along.
    public bool JumpHeld { get; private set; }

    private IPlayerState current;

    public void SetMoveIntent(Vector2 intent) => MoveIntent = intent;

    public void SetFireIntent(bool held) => FireIntent = held;

    public void SetStanceButton(bool pressed, bool held)
    {
        if (pressed)
            StanceButtonPressed = true;
        StanceButtonHeld = held;
    }

    /// Latched the same way as the stance button: the reader runs in Update
    /// and so does this, in no fixed order, so a press read after the state
    /// has already ticked would otherwise be lost. Cleared after the tick.
    ///
    /// The held half is NOT latched, because it is a level and not an event:
    /// latching it would mean a frame in which the button went down and up
    /// reported held for ever.
    public void SetJumpButton(bool pressed, bool held)
    {
        if (pressed)
            JumpPressed = true;
        JumpHeld = held;
    }

    private void Awake()
    {
        Free = new FreeState(this);
        RunningToCover = new RunningToCoverState(this, coverSettings);
        LateralCover = new LateralCoverState(this, coverSettings);
        ProneCover = new ProneCoverState(this, coverSettings);
    }

    private void OnEnable() => ChangeState(Free);

    private void OnDisable()
    {
        current?.Exit();
        current = null;
    }

    private void Update()
    {
        current?.Tick(Time.deltaTime);
        StanceButtonPressed = false;
        JumpPressed = false;

        DebugHud.Set(name, "state", current?.GetType().Name ?? "none");
        DebugHud.Set(name, "stance", stance.Current.ToString());
        DebugHud.Set(name, "air", AirLine());
    }

    /// Grounded or not, and how far the last drop was. On the HUD because the
    /// multi-storey scene is about heights, and a number beats judging a fall
    /// by eye — fall damage will need one to be balanced against.
    private string AirLine()
    {
        if (!movement.IsGrounded)
            return $"airborne {movement.VerticalVelocity:F1} m/s";

        return movement.LastFallDistance > 0.1f
            ? $"grounded · last drop {movement.LastFallDistance:F1} m"
            : "grounded";
    }

    public void ChangeState(IPlayerState next)
    {
        if (next == current)
            return;
        current?.Exit();
        current = next;
        current.Enter();
    }

    public void RequestCover(CoverSegment segment)
    {
        if (segment == null)
            return;

        bool fromCover = current is CoverStateBase;
        RunningToCover.SetTarget(segment, !fromCover);
        ChangeState(RunningToCover);
    }

    public void EnterCover(CoverSegment segment, float t, Vector3 facing)
    {
        CoverStateBase state =
            segment.OccupyStance == Stance.Prone ? ProneCover : (CoverStateBase)LateralCover;

        state.SetCover(segment, t, facing);
        ChangeState(state);
    }

    /// Drop whatever we were doing and stand up free. Used when respawning.
    /// Unlike ChangeState this re-enters Free even if already in it.
    public void ResetToFree()
    {
        current?.Exit();
        current = Free;
        current.Enter();
    }

    public void NotifyInCoverChanged(bool inCover) => InCoverChanged?.Invoke(inCover);
}
