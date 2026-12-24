# NetworkHeadBall

**Can two players agree on where the ball is at 200 ms of latency?** I gave Claude Code, OpenAI Codex and Gemini in Antigravity the same Unity project and asked each to build a 90-second, one-on-one online football game. Each implementation runs its own match server and two clients.

[Watch the challenge on YouTube](https://youtu.be/Xig3XJTuVEM) · [See the networking test](https://www.youtube.com/watch?v=Xig3XJTuVEM&t=128s) · [Compare the scores](https://www.youtube.com/watch?v=Xig3XJTuVEM&t=335s)

> **Start with a playable branch.** `main` contains the shared starting project. To play the version I chose to keep developing, clone `experiment/claude` below.

## Explore the implementations

| Implementation | Branch | Tested commit | Where to start reading |
| --- | --- | --- | --- |
| Claude Code | [experiment/claude](https://github.com/hero87/NetworkHeadBall/tree/experiment/claude) | [b3b09cf](https://github.com/hero87/NetworkHeadBall/commit/b3b09cfb8e44022339956b9d02c89213225f24ef) | [Client prediction](https://github.com/hero87/NetworkHeadBall/blob/experiment/claude/Assets/_Projects/Scripts/Networking/Client/ClientMatchRunner.cs) |
| OpenAI Codex | [ChatGPT](https://github.com/hero87/NetworkHeadBall/tree/ChatGPT) | [e93c436](https://github.com/hero87/NetworkHeadBall/commit/e93c436d362448de4df297ebdc4f115f8282dfbf) | [Match session](https://github.com/hero87/NetworkHeadBall/blob/ChatGPT/Assets/Striker/Session.cs) |
| Gemini in Antigravity | [experiment/gemini](https://github.com/hero87/NetworkHeadBall/tree/experiment/gemini) | [0e67962](https://github.com/hero87/NetworkHeadBall/commit/0e67962f1966e3e7110046a231e2f138f5e95e37) | [Network session](https://github.com/hero87/NetworkHeadBall/blob/experiment/gemini/Assets/_Projects/Scripts/Networking/NetworkSessionController.cs) |

All three branches start at [78296ea](https://github.com/hero87/NetworkHeadBall/commit/78296ea841173d91e05fad8116b276bd2a50f3fe). The starter includes **Unity 6000.7.0f1**, URP 2D, FishNet 4.5.6, [39 sliced sprites and nine sound effects](AssetPrep/Report.md). Each tool supplied its own gameplay code, scenes, controls and networking logic.

## Run a match on Windows

Install Git with [Git LFS](https://git-lfs.com/) and Unity **6000.7.0f1** with Windows x64 player support. In PowerShell, choose a branch and clone it into a fresh folder.

```powershell
git lfs install
git clone --branch experiment/claude https://github.com/hero87/NetworkHeadBall.git HeadBall-Claude
cd HeadBall-Claude
git lfs pull
```

For Codex or Gemini, replace the branch and folder with `ChatGPT` and `HeadBall-Codex`, or `experiment/gemini` and `HeadBall-Gemini`. Keep each build in its own folder so Unity can maintain separate import caches. If the artwork is missing, run `git lfs pull` in that clone before opening Unity.

1. Add the cloned folder to Unity Hub. Open it and let Unity finish importing the project.
2. Select the build command for that branch from the editor menu. The command builds both the client and the server.
3. Run the corresponding launcher from the project root in PowerShell. It starts a local server and two clients. If a client shows a connection menu, use `127.0.0.1` and the listed port.

| Branch | Unity menu | Local launcher | UDP port |
| --- | --- | --- | ---: |
| Claude | HeadBall → Build Server and Client | `.\Tools\Launch\start-match.bat` | 7770 |
| Codex | Striker → Build both Windows players | `.\Play-Striker.ps1` | 7777 |
| Gemini | NetworkHeadBall → 2. Build Windows Dedicated Server + Client | `.\Builds\Launch_All_3_Processes.bat` | 7770 |

Use clients and a server from the **same branch**. Stop the previous server before starting another match on the same port. The recorded Windows tests used headless players because the Dedicated Server module was absent.

### Keyboard controls

Click a client window to give it keyboard focus. Move with **A / D** or the **left / right arrow keys** in all three versions.

| Branch | Jump | Kick |
| --- | --- | --- |
| Claude | W, Space or ↑ | K, S, X or ↓ |
| Codex | Space, W or ↑ | J or Enter |
| Gemini | W or ↑ | Space, J, K or Enter |

For more launch options, see the [Claude guide](https://github.com/hero87/NetworkHeadBall/blob/experiment/claude/README.md), [Codex guide](https://github.com/hero87/NetworkHeadBall/blob/ChatGPT/README.md) and [Gemini launcher generator](https://github.com/hero87/NetworkHeadBall/blob/experiment/gemini/Assets/_Projects/Scripts/Editor/BuildAutomation.cs).

## What happened at 200 ms?

At a simulated 200 ms round trip, **Gemini** kept the ball positions closest across the two screens. **Codex** showed the smoothest opponent movement by the jump metric, but also the longest delay. **Claude** showed the opponent sooner, with more visible corrections.

| Build | Ball position difference, p95 (game units) | Opponent delay | Opponent jumps/min |
| --- | ---: | ---: | ---: |
| Claude | 2.33 | 33 ms | 189.9 |
| Codex | 1.17 | 188 ms | 0.0 |
| Gemini | 0.52 | 117 ms | 139.8 |

For 95% of samples, the distance between the two reported ball positions was at or below the listed value. A jump counts a horizontal step beyond the player's speed limit plus 0.12 units at 60 Hz. The analysis excludes windows around goals and kickoff resets.

The gameplay in the video came from local sessions. The measurements came from separate bot matches on one PC, with a UDP relay simulating latency, jitter and packet loss across eight network profiles. Each build ran once for 40 seconds per profile using its own bot. The plays varied, so these figures describe the recorded runs only.

## Which version would I keep?

**I chose Claude** for this project and the available development time and prompt budget. I could follow the separation between simulation, networking and presentation, and the branch included automated tests. My first improvement would be smoothing the remote player at high latency.

| Score out of 10 | Claude | Codex | Gemini |
| --- | ---: | ---: | ---: |
| Technical review, nine categories | **8.04** | 7.45 | 6.25 |
| Player-facing subset | 7.53 | **8.16** | 6.40 |

The subset uses the original weights for sprites (10%), animation (10%), networking (15%) and performance (10%), normalized to ten. It reflects the same review data. No players were surveyed. My personal ratings in the video are separate.

Claude Opus 5.6 conducted the technical review and shares a model family with one participant. Scores were frozen before the identity key was opened, although branch names were visible during setup. Follow-up prompts varied, and estimated development time carried no score weight.

## Scope and credits

These prototypes are intended for local testing and code comparison. The Gemini prototype needs server-side movement validation and a frame-rate limit before wider deployment. Review each implementation before hosting matches on the public internet.

Created by [Mahmoud Alkabbani](https://www.youtube.com/@MahmoudAlkabbani). This independent experiment was inspired by Head Ball.

FishNet ships with its [license](Assets/FishNet/LICENSE.txt) and [third-party notices](Assets/FishNet/THIRD%20PARTY%20NOTICE.md). The Claude branch includes font licenses for [Bangers](https://github.com/hero87/NetworkHeadBall/blob/experiment/claude/Assets/_Projects/Art/Fonts/Bangers%20-%20OFL.txt) and [Liberation Sans](https://github.com/hero87/NetworkHeadBall/blob/experiment/claude/Assets/TextMesh%20Pro/Fonts/LiberationSans%20-%20OFL.txt). No separate open-source license is granted here for the original project code or artwork.
