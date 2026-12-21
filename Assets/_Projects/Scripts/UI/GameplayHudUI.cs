using NetworkHeadBall.Gameplay;
using NetworkHeadBall.Networking;
using NetworkHeadBall.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace NetworkHeadBall.UI
{
    public class GameplayHudUI : MonoBehaviour
    {
        [SerializeField] private GameObject _rootPanel;
        [SerializeField] private Text _blueScoreText;
        [SerializeField] private Text _redScoreText;
        [SerializeField] private Text _timerText;
        [SerializeField] private Text _countdownText;
        [SerializeField] private GameObject _goalBannerRoot;
        [SerializeField] private Text _goalBannerText;
        [SerializeField] private Text _statusBannerText;
        [SerializeField] private Text _pingText;
        [SerializeField] private Text _teamBadgeText;
        [SerializeField] private Button _menuButton;

        private float _countdownPopTimer;
        private float _goalPopTimer;
        private float _blueScorePop;
        private float _redScorePop;
        private int _lastBlueScore = -1;
        private int _lastRedScore = -1;
        private float _pingRefreshTimer;
        private int _lastDisplayedSeconds = -1;

        public void SetReferences(
            GameObject rootPanel,
            Text blueScore,
            Text redScore,
            Text timer,
            Text countdown,
            GameObject goalBannerRoot,
            Text goalBannerText,
            Text statusBannerText,
            Text pingText,
            Text teamBadgeText,
            Button menuButton)
        {
            _rootPanel = rootPanel;
            _blueScoreText = blueScore;
            _redScoreText = redScore;
            _timerText = timer;
            _countdownText = countdown;
            _goalBannerRoot = goalBannerRoot;
            _goalBannerText = goalBannerText;
            _statusBannerText = statusBannerText;
            _pingText = pingText;
            _teamBadgeText = teamBadgeText;
            _menuButton = menuButton;
        }

        private void Awake()
        {
            if (_menuButton != null)
                _menuButton.onClick.AddListener(HandleMenuClicked);
        }

        private void OnDestroy()
        {
            if (_menuButton != null)
                _menuButton.onClick.RemoveListener(HandleMenuClicked);
        }

        public void Show()
        {
            if (_rootPanel != null)
                _rootPanel.SetActive(true);
            HideGoalBanner();
            HideCountdown();
        }

        public void Hide()
        {
            if (_rootPanel != null)
                _rootPanel.SetActive(false);
        }

        public void SetScores(int blue, int red)
        {
            if (_blueScoreText != null)
            {
                _blueScoreText.text = blue.ToString();
                if (_lastBlueScore >= 0 && blue > _lastBlueScore)
                    _blueScorePop = 1f;
            }
            if (_redScoreText != null)
            {
                _redScoreText.text = red.ToString();
                if (_lastRedScore >= 0 && red > _lastRedScore)
                    _redScorePop = 1f;
            }
            _lastBlueScore = blue;
            _lastRedScore = red;
        }

        public void SetTimer(float secondsRemaining)
        {
            int ceilSec = Mathf.Max(0, Mathf.CeilToInt(secondsRemaining));
            if (ceilSec == _lastDisplayedSeconds)
                return;
            _lastDisplayedSeconds = ceilSec;

            if (_timerText != null)
            {
                int mins = ceilSec / 60;
                int secs = ceilSec % 60;
                _timerText.text = $"{mins:00}:{secs:00}";
                _timerText.color = ceilSec <= 10 && ceilSec > 0
                    ? new Color(1f, 0.35f, 0.32f, 1f)
                    : Color.white;
            }
        }

        public void ShowCountdown(int number)
        {
            if (_countdownText == null)
                return;

            if (number > 0)
            {
                _countdownText.gameObject.SetActive(true);
                _countdownText.text = number.ToString();
                _countdownText.color = new Color(1f, 0.88f, 0.25f, 1f);
                _countdownPopTimer = 0.85f;
            }
            else
            {
                _countdownText.gameObject.SetActive(true);
                _countdownText.text = "GO!";
                _countdownText.color = new Color(0.35f, 1f, 0.45f, 1f);
                _countdownPopTimer = 0.65f;
            }
        }

        public void HideCountdown()
        {
            if (_countdownText != null)
                _countdownText.gameObject.SetActive(false);
            _countdownPopTimer = 0f;
        }

        public void ShowGoalBanner(TeamSide scoringTeam)
        {
            if (_goalBannerRoot == null || _goalBannerText == null)
                return;

            _goalBannerRoot.SetActive(true);
            _goalBannerText.text = scoringTeam == TeamSide.Blue ? "GOAL!  BLUE SCORES!" : "GOAL!  RED SCORES!";
            _goalBannerText.color = scoringTeam == TeamSide.Blue
                ? new Color(0.35f, 0.78f, 1f, 1f)
                : new Color(1f, 0.40f, 0.36f, 1f);
            _goalPopTimer = 1.9f;
        }

        public void HideGoalBanner()
        {
            if (_goalBannerRoot != null)
                _goalBannerRoot.SetActive(false);
            _goalPopTimer = 0f;
        }

        public void SetStatusBanner(string status)
        {
            if (_statusBannerText == null)
                return;

            bool hasText = !string.IsNullOrEmpty(status);
            _statusBannerText.gameObject.SetActive(hasText);
            _statusBannerText.text = status;
        }

        private void Update()
        {
            if (_rootPanel == null || !_rootPanel.activeInHierarchy)
                return;

            float dt = Time.unscaledDeltaTime;

            // Animate score pop scales
            if (_blueScorePop > 0f && _blueScoreText != null)
            {
                _blueScorePop = Mathf.Max(0f, _blueScorePop - dt * 3.5f);
                float s = 1f + Mathf.Sin(_blueScorePop * Mathf.PI) * 0.45f;
                _blueScoreText.transform.localScale = Vector3.one * s;
            }
            if (_redScorePop > 0f && _redScoreText != null)
            {
                _redScorePop = Mathf.Max(0f, _redScorePop - dt * 3.5f);
                float s = 1f + Mathf.Sin(_redScorePop * Mathf.PI) * 0.45f;
                _redScoreText.transform.localScale = Vector3.one * s;
            }

            // Animate countdown pop
            if (_countdownPopTimer > 0f && _countdownText != null)
            {
                _countdownPopTimer -= dt;
                float s = 1f + Mathf.Clamp01(_countdownPopTimer) * 0.45f;
                _countdownText.transform.localScale = Vector3.one * s;
                if (_countdownPopTimer <= 0f)
                    _countdownText.gameObject.SetActive(false);
            }

            // Animate goal banner pop
            if (_goalPopTimer > 0f && _goalBannerRoot != null)
            {
                _goalPopTimer -= dt;
                float ease = Mathf.Clamp01((1.9f - _goalPopTimer) * 5f);
                float s = Mathf.Lerp(0.4f, 1f, ease);
                _goalBannerRoot.transform.localScale = Vector3.one * s;
                if (_goalPopTimer <= 0f)
                    _goalBannerRoot.SetActive(false);
            }

            // Refresh ping & team badge every 0.5s without allocations during active ticks
            _pingRefreshTimer -= dt;
            if (_pingRefreshTimer <= 0f)
            {
                _pingRefreshTimer = 0.5f;
                var session = NetworkSessionController.Instance;
                if (_pingText != null && session != null)
                    _pingText.text = $"PING: {session.CurrentPingMs} ms";

                if (_teamBadgeText != null && MatchNetworkManager.Instance != null)
                {
                    TeamSide localTeam = MatchNetworkManager.Instance.GetLocalPlayerTeam();
                    if (localTeam == TeamSide.Blue)
                    {
                        _teamBadgeText.text = "YOU: BLUE";
                        _teamBadgeText.color = new Color(0.45f, 0.82f, 1f, 1f);
                    }
                    else if (localTeam == TeamSide.Red)
                    {
                        _teamBadgeText.text = "YOU: RED";
                        _teamBadgeText.color = new Color(1f, 0.48f, 0.45f, 1f);
                    }
                    else
                    {
                        _teamBadgeText.text = "SPECTATING";
                        _teamBadgeText.color = Color.white;
                    }
                }
            }
        }

        private void HandleMenuClicked()
        {
            AudioManager.Instance?.Play(SfxType.ButtonClick);
            NetworkSessionController.Instance?.Disconnect();
        }
    }
}
