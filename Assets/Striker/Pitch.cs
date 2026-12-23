using UnityEngine;

namespace Striker
{
    public enum Phase : byte { Waiting, Countdown, Live, Goal, Final }

    public struct Command
    {
        public const byte Jump = 1, Kick = 2, High = 4, Low = 8;
        public sbyte Axis;
        public byte Buttons;
        public bool Has(byte bit) => (Buttons & bit) != 0;
    }

    public struct Runner
    {
        public Vector2 P, V;
        public byte JumpQueue, Swing, Aim;
        public bool Hit;
    }

    public struct Football
    {
        public Vector2 P, V;
        public float Spin, Angle;
        public uint BounceId, StrikeId;
        public byte LastTeam, LiftTicks;
    }

    public struct World
    {
        public Runner Blue, Red;
        public Football Ball;
        public Runner Player(int side) => side == 0 ? Blue : Red;
    }

    // The round token changes only on a hard reset. Tick and score never come from a client.
    public struct MatchState
    {
        public World Field;
        public uint Tick, Round;
        public Phase Phase;
        public int TimeLeft, Delay;
        public ushort Blue, Red;
        public byte Scorer, Votes;
    }

    public sealed class Contest
    {
        readonly MatchRules rules;
        public MatchState State;
        public Contest(MatchRules rules)
        {
            this.rules = rules;
            Reset(false);
        }

        public void Reset(bool paired)
        {
            State = new MatchState { Tick = State.Tick, Round = State.Round,
                TimeLeft = rules.seconds * MatchRules.Hz };
            Kickoff(paired);
        }

        void Kickoff(bool paired)
        {
            State.Round++;
            State.Field = Pitch.Spawn(rules);
            State.Phase = paired ? Phase.Countdown : Phase.Waiting;
            State.Delay = rules.countdown * MatchRules.Hz;
        }

        public void Vote(int side)
        {
            if (State.Phase != Phase.Final) return;
            State.Votes |= (byte)(1 << side);
            if (State.Votes == 3) Reset(true);
        }

        public void Tick(Command blue, Command red)
        {
            State.Tick++;
            switch (State.Phase)
            {
                case Phase.Countdown:
                    if (--State.Delay == 0) State.Phase = Phase.Live;
                    break;
                case Phase.Live:
                    State.TimeLeft--;
                    int goal = Pitch.Step(ref State.Field, blue, red, rules);
                    if (goal >= 0)
                    {
                        if (goal == 0) State.Blue++;
                        else State.Red++;
                        State.Scorer = (byte)goal;
                        State.Phase = Phase.Goal;
                        State.Delay = Mathf.RoundToInt(rules.celebration * MatchRules.Hz);
                    }
                    else if (State.TimeLeft == 0) State.Phase = Phase.Final;
                    break;
                case Phase.Goal:
                    if (--State.Delay <= 0)
                    {
                        if (State.TimeLeft == 0) State.Phase = Phase.Final;
                        else Kickoff(true);
                    }
                    break;
            }
        }
    }

    // Value-type simulation shared by authority, client prediction and offline tests.
    // Positions are metres from midfield, measured at the soles and ball centre.
    public static class Pitch
    {
        public static World Spawn(MatchRules r) => new World {
            Blue = new Runner { P = Vector2.left * (r.goalLine * .57f) },
            Red = new Runner { P = Vector2.right * (r.goalLine * .57f) },
            Ball = new Football { P = new Vector2(0, 4.2f) }
        };

        static void Move(ref Runner p, Command c, MatchRules r)
        {
            bool grounded = p.P.y <= 0;
            if (p.Swing > 0) p.Swing--;
            if (p.JumpQueue > 0) p.JumpQueue--;
            if (c.Has(Command.Jump)) p.JumpQueue = (byte)(r.jumpBuffer + 1);
            if (grounded && p.JumpQueue != 0)
            {
                p.JumpQueue = 0;
                p.V.y = r.jumpSpeed;
            }
            if (p.Swing == 0 && c.Has(Command.Kick))
            {
                p.Swing = (byte)r.kickCooldown;
                p.Hit = false;
                p.Aim = c.Buttons;
            }
            float rate = c.Axis == 0 ? r.braking : r.acceleration;
            p.V.x = Mathf.MoveTowards(p.V.x, Mathf.Clamp((int)c.Axis,-1,1) * r.speed,
                rate * (grounded ? 1 : r.airControl) * MatchRules.Dt);
            p.V.y -= r.gravity * MatchRules.Dt;
            p.P += p.V * MatchRules.Dt;
            if (p.P.y <= 0) p.P.y = p.V.y = 0;
            Limit(ref p, r.goalLine - .12f);
        }

        static void Limit(ref Runner p, float limit)
        {
            if (Mathf.Abs(p.P.x) <= limit) return;
            p.P.x = Mathf.Sign(p.P.x) * limit;
            p.V.x = 0;
        }

        static void Separate(ref Runner a, ref Runner b, float limit)
        {
            float dy = Mathf.Abs(a.P.y - b.P.y);
            float dx = b.P.x - a.P.x;
            float overlap = Mathf.Lerp(.89f, 0, (dy - 1.38f) / .54f) - Mathf.Abs(dx);
            if (overlap <= 0) return;
            float push = Mathf.Sign(dx) * overlap;
            float start = a.P.x;
            a.P.x -= push * .5f;
            Limit(ref a, limit);
            float other = b.P.x;
            b.P.x += push + (a.P.x - start);
            Limit(ref b, limit);
            a.P.x = start + (b.P.x - other) - push;
            Limit(ref a, limit);
        }

        static bool CanHit(Runner p, Football ball, int dir, MatchRules r)
        {
            if (p.Hit || p.Swing == 0 || p.Swing <= r.kickCooldown - r.contactTicks) return false;
            Vector2 d = ball.P - p.P;
            return d.x * dir >= -.28f && d.x * dir <= r.reach && d.y > -.34f && d.y < 1.34f
                && (d - new Vector2(dir * .46f,.51f)).sqrMagnitude < (r.reach - .36f) * (r.reach - .36f);
        }

        static void Shoot(ref Runner p, ref Football b, int dir, MatchRules r)
        {
            p.Hit = true;
            bool lob = (p.Aim & Command.High) != 0 || p.V.x * dir < -1;
            bool drive = (p.Aim & Command.Low) != 0;
            float angle = drive ? 12 : lob ? 54 : r.loft - (p.P.y > .18f ? 16 : 0) - p.V.x * dir * .8f;
            angle *= Mathf.Deg2Rad;
            b.V = new Vector2(dir * Mathf.Cos(angle), Mathf.Sin(angle)) * (r.shotSpeed + Mathf.Max(0,p.V.x * dir) * .38f);
            b.Spin = -dir * 720;
            b.StrikeId++;
            b.LastTeam = (byte)(dir > 0 ? 0 : 1);
        }

        public static int Step(ref World w, Command blue, Command red, MatchRules r)
        {
            Move(ref w.Blue, blue, r);
            Move(ref w.Red, red, r);
            Separate(ref w.Blue, ref w.Red, r.goalLine - .12f);
            ref Football b = ref w.Ball;
            if (b.LiftTicks > 0) b.LiftTicks--;
            bool left = b.LiftTicks == 0 && CanHit(w.Blue,b,1,r);
            bool right = b.LiftTicks == 0 && CanHit(w.Red,b,-1,r);
            if (left && right)
            {
                w.Blue.Hit = w.Red.Hit = true;
                b.V = new Vector2((w.Blue.V.x+w.Red.V.x)*.6f, 13);
                b.StrikeId++;
                b.LastTeam = 2;
            }
            else if (left) Shoot(ref w.Blue, ref b, 1, r);
            else if (right) Shoot(ref w.Red, ref b, -1, r);

            // Two overlapping contact constraints can otherwise ricochet the ball indefinitely
            // between shins. Deflect a blocked shot up through the gap, briefly ignoring bodies.
            float gap = Mathf.Abs(w.Blue.P.x - w.Red.P.x);
            bool between = (b.P.x-w.Blue.P.x)*(b.P.x-w.Red.P.x) < 0;
            if (between && b.LiftTicks == 0 && gap < 1.16f + 2*r.radius &&
                b.P.y > Mathf.Max(w.Blue.P.y,w.Red.P.y)-.18f &&
                b.P.y < Mathf.Min(w.Blue.P.y,w.Red.P.y)+1.35f &&
                (left || right || gap < .66f + 2*r.radius))
            {
                b.V = new Vector2(Mathf.Clamp(b.V.x*.22f,-3.2f,3.2f),12.1f);
                b.LiftTicks = 14;
            }

            const int steps = 3;
            const float dt = MatchRules.Dt / steps;
            bool impact = false;
            for (int i = 0; i < steps; i++)
            {
                b.V.y -= r.ballGravity * dt;
                b.V *= 1 - .08f * dt;
                b.V = Vector2.ClampMagnitude(b.V, r.maxSpeed);
                b.P += b.V * dt;
                b.Angle += b.Spin * dt;
                b.Spin *= 1 - .55f * dt;
                // Alternate order to keep contested contacts symmetric.
                bool first = b.P.x < (w.Blue.P.x + w.Red.P.x) * .5f;
                for (int j = 0; j < 2 && b.LiftTicks == 0; j++)
                {
                    Runner p = first == (j == 0) ? w.Blue : w.Red;
                    Vector2 head = p.P + new Vector2(0,1.67f);
                    impact |= Circle(ref b,head,p.V,.535f+r.radius,r.headerBounce);
                    Vector2 body = p.P + Vector2.up * Mathf.Clamp(b.P.y - p.P.y,.31f,1.05f);
                    impact |= Circle(ref b,body,p.V,.315f+r.radius,.53f);
                }
                int side = b.P.x > 0 ? 1 : -1;
                impact |= Circle(ref b,new Vector2(side * r.goalLine,r.crossbar),Vector2.zero,r.radius+.085f,.84f);
                if (b.P.y < r.radius)
                {
                    b.P.y = r.radius;
                    impact |= b.V.y < -2.5f;
                    if (b.V.y < 0) b.V.y = b.V.y < -.8f ? -b.V.y * r.bounce : 0;
                    b.V.x = Mathf.MoveTowards(b.V.x,0,dt * 2.8f) * .995f;
                    b.Spin = -b.V.x / r.radius * Mathf.Rad2Deg;
                }
                if (b.P.y > r.ceiling - r.radius)
                {
                    b.P.y = r.ceiling - r.radius;
                    b.V.y = -Mathf.Abs(b.V.y) * r.bounce;
                    impact = true;
                }
                if (b.P.y >= r.crossbar && Mathf.Abs(b.P.x) > r.goalLine - r.radius)
                {
                    b.P.x = side * (r.goalLine - r.radius);
                    b.V.x = -side * Mathf.Abs(b.V.x) * .83f;
                    impact = true;
                }
                if (Mathf.Abs(b.P.x) >= r.goalLine + r.radius) return side > 0 ? 0 : 1;
            }
            if (impact) b.BounceId++;
            return -1;
        }

        static bool Circle(ref Football b, Vector2 center, Vector2 velocity, float distance, float elasticity)
        {
            Vector2 d = b.P - center;
            if (d.sqrMagnitude >= distance * distance) return false;
            Vector2 n = d.sqrMagnitude < .000001f ? Vector2.up : d.normalized;
            b.P = center + n * distance;
            float incoming = Vector2.Dot(velocity - b.V,n);
            if (incoming <= 0) return false;
            b.V += n * (incoming * (1 + elasticity));
            b.Spin = Mathf.Clamp(-b.V.x * 43,-900,900);
            return incoming > 3;
        }
    }
}
