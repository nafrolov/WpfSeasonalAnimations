using System;
using System.Windows;
using System.Windows.Media;

namespace WpfSeasonalAnimations.GrassSway
{
    /// <summary>
    /// Supplies baked grass-tuft geometries and summer meadow colors.
    /// Geometries are authored in a 100-wide design box: the visible ground
    /// line is at y = 100 and the roots continue down to y = 114 so the base
    /// stays covered when a tuft rotates about the ground line (50, 100).
    /// </summary>
    public static class GrassShapeFactory
    {
        private static readonly Random Rng = new Random();

        public enum TuftStyle { Balanced, Tall, WideFan, WindSwept }

        private const double RootY = 114.0;

        private static readonly PathGeometry BalancedGeometry = BuildBalancedTuft();
        private static readonly PathGeometry TallGeometry = BuildTallTuft();
        private static readonly PathGeometry WideFanGeometry = BuildWideFanTuft();
        private static readonly PathGeometry WindSweptGeometry = BuildWindSweptTuft();

        /// <summary>Returns a randomly chosen tuft style.</summary>
        public static TuftStyle GetRandomTuftStyle()
        {
            return (TuftStyle)Rng.Next(0, 4);
        }

        /// <summary>Returns the frozen tuft geometry for the given style.</summary>
        public static PathGeometry GetTuft(TuftStyle style)
        {
            switch (style)
            {
                case TuftStyle.Balanced: return BalancedGeometry;
                case TuftStyle.Tall: return TallGeometry;
                case TuftStyle.WideFan: return WideFanGeometry;
                default: return WindSweptGeometry;
            }
        }

        /// <summary>Returns a randomly chosen tuft geometry.</summary>
        public static PathGeometry GetRandomGeometry()
        {
            return GetTuft(GetRandomTuftStyle());
        }

        /// <summary>
        /// Returns a random summer meadow green, darkened by
        /// <paramref name="shade"/> (1.0 = unchanged, 0.74 = back layer).
        /// </summary>
        public static Brush GetRandomBrush(double shade = 1.0)
        {
            Color[] palette =
            {
                Color.FromRgb(0x2D, 0x6A, 0x2E), // deep meadow green
                Color.FromRgb(0x3C, 0x7A, 0x2F), // forest green
                Color.FromRgb(0x4F, 0x8F, 0x35), // meadow green
                Color.FromRgb(0x64, 0x9E, 0x3B), // fresh green
                Color.FromRgb(0x7C, 0xB3, 0x42), // sunlit green
                Color.FromRgb(0x8F, 0xBF, 0x4D), // yellow-green
                Color.FromRgb(0x5B, 0x8C, 0x2A), // olive green
            };

            var c = palette[Rng.Next(palette.Length)];
            double s = shade < 0 ? 0 : (shade > 1 ? 1 : shade);
            var brush = new SolidColorBrush(Color.FromRgb(
                (byte)Math.Round(c.R * s),
                (byte)Math.Round(c.G * s),
                (byte)Math.Round(c.B * s)));
            brush.Freeze();
            return brush;
        }

        // ------------------------------------------------------------------
        //  Tuft variants. Each tuft has 4-6 blades rooted across the central
        //  part of the design box, so neighbouring tufts overlap at their
        //  bases and form an unbroken bottom edge.
        // ------------------------------------------------------------------

        private static PathGeometry BuildBalancedTuft()
        {
            var geo = NewGeometry();
            AddBlade(geo, 30.0, 5.0, 46.0, 6.2, -2.0, -2.0);
            AddBlade(geo, 40.0, 27.0, 18.0, 6.2, -1.5, -1.0);
            AddBlade(geo, 50.0, 52.0, 2.0, 6.2, 1.5, 2.0);
            AddBlade(geo, 60.0, 75.0, 20.0, 6.2, 1.5, 1.5);
            AddBlade(geo, 70.0, 95.0, 48.0, 6.2, 2.0, 2.5);
            geo.Freeze();
            return geo;
        }

        private static PathGeometry BuildTallTuft()
        {
            var geo = NewGeometry();
            AddBlade(geo, 31.0, 14.0, 34.0, 7.0, -2.5, -2.5);
            AddBlade(geo, 43.5, 39.0, 4.0, 7.0, -1.5, -1.5);
            AddBlade(geo, 56.5, 60.0, 1.0, 7.0, 2.0, 1.5);
            AddBlade(geo, 69.0, 88.0, 28.0, 7.0, 3.0, 3.0);
            geo.Freeze();
            return geo;
        }

        private static PathGeometry BuildWideFanTuft()
        {
            var geo = NewGeometry();
            AddBlade(geo, 29.0, 2.0, 56.0, 5.2, -3.0, -3.0);
            AddBlade(geo, 37.5, 17.0, 36.0, 5.2, -2.0, -2.0);
            AddBlade(geo, 45.5, 35.0, 16.0, 5.2, -1.0, -1.0);
            AddBlade(geo, 54.5, 57.0, 10.0, 5.2, 1.2, 1.5);
            AddBlade(geo, 62.5, 79.0, 30.0, 5.2, 2.2, 2.0);
            AddBlade(geo, 71.0, 98.0, 58.0, 5.2, 3.0, 3.0);
            geo.Freeze();
            return geo;
        }

        private static PathGeometry BuildWindSweptTuft()
        {
            var geo = NewGeometry();
            AddBlade(geo, 31.0, 30.0, 26.0, 6.0, 3.0, 8.0);
            AddBlade(geo, 40.0, 48.0, 6.0, 6.0, 4.0, 9.0);
            AddBlade(geo, 50.0, 68.0, 10.0, 6.0, 5.0, 10.0);
            AddBlade(geo, 60.0, 86.0, 28.0, 6.0, 5.0, 11.0);
            AddBlade(geo, 69.0, 97.0, 52.0, 6.0, 4.0, 8.0);
            geo.Freeze();
            return geo;
        }

        private static PathGeometry NewGeometry()
        {
            // Nonzero unions overlapping blades instead of punching holes
            // where they cross near the base.
            return new PathGeometry { FillRule = FillRule.Nonzero };
        }

        /// <summary>
        /// Adds one curved, tapering blade. <paramref name="bow"/> bends the
        /// middle of the blade sideways; positive <paramref name="tipCurl"/>
        /// curls the tip further to the right.
        /// </summary>
        private static void AddBlade(PathGeometry geo, double rootX, double tipX, double tipY,
                                     double baseHalfWidth, double bow, double tipCurl)
        {
            double height = RootY - tipY;

            // Centerline control points: leave the root fairly upright, then
            // let the upper half lean and the tip curl.
            var c1 = new Point(
                rootX + (tipX - rootX) * 0.20 + bow * 0.55,
                RootY - height * 0.38);
            var c2 = new Point(
                rootX + (tipX - rootX) * 0.70 + bow * 0.10 - tipCurl,
                RootY - height * 0.74);

            var leftBase = new Point(rootX - baseHalfWidth, RootY);
            var rightBase = new Point(rootX + baseHalfWidth, RootY);
            var tip = new Point(tipX, tipY);

            var fig = new PathFigure
            {
                StartPoint = leftBase,
                IsClosed = true,
                IsFilled = true
            };

            // Left edge: base -> tip.
            fig.Segments.Add(new BezierSegment(
                new Point(c1.X - baseHalfWidth * 0.82, c1.Y),
                new Point(c2.X - baseHalfWidth * 0.24, c2.Y),
                tip,
                true));

            // Right edge: tip -> base.
            fig.Segments.Add(new BezierSegment(
                new Point(c2.X + baseHalfWidth * 0.24, c2.Y),
                new Point(c1.X + baseHalfWidth * 0.82, c1.Y),
                rightBase,
                true));

            fig.Segments.Add(new LineSegment(leftBase, true));
            geo.Figures.Add(fig);
        }
    }
}
