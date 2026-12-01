# Growth Spurt (Project 4, CSCI 5999B, theme: "Big")

A short 3D size-shifting puzzle platformer made in Unity 6 (6000.6.3f1, URP).
You play **Unit K-7**, a lab test robot fitted with an experimental size-shift core. K-7 has to escape the
facility before lockdown by switching between **Small**, **Normal** and **Big**. Each size solves one problem
and creates another. A first run takes about 5–10 minutes.

## How to play

Reach the **EXIT** at the end of the lab's eight sectors:

- **Small** fits through vents and rides updrafts, but the wind blows it away.
- **Normal** fits through doors and is safe on glass.
- **Big** is heavy enough for big plates and crates, breaks cracked floors and walls, and doesn't budge in the wind. But it's too tall for doors and breaks glass.
- **Mid-air slam:** grow to Big in mid-air to slam through reinforced floors.
- **Checkpoints:** falling sends you back to the last checkpoint, with that room reset.
- **Restart:** press **R** anytime if you're stuck.

### Controls

| Action | Keyboard + mouse | Gamepad |
|---|---|---|
| Move / look | WASD / mouse | Left stick / right stick |
| Jump | Space | A |
| Sprint (hold) | Left Shift | Left trigger |
| Grow / Shrink | E / Q | RB / LB |
| Restart from checkpoint | R | Select / View |
| Pause | Esc | Start / Menu |
| Debug readout | F1 | none |

### Modes

- **Story Mode:**
  - a short intro card, then on-screen prompts in the first three sectors;
  - hints if you fail the same beat twice;
  - a 120-second alarm escape at the end.
- **Time Trial:** a level select with three alarm levels, all available from the start:
  - Alarm 1 LOCKDOWN (easy), Alarm 2 CONTAINMENT BREACH (medium), Alarm 3 MELTDOWN (hard);
  - every checkpoint starts its own alarm countdown; run out and you're back at that checkpoint;
  - no intro, prompts or hints; a big timer and live section splits;
  - the victory screen offers Play Again, Next Alarm (or Level Select after Alarm 3) and Main Menu.
- **Pause menu:** Resume, Restart from Checkpoint, Restart Level, Settings, Main Menu.
- **Settings:** volume (master, music, SFX), mouse sensitivity, invert Y, fullscreen. These are the only things the game saves; nothing about runs or times is stored.
- **Credits:** in-game, from `GrowthSpurt/Assets/_Project/Data/Credits.txt` (every third-party asset, author, URL and license).

## Layout

- `GrowthSpurt/`: the Unity project. Open it, then open `Assets/_Project/Scenes/MainMenu.unity` and press Play.
- `GrowthSpurt/Tools/generate_s4_assets.py`: regenerates the game's original sounds, textures and icon.
- `docs/`:
  - `HighConcept.md`: High Concept document
  - `GameScript.md`: Game Script (rules, modes, walkthrough, mechanics, balance, iterations, credits)
  - `iteration-log.md`: changes made because of playtests
  - `playtests/`: round templates and notes

## Rebuilding generated content (Unity menu: Tools > Growth Spurt)

1. **Build Level 01 Greybox:** one time only; it generates `L01_Escape`.
2. **S3: Build Game Flow:** builds the menu, UI, prompts and hints.
3. **S4: Final Polish:** adds art, audio, juice, set dressing and project settings. Safe to run again.
4. **S5: Build Time Trial Alarm Levels:** generates `L02_Alarm1`, `L03_Alarm2` and `L04_Alarm3`. It also adds the level select to MainMenu and puts the three scenes in Build Settings after L01. Safe to run again (the alarm scenes are rebuilt from code each time).

`L01_Escape` is never regenerated after step 1; later steps only make targeted edits, and step 4 doesn't open it at all.

## Builds

- **Windows:** **Tools > Growth Spurt > Build Windows** makes a release build in the repository's `builds/` folder: `builds/Growth Spurt Windows/GrowthSpurt.exe` and `builds/Growth Spurt Windows.zip`.
- **Git:** `builds/` is in `.gitignore`; attach the zip to the GitHub Release (or upload it) instead of committing it.

## Playtest iterations

Each playtest round is tagged in git. The changes made after each round, and why, are in `docs/iteration-log.md` and the Game Script.

## Credits (summary)

- Starter Assets: Third Person, by Unity Technologies (Asset Store EULA).
- Sound effects: Kenney (CC0).
- Fonts: Kenney Future (CC0).
- Music: "Loading Screen Loop" by HaelDB, and "Net Infiltration" and "Brute Force" by vitalezzz (all CC0, OpenGameArt).
- Everything else was made for this game.
- Full list: `GrowthSpurt/Assets/_Project/Data/Credits.txt` and the in-game Credits screen.
