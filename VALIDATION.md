# Validation

## Final Windows x64 builds

Unity 6000.7.0f1 completed the All batch build for StrikerServer.exe and Striker.exe. The editor reported two obsolete API warnings in the supplied FishNet upgrade utility. Neither the networking package nor the Unity version was changed.

| Check | Outcome |
| --- | --- |
| Simulation checks | Passed. Countdown, jump, aerial strike, strike deduplication, release from a two-player trap, full-ball crossing, single scoring, clock pause, kickoff reset, time expiry, two votes, last-tick goal, redundant command recovery and axis clamping. |
| Three independent processes | Passed. A null-graphics authority on UDP 18780 and two separate Direct3D 11 Windows clients assigned blue and red. Both clients supplied gameplay commands using the exercise mode. |
| Complete match | Passed. Red won 10–6 after 5,400 active ticks. Both clients recorded the server's score and remaining time for all 16 goals. Both saw the final result and a new live match at 0–0 with 5,400 ticks remaining. |
| Disconnect | Passed. After the rematch began, the test terminated player two. The server freed the seat and player one received a new waiting state. |
| Snapshot agreement | 95 shared client-one/server log samples and 89 shared client-two/server samples agreed, with zero mismatches. The comparison includes tick, round, phase, scores, timer, votes, player and ball positions rounded to 0.01 units, strikes and bounces. |
| Rendering | Inspected client camera captures of the address form, countdown, active play, goal celebration and result. Captures use an offscreen target because hidden Windows player windows returned black desktop screenshots. |
| Runtime logs | No critical exceptions in the final local or network test logs. |

The clock pauses for celebrations and each kickoff countdown. For example, the 16-goal automated match took roughly three minutes of wall time. Its score reflects test agents repeatedly chasing and kicking the ball.

## Network conditions

A temporary UDP relay bound to loopback applied delay independently in each direction. FishNet's reported RTT includes tick scheduling. An initial run injected 25, 50 and 75 ms in each direction. The final build run used smaller delays to approach the target measured RTT. The second run was a partial match, followed by an abrupt client disconnect.

| Final relay stage | Observed FishNet RTT across clients |
| --- | --- |
| 7 ms each way | 53–67 ms |
| 30 ms each way | 90–113 ms |
| 55 ms each way | 147–160 ms |
| 35 ms each way with ±12 ms jitter and 2% random datagram loss | Approximately 100–127 ms |

The relay dropped 103 datagrams in the loss stage. Both players remained connected until intentional shutdown. The clients agreed with all 59 and 55 respective shared server log samples. These are comparisons of received authoritative samples. They do not quantify rendering error between packets, local input latency, jitter perceived by a player, or packet-by-packet delivery. The local test is repeatable with Test-Striker.ps1. The network relay is a separate development test.

## Limits

- Client agents used the normal network input path. Physical keyboard, touch gestures, address entry, interactive button clicks, focus switching and audio mix were not human-tested.
- A draw is handled by score equality. The full Windows match exercised a win and loss. A tied Windows match, a third client and a replacement joining after disconnect were not exercised.
- No real WAN, mobile device, mobile frame-time measurement, long soak, or native Unity Dedicated Server subtarget was tested. The included headless server uses the Windows player runtime.
- The sampled visuals and log checks establish functional behavior. Competitive tuning, subjective responsiveness and cross-device presentation still need human playtests.
