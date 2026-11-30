# Growth Spurt: Game Script (draft)

The facts below were taken from the code on branch `p4/s3-flow`: the scripts in `Assets/_Project/Scripts`, the size profiles in `Data/SizeProfiles`, and the level built by `Level01Builder` plus `FlowBuilder`. Numbers are the defaults the game ships with. The design reasoning is left out on purpose.

---

## 1. Controls

| Action | Keyboard + mouse | Gamepad |
|---|---|---|
| Move | WASD (or arrow keys) | Left stick |
| Look / camera | Mouse | Right stick |
| Jump | Space | A (south button) |
| Sprint (hold) | Left Shift | Left trigger |
| Grow (one size up) | E | Right shoulder (RB) |
| Shrink (one size down) | Q | Left shoulder (LB) |
| Restart from last checkpoint | R | Select / View |
| Pause | Esc | Start / Menu |
| Menus: choose / confirm / back | Arrows or mouse / Enter or click / Esc | Left stick or D-pad / A / B |
| Toggle debug readout | F1 | none |

On-screen prompts show the key or button for whichever device the player used last.

---

## 2. Rules

### 2.1 Sizes

The player is always one of three sizes. Grow and Shrink move one step at a time (Small ↔ Normal ↔ Big).

| | Small | Normal | Big |
|---|---|---|---|
| Height (approx.) | 0.72 m | 1.8 m | 4.0 m |
| Walk / sprint speed (m/s) | 3.0 / 6.0 | 2.0 / 5.3 | 2.2 / 4.0 |
| Jump height | 0.7 m | 1.2 m | 1.0 m |
| Gravity | 15 m/s² | 15 m/s² | 24 m/s² (×1.6) |
| Weight (plates, glass) | 1 | 2 | 3 |
| Heaviest crate it can push | 15 kg | 30 kg | 100 kg |
| Step-up height | 0.1 m | 0.25 m | 0.55 m |
| Camera distance | 2 m | 4 m | 7 m |

- **Changing size:** each change takes 0.25 s and is eased. After a change ends, the next one is ignored for 0.15 s.
- **Grow check:** before growing, the game checks for room at the new size. If there's none, the grow is refused: the size pips flash red and shake. If there's room a short step away from a wall, the player is nudged into it. Shrinking always works.
- **Mid-air slam:** growing to Big while airborne starts a slam. Gravity becomes 1.5× Big's (36 m/s²) until landing, and that landing counts as a slam.
- **Falls:** fall speed is capped at 50 m/s.

### 2.2 Interactables

| Object | Rule |
|---|---|
| Pressure plate | Activates when the weight on it reaches its requirement. Player weight is 1/2/3 by size. A crate's weight comes from its mass: ≤15 kg = 1, ≤30 kg = 2, more = 3. Only the player and push crates count; debris doesn't. There are three modes. **Hold** is on only while the weight is there. **Latch** stays on once pressed. **Timed** keeps counting down for `releaseDelay` seconds after the weight leaves (5 s in Section 5, 4.5 s in Section 8). |
| Door | Opens when all its plates are active (or never, if locked). The opening is 2.0 × 2.6 m: Small and Normal fit, Big (4 m) doesn't. It won't close on someone standing in the doorway. A timed door flashes a warning light and shows a countdown bar. |
| Vent | A 0.8 × 0.9 m opening, so only Small fits. |
| Updraft (fan) | Small is lifted to the top of the column. Normal floats up to about 1.2 m. Big isn't lifted. |
| Wind gust | Repeats a cycle of 2.5 s calm, 1 s warning (lights and particles), then a 2 s gust. A gust pushes Small at 10 m/s and Normal at 6 m/s, and doesn't move Big. |
| Cracked floor | Breaks when Big lands on it at 4 m/s or more (a Big jump lands at about 5.5 m/s). Walking onto it or growing on it doesn't break it. |
| Reinforced floor | Breaks only on a slam landing at 12 m/s or more. A plain Big jump or drop doesn't break it. |
| Cracked wall | Breaks when Big runs into it at 3 m/s or more. Big walks at 2.2 m/s, so Big has to sprint. |
| Glass floor | Holds a total weight up to 2 (the player's feet plus any crates). Over 2 for 0.08 s and it shatters, so Small and Normal are safe and Big breaks it. |
| Seesaw | Big (weight 3) landing on the raised end tips it and throws the crate on the other end along a fixed arc to a set spot. The crate stays there as a step. |
| Push crates | Light crate: 1 m, 10 kg, weight 1. Every size can push it. Heavy crate: 1.6 m, 60 kg, weight 3. Only Big can push it. A crate that falls into a pit goes back to its start. |
| Kill zone (pits) | The player respawns at the last checkpoint (cause: "Fell"). Falling below y = −80 anywhere counts the same way. |
| Checkpoint | Walking into it makes it the respawn point. Checkpoints only count going forward. Each one sets the size and facing the player respawns with. |
| Level exit | Walking into it finishes the level. |
| World signs | Text in the level. They only inform the player; they have no rules. |

### 2.3 Checkpoints, respawn and restart

- **Respawn:** the screen fades to black (0.25 s) and shows the cause: "FELL", "ALARM RAN OUT" or "BACK TO CHECKPOINT". Then:
  - every interactable in the checkpoint's section resets to its starting state, so a puzzle can't be left unsolvable;
  - the player is placed at the checkpoint at its size and facing;
  - the camera turns to face the same way;
  - the screen fades back in.
- **Restart from Checkpoint** (R, Select, or the pause menu) does the same thing.
- **Restart Level** (pause menu) reloads the level in the same mode. The run's stats start again from zero.

### 2.4 Finale alarm

- **Countdown:** reaching the Section 8 checkpoint starts a 120 s alarm. Red lights pulse and a countdown is on screen; it flashes in the last 20 s.
- **Timeout:** at 0 the player respawns at the Section 8 checkpoint ("ALARM RAN OUT"), Section 8 resets, and the countdown restarts at 120 s.
- **End:** the alarm stops when the level is finished.

### 2.5 Win condition

Reach the EXIT at the end of Section 8. The player freezes and, after a moment, the victory screen opens.

### 2.6 What the game remembers

- **During a run:** total time, time and split per section, deaths, restarts, failed attempts and size switches. All of it is kept in memory only.
- **Saved to disk:** only the Settings values (volumes, mouse sensitivity, invert Y, fullscreen), in PlayerPrefs.
- **Not saved:** no times, results, completion or unlocks.

---

## 3. Game modes (screens and states)

| Mode | How you get there | What happens | Ways out |
|---|---|---|---|
| **Main Menu** | Starting the game, or "Main Menu" from Pause or Victory | Lab backdrop behind the buttons Story Mode, Time Trial, Settings, Credits, Quit. Cursor shown. | Story Mode → Intro; Time Trial → Time Trial; Settings; Credits; Quit |
| **Intro** (Story only) | Story Mode from the menu | Four lines fade in on a black card: Subject 7 wakes in the Growth Lab after an experimental growth serum, can change size at will, and must escape before lockdown. Time is stopped. | Any key or button skips it → Story |
| **Story** | After the intro | The level, with a small run timer and the section name. Contextual prompts teach each action in Sections 1–3. Adaptive hints appear in Sections 4–7 after repeated failures. | Esc → Pause; death → Respawn; exit → Victory |
| **Time Trial** | Time Trial from the menu or the victory screen | Same level and rules, including the finale alarm. No intro, prompts or hints. A big run timer, a split list and a split pop-up as each section is finished. No best times are saved or compared. | Esc → Pause; death → Respawn; exit → Victory |
| **Pause** | Esc / Start while playing | Time stops, the cursor is freed and the camera stops turning. Buttons: Resume, Restart from Checkpoint, Restart Level, Settings, Main Menu. | Resume or Esc again → back to play (cursor locks again); Settings; Main Menu |
| **Settings** | From the Main Menu or Pause | Master, Music and SFX volume (an AudioMixer with exposed parameters), mouse sensitivity (0.25–3×), invert Y, fullscreen. Changes apply immediately and are saved. | Back / Esc / B → where you came from |
| **Respawn / Fail** | Falling, the alarm running out, or Restart from Checkpoint | Fade out with the cause, section reset, teleport to the checkpoint, camera facing reset, fade in. | Back to play |
| **Victory** | Reaching the EXIT | "ESCAPED", plus this run's total time, deaths and size switches. | Play Again (same mode, no intro), Time Trial, Main Menu |
| **Credits** | From the Main Menu | A list read from `Data/Credits.txt`. | Back / Esc / B → Main Menu |

---

## 4. Level walkthrough: L01 "Escape"

Eight sections run in a straight line. Each section starts with a checkpoint (the respawn size is given in brackets).

| # | Section | What's taught | How it's reused in a new way |
|---|---|---|---|
| 1 | **Wake Up** (Normal) | Move and look (prompt), jump (prompt), sprint (prompt). Gaps of 1.5, 2.5 and 3.0 m (the last one needs a sprint-jump), then a 1 m ledge. | Sprint-jumps come back in the timed-plate dashes (5, 8) and Big's sprint into the cracked wall (7). |
| 2 | **Shrink** (Normal) | Shrink (prompt). A locked door with a vent beside it: only Small fits. An updraft lifts Small up to a 6 m platform. | Vents return in the finale (8). Updrafts return as a launch pad for the slam (4, 8) and as a Small-only exit (6). |
| 3 | **Grow** (Small) | Grow (prompt). A latch plate needs Big. The door behind it is too short for Big, so you shrink to fit. As Big, jump on the cracked floor (prompt) to drop 7 m into Section 4. | Plate weight comes back as crate weight (5, 8). Breaking floors comes back as the slam (4, 8) and breaking glass on purpose (7). |
| 4 | **Mid-air Slam** (Big) | Twist: ride the updraft as Small, drift over the reinforced floor, then grow twice in the air. Growing to Big mid-air is a slam, and only a slam breaks the floor. | Combines the updraft (2) with growing (3) and breaking floors (3). Repeated in the finale (8). Hint: "Grow while you're in the air…" |
| 5 | **Plate and Sprint** (Big) | (a) Timed plate: Big presses it, shrinks right away, and sprints 12 m in 5 s before the door closes. (b) A heavy crate only Big can push goes onto a hold plate, then you shrink to fit the door. | Size is used for weight and speed at the same time. Hints for the timed plate and the heavy crate. |
| 6 | **Wind Gauntlet** (Normal) | Twist: gusts blow Small and Normal off a narrow walkway, but Big holds. In the middle, a 5 m glass strip breaks under Big, so you cross it as Normal between gusts. The exit is an updraft only Small can ride. | Big has been the strong size; here it's also the size that breaks the glass. All three sizes are needed within a few metres. Hint for repeated falls. |
| 7 | **Glass and Seesaw** (Normal) | Cross a glass bridge (not as Big). Land on the seesaw's raised end as Big to throw a crate onto a step. Climb onto the ledge, then grow on the glass on purpose to drop to the lower corridor. Sprint into the cracked wall as Big. | Glass was a hazard; now breaking it is the solution. Hints for the bridge, the seesaw and the glass you're meant to break. |
| 8 | **Alarm Escape** (Normal) | The finale, against a 120 s alarm: vent → updraft → mid-air slam → heavy crate onto a hold plate → timed plate (4.5 s) sprint → wind walkway → EXIT. | Everything from Sections 1–7 again, under time pressure. |

**Teaching prompts (Story Mode):**

- **Where:** Move and Look, Jump and Sprint in Section 1; Shrink in Section 2; Grow and "As BIG, jump on cracked floors" in Section 3.
- **How long:** each prompt stays on screen until the player does that action, then fades.
- **Signs:** the WorldSigns that said the same thing were removed or shortened.

**Adaptive hints (Story Mode, Sections 4–7):** a hint appears once per run, after 2 failures at the same beat. A failure is any of these:

- a death or restart near the beat;
- landing on the reinforced floor without breaking it;
- the timed plate running out before you got through its door;
- landing on the seesaw without launching the crate.
