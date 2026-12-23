using UnityEngine;

namespace Striker
{
    // Reconcile a complete interacting world as one unit. Only the local command history
    // is certain. Remote intent is extrapolated briefly, then allowed to coast to rest.
    public sealed class Prediction
    {
        readonly MatchRules rules;
        readonly Command[] history = new Command[128];
        World predicted, previous;
        Vector2 playerOffset, ballOffset;
        Runner remoteFrom, remoteTo;
        float remoteAt, remoteSpan;
        uint sent, ack;
        public MatchState Confirmed { get; private set; }
        public int Side { get; private set; }
        public bool Ready { get; private set; }
        public World Current => predicted;

        public Prediction(MatchRules rules) => this.rules = rules;

        public bool Receive(Snapshot packet)
        {
            MatchState state = packet.State;
            if (Ready && state.Tick <= Confirmed.Tick) return false;
            bool reset = !Ready || Confirmed.Round != state.Round || Confirmed.Phase != state.Phase;
            float interval = Ready ? (state.Tick - Confirmed.Tick) * MatchRules.Dt : 0;
            Confirmed = state;
            Side = packet.Side;
            ack = packet.Ack;
            Ready = true;
            if (reset || state.Phase != Phase.Live)
            {
                if (reset) sent = ack;
                predicted = previous = state.Field;
                playerOffset = ballOffset = default;
                remoteFrom = remoteTo = predicted.Player(1 - Side);
                return true;
            }

            remoteFrom = InterpolateRemote();
            remoteTo = state.Field.Player(1 - Side);
            // Lead only partway into the latency window. Keep velocity changes interpolated.
            float lead = Mathf.Min(.066f, (sent - ack)*MatchRules.Dt*.5f);
            remoteTo.P += remoteTo.V*lead;
            remoteTo.P.x = Mathf.Clamp(remoteTo.P.x,-rules.goalLine+.12f,rules.goalLine-.12f);
            remoteTo.P.y = Mathf.Max(0,remoteTo.P.y-.5f*rules.gravity*lead*lead);
            remoteAt = Time.unscaledTime;
            remoteSpan = Mathf.Clamp(interval, MatchRules.Dt, .06f);

            World before = predicted;
            predicted = state.Field;
            previous = predicted;
            // Cap speculative time in a blackout. Full snapshots also recover lost deltas.
            uint start = sent > ack + 16 ? sent - 16 : ack;
            for (uint n = start + 1; n <= sent; n++) Advance(history[n & 127], n - start);
            playerOffset += before.Player(Side).P - predicted.Player(Side).P;
            ballOffset += before.Ball.P - predicted.Ball.P;
            if (playerOffset.sqrMagnitude > 2.25f) playerOffset = default;
            if (ballOffset.sqrMagnitude > 6.25f) ballOffset = default;
            return true;
        }

        public PlayInput Submit(Command input)
        {
            history[++sent & 127] = input;
            if (sent - ack <= 16) Advance(input, sent - ack);
            return new PlayInput { Round = Confirmed.Round, Sequence = sent, Current = input,
                Previous = history[(sent-1) & 127], Older = history[(sent-2) & 127] };
        }

        void Advance(Command local, uint age)
        {
            previous = predicted;
            float vx = predicted.Player(1 - Side).V.x;
            var remote = new Command { Axis = age <= 6 && Mathf.Abs(vx) > .5f ? (sbyte)Mathf.Sign(vx) : (sbyte)0 };
            Pitch.Step(ref predicted, Side == 0 ? local : remote, Side == 0 ? remote : local, rules);
        }

        Runner InterpolateRemote()
        {
            Runner sample = remoteTo;
            float t = remoteSpan > 0 ? (Time.unscaledTime - remoteAt) / remoteSpan : 1;
            sample.P = Vector2.Lerp(remoteFrom.P,remoteTo.P,t);
            sample.V = Vector2.Lerp(remoteFrom.V,remoteTo.V,t);
            return sample;
        }

        public World Render(float fraction)
        {
            playerOffset *= Mathf.Exp(-23 * Time.unscaledDeltaTime);
            ballOffset *= Mathf.Exp(-30 * Time.unscaledDeltaTime);
            World w = predicted;
            Runner local = predicted.Player(Side);
            local.P = Vector2.Lerp(previous.Player(Side).P,local.P,fraction) + playerOffset;
            local.P.y = Mathf.Max(0,local.P.y);
            w.Ball.P = Vector2.Lerp(previous.Ball.P,w.Ball.P,fraction) + ballOffset;
            w.Ball.P.y = Mathf.Max(rules.radius,w.Ball.P.y);
            if (Side == 0) { w.Blue = local; w.Red = InterpolateRemote(); }
            else { w.Red = local; w.Blue = InterpolateRemote(); }
            return w;
        }
    }
}
