using UnityEngine;

/*
 * Editor helper for placing stance hitboxes. Poses the bot crouched or prone
 * in the Scene view without entering play mode, and draws the three capsule
 * silhouettes so you can see what you are fitting into.
 *
 * Nothing here runs at runtime. Remove the component once the hitboxes are done.
 */
public class StancePreview : MonoBehaviour
{
    [SerializeField] private CharacterController controller;
    [SerializeField] private Transform visual;

    [Header("Hitbox sets")]
    [SerializeField] private GameObject standingHitboxes;
    [SerializeField] private GameObject crouchedHitboxes;
    [SerializeField] private GameObject proneHitboxes;

    [Header("Heights — copy from your StanceSettings asset")]
    [SerializeField] private float standingHeight = 2f;
    [SerializeField] private float crouchedHeight = 1.2f;
    [SerializeField] private float proneHeight = 0.6f;

    [Header("Radii")]
    [SerializeField] private float standingRadius = 0.5f;
    [SerializeField] private float crouchedRadius = 0.5f;
    [SerializeField] private float proneRadius = 0.5f;

    [SerializeField] private bool drawSilhouettes = true;

    [ContextMenu("Preview Standing")]
    private void PreviewStanding() => Apply(standingHeight, standingRadius, standingHitboxes);

    [ContextMenu("Preview Crouched")]
    private void PreviewCrouched() => Apply(crouchedHeight, crouchedRadius, crouchedHitboxes);

    [ContextMenu("Preview Prone")]
    private void PreviewProne() => Apply(proneHeight, proneRadius, proneHitboxes);

    private void Apply(float height, float radius, GameObject set)
    {
        if (controller != null)
        {
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(controller, "Preview stance");
#endif
            controller.height = height;
            controller.radius = radius;

            // The same formula PlayerMovement uses, so the feet stay planted.
            Vector3 centre = controller.center;
            centre.y = (height - standingHeight) * 0.5f;
            controller.center = centre;
        }

        Show(standingHitboxes, set == standingHitboxes);
        Show(crouchedHitboxes, set == crouchedHitboxes);
        Show(proneHitboxes, set == proneHitboxes);

        if (visual != null)
        {
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(visual, "Preview stance");
#endif
            Vector3 scale = visual.localScale;
            scale.y = height / standingHeight;
            visual.localScale = scale;

            Vector3 position = visual.localPosition;
            position.y = (height - standingHeight) * 0.5f;
            visual.localPosition = position;
        }
    }

    private static void Show(GameObject set, bool active)
    {
        if (set == null || set.activeSelf == active)
            return;

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(set, "Preview stance");
#endif
        set.SetActive(active);
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawSilhouettes)
            return;

        DrawSilhouette(standingHeight, standingRadius, Color.white);
        DrawSilhouette(crouchedHeight, crouchedRadius, Color.yellow);
        DrawSilhouette(proneHeight, proneRadius, Color.cyan);
    }

    /// All three sit on the same foot line, which is what the centre formula guarantees.
    private void DrawSilhouette(float height, float radius, Color colour)
    {
        float footY = -standingHeight * 0.5f;

        Gizmos.color = colour;
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(new Vector3(0f, footY + height * 0.5f, 0f),
                            new Vector3(radius * 2f, height, radius * 2f));
        Gizmos.matrix = Matrix4x4.identity;
    }
}