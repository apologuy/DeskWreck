# Desk Wreck

An augmented-reality physics game for Android phones, made with Unity 6 and AR Foundation (ARCore).

Point your phone at a real table, drop a cutting mat onto it, then flick paper balls, rubber-band balls and erasers to knock down can pyramids, topple towers, smash glassware and land shots in the bin.

## Download

Grab the latest `DeskWreck.apk` from the [Releases](../../releases) page and install it on an ARCore-supported Android phone (Android 10 or newer). You may need to allow installs from unknown sources, and the phone will ask to install or update **Google Play Services for AR** on first launch.

## How to play

1. Pick a level.
2. Point the camera at a table and move the phone slowly until the orange outline appears, then tap to place the mat.
3. Flick up on the screen to throw. A faster flick throws harder, and flicking at an angle aims left or right. Tap a throwable at the bottom to switch between them.
4. Earn up to 3 stars per level. Throw strength can be changed in **Options** (the gear button).

## Levels

| # | Level | Type | You throw |
|---|---|---|---|
| 1 | Can Alley | Wreck It | Paper balls |
| 2 | Bin Toss | Bin It | Paper balls |
| 3 | Domino Run | Wreck It | Paper balls |
| 4 | Tower Topple | Wreck It | Erasers |
| 5 | Glass Shop | Wreck It | Rubber-band balls |
| 6 | Roll Call | Bin It | Paper balls |
| 7 | One Shot Wonder | One Shot | One paper ball |
| 8 | Paperwork Tower | Wreck It (boss) | Paper, rubber-band balls and erasers |

## Building from source

- Unity **6000.7.0f1** (Unity 6.7 LTS) with Android Build Support.
- Open the project, load `Assets/Scenes/DeskWreck.unity`, switch the platform to Android and build.
- In the Editor, Play mode uses XR Simulation, so you can test without a phone.
- The game's code lives in `Assets/DeskWreck/Scripts`. Levels are defined in `Levels.cs`, and the UI is built in code in `GameUI.cs`.

## Credits

Made by **Aarav Srivastava** and **Nathan Anish Chandy**.

AI was used in the development of this game: code, levels and artwork were created with help from Claude, an AI assistant made by Anthropic.

Font: Lilita One by Juan Montoreano, licensed under the SIL Open Font License.
