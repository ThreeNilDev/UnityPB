using System.Text;
using TMPro;
using UnityEngine;

/*
 * The round clock: how long is left, as m:ss.
 *
 * It reads RoundManager rather than keeping a time of its own, and
 * RoundManager works the number out from the tick the round started on
 * rather than counting down. So there is exactly one clock in the game and
 * the HUD cannot disagree with the round it is describing — which matters
 * more than it sounds once this is networked, because then the authority on
 * the time left is a server and not this component.
 *
 * Hidden rather than frozen whenever there is no clock: in free roam, where
 * nothing ends a round by design, between rounds, and when the round length
 * is set to 0 for no limit. A stopped clock on screen reads as a bug, and
 * "3:00" that never moves reads as a worse one.
 */
public class RoundTimer : MonoBehaviour
{
    [SerializeField, Required]
    private RoundManager round;

    [SerializeField, Required]
    private TextMeshProUGUI label;

    [Tooltip("Under this many seconds left, the clock changes colour. The source gave no cue; this is ours.")]
    [SerializeField]
    private float lowSeconds = 30f;

    [SerializeField]
    private Color normal = new Color(0.92f, 0.94f, 0.97f, 0.85f);

    [SerializeField]
    private Color low = new Color(1f, 0.55f, 0.3f, 0.95f);

    /// Built into rather than concatenated, and only when the second
    /// displayed actually changes, so the clock costs one mesh rebuild a
    /// second instead of one a frame.
    private readonly StringBuilder text = new StringBuilder(8);
    private int shown = -1;

    private void Update()
    {
        if (round == null || label == null)
            return;

        bool timed = round.RoundTimed;
        if (label.enabled != timed)
        {
            label.enabled = timed;

            // Forget what was on screen, so the first frame of the next round
            // writes the time again instead of trusting a stale second.
            shown = -1;
        }

        if (!timed)
            return;

        // Rounded up, so the last second of the round shows 0:01 for the whole
        // of it and 0:00 only once there is genuinely no time left. A clock
        // that reaches zero with a second still to play is the usual way for
        // one of these to lie.
        int seconds = Mathf.CeilToInt(round.RoundTimeRemaining);

        // Every frame, unlike the text: it is a colour, it costs nothing, and
        // the threshold can be crossed without the second changing.
        label.color = seconds <= lowSeconds ? low : normal;

        if (seconds == shown)
            return;

        shown = seconds;

        text.Clear();
        text.Append(seconds / 60).Append(':');

        int remainder = seconds % 60;
        if (remainder < 10)
            text.Append('0');

        text.Append(remainder);
        label.SetText(text);
    }
}
