# NetworkHeadBall asset preparation

**Unity 6000.7.0f1 · StandaloneWindows64 · Passed**

Unity loaded 7 textures, 39 named sprites and 9 audio clips. The in-memory validation returned zero failures and no diagnostics. The check ran against the existing project in the open Editor. It did not enter Play Mode or build a player.

[Light background](Light.png) · [Dark background](Dark.png) · [Sprite rectangles](Sprites.csv) · [Audio measurements](Audio.csv) · [Original files](Originals/) · [Backup checksums](Originals/SHA256SUMS.txt)

## Texture cleanup

| Source | Dimensions | Stray pixels cleared | Semi-transparent pixels retained | Sprites |
|---|---:|---:|---:|---:|
| Background.jpeg | 2720 × 1530 | 0 | Opaque JPEG | 1 |
| Ball.png | 1024 × 1024 | 433 | 5,426 | 1 |
| BluePlayer.png | 2048 × 2048 | 575 | 32,084 | 6 |
| RedPlayer.png | 2048 × 2048 | 326 | 32,560 | 6 |
| goal.png | 2048 × 2048 | 22,419 | 252,838 | 1 |
| Effect.png | 2048 × 2048 | 50,586 | 580,566 | 9 |
| UI.png | 2048 × 2048 | 30,272 | 35,154 | 15 |

The cleanup separated connected groups of nontransparent pixels, including diagonal neighbors. Only disconnected background artifacts had their alpha cleared. The retained groups include detached dust, confetti, sparks and the surrounding glows. No global alpha cutoff was applied. The stadium artwork needed no repair and its JPEG is byte-identical to the backup.

Pixel comparisons verified every RGB channel, including RGB under transparent pixels, and every retained alpha value against the original PNGs. All originally transparent net openings remain transparent. Both contact sheets were reviewed for clipping, stray marks and missing details.

## Sprite inventory

The [rectangle inventory](Sprites.csv) gives each exact name, lower-left X and Y, width and height in source pixels. Rectangles do not overlap within a texture and include all retained artwork. Unity's loaded sprites matched these names and rectangles.

| Source | Sprite names |
|---|---|
| Background.jpeg | Background |
| Ball.png | Ball |
| goal.png | goal |
| BluePlayer.png | BluePlayer_Head, BluePlayer_Torso, BluePlayer_Arm_Reaching, BluePlayer_Arm_Bent, BluePlayer_Leg_FrontView, BluePlayer_Leg_SideView |
| RedPlayer.png | RedPlayer_Head, RedPlayer_Torso, RedPlayer_Arm_Reaching, RedPlayer_Arm_Bent, RedPlayer_Leg_FrontView, RedPlayer_Leg_SideView |
| Effect.png | Effect_Impact_Starburst, Effect_Impact_Ring, Effect_Speed_Smoke, Effect_Landing_Dust, Effect_Flame_Blue, Effect_Flame_Orange, Effect_Confetti, Effect_Star_Shower, Effect_Kick_Swoosh |
| UI.png | UI_Button_Blue, UI_Button_Red, UI_Button_Green, UI_Panel_Header, UI_PlayerBar_Blue, UI_PlayerBar_Red, UI_Scoreboard_Timer, UI_Banner_Gold, UI_Pause, UI_Settings, UI_Restart, UI_Kick, UI_Jump, UI_MoveLeft, UI_MoveRight |

### Import settings

- Sprite (2D and UI) with Single mode for Background, Ball and goal. Both players, Effect and UI use Multiple mode.
- Full Rect meshes, centered pivots and the existing 100 pixels per unit. Physics outline generation is off. All 39 sprites had four vertices and zero physics outlines.
- Bilinear filtering, Clamp wrapping, sRGB, no mipmaps, no NPOT resizing and no texture compression. PNGs import as RGBA32 and the JPEG as RGB24 on the checked target.
- Maximum size is 4096 for Background and 2048 for the others. Unity confirmed the imported dimensions equal the source dimensions. All seven texture GUIDs are unchanged.

## Original sound effects

[Audio folder](../Assets/_Projects/Audio/SFX/) · Mono 48 kHz · 16-bit PCM WAV · Decompress On Load · Preload Audio Data · Preserve Sample Rate

| Clip | Duration | Character |
|---|---:|---|
| Kick | 205 ms | Sharp contact and a low falling thump |
| BallBounce | 155 ms | Hollow elastic pop |
| Jump | 235 ms | Rising pitch sweep |
| Landing | 185 ms | Two staggered foot impacts |
| Goal | 715 ms | Rising chimes with a brass accent |
| Whistle | 375 ms | Fluttering referee whistle |
| ButtonClick | 87 ms | Two quick pitched taps |
| Victory | 1,195 ms | Short fanfare with a high chime finish |
| Countdown | 168 ms | One repeatable timer tick |

All sounds use local procedural synthesis with oscillators, envelopes and shaped noise for contact and air. No external recordings or paid dependencies were used. The clips were auditioned together. The loudest 120 ms K-weighted RMS levels span −19 to −17 dBFS. The highest 4× oversampled peak was −5.21 dBTP. Each WAV begins and ends at zero. Unity decoded every sample identically to its source.

## Notes for the challenge

- The flame glows touch in the source sheet. The split at X = 1376 follows the lowest-opacity band, at most 4/255 alpha on either side. No glow pixels were erased to create a gap. No visible seam appeared in the contact sheets.
- The 39 sprites replace the earlier automatic slices. A project search found no existing serialized references to the seven texture GUIDs outside their metadata. External references to discarded fragments would need remapping.
- Uncompressed source-size textures total about 96 MiB of pixel data if all seven are resident. Actual memory depends on the platform and graphics driver. Validation covered the active Windows Editor target only.
- The [backup](Originals/) contains all seven original images and their original import metadata. Keep it outside Assets to avoid duplicate GUIDs.
- No project configuration, Unity version, FishNet files, scenes, prefabs, animation assets, layouts or gameplay code were changed.
