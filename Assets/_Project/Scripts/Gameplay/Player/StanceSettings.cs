using UnityEngine;

[System.Serializable]
public struct StanceProfile
{
    [SerializeField]
    private float colliderHeight;

    [SerializeField]
    private float cameraHeight;

    [SerializeField]
    private float speedMultiplier;

    [SerializeField]
    private float colliderRadius;
    public float ColliderRadius => colliderRadius;
    public float ColliderHeight => colliderHeight;
    public float CameraHeight => cameraHeight;
    public float SpeedMultiplier => speedMultiplier;
}

[CreateAssetMenu(menuName = "Paintball/Stance Settings")]
public class StanceSettings : ScriptableObject
{
    [SerializeField]
    private StanceProfile standing;

    [SerializeField]
    private StanceProfile crouched;

    [SerializeField]
    private StanceProfile prone;

    [SerializeField]
    private float transitionSpeed = 6f;

    [SerializeField]
    private float transitionDuration = 0.25f;
    public float TransitionDuration => transitionDuration;

    public StanceProfile Get(Stance stance) =>
        stance switch
        {
            Stance.Crouched => crouched,
            Stance.Prone => prone,
            _ => standing,
        };
}
