using UnityEngine;

namespace HeadBall.UI
{
    /// <summary>Keeps its content clear of notches and rounded corners.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private Rect _applied;
        private Vector2Int _screen;

        private void OnEnable() => Apply();

        private void Update()
        {
            if (_applied != Screen.safeArea || _screen.x != Screen.width || _screen.y != Screen.height) Apply();
        }

        private void Apply()
        {
            _applied = Screen.safeArea;
            _screen = new Vector2Int(Mathf.Max(Screen.width, 1), Mathf.Max(Screen.height, 1));
            var rectTransform = (RectTransform)transform;
            rectTransform.anchorMin = new Vector2(_applied.xMin / _screen.x, _applied.yMin / _screen.y);
            rectTransform.anchorMax = new Vector2(_applied.xMax / _screen.x, _applied.yMax / _screen.y);
            rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;
        }
    }
}
