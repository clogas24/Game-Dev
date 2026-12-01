using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrowthSpurt.EditorTools
{
    /// <summary>
    /// Section 3 (game flow, modes, onboarding).
    /// Tools > Growth Spurt > S3: Build Game Flow does everything below in order:
    ///   1. AudioMixer (Resources/GS_AudioMixer: Master > Music, SFX; MasterVolume / MusicVolume / SFXVolume exposed)
    ///   2. Credits text asset (only if missing; you fill it in)
    ///   3. GS_LevelHUD prefab (rebuilt) and GS_GameUI prefab (intro, pause, settings, victory, prompts, hints)
    ///   4. MainMenu scene (asks before overwriting)
    ///   5. Targeted edits to L01_Escape (see ApplyLevelEdits: finds objects by name / component, never regenerates)
    ///   6. Build Settings: MainMenu first, then L01_Escape
    /// </summary>
    public static class FlowBuilder
    {
        public const string MainMenuScenePath = GrowthSpurtSetup.ScenesDir + "/MainMenu.unity";
        public const string GameUiPrefabPath = GrowthSpurtSetup.PrefabsDir + "/GS_GameUI.prefab";
        public const string ResourcesDir = "Assets/_Project/Resources";
        public const string MixerPath = ResourcesDir + "/" + GameSettings.MixerResource + ".mixer";
        public const string CreditsPath = "Assets/_Project/Data/Credits.txt";

        // =====================================================================
        // Menu items
        // =====================================================================

        [MenuItem("Tools/Growth Spurt/S3: Build Game Flow (menu, UI, L01 edits)", priority = 30)]
        public static void BuildAllMenu()
        {
            if (!GrowthSpurtSetup.EnsureTmpResources()) return;
            if (!File.Exists(Level01Builder.ScenePath))
            {
                EditorUtility.DisplayDialog("L01_Escape not found",
                    "Run Tools > Growth Spurt > Build Level 01 Greybox once first, then run this again.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            bool menuOk = !File.Exists(MainMenuScenePath) ||
                          EditorUtility.DisplayDialog("Rebuild MainMenu?",
                              "MainMenu.unity already exists. Rebuild it from code? (Hand edits in MainMenu would be lost.)\n\n" +
                              "Choose 'Keep' to leave MainMenu alone and only do the other steps.", "Rebuild", "Keep");
            BuildAll(menuOk);
        }

        [MenuItem("Tools/Growth Spurt/S3: Apply Level Edits to L01_Escape", priority = 31)]
        public static void ApplyLevelEditsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildGameUiPrefab();
            ApplyLevelEdits();
        }

        // -executeMethod entry point
        public static void BuildAllBatch()
        {
            if (!GrowthSpurtSetup.EnsureTmpResources()) { EditorApplication.Exit(2); return; }
            BuildAll(true);
        }

        public static void BuildAll(bool buildMainMenu)
        {
            EnsureMixer();
            EnsureCredits();
            InteractablePrefabs.BuildLevelHud(true);
            BuildGameUiPrefab();
            if (buildMainMenu || !File.Exists(MainMenuScenePath)) BuildMainMenuScene();
            ApplyLevelEdits();
            SetBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Growth Spurt] S3 game flow built. Open MainMenu and press Play.");
        }

        // =====================================================================
        // 1. Audio mixer
        // =====================================================================

        /// <summary>
        /// Creates the mixer through the editor's internal AudioMixerController (there's no public API for building
        /// one). If a Unity update breaks this, create it by hand: Assets > Create > Audio Mixer in
        /// Assets/_Project/Resources named GS_AudioMixer, add groups Music and SFX under Master, and expose each
        /// group's Volume as MasterVolume / MusicVolume / SFXVolume.
        /// </summary>
        public static AudioMixer EnsureMixer()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null)
            {
                if (MixerIsComplete(existing)) return existing;
                AssetDatabase.DeleteAsset(MixerPath);
            }
            GrowthSpurtSetup.EnsureFolder(ResourcesDir);
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                Assembly editor = typeof(Editor).Assembly;
                Type controllerType = editor.GetType("UnityEditor.Audio.AudioMixerController", true);
                Type pathType = editor.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);

                object controller = controllerType.GetMethod("CreateMixerControllerAtPath", flags).Invoke(null, new object[] { MixerPath });
                object master = controllerType.GetProperty("masterGroup", flags).GetValue(controller);
                MethodInfo createGroup = controllerType.GetMethod("CreateNewGroup", flags);
                MethodInfo addChild = controllerType.GetMethod("AddChildToParent", flags);
                MethodInfo expose = controllerType.GetMethod("AddExposedParameter", flags);

                var names = new Dictionary<GUID, string>();
                void Expose(object group, string parameter)
                {
                    var volume = (GUID)group.GetType().GetMethod("GetGUIDForVolume", flags).Invoke(group, null);
                    object path = Activator.CreateInstance(pathType, flags, null, new[] { group, volume }, null);
                    expose.Invoke(controller, new[] { path });
                    names[volume] = parameter;
                }

                Expose(master, GameSettings.MasterParam);
                foreach ((string groupName, string parameter) in new[] { ("Music", GameSettings.MusicParam), ("SFX", GameSettings.SfxParam) })
                {
                    object group = createGroup.Invoke(controller, new object[] { groupName, false });
                    addChild.Invoke(controller, new[] { group, master });
                    Expose(group, parameter);
                }

                // Exposed parameters are created as "MyExposedParam"; give each its real name.
                PropertyInfo exposedProperty = controllerType.GetProperty("exposedParameters", flags);
                var exposed = (Array)exposedProperty.GetValue(controller);
                Type exposedType = exposed.GetType().GetElementType();
                FieldInfo guidField = exposedType.GetField("guid", flags);
                FieldInfo nameField = exposedType.GetField("name", flags);
                for (int i = 0; i < exposed.Length; i++)
                {
                    object entry = exposed.GetValue(i);
                    if (!names.TryGetValue((GUID)guidField.GetValue(entry), out string n)) continue;
                    nameField.SetValue(entry, n);
                    exposed.SetValue(entry, i);
                }
                exposedProperty.SetValue(controller, exposed);

                EditorUtility.SetDirty((Object)controller);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(MixerPath);
            }
            catch (Exception e)
            {
                Debug.LogError("[Growth Spurt] Could not build the AudioMixer from code: " + (e.InnerException ?? e).Message +
                               "\nCreate it by hand (see FlowBuilder.EnsureMixer's comment) and run the menu item again.");
            }
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer != null) Debug.Log($"[Growth Spurt] AudioMixer ready at {MixerPath} (Master > Music, SFX).");
            return mixer;
        }

        private static bool MixerIsComplete(AudioMixer mixer)
        {
            if (mixer.FindMatchingGroups("Music").Length == 0 || mixer.FindMatchingGroups("SFX").Length == 0) return false;
            foreach (string p in new[] { GameSettings.MasterParam, GameSettings.MusicParam, GameSettings.SfxParam })
                if (!mixer.GetFloat(p, out _)) return false;
            return true;
        }

        // =====================================================================
        // 2. Credits
        // =====================================================================

        public static TextAsset EnsureCredits()
        {
            if (!File.Exists(CreditsPath))
            {
                GrowthSpurtSetup.EnsureFolder(Path.GetDirectoryName(CreditsPath).Replace('\\', '/'));
                File.WriteAllText(CreditsPath,
                    "<b>GROWTH SPURT</b>\n\n" +
                    "<color=#9FE8FF>Design, code and level design</color>\n[Your name]\n\n" +
                    "<color=#9FE8FF>Made with</color>\nUnity 6 · Starter Assets: Third Person (Unity Technologies)\nCinemachine · TextMesh Pro\n\n" +
                    "<color=#9FE8FF>Audio</color>\n[Added in S4]\n\n" +
                    "<color=#9FE8FF>Playtesters</color>\n[Names]\n\n" +
                    "<color=#9FE8FF>Thanks</color>\n[Names]\n");
                AssetDatabase.ImportAsset(CreditsPath);
            }
            return AssetDatabase.LoadAssetAtPath<TextAsset>(CreditsPath);
        }

        // =====================================================================
        // 3. GS_GameUI prefab (level menus and messages)
        // =====================================================================

        public static GameObject BuildGameUiPrefab()
        {
            GrowthSpurtSetup.EnsureFolder(GrowthSpurtSetup.PrefabsDir);
            var root = GSUI.Canvas("GS_GameUI", 30);
            try
            {
                var flow = root.AddComponent<LevelFlow>();

                // Messages first so the menus draw over them.
                var prompt = Message(root.transform, "Prompt", new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1100f, 96f),
                                     40f, new Color(0f, 0f, 0f, 0.62f));
                var hint = Message(root.transform, "Hint", new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1200f, 150f),
                                   38f, new Color(0.03f, 0.14f, 0.2f, 0.82f));

                var intro = BuildIntro(root.transform);
                var pause = BuildPause(root.transform);
                var settings = BuildSettingsPanel(root.transform);
                var victory = BuildVictory(root.transform);

                GSUI.SetRef(flow, "intro", intro);
                GSUI.SetRef(flow, "pause", pause);
                GSUI.SetRef(flow, "settings", settings);
                GSUI.SetRef(flow, "victory", victory);
                GSUI.SetRef(flow, "prompt", prompt);
                GSUI.SetRef(flow, "hint", hint);

                return PrefabUtility.SaveAsPrefabAsset(root, GameUiPrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static ScreenMessage Message(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, Color bg)
        {
            var rt = GSUI.Rect(name, parent, anchor, pos, size);
            GSUI.Fill(rt.gameObject, bg, true, false);
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            var text = GSUI.Text(rt, "Text", "", fontSize, TextAlignmentOptions.Center, GSUI.TextColor);
            GrowthSpurtSetup.Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(30f, 8f);
            text.rectTransform.offsetMax = new Vector2(-30f, -8f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 20f;
            text.fontSizeMax = fontSize;
            var msg = rt.gameObject.AddComponent<ScreenMessage>();
            GSUI.SetRef(msg, "text", text);
            return msg;
        }

        private static IntroCard BuildIntro(Transform parent)
        {
            var intro = GSUI.Panel<IntroCard>(parent, "Intro", new Color(0.015f, 0.02f, 0.03f, 1f));
            var col = GSUI.Rect("Lines", intro.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1400f, 520f));
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 26f;
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            string[] lines =
            {
                "<color=#9FE8FF>GROWTH LAB · SUBLEVEL 3 · TEST BAY 7</color>",
                "Test robot <b>UNIT K-7</b> powers up with an experimental size-shift core.",
                "It can change size at will: <b>SMALL</b>, <b>NORMAL</b> or <b>BIG</b>.",
                "The lab is going into lockdown. Get K-7 out before the doors seal.",
            };
            var texts = new List<TMP_Text>();
            for (int i = 0; i < lines.Length; i++)
            {
                var t = GSUI.Text(col, $"Line{i + 1}", lines[i], i == 0 ? 34f : 46f, TextAlignmentOptions.Center, GSUI.TextColor, i == 0 ? 60f : 90f);
                t.alpha = 0f;
                texts.Add(t);
            }
            var cont = GSUI.Text(intro.transform, "Continue", "Press any key to skip", 28f, TextAlignmentOptions.Center, GSUI.MutedText);
            var crt = cont.rectTransform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, 70f);
            crt.sizeDelta = new Vector2(900f, 50f);
            GSUI.SetRefs(intro, "lines", texts.Cast<Object>().ToArray());
            GSUI.SetRef(intro, "continueText", cont);
            return intro;
        }

        private static PauseMenu BuildPause(Transform parent)
        {
            var pause = GSUI.Panel<PauseMenu>(parent, "Pause", GSUI.DimColor);
            var box = GSUI.Box(pause.transform, "Box", new Vector2(620f, 640f));
            GSUI.Text(box, "Title", "PAUSED", 60f, TextAlignmentOptions.Center, GSUI.TextColor, 90f).fontStyle = FontStyles.Bold;
            var resume = GSUI.Button(box, "Resume", "Resume");
            var cp = GSUI.Button(box, "RestartCheckpoint", "Restart from Checkpoint");
            var level = GSUI.Button(box, "RestartLevel", "Restart Level");
            var settings = GSUI.Button(box, "Settings", "Settings");
            var menu = GSUI.Button(box, "MainMenu", "Main Menu");
            GSUI.SetRef(pause, "resume", resume);
            GSUI.SetRef(pause, "restartCheckpoint", cp);
            GSUI.SetRef(pause, "restartLevel", level);
            GSUI.SetRef(pause, "settings", settings);
            GSUI.SetRef(pause, "mainMenu", menu);
            GSUI.SetRef(pause, "firstSelected", resume);
            return pause;
        }

        /// <summary>The same settings panel is built into the level UI and the main menu.</summary>
        public static SettingsPanel BuildSettingsPanel(Transform parent)
        {
            var panel = GSUI.Panel<SettingsPanel>(parent, "Settings", GSUI.DimColor);
            var box = GSUI.Box(panel.transform, "Box", new Vector2(1000f, 760f), 22f, 48);
            GSUI.Text(box, "Title", "SETTINGS", 56f, TextAlignmentOptions.Center, GSUI.TextColor, 84f).fontStyle = FontStyles.Bold;

            Slider SliderRow(string label, string field, string valueField)
            {
                var row = GSUI.Row(box, label.Replace(" ", "") + "Row", 56f);
                GSUI.Text(row, "Label", label, 32f, TextAlignmentOptions.MidlineLeft, GSUI.TextColor, 56f, 320f);
                var s = GSUI.Slider(row, "Slider");
                var value = GSUI.Text(row, "Value", "100%", 30f, TextAlignmentOptions.MidlineRight, GSUI.MutedText, 56f, 130f);
                GSUI.SetRef(panel, field, s);
                GSUI.SetRef(panel, valueField, value);
                return s;
            }

            Toggle ToggleRow(string label, string field)
            {
                var row = GSUI.Row(box, label.Replace(" ", "") + "Row", 56f);
                GSUI.Text(row, "Label", label, 32f, TextAlignmentOptions.MidlineLeft, GSUI.TextColor, 56f, 320f);
                var t = GSUI.Toggle(row, "Toggle");
                GSUI.Text(row, "Spacer", "", 10f, TextAlignmentOptions.Center, GSUI.TextColor, 56f, 530f);
                GSUI.SetRef(panel, field, t);
                return t;
            }

            var master = SliderRow("Master volume", "master", "masterValue");
            SliderRow("Music volume", "music", "musicValue");
            SliderRow("SFX volume", "sfx", "sfxValue");
            SliderRow("Mouse sensitivity", "sensitivity", "sensitivityValue");
            ToggleRow("Invert Y", "invertY");
            ToggleRow("Fullscreen", "fullscreen");
            var back = GSUI.Button(box, "Back", "Back", -1f, 72f);
            GSUI.SetRef(panel, "back", back);
            GSUI.SetRef(panel, "firstSelected", master);
            return panel;
        }

        private static VictoryScreen BuildVictory(Transform parent)
        {
            var victory = GSUI.Panel<VictoryScreen>(parent, "Victory", new Color(0.02f, 0.05f, 0.04f, 0.9f));
            var title = GSUI.Text(victory.transform, "Title", "ESCAPED", 150f, TextAlignmentOptions.Center, new Color(0.45f, 1f, 0.6f));
            title.fontStyle = FontStyles.Bold;
            var trt = title.rectTransform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0f, 270f);
            trt.sizeDelta = new Vector2(1600f, 200f);

            var stats = GSUI.Text(victory.transform, "Stats", "", 52f, TextAlignmentOptions.Center, GSUI.TextColor);
            var srt = stats.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(0f, 40f);
            srt.sizeDelta = new Vector2(1000f, 240f);
            stats.lineSpacing = 20f;

            var row = GSUI.Rect("Buttons", victory.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -230f), new Vector2(1240f, 84f));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 30f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var again = GSUI.Button(row, "PlayAgain", "Play Again", 380f, 80f);
            var tt = GSUI.Button(row, "Next", "Next Alarm", 380f, 80f); // label set at runtime (Time Trial / Next Alarm / Level Select)
            var menu = GSUI.Button(row, "MainMenu", "Main Menu", 380f, 80f);

            GSUI.SetRef(victory, "title", title);
            GSUI.SetRef(victory, "stats", stats);
            GSUI.SetRef(victory, "playAgain", again);
            GSUI.SetRef(victory, "next", tt);
            GSUI.SetRef(victory, "mainMenu", menu);
            GSUI.SetRef(victory, "firstSelected", again);
            return victory;
        }

        // =====================================================================
        // 4. Main menu scene
        // =====================================================================

        public static void BuildMainMenuScene()
        {
            var credits = EnsureCredits();
            GrowthSpurtSetup.EnsureFolder(GrowthSpurtSetup.ScenesDir);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- lighting ----------
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            var sky = AssetDatabase.LoadAssetAtPath<Material>(GrowthSpurtSetup.SkyboxPath);
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.68f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.45f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.2f, 0.22f);

            BuildBackdrop();

            // ---------- camera (sways slowly side to side) + post-processing ----------
            var pivot = new GameObject("CameraPivot").transform;
            pivot.position = new Vector3(0f, 0f, 2f);
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(pivot, false);
            camGo.transform.localPosition = new Vector3(-3.5f, 3.2f, -11f);
            camGo.transform.LookAt(pivot.position + new Vector3(3f, 2f, 0f));
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.farClipPlane = 200f;
            FinalPolishBuilder.EnablePost(cam);
            FinalPolishBuilder.EnsurePostVolume(null);

            CreateEventSystem();

            // ---------- UI ----------
            var canvas = GSUI.Canvas("MenuUI", 0);
            var menu = canvas.AddComponent<MainMenu>();

            // Title treatment: small "GROWTH" over a big glowing gradient "SPURT".
            var growth = GSUI.Text(canvas.transform, "TitleGrowth", "GROWTH", 92f, TextAlignmentOptions.BottomLeft, Color.white);
            growth.characterSpacing = 18f;
            growth.outlineWidth = 0.1f;
            growth.outlineColor = new Color32(10, 14, 20, 255);
            Place(growth.rectTransform, new Vector2(0f, 1f), new Vector2(112f, -60f), new Vector2(1400f, 110f));
            var spurt = GSUI.Text(canvas.transform, "TitleSpurt", "SPURT", 190f, TextAlignmentOptions.TopLeft, Color.white);
            spurt.enableVertexGradient = true;
            spurt.colorGradient = new VertexGradient(new Color(0.55f, 1f, 0.85f), new Color(0.45f, 0.95f, 1f),
                                                     new Color(0.2f, 0.75f, 0.55f), new Color(0.15f, 0.6f, 0.85f));
            var glow = FinalPolishBuilder.TitleGlowMaterial();
            if (glow != null) spurt.fontSharedMaterial = glow;
            Place(spurt.rectTransform, new Vector2(0f, 1f), new Vector2(104f, -150f), new Vector2(1400f, 210f));
            var subtitle = GSUI.Text(canvas.transform, "Subtitle", "Unit K-7 has to get out. Size is the only tool.", 34f,
                                     TextAlignmentOptions.TopLeft, new Color(0.78f, 0.95f, 0.9f));
            Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(116f, -360f), new Vector2(1400f, 60f));

            var main = GrowthSpurtSetup.NewUI("Main", canvas.transform);
            Place(main, new Vector2(0f, 0.5f), new Vector2(110f, -170f), new Vector2(520f, 470f));
            var group = main.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            var mainPanel = main.gameObject.AddComponent<UIPanel>();
            var v = main.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 16f;
            v.childAlignment = TextAnchor.UpperLeft;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            var story = GSUI.Button(main, "StoryMode", "Story Mode", -1f, 76f, 36f);
            var timeTrial = GSUI.Button(main, "TimeTrial", "Time Trial", -1f, 76f, 36f);
            var settingsButton = GSUI.Button(main, "Settings", "Settings", -1f, 76f, 36f);
            var creditsButton = GSUI.Button(main, "Credits", "Credits", -1f, 76f, 36f);
            var quit = GSUI.Button(main, "Quit", "Quit", -1f, 76f, 36f);
            GSUI.SetRef(mainPanel, "firstSelected", story);

            var footer = GSUI.Text(canvas.transform, "Controls", "Arrows / Left Stick: choose     Enter / A: select     Esc / B: back",
                                   22f, TextAlignmentOptions.BottomLeft, GSUI.MutedText);
            Place(footer.rectTransform, new Vector2(0f, 0f), new Vector2(110f, 44f), new Vector2(1400f, 40f));

            var settings = BuildSettingsPanel(canvas.transform);

            // Credits: scrollable (keys / stick / wheel) list read from Data/Credits.txt.
            var creditsPanel = GSUI.Panel<UIPanel>(canvas.transform, "Credits", GSUI.DimColor);
            var box = GSUI.Box(creditsPanel.transform, "Box", new Vector2(1100f, 860f), 16f, 44);
            GSUI.Text(box, "Title", "CREDITS", 56f, TextAlignmentOptions.Center, GSUI.TextColor, 80f).fontStyle = FontStyles.Bold;
            var scrollRt = GrowthSpurtSetup.NewUI("Scroll", box);
            GSUI.Size(scrollRt.gameObject, -1f, 560f);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            var viewport = GSUI.Stretch("Viewport", scrollRt);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = GrowthSpurtSetup.NewUI("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var cv = content.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.childControlWidth = cv.childControlHeight = true;
            cv.childForceExpandWidth = true;
            cv.childForceExpandHeight = false;
            cv.padding = new RectOffset(10, 10, 0, 20);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var body = GSUI.Text(content, "Body", "", 27f, TextAlignmentOptions.Top, GSUI.TextColor);
            body.lineSpacing = 8f;
            scroll.viewport = viewport;
            scroll.content = content;
            var scrollHint = GSUI.Text(box, "ScrollHint", "Up / Down or mouse wheel to scroll", 22f, TextAlignmentOptions.Center, GSUI.MutedText, 34f);
            var creditsBack = GSUI.Button(box, "Back", "Back", -1f, 70f);
            GSUI.SetRef(creditsPanel, "firstSelected", creditsBack);
            var scroller = creditsPanel.gameObject.AddComponent<CreditsScroller>();
            GSUI.SetRef(scroller, "scroll", scroll);

            GSUI.SetRef(menu, "mainPanel", mainPanel);
            GSUI.SetRef(menu, "settings", settings);
            GSUI.SetRef(menu, "credits", creditsPanel);
            GSUI.SetRef(menu, "creditsBody", body);
            GSUI.SetRef(menu, "creditsText", credits);
            GSUI.SetRef(menu, "story", story);
            GSUI.SetRef(menu, "timeTrial", timeTrial);
            GSUI.SetRef(menu, "settingsButton", settingsButton);
            GSUI.SetRef(menu, "creditsButton", creditsButton);
            GSUI.SetRef(menu, "quit", quit);
            GSUI.SetRef(menu, "creditsBack", creditsBack);
            GSUI.SetRef(menu, "cameraPivot", pivot);
            AlarmLevelsBuilder.BuildLevelSelect(menu); // S5: Time Trial level select (Alarm 1-3)

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            Debug.Log($"[Growth Spurt] Built {MainMenuScenePath}.");
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        /// <summary>Greybox lab room: floor, walls, a serum tank, three size silhouettes, crates and a running fan.</summary>
        private static void BuildBackdrop()
        {
            var root = new GameObject("LabBackdrop").transform;
            Cube(root, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f), GSMaterials.LabFloor);
            Cube(root, "BackWall", new Vector3(0f, 6f, 12f), new Vector3(40f, 12f, 1f), GSMaterials.LabWall);
            Cube(root, "LeftWall", new Vector3(-14f, 6f, 0f), new Vector3(1f, 12f, 40f), GSMaterials.LabWall);
            Cube(root, "RightWall", new Vector3(14f, 6f, 0f), new Vector3(1f, 12f, 40f), GSMaterials.LabWall);
            Cube(root, "HazardStripe", new Vector3(0f, 0.01f, 5.5f), new Vector3(20f, 0.02f, 0.4f), GSMaterials.Hazard).GetComponent<Collider>().enabled = false;

            // serum tank
            var tank = Prim(root, PrimitiveType.Cylinder, "SerumTank", new Vector3(7f, 2.5f, 7.5f), new Vector3(3f, 2.5f, 3f), GSMaterials.Glass);
            Object.DestroyImmediate(tank.GetComponent<Collider>());
            var serum = Prim(root, PrimitiveType.Cylinder, "Serum", new Vector3(7f, 1.9f, 7.5f), new Vector3(2.6f, 1.9f, 2.6f), GSMaterials.Light);
            Object.DestroyImmediate(serum.GetComponent<Collider>());
            Cube(root, "TankBase", new Vector3(7f, 0.15f, 7.5f), new Vector3(3.6f, 0.3f, 3.6f), GSMaterials.Trim);
            Cube(root, "TankLid", new Vector3(7f, 5.1f, 7.5f), new Vector3(3.4f, 0.3f, 3.4f), GSMaterials.Trim);

            // Unit K-7 on a pedestal, cycling Small -> Normal -> Big (MenuRobot), lit by a key light.
            Cube(root, "Pedestal", new Vector3(2.6f, 0.1f, 2.2f), new Vector3(3.2f, 0.2f, 3.2f), GSMaterials.Trim);
            Cube(root, "PedestalRing", new Vector3(2.6f, 0.205f, 2.2f), new Vector3(2.8f, 0.01f, 2.8f), GSMaterials.Light).GetComponent<Collider>().enabled = false;
            var robot = FinalPolishBuilder.CreateMenuRobot(root, new Vector3(2.6f, 0.2f, 2.2f), 205f);
            if (robot == null) Debug.LogWarning("[Growth Spurt] GS_Player prefab missing: the menu has no robot.");
            var key = new GameObject("RobotKeyLight").AddComponent<Light>();
            key.transform.SetParent(root, false);
            key.transform.localPosition = new Vector3(-0.5f, 6f, -2f);
            key.transform.LookAt(new Vector3(2.6f, 1.5f, 2.2f));
            key.type = LightType.Spot;
            key.spotAngle = 50f;
            key.range = 14f;
            key.intensity = 25f;
            key.color = new Color(0.9f, 0.95f, 1f);

            // emissive light strip low on the back wall (kept clear of the title over the upper left)
            Cube(root, "StripBack", new Vector3(6f, 1.6f, 11.45f), new Vector3(15f, 0.12f, 0.06f), FinalPolishBuilder.StripMaterial).GetComponent<Collider>().enabled = false;
            // a wall monitor with status text, right of the tank (clear of the menu text)
            FinalPolishBuilder.Monitor(root, new Vector3(10.5f, 3.4f, 11.45f), 180f, "TEST BAY 7\n<size=60%>UNIT K-7: <color=#FF5A4A>ACTIVE</color></size>");

            Cube(root, "CrateSmall", new Vector3(-6.5f, 0.5f, 6f), Vector3.one, GSMaterials.CrateLight);
            Cube(root, "CrateHeavy", new Vector3(-8.5f, 0.8f, 8f), Vector3.one * 1.6f, GSMaterials.CrateHeavy);
            Cube(root, "CrateStack", new Vector3(-8.3f, 2.1f, 8.1f), Vector3.one, GSMaterials.CrateLight);

            var fanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractablePrefabs.PathOf("GS_Updraft"));
            if (fanPrefab != null)
            {
                var fan = (GameObject)PrefabUtility.InstantiatePrefab(fanPrefab, root);
                fan.transform.localPosition = new Vector3(-3f, 0f, 8.5f);
                var u = fan.GetComponent<Updraft>();
                u.height = 6f;
                u.Layout();
                foreach (var comp in fan.GetComponentsInChildren<Component>(true))
                    if (comp != null) PrefabUtility.RecordPrefabInstancePropertyModifications(comp);
            }

            FinalPolishBuilder.BakeWorldUVs(root, FinalPolishBuilder.MenuMeshesPath);

            var light = new GameObject("TankGlow").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = new Vector3(7f, 3f, 5.5f);
            light.type = LightType.Point;
            light.color = new Color(0.4f, 1f, 0.7f);
            light.range = 12f;
            light.intensity = 3f;
        }

        private static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat) =>
            Prim(parent, PrimitiveType.Cube, name, pos, scale, mat);

        private static GameObject Prim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateEventSystem()
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            return go;
        }

        // =====================================================================
        // 5. Targeted edits to L01_Escape (never regenerates the scene)
        // =====================================================================

        private class EditLog
        {
            public readonly List<string> Lines = new List<string>();
            public void Add(string s) { Lines.Add(s); Debug.Log("[Growth Spurt] L01 edit: " + s); }
        }

        /// <summary>
        /// Opens L01_Escape and changes only these objects (all found by name or component; re-running is safe):
        ///  - adds GS_GameUI (prefab) and EventSystem at the scene root if missing;
        ///  - adds TeachPrompt objects under sections 1-3 and AdaptiveHint objects under sections 4-7 (updated in place if present);
        ///  - removes / shortens the WorldSigns that duplicate a prompt, and fixes the S5 timed-plate sign's seconds,
        ///    but only signs whose text still matches what the S2 builder wrote (hand-edited signs are left alone).
        /// </summary>
        public static List<string> ApplyLevelEdits()
        {
            var log = new EditLog();
            if (!File.Exists(Level01Builder.ScenePath))
            {
                Debug.LogError("[Growth Spurt] L01_Escape.unity not found. Run Build Level 01 Greybox first.");
                return log.Lines;
            }
            var gameUi = AssetDatabase.LoadAssetAtPath<GameObject>(GameUiPrefabPath) ?? BuildGameUiPrefab();
            Scene scene = EditorSceneManager.OpenScene(Level01Builder.ScenePath, OpenSceneMode.Single);

            // ---------- root objects ----------
            if (Object.FindAnyObjectByType<LevelFlow>(FindObjectsInactive.Include) == null)
            {
                var ui = (GameObject)PrefabUtility.InstantiatePrefab(gameUi, scene);
                ui.name = "GS_GameUI";
                log.Add("added GS_GameUI (prefab instance) at the scene root");
            }
            if (Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
            {
                CreateEventSystem();
                log.Add("added EventSystem (InputSystemUIInputModule) at the scene root");
            }

            var sections = Object.FindObjectsByType<LevelSection>(FindObjectsInactive.Include).ToDictionary(s => s.index);
            LevelSection Sec(int i)
            {
                if (sections.TryGetValue(i, out var s)) return s;
                Debug.LogWarning($"[Growth Spurt] L01: no LevelSection with index {i}; skipped its edits.");
                return null;
            }

            // ---------- prompts (Story Mode teach moments, sections 1-3) ----------
            if (Sec(1) is { } s1)
            {
                Prompt(log, s1, "Prompt_Move", GameAction.Move, "{move}  Move        {look}  Look", new Vector3(0f, 0f, 0f), new Vector3(8f, 6f, 6f));
                Prompt(log, s1, "Prompt_Jump", GameAction.Jump, "Press {jump} to JUMP", new Vector3(0f, 0f, 9.5f), new Vector3(8f, 6f, 5f));
                Prompt(log, s1, "Prompt_Sprint", GameAction.Sprint, "Hold {sprint} to SPRINT and jump further", new Vector3(0f, 0f, 15.75f), new Vector3(8f, 6f, 4.5f));
                EditSign(log, s1, "WASD - move     MOUSE - look\nSPACE - jump", null);
                EditSign(log, s1, "Hold SHIFT to sprint\nfor longer jumps", null);
            }
            if (Sec(2) is { } s2)
            {
                Prompt(log, s2, "Prompt_Shrink", GameAction.Shrink, "Press {shrink} to SHRINK", new Vector3(0f, 0f, 6f), new Vector3(8f, 6f, 8f));
                EditSign(log, s2, "Q - SHRINK", null);
            }
            if (Sec(3) is { } s3)
            {
                Prompt(log, s3, "Prompt_Grow", GameAction.Grow, "Press {grow} to GROW", new Vector3(0f, 0f, 4f), new Vector3(8f, 6f, 6f));
                var bigJump = Prompt(log, s3, "Prompt_BigJump", GameAction.Jump, "As BIG, press {jump} to break cracked floors",
                                     new Vector3(0f, 0f, 18.5f), new Vector3(8f, 8f, 5f));
                bigJump.requireSize = true;
                bigJump.requiredSize = PlayerSize.Big;
                EditSign(log, s3, "E - GROW", null);
                EditSign(log, s3, "Cracked floor:\nJUMP on it as BIG", "Cracked floor");
            }

            // ---------- adaptive hints (Story Mode, sections 4-7) ----------
            if (Sec(4) is { } s4)
            {
                var h = Hint(log, s4, "Hint_MidAirGrow", 2, "Grow while you're in the air: ride the updraft as SMALL, then press {grow} twice to SLAM");
                h.intactSlab = s4.GetComponentInChildren<ReinforcedFloor>(true);
            }
            if (Sec(5) is { } s5)
            {
                var timed = s5.GetComponentsInChildren<PressurePlate>(true).FirstOrDefault(p => p.mode == PressurePlate.Mode.Timed);
                var door = timed != null ? s5.GetComponentsInChildren<Door>(true).FirstOrDefault(d => d.plates.Contains(timed)) : null;
                float delay = timed != null ? timed.releaseDelay : 5f;
                var h = Hint(log, s5, "Hint_TimedPlate", 2, $"Shrink with {{shrink}} while still on the plate, then hold {{sprint}}: the door stays open {delay:0.#} s");
                h.timedPlate = timed;
                h.timedDoor = door;
                h.areaCenter = new Vector3(0f, 6f, 8f);
                h.area = new Vector3(9f, 14f, 22f);
                var crate = Hint(log, s5, "Hint_HeavyCrate", 2, "Only BIG can push the heavy crate. Push it onto the plate, then shrink to fit the door");
                crate.areaCenter = new Vector3(0f, 6f, 28f);
                crate.area = new Vector3(9f, 14f, 16f);
                EditSign(log, s5, "TIMED plate: the door stays open\n4 s after you step off", $"TIMED plate: the door stays open\n{delay:0.#} s after you step off");
            }
            if (Sec(6) is { } s6)
            {
                var h = Hint(log, s6, "Hint_Wind", 2, "Be BIG while the wind blows. Cross the glass as NORMAL right after a gust ends");
                h.areaCenter = new Vector3(0f, -3f, 18f);
                h.area = new Vector3(10f, 16f, 26f);
            }
            if (Sec(7) is { } s7)
            {
                var glass = Hint(log, s7, "Hint_GlassBridge", 2, "Glass can't hold BIG. Cross the bridge as NORMAL or SMALL");
                glass.areaCenter = new Vector3(0f, -3.5f, 10f);
                glass.area = new Vector3(9f, 10f, 9f);
                var see = Hint(log, s7, "Hint_Seesaw", 2, "Jump onto the seesaw's raised end as BIG to launch the crate");
                see.seesaw = s7.GetComponentInChildren<Seesaw>(true);
                see.areaCenter = new Vector3(0f, 3f, 23f);
                see.area = new Vector3(9f, 8f, 18f);
                var top = Hint(log, s7, "Hint_BreakGlass", 2, "Stuck up here? Stand on the glass and press {grow}: BIG breaks it");
                top.areaCenter = new Vector3(0f, 4.5f, 36f);
                top.area = new Vector3(9f, 6f, 8.5f);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Growth Spurt] L01_Escape: {log.Lines.Count} edits applied and saved.");
            return log.Lines;
        }

        private static TeachPrompt Prompt(EditLog log, LevelSection s, string name, GameAction action, string text, Vector3 localPos, Vector3 size)
        {
            var t = s.transform.Find(name);
            bool created = t == null;
            if (created)
            {
                t = new GameObject(name).transform;
                t.SetParent(s.transform, false);
            }
            t.localPosition = localPos;
            t.localRotation = Quaternion.identity;
            var p = GrowthSpurtSetup.GetOrAdd<TeachPrompt>(t.gameObject);
            p.action = action;
            p.text = text;
            p.size = size;
            p.requireSize = false;
            EditorUtility.SetDirty(p);
            log.Add($"{(created ? "added" : "updated")} {s.name}/{name} (TeachPrompt: {action})");
            return p;
        }

        private static AdaptiveHint Hint(EditLog log, LevelSection s, string name, int failures, string text)
        {
            var t = s.transform.Find(name);
            bool created = t == null;
            if (created)
            {
                t = new GameObject(name).transform;
                t.SetParent(s.transform, false);
            }
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            var h = GrowthSpurtSetup.GetOrAdd<AdaptiveHint>(t.gameObject);
            h.section = s;
            h.failuresNeeded = failures;
            h.hint = text;
            h.areaCenter = Vector3.zero;
            h.area = Vector3.zero;
            h.intactSlab = null;
            h.timedPlate = null;
            h.timedDoor = null;
            h.seesaw = null;
            EditorUtility.SetDirty(h);
            log.Add($"{(created ? "added" : "updated")} {s.name}/{name} (AdaptiveHint after {failures} failures)");
            return h;
        }

        /// <summary>Remove (newText null) or retext the sign in this section whose text is exactly <paramref name="oldText"/>.</summary>
        private static void EditSign(EditLog log, LevelSection s, string oldText, string newText)
        {
            var sign = s.GetComponentsInChildren<WorldSign>(true).FirstOrDefault(w => w.text == oldText);
            string shortOld = oldText.Replace("\n", " / ");
            if (sign == null)
            {
                if (newText == null || !s.GetComponentsInChildren<WorldSign>(true).Any(w => w.text == newText))
                    Debug.Log($"[Growth Spurt] L01: sign \"{shortOld}\" in {s.name} not found (already edited or changed by hand); left alone.");
                return;
            }
            if (newText == null)
            {
                Object.DestroyImmediate(sign.gameObject);
                log.Add($"removed sign \"{shortOld}\" from {s.name} (a prompt teaches it now)");
                return;
            }
            sign.text = newText;
            sign.Layout();
            foreach (var c in sign.GetComponentsInChildren<Component>(true))
                if (c != null && PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            log.Add($"changed sign \"{shortOld}\" in {s.name} to \"{newText.Replace("\n", " / ")}\"");
        }

        // =====================================================================
        // 6. Build settings
        // =====================================================================

        /// <summary>Build Settings = MainMenu, L01_Escape, then the Time Trial alarm levels (only scenes that exist).</summary>
        public static void SetBuildOrder()
        {
            var ordered = new List<EditorBuildSettingsScene>();
            var paths = new List<string> { MainMenuScenePath, Level01Builder.ScenePath };
            paths.AddRange(AlarmLevelsBuilder.ScenePaths);
            foreach (var path in paths)
                if (File.Exists(path)) ordered.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = ordered.ToArray();
            Debug.Log("[Growth Spurt] Build Settings: " + string.Join(", ", ordered.Select(s => Path.GetFileNameWithoutExtension(s.path))));
        }
    }
}
