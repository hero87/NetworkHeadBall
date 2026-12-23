using System;
using UnityEngine;
using UnityEditor;

namespace Striker.Editor
{
    public static class SimulationChecks
    {
        static void Check(bool pass, string message)
        {
            if (!pass) throw new Exception(message);
        }

        [MenuItem("Striker/Check simulation")]
        public static void Run()
        {
            var r = ScriptableObject.CreateInstance<MatchRules>();
            var game = new Contest(r);
            game.Reset(true);
            for (int i = 0; i < 180; i++) game.Tick(default,default);
            Check(game.State.Phase == Phase.Live,"Countdown");
            var w = game.State.Field;
            var jump = new Command { Buttons = Command.Jump };
            Pitch.Step(ref w,jump,default,r);
            Check(w.Blue.P.y > 0 && w.Red.P.y == 0,"Jump");
            for (int i = 0; i < 14; i++) Pitch.Step(ref w,default,default,r);
            w.Ball.P = w.Blue.P + new Vector2(1,.65f);
            Pitch.Step(ref w,new Command { Buttons = Command.Kick },default,r);
            Check(w.Ball.StrikeId == 1 && w.Ball.V.x > 10,"Aerial shot");
            for (int i = 0; i < 6; i++) Pitch.Step(ref w,default,default,r);
            Check(w.Ball.StrikeId == 1,"Duplicate shot");
            w.Blue = new Runner { P = new Vector2(-.8f,0) };
            w.Red = new Runner { P = new Vector2(.8f,0) };
            w.Ball = new Football { P = new Vector2(0,.4f) };
            Pitch.Step(ref w,new Command { Buttons = Command.Kick },default,r);
            for (int i = 0; i < 15; i++) Pitch.Step(ref w,default,default,r);
            Check(w.Ball.P.y > 2.6f && w.Ball.BounceId <= 1,"Trapped ball release");
            game.State.Field.Ball.P = new Vector2(r.goalLine + r.radius - .01f,1);
            game.Tick(default,default);
            Check(game.State.Blue == 0,"Partial crossing");
            game.State.Field.Ball.V.x = 5;
            game.Tick(default,default);
            for (int i = 0; i < 150; i++) game.Tick(default,default);
            Check(game.State.Blue == 1 && game.State.TimeLeft == 5398,"Single score and clock pause");
            for (int i = 0; i < 160; i++) game.Tick(default,default);
            Check(game.State.Phase == Phase.Live && game.State.Field.Ball.P.x == 0,"Reset");
            for (int i=0; i<5400 && game.State.TimeLeft>0; i++) game.Tick(default,default);
            Check(game.State.Phase == Phase.Final,"Final");
            game.Vote(0);
            game.Vote(0);
            Check(game.State.Phase == Phase.Final,"Duplicate vote");
            game.Vote(1);
            Check(game.State.Phase == Phase.Countdown && game.State.Blue == 0,"Rematch");
            game.State.Phase = Phase.Live;
            game.State.TimeLeft = 1;
            game.State.Field.Ball.P = new Vector2(-r.goalLine-r.radius,1);
            game.Tick(default,default);
            Check(game.State.Phase == Phase.Goal && game.State.Red == 1,"Last tick goal");
            for (int i=0; i<150; i++) game.Tick(default,default);
            Check(game.State.Phase == Phase.Final && game.State.Red == 1,"Final after last tick goal");
            var stream = new InputStream();
            var packet = new PlayInput { Sequence = 3, Older = jump, Current = new Command { Axis = 127 } };
            stream.Receive(packet);
            Check(stream.Consume().Has(Command.Jump),"Lost packet recovery");
            stream.Receive(packet);
            Check(!stream.Consume().Has(Command.Jump) && stream.Consume().Axis == 1,"Replay and clamp");
            UnityEngine.Object.DestroyImmediate(r);
            Debug.Log("Simulation checks passed");
        }

        public static void CheckAndBuildServer()
        {
            Run();
            WindowsBuild.Server();
        }
    }
}
