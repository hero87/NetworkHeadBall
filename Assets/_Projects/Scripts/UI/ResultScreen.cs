using System;
using HeadBall.Networking.Client;
using HeadBall.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeadBall.UI
{
    /// <summary>Final score, outcome from the local player's point of view, and the rematch vote.</summary>
    [DisallowMultipleComponent]
    public sealed class ResultScreen : MonoBehaviour
    {
        [SerializeField] private UiPanel _panel;
        [SerializeField] private TMP_Text _outcome;
        [SerializeField] private TMP_Text _winner;
        [SerializeField] private TMP_Text _blueScore;
        [SerializeField] private TMP_Text _redScore;
        [SerializeField] private TMP_Text _rematchStatus;
        [SerializeField] private Button _rematch;
        [SerializeField] private Button _menu;
        [SerializeField] private Color _victoryColor = new Color(1f, 0.82f, 0.25f);
        [SerializeField] private Color _defeatColor = new Color(0.65f, 0.75f, 0.88f);

        private bool _voted;

        public event Action RematchRequested;
        public event Action MenuRequested;

        private void OnEnable()
        {
            _rematch.onClick.AddListener(OnRematchClicked);
            _menu.onClick.AddListener(OnMenuClicked);
        }

        private void OnDisable()
        {
            _rematch.onClick.RemoveListener(OnRematchClicked);
            _menu.onClick.RemoveListener(OnMenuClicked);
        }

        public void Show(in MatchState match, TeamSide localSide)
        {
            TeamSide winner = match.Winner;
            bool won = winner != TeamSide.None && winner == localSide;
            _outcome.text = winner == TeamSide.None ? "DRAW" : won ? "VICTORY!" : "DEFEAT";
            _outcome.color = won ? _victoryColor : winner == TeamSide.None ? Color.white : _defeatColor;
            _winner.text = winner == TeamSide.None ? "Nobody wins this one" : winner == TeamSide.Blue ? "Blue wins the match" : "Red wins the match";
            _blueScore.SetText("{0}", match.BlueScore);
            _redScore.SetText("{0}", match.RedScore);
            _voted = false;
            _panel.SetVisible(true);
        }

        public void Hide() => _panel.SetVisible(false);

        public void Refresh(ClientMatchRunner runner)
        {
            if (!_panel.IsVisible) return;
            WorldState state = runner.AuthoritativeState;
            bool mine = state.GetPlayer(runner.LocalSide).Has(PlayerFlags.WantsRematch);
            bool theirs = state.GetPlayer(runner.LocalSide.Opponent()).Has(PlayerFlags.WantsRematch);
            _rematch.interactable = !_voted && !mine;
            string status = mine || _voted ? "Waiting for your rival..." : theirs ? "Your rival wants a rematch!" : string.Empty;
            if (_rematchStatus.text != status) _rematchStatus.text = status;
        }

        private void OnRematchClicked()
        {
            _voted = true;
            RematchRequested?.Invoke();
        }

        private void OnMenuClicked() => MenuRequested?.Invoke();
    }
}
