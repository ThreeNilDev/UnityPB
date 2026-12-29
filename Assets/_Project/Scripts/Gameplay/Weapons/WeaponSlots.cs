using System;
using UnityEngine;

/*
 * What a body is carrying, and which of it is out.
 *
 * Added 2026-12-29 with the katana, which is the first second weapon this
 * project has had. Chris: "it can be a test of a 2nd weapon as we havent
 * tested how to swap".
 *
 * **One component on both bodies**, which is the same bargain NetHealth and
 * Health already strike. Offline, PlayerInputReader calls Swap and this is
 * the authority. Over the wire the held index is [Networked] on NetPlayer and
 * this is a mirror of it -- Select is what NetPlayer calls, and nothing but
 * NetPlayer may, because two machines disagreeing about which weapon is out
 * is two machines disagreeing about what the trigger does.
 *
 * That is why there are two entry points for one field. Swap is a request
 * from a player and is refused on a body that does not own the decision;
 * Select is a statement of fact from whoever does. A single method would have
 * made a client's keypress silently change what it thought it was holding
 * until the next tick corrected it, which is exactly the rubber-band the
 * acceleration work went out of its way to avoid.
 *
 * Everything that wants to know reads Current rather than being told:
 *   Marker / NetMarker   whether the trigger does anything at all
 *   ViewPerspective      whether the camera sits behind the shoulder
 *   WeaponViews          which model is visible
 *   WeaponTile           what the HUD says
 * None of them writes, so this has exactly one writer on each body and the
 * usual question -- who owns this value -- has one answer.
 *
 * The weapons themselves are shared WeaponData assets, like every other
 * number in this project, so a body holds references and no state beyond the
 * index. An empty slot is allowed and simply cannot be selected: a loadout
 * with one weapon in it is the state this project was in until today.
 */
public class WeaponSlots : MonoBehaviour
{
    [Tooltip("What this body carries, in order. Shared assets, so nothing here is per-body state. Empty entries are skipped by Swap rather than being an error -- one weapon is a legitimate loadout and was the only one until 2026-12-29.")]
    [SerializeField]
    private WeaponData[] weapons = new WeaponData[0];

    [Tooltip("Which one starts out. Clamped on Awake, so a prefab that loses a weapon does not start holding nothing.")]
    [SerializeField]
    private int startIndex;

    private int index;

    /// Raised when the held weapon changes, and not when a swap is refused.
    /// Views subscribe rather than polling, because a model being switched
    /// over is a once-a-second event at the very most.
    public event Action Changed;

    /// The weapon in hand, or null on a body carrying nothing.
    public WeaponData Current =>
        weapons != null && index >= 0 && index < weapons.Length ? weapons[index] : null;

    /// Which slot is out. The value NetPlayer puts on the wire.
    public int Index => index;

    public int Count => weapons != null ? weapons.Length : 0;

    /// Whether the trigger should do anything. A body with no weapon at all
    /// answers false, which is the same answer a katana gives and the right
    /// one: neither fires.
    public bool CanFire => Current != null && !Current.IsMelee;

    /// Whether the camera belongs behind the shoulder. Asked by
    /// ViewPerspective every frame, so it stays a field read.
    public bool WantsThirdPerson => Current != null && Current.ThirdPerson;

    public WeaponData At(int slot) =>
        weapons != null && slot >= 0 && slot < weapons.Length ? weapons[slot] : null;

    private void Awake() => index = Clamp(startIndex);

    /// Take the next weapon that is actually there. A request, from a player.
    ///
    /// Cycles rather than toggling, so a third weapon costs nothing here. It
    /// walks past empty slots instead of stopping on one, and it gives up
    /// after a full lap -- a loadout of one weapon, or of none, leaves you
    /// holding what you had rather than holding nothing.
    public void Swap()
    {
        if (weapons == null || weapons.Length < 2)
            return;

        for (int step = 1; step <= weapons.Length; step++)
        {
            int next = (index + step) % weapons.Length;
            if (weapons[next] == null || next == index)
                continue;

            Select(next);
            return;
        }
    }

    /// Hold this slot, because somebody who owns the decision says so.
    ///
    /// Silent when nothing changes, which matters more than it looks: over
    /// the wire this is called every tick from the mirrored value, and
    /// raising Changed on each of those would rebuild the HUD text and
    /// re-walk the viewmodels fifty times a second.
    public void Select(int slot)
    {
        int clamped = Clamp(slot);
        if (clamped == index)
            return;

        index = clamped;
        Changed?.Invoke();
    }

    private int Clamp(int slot) =>
        weapons == null || weapons.Length == 0 ? 0 : Mathf.Clamp(slot, 0, weapons.Length - 1);
}
