# NetworkHeadBall

A single-arena, two-player football game built with Unity 6000.7.0f1, URP 2D, FishNet 4.5.6 and Tugboat UDP. The project uses the supplied illustrations, sprite slices and nine audio clips.

## Play on Windows

Keep the executable, its matching data directory, Mono runtime and supporting DLLs together. In a release archive, extract everything first. The following PowerShell commands run from the directory containing this file.

```powershell
.\Play-Striker.ps1
```

The local launcher starts one hidden server and two windowed clients on 127.0.0.1 port 7777. The first connection is blue, the second red. Only the focused window receives normal keyboard input. For a two-person game use separate computers. To practice against the automated test player, use the server and a regular client, then start a second client with the exercise flag.

```powershell
.\Play-Striker.ps1 -Mode Server -Port 7777
.\Play-Striker.ps1 -Mode Client -Address 127.0.0.1 -Port 7777
.\Builds\Striker\Client\Striker.exe -connect 127.0.0.1 -port 7777 -exercise
```

For LAN play, give each player the server machine's LAN address. UDP traffic on the chosen port must be able to reach the server. Start the client without arguments for the address and port form. The server launcher prints its process ID and the command to stop it. For direct startup in three separate processes use these commands.

```powershell
.\Builds\Striker\Server\StrikerServer.exe -batchmode -nographics -port 7777 -logFile server.log
.\Builds\Striker\Client\Striker.exe -connect 127.0.0.1 -port 7777 -logFile blue.log
.\Builds\Striker\Client\Striker.exe -connect 127.0.0.1 -port 7777 -logFile red.log
```

The server has its own scene with no client, camera, audio, local player or interface. This machine has Windows Mono player support and lacks Unity's Windows Dedicated Server playback module. The supplied server therefore uses the Windows player runtime with a server-only scene. Pass both headless flags for null graphics. The builder selects the native server subtarget when the corresponding Windows x64 Mono server variation is installed. That variation was not tested here.

## Controls and rules

| Action | Keyboard | Touch |
| --- | --- | --- |
| Move | A / D or arrows | Hold left or right |
| Jump | Space, W or up | Tap jump |
| Shoot | J or Enter | Tap football |
| Lob | K or shoot while retreating | Retreat and kick |
| Low drive | Hold S or down and shoot | Run forward and kick for a flatter shot |
| Leave | Escape or Exit | Exit or Menu |

Each team faces the opposite goal. Run into a shot for more pace or jump before kicking for a flatter aerial volley. Body and head contacts deflect the ball automatically. A jump pressed shortly before landing is buffered. The pitch is flat with no ledges.

Three countdown beats precede each kickoff. The clock counts 90 seconds of active play, pausing during the celebration and reset. The entire ball must cross the line below the bar. A goal on the last tick counts. Ties stand. Both players must vote for another game. Leaving cancels the current contest and the remaining player waits for a replacement. An extra connection is disconnected.

## Build and edit

Open the Unity project in the specified editor version and use **Assets/Striker/Stadium.unity** for the client. **Assets/Striker/MatchServer.unity** runs the authority. Both use **Arcade.asset**. Rebuild both sides together after editing the rules or protocol. The blue and red prefabs contain separate joints for the head, torso, arms and feet. StadiumKit holds the art and audio references. The stadium scene is the default player build scene.

Close the editor before running the batch builder. Pass `-Unity` with an alternative path to the same version if needed.

```powershell
.\Build-Striker.ps1 -Target All
.\Build-Striker.ps1 -Target Check
.\Test-Striker.ps1
```

The first command runs simulation checks and produces both builds under **Builds/Striker**. Individual targets are Server and Client. The second runs only simulation checks. The third requires both executables and plays through a match, votes for a rematch, disconnects a client and checks recovery. It starts hidden processes on UDP 18780 by default and closes only those processes. Logs and sample captures appear in **Builds/Striker/QA**. The optional client flags `-exercise`, `-traceMatch` and `-captureDir` drive ordinary inputs, log authority samples and capture representative frames to an existing directory respectively.

The Unity **Striker** menu exposes builds and simulation checks. The separate regeneration command recreates the stadium scene and character prefabs from the supplied sheets and replaces hand edits to those assets. Normal builds use the saved scenes and prefabs.

## How multiplayer works

- **Session and MatchServer** use FishNet authentication callbacks to allocate two seats. A seat creates simulation state rather than a separately moving network transform. A connection can submit only commands for its own seat and a rematch vote. No client messages supply a position, velocity, score, clock or hit result.
- **Protocol** uses FishNet typed broadcasts. During play each 60 Hz command includes two previous commands for loss recovery. Per-seat sequence numbers, a round token and a bounded queue reject stale or repeated input. The server consumes at most one movement step per tick and combines button edges when trimming a backlog. Movement expires after six missing ticks.
- **Contest and Pitch** own the match phases, player motion and football. A 60 Hz step uses three ball substeps, head circles, body capsules, crossbar contacts, restitution, spin, shot cooldowns and a controlled upward release when defenders trap the ball. A goal immediately leaves live play. A single world value holds both players and the ball. No Rigidbody or NetworkTransform writes to those objects.
- **Prediction** uses explicit history and reconciliation over FishNet TimeManager ticks and broadcasts. Live snapshots go out at 30 Hz, idle snapshots at 10 Hz. Phase changes and votes use reliable delivery. Each full snapshot includes the receiving seat's processed sequence. Clients replace their speculative world with the server sample and replay up to 16 pending moves. They briefly extrapolate the opponent during replay. The rendered opponent interpolates between samples with limited velocity lead. Local position and ball errors decay independently. Kickoff and phase changes reset smoothing. Only confirmed match state drives the HUD and result.
- **MatchClient, Controls and TouchKey** latch actions between ticks, support concurrent pointers and manage connection, timeout and voting. **Athlete, StadiumView and Interface** render the match, animate pivots, pool 32 effect sprites, shake the camera and play sound. Movement and swing feedback follow the local pose. Confirmed strike and bounce counters and phase changes avoid firing effects from every replay.

## Scope and next steps

One server runs one match. There is no matchmaking, spectator queue, account service, relay, persistent ranking or reconnect grace period. Prediction is bounded and intentionally speculative. Opposing kicks, abrupt reversals and long stalls can cause visible corrections. There is no historical server rewind. Rules and message layouts must match on both ends. The exercise clients are regression tools, not difficulty-balanced AI.

For a release, prioritize two-human WAN playtests, capture correction distances and high-percentile frame times, profile sprite memory and overdraw on representative phones, and test touch ergonomics and safe areas on hardware. Review connection authentication, service monitoring and abuse controls before exposing a public multiplayer service. See **VALIDATION.md** for the observed results.
