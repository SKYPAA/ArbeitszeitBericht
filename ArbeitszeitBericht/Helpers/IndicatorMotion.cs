using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ArbeitszeitBericht.Helpers
{
    // Moves a sliding selection pill (the highlight behind the active nav item / preset / tab).
    //
    // All the pills in the app are an element positioned by a TranslateTransform with an animated
    // Width/Height, and they all used to animate the same four values from the current ones to the
    // target with one easing function. That is what Slide does when it is called with the ordinary
    // motion (Solid, or animations below the top stage).
    //
    // With Liquid Glass at the top animation stage (PerformanceState.UseLiquidMotion) the pill
    // moves like a droplet instead: along its direction of travel the leading edge runs ahead and
    // the trailing edge follows, so the pill stretches while it travels and contracts again as the
    // tail catches up, and it is squashed a little across the direction of travel meanwhile. No
    // scale transform is involved - the two edges are simply animated with different progress
    // curves, which is expressed through sampled key frames on the very same four properties.
    public static class IndicatorMotion
    {
        // How far the trailing edge lags behind the leading one: its progress is p^TailLag.
        // Larger = more stretch. 1.6 gives a peak stretch of about 17 % of the distance travelled.
        private const double TailLag = 1.6;

        // Share of the cross-axis size lost at the moment of peak stretch.
        private const double Squash = 0.08;

        private const int Samples = 16;

        // Below this travel distance (px) there is nothing to stretch.
        private const double MinTravel = 6;

        // Raised when a pill starts to slide, with the length of the slide. A lens layer inside the pill
        // (Views/LiveBlurLayer, Lens gate) follows the pill frame by frame only for that time instead of
        // waking the UI thread 60 times a second for as long as it exists.
        public static event Action<TimeSpan>? SlideStarted;

        public static void Slide(TranslateTransform transform, FrameworkElement indicator,
            double x, double y, double width, double height,
            TimeSpan duration, IEasingFunction easing, Action? completed = null)
        {
            double fx = transform.X, fy = transform.Y;
            double fw = double.IsNaN(indicator.Width) ? width : indicator.Width;
            double fh = double.IsNaN(indicator.Height) ? height : indicator.Height;

            DoubleAnimationBase animX, animY, animWidth, animHeight;

            double dx = (x + width / 2) - (fx + fw / 2);
            double dy = (y + height / 2) - (fy + fh / 2);
            bool horizontal = Math.Abs(dx) >= Math.Abs(dy);
            double travel = horizontal ? dx : dy;

            if (PerformanceState.Instance.UseLiquidMotion && Math.Abs(travel) >= MinTravel && fw > 0 && fh > 0)
            {
                BuildDroplet(horizontal, travel > 0,
                    fx, fy, fw, fh, x, y, width, height, duration, easing,
                    out animX, out animY, out animWidth, out animHeight);
            }
            else
            {
                animX = new DoubleAnimation(fx, x, duration) { EasingFunction = easing };
                animY = new DoubleAnimation(fy, y, duration) { EasingFunction = easing };
                animWidth = new DoubleAnimation(fw, width, duration) { EasingFunction = easing };
                animHeight = new DoubleAnimation(fh, height, duration) { EasingFunction = easing };
            }

            // Any one of the four finishing means the slide is done: they share one duration.
            if (completed != null) animX.Completed += (s, e) => completed();

            SlideStarted?.Invoke(duration);

            transform.BeginAnimation(TranslateTransform.XProperty, animX);
            transform.BeginAnimation(TranslateTransform.YProperty, animY);
            indicator.BeginAnimation(FrameworkElement.WidthProperty, animWidth);
            indicator.BeginAnimation(FrameworkElement.HeightProperty, animHeight);
        }

        private static void BuildDroplet(bool horizontal, bool positive,
            double fx, double fy, double fw, double fh,
            double tx, double ty, double tw, double th,
            TimeSpan duration, IEasingFunction easing,
            out DoubleAnimationBase animX, out DoubleAnimationBase animY,
            out DoubleAnimationBase animWidth, out DoubleAnimationBase animHeight)
        {
            // Split into the axis the pill travels along and the one across it.
            double aLo0 = horizontal ? fx : fy, aSize0 = horizontal ? fw : fh;
            double aLo1 = horizontal ? tx : ty, aSize1 = horizontal ? tw : th;
            double cLo0 = horizontal ? fy : fx, cSize0 = horizontal ? fh : fw;
            double cLo1 = horizontal ? ty : tx, cSize1 = horizontal ? th : tw;
            double aHi0 = aLo0 + aSize0, aHi1 = aLo1 + aSize1;
            double cMid0 = cLo0 + cSize0 / 2, cMid1 = cLo1 + cSize1 / 2;

            // Stretch at its peak, used to normalize the squash.
            double peak = PeakStretch();

            var aLo = new DoubleAnimationUsingKeyFrames { Duration = duration };
            var aSize = new DoubleAnimationUsingKeyFrames { Duration = duration };
            var cPos = new DoubleAnimationUsingKeyFrames { Duration = duration };
            var cSize = new DoubleAnimationUsingKeyFrames { Duration = duration };

            for (int i = 0; i <= Samples; i++)
            {
                double u = (double)i / Samples;
                double lead = easing.Ease(u);
                double trail = Math.Pow(lead, TailLag);

                // Moving towards larger coordinates: the high edge leads. Otherwise the low edge.
                double pLo = positive ? trail : lead;
                double pHi = positive ? lead : trail;

                double lo = aLo0 + (aLo1 - aLo0) * pLo;
                double hi = aHi0 + (aHi1 - aHi0) * pHi;
                double size = Math.Max(1, hi - lo);

                double ratio = peak > 0 ? Math.Clamp((lead - trail) / peak, 0, 1) : 0;
                double cs = (cSize0 + (cSize1 - cSize0) * lead) * (1 - Squash * ratio);
                double cMid = cMid0 + (cMid1 - cMid0) * lead;

                var key = KeyTime.FromTimeSpan(TimeSpan.FromTicks((long)(duration.Ticks * u)));
                aLo.KeyFrames.Add(new LinearDoubleKeyFrame(lo, key));
                aSize.KeyFrames.Add(new LinearDoubleKeyFrame(size, key));
                cPos.KeyFrames.Add(new LinearDoubleKeyFrame(cMid - cs / 2, key));
                cSize.KeyFrames.Add(new LinearDoubleKeyFrame(cs, key));
            }

            animX = horizontal ? aLo : cPos;
            animY = horizontal ? cPos : aLo;
            animWidth = horizontal ? aSize : cSize;
            animHeight = horizontal ? cSize : aSize;
        }

        // max over progress p of (p - p^TailLag) - the largest gap between the two edges, as a
        // fraction of the distance travelled.
        private static double PeakStretch()
        {
            double best = 0;
            for (double p = 0; p <= 1.0001; p += 0.01)
            {
                best = Math.Max(best, p - Math.Pow(p, TailLag));
            }
            return best;
        }
    }
}
