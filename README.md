<div align="center">

# 🦊 The Fox Memory 🦊

### *A pixel-art platformer about a little fox and the memories it lost*

[![Unity](https://img.shields.io/badge/Unity-6000.3.16f1-000000?style=for-the-badge&logo=unity&logoColor=white)](https://unity.com)
[![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![URP](https://img.shields.io/badge/URP-17.3.0-000000?style=for-the-badge&logo=unity&logoColor=white)](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.3/manual/index.html)
[![Input System](https://img.shields.io/badge/Input%20System-1.19.0-000000?style=for-the-badge&logo=unity&logoColor=white)](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.19/manual/index.html)
[![2D Tilemap](https://img.shields.io/badge/2D-Tilemap%20%C2%B7%20Animation-000000?style=for-the-badge&logo=unity&logoColor=white)](https://docs.unity3d.com/Manual/Unity2D.html)
[![Platform](https://img.shields.io/badge/Platform-macOS-lightgrey?style=for-the-badge&logo=apple&logoColor=white)](#build)

<img src="Assets/Art/MainMenu/LevelPreviews/level-1-start.png" width="32%" alt="Chapter 1: The Drawing">
<img src="Assets/Art/MainMenu/LevelPreviews/level-2-start.png" width="32%" alt="Chapter 2: The Rose">
<img src="Assets/Art/MainMenu/LevelPreviews/level-3-start.png" width="32%" alt="Chapter 3: The Golden Wheat">

Foxy is a little fox in a forgotten world whose memories have faded into glowing fragments.<br>
Run, jump and climb through **Sunny Land**, the **Forest** and the **Field** to collect the lost pieces and uncover what each memory means.

[🎮 Game Modes](#game-modes) · [✨ Features](#features) · [🚀 Getting Started](#requirements) · [⌨️ Controls](#controls) · [📦 Build](#build)

</div>

---

<a id="game-modes"></a>

## 🎮 Game Modes

| Mode | Description |
| --- | --- |
| **Story Mode** | Three chapters: *The Drawing*, *The Rose* and *The Golden Wheat*. Finishing a chapter unlocks the next one. |
| **2 Players** | A Story Mode option for two players taking turns on one keyboard. Foxy tries to finish the chapter while Shade flies ahead and spends energy to set traps. |
| **Endless Run** | Run through three worlds and set a new distance record before you run out of blood. |

<a id="features"></a>

## ✨ Features

- **Puzzle chapters**: each chapter has hidden pieces to collect and a riddle or challenge to solve.
- **Shop and skills**: collect gems, buy skills in the shop and use them from a four-slot hotbar.
- **Enemies and hazards**: opossums, frogs, eagles, pits and traps. Checkpoints keep progress fair.
- **Helper guide**: a narrator introduces each chapter and can be replayed at any time.
- **Opening cinematic**: a short animated intro that plays the first time the game is launched.

<a id="requirements"></a>

## 🧰 Requirements

| Requirement | Details |
| --- | --- |
| Unity Editor | **6000.3.16f1** (Unity 6.3), from [`ProjectSettings/ProjectVersion.txt`](ProjectSettings/ProjectVersion.txt) |
| Unity Hub | The latest version, to install the editor and open the project |
| Build Support module | The module for the platform you want to build for, for example **Mac Build Support** or **Windows Build Support**. Add it in Unity Hub > Installs > *(your editor)* > Manage > Add modules. |
| Git | Required, even if you download the ZIP. The `com.coplaydev.unity-mcp` package in [`Packages/manifest.json`](Packages/manifest.json) is fetched from a Git URL. |

All other packages, including **Input System** 1.19.0, **Universal Render Pipeline** 17.3.0, 2D Animation, 2D Tilemap and Timeline, are listed in [`Packages/manifest.json`](Packages/manifest.json). Unity downloads them automatically when the project opens for the first time.

## ⬇️ Download the Project

**Option A: Git clone**

```bash
git clone https://github.com/VongHaiYen11/fox-memory.git
```

**Option B: Download ZIP**

1. Open <https://github.com/VongHaiYen11/fox-memory> in a browser.
2. Click **Code > Download ZIP**.
3. Extract the ZIP to a folder whose path has no special characters.

> *Manual confirmation needed:* if the repository is private, you need access to it before either option works.

## 📂 Open the Project in Unity

1. Open **Unity Hub**.
2. Go to the **Projects** tab.
3. Click **Add > Add project from disk**.
4. Select the project root folder (the one that contains `Assets`, `Packages` and `ProjectSettings`).
5. In the **Editor Version** column, select **6000.3.16f1**. If it is not installed, Unity Hub offers to install it.
6. Click the project to open it.
7. Wait for Unity to import the assets and resolve the packages. The first import can take several minutes.

**Version mismatch warning:** If Unity Hub says the project uses a different editor version, install **6000.3.16f1** and open the project with it. Opening it with another version upgrades or changes project files and is not recommended.

**Missing packages:** If the Console shows package errors, open **Window > Package Manager** and check for failed packages. Make sure Git is installed and on your `PATH`, then restart Unity.

## ▶️ Run the Game in the Unity Editor

The first scene in the build list is **`OpeningCinematic`**, which plays the intro and then loads the main menu.

1. In the **Project** window, go to `Assets/Scenes`.
2. Double-click **`OpeningCinematic.unity`** to open it.
3. Click the **Play** button (▶) at the top of the editor.
4. Press any key to skip the intro and continue to the main menu.
5. Click **Play** again to stop Play Mode.

Notes:

- The intro plays by itself only on the first launch. Later launches skip straight to the main menu. To watch it again, use the play button in the top-left corner of the Game Modes window.
- To go straight to the menu, you can open `Assets/Scenes/MainMenu.unity` instead.
- The scenes in `Assets/Scenes` are `OpeningCinematic`, `MainMenu`, `Level1`, `Level2`, `Level3` and `Endless`.
- No other setup is needed before entering Play Mode.

<a id="controls"></a>

## ⌨️ Controls

The game uses the keyboard. Press **H** in game to see the controls guide.

| Key | Action |
| --- | --- |
| **A / D** or **← / →** | Move left / right |
| **W** or **↑** | Jump (and climb ladders) |
| **S** or **↓** | Crouch (and climb down ladders) |
| **Left Shift** (hold) | Boost (uses the power bar) |
| **Space** | Use the selected skill · open a hint next to a sign (Chapter 1) |
| **B** | Open / close the shop |
| **1 – 4** | Pick a skill from the hotbar |
| **Space / X** | In a window: main button / back |
| **P** | Pause / resume |
| **H** | Show the controls guide |
| **O** | Replay the Helper's chapter guide (Story Mode) |
| **R** | Toggle Auto Run (Endless Run) |
| **Any key** | Skip the opening cinematic |

**👥 2 Players mode:**

| Key | Player | Action |
| --- | --- | --- |
| **Space** | Both | Start your turn |
| **Tab** | Both | End your turn early |
| **W A S D** or **arrow keys** | Shade | Fly |
| **Q / E** | Shade | Switch tool |
| **Enter** | Shade | Place the tool |

<a id="build"></a>

## 📦 Build and Run the Game

1. Open **File > Build Profiles**.
2. Select the target platform. **macOS** has been built for this project. Windows and Linux are untested. *(Manual confirmation needed.)*
3. Click **Switch Platform** if it is not already the active platform.
4. Under **Scene List**, check that these scenes are enabled in this order:
   1. `Assets/Scenes/OpeningCinematic.unity`
   2. `Assets/Scenes/MainMenu.unity`
   3. `Assets/Scenes/Level1.unity`
   4. `Assets/Scenes/Level2.unity`
   5. `Assets/Scenes/Level3.unity`
   6. `Assets/Scenes/Endless.unity`
5. Optionally, open **Player Settings** to change the product name, icon or resolution. The default is 1920×1080 in fullscreen.
6. Click **Build**.
7. Choose an output folder, for example a new `Builds/macOS` folder (`Builds/` is ignored by Git).
8. Launch the game:
   - **macOS:** double-click the generated `.app`. If macOS blocks it, right-click the app and choose **Open**.
   - **Windows:** double-click the generated `.exe`. Keep it in the same folder as its `_Data` folder.

`OpeningCinematic` must stay first in the scene list, because it is the scene the built game starts with.
