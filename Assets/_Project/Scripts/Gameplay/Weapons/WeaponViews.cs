using UnityEngine;

/*
 * The models hanging off the gun arm: one per weapon, one visible.
 *
 * Presentation and nothing else. It reads WeaponSlots and writes activeness,
 * and the game is identical without it -- you would simply be holding an
 * invisible katana.
 *
 * **It switches objects off, never renderers.** ViewPerspective owns `enabled`
 * on every renderer in the first-person view, which is how the whole arm
 * disappears when the camera pulls back behind the shoulder. Two components
 * writing that flag would leave half a katana hanging in mid-air in third
 * person; deactivating composes with it instead. ViewCastHand hides the
 * casting hand the same way and for the same reason -- it is the third
 * component to meet this rule, so it is the rule rather than a coincidence.
 *
 * The models are indexed to match WeaponSlots, which is a quiet contract
 * between a component and a builder rather than something the type system
 * checks, so it warns if the two lengths disagree. A mismatch is otherwise
 * invisible: you swap weapons and the model simply does not change.
 */
public class WeaponViews : MonoBehaviour
{
    [Tooltip("Where to read the held weapon from. Found beside this component if left empty.")]
    [SerializeField]
    private WeaponSlots slots;

    [Tooltip("One model per weapon, in the SAME order as the slots. A null entry is a weapon with no model yet, which draws nothing rather than being an error.")]
    [SerializeField]
    private GameObject[] models = new GameObject[0];

    private void Awake()
    {
        if (slots == null)
            slots = GetComponent<WeaponSlots>();

        if (slots != null && models != null && models.Length != slots.Count)
            Debug.LogWarning(
                $"{name}: {models.Length} weapon models against {slots.Count} weapon slots. " +
                "They are indexed together, so swapping will show the wrong model or none.");
    }

    private void OnEnable()
    {
        if (slots != null)
            slots.Changed += Apply;

        Apply();
    }

    private void OnDisable()
    {
        if (slots != null)
            slots.Changed -= Apply;
    }

    private void Apply()
    {
        if (models == null)
            return;

        int held = slots != null ? slots.Index : 0;
        for (int i = 0; i < models.Length; i++)
            if (models[i] != null)
                models[i].SetActive(i == held);
    }
}
