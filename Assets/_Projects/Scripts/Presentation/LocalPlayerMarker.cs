using HeadBall.Networking.Client;
using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.Presentation
{
    /// <summary>Small arrow above the character the player controls. More prominent while waiting for the kickoff.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10)] // After WorldPresenter has moved the characters.
    public sealed class LocalPlayerMarker : MonoBehaviour
    {
        [SerializeField] private ClientMatchRunner _runner;
        [SerializeField] private WorldPresenter _presenter;
        [SerializeField] private SpriteRenderer _arrow;
        [SerializeField] private SpriteRenderer _outline;
        [SerializeField] private Color _blue = new Color(0.35f, 0.72f, 1f);
        [SerializeField] private Color _red = new Color(1f, 0.42f, 0.36f);
        [SerializeField] private float _height = 1.62f;
        [SerializeField, Range(0f, 1f)] private float _alphaWhilePlaying = 0.6f;

        private float _alpha;

        private void LateUpdate()
        {
            TeamSide side = _runner.LocalSide;
            MatchPhase phase = _runner.Current.Match.Phase;
            bool visible = _runner.IsRunning && side != TeamSide.None && phase != MatchPhase.GoalScored && phase != MatchPhase.Finished;
            bool waiting = phase == MatchPhase.Countdown || phase == MatchPhase.Warmup;
            _alpha = Mathf.MoveTowards(_alpha, !visible ? 0f : waiting ? 1f : _alphaWhilePlaying, Time.deltaTime * 4f);

            _arrow.enabled = _outline.enabled = _alpha > 0.01f;
            if (!_arrow.enabled || side == TeamSide.None) return;

            float bob = Mathf.Sin(Time.time * 6f) * (waiting ? 0.09f : 0.03f);
            transform.position = _presenter.GetView(side).HeadPosition + new Vector2(0f, _height + bob);
            Color color = side == TeamSide.Red ? _red : _blue;
            color.a = _alpha;
            _arrow.color = color;
            _outline.color = new Color(1f, 1f, 1f, _alpha);
        }
    }
}
