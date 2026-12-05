using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CoverMarkerDisplay : MonoBehaviour
{
    [SerializeField, Required]
    private Camera viewCamera;

    [SerializeField, Required]
    private Transform player;

    [SerializeField, Required]
    private Button markerPrefab;

    [SerializeField, Required]
    private RectTransform markerParent;

    [SerializeField]
    private int maxMarkers = 3;

    [SerializeField]
    private float minDistance = 1.5f;

    [SerializeField]
    private float maxDistance = 20f;

    [SerializeField, Range(0f, 1f)]
    private float viewConeDot = 0.8f;

    [SerializeField]
    private float heightOffset = 1.2f;

    [SerializeField]
    private LayerMask sightBlockers = ~0;

    [SerializeField]
    private float minScreenSeparation = 100f;

    [Tooltip("Aim mode only. How far from the crosshair, in pixels, a marker can be and still be the one selected.")]
    [SerializeField]
    private float aimRadius = 240f;

    [Tooltip("Aim mode only. Tint for the marker the crosshair has picked out.")]
    [SerializeField]
    private Color highlightColour = new Color(1f, 0.85f, 0.25f, 0.9f);

    [SerializeField, Required]
    private Combatant playerCombatant;

    public event Action<CoverSegment> CoverSelected;

    private Button[] markers;
    private CoverSegment[] assigned;
    private Graphic[] graphics;
    private Color[] idleColours;

    private CoverMarkerMode mode = CoverMarkerMode.Tap;
    private bool visible = true;
    private int highlighted = -1;

    private readonly List<(CoverSegment cover, Vector3 position, float distance)> candidates =
        new();

    /// The cover the crosshair has picked out, or null. Always null in Tap
    /// mode, where the finger does the picking and there is nothing to track.
    public CoverSegment Highlighted =>
        highlighted >= 0 && highlighted < maxMarkers ? assigned[highlighted] : null;

    private void Awake()
    {
        if (
            viewCamera == null
            || player == null
            || markerPrefab == null
            || markerParent == null
            || playerCombatant == null
        )
        {
            Debug.LogError(
                $"{name}: CoverMarkerDisplay requires a view camera, player, marker prefab, marker parent, and player combatant.",
                this);
            enabled = false;
            return;
        }

        if (maxMarkers <= 0)
        {
            Debug.LogError($"{name}: CoverMarkerDisplay maxMarkers must be greater than zero.", this);
            enabled = false;
            return;
        }

        markers = new Button[maxMarkers];
        assigned = new CoverSegment[maxMarkers];
        graphics = new Graphic[maxMarkers];
        idleColours = new Color[maxMarkers];

        for (int i = 0; i < maxMarkers; i++)
        {
            markers[i] = Instantiate(markerPrefab, markerParent);
            markers[i].gameObject.SetActive(false);

            graphics[i] = markers[i].targetGraphic != null
                ? markers[i].targetGraphic
                : markers[i].GetComponent<Graphic>();
            idleColours[i] = graphics[i] != null ? graphics[i].color : Color.white;

            int index = i;
            markers[i].onClick.AddListener(() => OnMarkerTapped(index));
        }

        ApplyMode();
    }

    /// Chosen by PlayerInputReader once it knows whether the on-screen touch
    /// controls are live.
    public void SetMode(CoverMarkerMode value)
    {
        mode = value;

        // Tap mode is always on screen, as it was: on a phone the markers are
        // the only way to call cover. Aim mode starts hidden and is shown only
        // while the select key is held, so the view is not permanently
        // cluttered with buttons nobody can click.
        visible = value == CoverMarkerMode.Tap;
        ApplyMode();
    }

    public void SetVisible(bool value) => visible = value;

    /// Runs to the highlighted cover. Returns false if the crosshair is not on
    /// anything, so the caller can tell a committed choice from a dud press.
    public bool CommitHighlighted()
    {
        CoverSegment cover = Highlighted;
        if (cover == null)
            return false;

        CoverSelected?.Invoke(cover);
        return true;
    }

    private void ApplyMode()
    {
        if (markers == null)
            return;

        // Switching the raycast off in Aim mode is the whole point of having
        // modes. Mouse look locks the cursor, which leaves the pointer frozen
        // wherever it last was, and a marker drifting under that dead pointer
        // would silently swallow the fire click.
        bool hittable = mode == CoverMarkerMode.Tap;
        for (int i = 0; i < maxMarkers; i++)
        {
            markers[i].interactable = hittable;
            if (graphics[i] != null)
                graphics[i].raycastTarget = hittable;
        }
    }

    private void LateUpdate()
    {
        if (!visible)
        {
            Hide(0);
            highlighted = -1;
            return;
        }

        Vector3 camPos = viewCamera.transform.position;
        Vector3 camForward = viewCamera.transform.forward;

        candidates.Clear();
        TeamId team = playerCombatant.TeamId;

        IReadOnlyList<CoverSegment> all = CoverSegment.All;
        for (int i = 0; i < all.Count; i++)
        {
            CoverSegment cover = all[i];

            float t = cover.ClosestT(player.position);
            Vector3 facing = cover.ChooseFacing(team, player.position);
            Vector3 coverPos = cover.StandPosition(t, facing);
            float distance = Vector3.Distance(player.position, coverPos);
            if (distance < minDistance || distance > maxDistance)
                continue;

            Vector3 toCover = (coverPos - camPos).normalized;
            if (Vector3.Dot(camForward, toCover) < viewConeDot)
                continue;

            candidates.Add((cover, coverPos, distance));
        }

        candidates.Sort((a, b) => a.distance.CompareTo(b.distance));

        int shown = 0;
        for (int i = 0; i < candidates.Count && shown < maxMarkers; i++)
        {
            Vector3 coverPos = candidates[i].position;

            Vector3 screenPos = viewCamera.WorldToScreenPoint(coverPos + Vector3.up * heightOffset);
            if (screenPos.z <= 0f)
                continue;

            Vector3 target = coverPos + Vector3.up * 0.5f;
            if (Physics.Linecast(camPos, target, sightBlockers, QueryTriggerInteraction.Ignore))
                continue;

            bool tooClose = false;
            for (int j = 0; j < shown; j++)
            {
                if (
                    Vector2.Distance(markers[j].transform.position, screenPos) < minScreenSeparation
                )
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose)
                continue;

            assigned[shown] = candidates[i].cover;
            markers[shown].transform.position = new Vector3(screenPos.x, screenPos.y, 0f);
            if (!markers[shown].gameObject.activeSelf)
                markers[shown].gameObject.SetActive(true);
            shown++;
        }

        Hide(shown);

        if (mode == CoverMarkerMode.Aim)
            Highlight(shown);
    }

    /// Picks the shown marker nearest the crosshair and tints it. Nearest to
    /// the centre of the screen rather than a raycast, because the marker sits
    /// slightly above the cover it stands for, so aiming at the cover itself
    /// should still count.
    private void Highlight(int shown)
    {
        Vector2 centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        int best = -1;
        float bestDistance = aimRadius;
        for (int i = 0; i < shown; i++)
        {
            float distance = Vector2.Distance(markers[i].transform.position, centre);
            if (distance >= bestDistance)
                continue;
            bestDistance = distance;
            best = i;
        }

        highlighted = best;

        for (int i = 0; i < shown; i++)
        {
            if (graphics[i] != null)
                graphics[i].color = i == best ? highlightColour : idleColours[i];
        }
    }

    private void Hide(int from)
    {
        for (int i = from; i < maxMarkers; i++)
        {
            assigned[i] = null;
            if (graphics[i] != null)
                graphics[i].color = idleColours[i];
            if (markers[i].gameObject.activeSelf)
                markers[i].gameObject.SetActive(false);
        }
    }

    private void OnMarkerTapped(int index)
    {
        CoverSegment cover = assigned[index];
        if (cover == null)
            return;

        CoverSelected?.Invoke(cover);
    }
}
