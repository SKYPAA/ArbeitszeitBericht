namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// The size rules of the drawer in the calendar view (Hauptübersicht in "Kalender" mode): how narrow it may get, how wide it
    /// may get in a given window, and what dragging the lash does. Pure, so it can be tested without a window.
    /// </summary>
    public static class DrawerSizing
    {
        /// <summary>
        /// THE minimum width of the drawer card in DIP. Dragging the lash never makes the drawer narrower than this: it snaps to
        /// it (or, when the lash is dragged back far enough, the drawer closes - see <see cref="CollapseFraction"/>). Change it here.
        /// </summary>
        public const double MinWidth = 320;

        /// <summary>The calendar keeps at least this much width beside an open drawer (so the maximum drawer width follows the window). Below the view width where this no longer holds the drawer floats over the calendar instead.</summary>
        public const double CalendarMinWidth = 320;

        /// <summary>The width of a drawer that was never resized by the user, as a share of the view (clamped to Min..DefaultMaxWidth).</summary>
        public const double DefaultShare = 0.42;
        public const double DefaultMaxWidth = 640;

        /// <summary>
        /// Dragging the lash to less than this share of <see cref="MinWidth"/> means "not far enough": a closed drawer stays closed,
        /// an open one closes. From this point up to the minimum width the drawer is shown at the minimum width.
        /// </summary>
        public const double CollapseFraction = 0.5;

        /// <summary>The mouse has to move this far (DIP) before a press on the lash counts as a drag instead of a click.</summary>
        public const double DragThreshold = 4;

        /// <summary>The widest the drawer may be in a view of this width; <paramref name="reserved"/> = everything beside it that is not the calendar (margins, lash, gap).</summary>
        public static double MaxWidth(double bodyWidth, double reserved) =>
            Math.Max(MinWidth, bodyWidth - reserved - CalendarMinWidth);

        /// <summary>The width of a drawer that has no remembered width.</summary>
        public static double DefaultWidth(double bodyWidth) =>
            bodyWidth > 0 ? Math.Clamp(bodyWidth * DefaultShare, MinWidth, DefaultMaxWidth) : MinWidth;

        /// <summary>
        /// The width to open with: the remembered one (0 = none) or the default, never narrower than <paramref name="min"/> and never
        /// wider than fits the current window (the remembered value itself is left alone, so a bigger window brings it back).
        /// </summary>
        public static double Resolve(double remembered, double bodyWidth, double max, double min = MinWidth)
        {
            double width = remembered > 0 ? remembered : DefaultWidth(bodyWidth);
            return Math.Clamp(width, min, Math.Max(min, max));
        }

        /// <summary>What the drawer looks like while the lash is dragged.</summary>
        /// <param name="Width">The width to show: follows the mouse, snapped up to the minimum, limited by the window.</param>
        /// <param name="WillCollapse">The lash was pulled less far than the collapse limit: letting go now closes the drawer.</param>
        public readonly record struct DragState(double Width, bool WillCollapse);

        /// <summary>
        /// The lash was pulled <paramref name="pulledLeft"/> DIP to the left (negative = to the right) from a drawer that was
        /// <paramref name="startWidth"/> wide (0 = closed). The drawer is always shown (so the drag has an immediate effect) at the
        /// dragged width, snapped up to <paramref name="min"/> and limited to <paramref name="max"/>; it is flagged as
        /// "will collapse" while the width is below the collapse limit - that decides what happens on release.
        /// </summary>
        public static DragState Drag(double startWidth, double pulledLeft, double max, double min = MinWidth)
        {
            double raw = startWidth + pulledLeft;
            return new DragState(Math.Clamp(raw, min, Math.Max(min, max)), raw < min * CollapseFraction);
        }
    }
}
