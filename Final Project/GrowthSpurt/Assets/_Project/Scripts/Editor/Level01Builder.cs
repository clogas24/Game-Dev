using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GrowthSpurt.EditorTools
{
    /// <summary>
    /// Tools > Growth Spurt > Build Level 01 Greybox: generates Assets/_Project/Scenes/L01_Escape.unity.
    /// ONE-TIME generator: once you start hand-editing the scene, re-running overwrites it (it asks first).
    ///
    /// Layout: 8 sections in a row along +Z, each in its own local frame (x across, y up, z forward; the
    /// corridor is x -4..4). Section roots are placed so each exit lines up with the next section's floor.
    /// Size facts used: Normal 1.8 m tall, jump 1.2 m, sprint 5.3 m/s (clears ~4.3 m gaps); Small 0.72 m,
    /// jump 0.7 m; Big ~4 m, jump 1.0 m. Doors are 2.6 m (no Big), vents 0.9 m (Small only).
    /// </summary>
    public static class Level01Builder
    {
        public const string ScenePath = GrowthSpurtSetup.ScenesDir + "/L01_Escape.unity";

        private const float HW = 4f;     // corridor half width
        private const float WallT = 0.5f;

        [MenuItem("Tools/Growth Spurt/Build Level 01 Greybox", priority = 10)]
        public static void BuildMenu()
        {
            if (!GrowthSpurtSetup.EnsureTmpResources()) return;
            if (!Application.isBatchMode)
            {
                if (File.Exists(ScenePath) &&
                    !EditorUtility.DisplayDialog("Overwrite L01_Escape?",
                        "L01_Escape.unity already exists.\n\nThis generator rebuilds the WHOLE scene from code. " +
                        "Every hand edit you made in that scene will be lost.\n\nOverwrite it?", "Overwrite", "Cancel"))
                    return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }
            Build();
        }

        // -executeMethod entry point
        public static void BuildBatch()
        {
            if (!GrowthSpurtSetup.EnsureTmpResources()) { EditorApplication.Exit(2); return; }
            Build();
        }

        // =====================================================================

        private class Sec
        {
            public readonly Transform Root;
            public readonly LevelSection Section;
            private int _n;

            public Sec(Transform parent, int index, string name, Vector3 origin)
            {
                var go = new GameObject($"S{index}_{name.Replace(' ', '_').Replace("&", "and")}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = origin;
                Root = go.transform;
                Section = go.AddComponent<LevelSection>();
                Section.index = index;
                Section.displayName = name;
            }

            public GameObject Box(string name, Vector3 min, Vector3 max, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"{name}_{_n++}";
                go.transform.SetParent(Root, false);
                go.transform.localPosition = (min + max) * 0.5f;
                go.transform.localScale = max - min;
                go.GetComponent<Renderer>().sharedMaterial = mat;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
                                                           StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                return go;
            }

            public void Floor(float x0, float x1, float z0, float z1, float top = 0f, float thick = 1f, Material mat = null) =>
                Box("Floor", new Vector3(x0, top - thick, z0), new Vector3(x1, top, z1), mat ?? GSMaterials.LabFloor);

            public void Wall(string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
                Box(name, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), GSMaterials.LabWall);

            public void CrossWall(string name, float y0, float y1, float z0, float z1) =>
                Wall(name, -HW - WallT, HW + WallT, y0, y1, z0, z1);

            public void SideWalls(float z0, float z1, float y0, float y1)
            {
                Wall("WallLeft", -HW - WallT, -HW, y0, y1, z0, z1);
                Wall("WallRight", HW, HW + WallT, y0, y1, z0, z1);
            }

            public T Place<T>(string prefabName, Vector3 localPos, float yaw = 0f) where T : Component
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractablePrefabs.PathOf(prefabName));
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, Root);
                go.transform.localPosition = localPos;
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                return go.GetComponent<T>();
            }

            public Checkpoint CP(int order, float z, PlayerSize size)
            {
                var cp = Place<Checkpoint>("GS_Checkpoint", new Vector3(0f, 0f, z));
                cp.gameObject.name = $"Checkpoint_{order}";
                cp.order = order;
                cp.spawnSize = size;
                cp.section = Section;
                cp.Layout();
                return cp;
            }

            public void Kill(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                var k = Place<KillZone>("GS_KillZone", new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f));
                k.size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            }

            public WorldSign Sign(string text, Vector3 pos, float size = 3f, float yaw = 0f)
            {
                var s = Place<WorldSign>("GS_WorldSign", pos, yaw);
                s.gameObject.name = "Sign";
                s.text = text;
                s.fontSize = size;
                s.Layout();
                return s;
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

            public Vent Vent(Vector3 pos, float wallWidth, float wallHeight)
            {
                var v = Place<Vent>("GS_Vent", pos);
                v.wallWidth = wallWidth;
                v.wallHeight = wallHeight;
                v.thickness = 1.5f;
                v.Layout();
                return v;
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
        }

        // =====================================================================

        public static void Build()
        {
            GrowthSpurtSetup.SetupProjectLayers();
            var playerPrefab = GrowthSpurtSetup.BuildPlayerPrefab();
            var sizeHud = GrowthSpurtSetup.BuildHudPrefab();
            InteractablePrefabs.BuildAll(false);
            if (playerPrefab == null || sizeHud == null) return;

            GrowthSpurtSetup.EnsureFolder(GrowthSpurtSetup.ScenesDir);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- lighting (open-top rooms, high sun so corridors aren't in shadow) ----------
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(68f, -25f, 0f);
            var sky = AssetDatabase.LoadAssetAtPath<Material>(GrowthSpurtSetup.SkyboxPath);
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.78f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.54f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.3f, 0.3f);

            var level = new GameObject("Level").transform;

            Checkpoint first = BuildS1(level);
            BuildS2(level);
            BuildS3(level);
            BuildS4(level);
            BuildS5(level);
            BuildS6(level);
            BuildS7(level);
            BuildS8(level);

            // ---------- player, cameras, HUD, manager ----------
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetPositionAndRotation(first.SpawnPosition, first.SpawnRotation);
            var shifter = player.GetComponent<SizeShifter>();

            var mainCam = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(GrowthSpurtSetup.MainCameraPrefabPath), scene);
            mainCam.transform.SetPositionAndRotation(first.SpawnPosition + new Vector3(0.5f, 1.4f, -4f), Quaternion.identity);

            var followCam = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(GrowthSpurtSetup.FollowCameraPrefabPath), scene);
            var cmCam = followCam.GetComponent<CinemachineCamera>();
            cmCam.Target.TrackingTarget = player.transform.Find("PlayerCameraRoot");
            var zoom = GrowthSpurtSetup.GetOrAdd<SizeCameraZoom>(followCam);
            var zso = new SerializedObject(zoom);
            zso.FindProperty("shifter").objectReferenceValue = shifter;
            zso.FindProperty("follow").objectReferenceValue = followCam.GetComponent<CinemachineThirdPersonFollow>();
            zso.ApplyModifiedPropertiesWithoutUndo();

            var hud = (GameObject)PrefabUtility.InstantiatePrefab(sizeHud, scene);
            var hso = new SerializedObject(hud.GetComponent<SizeHUD>());
            hso.FindProperty("shifter").objectReferenceValue = shifter;
            hso.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(InteractablePrefabs.LevelHudPath), scene);

            var managerGo = new GameObject("LevelManager");
            var manager = managerGo.AddComponent<LevelManager>();
            managerGo.AddComponent<RunTracker>();
            var mso = new SerializedObject(manager);
            mso.FindProperty("player").objectReferenceValue = shifter;
            mso.FindProperty("firstCheckpoint").objectReferenceValue = first;
            mso.FindProperty("followCamera").objectReferenceValue = cmCam;
            mso.FindProperty("cameraZoom").objectReferenceValue = zoom;
            mso.ApplyModifiedPropertiesWithoutUndo();

            RecordPrefabOverrides(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Growth Spurt] Built {ScenePath}. Press Play to test.");
        }

        // =====================================================================
        // Sections
        // =====================================================================

        // 1. WAKE UP: move, jump, sprint. Gaps 1.5 / 2.5 / 3.0 m (the last needs a sprint: walking clears ~2.2 m,
        //    sprinting ~4.3 m), then a 1 m ledge (Normal jumps 1.2 m).
        private static Checkpoint BuildS1(Transform level)
        {
            var s = new Sec(level, 1, "Wake Up", new Vector3(0f, 0f, 0f));
            s.Floor(-HW, HW, -3f, 12f);
            s.Floor(-HW, HW, 13.5f, 18f);
            s.Floor(-HW, HW, 20.5f, 25f);
            s.Floor(-HW, HW, 28f, 34f);
            s.Box("Ledge", new Vector3(-HW, -1f, 34f), new Vector3(HW, 1f, 44f), GSMaterials.Platform);
            s.CrossWall("BackWall", -1f, 12f, -3.5f, -3f);
            s.SideWalls(-3.5f, 44f, -7f, 12f);
            s.Box("PitFloor", new Vector3(-HW, -7f, 12f), new Vector3(HW, -6.5f, 28f), GSMaterials.Pit);
            s.Kill(-HW, HW, -6f, -2.5f, 12f, 28f);

            var cp = s.CP(1, 0f, PlayerSize.Normal);
            s.Sign("WASD - move     MOUSE - look\nSPACE - jump", new Vector3(0f, 3.2f, 6f), 3.5f);
            s.Sign("Hold SHIFT to sprint\nfor longer jumps", new Vector3(0f, 3.4f, 19.5f), 3f);
            s.Sign("Jump up the ledge", new Vector3(0f, 3.6f, 31f), 3f);
            return cp;
        }

        // 2. SHRINK (teach): locked door + vent (Small only), then an updraft that lifts Small onto a 6 m platform.
        private static void BuildS2(Transform level)
        {
            var s = new Sec(level, 2, "Shrink", new Vector3(0f, 1f, 44f));
            s.Floor(-HW, HW, 0f, 24f);
            s.Box("UpperPlatform", new Vector3(-HW, -1f, 24f), new Vector3(HW, 6f, 36f), GSMaterials.Platform);

            var door = s.Door(new Vector3(-2f, 0f, 14f), 4f, 11f);
            door.locked = true;
            door.openingWidth = 1.6f;
            door.Layout();
            s.Vent(new Vector3(2f, 0f, 14f), 4f, 11f);
            s.Updraft(new Vector3(0f, 0f, 22.75f), 7.5f); // column z 21.5..24, right against the platform face
            s.SideWalls(0f, 36f, -1f, 17f);

            s.CP(2, 1.5f, PlayerSize.Normal);
            s.Sign("Q - SHRINK", new Vector3(0f, 3.4f, 4f), 5f);
            s.Sign("LOCKED", new Vector3(-2f, 4.1f, 13.15f), 2.5f);
            s.Sign("only SMALL fits\nthrough vents", new Vector3(2f, 2.1f, 13.15f), 1.8f);
            s.Sign("Updrafts lift SMALL", new Vector3(0f, 4f, 17f), 3.5f);
        }

        // 3. GROW (teach): a Big-only latch plate opens a 2.6 m door (shrink to fit), then Big jumps on a cracked floor.
        private static void BuildS3(Transform level)
        {
            var s = new Sec(level, 3, "Grow", new Vector3(0f, 7f, 80f));
            s.Floor(-HW, HW, 0f, 20f);
            s.Floor(-HW, HW, 26f, 28.5f);
            var latch = s.Plate(new Vector3(0f, 0f, 7f), new Vector2(3f, 3f), 3, PressurePlate.Mode.Latch);
            s.Door(new Vector3(0f, 0f, 14f), 8f, 10f, latch);
            s.Slab<CrackedFloor>("GS_CrackedFloor", new Vector3(0f, 0f, 23f), new Vector2(8f, 6f)); // z 20..26, 7 m drop below
            s.CrossWall("EndWall", -1f, 10f, 28.5f, 29f);
            s.SideWalls(0f, 29f, -1f, 10f);

            s.CP(3, 1.5f, PlayerSize.Small);
            s.Sign("E - GROW", new Vector3(0f, 3.4f, 3.5f), 5f);
            s.Sign("Heavy plates need BIG", new Vector3(0f, 3.4f, 9.5f), 3f);
            s.Sign("Too big for the door?  Shrink to fit", new Vector3(0f, 4.3f, 13.15f), 2.2f);
            s.Sign("Cracked floor:\nJUMP on it as BIG", new Vector3(0f, 3.6f, 18f), 3f);
        }

        // 4. TWIST - MID-AIR SLAM: ride the updraft as Small, drift over the reinforced floor, grow twice in the air.
        private static void BuildS4(Transform level)
        {
            var s = new Sec(level, 4, "Mid-air Slam", new Vector3(0f, 0f, 100f));
            s.Floor(-HW, HW, -2f, 16f);
            s.Slab<ReinforcedFloor>("GS_ReinforcedFloor", new Vector3(0f, 0f, 19f), new Vector2(8f, 6f)); // z 16..22
            s.Floor(-HW, HW, 22f, 26f);
            s.CrossWall("BackWall", -1f, 6f, -2.5f, -2f);   // under section 3's floor (6 m clearance)
            s.CrossWall("EndWall", -1f, 16f, 26f, 26.5f);
            s.SideWalls(-2.5f, 26.5f, -1f, 16f);
            s.Updraft(new Vector3(0f, 0f, 14f), 10f);    // column z 12.75..15.25, hover ~9.7 m

            s.CP(4, 3f, PlayerSize.Big);
            s.Sign("Shrink, ride the updraft...", new Vector3(0f, 4f, 10.5f), 3f);
            s.Sign("...then GROW in mid-air\nto SLAM through reinforced floor", new Vector3(0f, 10f, 25.9f), 3.2f);
        }

        // 5. TWIST - PLATE AND SPRINT: (a) timed plate (5 s) - shrink and sprint 12 m; (b) heavy crate onto a hold plate.
        private static void BuildS5(Transform level)
        {
            var s = new Sec(level, 5, "Plate and Sprint", new Vector3(0f, -7f, 116f));
            s.Floor(-HW, HW, -2f, 36f);
            s.CrossWall("BackWall", -1f, 6f, -2.5f, -2f);
            s.SideWalls(-2.5f, 36f, -1f, 16f);

            var timed = s.Plate(new Vector3(0f, 0f, 5f), new Vector2(3f, 3f), 3, PressurePlate.Mode.Timed, 5f); // 12 m to the door: Normal sprint ~3.3 s
            s.Door(new Vector3(0f, 0f, 18f), 8f, 12f, timed);

            s.Place<PushCrate>("GS_CrateHeavy", new Vector3(-2f, 0.8f, 24f));
            var hold = s.Plate(new Vector3(-1.7f, 0f, 32.4f), new Vector2(4.6f, 4f), 3, PressurePlate.Mode.Hold);
            s.Wall("CrossWallFill", -HW - WallT, 0.2f, 0f, 12f, 34.5f, 36f);
            s.Door(new Vector3(2.1f, 0f, 35.25f), 3.8f, 12f, hold);

            s.CP(5, 1f, PlayerSize.Big);
            s.Sign("TIMED plate: the door stays open\n4 s after you step off", new Vector3(0f, 4f, 9f), 3f);
            s.Sign("Sprint!", new Vector3(0f, 4.4f, 17.15f), 3f);
            s.Sign("Only BIG can push the heavy crate", new Vector3(-1.5f, 3.6f, 21f), 2.5f);
            s.Sign("A crate on the plate\nholds the door open", new Vector3(-1.7f, 3.4f, 29f), 2.2f);
        }

        // 6. TWIST - WIND GAUNTLET: Big anchors through gusts, but the glass in the middle needs Normal/Small between gusts.
        private static void BuildS6(Transform level)
        {
            var s = new Sec(level, 6, "Wind Gauntlet", new Vector3(0f, -7f, 152f));
            s.Floor(-HW, HW, 0f, 6f);
            s.Box("Walkway", new Vector3(-1.5f, -1f, 6f), new Vector3(1.5f, 0f, 15f), GSMaterials.Platform);
            s.Slab<GlassFloor>("GS_GlassFloor", new Vector3(0f, 0f, 17.5f), new Vector2(3f, 5f));  // z 15..20
            s.Box("Walkway", new Vector3(-1.5f, -1f, 20f), new Vector3(1.5f, 0f, 30f), GSMaterials.Platform);
            s.Floor(-HW, HW, 30f, 36.25f);
            s.Box("UpperPlatform", new Vector3(-HW, -1f, 36.25f), new Vector3(HW, 6f, 46f), GSMaterials.Platform);
            s.Updraft(new Vector3(0f, 0f, 35f), 7.5f);  // column z 33.75..36.25
            s.Box("PitFloor", new Vector3(-HW, -10f, 6f), new Vector3(HW, -9.5f, 30f), GSMaterials.Pit);
            s.Kill(-HW, HW, -9f, -2.5f, 6f, 30f);
            var wind = s.Place<WindGust>("GS_WindGust", new Vector3(0f, 1.5f, 18f), 90f); // blows +X across the walkway
            wind.size = new Vector3(24f, 7f, 8f);
            wind.lightCount = 5;
            wind.Layout();
            s.SideWalls(0f, 46f, -10f, 17f);

            s.CP(6, 2f, PlayerSize.Normal);
            s.Sign("Wind blows SMALL and NORMAL away.\nBIG doesn't budge.", new Vector3(0f, 4f, 3.5f), 3f);
            s.Sign("Glass can't hold BIG:\ncross it between gusts", new Vector3(0f, 4.2f, 14.5f), 2.6f);
            s.Sign("Updraft: SMALL only", new Vector3(0f, 4.2f, 31.5f), 3f);
        }

        // 7. TWIST - GLASS AND SEESAW: glass bridge (not Big), seesaw launches a crate as a step, then break glass ON PURPOSE.
        private static void BuildS7(Transform level)
        {
            var s = new Sec(level, 7, "Glass and Seesaw", new Vector3(0f, -1f, 198f));
            s.Floor(-HW, HW, 0f, 6f);
            s.Slab<GlassFloor>("GS_GlassFloor", new Vector3(0f, 0f, 10f), new Vector2(4f, 8f)); // bridge z 6..14
            s.Box("PitFloor", new Vector3(-HW, -9f, 6f), new Vector3(HW, -8.5f, 14f), GSMaterials.Pit);
            s.Kill(-HW, HW, -8f, -2.5f, 6f, 14f);
            s.Floor(-HW, HW, 14f, 32f);

            // plank x -3.5..1.5, leaving a 2.5 m walkway on the right (x 1.5..4) so nobody is blocked
            var seesaw = s.Place<Seesaw>("GS_Seesaw", new Vector3(-1f, 0f, 22f));
            seesaw.plankLength = 5f;
            seesaw.pivotHeight = 0.35f;
            seesaw.restAngle = -6f;
            seesaw.tippedAngle = 6f;
            seesaw.Layout();
            var crate = s.Place<PushCrate>("GS_CrateLight", new Vector3(3f, 1f, 22f));
            crate.gameObject.name = "SeesawCrate";
            seesaw.crate = crate;
            seesaw.launchTarget.localPosition = new Vector3(3f, 0.5f, 9f); // section (2, 0.5, 31): against the 2 m ledge
            seesaw.PlaceCrate();

            s.Box("Ledge", new Vector3(-HW, -5f, 32f), new Vector3(HW, 2f, 36f), GSMaterials.Platform); // top 2 m
            s.Slab<GlassFloor>("GS_GlassFloor", new Vector3(0f, 2f, 38f), new Vector2(8f, 4f));          // z 36..40, the only way on
            s.Wall("UpperEndWall", -HW - WallT, HW + WallT, 2f, 16f, 40f, 40.5f);
            s.Box("LowerFloor", new Vector3(-HW, -5f, 36f), new Vector3(HW, -4f, 52f), GSMaterials.LabFloor);
            var wall = s.Place<CrackedWall>("GS_CrackedWall", new Vector3(0f, -4f, 48f));
            wall.size = new Vector3(8f, 6f, 0.8f);
            wall.Layout();
            s.SideWalls(0f, 52f, -9f, 16f);

            s.CP(7, 2f, PlayerSize.Normal);
            s.Sign("Glass holds SMALL and NORMAL.\nNot BIG.", new Vector3(0f, 3.5f, 4f), 3f);
            s.Sign("Land on the seesaw as BIG", new Vector3(0f, 3.6f, 16.5f), 3f);
            s.Sign("Use the crate as a step", new Vector3(-1.2f, 3.6f, 31.9f), 2.5f);
            s.Sign("Sometimes BIG is the answer", new Vector3(0f, 5.4f, 35.6f), 3f);
            s.Sign("SPRINT into cracked walls as BIG", new Vector3(0f, 0.6f, 44f), 3f);
        }

        // 8. FINALE - ALARM ESCAPE (120 s): vent -> updraft -> slam -> heavy crate on plate -> timed sprint -> wind -> exit.
        private static void BuildS8(Transform level)
        {
            var s = new Sec(level, 8, "Alarm Escape", new Vector3(0f, -5f, 250f));
            // upper part (y 0)
            s.Floor(-HW, HW, 0f, 22f);
            s.Floor(-HW, HW, 28f, 30.5f);
            s.Vent(new Vector3(0f, 0f, 12.75f), 8f, 12f);
            s.Updraft(new Vector3(0f, 0f, 20f), 10f);  // z 18.75..21.25
            s.Slab<ReinforcedFloor>("GS_ReinforcedFloor", new Vector3(0f, 0f, 25f), new Vector2(8f, 6f)); // z 22..28
            s.CrossWall("EndWall", -1f, 16f, 30.5f, 31f);
            s.SideWalls(0f, 31f, -1f, 16f);

            // lower part (y -7)
            s.Box("LowerFloor", new Vector3(-HW, -8f, 20f), new Vector3(HW, -7f, 62f), GSMaterials.LabFloor);
            s.Box("LowerFloor", new Vector3(-HW, -8f, 74f), new Vector3(HW, -7f, 84f), GSMaterials.LabFloor);
            s.CrossWall("LowerBackWall", -8f, -1f, 19.5f, 20f);
            s.Place<PushCrate>("GS_CrateHeavy", new Vector3(-2f, -6.2f, 32f));
            var hold = s.Plate(new Vector3(-1.7f, -7f, 40.4f), new Vector2(4.6f, 4f), 3, PressurePlate.Mode.Hold);
            s.Wall("CrossWallFill", -HW - WallT, 0.2f, -7f, 5f, 42.5f, 44f);
            s.Door(new Vector3(2.1f, -7f, 43.25f), 3.8f, 12f, hold);
            var timed = s.Plate(new Vector3(0f, -7f, 47.5f), new Vector2(3f, 3f), 3, PressurePlate.Mode.Timed, 4.5f); // 10 m to door D
            s.Door(new Vector3(0f, -7f, 58.25f), 8f, 12f, timed);
            s.Box("WindWalkway", new Vector3(-1.5f, -8f, 62f), new Vector3(1.5f, -7f, 74f), GSMaterials.Platform);
            s.Box("PitFloor", new Vector3(-HW, -17f, 62f), new Vector3(HW, -16.5f, 74f), GSMaterials.Pit);
            s.Kill(-HW, HW, -16f, -9.5f, 62f, 74f);
            var wind = s.Place<WindGust>("GS_WindGust", new Vector3(0f, -5.5f, 68f), 90f);
            wind.size = new Vector3(12f, 7f, 8f);
            wind.Layout();
            var exit = s.Place<LevelExit>("GS_LevelExit", new Vector3(0f, -7f, 80f));
            exit.size = new Vector3(8f, 5f, 4f);
            exit.Layout();
            s.CrossWall("LowerEndWall", -8f, 8f, 84f, 84.5f);
            s.SideWalls(19.5f, 84.5f, -17f, 9f);

            var cp = s.CP(8, 2f, PlayerSize.Normal);
            s.Sign("ALARM!  Get out before lockdown", new Vector3(0f, 4f, 5f), 3.5f);
            s.Sign("EXIT >>", new Vector3(0f, -3.5f, 60f), 3f);

            // alarm: red point lights + wall beacons
            var alarm = s.Root.gameObject.AddComponent<FinaleAlarm>();
            alarm.startCheckpoint = cp;
            alarm.duration = 120f;
            var lightPositions = new[]
            {
                new Vector3(0f, 6f, 6f), new Vector3(0f, 6f, 24f), new Vector3(0f, -2f, 34f),
                new Vector3(0f, -2f, 50f), new Vector3(0f, -2f, 68f), new Vector3(0f, -2f, 79f),
            };
            foreach (var pos in lightPositions)
            {
                var l = new GameObject("AlarmLight").AddComponent<Light>();
                l.transform.SetParent(s.Root, false);
                l.transform.localPosition = pos;
                l.type = LightType.Point;
                l.color = new Color(1f, 0.15f, 0.1f);
                l.range = 18f;
                l.intensity = 6f;
                l.enabled = false;
                alarm.alarmLights.Add(l);
                foreach (float x in new[] { -HW + 0.06f, HW - 0.06f })
                {
                    var b = s.Box("AlarmBeacon", new Vector3(x - 0.1f, pos.y - 0.25f, pos.z - 0.4f), new Vector3(x + 0.1f, pos.y + 0.25f, pos.z + 0.4f), GSMaterials.Light);
                    Object.DestroyImmediate(b.GetComponent<Collider>());
                    GameObjectUtility.SetStaticEditorFlags(b, 0);
                    alarm.beacons.Add(b.GetComponent<Renderer>());
                }
            }
        }

        // =====================================================================

        private static void RecordPrefabOverrides(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<Component>(true))
                if (c != null && PrefabUtility.IsPartOfPrefabInstance(c))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
