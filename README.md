# 🌾 Happy Farm

![Unity](https://img.shields.io/badge/Unity-6000.6.3f1%20(Unity%206)-000000?style=for-the-badge&logo=unity&logoColor=white)
![Render Pipeline](https://img.shields.io/badge/Pipeline-URP-2e7d32?style=for-the-badge)
![Language](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white)
![Platform](https://img.shields.io/badge/Platform-Windows%2064--bit-0078D6?style=for-the-badge&logo=windows&logoColor=white)

A 3D farming and defense game built in **Unity 6 (URP)**. Tend your farm by day — till soil, water and harvest crops, milk cows, and collect eggs — and protect it by night from a **thief fox** trying to sneak through the gate and steal your harvest!

---

![Planting, watering and harvesting a crop, then scaring the fox away at night](docs/demo.gif)

*Recorded from the game. A script pressed the keys, and the crops were set to grow faster.*

## 📸 Screenshots

| Main Menu | Farm Overview |
| :---: | :---: |
| ![Main Menu](Project/Screenshots/MainMenu.png) | ![Farm Overview](Project/Screenshots/Game_Overview.png) |

| Animals & Farming | Nighttime Thief Defense |
| :---: | :---: |
| ![Animals](Project/Screenshots/Game_Animals.png) | ![Thief Fox](Project/Screenshots/Game_Thief.png) |

| Third-Person Follow | Farm Gate |
| :---: | :---: |
| ![Follow Camera](Project/Screenshots/Game_Follow.png) | ![Farm Gate](Project/Screenshots/Game_Gate.png) |

---

## 🎮 Gameplay & Controls

- **Daytime:** Pick up tools from the tool rack — **Hoe** (till & plant), **Watering Bucket** (2× growth speed), and **Sickle** (harvest) — milk cows, and gather eggs.
- **Nighttime:** Close the farm gate and shout **"سنكر لا تسرق!"** when the thief fox is within 12 meters to scare it away.
- **Win Condition:** Complete all 3 levels (**Beginner Farmer**, **Farm Guardian**, **Master Farmer**).
- **Lose Condition:** Your HP reaches `0`, or the thief escapes with 5 stolen items.

| Key | Action |
| :---: | :--- |
| `W A S D` / Arrow Keys | Move player |
| `E` | Interact (pick up tool, till/plant, water, harvest, open/close gate, milk cow, collect egg) |
| `G` | Return held tool to the tool rack |
| `F` | Shout at the thief fox (within 12m) to drive it away |
| `Q` | Eat food to restore HP |
| `Esc` | Pause menu |
| `N` | Toggle Day / Night (debug/testing shortcut) |

---

## 🏗️ Architecture & Key Systems

All gameplay scripts live under `Project/Assets/_Project/Scripts/` in `namespace HappyFarm`:

| Script | Responsibility |
| :--- | :--- |
| `GameManager.cs` | Core game state, win/lose conditions, health, and stolen item tracking |
| `LevelManager.cs` | 3-level progression (*Beginner Farmer*, *Farm Guardian*, *Master Farmer*) |
| `DayNightCycle.cs` | Continuous day/night lighting cycle and nighttime thief trigger |
| `PlayerController.cs` | Character movement, tool holding, eating, and shouting |
| `GameInput.cs` | Unified input layer supporting both Unity's New Input System and Legacy Input |
| `IInteractable.cs` | Interaction interface and registry for all interactable world objects |
| `CropPlot.cs` & `FarmTool.cs` | Soil tilling, planting, watering, growth stages, harvesting, and tool rack |
| `CowController.cs`, `ChickenController.cs`, `EggPickup.cs` | Farm animal AI, milking, egg laying, and pickups |
| `ThiefAI.cs` | Finite State Machine (FSM) for the nighttime thief fox |
| `FarmGate.cs` & `FarmArea.cs` | Gate open/close state, farm boundaries, and patrol/escape waypoints |
| `HUDController.cs`, `MainMenuUI.cs`, `ArabicText.cs` | In-game HUD, menus, and right-to-left Arabic text shaping |
| `CameraFollow.cs`, `ProceduralAnimator.cs`, `AudioFX.cs` | Smooth follow camera, procedural animations, and synthesized sound effects |

### Editor Automation (`Project/Assets/_Project/Editor/`)
- `HappyFarmProjectBuilder.cs` — One-click builder that generates URP materials, prefabs, scenes, and build settings.
- `HappyFarmSmokeTest.cs` — Automated play-mode smoke test.
- `HappyFarmWindowsBuild.cs` — Builds the Windows 64-bit standalone executable (`Tools > Happy Farm > Build Windows EXE`).

---

## 📁 Repository Structure

```text
happyfarm/
├── Project/                        # Unity 6 (6000.6.3f1) project
│   ├── Assets/
│   │   ├── _Project/
│   │   │   ├── Scripts/            # Core C# gameplay scripts (namespace HappyFarm)
│   │   │   └── Editor/             # One-click project builder, smoke test, Windows builder
│   │   ├── Scenes/                 # Game scenes
│   │   └── Shepherd_Valley/        # 3D models, animations & textures (Git LFS)
│   ├── Packages/                   # Unity Package Manager manifest
│   ├── ProjectSettings/            # Unity project configuration
│   └── Screenshots/                # In-game screenshots
├── Build/
│   ├── HappyFarm_Project_Explanation.html / .pdf   # Full Arabic project walkthrough
│   └── HappyFarm_Lectures_Applied.html / .pdf      # Applied course lectures reference
├── .gitattributes                  # Unity YAML merge & Git LFS rules
└── .gitignore                      # Root ignore rules
```

---

## 🚀 Getting Started

### Prerequisites
- **Unity Hub** with **Unity `6000.6.3f1`** (Unity 6)
- **Git LFS** (`git lfs install`) to pull 3D models and textures

### Opening the Project
```bash
git lfs install
git clone https://github.com/MrMazen101/HappyFarm.git
```
1. Open **Unity Hub** → **Add project from disk** → select the `Project/` folder.
2. Open the main scene and press **Play**, or run `Tools > Happy Farm > Build Windows EXE` to generate `Build/Windows/HappyFarm.exe`.

### Command-Line Windows Build
```powershell
Unity.exe -batchmode -quit -projectPath .\Project -executeMethod HappyFarm.EditorTools.HappyFarmWindowsBuild.BuildFromCommandLine
```

---

## 📚 Documentation

Detailed Arabic documentation is included in the [`Build/`](Build/) directory:
- [`HappyFarm_Project_Explanation.html`](Build/HappyFarm_Project_Explanation.html) ([PDF](Build/HappyFarm_Project_Explanation.pdf)) — End-to-end explanation of gameplay, scripts, design patterns, and build pipeline.
- [`HappyFarm_Lectures_Applied.html`](Build/HappyFarm_Lectures_Applied.html) ([PDF](Build/HappyFarm_Lectures_Applied.pdf)) — Breakdown of applied game development concepts.
