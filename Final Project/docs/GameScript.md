# Growth Spurt: Game Script

The facts below come from the shipped implementation (branch `p4/s5-alarms`): the scripts in `Assets/_Project/Scripts`, the size profiles in `Data/SizeProfiles`, the Story level built by `Level01Builder`, `FlowBuilder` and `FinalPolishBuilder`, and the three Time Trial alarm levels built by `AlarmLevelsBuilder`. Numbers are the defaults the game ships with. Places that need the designer's own reasoning or data are marked **TODO(Carson)**.

**Contents:**

1. Controls
2. Rules
3. Game modes
4. Level walkthroughs
5. Mechanics (*The Art of Game Design*)
6. Balance lenses
7. Iterations and playtesting
8. Credits and copyright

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

### 2.4 Alarms

**Story finale (L01):**

- **Countdown:** reaching the Section 8 checkpoint starts a 120 s alarm. Red lights pulse and a countdown is on screen; it flashes in the last 20 s.
- **Timeout:** at 0 the player respawns at the Section 8 checkpoint ("ALARM RAN OUT"), Section 8 resets, and the countdown restarts at 120 s.
- **End:** the alarm stops when the level is finished.

**Time Trial alarm levels (Alarm 1–3):** the alarm runs for the whole level, with the same rule applied per checkpoint.

- **Countdown:** every checkpoint starts its own countdown (25–55 s, shown in section 4.2). It flashes in the last 10 s.
- **Next checkpoint:** reaching it starts a fresh countdown for the next section.
- **Timeout:** at 0 the player respawns at the current checkpoint ("ALARM RAN OUT"), that section resets, and its countdown starts again.
- **Falls and restarts:** a fall or Restart from Checkpoint also restarts the section's countdown. The run timer keeps counting, so every failure still costs time.
- **Atmosphere:** the siren, the finale music and the rotating red lights run from the first second.
- **End:** the alarm stops at the exit.

### 2.5 Win condition

Reach the EXIT: at the end of Section 8 in Story, or at the end of the last section in an alarm level. The player freezes and, after a moment, the victory screen opens.

### 2.6 What the game remembers

- **During a run:** total time, time and split per section, deaths, restarts, failed attempts and size switches. All of it is kept in memory only.
- **Saved to disk:** only the Settings values (volumes, mouse sensitivity, invert Y, fullscreen), in PlayerPrefs.
- **Not saved:** no times, results, completion or unlocks.

### 2.7 Feedback

All sound goes through the AudioMixer (Master > Music, SFX), so the Settings sliders control everything.

| Event | Sound | Visual |
|---|---|---|
| Footsteps / landing | footsteps pitched by size (Small high, Big deep); landing thud scales with impact | Big landing: dust ring and camera shake; a slam doubles both |
| Grow / shrink | rising / falling whoosh | squash and stretch on the robot, cyan flash, glowing motes, short camera FOV pulse |
| Refused grow | buzz | size icons flash red and shake |
| Plate | click on press, softer click on release | plate top presses down; colour shows idle / too light / active |
| Door | open / close hiss; ticking while a timed door counts down (faster in the last 1.5 s) | panel slides with easing; status light (red / green / flashing amber) and countdown bar |
| Fan (updraft) | 3D hum loop; whoosh when it starts lifting you | blades spin faster while lifting; rising particles |
| Wind | warning beeps, then a gust whoosh | warning lights flash, then wind streaks |
| Cracked / reinforced floor, cracked wall | crunch (and a low boom for a slam) | debris, chips and a dust ring |
| Glass | shatter | blue shard burst and falling pieces |
| Seesaw / crate | thunk on tip, metal thud when the crate lands; scrape loop while a crate slides | crate flies on an arc; dust ring on landing |
| Checkpoint | chime | pad and beacon flare up with a glow burst |
| Respawn | "materialize" sweep | fade to black with the cause ("FELL", "ALARM RAN OUT") |
| Finale | siren loop and finale music | red rotating beacons, red light strips, pulsing countdown |
| Victory | music out, jingle | white flash and confetti, then the stats |
| Menus | hover and click | selected button highlighted for keyboard / gamepad |

---

## 3. Game modes (screens and states)

| Mode | How you get there | What happens | Ways out |
|---|---|---|---|
| **Main Menu** | Starting the game, or "Main Menu" from Pause or Victory | Title, then the buttons Story Mode, Time Trial, Settings, Credits and Quit. Behind them is a lab where the K-7 robot cycles Small → Normal → Big on a pedestal. The menu music plays and the cursor is shown. | Story Mode → Intro; Time Trial → Level Select; Settings; Credits; Quit |
| **Intro** (Story only) | Story Mode from the menu | Four lines fade in on a black card. Test robot Unit K-7 powers up in Test Bay 7 with an experimental size-shift core, can change size at will, and must escape before the lab's lockdown seals the doors. Time is stopped. | Any key or button skips it → Story |
| **Story** | After the intro | The level, with a small run timer and the section name. Contextual prompts teach each action in Sections 1–3. Adaptive hints appear in Sections 4–7 after repeated failures. | Esc → Pause; death → Respawn; exit → Victory |
| **Level Select** (Time Trial) | Time Trial on the menu, Time Trial on the Story victory screen, or Level Select after Alarm 3 | Three buttons: Alarm 1 LOCKDOWN (easy), Alarm 2 CONTAINMENT BREACH (medium), Alarm 3 MELTDOWN (hard), each with a one-line description. All three can be picked from the start: nothing is saved, so nothing is locked. | An alarm → Time Trial; Back / Esc / B → Main Menu |
| **Time Trial** | An alarm from the Level Select, or Next Alarm on the victory screen | One of the three alarm levels (section 4.2). The alarm countdown runs from the first second and restarts at each checkpoint (section 2.4). The level's name shows at the start. No intro, prompts, hints or teaching signs; only sector signs. A big run timer, a split list and a split pop-up as each section is finished. No best times are saved or compared. | Esc → Pause; death → Respawn; exit → Victory |
| **Pause** | Esc / Start while playing | Time stops, the cursor is freed and the camera stops turning. Buttons: Resume, Restart from Checkpoint, Restart Level, Settings, Main Menu. | Resume or Esc again → back to play (cursor locks again); Settings; Main Menu |
| **Settings** | From the Main Menu or Pause | Master, Music and SFX volume (an AudioMixer with exposed parameters), mouse sensitivity (0.25–3×), invert Y, fullscreen. Changes apply immediately and are saved. | Back / Esc / B → where you came from |
| **Respawn / Fail** | Falling, the alarm running out, or Restart from Checkpoint | Fade out with the cause, section reset, teleport to the checkpoint, camera facing reset, fade in. | Back to play |
| **Victory** | Reaching the EXIT | "ESCAPED" in Story, or "CLEARED · ALARM n" in Time Trial, plus this run's total time, deaths and size switches. | Play Again (same level, no intro); the middle button: Time Trial (from Story, opens the Level Select), Next Alarm (from Alarm 1 and 2), Level Select (from Alarm 3); Main Menu |
| **Credits** | From the Main Menu | A scrollable list (Up/Down, stick or mouse wheel) read from `Data/Credits.txt`: every third-party asset with author, URL and license. | Back / Esc / B → Main Menu |
| **Scene transitions** | Any change between menu and level | Fade to black, the next scene loads in the background ("LOADING" shows if it takes a moment), then fade in. The music crossfades: menu → level → finale in Story, menu → alarm music in Time Trial. | Automatic |

---

## 4. Level walkthroughs

### 4.1 Story: L01 "Escape"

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

### 4.2 Time Trial: the alarm levels

Three short levels for players who finished Story. All three are available from the start. Each is a row of sections, each section starts with a checkpoint, and each checkpoint starts its own alarm countdown (section 2.4).

- **What's reused:** every beat is built from the same pieces as L01, with the same measurements L01 proved: gap widths, updraft heights, plate-to-door spacing, wind timing.
- **What changes:** the numbers get tighter from Alarm 1 to Alarm 3 (wider gaps, shorter timed doors and wind windows, less time on the alarm), and several beats come back to back without a checkpoint between them.
- **Play time:** a scripted bot that never makes a mistake finishes Alarm 1 in about 66 s, Alarm 2 in 88 s and Alarm 3 in 95 s. A person who knows the sizes should take roughly 1.5× that, about 100 / 130 / 145 s. TODO(Carson): replace with playtest times.

**Alarm 1 · LOCKDOWN (easy).** One idea per section, roomy clocks (about 2.5× the bot's time).

| # | Section (respawn size) | Beats | Alarm |
|---|---|---|---|
| 1 | Breakout (Normal) | sprint gaps of 2.2 and 2.8 m → vent (Small) → updraft to a 6 m platform | 35 s |
| 2 | Heavy Door (Normal) | latch plate (Big) → 2.6 m door (shrink to fit) → Big jump through a cracked floor, 7 m drop | 40 s |
| 3 | Timed Run (Big) | timed plate, 6 s to sprint 12 m through the door | 25 s |
| 4 | Breeze (Big) | wind walkway with 3 m of glass: 3 s calm + 1 s warning to cross as Normal | 45 s |
| 5 | Way Out (Normal) | 8 m glass bridge (not Big) → Big sprint through a cracked wall → EXIT | 25 s |

**Alarm 2 · CONTAINMENT BREACH (medium).** The L01 twists back to back, about 2× the bot's time.

| # | Section (respawn size) | Beats | Alarm |
|---|---|---|---|
| 1 | Slam Shaft (Normal) | vent (Small) → updraft → mid-air double grow to slam the reinforced floor, 7 m drop | 30 s |
| 2 | Crate Lock (Big) | push the heavy crate onto the hold plate, shrink through the side door → timed plate, 4.8 s for 13 m | 55 s |
| 3 | Crosswind (Big) | wind walkway with 5 m of glass: 2.5 s calm + 1 s warning | 40 s |
| 4 | Seesaw Escape (Normal) | Big launches the crate with the seesaw, climb the 2 m ledge on it → grow on the glass on purpose, 6 m drop → Big sprint through a cracked wall → EXIT | 50 s |

**Alarm 3 · MELTDOWN (hard).** Harder through tighter numbers rather than length, about 1.7× the bot's time.

| # | Section (respawn size) | Beats | Alarm |
|---|---|---|---|
| 1 | Sprint Line (Normal) | sprint gaps of 3.0, 3.3 and 3.5 m → 1 m ledge → shrink, updraft and mid-air slam, 7 m drop | 35 s |
| 2 | Gale (Big) | wind walkway with 6 m of glass: 2.2 s calm + 1 s warning | 35 s |
| 3 | Lock and Run (Big) | heavy crate onto the hold plate → one timed plate opens two doors, 5.2 s for 17 m | 50 s |
| 4 | Final Breach (Normal) | seesaw climb → break the glass on purpose → cracked wall → EXIT | 45 s |

**How difficulty rises:**

| | Alarm 1 | Alarm 2 | Alarm 3 |
|---|---|---|---|
| Longest gap | 2.8 m | none | 3.5 m (sprint clears ~4.3 m) |
| Timed door: spare time for the bot | 3.1 s (6 s for 12 m) | 1.7 s (4.8 s for 13 m) | 1.4 s (5.2 s for 17 m, two doors) |
| Glass under wind: spare window for the bot | 2.2 s (3 m glass) | 1.4 s (5 m) | 0.9 s (6 m) |
| Alarm vs bot time | ~2.5× | ~2× | ~1.7× |
| Beats per checkpoint | 1–3 | 2–3 | 2–3, the hardest ones paired |

---

## 5. Mechanics (*The Art of Game Design*, Schell)

| Mechanic | In Growth Spurt |
|---|---|
| **Space** | Story: a linear 3D facility of 8 rooms in a row (about 340 m long). Time Trial: three shorter facilities of 4–5 rooms each, built from the same pieces. Rooms are 8 m wide with 10–17 m walls and open tops. Space is nested: vents (0.9 m), doors (2.6 m) and glass strips are spaces only some sizes may use. Vertical space matters: updraft columns, a 6 m upper platform, 7 m drops through floors, and a lower corridor under glass. |
| **Time** | Real-time and continuous. In Story, time pressure is used sparingly, in three places: two timed plates (5 s and 4.5 s), a wind cycle (2.5 s calm, 1 s warning, 2 s gust) and the 120 s finale alarm. Everywhere else the player can think as long as they like. In Time Trial, time is the whole point: a countdown per checkpoint (25–55 s), tighter timed doors and wind windows, and the total time as the score. Pause stops time. |
| **Objects, attributes and states** | **Player:** size (Small / Normal / Big), which sets height, speed, jump, gravity, weight and push strength; state grounded / airborne / slamming. **Plate:** required weight, mode (hold / latch / timed), state idle / too light / active / counting down. **Door:** open / closed / locked. **Floor:** intact / broken. **Glass:** holding / broken. **Wind:** calm / warning / gust. **Updraft:** on / off. **Crate:** mass (10 / 60 kg) and position. **Checkpoint:** inactive / active. **Alarm:** time left. |
| **Actions** | Operative actions are move, look, jump, sprint, grow, shrink and restart. Resultant actions come from combining them: press a plate with your weight, push a crate onto a plate, ride an updraft, slam (grow in mid-air), anchor against wind, break glass on purpose, launch a crate with the seesaw, sprint through a closing door. |
| **Rules** | Every rule is a size threshold (section 2.2): doors 2.6 m, vents 0.9 m, plate weight, glass ≤ 2, cracked floor ≥ 4 m/s as Big, reinforced floor slam ≥ 12 m/s, cracked wall ≥ 3 m/s as Big, wind push per size, updraft lift per size. Meta rules: checkpoints reset their room; Restart is always available; the goal is to reach the EXIT. |
| **Skill** | Mostly mental: read the room, pick the size, sequence the size changes. Some physical skill: sprint-jumps, the timed dashes, mid-air double grow, crossing glass between gusts. The finale tests both under time pressure. |
| **Chance** | **Minimal on purpose.** Puzzles are deterministic. The seesaw throws the crate on a fixed arc to a fixed spot, the wind follows a fixed cycle, and plates use exact weights. Only cosmetic things are random: debris, particles and sound pitch. A puzzle game teaching trade-off thinking needs the player to trust that the same action always gives the same result. A failure should mean "wrong size or timing", never "bad luck". TODO(Carson): add your own reasoning. |

---

## 6. Balance lenses

The lens questions are paraphrased from Jesse Schell, *The Art of Game Design* (Lens of Challenge; Lens of Head and Hands). TODO(Carson): check the wording against your edition of the book.

### 6.1 Lens of Challenge

**What are the challenges in my game?**
Each room poses one size question, and later rooms chain several. Concretely:

- fit through a vent;
- carry enough weight to a plate, and get past a door that's too short for that weight;
- break a floor;
- slam through a reinforced floor in mid-air;
- beat a timed door;
- push a 60 kg crate onto a plate;
- hold position in wind but not on glass;
- launch a crate with the seesaw;
- break glass on purpose;
- do it all against a 120 s alarm.

**Are they too easy, too hard, or just right? Can they accommodate a range of skill levels?**
- **The data so far:** the scripted bot finishes in about 185 s, and human runs are expected at 5–10 minutes.
- **Helps for weaker players:**
  - adaptive hints appear after 2 failures at the same beat (sections 4–7);
  - checkpoints are at every room and reset the puzzle;
  - Restart is always one key away.
- **For stronger players:** Time Trial is three alarm levels (easy, medium, hard) with no help, a countdown per checkpoint and live splits (section 4.2).
- **To fill in:** TODO(Carson): add playtest evidence (time per section, deaths, where people got stuck) from `iteration-log.md`.

**How does the challenge increase as the player succeeds?**
- **Sections 1–3** teach one verb each, with no fail state except falling into pits.
- **Sections 4–7** are twists. Each takes a taught verb and uses it in a new way: a mid-air grow becomes a slam, Big becomes the size that breaks glass, and breaking things becomes the solution.
- **Section 8** repeats the hardest beats back to back under a 120 s alarm.
- **After Story,** the Time Trial alarm levels raise it again in three steps: each step tightens the gaps, timed doors, wind windows and alarm clocks (table in section 4.2).

**Is there enough variety?**
Eleven interactable types; each section's main beat is different; size use varies within a room (Section 6 needs Big, then Normal, then Small within about 30 m).

**What is the maximum challenge?**
In Time Trial it's Alarm 3, MELTDOWN: 3.5 m sprint gaps straight into a mid-air slam, 6 m of glass in a 3.2 s wind window, one 5.2 s timed plate for two doors 17 m away, and alarm clocks only about 1.7× what a perfect bot needs.

In Story it's the finale:

- sequence: vent → updraft → mid-air slam → heavy crate onto a plate → timed sprint (4.5 s) → wind walkway;
- time limit: about 120 s of alarm (the bot finished with 73 s left).

TODO(Carson): your judgement on whether this peak is right for your target player.

### 6.2 Lens of Head and Hands

**Do players want a game of mostly physical challenge, mostly mental challenge, or a balance?**
- **Design intent:** mostly head with some hands. Most of the difficulty is choosing the right size; dexterity is only needed in a few spots.
- **Head:**
  - S3: realizing Big is needed for the plate but can't fit the door;
  - S4: the mid-air grow;
  - S7: breaking the glass on purpose.
- **Hands:**
  - S1: sprint-jump gaps;
  - S5 and S8: timed doors;
  - S6: crossing glass between gusts;
  - S4: timing the grow over the floor.
- TODO(Carson): your target player's preference.

**Should I add more of one or the other?**
TODO(Carson): answer from playtest data. Candidates in the current build: widen or narrow the timed windows (5 s / 4.5 s), and change the hint threshold (2 failures).

**Can I give players a choice of how much head or hands they use?**
- **Story:** thinking-first. There are prompts and hints, no time pressure until the finale, and checkpoints everywhere.
- **Time Trial:** three alarm levels that turn the same rules into an execution challenge. The puzzles are ones Story already taught, so the challenge is in doing them quickly and cleanly under a countdown.
- **Wind room:** within Story, players can solve it by timing (cross between gusts) or by planning (stay Big, shrink only on the glass).

**Are there purely physical or purely mental moments?**
- **Purely physical:** the S1 gaps.
- **Purely mental:** the S3 door ("too big? shrink") and the S7 glass ("sometimes Big is the answer").
- **Both:** S4 and the finale need both at once.

---

## 7. Iterations and playtesting

Each playtest round is tagged in git, and every change made because of it is logged in [`iteration-log.md`](iteration-log.md), with the raw notes in [`playtests/`](playtests/).

| Round | Build (git tag) | Testers | Key findings | Changes made | Log |
|---|---|---|---|---|---|
| 1 | TODO(Carson) | TODO(Carson) | TODO(Carson) | TODO(Carson) | [round1.md](playtests/round1.md) |
| 2 | TODO(Carson) | TODO(Carson) | TODO(Carson) | TODO(Carson) | [round2.md](playtests/round2.md) |

Branches and tags so far (from git): `p4/s1-player`, `p4/s2-level`, `p4/s3-flow`, `p4/s4-final`, `p4/s5-alarms`; tags: TODO(Carson) (`git tag -l`).

---

## 8. Credits and copyright

Every asset that wasn't made for this game is listed with author, URL and license in `Assets/_Project/Data/Credits.txt`, which is shown on the in-game Credits screen. The license files are kept next to the assets (`Audio/ThirdParty/*/License.txt`, `Audio/Music/LICENSES.txt`, `Art/Fonts/Kenney_Fonts/License.txt`).

| Asset | Author | License | Source |
|---|---|---|---|
| Starter Assets: Third Person (robot character, animations, controller) | Unity Technologies | Standard Unity Asset Store EULA | Unity Asset Store |
| Impact Sounds, Sci-Fi Sounds, Interface Sounds, UI Audio | Kenney | CC0 1.0 | kenney.nl/assets |
| Kenney Future, Kenney Future Narrow (fonts) | Kenney | CC0 1.0 | kenney.nl/assets/kenney-fonts |
| "Loading Screen Loop" (menu music) | HaelDB | CC0 1.0 | opengameart.org/content/loading-screen-loop |
| "Net Infiltration" (level music) | vitalezzz | CC0 1.0 | opengameart.org/content/net-infiltration |
| "Brute Force" (finale music) | vitalezzz | CC0 1.0 | opengameart.org/content/brute-force |
| Liberation Sans (TextMesh Pro default font, fallback) | Red Hat / Ascender | SIL OFL 1.1 | TextMesh Pro package |

**Made for this game:**

- **Synthesized sound effects:** size whooshes, fan hum, wind, siren, scrape, chimes, jingle, tick and respawn.
- **Textures:** lab panels, floor tiles, steel plate and hazard stripes.
- **UI art:** button sprite, size icons and game icon.

All are generated by `Tools/generate_s4_assets.py`. No copyrighted characters, music or art from other games are used.
