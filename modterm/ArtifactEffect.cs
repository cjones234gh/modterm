using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;

using System;
using System.Numerics;
using Windows.UI;

namespace modterm
{
    /// <summary>
    /// "Artifact ][" screen effect: Apple II NTSC color fringing on a black CRT.
    /// Light-gray text sits over slowly drifting green and magenta copies, with scanlines
    /// cutting across the letters.
    /// </summary>
    internal static class ArtifactEffect
    {
        public static readonly Color Foreground = Color.FromArgb(255, 0xDD, 0xDD, 0xDD);
        public static readonly Color Background = Color.FromArgb(255, 0, 0, 0);
        public static readonly Color SelectionBackground = Color.FromArgb(255, 48, 48, 48);

        private static readonly Color GreenFringe = Color.FromArgb(255, 40, 255, 70);
        private static readonly Color MagentaFringe = Color.FromArgb(255, 255, 40, 210);
        private const float GreenFringeOffset = 1.7f;
        private const float MagentaFringeOffset = 1.224f;
        private const float DriftAmplitude = 1.5f;
        private const float ScanlineSpacing = 3f;
        private const float ScanlineThickness = 1f;

        public static Color Blend(Color from, Color to, float amount)
        {
            amount = Math.Clamp(amount, 0f, 1f);
            static byte Mix(byte a, byte b, float t) => (byte)Math.Round(a + ((b - a) * t));
            return Color.FromArgb(
                Mix(from.A, to.A, amount),
                Mix(from.R, to.R, amount),
                Mix(from.G, to.G, amount),
                Mix(from.B, to.B, amount));
        }

        public static void FillBackground(CanvasDrawingSession ds, float width, float height, float intensity)
        {
            byte alpha = (byte)Math.Round(255f * Math.Clamp(intensity, 0f, 1f));
            if (alpha == 0 || width <= 0f || height <= 0f)
                return;

            ds.FillRectangle(0f, 0f, width, height, Color.FromArgb(alpha, 0, 0, 0));
        }

        /// <summary>
        /// Draws the green copy slightly left and the magenta copy slightly right.
        /// Glitch speed is how fast those copies wander, in DIPs per second.
        /// </summary>
        public static void DrawFringes(
            CanvasDrawingSession ds,
            ICanvasImage glyphs,
            ScreenEffectFrame frame,
            float glitchSpeed)
        {
            if (!frame.IsActive)
                return;

            GetFringeOffsets(frame, glitchSpeed, out Vector2 greenOffset, out Vector2 magentaOffset);
            DrawTintedOffset(ds, glyphs, GreenFringe, greenOffset, frame.Intensity);
            DrawTintedOffset(ds, glyphs, MagentaFringe, magentaOffset, frame.Intensity);
        }

        public static void DrawScanlines(CanvasDrawingSession ds, float width, float height, float intensity)
        {
            byte alpha = (byte)Math.Round(120f * Math.Clamp(intensity, 0f, 1f));
            if (alpha == 0 || width <= 0f || height <= 0f)
                return;

            Color line = Color.FromArgb(alpha, 0, 0, 0);
            for (float y = 0f; y < height; y += ScanlineSpacing)
                ds.FillRectangle(0f, y, width, ScanlineThickness, line);
        }

        private static void GetFringeOffsets(
            ScreenEffectFrame frame,
            float glitchSpeed,
            out Vector2 greenOffset,
            out Vector2 magentaOffset)
        {
            float speed = Math.Max(0f, glitchSpeed);
            float travel = frame.Seconds * speed;
            // Convert DIP travel into a slow angular drift so the copies wander instead of racing.
            float phase = travel * 0.12f;
            float greenDrift = MathF.Sin(phase) * DriftAmplitude;
            float magentaDrift = MathF.Sin(phase + 1.9f) * DriftAmplitude;
            float greenBob = MathF.Sin(phase * 0.73f) * 0.45f;
            float magentaBob = MathF.Cos(phase * 0.61f) * 0.45f;

            greenOffset = new Vector2(-GreenFringeOffset + greenDrift, greenBob);
            magentaOffset = new Vector2(MagentaFringeOffset + magentaDrift, magentaBob);
        }

        private static void DrawTintedOffset(
            CanvasDrawingSession ds,
            ICanvasImage glyphs,
            Color color,
            Vector2 offset,
            float intensity)
        {
            float r = color.R / 255f;
            float g = color.G / 255f;
            float b = color.B / 255f;
            using var tinted = new ColorMatrixEffect
            {
                Source = glyphs,
                AlphaMode = CanvasAlphaMode.Premultiplied,
                ClampOutput = true,
                ColorMatrix = new Matrix5x4
                {
                    M41 = r,
                    M42 = g,
                    M43 = b,
                    M44 = 1f
                }
            };
            using var move = new Transform2DEffect
            {
                Source = tinted,
                TransformMatrix = Matrix3x2.CreateTranslation(offset.X, offset.Y)
            };
            using var fade = new OpacityEffect
            {
                Source = move,
                Opacity = Math.Clamp(intensity, 0f, 1f) * 0.9f
            };
            ds.DrawImage(fade);
        }
    }
}
