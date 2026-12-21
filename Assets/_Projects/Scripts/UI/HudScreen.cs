using HeadBall.Networking.Client;
using HeadBall.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeadBall.UI
{
    /// <summary>Scores, clock and connection quality. Text is only rebuilt when the shown value changes.</summary>
    [DisallowMultipleComponent]
    public sealed class HudScreen : MonoBehaviour
    {
        private const int LowTimeSeconds = 10;
        private const long GoodPing = 90;
        private const long FairPing = 160;

        [SerializeField] private UiPanel _panel;
        [SerializeField] private TMP_Text _blueScore;
        [SerializeField] private TMP_Text _redScore;
        [SerializeField] private TMP_Text _blueName;
        [SerializeField] private TMP_Text _redName;
        [SerializeField] private TMP_Text _clock;
        [SerializeField] private TMP_Text _ping;
        [SerializeField] private Image _pingDot;
        [SerializeField] private TMP_Text _waiting;
        [SerializeField] private Button _leave;
        [SerializeField] private Color _clockColor = Color.white;
        [SerializeField] private Color _lowTimeColor = new Color(1f, 0.42f, 0.32f);

        private int _shownBlue = -1, _shownRed = -1, _shownSeconds = -1;
        private long _shownPing = -1;
        private float _bluePop, _redPop, _clockPop, _nextPingUpdate;
        private TeamSide _shownSide = TeamSide.None;

        public Button LeaveButton => _leave;

        public void SetVisible(bool visible) => _panel.SetVisible(visible);

        public void Refresh(ClientMatchRunner runner)
        {
            MatchState match = runner.Current.Match;
            UpdateScore(_blueScore, match.BlueScore, ref _shownBlue, ref _bluePop);
            UpdateScore(_redScore, match.RedScore, ref _shownRed, ref _redPop);
            UpdateClock(match, runner.Settings.Match.DurationSeconds);
            UpdatePing(runner.RoundTripTime);
            UpdateNames(runner.LocalSide);

            bool waiting = match.Phase == MatchPhase.Warmup;
            if (_waiting.enabled != waiting) _waiting.enabled = waiting;
            if (waiting) _waiting.alpha = 0.7f + Mathf.Sin(Time.unscaledTime * 3.5f) * 0.3f;
        }

        private static void UpdateScore(TMP_Text label, int score, ref int shown, ref float pop)
        {
            if (score != shown)
            {
                if (shown >= 0 && score > shown) pop = 1f;
                shown = score;
                label.SetText("{0}", score);
            }

            AnimatePop(label, ref pop, 0.7f);
        }

        private void UpdateClock(in MatchState match, int duration)
        {
            int seconds = match.Phase == MatchPhase.Warmup ? duration : Mathf.CeilToInt(match.ClockTicks / (float)GameplaySettings.TickRate);
            if (seconds != _shownSeconds)
            {
                _shownSeconds = seconds;
                _clock.SetText("{0}:{1:00}", (float)(seconds / 60), (float)(seconds % 60));
                bool low = seconds <= LowTimeSeconds && match.Phase != MatchPhase.Warmup;
                _clock.color = low ? _lowTimeColor : _clockColor;
                if (low && match.Phase == MatchPhase.Playing) _clockPop = 1f;
            }

            AnimatePop(_clock, ref _clockPop, 0.25f);
        }

        private void UpdatePing(long ping)
        {
            if (Time.unscaledTime < _nextPingUpdate) return;
            _nextPingUpdate = Time.unscaledTime + 0.5f;
            if (ping == _shownPing) return;
            _shownPing = ping;
            _ping.SetText("{0} ms", ping);
            _pingDot.color = ping <= GoodPing ? new Color(0.35f, 0.9f, 0.4f) : ping <= FairPing ? new Color(1f, 0.8f, 0.25f) : _lowTimeColor;
        }

        private void UpdateNames(TeamSide localSide)
        {
            if (localSide == _shownSide) return;
            _shownSide = localSide;
            _blueName.text = localSide == TeamSide.Blue ? "YOU" : "RIVAL";
            _redName.text = localSide == TeamSide.Red ? "YOU" : "RIVAL";
        }

        private static void AnimatePop(TMP_Text label, ref float pop, float amount)
        {
            if (pop <= 0f) return;
            pop = Mathf.Max(0f, pop - Time.unscaledDeltaTime * 3f);
            float scale = 1f + pop * pop * amount;
            label.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
