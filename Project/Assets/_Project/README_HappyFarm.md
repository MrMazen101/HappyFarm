# Happy Farm (مزرعة سعيدة) — Build & Test Guide

Unity **6000.6.3f1** · **URP** · Input handling **Both** (new Input System + legacy).

## 1. Build the project (one click)
1. Open the project in Unity.
2. Menu: **Tools → Happy Farm → Build Complete Project (MainMenu + GameScene)**.
3. Open `Assets/_Project/Scenes/MainMenu.unity` and press **Play**.

The builder regenerates everything in `Assets/_Project/` (materials, prefabs, animator controllers,
both scenes) and registers `MainMenu` (0) + `GameScene` (1) in Build Settings. It never touches the
original models / textures. Re-run it any time; it overwrites only its own files.

Command line (no editor window):
```
Unity.exe -batchmode -projectPath <project> -executeMethod HappyFarm.EditorTools.HappyFarmProjectBuilder.BuildFromCommandLine -logFile build.log
```

## 2. Automated check
**Tools → Happy Farm → Run Play-Mode Smoke Test** enters Play Mode and checks 71 points (planting/growing/harvest,
milking + cooldown, egg laying/collecting, eating, gate open/close, night thief spawn, gate breaking 5s, stealing 3s,
thief attack 15 HP, tools (hoe/bucket/sickle), watering 2x growth, shout "سنكر لا تسرق!" → locked flee (even through a closed gate) within 6 s, escape → Stolen 1/5, level-ups, pause, victory).
The result is printed in the Console (`[SmokeTest] ALL CHECKS PASSED`).

**Tools → Happy Farm → Capture Preview Screenshots** writes PNGs to `<project>/Screenshots/`.

## 3. Manual demo checklist (≈ 3 minutes)
| Step | What to do | Expected |
|---|---|---|
| Menu | Click **How to Play**, then **Got it!**, then **Play** | Controls panel toggles; GameScene loads |
| Tools | Walk to the **Tool Rack** (south of the crops), press **E** | Hoe / Watering Bucket / Sickle goes to your hand; **G** puts it back |
| Farming | Hoe: **E** on soil → Dig & Plant. Bucket: **E** → Water (2x speed, darker soil, droplets). Sickle: **E** on ripe crop → Harvest | Without the right tool the prompt says "Need Hoe / Sickle from Tool Rack!" |
| Cows | Walk to a cow with a milk bottle above it, **E** | +1 Milk, bottle disappears for 15 s |
| Eggs | Wait near the chickens, **E** on an egg | +1 Egg (max 6 eggs on the ground) |
| Eat | Get hit by the thief, press **Q** | Green flash + particles, +25 HP (+35 once Level 2 is complete) |
| Gate | Stand at the gate, **E** | Gate swings open/closed on its hinge |
| Night | Press **N** | Light fades to night, red HUD warning, thief appears on the south path |
| Gate defence | Close the gate before pressing **N** | Thief stops, "Thief is breaking the gate!" + progress bar (5 s) |
| Theft | Leave a ripe crop / egg | Thief crouches 3 s (bar above head), runs out with a sack → "Stolen 1/5" |
| Shout | Press **F** within 12 m of the fox | Plays `Audio/sankar_no_swiping.mp3`, big "سنكر لا تسرق! / Swiper, no swiping!" banner, fox drops its loot and runs out (opens the gate if closed), +1 chase |
| Pause | **Esc** | Resume / Restart / Main Menu |
| Win | Finish Level 3 quests | Victory screen with stats |
| Lose | HP 0, or 5 items stolen | Game Over screen with the exact reason |

Tip for a fast demo: plant all 8 plots, press **N** twice to skip a whole day/night, harvest.

## 4. Things worth a quick look in Scene View
- **Thief model** (`swiper_dora_the_explorer.glb`): it has no animation clips and its skeleton rest pose is broken,
  so the builder converts it to a static mesh (code-driven animation only). Flip `ThiefBakeStatic` /
  `ThiefYawOffset` at the top of `HappyFarmProjectBuilder.cs` if you swap the model.
- **Player** (`dragon_fist_lee_sin.glb`): an Animator is generated with `Idle01` / `Run_Base`
  (`IsMoving` bool + `Interact` trigger) in `Assets/_Project/Animations/`.
- **Cow** (`SK_Cow.fbx`): uses the pack's Idle / Walk / Eating clips and a new URP material (`M_Cow_URP`),
  because the pack's original materials were made for HDRP.
- The fence reuses the project's `Wood.mat` / `Wood 1.mat` and the same post + 2-board design as the existing fence prefabs.
- The old scripts in `Assets/` (CameraFollow, GateController, LeagueMovement, ThiefController) compile fine and are
  not used by the new scenes. All new code lives in the `HappyFarm` namespace, so nothing clashes.

## 5. Script overview (`Assets/_Project/Scripts`)
`GameInput` (input abstraction) · `IInteractable` (+ registry) · `ProceduralAnimator` · `PlayerController` ·
`CameraFollow` · `DayNightCycle` · `FarmGate` · `CropPlot` · `CowController` · `ChickenController` · `EggPickup` ·
`ThiefAI` (state machine) · `LevelManager` · `GameManager` · `HUDController` · `MainMenuUI` ·
`FarmArea` (farm bounds + thief waypoints, replaces NavMesh) · `AudioFX` (procedural sound effects, no audio files).
