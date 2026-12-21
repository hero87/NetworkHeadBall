using System.IO;
using UnityEngine;

namespace HeadBall.App
{
    /// <summary>Saves a screenshot at a fixed interval so that unattended test runs can be reviewed.</summary>
    public sealed class ScreenshotRecorder : MonoBehaviour
    {
        private string _folder;
        private float _interval;
        private float _next;
        private int _index;

        public void Initialize(string folder, float interval)
        {
            _folder = folder;
            _interval = Mathf.Max(interval, 0.05f);
            Directory.CreateDirectory(folder);
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + _interval;
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, $"shot_{_index++:0000}.png"));
        }
    }
}
