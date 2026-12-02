using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrowthSpurt.EditorTools
{
    /// <summary>
    /// Section 5: the Time Trial alarm levels.
    /// Tools > Growth Spurt > S5: Build Time Trial Alarm Levels generates L02_Alarm1, L03_Alarm2 and L04_Alarm3
    /// (whole scenes, rebuilt from code on every run), adds the level select to MainMenu (targeted edit), and
    /// puts the three scenes in Build Settings after L01. L01_Escape is never opened or changed.
    ///
    /// A level is a row of sections along +Z. Each section is a checkpoint pad followed by "beats": short, self-contained
    /// pieces of course built in their own local frame (x across -4..4, y up from the entry floor, z forward) that
    /// report where their exit floor is, so the next beat starts there. Every beat is a child object named
    /// "B{n}_{Type}" under its section (tests find them by name). Beats reuse the measurements proven in L01
    /// (gap widths, updraft heights, plate and door spacing, wind timing), with tighter numbers in later alarms.
    ///
    /// Size facts: Normal 1.8 m tall, jump 1.2 m, sprint 5.3 m/s (clears ~4.3 m gaps); Small 0.72 m, jump 0.7 m;
    /// Big ~4 m, jump 1.0 m. Doors are 2.6 m (no Big), vents 0.9 m (Small only).
    /// </summary>
    public static class AlarmLevelsBuilder
    {
        public static readonly string[] ScenePaths =
            GameSession.AlarmLevels.Select(a => $"{GrowthSpurtSetup.ScenesDir}/{a.Scene}.unity").ToArray();

        private const string MeshesDir = "Assets/_Project/Art/Meshes";
        private const float HW = 4f;     // corridor half width
        private const float WallT = 0.5f;

        // =====================================================================
        // Menu items
        // =====================================================================

        [MenuItem("Tools/Growth Spurt/S5: Build Time Trial Alarm Levels (L02-L04, level select)", priority = 50)]
        public static void BuildAllMenu()
        {
            if (!GrowthSpurtSetup.EnsureTmpResources()) return;
            if (!File.Exists(FlowBuilder.GameUiPrefabPath) || !File.Exists(GrowthSpurtSetup.PlayerPrefabPath))
            {
                EditorUtility.DisplayDialog("Run the S3 and S4 menus first",
                    "The alarm levels use the player, HUD and game UI prefabs from S3/S4. Run Tools > Growth Spurt > " +
                    "S4: Final Polish first, then run this again.", "OK");
                return;
            }
            if (ScenePaths.Any(File.Exists) &&
                !EditorUtility.DisplayDialog("Rebuild the alarm levels?",
                    "L02_Alarm1, L03_Alarm2 and L04_Alarm3 are generated from code and will be rebuilt. Hand edits in " +
                    "those three scenes would be lost.\n\nL01_Escape is not touched. MainMenu only gets its level select " +
                    "panel (re)made.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
        }

        [MenuItem("Tools/Growth Spurt/S5: Add Level Select to MainMenu", priority = 51)]
        public static void AddLevelSelectMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddLevelSelectToMainMenu();
        }

        // -executeMethod entry point
        public static void BuildAllBatch()
        {
            if (!GrowthSpurtSetup.EnsureTmpResources()) { EditorApplication.Exit(2); return; }
            BuildAll();
        }

        public static void BuildAll()
        {
            // The level UI prefab (as S3/S4 build it): the victory screen's middle button is now "Next"
            // (Time Trial / Next Alarm / Level Select). L01's instance of the prefab picks it up; the scene file isn't touched.
            FlowBuilder.BuildGameUiPrefab();
            var levels = Levels();
            for (int i = 0; i < levels.Count; i++) BuildLevel(levels[i], ScenePaths[i]);
            AddLevelSelectToMainMenu();
            FlowBuilder.SetBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Growth Spurt] S5: alarm levels built (" + string.Join(", ", GameSession.AlarmLevels.Select(a => a.Scene)) +
                      "), level select added to MainMenu, Build Settings updated.");
        }

        // =====================================================================
        // The three levels
        // =====================================================================

        private class SectionDef
        {
            public string Name;
            public PlayerSize Spawn = PlayerSize.Normal;
            /// <summary>Alarm seconds from this section's checkpoint to the next checkpoint (or the exit).</summary>
            public float Seconds;
            public string Monitor;
            public List<Func<Kit, Vector2>> Beats = new List<Func<Kit, Vector2>>();
        }

        private class LevelDef
        {
            public int Number;
            public Color Sun, Fog, AmbientSky;
            public List<SectionDef> Sections = new List<SectionDef>();
        }

        private static SectionDef Sec(string name, PlayerSize spawn, float seconds, string monitor, params Func<Kit, Vector2>[] beats) =>
            new SectionDef { Name = name, Spawn = spawn, Seconds = seconds, Monitor = monitor, Beats = beats.ToList() };

        // TODO(Carson): the alarm seconds per section are the scripted bot's section times (headless test, S5) times a
        // margin, rounded to 5 s: about 2.5x in Alarm 1, 2x in Alarm 2 and 1.7x in Alarm 3. Bot routes: Alarm 1 66 s,
        // Alarm 2 88 s, Alarm 3 95 s. Tune the seconds (and the timed-door / wind numbers) after people play.
        private static List<LevelDef> Levels() => new List<LevelDef>
        {
            // ALARM 1 · LOCKDOWN (easy): one idea per section, roomy clocks, generous timed door.
            new LevelDef
            {
                Number = 1,
                Sun = new Color(0.88f, 0.93f, 1f), Fog = new Color(0.08f, 0.1f, 0.14f), AmbientSky = new Color(0.55f, 0.62f, 0.75f),
                Sections =
                {
                    Sec("Breakout", PlayerSize.Normal, 35f, "BAY DOORS\n<size=60%>SEALING</size>",
                        k => Gaps(k, false, 2.2f, 2.8f), Vent, k => UpdraftUp(k, 6f)),
                    Sec("Heavy Door", PlayerSize.Normal, 40f, "LATCH PLATE\n<size=60%>BIG UNIT ONLY</size>",
                        LatchDrop),
                    Sec("Timed Run", PlayerSize.Big, 25f, "TIMED DOOR\n<size=60%>6 s HOLD</size>",
                        k => TimedDoor(k, 6f, 12f, false)),
                    Sec("Breeze", PlayerSize.Big, 45f, "WIND TUNNEL\n<size=60%>GUSTS EVERY 6 s</size>",
                        k => Wind(k, 3f, 3f)),
                    Sec("Way Out", PlayerSize.Normal, 25f, "EXIT ROUTE\n<size=60%>OPEN</size>",
                        k => GlassBridge(k, 8f), BigWall, Exit),
                },
            },
            // ALARM 2 · CONTAINMENT BREACH (medium): the L01 twists back to back, tighter timed door.
            new LevelDef
            {
                Number = 2,
                Sun = new Color(1f, 0.9f, 0.82f), Fog = new Color(0.11f, 0.08f, 0.09f), AmbientSky = new Color(0.62f, 0.56f, 0.6f),
                Sections =
                {
                    Sec("Slam Shaft", PlayerSize.Normal, 30f, "SHAFT 2\n<size=60%>REINFORCED</size>",
                        Vent, SlamDrop),
                    Sec("Crate Lock", PlayerSize.Big, 55f, "CRATE LOCK\n<size=60%>HOLD + TIMED</size>",
                        CrateHold, k => TimedDoor(k, 4.8f, 13f, false)),
                    Sec("Crosswind", PlayerSize.Big, 40f, "WIND TUNNEL\n<size=60%>GUSTS EVERY 5.5 s</size>",
                        k => Wind(k, 5f, 2.5f)),
                    Sec("Seesaw Escape", PlayerSize.Normal, 50f, "SEESAW RIG\n<size=60%>LAUNCH READY</size>",
                        SeesawClimb, GlassDropWall, Exit),
                },
            },
            // ALARM 3 · MELTDOWN (hard): longer gaps straight into the slam, longer glass in faster wind,
            // one timed plate for two doors, and the tightest clocks. Harder through tighter numbers, not length.
            new LevelDef
            {
                Number = 3,
                Sun = new Color(1f, 0.78f, 0.72f), Fog = new Color(0.14f, 0.06f, 0.06f), AmbientSky = new Color(0.68f, 0.5f, 0.5f),
                Sections =
                {
                    Sec("Sprint Line", PlayerSize.Normal, 35f, "<color=#FF5A4A>CORE TEMP</color>\n<size=60%>CRITICAL</size>",
                        k => Gaps(k, true, 3.0f, 3.3f, 3.5f), SlamDrop),
                    Sec("Gale", PlayerSize.Big, 35f, "WIND TUNNEL\n<size=60%>GUSTS EVERY 5.2 s</size>",
                        k => Wind(k, 6f, 2.2f)),
                    Sec("Lock and Run", PlayerSize.Big, 50f, "DOUBLE DOOR\n<size=60%>ONE PLATE</size>",
                        CrateHold, k => TimedDoor(k, 5.2f, 10f, true)),
                    Sec("Final Breach", PlayerSize.Normal, 45f, "<color=#FF5A4A>MELTDOWN</color>\n<size=60%>EVACUATE NOW</size>",
                        SeesawClimb, GlassDropWall, Exit),
                },
            },
        };

        // =====================================================================
        // Kit: places boxes and prefabs inside the beat being built
        // =====================================================================

        private class Kit
        {
            public readonly LevelSection Section;
            public readonly Transform SectionRoot;
            public Transform Beat;                 // current beat root
            public Vector3 Origin;                 // current beat origin, section-local
            public readonly List<Light> AlarmLights;
            public readonly List<Renderer> Beacons;
            public readonly List<(Transform beat, float z0, float z1, float floor, float top)> Rooms = new List<(Transform, float, float, float, float)>();
            private int _n, _beats;

            public Kit(Transform level, int index, string name, Vector3 worldOrigin, List<Light> alarmLights, List<Renderer> beacons)
            {
                var go = new GameObject($"S{index}_{name.Replace(' ', '_')}");
                go.transform.SetParent(level, false);
                go.transform.localPosition = worldOrigin;
                SectionRoot = go.transform;
                Section = go.AddComponent<LevelSection>();
                Section.index = index;
                Section.displayName = name;
                AlarmLights = alarmLights;
                Beacons = beacons;
            }

            public void BeginBeat(string type)
            {
                var go = new GameObject($"B{++_beats}_{type}");
                go.transform.SetParent(SectionRoot, false);
                go.transform.localPosition = Origin;
                Beat = go.transform;
            }

            public GameObject Box(string name, Vector3 min, Vector3 max, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"{name}_{_n++}";
                go.transform.SetParent(Beat, false);
                go.transform.localPosition = (min + max) * 0.5f;
                go.transform.localScale = max - min;
                go.GetComponent<Renderer>().sharedMaterial = mat;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
                                                           StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                return go;
            }

            public void Floor(float z0, float z1, float top = 0f, float thick = 1f, Material mat = null) =>
                Box("Floor", new Vector3(-HW, top - thick, z0), new Vector3(HW, top, z1), mat ?? GSMaterials.LabFloor);

            public void Wall(string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
                Box(name, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), GSMaterials.LabWall);

            public void CrossWall(string name, float y0, float y1, float z0, float z1) =>
                Wall(name, -HW - WallT, HW + WallT, y0, y1, z0, z1);

            /// <summary>Side walls for this beat, and the room the dressing pass lights (floor at y 0 unless given).</summary>
            public void Room(float z0, float z1, float y0, float y1, float floorY = 0f)
            {
                Wall("WallLeft", -HW - WallT, -HW, y0, y1, z0, z1);
                Wall("WallRight", HW, HW + WallT, y0, y1, z0, z1);
                Rooms.Add((Beat, z0, z1, floorY, y1));
            }

            public void Pit(float z0, float z1, float depth, float x0 = -HW, float x1 = HW)
            {
                Box("PitFloor", new Vector3(x0, -depth - 0.5f, z0), new Vector3(x1, -depth, z1), GSMaterials.Pit);
                var k = Place<KillZone>("GS_KillZone", new Vector3((x0 + x1) * 0.5f, (-depth + 1f - 2.5f) * 0.5f, (z0 + z1) * 0.5f));
                k.size = new Vector3(x1 - x0, depth - 3.5f, z1 - z0);
            }

            public T Place<T>(string prefabName, Vector3 localPos, float yaw = 0f) where T : Component
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractablePrefabs.PathOf(prefabName));
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, Beat);
                go.transform.localPosition = localPos;
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                return go.GetComponent<T>();
            }

            public PressurePlate Plate(Vector3 pos, Vector2 size, int weight, PressurePlate.Mode mode, float delay = 4f)
            {
                var p = Place<PressurePlate>("GS_PressurePlate", pos);
                p.size = size;
                p.requiredWeight = weight;
                p.mode = mode;
                p.releaseDelay = delay;
                p.Layout();
                return p;
            }

            public Door Door(Vector3 pos, float wallWidth, float wallHeight, params PressurePlate[] plates)
            {
                var d = Place<Door>("GS_Door", pos);
                d.wallWidth = wallWidth;
                d.wallHeight = wallHeight;
                d.thickness = 1.5f;
                d.openingWidth = 2f;
                d.openingHeight = 2.6f;
                d.plates = plates.ToList();
                d.Layout();
                return d;
            }

            public Updraft Updraft(Vector3 pos, float height)
            {
                var u = Place<Updraft>("GS_Updraft", pos);
                u.footprint = new Vector2(2.5f, 2.5f);
                u.height = height;
                u.Layout();
                return u;
            }

            public T Slab<T>(string prefab, Vector3 pos, Vector2 size) where T : BreakableSlab
            {
                var s = Place<T>(prefab, pos);
                s.size = size;
                s.Layout();
                return s;
            }

            public CrackedWall CrackedWall(Vector3 pos)
            {
                var w = Place<CrackedWall>("GS_CrackedWall", pos);
                w.size = new Vector3(8f, 6f, 0.8f);
                w.Layout();
                return w;
            }

            /// <summary>A red alarm light (turned into a rotating spotlight at runtime) with a beacon on each wall.</summary>
            public void AlarmLight(Vector3 pos)
            {
                var l = new GameObject("AlarmLight").AddComponent<Light>();
                l.transform.SetParent(Beat, false);
                l.transform.localPosition = pos;
                l.type = LightType.Point;
                l.color = new Color(1f, 0.15f, 0.1f);
                l.range = 18f;
                l.intensity = 5f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                AlarmLights.Add(l);
                foreach (float x in new[] { -HW + 0.06f, HW - 0.06f })
                {
                    var b = Box("AlarmBeacon", new Vector3(x - 0.1f, pos.y - 0.25f, pos.z - 0.4f), new Vector3(x + 0.1f, pos.y + 0.25f, pos.z + 0.4f), GSMaterials.Light);
                    Object.DestroyImmediate(b.GetComponent<Collider>());
                    GameObjectUtility.SetStaticEditorFlags(b, 0);
                    Beacons.Add(b.GetComponent<Renderer>());
                }
            }

            /// <summary>A plain warm lamp (lower corridors the room dressing doesn't reach).</summary>
            public void Lamp(Vector3 pos)
            {
                var l = new GameObject("Lamp").AddComponent<Light>();
                l.transform.SetParent(Beat, false);
                l.transform.localPosition = pos;
                l.type = LightType.Point;
                l.color = new Color(1f, 0.62f, 0.5f);
                l.range = 14f;
                l.intensity = 2.2f;
                l.shadows = LightShadows.None;
            }
        }

        // =====================================================================
        // Beats. Each builds in its own frame and returns (exit floor y, exit z).
        // =====================================================================

        /// <summary>Checkpoint pad at the start of every section (5 m). The first one has a back wall.</summary>
        private static Checkpoint Pad(Kit k, int order, PlayerSize size, bool first)
        {
            k.BeginBeat("Pad");
            float z0 = first ? -4f : 0f;
            k.Floor(z0, 5f);
            if (first) k.CrossWall("BackWall", -1f, 12f, z0 - WallT, z0);
            k.Room(first ? z0 - WallT : 0f, 5f, -1f, 12f);
            var cp = k.Place<Checkpoint>("GS_Checkpoint", new Vector3(0f, 0f, 2f));
            cp.gameObject.name = $"Checkpoint_{order}";
            cp.order = order;
            cp.spawnSize = size;
            cp.section = k.Section;
            cp.Layout();
            return cp;
        }

        /// <summary>Sprint gaps over a 7 m pit (walking clears ~2.2 m, sprinting ~4.3 m); optional 1 m ledge at the end.</summary>
        private static Vector2 Gaps(Kit k, bool ledge, params float[] gaps)
        {
            k.BeginBeat("Gaps");
            float z = 5f;
            k.Floor(0f, z);
            foreach (float g in gaps)
            {
                z += g;
                k.Floor(z, z + 4.5f);
                z += 4.5f;
            }
            k.Pit(5f, z - 4.5f, 7f);
            float exitY = 0f;
            if (ledge)
            {
                k.Box("Ledge", new Vector3(-HW, -1f, z), new Vector3(HW, 1f, z + 5f), GSMaterials.Platform);
                z += 5f;
                exitY = 1f;
            }
            k.Room(0f, z, -8f, 12f);
            return new Vector2(exitY, z);
        }

        /// <summary>A full-width wall with a vent (Small only) in the middle.</summary>
        private static Vector2 Vent(Kit k)
        {
            k.BeginBeat("Vent");
            k.Floor(0f, 9f);
            var v = k.Place<Vent>("GS_Vent", new Vector3(0f, 0f, 4.75f));
            v.wallWidth = 2f * HW;
            v.wallHeight = 12f;
            v.thickness = 1.5f;
            v.Layout();
            k.Room(0f, 9f, -1f, 12f);
            return new Vector2(0f, 9f);
        }

        /// <summary>An updraft against a platform face: Small rides it up to the platform top.</summary>
        private static Vector2 UpdraftUp(Kit k, float top)
        {
            k.BeginBeat("UpdraftUp");
            const float approach = 7f;
            k.Floor(0f, approach);
            k.Updraft(new Vector3(0f, 0f, approach - 1.25f), top + 1.5f);
            k.Box("UpperPlatform", new Vector3(-HW, -1f, approach), new Vector3(HW, top, approach + 5f), GSMaterials.Platform);
            k.Room(0f, approach + 5f, -1f, top + 12f);
            k.AlarmLight(new Vector3(0f, top + 3f, approach));
            return new Vector2(top, approach + 5f);
        }

        /// <summary>Big-only latch plate opens a 2.6 m door (shrink to fit), then Big jumps through a cracked floor (7 m drop).</summary>
        private static Vector2 LatchDrop(Kit k)
        {
            k.BeginBeat("LatchDrop");
            k.Floor(0f, 16f);
            var latch = k.Plate(new Vector3(0f, 0f, 5f), new Vector2(3f, 3f), 3, PressurePlate.Mode.Latch);
            k.Door(new Vector3(0f, 0f, 11f), 2f * HW, 10f, latch);
            k.Slab<CrackedFloor>("GS_CrackedFloor", new Vector3(0f, 0f, 19f), new Vector2(2f * HW, 6f)); // z 16..22
            k.CrossWall("EndWall", -1f, 10f, 22f, 22.5f);
            k.Box("LowerFloor", new Vector3(-HW, -8f, 14f), new Vector3(HW, -7f, 22.5f), GSMaterials.LabFloor);
            k.CrossWall("LowerBackWall", -8f, -1f, 13.5f, 14f);
            k.Room(0f, 22.5f, -8f, 10f);
            k.AlarmLight(new Vector3(0f, 6f, 8f));
            k.Lamp(new Vector3(0f, -3f, 19f));
            return new Vector2(-7f, 22.5f);
        }

        /// <summary>Small rides an updraft, drifts over a reinforced floor and grows twice in the air to slam through (7 m drop).</summary>
        private static Vector2 SlamDrop(Kit k)
        {
            k.BeginBeat("SlamDrop");
            k.Floor(0f, 10f);
            k.Updraft(new Vector3(0f, 0f, 8f), 10f);  // column z 6.75..9.25, hover ~9.7 m
            k.Slab<ReinforcedFloor>("GS_ReinforcedFloor", new Vector3(0f, 0f, 13f), new Vector2(2f * HW, 6f)); // z 10..16
            k.Floor(16f, 18f);
            k.CrossWall("EndWall", -1f, 16f, 18f, 18.5f);
            k.Box("LowerFloor", new Vector3(-HW, -8f, 6f), new Vector3(HW, -7f, 18.5f), GSMaterials.LabFloor);
            k.CrossWall("LowerBackWall", -8f, -1f, 5.5f, 6f);
            k.Room(0f, 18.5f, -8f, 16f);
            k.AlarmLight(new Vector3(0f, 12f, 4f));
            k.Lamp(new Vector3(0f, -3f, 13f));
            return new Vector2(-7f, 18.5f);
        }

        /// <summary>Big holds a timed plate; shrink and sprint through the door(s) before it shuts.</summary>
        private static Vector2 TimedDoor(Kit k, float delay, float distance, bool twoDoors)
        {
            k.BeginBeat(twoDoors ? "TimedDoor2" : "TimedDoor");
            const float plateZ = 3f;
            float doorZ = plateZ + distance;
            float lastDoor = twoDoors ? doorZ + 7f : doorZ;
            float end = lastDoor + 0.75f + 4f;
            k.Floor(0f, end);
            var timed = k.Plate(new Vector3(0f, 0f, plateZ), new Vector2(3f, 3f), 3, PressurePlate.Mode.Timed, delay);
            k.Door(new Vector3(0f, 0f, doorZ), 2f * HW, 12f, timed);
            if (twoDoors) k.Door(new Vector3(0f, 0f, lastDoor), 2f * HW, 12f, timed);
            k.Room(0f, end, -1f, 12f);
            k.AlarmLight(new Vector3(0f, 7f, doorZ - 2f));
            return new Vector2(0f, end);
        }

        /// <summary>Only Big pushes the heavy crate; on the hold plate it keeps the side door open (shrink to fit).</summary>
        private static Vector2 CrateHold(Kit k)
        {
            k.BeginBeat("CrateHold");
            k.Floor(0f, 20f);
            var crate = k.Place<PushCrate>("GS_CrateHeavy", new Vector3(-2f, 0.8f, 5f));
            crate.gameObject.name = "HeavyCrate";
            var hold = k.Plate(new Vector3(-1.7f, 0f, 13.4f), new Vector2(4.6f, 4f), 3, PressurePlate.Mode.Hold);
            k.Wall("CrossWallFill", -HW - WallT, 0.2f, 0f, 12f, 15.5f, 17f);
            k.Door(new Vector3(2.1f, 0f, 16.25f), 3.8f, 12f, hold);
            k.Room(0f, 20f, -1f, 12f);
            return new Vector2(0f, 20f);
        }

        /// <summary>
        /// A 3 m walkway over a 10 m pit with a glass stretch in the middle, and wind across it. Big doesn't budge but
        /// breaks the glass; Small and Normal cross the glass but get blown off in a gust.
        /// </summary>
        private static Vector2 Wind(Kit k, float glass, float calm)
        {
            k.BeginBeat("Wind");
            float g0 = 13f, g1 = g0 + glass, w1 = g1 + 8f, end = w1 + 6f;
            k.Floor(0f, 5f, 0f, 10f);   // solid down to the pit floor (no dark void under the ends)
            k.Box("Walkway", new Vector3(-1.5f, -1f, 5f), new Vector3(1.5f, 0f, g0), GSMaterials.Platform);
            k.Slab<GlassFloor>("GS_GlassFloor", new Vector3(0f, 0f, (g0 + g1) * 0.5f), new Vector2(3f, glass));
            k.Box("Walkway", new Vector3(-1.5f, -1f, g1), new Vector3(1.5f, 0f, w1), GSMaterials.Platform);
            k.Floor(w1, end, 0f, 10f);
            k.Pit(5f, w1, 10f);
            var wind = k.Place<WindGust>("GS_WindGust", new Vector3(0f, 1.5f, (5f + w1) * 0.5f), 90f); // blows +X across the walkway
            wind.size = new Vector3(w1 - 5f, 7f, 2f * HW);
            wind.calmTime = calm;
            wind.lightCount = 5;
            wind.Layout();
            k.Room(0f, end, -11f, 12f);
            k.AlarmLight(new Vector3(0f, 7f, (g0 + g1) * 0.5f));
            return new Vector2(0f, end);
        }

        /// <summary>Glass bridge (4 m wide) over a 9 m pit: fine for Small and Normal, Big falls through.</summary>
        private static Vector2 GlassBridge(Kit k, float length)
        {
            k.BeginBeat("GlassBridge");
            float g1 = 3f + length, end = g1 + 4f;
            k.Floor(0f, 3f, 0f, 9f);
            k.Slab<GlassFloor>("GS_GlassFloor", new Vector3(0f, 0f, 3f + length * 0.5f), new Vector2(4f, length));
            k.Floor(g1, end, 0f, 9f);
            k.Pit(3f, g1, 9f);
            k.Room(0f, end, -10f, 12f);
            return new Vector2(0f, end);
        }

        /// <summary>Big sprints into a cracked wall to smash it.</summary>
        private static Vector2 BigWall(Kit k)
        {
            k.BeginBeat("BigWall");
            k.Floor(0f, 13f);
            k.CrackedWall(new Vector3(0f, 0f, 9f));
            k.Room(0f, 13f, -1f, 12f);
            return new Vector2(0f, 13f);
        }

        /// <summary>
        /// Big lands on a seesaw's raised end and launches a light crate against a 2 m ledge; the crate is the step up.
        /// The plank leaves a 2.5 m walkway on the right so nobody is blocked.
        /// </summary>
        private static Vector2 SeesawClimb(Kit k)
        {
            k.BeginBeat("SeesawClimb");
            k.Floor(0f, 18f);
            var seesaw = k.Place<Seesaw>("GS_Seesaw", new Vector3(-1f, 0f, 8f));
            seesaw.plankLength = 5f;
            seesaw.pivotHeight = 0.35f;
            seesaw.restAngle = -6f;
            seesaw.tippedAngle = 6f;
            seesaw.Layout();
            var crate = k.Place<PushCrate>("GS_CrateLight", new Vector3(3f, 1f, 8f));
            crate.gameObject.name = "SeesawCrate";
            seesaw.crate = crate;
            seesaw.launchTarget.localPosition = new Vector3(3f, 0.5f, 9f); // beat (2, 0.5, 17): against the ledge
            seesaw.PlaceCrate();
            k.Box("Ledge", new Vector3(-HW, -1f, 18f), new Vector3(HW, 2f, 22f), GSMaterials.Platform);
            k.Room(0f, 22f, -1f, 14f);
            k.AlarmLight(new Vector3(0f, 7f, 10f));
            return new Vector2(2f, 22f);
        }

        /// <summary>Glass you must break on purpose (grow to Big on it), a 6 m drop, then sprint as Big through a cracked wall.</summary>
        private static Vector2 GlassDropWall(Kit k)
        {
            k.BeginBeat("GlassDropWall");
            k.Slab<GlassFloor>("GS_GlassFloor", new Vector3(0f, 0f, 2f), new Vector2(2f * HW, 4f)); // z 0..4, the only way on
            k.CrossWall("UpperEndWall", 0f, 14f, 4f, 4.5f);
            k.CrossWall("LowerBackWall", -7f, 0f, -WallT, 0f);
            k.Box("LowerFloor", new Vector3(-HW, -7f, 0f), new Vector3(HW, -6f, 17f), GSMaterials.LabFloor);
            k.CrackedWall(new Vector3(0f, -6f, 12f));
            k.Room(0f, 17f, -7f, 14f, -6f);
            k.Lamp(new Vector3(0f, -1f, 8f));
            return new Vector2(-6f, 17f);
        }

        /// <summary>The exit gate and a back wall.</summary>
        private static Vector2 Exit(Kit k)
        {
            k.BeginBeat("Exit");
            k.Floor(0f, 10f);
            var exit = k.Place<LevelExit>("GS_LevelExit", new Vector3(0f, 0f, 5f));
            exit.size = new Vector3(2f * HW, 5f, 4f);
            exit.Layout();
            k.CrossWall("EndWall", -1f, 12f, 10f, 10.5f);
            k.Room(0f, 10.5f, -1f, 12f);
            k.AlarmLight(new Vector3(0f, 7f, 5f));
            return new Vector2(0f, 10f);
        }

        // =====================================================================
        // Scene
        // =====================================================================

        private static void BuildLevel(LevelDef def, string scenePath)
        {
            var info = GameSession.AlarmLevels[def.Number - 1];
            GrowthSpurtSetup.EnsureFolder(GrowthSpurtSetup.ScenesDir);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- lighting (the S4 look, tinted per alarm) ----------
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = def.Sun;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(72f, -30f, 0f);
            var sky = AssetDatabase.LoadAssetAtPath<Material>(GrowthSpurtSetup.SkyboxPath);
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = def.AmbientSky;
            RenderSettings.ambientEquatorColor = def.AmbientSky * 0.65f;
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.16f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = def.Fog;
            RenderSettings.fogDensity = 0.012f;

            // ---------- course ----------
            var level = new GameObject("Level").transform;
            var alarmGo = new GameObject("LevelAlarm");
            var alarm = alarmGo.AddComponent<LevelAlarm>();
            alarm.urgentSeconds = 10f;
            Vector3 cursor = Vector3.zero;
            Checkpoint first = null;
            var sectionRoots = new List<Transform>();
            for (int i = 0; i < def.Sections.Count; i++)
            {
                var sd = def.Sections[i];
                var k = new Kit(level, i + 1, sd.Name, cursor, alarm.alarmLights, alarm.beacons);
                sectionRoots.Add(k.SectionRoot);
                var cp = Pad(k, i + 1, sd.Spawn, i == 0);
                if (first == null) first = cp;
                alarm.segments.Add(new LevelAlarm.Segment { checkpoint = cp, seconds = sd.Seconds });
                k.Origin = new Vector3(0f, 0f, 5f);
                foreach (var beat in sd.Beats)
                {
                    Vector2 exit = beat(k);
                    k.Origin += new Vector3(0f, exit.x, exit.y);
                }

                // dressing: the pad gets the monitors and sector sign; every beat gets beams, pipes, strips and lights
                for (int r = 0; r < k.Rooms.Count; r++)
                {
                    var (beatRoot, z0, z1, floorY, top) = k.Rooms[r];
                    var d = new GameObject("S5_Dressing").transform;
                    d.SetParent(beatRoot, false);
                    bool pad = r == 0;
                    FinalPolishBuilder.DressRoom(d, z0 + 0.5f, z1 - 0.5f, floorY, top, true,
                        pad ? new[] { $"<color=#FF5A4A>ALARM {def.Number}</color>\n<size=60%>{info.Title}</size>", sd.Monitor } : null,
                        pad ? $"ALARM {def.Number} · {i + 1:00}\n<size=55%>{sd.Name.ToUpperInvariant()}</size>" : null);
                }
                cursor += k.Origin;
            }

            // ---------- player, cameras, HUDs, UI, manager ----------
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrowthSpurtSetup.PlayerPrefabPath);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetPositionAndRotation(first.SpawnPosition, first.SpawnRotation);
            var shifter = player.GetComponent<SizeShifter>();

            var mainCam = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(GrowthSpurtSetup.MainCameraPrefabPath), scene);
            mainCam.transform.SetPositionAndRotation(first.SpawnPosition + new Vector3(0.5f, 1.4f, -4f), Quaternion.identity);
            var cam = mainCam.GetComponent<Camera>();
            FinalPolishBuilder.EnablePost(cam);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.1f);
            FinalPolishBuilder.EnsurePostVolume(null);

            var followCam = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(GrowthSpurtSetup.FollowCameraPrefabPath), scene);
            var cmCam = followCam.GetComponent<CinemachineCamera>();
            cmCam.Target.TrackingTarget = player.transform.Find("PlayerCameraRoot");
            var zoom = GrowthSpurtSetup.GetOrAdd<SizeCameraZoom>(followCam);
            var zso = new SerializedObject(zoom);
            zso.FindProperty("shifter").objectReferenceValue = shifter;
            zso.FindProperty("follow").objectReferenceValue = followCam.GetComponent<CinemachineThirdPersonFollow>();
            zso.ApplyModifiedPropertiesWithoutUndo();

            var hud = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GrowthSpurtSetup.HudPrefabPath), scene);
            var hso = new SerializedObject(hud.GetComponent<SizeHUD>());
            hso.FindProperty("shifter").objectReferenceValue = shifter;
            hso.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(InteractablePrefabs.LevelHudPath), scene);
            var ui = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FlowBuilder.GameUiPrefabPath), scene);
            ui.name = "GS_GameUI";
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var managerGo = new GameObject("LevelManager");
            var manager = managerGo.AddComponent<LevelManager>();
            managerGo.AddComponent<RunTracker>();
            var mso = new SerializedObject(manager);
            mso.FindProperty("player").objectReferenceValue = shifter;
            mso.FindProperty("firstCheckpoint").objectReferenceValue = first;
            mso.FindProperty("followCamera").objectReferenceValue = cmCam;
            mso.FindProperty("cameraZoom").objectReferenceValue = zoom;
            mso.ApplyModifiedPropertiesWithoutUndo();

            // ---------- world-space UVs on the static walls and floors ----------
            var meshesPath = $"{MeshesDir}/{info.Scene}_WorldUVBoxes.asset";
            FinalPolishBuilder.BakeWorldUVs(sectionRoots, meshesPath);

            foreach (var root in scene.GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<Component>(true))
                if (c != null && PrefabUtility.IsPartOfPrefabInstance(c))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[Growth Spurt] Built {scenePath}: {def.Sections.Count} sections, " +
                      $"{alarm.alarmLights.Count} alarm lights, alarm {string.Join(" / ", def.Sections.Select(s => s.Seconds.ToString("0")))} s.");
        }

        // =====================================================================
        // MainMenu: Time Trial level select (targeted edit; rebuilt on every run)
        // =====================================================================

        public const string LevelSelectName = "LevelSelect";

        /// <summary>
        /// Opens MainMenu and changes only: the child "LevelSelect" under the MainMenu canvas (removed and made again),
        /// the MainMenu component's levelSelect / alarmButtons / levelSelectBack references, and removes the old
        /// Credits screen (the "Credits" panel under the canvas and the "Credits" button under "Main") if it's still
        /// there. Saves the scene.
        /// </summary>
        public static void AddLevelSelectToMainMenu()
        {
            if (!File.Exists(FlowBuilder.MainMenuScenePath))
            {
                Debug.LogWarning("[Growth Spurt] MainMenu.unity not found; level select not added. Run the S3/S4 menu first.");
                return;
            }
            var scene = EditorSceneManager.OpenScene(FlowBuilder.MainMenuScenePath, OpenSceneMode.Single);
            var menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
            if (menu == null)
            {
                Debug.LogWarning("[Growth Spurt] MainMenu has no MainMenu component; level select not added.");
                return;
            }
            BuildLevelSelect(menu);
            RemoveCreditsScreen(menu);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Growth Spurt] MainMenu: level select (re)made under " + menu.name);
        }

        [MenuItem("Tools/Growth Spurt/Remove Credits Screen from MainMenu", priority = 52)]
        public static void RemoveCreditsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddLevelSelectToMainMenu();
        }

        /// <summary>The game has no Credits screen: removes the old panel and its menu button (both found by name).</summary>
        private static void RemoveCreditsScreen(MainMenu menu)
        {
            var panel = menu.transform.Find("Credits");
            if (panel != null)
            {
                Object.DestroyImmediate(panel.gameObject);
                Debug.Log("[Growth Spurt] MainMenu: removed the Credits panel");
            }
            var button = menu.transform.Find("Main/Credits");
            if (button != null)
            {
                Object.DestroyImmediate(button.gameObject);
                Debug.Log("[Growth Spurt] MainMenu: removed the Credits button");
            }
        }

        /// <summary>Makes the level select panel under the menu's canvas and wires it to the MainMenu component.</summary>
        public static void BuildLevelSelect(MainMenu menu)
        {
            var old = menu.transform.Find(LevelSelectName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var panel = GSUI.Panel<UIPanel>(menu.transform, LevelSelectName, GSUI.DimColor);
            var box = GSUI.Box(panel.transform, "Box", new Vector2(1180f, 820f), 18f, 44);
            GSUI.Text(box, "Title", "TIME TRIAL", 60f, TextAlignmentOptions.Center, GSUI.TextColor, 84f).fontStyle = FontStyles.Bold;
            GSUI.Text(box, "Subtitle", "Pick an alarm. Each checkpoint starts a new countdown: run out and you're back at it.",
                      24f, TextAlignmentOptions.Center, GSUI.MutedText, 40f);
            var buttons = new List<Button>();
            for (int i = 0; i < GameSession.AlarmLevels.Length; i++)
            {
                var b = GSUI.Button(box, $"Alarm{i + 1}", $"ALARM {i + 1}  {GameSession.AlarmLevels[i].Title}", -1f, 128f, 38f);
                var label = b.GetComponentInChildren<TMP_Text>(true);
                label.fontStyle = FontStyles.Normal;   // the runtime label uses <b> for the first part
                label.lineSpacing = -6f;
                buttons.Add(b);
            }
            var back = GSUI.Button(box, "Back", "Back", -1f, 70f);
            GSUI.SetRef(panel, "firstSelected", buttons[0]);

            GSUI.SetRef(menu, "levelSelect", panel);
            GSUI.SetRefs(menu, "alarmButtons", buttons.Cast<Object>().ToArray());
            GSUI.SetRef(menu, "levelSelectBack", back);
            EditorUtility.SetDirty(menu);
        }
    }
}
