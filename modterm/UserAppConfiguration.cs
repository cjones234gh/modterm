using Windows.Foundation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.ComponentModel;

namespace modterm
{
    public class UserAppConfiguration : INotifyPropertyChanged
    {
        public Size WindowSize { get => _windowSize; set { _windowSize = value; OnPropertyChanged(nameof(WindowSize)); } }
        private Size _windowSize;
        public Point LastWindowLocation { get => _lastWindowLocation; set { _lastWindowLocation = value; OnPropertyChanged(nameof(LastWindowLocation)); } }
        private Point _lastWindowLocation;
        public string TerminalFont { get => _terminalFont; set { _terminalFont = value; OnPropertyChanged(nameof(TerminalFont)); } }
        private string _terminalFont = string.Empty;
        public string LabelFont { get => _labelFont; set { _labelFont = value; OnPropertyChanged(nameof(LabelFont)); } }
        private string _labelFont = string.Empty;
        public float TerminalFontSize { get => _terminalFontSize; set { _terminalFontSize = value; OnPropertyChanged(nameof(TerminalFontSize)); } }
        private float _terminalFontSize;
        public float TitleFontSize { get => _titleFontSize; set { _titleFontSize = value; OnPropertyChanged(nameof(TitleFontSize)); } }
        private float _titleFontSize;
        public Shell TerminalShell { get => _terminalShell; set { _terminalShell = value; OnPropertyChanged(nameof(TerminalShell)); } }
        private Shell _terminalShell = null!;
        public string TerminalCursor { get => _terminalCursor; set { _terminalCursor = value; OnPropertyChanged(nameof(TerminalCursor)); } }
        private string _terminalCursor = string.Empty;
        public ThemeConfiguration ThemeConfiguration { get => _themeConfiguration; set { _themeConfiguration = value; OnPropertyChanged(nameof(ThemeConfiguration)); } }
        private ThemeConfiguration _themeConfiguration = null!;
        public List<Shell> ShellConfigurations  { get => _shellConfigurations; set { _shellConfigurations = value; OnPropertyChanged(nameof(ShellConfigurations)); } }
        private List<Shell> _shellConfigurations = null!;

        /// <summary>Whether the screen animation starts after the user has been idle.</summary>
        public bool IsAnimationEnabled
        {
            get => _isAnimationEnabled;
            set
            {
                if (_isAnimationEnabled == value)
                    return;
                _isAnimationEnabled = value;
                OnPropertyChanged(nameof(IsAnimationEnabled));
            }
        }
        private bool _isAnimationEnabled = true;

        /// <summary>Idle time, in seconds, before the screen animation starts.</summary>
        public float AnimationWaitSeconds
        {
            get => _animationWaitSeconds;
            set
            {
                if (_animationWaitSeconds == value)
                    return;
                _animationWaitSeconds = value;
                OnPropertyChanged(nameof(AnimationWaitSeconds));
            }
        }
        private float _animationWaitSeconds = 60f;

        /// <summary>Keeps the screen animation running, including while the window is unfocused.</summary>
        public bool IsAnimationAlwaysOn
        {
            get => _isAnimationAlwaysOn;
            set
            {
                if (_isAnimationAlwaysOn == value)
                    return;
                _isAnimationAlwaysOn = value;
                OnPropertyChanged(nameof(IsAnimationAlwaysOn));
            }
        }
        private bool _isAnimationAlwaysOn;

        public AnimationEffect AnimationEffect
        {
            get => _animationEffect;
            set
            {
                if (_animationEffect == value)
                    return;
                _animationEffect = value;
                OnPropertyChanged(nameof(AnimationEffect));
            }
        }
        private AnimationEffect _animationEffect = AnimationEffect.WordRain;

        /// <summary>Water: peak displacement in DIPs; the page moves at most half this either way.</summary>
        public float WaterMaxDisplacement
        {
            get => _waterMaxDisplacement;
            set
            {
                if (_waterMaxDisplacement == value)
                    return;
                _waterMaxDisplacement = value;
                OnPropertyChanged(nameof(WaterMaxDisplacement));
            }
        }
        private float _waterMaxDisplacement = 72f;

        /// <summary>Water: seconds the text color takes to move from one palette color to the next.</summary>
        public float WaterColorSpeed
        {
            get => _waterColorSpeed;
            set
            {
                if (_waterColorSpeed == value)
                    return;
                _waterColorSpeed = value;
                OnPropertyChanged(nameof(WaterColorSpeed));
            }
        }
        private float _waterColorSpeed = 2f;

        /// <summary>Word Rain: most ghost words falling at once.</summary>
        public int WordRainAmount
        {
            get => _wordRainAmount;
            set
            {
                if (_wordRainAmount == value)
                    return;
                _wordRainAmount = value;
                OnPropertyChanged(nameof(WordRainAmount));
            }
        }
        private int _wordRainAmount = 15;

        /// <summary>Word Rain: starting fall speed in DIPs per second; drops accelerate from there.</summary>
        public float WordRainSpeed
        {
            get => _wordRainSpeed;
            set
            {
                if (_wordRainSpeed == value)
                    return;
                _wordRainSpeed = value;
                OnPropertyChanged(nameof(WordRainSpeed));
            }
        }
        private float _wordRainSpeed = 20f;

        /// <summary>Artifact ][: how quickly the green and magenta fringe copies drift, in DIPs per second.</summary>
        public float ArtifactGlitchSpeed
        {
            get => _artifactGlitchSpeed;
            set
            {
                if (_artifactGlitchSpeed == value)
                    return;
                _artifactGlitchSpeed = value;
                OnPropertyChanged(nameof(ArtifactGlitchSpeed));
            }
        }
        private float _artifactGlitchSpeed;

        /// <summary>Anamorphic Flare: drift multiplier for the flare highlight. 1 is the reference wander rate; the slowest is a third of it.</summary>
        public float FlareDriftSpeed
        {
            get => _flareDriftSpeed;
            set
            {
                if (_flareDriftSpeed == value)
                    return;
                _flareDriftSpeed = value;
                OnPropertyChanged(nameof(FlareDriftSpeed));
            }
        }
        private float _flareDriftSpeed = 1f;

        /// <summary>Anamorphic Flare: overall brightness of the flare, in percent.</summary>
        public float FlareGlow
        {
            get => _flareGlow;
            set
            {
                if (_flareGlow == value)
                    return;
                _flareGlow = value;
                OnPropertyChanged(nameof(FlareGlow));
            }
        }
        private float _flareGlow = 80f;

        /// <summary>
        /// Fills font sizes missing from older configuration files.
        /// Title size previously tracked terminal size at 0.777.
        /// </summary>
        public static void EnsureFontSizes(UserAppConfiguration configuration)
        {
            if (configuration.TerminalFontSize <= 0f)
                configuration.TerminalFontSize = 12f;
            if (configuration.TitleFontSize <= 0f)
                configuration.TitleFontSize = MathF.Round(configuration.TerminalFontSize * 0.777f, 1);
        }

        public static bool IsAnimationProperty(string? propertyName) =>
            propertyName is nameof(IsAnimationEnabled)
                or nameof(AnimationWaitSeconds)
                or nameof(IsAnimationAlwaysOn)
                or nameof(AnimationEffect)
                or nameof(WaterMaxDisplacement)
                or nameof(WaterColorSpeed)
                or nameof(WordRainAmount)
                or nameof(WordRainSpeed)
                or nameof(ArtifactGlitchSpeed)
                or nameof(FlareDriftSpeed)
                or nameof(FlareGlow);

        /// <summary>
        /// Copies animation settings that were previously stored on the embedded theme.
        /// No-op once they live on the user configuration itself.
        /// </summary>
        public static void MigrateLegacyAnimationSettings(string json, UserAppConfiguration configuration)
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(nameof(IsAnimationEnabled), out _))
                return;
            if (!doc.RootElement.TryGetProperty(nameof(ThemeConfiguration), out var theme)
                || theme.ValueKind != JsonValueKind.Object
                || !theme.TryGetProperty(nameof(IsAnimationEnabled), out _))
                return;

            if (TryGetBool(theme, nameof(IsAnimationEnabled), out bool enabled))
                configuration.IsAnimationEnabled = enabled;
            if (TryGetFloat(theme, nameof(AnimationWaitSeconds), out float wait))
                configuration.AnimationWaitSeconds = wait;
            if (TryGetBool(theme, nameof(IsAnimationAlwaysOn), out bool alwaysOn))
                configuration.IsAnimationAlwaysOn = alwaysOn;
            if (theme.TryGetProperty(nameof(AnimationEffect), out var effect)
                && effect.TryGetInt32(out int effectValue)
                && Enum.IsDefined(typeof(AnimationEffect), effectValue))
                configuration.AnimationEffect = (AnimationEffect)effectValue;
            if (TryGetFloat(theme, nameof(WaterMaxDisplacement), out float displacement))
                configuration.WaterMaxDisplacement = displacement;
            if (TryGetFloat(theme, nameof(WaterColorSpeed), out float colorSpeed))
                configuration.WaterColorSpeed = colorSpeed;
            if (theme.TryGetProperty(nameof(WordRainAmount), out var amount) && amount.TryGetInt32(out int words))
                configuration.WordRainAmount = words;
            if (TryGetFloat(theme, nameof(WordRainSpeed), out float speed))
                configuration.WordRainSpeed = speed;
        }

        private static bool TryGetBool(JsonElement obj, string name, out bool value)
        {
            value = false;
            if (!obj.TryGetProperty(name, out var element))
                return false;
            if (element.ValueKind != JsonValueKind.True && element.ValueKind != JsonValueKind.False)
                return false;
            value = element.GetBoolean();
            return true;
        }

        private static bool TryGetFloat(JsonElement obj, string name, out float value)
        {
            value = 0f;
            if (!obj.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Number)
                return false;
            value = (float)element.GetDouble();
            return true;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

}
