using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Effects;

using System;
using System.Numerics;
using Windows.UI;

namespace modterm
{
    /// <summary>
    /// "Anamorphic Flare" screen effect: a wandering highlight blooms into the
    /// long horizontal streak, oval bokeh ghosts and veiling wash of a cinema
    /// lens shot with anamorphic glass. The flare is added over the page with a
    /// screen blend, so text glows through the light instead of being covered.
    /// </summary>
    /// <remarks>
    /// Shapes are gradient-filled ellipses (soft falloff for free). Win2D
    /// gradient brushes live in absolute canvas coordinates, so every brush is
    /// centered where its shape sits. The hot core runs through a gaussian
    /// bloom, and the bright filament is a small dot stretched sideways and
    /// smeared by a directional blur, which is how the wide thin anamorphic
    /// line is actually formed in camera. Shape alphas stay at their base
    /// strength and the fade, glow and breathing ride on one opacity pass.
    /// </remarks>
    internal static class AnamorphicFlareEffect
    {
        // Palette sampled from the reference flare: ice-blue light with a warm
        // amber ghost and a faint rose smear at the top of the column.
        private static readonly Color Hot = Color.FromArgb(255, 235, 245, 255);
        private static readonly Color StreakCore = Color.FromArgb(255, 205, 232, 255);
        private static readonly Color StreakBand = Color.FromArgb(255, 75, 135, 235);
        private static readonly Color GhostBlue = Color.FromArgb(255, 95, 165, 255);
        private static readonly Color GhostTeal = Color.FromArgb(255, 90, 215, 205);
        private static readonly Color GhostAmber = Color.FromArgb(255, 255, 170, 95);
        private static readonly Color GhostRose = Color.FromArgb(255, 205, 85, 125);

        public static void Draw(
            CanvasDrawingSession ds,
            ICanvasImage page,
            float width,
            float height,
            ScreenEffectFrame frame,
            UserAppConfiguration config)
        {
            if (!frame.IsActive || width <= 0f || height <= 0f)
                return;

            float t = frame.Seconds;
            float energy = frame.Intensity
                * Math.Clamp(config.FlareGlow / 100f, 0f, 1f)
                * Breathe(t);
            if (energy <= 0.001f)
                return;

            // Slow lissajous wander around center, like a highlight drifting
            // across a dark set. Drift speed only changes how fast it wanders.
            float rate = 0.10f + Math.Max(0f, config.FlareDriftSpeed) * 0.006f;
            float lx = width * 0.5f + (width * 0.16f) * MathF.Sin(t * rate + 0.7f);
            float ly = height * 0.5f + (height * 0.10f) * MathF.Sin(t * rate * 0.83f);

            using var flare = new CanvasCommandList(ds);
            using (var fs = flare.CreateDrawingSession())
            {
                DrawVeil(fs, lx, ly, width, height);
                DrawStreaks(fs, lx, ly, width, t);
                DrawGhosts(fs, lx, ly, t);
                DrawCore(fs, lx, ly);
            }

            using var fade = new OpacityEffect { Source = flare, Opacity = energy };
            using var screen = new BlendEffect
            {
                Background = page,
                Foreground = fade,
                Mode = BlendEffectMode.Screen
            };
            ds.DrawImage(screen);
        }

        /// <summary>Flares respond to what the scene throws at them; breathe gently.</summary>
        private static float Breathe(float t)
            => 0.82f + 0.14f * MathF.Sin(t * 0.9f) + 0.04f * MathF.Sin(t * 2.3f + 1.1f);

        /// <summary>The faint blue wash a bright source leaves over the whole frame.</summary>
        private static void DrawVeil(CanvasDrawingSession fs, float lx, float ly, float width, float height)
        {
            float rx = Math.Max(width, height) * 0.75f;
            float ry = rx * 0.8f;
            fs.FillEllipse(lx - rx, ly - ry, rx * 2f, ry * 2f, Radial(fs, lx, ly, rx, ry,
                new CanvasGradientStop(0f, WithAlpha(StreakBand, 0.16f)),
                new CanvasGradientStop(0.6f, WithAlpha(StreakBand, 0.08f)),
                new CanvasGradientStop(1f, WithAlpha(StreakBand, 0f))));
        }

        /// <summary>
        /// The signature anamorphic streak: a wide soft band plus a thin bright
        /// filament stretched past the frame edges.
        /// </summary>
        private static void DrawStreaks(CanvasDrawingSession fs, float lx, float ly, float width, float t)
        {
            float bandWidth = width * 1.5f;
            float bandHeight = 70f + 10f * MathF.Sin(t * 0.6f);
            fs.FillEllipse(
                lx - (bandWidth * 0.5f), ly - (bandHeight * 0.5f), bandWidth, bandHeight,
                Radial(fs, lx, ly, bandWidth * 0.5f, bandHeight * 0.5f,
                    new CanvasGradientStop(0f, WithAlpha(StreakBand, 0.75f)),
                    new CanvasGradientStop(0.55f, WithAlpha(StreakBand, 0.35f)),
                    new CanvasGradientStop(1f, WithAlpha(StreakBand, 0f))));

            // Hot dot -> stretch sideways -> directional smear: the wide thin
            // line anamorphic glass draws around any bright point.
            const float dotWidth = 26f;
            const float dotHeight = 5f;
            using var dot = new CanvasCommandList(fs);
            using (var dds = dot.CreateDrawingSession())
                dds.FillEllipse(0f, 0f, dotWidth, dotHeight, WithAlpha(StreakCore, 1f));
            // Stretch past the frame on both sides: the light wanders up to
            // 16% of the width off-center, so the filament has to over-cover
            // or its tapered end would show inside the frame.
            float stretch = (width * 1.4f) / dotWidth;
            using var move = new Transform2DEffect
            {
                Source = dot,
                TransformMatrix = Matrix3x2.CreateScale(stretch, 1f, new Vector2(dotWidth * 0.5f, dotHeight * 0.5f))
            };
            using var smear = new DirectionalBlurEffect
            {
                Source = move,
                Angle = 0f,
                BlurAmount = 3f
            };
            // The stretched dot's center sits at its source midpoint; land it
            // on the light.
            fs.DrawImage(smear, lx - (dotWidth * 0.5f), ly - (dotHeight * 0.5f));
        }

        /// <summary>
        /// Bokeh ghosts stacked along the vertical through the light, cool above
        /// and warm below, plus the horizontal ovals flanking the core.
        /// </summary>
        private static void DrawGhosts(CanvasDrawingSession fs, float lx, float ly, float t)
        {
            float w1 = MathF.Sin(t * 0.7f + 1.3f) * 6f;
            float w2 = MathF.Sin(t * 0.4f + 2.1f) * 8f;
            float w3 = MathF.Sin(t * 0.5f + 0.4f) * 4f;

            // Above: bead, soft disc, faint rose smear at the frame top.
            Disc(fs, lx + w1, ly - 58f - w3, 9f, GhostBlue, 0.85f);
            Disc(fs, lx + w2, ly - 112f - w3, 28f, GhostBlue, 0.40f);
            fs.FillEllipse(
                lx - 55f + w2, ly - 208f, 90f, 60f,
                Radial(fs, lx - 10f + w2, ly - 178f, 45f, 30f,
                    new CanvasGradientStop(0f, WithAlpha(GhostRose, 0.25f)),
                    new CanvasGradientStop(1f, WithAlpha(GhostRose, 0f))));

            // Below: teal bead, amber smear, teal drop.
            Disc(fs, lx + w1, ly + 52f + w3, 7f, GhostTeal, 0.80f);
            fs.FillEllipse(
                lx - 37f + w2, ly + 83f + w3, 74f, 26f,
                Radial(fs, lx + w2, ly + 96f + w3, 37f, 13f,
                    new CanvasGradientStop(0f, WithAlpha(GhostAmber, 0.45f)),
                    new CanvasGradientStop(1f, WithAlpha(GhostAmber, 0f))));
            fs.FillEllipse(
                lx - 13f + w1, ly + 131f + w3, 26f, 34f,
                Radial(fs, lx + w1, ly + 148f + w3, 13f, 17f,
                    new CanvasGradientStop(0f, WithAlpha(GhostTeal, 0.32f)),
                    new CanvasGradientStop(1f, WithAlpha(GhostTeal, 0f))));

            // Anamorphic bokeh stretches circles into ovals lying on the streak.
            fs.FillEllipse(
                lx - 110f, ly - 20f, 64f, 40f,
                Radial(fs, lx - 78f, ly, 32f, 20f,
                    new CanvasGradientStop(0f, WithAlpha(Hot, 0.32f)),
                    new CanvasGradientStop(0.8f, WithAlpha(Hot, 0.12f)),
                    new CanvasGradientStop(1f, WithAlpha(Hot, 0f))));
            fs.FillEllipse(
                lx + 46f, ly - 20f, 64f, 40f,
                Radial(fs, lx + 78f, ly, 32f, 20f,
                    new CanvasGradientStop(0f, WithAlpha(Hot, 0.32f)),
                    new CanvasGradientStop(0.8f, WithAlpha(Hot, 0.12f)),
                    new CanvasGradientStop(1f, WithAlpha(Hot, 0f))));
        }

        /// <summary>The source itself: a gaussian bloom around a hot white center.</summary>
        private static void DrawCore(CanvasDrawingSession fs, float lx, float ly)
        {
            const float spark = 18f;
            using var dot = new CanvasCommandList(fs);
            using (var sds = dot.CreateDrawingSession())
                sds.FillEllipse(0f, 0f, spark, spark, WithAlpha(Hot, 1f));
            using var bloom = new GaussianBlurEffect
            {
                Source = dot,
                BlurAmount = 9f,
                Optimization = EffectOptimization.Speed
            };
            fs.DrawImage(bloom, lx - (spark * 0.5f), ly - (spark * 0.5f));

            // Blue halo the hot center sits in, like light scattering in the barrel.
            fs.FillEllipse(
                lx - 85f, ly - 75f, 170f, 150f,
                Radial(fs, lx, ly, 85f, 75f,
                    new CanvasGradientStop(0f, WithAlpha(Hot, 0.45f)),
                    new CanvasGradientStop(0.4f, WithAlpha(StreakBand, 0.18f)),
                    new CanvasGradientStop(1f, WithAlpha(StreakBand, 0f))));

            fs.FillEllipse(
                lx - 45f, ly - 40f, 90f, 80f,
                Radial(fs, lx, ly, 45f, 40f,
                    new CanvasGradientStop(0f, WithAlpha(Hot, 1f)),
                    new CanvasGradientStop(0.3f, WithAlpha(Hot, 0.85f)),
                    new CanvasGradientStop(0.6f, WithAlpha(Color.FromArgb(255, 150, 200, 255), 0.35f)),
                    new CanvasGradientStop(1f, WithAlpha(StreakBand, 0f))));
        }

        /// <summary>A soft round bokeh bead: bright core fading through a rim.</summary>
        private static void Disc(CanvasDrawingSession fs, float cx, float cy, float radius, Color color, float alpha)
            => fs.FillEllipse(
                cx - radius, cy - radius, radius * 2f, radius * 2f,
                Radial(fs, cx, cy, radius, radius,
                    new CanvasGradientStop(0f, WithAlpha(color, alpha)),
                    new CanvasGradientStop(0.7f, WithAlpha(color, alpha * 0.35f)),
                    new CanvasGradientStop(1f, WithAlpha(color, 0f))));

        private static CanvasRadialGradientBrush Radial(
            ICanvasResourceCreator creator,
            float cx, float cy, float rx, float ry,
            params CanvasGradientStop[] stops)
            => new CanvasRadialGradientBrush(creator, stops)
            {
                Center = new Vector2(cx, cy),
                RadiusX = rx,
                RadiusY = ry
            };

        private static Color WithAlpha(Color color, float alpha)
            => Color.FromArgb((byte)Math.Clamp(Math.Round(255f * alpha), 0f, 255f), color.R, color.G, color.B);
    }
}