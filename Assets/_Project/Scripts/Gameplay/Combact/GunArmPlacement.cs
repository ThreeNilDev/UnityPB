using UnityEngine;

public enum Handedness { Right, Left }

/*
 * Which side the marker is held, and how readily it crosses the body.
 *
 * Handedness sets the resting side. Off-hand skill decides whether the
 * marker can cross at all and how long it takes — and that crossing time
 * is the window the player is exposed for on a weak-side peek.
 */
public class GunArmPlacement : MonoBehaviour
{
    // Gun arm is the player's arm that holds the gun, 
    // and is offset to the side of the screen. 
    // It can be moved to the other side if the player is leaning that way.
    //This is only on the local player, and is not networked.
    [SerializeField, Required] private Transform gunArm;
    [SerializeField, Required] private CharacterController controller;

    // The viewmodel is offset to the side of the screen, 
    // but not as far as the gun arm.
    //This is what you see on the camera, and is not networked.
    [SerializeField] private Transform viewmodel;

    [SerializeField] private Handedness handedness = Handedness.Right;

    // How fast the player can use their off-hand to switch the gun arm to the other side.
    [SerializeField, Range(0f, 1f)] private float offHandSkill = 0f;

    // The gun arm is offset to the side of the screen, 
    // and can be moved to the other side if the player is leaning that way.
    [SerializeField] private float slowSwitch = 0.5f;
    [SerializeField] private float fastSwitch = 4f;

    private float armMagnitude;
    private float viewmodelMagnitude;
    private float currentX;

    public Handedness Handedness => handedness;
    public void SetHandedness(Handedness value) => handedness = value;

    private float Sign => handedness == Handedness.Right ? 1f : -1f;

    private void Start()
    {
        // The gun arm is offset to the side of the screen, and can be moved to the other side if the player is leaning that way.
        armMagnitude = Mathf.Abs(gunArm.localPosition.x);
        // The viewmodel is offset to the side of the screen, but not as far as the gun arm.
        viewmodelMagnitude = viewmodel != null ? Mathf.Abs(viewmodel.localPosition.x) : 0f;
        // Start the gun arm on the strong side.
        currentX = armMagnitude * Sign;
    }

    private void LateUpdate()
    {
        // The gun arm is offset to the side of the screen, and can be moved to the other side if the player is leaning that way.
        float strongX = armMagnitude * Sign;

        // The player is leaning toward the weak side if their center is offset in that direction.
        bool leaningWeakSide = controller.center.x * Sign < -0.05f;
        bool canSwitch = offHandSkill > 0.05f;

        // The target position for the gun arm is either the strong side or the weak side, depending on whether the player is leaning that way and whether they have enough off-hand skill to switch.
        float targetX = (leaningWeakSide && canSwitch) ? -strongX : strongX;
        float speed = Mathf.Lerp(slowSwitch, fastSwitch, offHandSkill);

        // Move the gun arm toward the target side at a speed based on the player's off-hand skill.
        currentX = Mathf.MoveTowards(currentX, targetX, speed * Time.deltaTime);

        // The gun arm is offset to the side of the screen, and can be moved to the other side if the player is leaning that way.
        Vector3 arm = gunArm.localPosition;
        gunArm.localPosition = new Vector3(currentX, arm.y, arm.z);

        if (viewmodel == null) return;

        // The viewmodel is offset to the side of the screen, but not as far as the gun arm.
        float side = Mathf.Approximately(strongX, 0f) ? 1f : currentX / strongX;

        // The viewmodel is offset to the side of the screen, but not as far as the gun arm.
        Vector3 view = viewmodel.localPosition;
        viewmodel.localPosition = new Vector3(viewmodelMagnitude * Sign * side, view.y, view.z);
    }
}