using System.Text;
using TMPro;
using UnityEngine;

/*
 * The round clock: how long is left, as m:ss — or how long you have been at
 * it, when there is nothing to count down to.
 *
 * It reads RoundManager rather than keeping a time of its own, and
 * RoundManager works both numbers out from the tick the round started on
 * rather than counting either of them. So there is exactly one clock in the
 * game and the HUD cannot disagree with the round it is describing — which
 * matters more than it sounds once this is networked, because then the
 * authority on the time is a server and not this component.
 *
 * Two modes, and the difference between them is the point:
 *
 *   counting down   a real round, with a length. Bright, and it warns when
 *                   the time is nearly gone.
 *   counting up     free roam, or a round length of 0. Dimmed, because
 *                   nothing is going to happen when it gets anywhere, and a
 *                   clock that looks like a deadline but is not is worse
 *                   than no clock at all.
 *
 * Hidden entirely between rounds, where neither reading means anything.
 */
public class RoundTimer : MonoBehaviour
{
    [SerializeField, Required]
    private RoundManager round;

    [SerializeField, Required]
    private TextMeshProUGUI label;

    [Tooltip("Under this many seconds left, the clock changes colour. Counting up, it never does. The source gave no cue; this is ours.")]
    [SerializeField]
    private float lowSeconds = 30f;

    [SerializeField]
    private Color normal = new Color(0.92f, 0.94f, 0.97f, 0.85f);

    [SerializeField]
    private Color low = new Color(1f, 0.55f, 0.3f, 0.95f);

    [Tooltip("Counting up, in free roam. Deliberately faint: it is how long you have been playing, not how long you have left.")]
    [SerializeField]
    private Color untimed = new Color(0.72f, 0.76f, 0.82f, 0.4f);

    /// Built into rather than concatenated, and only when the second
    /// displayed actually changes, so the clock costs one mesh rebuild a
    /// second instead of one a frame.
    private readonly StringBuilder text = new StringBuilder(8);
    private int shown = -1;
    private bool shownCountingDown;

    private void Update()
    {
        if (round == null || label == null)
            return;

        // Shown whenever a round is running, which free roam is: it has no
        // deadline, but it is still a round in progress and the number is
        // still worth seeing.
        bool running = round.RoundRunning;
        if (label.enabled != running)
        {
            label.enabled = running;

            // Forget what was on screen, so the first frame of the next round
            // writes the time again instead of trusting a stale second.
            shown = -1;
        }

        if (!running)
            return;

        bool down = round.RoundTimed;

        // Rounded up counting down, so the last second shows 0:01 for all of
        // itself and 0:00 only when there is genuinely nothing left — a clock
        // that reaches zero with a second still to play is the usual way for
        // one of these to lie. Rounded *down* counting up, for the mirror
        // reason: the first second of a round should read 0:00, not 0:01.
        int seconds = down
            ? Mathf.CeilToInt(round.RoundTimeRemaining)
            : Mathf.FloorToInt(round.RoundElapsed);

        // Every frame, unlike the text: it is a colour, it costs nothing, and
        // the low threshold can be crossed without the second changing.
        label.color = down
            ? (seconds <= lowSeconds ? low : normal)
            : untimed;

        // The mode is part of what was written, because the two read the same
        // at the same number and only the colour tells them apart — so a
        // switch between them with the second unchanged must still count as a
        // change.
        if (seconds == shown && down == shownCountingDown)
            return;

        shown = seconds;
        shownCountingDown = down;

        text.Clear();
        text.Append(seconds / 60).Append(':');

        int remainder = seconds % 60;
        if (remainder < 10)
            text.Append('0');

        text.Append(remainder);
        label.SetText(text);
    }
}
