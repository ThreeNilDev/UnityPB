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

    [SerializeField, Required]
    private Combatant playerCombatant;

    public event Action<CoverSegment> CoverSelected;

    private Button[] markers;
    private CoverSegment[] assigned;

    private readonly List<(CoverSegment cover, Vector3 position, float distance)> candidates =
        new();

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

        for (int i = 0; i < maxMarkers; i++)
        {
            markers[i] = Instantiate(markerPrefab, markerParent);
            markers[i].gameObject.SetActive(false);

            int index = i;
            markers[i].onClick.AddListener(() => OnMarkerTapped(index));
        }
    }

    private void LateUpdate()
    {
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

        for (int i = shown; i < maxMarkers; i++)
        {
            assigned[i] = null;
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
