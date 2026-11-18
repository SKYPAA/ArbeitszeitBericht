namespace ArbeitszeitBericht.Helpers
{
    /// <summary>The screen edge the live tracker sits on (setting EdgeTrackerEdge).</summary>
    public enum TrackerEdge
    {
        Right,
        Left,
        Top,
        Bottom
    }

    /// <summary>A rectangle in device pixels (a monitor's work area).</summary>
    public readonly record struct PixelBounds(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    /// <summary>
    /// Where the dragged live tracker snaps to: the edge of the work area nearest to the cursor, and the cursor's
    /// place along that edge as 0..1. Left/Right make the strip vertical, Top/Bottom horizontal. Pure, so the
    /// snapping (including the corner hysteresis) is testable without a window.
    /// </summary>
    public static class EdgeSnap
    {
        public static bool IsVertical(TrackerEdge edge) => edge is TrackerEdge.Left or TrackerEdge.Right;

        /// <summary>
        /// The nearest edge to (<paramref name="x"/>, <paramref name="y"/>) and the position along it. A cursor
        /// outside the work area (over the taskbar) counts as on its border. Near a corner two edges are almost
        /// equally near: the <paramref name="current"/> edge is kept until another one is nearer by more than
        /// <paramref name="hysteresis"/> pixels, so the strip does not flip back and forth there.
        /// </summary>
        public static (TrackerEdge Edge, double Position) Snap(PixelBounds work, int x, int y, TrackerEdge? current = null, int hysteresis = 0)
        {
            int cx = Math.Clamp(x, work.Left, work.Right);
            int cy = Math.Clamp(y, work.Top, work.Bottom);

            int Distance(TrackerEdge edge) => edge switch
            {
                TrackerEdge.Left => cx - work.Left,
                TrackerEdge.Right => work.Right - cx,
                TrackerEdge.Top => cy - work.Top,
                _ => work.Bottom - cy
            };

            // Ties go to the first in this order.
            TrackerEdge best = TrackerEdge.Right;
            foreach (var edge in new[] { TrackerEdge.Right, TrackerEdge.Left, TrackerEdge.Top, TrackerEdge.Bottom })
            {
                if (Distance(edge) < Distance(best)) best = edge;
            }

            if (current is TrackerEdge keep && keep != best && Distance(keep) - Distance(best) <= hysteresis)
            {
                best = keep;
            }

            double position = IsVertical(best)
                ? (cy - work.Top) / (double)Math.Max(1, work.Height)
                : (cx - work.Left) / (double)Math.Max(1, work.Width);

            return (best, Math.Clamp(position, 0.0, 1.0));
        }
    }
}
