using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WpfSeasonalAnimations.GrassSway
{
    /// <summary>
    /// A persistent bottom meadow: overlapping baked grass tufts fill the
    /// control from its bottom edge up to GroundLevel and sway in the wind.
    /// </summary>
    public partial class GrassSwayControl : UserControl
    {
        private sealed class LayerSpec
        {
            public readonly double MinHeightFactor;
            public readonly double MaxHeightFactor;
            public readonly double Shade;
            public readonly double LayerPhase;

            public LayerSpec(double minHeightFactor, double maxHeightFactor, double shade, double layerPhase)
            {
                MinHeightFactor = minHeightFactor;
                MaxHeightFactor = maxHeightFactor;
                Shade = shade;
                LayerPhase = layerPhase;
            }
        }

        // Drawn back to front. Back tufts are tallest/darkest and define the
        // ragged top edge; front tufts are shorter and brighter.
        private static readonly LayerSpec[] Layers =
        {
            new LayerSpec(0.82, 1.00, 0.74, 0.90),
            new LayerSpec(0.72, 0.92, 0.87, 0.25),
            new LayerSpec(0.62, 0.84, 1.00, -0.40),
        };

        // Field layout tuning.
        private const double MinAspect = 0.66;
        private const double MaxAspect = 0.92;
        // Conservative fraction of the smallest tuft's width used as the
        // centre-to-centre step. Neighbouring root clusters overlap at the
        // ground line even with the maximum jitter and step.
        private const double RootCoverage = 0.38;
        private const double BaseLeanRange = 2.5;  // +/- degrees
        private const double MinFlexibility = 0.7;
        private const double MaxFlexibility = 1.3;
        private const double MaxPhaseJitter = 0.15;

        // Gust and ripple tuning (gust waveform mirrors LeafFallControl).
        private const double GustFrequency = 0.9;       // radians per second
        private const double GustSharpness = 2.4;
        private const double WindToEffective = 3.0;     // gust * Gustiness * 3.0
        private const double WaveAngularSpeed = 2.0;    // radians per second
        private const double TwoPi = Math.PI * 2.0;

        // Reversal easing time constants (seconds). Larger = softer/slower.
        private const double WindSmoothingSeconds = 0.25;
        private const double WaveDirectionSmoothingSeconds = 0.30;

        private readonly List<GrassParticle> _particles = new List<GrassParticle>();
        private readonly Random _rng = new Random();

        private bool _renderingHooked;
        private DateTime _lastFrameTime = DateTime.UtcNow;
        private double _gustPhase;
        private double _gust;
        private double _wavePhase;
        private double _smoothedWind;   // low-passed effective wind, LeafFall units
        private double _waveDirection;  // eased -1..+1 ripple travel direction
        private bool _windStateInitialized;

        public GrassSwayControl()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            SizeChanged += OnSizeChanged;
        }

        // ------------------------------------------------------------------
        //  Dependency Properties
        // ------------------------------------------------------------------

        public static readonly DependencyProperty WindProperty =
            DependencyProperty.Register(nameof(Wind), typeof(double), typeof(GrassSwayControl),
                new PropertyMetadata(0.0));

        /// <summary>
        /// Horizontal wind strength. Positive pushes the grass right, negative
        /// pushes it left. Range roughly -3 .. +3 feels natural.
        /// </summary>
        public double Wind
        {
            get => (double)GetValue(WindProperty);
            set => SetValue(WindProperty, value);
        }

        public static readonly DependencyProperty GustinessProperty =
            DependencyProperty.Register(nameof(Gustiness), typeof(double), typeof(GrassSwayControl),
                new PropertyMetadata(0.4));

        /// <summary>
        /// How much the wind fluctuates over time. 0 = steady wind, 1 = very gusty.
        /// </summary>
        public double Gustiness
        {
            get => (double)GetValue(GustinessProperty);
            set => SetValue(GustinessProperty, value);
        }

        public static readonly DependencyProperty GroundLevelProperty =
            DependencyProperty.Register(nameof(GroundLevel), typeof(double), typeof(GrassSwayControl),
                new PropertyMetadata(0.35, OnFieldPropertyChanged));

        /// <summary>
        /// Fraction of the control height filled with grass, measured up from
        /// the bottom edge. 0.35 fills the lower 35% of the control.
        /// </summary>
        public double GroundLevel
        {
            get => (double)GetValue(GroundLevelProperty);
            set => SetValue(GroundLevelProperty, value);
        }

        public static readonly DependencyProperty ScaleFactorProperty =
            DependencyProperty.Register(nameof(ScaleFactor), typeof(double), typeof(GrassSwayControl),
                new PropertyMetadata(1.0, OnFieldPropertyChanged));

        /// <summary>
        /// Grass tuft size multiplier. Larger values make broader, chunkier
        /// tufts and reduce their count; the field still fills to GroundLevel.
        /// </summary>
        public double ScaleFactor
        {
            get => (double)GetValue(ScaleFactorProperty);
            set => SetValue(ScaleFactorProperty, value);
        }

        public static readonly DependencyProperty OpacityFactorProperty =
            DependencyProperty.Register(nameof(OpacityFactor), typeof(double), typeof(GrassSwayControl),
                new PropertyMetadata(1.0, OnFieldPropertyChanged));

        /// <summary>Opacity multiplier applied to every tuft (0..1).</summary>
        public double OpacityFactor
        {
            get => (double)GetValue(OpacityFactorProperty);
            set => SetValue(OpacityFactorProperty, value);
        }

        public static readonly DependencyProperty FillProperty =
            DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(GrassSwayControl),
                new PropertyMetadata(null, OnFieldPropertyChanged));

        /// <summary>
        /// If set, every tuft uses this brush. If null, each tuft gets a
        /// random summer meadow green, shaded by depth layer.
        /// </summary>
        public Brush Fill
        {
            get => (Brush)GetValue(FillProperty);
            set => SetValue(FillProperty, value);
        }

        private static void OnFieldPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is GrassSwayControl control && control.IsLoaded)
            {
                control.BuildField();
            }
        }

        // ------------------------------------------------------------------
        //  Lifecycle
        // ------------------------------------------------------------------

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _windStateInitialized = false;
            if (!_renderingHooked)
            {
                _lastFrameTime = DateTime.UtcNow;
                CompositionTarget.Rendering += OnRendering;
                _renderingHooked = true;
            }

            BuildField();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (_renderingHooked)
            {
                CompositionTarget.Rendering -= OnRendering;
                _renderingHooked = false;
            }
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (IsLoaded)
            {
                BuildField();
            }
        }

        // ------------------------------------------------------------------
        //  Field construction
        // ------------------------------------------------------------------

        private void BuildField()
        {
            ParticleCanvas.Children.Clear();
            _particles.Clear();

            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 1 || h <= 1) return;

            double bandHeight = h * Clamp01(GroundLevel);
            if (bandHeight < 2.0) return;

            double scale = Math.Max(0.1, ScaleFactor);
            double opacityFactor = Clamp01(OpacityFactor);

            for (int layerIndex = 0; layerIndex < Layers.Length; layerIndex++)
            {
                var layer = Layers[layerIndex];

                // Spacing is based on the smallest tuft this layer can make,
                // so roots stay continuous despite height/aspect/jitter.
                double minTuftWidth = bandHeight * layer.MinHeightFactor * MinAspect * scale;
                double spacing = Math.Max(2.0, minTuftWidth * RootCoverage);

                double x = spacing * (-0.25 + layerIndex * 0.10 + _rng.NextDouble() * 0.15);
                while (x < w + spacing * 0.8)
                {
                    double heightFactor = layer.MinHeightFactor
                        + _rng.NextDouble() * (layer.MaxHeightFactor - layer.MinHeightFactor);
                    double heightPx = bandHeight * heightFactor;
                    double aspect = MinAspect + _rng.NextDouble() * (MaxAspect - MinAspect);
                    double widthPx = heightPx * aspect * scale;

                    double jitter = (_rng.NextDouble() - 0.5) * spacing * 0.10;
                    Brush brush = Fill ?? GrassShapeFactory.GetRandomBrush(layer.Shade);
                    double opacity = opacityFactor * (0.88 + _rng.NextDouble() * 0.12);
                    double baseLean = (_rng.NextDouble() * 2.0 - 1.0) * BaseLeanRange;
                    double flexibility = MinFlexibility
                        + _rng.NextDouble() * (MaxFlexibility - MinFlexibility);
                    double phaseJitter = (_rng.NextDouble() * 2.0 - 1.0) * MaxPhaseJitter;

                    var tuft = new GrassParticle(
                        x + jitter, h, widthPx, heightPx,
                        baseLean, flexibility, phaseJitter, layer.LayerPhase,
                        opacity, brush, GrassShapeFactory.GetRandomGeometry());

                    ParticleCanvas.Children.Add(tuft.Visual);
                    _particles.Add(tuft);

                    x += spacing * (0.90 + _rng.NextDouble() * 0.20);
                }
            }
        }

        // ------------------------------------------------------------------
        //  Main loop
        // ------------------------------------------------------------------

        private void OnRendering(object? sender, EventArgs e)
        {
            var now = DateTime.UtcNow;
            double dt = (now - _lastFrameTime).TotalSeconds;
            _lastFrameTime = now;
            if (dt <= 0 || dt > 0.5) dt = 1.0 / 60.0;

            if (_particles.Count == 0) return;

            UpdateGust(dt);

            double wind = Wind;
            double gustiness = Gustiness;

            // Smooth the wind driving the bend so a gust zero crossing does not
            // snap every tuft to the opposite side in one frame. Steady state
            // still equals the full target, so wind can freely change direction.
            double targetWind = wind + _gust * gustiness * WindToEffective;

            // Ease the ripple's travel direction instead of flipping it on sign changes.
            double targetDirection;
            if (wind > 0) targetDirection = 1;
            else if (wind < 0) targetDirection = -1;
            else targetDirection = _gust >= 0 ? 1 : -1;

            if (!_windStateInitialized)
            {
                // Start at the current target so a slow first frame after load
                // cannot produce a large smoothing step.
                _smoothedWind = targetWind;
                _waveDirection = targetDirection;
                _windStateInitialized = true;
            }
            else
            {
                _smoothedWind = SmoothTowards(_smoothedWind, targetWind, dt, WindSmoothingSeconds);
                _waveDirection = SmoothTowards(_waveDirection, targetDirection, dt, WaveDirectionSmoothingSeconds);
            }

            _wavePhase += dt * WaveAngularSpeed * _waveDirection;
            if (_wavePhase > TwoPi) _wavePhase -= TwoPi;
            else if (_wavePhase < -TwoPi) _wavePhase += TwoPi;

            double breezeGate = Math.Min(1.0, Math.Abs(wind) + Math.Abs(gustiness) * 2.0);
            double w = ActualWidth;

            for (int i = 0; i < _particles.Count; i++)
            {
                _particles[i].Update(_smoothedWind, _gust, _wavePhase, w, breezeGate);
            }
        }

        private void UpdateGust(double dt)
        {
            _gustPhase += dt * GustFrequency;

            // Base sine, shaped to sharpen peaks and leave near-calm periods,
            // scaled by a slower oscillation so gusts do not feel periodic.
            double s = Math.Sin(_gustPhase);
            double shaped = Math.Sign(s) * Math.Pow(Math.Abs(s), 1.0 / GustSharpness);
            double slow = 0.6 + 0.4 * Math.Sin(_gustPhase * 0.23 + 1.7);

            _gust = shaped * slow;
        }

        /// <summary>
        /// Moves <paramref name="current"/> toward <paramref name="target"/> with
        /// an exponential time constant. Independent of frame rate; dt must be > 0.
        /// </summary>
        private static double SmoothTowards(double current, double target, double dt, double timeConstant)
        {
            if (timeConstant <= 0) return target;
            double alpha = 1.0 - Math.Exp(-dt / timeConstant);
            return current + (target - current) * alpha;
        }

        private static double Clamp01(double value)
        {
            return value < 0 ? 0 : (value > 1 ? 1 : value);
        }

        // ------------------------------------------------------------------
        //  Public helper
        // ------------------------------------------------------------------

        /// <summary>Remove all grass tufts immediately.</summary>
        public void Clear()
        {
            ParticleCanvas.Children.Clear();
            _particles.Clear();
        }
    }
}
