using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

using System;
using System.Diagnostics;
using System.Numerics;
using Windows.UI;

namespace modterm
{
    /// <summary>One frame of the screen effect: how far it has faded in, and its clock.</summary>
    public readonly record struct ScreenEffectFrame(float Intensity, float Seconds)
    {
        public bool IsActive => Intensity > 0.001f;
    }

    /// <summary>
    /// "Water" screen effect: the rendered terminal wavers as if seen through gently moving water,
    /// while default-colored text drifts through the theme palette.
    /// </summary>
    /// <remarks>
    /// The ripple is two small tileable turbulence tiles, generated once and cached, wrapped to
    /// cover any area and slid in opposite directions. Their average drives a displacement map
    /// over the page, so each frame only samples cached textures and displaces one image.
    /// </remarks>
    internal static class WaterEffect
    {
        private const float TileSize = 512f;
        private const float MaxColorBlend = 1f;

        private static DisplacementMapEffect? _displacement;
        private static Transform2DEffect? _driftA;
        private static Transform2DEffect? _driftB;

        public static void Draw(CanvasDrawingSession ds, ICanvasImage page, ScreenEffectFrame frame, UserAppConfiguration config)
        {
            EnsureEffectGraph();
            float t = frame.Seconds;
            _driftA!.TransformMatrix = Matrix3x2.CreateTranslation(t * 9f, t * 21f);
            _driftB!.TransformMatrix = Matrix3x2.CreateTranslation(t * -14f, t * -8f);
            _displacement!.Amount = Math.Max(0f, config.WaterMaxDisplacement) * frame.Intensity;
            _displacement.Source = page;
            try
            {
                ds.DrawImage(_displacement);
            }
            finally
            {
                // The page command list is disposed after this frame.
                _displacement.Source = null;
            }
        }

        /// <summary>
        /// Blends the default terminal foreground toward a color that cycles through the
        /// theme's chromatic ANSI colors.
        /// </summary>
        public static Color GetTextColor(UserAppConfiguration config, ScreenEffectFrame frame, Color defaultText, ReadOnlySpan<Color> palette)
        {
            if (palette.Length == 0)
                return defaultText;

            float position = frame.Seconds / Math.Max(0.1f, config.WaterColorSpeed);
            float whole = MathF.Floor(position);
            int index = (int)whole % palette.Length;
            if (index < 0)
                index += palette.Length;
            float blend = SmoothStep(position - whole);
            Color cycle = Lerp(palette[index], palette[(index + 1) % palette.Length], blend);
            return Lerp(defaultText, cycle, MaxColorBlend * frame.Intensity);
        }

        private static void EnsureEffectGraph()
        {
            if (_displacement != null)
                return;

            // Stretched frequencies make the bands wider than tall, like swells on water.
            _driftA = new Transform2DEffect { Source = CreateWaterTile(seed: 11, new Vector2(0.0025f, 0.009f)) };
            _driftB = new Transform2DEffect { Source = CreateWaterTile(seed: 29, new Vector2(0.005f, 0.007f)) };
            var mix = new ArithmeticCompositeEffect
            {
                Source1 = _driftA,
                Source2 = _driftB,
                MultiplyAmount = 0f,
                Source1Amount = 0.5f,
                Source2Amount = 0.5f,
                Offset = 0f,
            };

            _displacement = new DisplacementMapEffect
            {
                Displacement = mix,
                XChannelSelect = EffectChannelSelect.Red,
                YChannelSelect = EffectChannelSelect.Green,
            };
        }

        private static ICanvasImage CreateWaterTile(int seed, Vector2 frequency)
        {
            var noise = new TurbulenceEffect
            {
                Size = new Vector2(TileSize),
                Frequency = frequency,
                Octaves = 1,
                Seed = seed,
                Tileable = true,
                // Fractal sum centers on 0.5, so the page wobbles in place instead of drifting.
                Noise = TurbulenceEffectNoise.FractalSum,
            };

            // Turbulence varies alpha too; make it opaque so the map reads plain channel values.
            var opaque = new ColorMatrixEffect
            {
                Source = noise,
                ColorMatrix = new Matrix5x4 { M11 = 1f, M22 = 1f, M33 = 1f, M44 = 0f, M54 = 1f },
            };

            var tile = new CropEffect
            {
                Source = opaque,
                SourceRectangle = new Windows.Foundation.Rect(0, 0, TileSize, TileSize),
                CacheOutput = true,
            };

            return new BorderEffect
            {
                Source = tile,
                ExtendX = CanvasEdgeBehavior.Wrap,
                ExtendY = CanvasEdgeBehavior.Wrap,
            };
        }

        private static float SmoothStep(float x) => x * x * (3f - 2f * x);

        private static Color Lerp(Color from, Color to, float amount)
        {
            amount = Math.Clamp(amount, 0f, 1f);
            static byte Mix(byte a, byte b, float t) => (byte)Math.Round(a + ((b - a) * t));
            return Color.FromArgb(
                Mix(from.A, to.A, amount),
                Mix(from.R, to.R, amount),
                Mix(from.G, to.G, amount),
                Mix(from.B, to.B, amount));
        }
    }

    public sealed partial class ModtermWindow
    {
        private const float ScreenEffectFadeInSeconds = 2.5f;
        private const float ScreenEffectFadeOutSeconds = 0.5f;

        private readonly Stopwatch _screenEffectClock = new();
        private DispatcherQueueTimer? _idleCheckTimer;
        private DispatcherQueueTimer? _screenEffectFrameTimer;
        private DateTime _lastUserInputUtc = DateTime.UtcNow;
        private Windows.Foundation.Point _lastIdlePointerPosition;
        private bool _screenEffectRunning;
        private bool _screenEffectFadingOut;
        private float _screenEffectIntensity;
        private double _screenEffectLastTickSeconds;
        private AnimationEffect? _appliedAnimationEffect;
        private bool _animationAlwaysOnApplied;

        /// <summary>"Leave Animation Enabled": the effect keeps running through input and focus loss.</summary>
        private bool IsAnimationAlwaysOn =>
            _uac is { IsAnimationEnabled: true, IsAnimationAlwaysOn: true };

        private bool ScreenEffectHoldsThroughInput => IsAnimationAlwaysOn;

        internal ScreenEffectFrame CurrentScreenEffectFrame => _screenEffectRunning
            ? new ScreenEffectFrame(
                _screenEffectIntensity * _screenEffectIntensity * (3f - 2f * _screenEffectIntensity),
                (float)_screenEffectClock.Elapsed.TotalSeconds)
            : default;

        private void InitializeScreenEffects()
        {
            RootGrid.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(RootGrid_PointerMoved_Idle), handledEventsToo: true);
            RootGrid.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => NoteUserInput()), handledEventsToo: true);
            RootGrid.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, _) => NoteUserInput()), handledEventsToo: true);
            RootGrid.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, _) => NoteUserInput()), handledEventsToo: true);

            _idleCheckTimer = DispatcherQueue.CreateTimer();
            _idleCheckTimer.Interval = TimeSpan.FromSeconds(1);
            _idleCheckTimer.Tick += (_, _) => CheckForIdle();
            _idleCheckTimer.Start();

            _screenEffectFrameTimer = DispatcherQueue.CreateTimer();
            _screenEffectFrameTimer.Interval = TimeSpan.FromMilliseconds(33);
            _screenEffectFrameTimer.Tick += (_, _) => AdvanceScreenEffect();

            ApplyAnimationSettings();
        }

        private void ShutdownScreenEffects()
        {
            _idleCheckTimer?.Stop();
            _screenEffectFrameTimer?.Stop();
            _screenEffectRunning = false;
            WordRainEffect.Reset();
        }

        private void RootGrid_PointerMoved_Idle(object sender, PointerRoutedEventArgs e)
        {
            // Layout changes can raise moves for a stationary pointer; only real motion counts.
            var position = e.GetCurrentPoint(RootGrid).Position;
            if (position == _lastIdlePointerPosition)
                return;

            _lastIdlePointerPosition = position;
            NoteUserInput();
        }

        private void NoteUserInput()
        {
            _lastUserInputUtc = DateTime.UtcNow;
            if (_screenEffectRunning && !ScreenEffectHoldsThroughInput)
                EndScreenEffect();
        }

        private void OnScreenEffectWindowActivationChanged(bool isActive)
        {
            if (IsAnimationAlwaysOn)
            {
                // Keep drawing while the window is in the background.
                StartScreenEffect();
                return;
            }

            if (isActive)
            {
                // Coming back to the window is user activity: stop an idle-triggered run
                // and restart the wait clock.
                _lastUserInputUtc = DateTime.UtcNow;
                if (_screenEffectRunning)
                    EndScreenEffect();
            }
        }

        /// <summary>Brings the running effect in line with the animation settings after they change.</summary>
        private void ApplyAnimationSettings()
        {
            if (_screenEffectFrameTimer is null || _uac is not UserAppConfiguration config)
                return;

            if (_appliedAnimationEffect != config.AnimationEffect)
            {
                _appliedAnimationEffect = config.AnimationEffect;
                WordRainEffect.Reset();
            }

            bool alwaysOn = IsAnimationAlwaysOn;
            if (!config.IsAnimationEnabled)
            {
                EndScreenEffect();
            }
            else if (alwaysOn)
            {
                // Theme changes reload configuration. Always-on should resume on the new colors.
                StartScreenEffect();
            }
            else if (_animationAlwaysOnApplied && _screenEffectRunning)
            {
                // Always-on was just turned off. An idle-triggered run is left alone.
                EndScreenEffect();
            }

            _animationAlwaysOnApplied = alwaysOn;
            InvalidateModtermCanvas();
        }

        private void CheckForIdle()
        {
            if (_screenEffectRunning && !_screenEffectFadingOut)
                return;

            if (_uac is not UserAppConfiguration config)
                return;

            if (IsAnimationAlwaysOn)
            {
                StartScreenEffect();
                return;
            }

            if (!config.IsAnimationEnabled || _screenEffectRunning)
                return;

            var waitTime = TimeSpan.FromSeconds(Math.Max(1f, config.AnimationWaitSeconds));
            if (DateTime.UtcNow - _lastUserInputUtc >= waitTime)
                StartScreenEffect();
        }

        private void StartScreenEffect()
        {
            _screenEffectFadingOut = false;
            if (_screenEffectRunning)
                return;

            _screenEffectRunning = true;
            _screenEffectIntensity = 0f;
            WordRainEffect.Reset();
            _screenEffectClock.Restart();
            _screenEffectLastTickSeconds = 0;
            _screenEffectFrameTimer?.Start();
        }

        /// <summary>Fades the effect out; it stops once fully faded.</summary>
        private void EndScreenEffect()
        {
            if (_screenEffectRunning)
                _screenEffectFadingOut = true;
        }

        private void StopScreenEffect()
        {
            _screenEffectFrameTimer?.Stop();
            _screenEffectClock.Stop();
            _screenEffectRunning = false;
            _screenEffectFadingOut = false;
            _screenEffectIntensity = 0f;
            WordRainEffect.Reset();
            InvalidateModtermCanvas();
        }

        private void AdvanceScreenEffect()
        {
            double now = _screenEffectClock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.25, now - _screenEffectLastTickSeconds);
            _screenEffectLastTickSeconds = now;

            if (_screenEffectFadingOut)
            {
                _screenEffectIntensity -= dt / ScreenEffectFadeOutSeconds;
                if (_screenEffectIntensity <= 0f)
                {
                    StopScreenEffect();
                    return;
                }
            }
            else
            {
                _screenEffectIntensity = Math.Min(1f, _screenEffectIntensity + (dt / ScreenEffectFadeInSeconds));
            }

            InvalidateModtermCanvas();
        }
    }
}
