namespace HeadBall.Simulation
{
    /// <summary>The two sides of the pitch. Blue defends the left goal, Red the right one.</summary>
    public enum TeamSide : byte
    {
        None = 0,
        Blue = 1,
        Red = 2
    }

    public static class TeamSideExtensions
    {
        public static TeamSide Opponent(this TeamSide side)
        {
            switch (side)
            {
                case TeamSide.Blue: return TeamSide.Red;
                case TeamSide.Red: return TeamSide.Blue;
                default: return TeamSide.None;
            }
        }

        /// <summary>Horizontal direction of the goal this side attacks.</summary>
        public static float Facing(this TeamSide side) => side == TeamSide.Red ? -1f : 1f;
    }
}
