using System.Collections.Generic;
using System.ComponentModel;
using Windows.UI;

namespace modtermTE
{
    public class ThemeConfiguration : INotifyPropertyChanged
    {
        public required string Name { get; set; }
        public Color OutputColor { get => _outputColor; set { _outputColor = value; OnPropertyChanged(nameof(OutputColor)); } }
        private Color _outputColor;
        public Color OutputBlurColor { get => _outputBlurColor; set { _outputBlurColor = value; OnPropertyChanged(nameof(OutputBlurColor)); } }
        private Color _outputBlurColor;
        public Color LabelColor { get => _labelColor; set { _labelColor = value; OnPropertyChanged(nameof(LabelColor)); } }
        private Color _labelColor;
        public Color LabelBlurColor { get => _labelBlurColor; set { _labelBlurColor = value; OnPropertyChanged(nameof(LabelBlurColor)); } }
        private Color _labelBlurColor;
        public float BlurAmount { get => _blurAmount; set { _blurAmount = value; OnPropertyChanged(nameof(BlurAmount)); } }
        private float _blurAmount;
        public int WindowOpacityPct { get => _windowOpacityPct; set { _windowOpacityPct = value; OnPropertyChanged(nameof(WindowOpacityPct)); } }
        private int _windowOpacityPct;
        public Color WindowColor { get => _windowColor; set { _windowColor = value; OnPropertyChanged(nameof(WindowColor)); } }
        private Color _windowColor;
        public BackdropKind BackdropKind { get => _backdropKind; set { _backdropKind = value; OnPropertyChanged(nameof(BackdropKind)); } }
        private BackdropKind _backdropKind;
        public Dictionary<string, Color>? Palette { get; set; }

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

        /// <summary>Keeps the screen animation running, typing included, instead of waiting for idle.</summary>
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

        public static bool IsAnimationProperty(string? propertyName) =>
            propertyName is nameof(IsAnimationEnabled)
                or nameof(AnimationWaitSeconds)
                or nameof(IsAnimationAlwaysOn)
                or nameof(AnimationEffect)
                or nameof(WaterMaxDisplacement)
                or nameof(WaterColorSpeed)
                or nameof(WordRainAmount)
                or nameof(WordRainSpeed);

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>Persisted in theme JSON as an integer. Do not reorder.</summary>
    public enum AnimationEffect
    {
        Water = 0,
        WordRain = 1,
    }
}
