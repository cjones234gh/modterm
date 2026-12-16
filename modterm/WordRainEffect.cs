using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using modterm.Ghostty;

using System;
using System.Collections.Generic;
using System.Numerics;
using Windows.Foundation;
using Windows.UI;

namespace modterm
{
    /// <summary>
    /// "Word Rain" screen effect: a soft copy of a visible word fades in beneath it, hangs for a
    /// beat, then falls off the bottom of the window. Drops start at an irregular cadence, with
    /// the occasional lull or quick pair, like the first drops of a sprinkle.
    /// </summary>
    /// <remarks>
    /// Each drop records only its word's glyphs, with their real font and color, into a command
    /// list when it starts, so it keeps falling unchanged while the terminal updates underneath.
    /// Per frame a drop is a small blur, translate, and opacity over that recording.
    /// </remarks>
    internal static class WordRainEffect
    {
        private const float AppearSeconds = 0.45f;
        private const float HangSeconds = 0.3f;
        private const float GhostOpacity = 0.75f;
        /// <summary>Blur at rest: soft, but light enough that the word stays readable.</summary>
        private const float RestBlur = 1.2f;
        private const float MaxStreakBlur = 3.5f;
        private const float ExitFadeDistance = 60f;
        /// <summary>The spawn cadence below is tuned for this many drops; other amounts scale it.</summary>
        private const float CadenceDropCount = 3f;
        /// <summary>Share of drops that start in the top third of the view.</summary>
        private const double TopThirdShare = 2.0 / 3.0;

        private static readonly List<Drop> Drops = new();
        private static readonly Random Random = new();
        private static float _nextSpawnSeconds;
        private static float _lastSeconds = -1f;

        public static void Reset()
        {
            foreach (var drop in Drops)
                drop.Dispose();

            Drops.Clear();
            _nextSpawnSeconds = 0f;
            _lastSeconds = -1f;
        }

        /// <summary>
        /// Advances and draws the drops in canvas space; call before the sharp text so the
        /// ghosts sit underneath it. <paramref name="viewTop"/> and <paramref name="viewBottom"/>
        /// bound the visible canvas.
        /// </summary>
        public static void Draw(
            CanvasDrawingSession ds,
            ICanvasResourceCreator resourceCreator,
            TerminalRainScene scene,
            ScreenEffectFrame frame,
            UserAppConfiguration config,
            float viewTop,
            float viewBottom)
        {
            float now = frame.Seconds;
            if (now < _lastSeconds)
                Reset();

            _lastSeconds = now;
            int maxDrops = Math.Clamp(config.WordRainAmount, 1, 50);
            float speed = Math.Max(10f, config.WordRainSpeed);

            // Hold off while fading in, and stop starting drops as the effect fades away.
            if (frame.Intensity > 0.3f && now >= _nextSpawnSeconds)
            {
                if (Drops.Count < maxDrops)
                    TrySpawn(resourceCreator, scene, now, viewTop, viewBottom);

                _nextSpawnSeconds = now + NextSpawnInterval(maxDrops);
            }

            for (int i = Drops.Count - 1; i >= 0; i--)
            {
                var drop = Drops[i];
                float age = now - drop.SpawnSeconds;
                float fallTime = Math.Max(0f, age - AppearSeconds - HangSeconds);
                // Constant acceleration from the starting speed, like a drop gathering pace.
                float distance = (speed * fallTime) + (speed * fallTime * fallTime);
                float velocity = fallTime > 0f ? speed + (2f * speed * fallTime) : 0f;
                float top = (float)drop.Bounds.Y + distance;
                if (top > viewBottom)
                {
                    drop.Dispose();
                    Drops.RemoveAt(i);
                    continue;
                }

                float appear = Math.Clamp(age / AppearSeconds, 0f, 1f);
                float exit = Math.Clamp((viewBottom - top) / ExitFadeDistance, 0f, 1f);
                drop.Streak.BlurAmount = Math.Clamp(velocity / 250f, 0.01f, MaxStreakBlur);
                drop.Move.TransformMatrix = Matrix3x2.CreateTranslation(0f, distance);
                drop.Fade.Opacity = GhostOpacity * appear * exit * frame.Intensity;
                ds.DrawImage(drop.Fade);
            }
        }

        /// <summary>
        /// Mostly steady drops, with an occasional quick pair or longer lull. Scaled so the
        /// configured amount can actually be reached.
        /// </summary>
        private static float NextSpawnInterval(int maxDrops)
        {
            double roll = Random.NextDouble();
            double seconds = roll switch
            {
                < 0.12 => 1.6 + (Random.NextDouble() * 1.6),
                < 0.30 => 0.12 + (Random.NextDouble() * 0.25),
                _ => 0.45 + (Random.NextDouble() * 0.8),
            };

            return (float)(seconds * (CadenceDropCount / maxDrops));
        }

        /// <summary>
        /// Favors words in the top third of the view, whose drops fall the farthest. Falls back
        /// to the whole view when the chosen band has no usable word.
        /// </summary>
        private static void TrySpawn(
            ICanvasResourceCreator resourceCreator,
            TerminalRainScene scene,
            float now,
            float viewTop,
            float viewBottom)
        {
            float topThirdBottom = viewTop + ((viewBottom - viewTop) / 3f);
            var (bandTop, bandBottom) = Random.NextDouble() < TopThirdShare
                ? (viewTop, topThirdBottom)
                : (topThirdBottom, viewBottom);

            if (!TrySpawnInBand(resourceCreator, scene, now, bandTop, bandBottom, viewTop, viewBottom))
                TrySpawnInBand(resourceCreator, scene, now, viewTop, viewBottom, viewTop, viewBottom);
        }

        /// <summary>Starts a drop from a word whose top lies in the band and that is fully in view.</summary>
        private static bool TrySpawnInBand(
            ICanvasResourceCreator resourceCreator,
            TerminalRainScene scene,
            float now,
            float bandTop,
            float bandBottom,
            float viewTop,
            float viewBottom)
        {
            var candidates = new List<WordCandidate>();
            CollectWords(scene, bandTop, bandBottom, viewTop, viewBottom, candidates);
            if (candidates.Count == 0)
                return false;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                WordCandidate word = candidates[Random.Next(candidates.Count)];
                if (IsAlreadyFalling(word.Bounds))
                    continue;

                Drops.Add(Drop.Create(resourceCreator, scene.Render, word, now));
                return true;
            }

            return false;
        }

        private static void CollectWords(
            TerminalRainScene scene,
            float bandTop,
            float bandBottom,
            float viewTop,
            float viewBottom,
            List<WordCandidate> words)
        {
            GhosttyFrame frame = scene.Frame;
            if (frame.Cells.Length == 0 || scene.Rows <= 0 || scene.Cols <= 0 || scene.CharWidth <= 0 || scene.LineHeight <= 0)
                return;

            var glyphs = new List<RainGlyph>(32);
            for (int row = 0; row < scene.Rows; row++)
            {
                int startCol = -1;
                int endCol = 0;
                int letters = 0;
                glyphs.Clear();

                int col = 0;
                while (col < scene.Cols)
                {
                    int index = row * frame.Cols + col;
                    if ((uint)index >= (uint)frame.Cells.Length)
                        break;

                    GhosttyCell cell = frame.Cells[index];
                    int advance = Math.Max(1, (int)cell.Width);
                    if (cell.Width == 0)
                    {
                        col++;
                        continue;
                    }

                    bool continues = startCol >= 0 && IsWordContinue(cell.Text);
                    bool starts = IsWordChar(cell.Text);
                    if (!continues && !starts)
                    {
                        CommitWord(scene, row, startCol, endCol, letters, glyphs, bandTop, bandBottom, viewTop, viewBottom, words);
                        startCol = -1;
                        letters = 0;
                        glyphs.Clear();
                        col += advance;
                        continue;
                    }

                    if (startCol < 0)
                        startCol = col;

                    float x = scene.OriginX + (col * scene.CharWidth);
                    float y = scene.OriginY + (row * scene.LineHeight);
                    if (scene.Render.TryResolveRainGlyph(in cell, x, y, out RainGlyph glyph))
                    {
                        glyphs.Add(glyph);
                        if (starts)
                            letters++;
                    }

                    endCol = col + advance;
                    col += advance;
                }

                CommitWord(scene, row, startCol, endCol, letters, glyphs, bandTop, bandBottom, viewTop, viewBottom, words);
            }
        }

        private static void CommitWord(
            TerminalRainScene scene,
            int row,
            int startCol,
            int endCol,
            int letters,
            List<RainGlyph> glyphs,
            float bandTop,
            float bandBottom,
            float viewTop,
            float viewBottom,
            List<WordCandidate> words)
        {
            if (startCol < 0 || letters < 2 || glyphs.Count == 0 || endCol <= startCol)
                return;

            float x = scene.OriginX + (startCol * scene.CharWidth);
            float y = scene.OriginY + (row * scene.LineHeight);
            float width = (endCol - startCol) * scene.CharWidth;
            // A little slack keeps italic overhang and descenders inside the clip.
            var wordRect = new Rect(x - 3, y - 2, width + 6, scene.LineHeight + 4);
            if (wordRect.Width < 4 || wordRect.Height < 4)
                return;
            if (wordRect.Y < bandTop || wordRect.Y >= bandBottom || wordRect.Y < viewTop || wordRect.Y + wordRect.Height > viewBottom)
                return;

            words.Add(new WordCandidate(wordRect, glyphs.ToArray()));
        }

        private static bool IsWordChar(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            return char.IsLetterOrDigit(text[0]);
        }

        private static bool IsWordContinue(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            char c = text[0];
            return char.IsLetterOrDigit(c) || c is '\'' or '’';
        }

        private static bool IsAlreadyFalling(Rect wordRect)
        {
            foreach (var drop in Drops)
            {
                if (Math.Abs(drop.Bounds.X - wordRect.X) < 1 && Math.Abs(drop.Bounds.Y - wordRect.Y) < 1)
                    return true;
            }

            return false;
        }

        private sealed class Drop : IDisposable
        {
            private Drop(
                CanvasCommandList source,
                GaussianBlurEffect soften,
                DirectionalBlurEffect streak,
                Transform2DEffect move,
                OpacityEffect fade,
                Rect bounds,
                float spawnSeconds)
            {
                Source = source;
                Soften = soften;
                Streak = streak;
                Move = move;
                Fade = fade;
                Bounds = bounds;
                SpawnSeconds = spawnSeconds;
            }

            public CanvasCommandList Source { get; }
            public GaussianBlurEffect Soften { get; }
            public DirectionalBlurEffect Streak { get; }
            public Transform2DEffect Move { get; }
            public OpacityEffect Fade { get; }
            public Rect Bounds { get; }
            public float SpawnSeconds { get; }

            public static Drop Create(
                ICanvasResourceCreator resourceCreator,
                ModtermRender render,
                WordCandidate word,
                float spawnSeconds)
            {
                var source = new CanvasCommandList(resourceCreator);
                using (var session = source.CreateDrawingSession())
                using (session.CreateLayer(1f, word.Bounds))
                {
                    foreach (RainGlyph glyph in word.Glyphs)
                        render.DrawRainGlyph(session, glyph);
                }

                var soften = new GaussianBlurEffect
                {
                    Source = source,
                    BlurAmount = RestBlur,
                    BorderMode = EffectBorderMode.Soft,
                };
                // Vertical motion blur that grows with speed, so falling words streak a little.
                var streak = new DirectionalBlurEffect
                {
                    Source = soften,
                    Angle = MathF.PI / 2f,
                    BlurAmount = 0.01f,
                };
                var move = new Transform2DEffect { Source = streak };
                var fade = new OpacityEffect { Source = move, Opacity = 0f };
                return new Drop(source, soften, streak, move, fade, word.Bounds, spawnSeconds);
            }

            public void Dispose()
            {
                Fade.Dispose();
                Move.Dispose();
                Streak.Dispose();
                Soften.Dispose();
                Source.Dispose();
            }
        }
    }

    internal sealed class TerminalRainScene
    {
        public ModtermRender Render = null!;
        public GhosttyFrame Frame = null!;
        public int Rows;
        public int Cols;
        public float CharWidth;
        public float LineHeight;
        public float OriginX;
        public float OriginY;
    }

    internal struct RainGlyph
    {
        public string Text;
        public float X;
        public float Y;
        public Color Color;
        public bool Bold;
        public bool Italic;
    }

    internal readonly struct WordCandidate
    {
        public WordCandidate(Rect bounds, RainGlyph[] glyphs)
        {
            Bounds = bounds;
            Glyphs = glyphs;
        }

        public Rect Bounds { get; }
        public RainGlyph[] Glyphs { get; }
    }
}
