namespace HeadBall.Presentation
{
    /// <summary>Damped spring around zero. Drives squash and stretch.</summary>
    [System.Serializable]
    public struct Spring
    {
        public float Stiffness;
        public float Damping;

        private float _velocity;
        public float Value { get; private set; }

        public Spring(float stiffness, float damping)
        {
            Stiffness = stiffness;
            Damping = damping;
            _velocity = 0f;
            Value = 0f;
        }

        public void Kick(float velocity) => _velocity += velocity;

        public void Advance(float deltaTime)
        {
            // Two half steps keep it stable down to 20 fps.
            float step = UnityEngine.Mathf.Min(deltaTime, 0.05f) * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                _velocity += (-Stiffness * Value - Damping * _velocity) * step;
                Value += _velocity * step;
            }
        }
    }
}
