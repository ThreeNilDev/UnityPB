using UnityEngine;

[CreateAssetMenu(menuName = "Paintball/Cover Settings")]
public class CoverSettings : ScriptableObject
{
    [Header("Peeking")]
    [SerializeField]
    private float peekThreshold = 0.4f;

    [SerializeField]
    private float sideLean = 0.65f;

    [SerializeField]
    private float popUpHeight = 0.55f;

    [SerializeField]
    private float tuckedDrop = -0.45f;

    [Header("Leaving cover")]
    [SerializeField]
    private float exitHoldTime = 0.35f;

    [Header("Moving along cover")]
    [SerializeField]
    private bool allowSlideWhilePeeked = false;

    [SerializeField]
    private float slideSpeed = 2f;

    [SerializeField]
    private float proneSlideSpeed = 1.2f;

    [Header("Running to cover")]
    [SerializeField]
    private float sprintMultiplier = 1.6f;

    [SerializeField]
    private float arriveDistance = 0.35f;

    public float PeekThreshold => peekThreshold;
    public float SideLean => sideLean;

    //Removed since its now handled by the stance system
    //public float PopUpHeight => popUpHeight;
    //public float TuckedDrop => tuckedDrop;

    public float ExitHoldTime => exitHoldTime;
    public bool AllowSlideWhilePeeked => allowSlideWhilePeeked;
    public float SlideSpeed => slideSpeed;
    public float ProneSlideSpeed => proneSlideSpeed;
    public float ProneYawRange => proneYawRange;
    public float SprintMultiplier => sprintMultiplier;
    public float ArriveDistance => arriveDistance;

    [SerializeField]
    private float endPauseTime = 0.25f;
    public float EndPauseTime => endPauseTime;

    [SerializeField]
    private float proneYawRange = 100f;

    [SerializeField]
    private float minSideLean = 0.3f;
    public float MinSideLean => minSideLean;
    
}
