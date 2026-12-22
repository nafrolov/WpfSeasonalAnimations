using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WpfSeasonalAnimations.GrassSway
{
    /// <summary>
    /// One baked grass tuft. Holds the Path visual and the per-tuft wind
    /// response; the geometry itself is shared from GrassShapeFactory.
    /// </summary>
    public class GrassParticle
    {
        // Design-space placement: the visible ground line is at y = 100 and
        // the bottom-center pivot sits at (50, 100).
        private const double PivotX = 50.0;
        private const double PivotY = 100.0;
        private const double DesignWidth = 100.0;

        // Sway tuning.
        private const double DegreesPerWindUnit = 6.0;
        private const double WaveAmplitudeDegrees = 2.2;
        private const double MaxBendDegrees = 22.0;
        private const double WaveCycles = 1.4;
        private const double TwoPi = Math.PI * 2.0;

        // ---- Placement ----
        public double X;                // canvas x of the root pivot

        // ---- Sway parameters ----
        public double BaseLean;         // natural static lean, degrees
        public double Flexibility;      // multiplier on wind-driven bend
        public double PhaseJitter;      // per-tuft wave phase offset, radians
        public double LayerPhase;       // depth-layer wave phase offset, radians

        // ---- Visual ----
        public Path Visual;
        public RotateTransform Rotate;

        public GrassParticle(double x, double rootY, double widthPx, double heightPx,
                             double baseLean, double flexibility, double phaseJitter,
                             double layerPhase, double opacity, Brush fill,
                             PathGeometry geometry)
        {
            X = x;
            BaseLean = baseLean;
            Flexibility = flexibility;
            PhaseJitter = phaseJitter;
            LayerPhase = layerPhase;

            // The geometry is authored 100 design units wide with its visible
            // ground line at y = 100. Rotate about the ground-line pivot,
            // scale to pixel size, then translate that pivot to (x, rootY).
            Rotate = new RotateTransform(baseLean, PivotX, PivotY);
            var scale = new ScaleTransform(widthPx / DesignWidth, heightPx / PivotY);
            var translate = new TranslateTransform(
                x - PivotX * scale.ScaleX,
                rootY - PivotY * scale.ScaleY);

            var group = new TransformGroup();
            group.Children.Add(Rotate);
            group.Children.Add(scale);
            group.Children.Add(translate);

            Visual = new Path
            {
                Data = geometry,
                Fill = fill,
                Opacity = opacity,
                IsHitTestVisible = false,
                RenderTransform = group
            };
        }

        /// <summary>
        /// Recomputes this tuft's bend for the current wind state. Angles are
        /// in degrees; positive leans right. <paramref name="effectiveWind"/>
        /// uses LeafFall's wind units, <paramref name="wavePhase"/> is the
        /// accumulated traveling-wave phase, and <paramref name="breezeGate"/>
        /// (0..1) silences the ambient ripple when the air is completely calm.
        /// </summary>
        public void Update(double effectiveWind, double gust, double wavePhase,
                           double canvasWidth, double breezeGate)
        {
            double xNorm = canvasWidth > 0 ? X / canvasWidth : 0;
            double wave = Math.Sin(wavePhase
                                   - xNorm * TwoPi * WaveCycles
                                   + LayerPhase
                                   + PhaseJitter);
            double waveDegrees = wave * WaveAmplitudeDegrees * breezeGate
                                 * (0.65 + 0.35 * Math.Abs(gust));

            double angle = BaseLean + Flexibility * (effectiveWind * DegreesPerWindUnit + waveDegrees);
            if (angle > MaxBendDegrees) angle = MaxBendDegrees;
            else if (angle < -MaxBendDegrees) angle = -MaxBendDegrees;

            Rotate.Angle = angle;
        }
    }
}
