# Head Ball

A 1v1 online side-view football game for Unity 6000.7.0f1 (URP 2D) and FishNet 4.5.6. A dedicated server owns the
match; clients predict it, so your own player reacts at once whatever the ping.

- [Play](#play)
- [Build](#build)
- [How the networking works](#how-the-networking-works)
- [Architecture](#architecture)
- [Test results](#test-results)
- [Known limitations](#known-limitations)
- [What to do next](#what-to-do-next)

## Play

Build first (next section), then start a server and two clients on this computer:

```powershell
.\Tools\Launch\start-match.bat
```

Or start the three processes one by one:

```powershell
.\Tools\Launch\start-server.bat
```

```powershell
.\Tools\Launch\start-client.bat
```

`start-server.bat 7800` uses another port. `start-client.bat 192.168.1.20 7800` joins right away instead of opening the
menu. If port 7770 is already in use, the server says so in its window and stops.

| | Keyboard | Gamepad | Touch |
|---|---|---|---|
| Move | A / D or arrows | Stick or d-pad | Arrow buttons |
| Jump (hold for higher) | W, Space or up | South | Up button |
| Kick | K, S, X or down | West or east | Ball button |

Hold a direction while kicking to aim: towards the rival's goal for a hard drive, away from it for a lob, nothing for a
medium shot. A kick in the air is a volley. Touch buttons appear on devices with a touchscreen, or with `-touch`.

**Command line**

| Program | Arguments |
|---|---|
| `HeadBallServer.exe` | `-port <n>`, `-bind <ipv4>`, `-matchlog` (state every 5 s), `-logFile <file>` |
| `HeadBall.exe` | `-connect <address>`, `-port <n>`, `-touch`, `-bot` (plays by itself), `-netlog` (prediction quality), `-shots <folder>`, `-shotinterval <s>` |

## Build

Close the project in the Unity editor, then:

```powershell
.\Tools\Launch\build.bat
```

In the editor, use the menu **HeadBall > Build Server and Client**. The output is `Builds/HeadBall/Server/HeadBallServer.exe`
and `Builds/HeadBall/Client/HeadBall.exe`.

The Windows *Dedicated Server* module is not installed for this Unity version. The build script therefore builds the
server scene with the regular player and runs it headless (`-batchmode -nographics`). It has no window, camera, UI, audio or
local player; double-clicking it restarts it headless. If the module is installed later, the script uses it by itself.

**HeadBall > Rebuild Prefabs and Scenes** regenerates the prefabs and scenes from the art. It overwrites manual changes to
them, but keeps the gameplay settings.

All gameplay tuning is in `Assets/_Projects/Settings/GameplaySettings.asset`. Server and client must be built with the same
values. A hash is compared when joining, and a client with different values is told so.

## How the networking works

```
 client                                             server, 60 ticks/s
 ------                                             ------------------
 buttons of this tick ----- 1 byte, unreliable ---> input buffer (3 ticks)
 simulate the whole world at once                    simulate the world exactly once per tick
 rewind + replay own inputs <--- 76 byte world ---- snapshot tagged with the client's tick
 hide the difference visually
```

**One simulation, no physics engine.** `MatchSimulation.Step(ref WorldState, blueInput, redInput)` is plain C# that moves both
players and the ball and runs the match. Server and client run the same code. There are no rigidbodies and no
`NetworkTransform`, so nothing competes for control of an object.

**Server authority.** Clients only send buttons. The server steps the world by its own clock, not per received packet, so
sending inputs faster does not move a player faster. Goals, score, clock, resets, results and rematches are decided only on
the server; a predicting client cannot even produce a goal.

**Prediction and reconciliation.** This uses FishNet's `[Replicate]` / `[Reconcile]`. The reconcile state is the complete
world, so ball, players and score are always corrected together and to the same tick.

**Why the ball feels solid.** The usual approach shows the ball and the rival in the past, so you kick a ball that is not
where you see it. Here the client predicts all of it in one timeline and assumes the rival keeps holding the same buttons.
Your kicks connect where you see them. The price is that a surprise from the rival arrives as a correction, and its size
grows with the ping.

**Smoothing.** The simulation jumps to the corrected state immediately. Only the picture eases over, with a half-life of
50-70 ms. Kickoff teleports are not smoothed.

**Effects play once.** Replays repeat the same ticks, so each jump, kick or bounce passes a filter that recognises
repetitions. Goals and match changes come from comparing server states, never from messages that could arrive twice.

**Bandwidth per client,** measured at the UDP payload: about 8 kbit/s up and 46 kbit/s down.

### A finding worth knowing

FishNet's `StateInterpolation` is two settings in one: the snapshot buffer on clients and the *input* buffer on the
server. With 2 on both sides, normal frame timing kept emptying and overfilling the server's buffer. It then ran two inputs
in one tick, about 30 times per 5 s at +100 ms, and each time the player was corrected. The server scene now uses 3 and
the client 1. The total delay is the same, and this now happens about 1-11 times per 5 s.

## Architecture

| Assembly (`Assets/_Projects/Scripts/`) | Responsibility | Knows about |
|---|---|---|
| `Simulation` | Rules, movement, ball, kicks, match flow | nothing |
| `Networking` | FishNet bridge, server and client runners, joining and leaving | Simulation |
| `Input` | Keyboard, gamepad and touch to buttons | Simulation |
| `Presentation` | Characters, ball, camera, effects, feedback | Simulation, Networking, Audio |
| `Audio` | Pooled sound playback | nothing |
| `UI` | Screens and their flow | all of the above |
| `App` | Client start-up, bot, diagnostics | all of the above |
| `Editor` | Content generator and build script | all |

Good places to start reading: `MatchSimulation.cs`, `NetworkPlayer.cs`, `ServerMatchRunner.cs`, `ClientMatchRunner.cs`,
`WorldPresenter.cs`.

**What is in the game:** movement with acceleration, coyote time, jump buffering and variable jump height; four aimed
shots, headers, blocks and clashes; 90-second matches with countdown, kickoff after goals, win/draw and a rematch both
players must accept; warm-up while waiting; procedural animation for idle, run, jump, fall, land, kick, celebration,
victory and defeat; squash and stretch, dust, impacts, ball trail, power-shot flames, confetti, camera shake; menu, HUD,
results and touch controls.

## Test results

Measured on 21 December 2026 on one Windows 11 PC with the built executables. Two automatic players used the same input
path as people. The delay came from `Tools/NetSim/netsim.js`, a UDP relay that adds delay, jitter and loss in both
directions.

| Added round trip / jitter each way / loss | Snapshots with own player corrected | Average own error | Average rival error | Average ball error | Goals identical on all three |
|---|---|---|---|---|---|
| 0 ms / 0 / 0 % | 1.7 % | 0.004 | 0.031 | 0.008 | yes |
| 50 ms / 0-5 ms / 0.5 % | 4.1 % | 0.015 | 0.073 | 0.028 | yes |
| 100 ms / 0-10 ms / 1 % | 3.5 % | 0.017 | 0.071 | 0.031 | yes |
| 150 ms / 0-20 ms / 2 % | 5.7 % | 0.035 | 0.104 | 0.049 | yes |

Errors are in world units before smoothing; a player is about 2.5 units tall. The largest single ball corrections, when
the rival kicks unexpectedly, were about 2 units locally, 5 at 100 ms and 8 at 150 ms.

**Verified by running it**

- Both executables build. The server runs without graphics.
- Two clients join, count down, play, score, finish and play a rematch. Every goal counted once, in the same order, on
  the server and both clients.
- A third client is told that the match is full. A missing server, a crashed client (noticed after 8 s), a replacement
  joining, a crashed server, and a port already in use are all handled.
- Keyboard and touch buttons control the player. Leaving and joining again in the same client works.
- 19 simulation tests, including 400,000 ticks of random play, and 3 tests that operate the real client scene.
- Screenshots of the match, results and touch controls at 16:9, 20:9 and 4:3. 85 fps, the monitor's refresh rate.

**Not verified**

- Two people playing. Game feel was tuned from numbers, screenshots and automatic players only.
- Sound was never listened to. It is wired up and causes no errors.
- Android and iOS were neither built nor run, so the 60 fps mobile target is untested.
- Gamepads, two separate computers, and a real internet connection.

**Run the tests again**

```powershell
node Tools\NetSim\match-test.js --name rtt100 --rtt 100 --jitter 10 --loss 1 --seconds 60
```

```powershell
node Tools\NetSim\lifecycle-test.js
```

The Unity tests are in **Window > General > Test Runner**. The PlayMode tests need a built server.

## Known limitations

- One server process hosts one match. There is no matchmaking, no accounts and no reconnecting into a running match: if
  a player leaves, the match ends and the other one returns to warm-up.
- A client that crashes or loses its connection is noticed after 8 seconds. Leaving through the menu is immediate.
- The rival's sudden moves are visibly corrected at high ping. This is the trade-off described above.
- The displayed ping includes tick alignment, so it reads about 30 ms on the same computer.
- Only the client's own CPU type was tested. Different processors may round floats differently; the constant
  corrections would absorb that.
- Traffic is not encrypted or authenticated.

## Changes to existing files

- Mipmaps were enabled on the character, ball, goal, effect and UI textures, because they are drawn much smaller than
  their resolution and shimmered. The images themselves are unchanged.
- HDR was turned off in `UniversalRP.asset`. Project settings now use a resizable 1280x720 window, landscape only, and
  keep running in the background. Unity also upgraded a few settings files by itself.
- The Bangers font (SIL Open Font License) and the TextMesh Pro essentials come from the installed Unity UI package.

## What to do next

1. Play it with two people and tune `GameplaySettings.asset`: jump height, shot speeds and ball gravity first.
2. Install the Windows Dedicated Server module for a smaller server that contains no graphics code.
3. Build for Android and profile on a mid-range phone.
4. Notice lost clients faster, and hold their place for a few seconds so they can come back.
5. Let one server process host several matches. The simulation already has no global state.
