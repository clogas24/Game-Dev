using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarterAssets;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace GrowthSpurt.EditorTools
{
    /// <summary>
    /// Section 4: Tools > Growth Spurt > S4: Final Polish. Re-runnable. In order:
    ///  1. import settings for the new textures, sprites, icon and audio
    ///  2. TextMeshPro fonts from Kenney Future (CC0) -> Resources/Fonts
    ///  3. restyles the existing M_GS_* materials IN PLACE (so every scene/prefab that uses them changes) + new ones
    ///  4. Resources/GS_Assets: the runtime registry of clips, mixer groups, fonts, particle and tiled materials
    ///  5. post-processing profile (tonemapping, bloom, vignette, grade)
    ///  6. prefabs: GS_Player (audio + juice), GS_HUD (robot icons), GS_LevelHUD, GS_GameUI, interactables (vent colour, font)
    ///  7. MainMenu (rebuilt; asks first in the editor)
    ///  8. targeted L01_Escape edits (ApplyLevelEdits lists everything it touches)
    ///  9. Player Settings, quality (VSync, laptop-friendly URP settings) and Build Settings (MainMenu, L01_Escape only)
    /// </summary>
    public static class FinalPolishBuilder
    {
        private const string Root = "Assets/_Project";
        private const string TexDir = Root + "/Art/Textures";
        private const string UIDir = Root + "/Art/UI";
        private const string FontSrcDir = Root + "/Art/Fonts/Kenney_Fonts";
        private const string FontsDir = Root + "/Resources/Fonts";
        private const string AudioDir = Root + "/Audio";
        private const string SettingsDir = Root + "/Settings";
        private const string MeshesDir = Root + "/Art/Meshes";
        public const string AssetsPath = Root + "/Resources/GS_Assets.asset";
        public const string PostProfilePath = SettingsDir + "/GS_PostProfile.asset";
        public const string LevelMeshesPath = MeshesDir + "/L01_WorldUVBoxes.asset";
        public const string MenuMeshesPath = MeshesDir + "/MainMenu_WorldUVBoxes.asset";
        public const string IconPath = UIDir + "/Icon_GrowthSpurt.png";
        private const string TitleMaterialPath = FontsDir + "/GS_Future Title Glow.mat";
        private const string DressingName = "S4_Dressing";

        // =====================================================================
        // Menu items
        // =====================================================================

        [MenuItem("Tools/Growth Spurt/S4: Final Polish (art, audio, juice, L01 edits)", priority = 40)]
        public static void BuildAllMenu()
        {
            if (!GrowthSpurtSetup.EnsureTmpResources()) return;
            if (!File.Exists(Level01Builder.ScenePath))
            {
                EditorUtility.DisplayDialog("L01_Escape not found", "Run Build Level 01 Greybox and S3: Build Game Flow first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            bool menu = !File.Exists(FlowBuilder.MainMenuScenePath) ||
                        EditorUtility.DisplayDialog("Rebuild MainMenu?",
                            "S4 restyles the main menu (title, robot, lab backdrop, scrollable credits). Rebuild MainMenu.unity from code? " +
                            "Hand edits in MainMenu would be lost.\n\nL01_Escape is never rebuilt: it only gets targeted edits.", "Rebuild", "Keep");
            BuildAll(menu);
        }

        [MenuItem("Tools/Growth Spurt/S4: Apply Level Dressing to L01_Escape", priority = 41)]
        public static void ApplyLevelEditsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ApplyLevelEdits();
        }

        public static void BuildAllBatch()
        {
            if (!GrowthSpurtSetup.EnsureTmpResources()) { EditorApplication.Exit(2); return; }
            BuildAll(true);
        }

        public static void BuildAll(bool rebuildMenu)
        {
            ConfigureImports();
            EnsureFonts();
            EnsureMaterials();
            FlowBuilder.EnsureMixer();
            EnsureAssetsRegistry();
            EnsurePostProfile();
            WriteCredits();

            GrowthSpurtSetup.BuildPlayerPrefab();
            RestyleSizeHud();
            InteractablePrefabs.BuildLevelHud(true);
            FlowBuilder.BuildGameUiPrefab();
            RestyleInteractablePrefabs();

            if (rebuildMenu || !File.Exists(FlowBuilder.MainMenuScenePath)) FlowBuilder.BuildMainMenuScene();
            ApplyLevelEdits();
            ProjectSettingsPass();
            AssetDatabase.SaveAssets();
            Debug.Log("[Growth Spurt] S4 final polish done. Open MainMenu and press Play.");
        }

        // =====================================================================
        // 1. Imports
        // =====================================================================

        private static void ConfigureImports()
        {
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                bool normal = path.EndsWith("_N.png");
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (ti.anisoLevel != 4) { ti.anisoLevel = 4; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            foreach (var name in new[] { "UI_Button.png", "UI_SizeRobot.png" })
            {
                var ti = AssetImporter.GetAtPath($"{UIDir}/{name}") as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                if (name == "UI_Button.png") ti.spriteBorder = new Vector4(20, 20, 20, 20);
                ti.SaveAndReimport();
            }
            if (AssetImporter.GetAtPath(IconPath) is TextureImporter icon && icon.textureType != TextureImporterType.Default)
            {
                icon.textureType = TextureImporterType.Default;
                icon.SaveAndReimport();
            }

            // Audio: music streams (big files), loops decompress on load (seamless), the rest compressed in memory.
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ai = (AudioImporter)AssetImporter.GetAtPath(path);
                var s = ai.defaultSampleSettings;
                bool music = path.Contains("/Music/");
                bool loop = Path.GetFileName(path).StartsWith("loop_");
                s.loadType = music ? AudioClipLoadType.Streaming : loop ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = music ? 0.6f : 0.75f;
                ai.defaultSampleSettings = s;
                ai.forceToMono = !music;
                ai.loadInBackground = music;
                ai.SaveAndReimport();
            }
        }

        // =====================================================================
        // 2. Fonts (Kenney Future, CC0)
        // =====================================================================

        private static void EnsureFonts()
        {
            GrowthSpurtSetup.EnsureFolder(FontsDir);
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            EnsureFont(GSUI.FontPath, $"{FontSrcDir}/Kenney Future.ttf", fallback);
            EnsureFont(GSUI.FontNarrowPath, $"{FontSrcDir}/Kenney Future Narrow.ttf", fallback);
            TitleGlowMaterial();
        }

        private static void EnsureFont(string assetPath, string sourcePath, TMP_FontAsset fallback)
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath) != null) return;
            var source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (source == null)
            {
                Debug.LogWarning($"[Growth Spurt] Font {sourcePath} is missing; text keeps the TextMeshPro default font.");
                return;
            }
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            if (font == null) return;
            var chars = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) chars.Append(c);
            chars.Append("·–—’“”…×°→←↑↓");
            font.TryAddCharacters(chars.ToString(), out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"[Growth Spurt] {Path.GetFileName(sourcePath)} has no glyph for '{missing}' (falls back to LiberationSans).");
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            if (fallback != null) font.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            string name = Path.GetFileNameWithoutExtension(assetPath);
            font.name = name;
            AssetDatabase.CreateAsset(font, assetPath);
            font.material.name = name + " Material";
            font.atlasTexture.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(font.material, font);
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The title's glowing material (underlay) for the Kenney Future font.</summary>
        public static Material TitleGlowMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(TitleMaterialPath);
            if (existing != null) return existing;
            var font = GSUI.Font;
            if (font == null) return null;
            var m = new Material(font.material) { name = "GS_Future Title Glow" };
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0.1f, 0.9f, 0.7f, 0.55f));
            m.SetFloat("_UnderlayDilate", 0.6f);
            m.SetFloat("_UnderlaySoftness", 0.8f);
            m.SetFloat("_OutlineWidth", 0.08f);
            m.SetColor("_OutlineColor", new Color(0.02f, 0.06f, 0.08f, 1f));
            m.EnableKeyword("OUTLINE_ON");
            AssetDatabase.CreateAsset(m, TitleMaterialPath);
            return m;
        }

        // =====================================================================
        // 3. Materials: clean sci-fi lab, colour-coded by function
        // =====================================================================

        public static Material StripMaterial => Emissive("M_GS_LightStrip", new Color(0.9f, 0.96f, 1f), 3.2f);
        // dark teal glass so the bright monitor text stays readable
        public static Material ScreenMaterial => Emissive("M_GS_Screen", new Color(0.03f, 0.16f, 0.16f), 1.1f);
        public static Material VentMaterial => Lit("M_GS_Vent", new Color(0.1f, 0.72f, 0.7f), 0.1f, 0.55f);
        public static Material PipeMaterial => Lit("M_GS_Pipe", new Color(0.42f, 0.48f, 0.56f), 0.6f, 0.55f);
        public static Material MonitorMaterial => Lit("M_GS_MonitorFrame", new Color(0.1f, 0.11f, 0.13f), 0.3f, 0.6f);

        private static void EnsureMaterials()
        {
            Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{n}.png");

            Style(GSMaterials.LabWall, new Color(0.92f, 0.94f, 0.97f), T("T_LabWall_A"), T("T_LabWall_N"), 0f, 0.35f);
            Style(GSMaterials.LabFloor, Color.white, T("T_LabFloor_A"), T("T_LabFloor_N"), 0f, 0.5f);
            Style(GSMaterials.Platform, new Color(0.95f, 0.97f, 1f), T("T_SteelPlate_A"), T("T_SteelPlate_N"), 0.35f, 0.55f);
            Style(GSMaterials.Pit, new Color(0.04f, 0.045f, 0.055f), null, null, 0f, 0.2f);
            Style(GSMaterials.Trim, new Color(0.2f, 0.22f, 0.26f), null, null, 0.45f, 0.5f);
            Style(GSMaterials.Hazard, Color.white, T("T_Hazard_A"), null, 0f, 0.35f);
            // function colours: plates yellow, cracked orange, glass blue, vents teal, doors amber, seesaw violet
            Style(GSMaterials.PlateTop, new Color(1f, 0.8f, 0.12f), null, null, 0.1f, 0.45f);
            Style(GSMaterials.Cracked, new Color(0.96f, 0.56f, 0.24f), null, null, 0f, 0.25f);
            Style(GSMaterials.Reinforced, new Color(0.3f, 0.33f, 0.38f), null, null, 0.4f, 0.5f);
            Style(GSMaterials.DoorPanel, new Color(0.98f, 0.62f, 0.16f), null, null, 0.2f, 0.5f);
            Style(GSMaterials.FanBlade, new Color(0.75f, 0.95f, 1f), null, null, 0.4f, 0.6f);
            Style(GSMaterials.Seesaw, new Color(0.6f, 0.45f, 0.85f), null, null, 0.1f, 0.4f);
            Style(GSMaterials.CrateLight, new Color(0.88f, 0.75f, 0.48f), null, null, 0f, 0.3f);
            Style(GSMaterials.CrateHeavy, new Color(0.26f, 0.28f, 0.33f), null, null, 0.5f, 0.45f);
            var glass = GSMaterials.Glass;
            glass.SetColor("_BaseColor", new Color(0.4f, 0.72f, 1f, 0.38f));
            EditorUtility.SetDirty(glass);

            // soft round particles instead of squares
            var particle = GSMaterials.Particle;
            var soft = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (soft != null && particle.HasProperty("_BaseMap")) particle.SetTexture("_BaseMap", soft);
            EditorUtility.SetDirty(particle);

            _ = StripMaterial; _ = ScreenMaterial; _ = VentMaterial; _ = PipeMaterial; _ = MonitorMaterial;
            AssetDatabase.SaveAssets();
        }

        private static void Style(Material m, Color color, Texture2D albedo, Texture2D normal, float metallic, float smoothness)
        {
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 0.8f);
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
        }

        private static Material Lit(string name, Color color, float metallic, float smoothness)
        {
            var m = GrowthSpurtSetup.Mat(name, color);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Emissive(string name, Color color, float intensity)
        {
            var m = GrowthSpurtSetup.Mat(name, color);
            m.SetColor("_BaseColor", color);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        // =====================================================================
        // 4. Runtime asset registry (Resources/GS_Assets)
        // =====================================================================

        private static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{path}");
        private static AudioClip[] Clips(params string[] paths) => paths.Select(Clip).Where(c => c != null).ToArray();

        private static void EnsureAssetsRegistry()
        {
            var a = AssetDatabase.LoadAssetAtPath<GSAssets>(AssetsPath);
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<GSAssets>();
                AssetDatabase.CreateAsset(a, AssetsPath);
            }
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(FlowBuilder.MixerPath);
            if (mixer != null)
            {
                a.sfxGroup = mixer.FindMatchingGroups("SFX").FirstOrDefault();
                a.musicGroup = mixer.FindMatchingGroups("Music").FirstOrDefault();
            }

            const string I = "ThirdParty/Kenney_ImpactSounds/", S = "ThirdParty/Kenney_SciFiSounds/", F = "ThirdParty/Kenney_InterfaceSounds/",
                         U = "ThirdParty/Kenney_UIAudio/", G = "Generated/";
            GSAssets.SfxEntry E(Sfx id, float vol, float jitter, float spatial, float dist, params string[] paths) =>
                new GSAssets.SfxEntry { id = id, clips = Clips(paths), volume = vol, pitchJitter = jitter, spatialBlend = spatial, maxDistance = dist };

            a.sfx = new List<GSAssets.SfxEntry>
            {
                E(Sfx.Footstep, 0.45f, 0.08f, 0.8f, 25f, I + "footstep_concrete_000.ogg", I + "footstep_concrete_001.ogg", I + "footstep_concrete_002.ogg", I + "footstep_concrete_003.ogg", I + "footstep_concrete_004.ogg"),
                E(Sfx.Land, 0.55f, 0.06f, 0.8f, 25f, I + "impactPlate_heavy_000.ogg", I + "impactPlate_heavy_001.ogg", I + "impactPlate_heavy_002.ogg"),
                E(Sfx.LandHeavy, 0.9f, 0.05f, 0.6f, 40f, I + "impactPunch_heavy_000.ogg", I + "impactPunch_heavy_001.ogg"),
                E(Sfx.Slam, 1f, 0.04f, 0.4f, 60f, S + "lowFrequency_explosion_000.ogg"),
                E(Sfx.Grow, 0.6f, 0.03f, 0.3f, 30f, G + "sfx_size_grow.wav"),
                E(Sfx.Shrink, 0.6f, 0.03f, 0.3f, 30f, G + "sfx_size_shrink.wav"),
                E(Sfx.GrowBlocked, 0.55f, 0.02f, 0.3f, 30f, F + "error_004.ogg"),
                E(Sfx.FloorSmash, 0.95f, 0.06f, 0.7f, 60f, S + "explosionCrunch_000.ogg", S + "explosionCrunch_001.ogg", S + "explosionCrunch_002.ogg"),
                E(Sfx.WallSmash, 0.95f, 0.06f, 0.7f, 60f, S + "explosionCrunch_001.ogg", I + "impactMining_000.ogg", I + "impactMining_001.ogg"),
                E(Sfx.GlassShatter, 0.95f, 0.08f, 0.7f, 50f, I + "impactGlass_heavy_000.ogg", I + "impactGlass_heavy_001.ogg", I + "impactGlass_heavy_002.ogg"),
                E(Sfx.DoorOpen, 0.65f, 0.04f, 1f, 35f, S + "doorOpen_000.ogg", S + "doorOpen_001.ogg"),
                E(Sfx.DoorClose, 0.65f, 0.04f, 1f, 35f, S + "doorClose_000.ogg", S + "doorClose_001.ogg"),
                E(Sfx.PlatePress, 0.6f, 0.03f, 1f, 25f, F + "switch_002.ogg"),
                E(Sfx.PlateRelease, 0.45f, 0.03f, 1f, 25f, F + "switch_003.ogg"),
                E(Sfx.Tick, 0.5f, 0f, 0.6f, 40f, G + "sfx_tick.wav"),
                E(Sfx.WindWarning, 0.5f, 0f, 0.5f, 45f, G + "sfx_wind_warning.wav"),
                E(Sfx.WindGust, 0.75f, 0.05f, 0.5f, 45f, G + "sfx_wind_gust.wav"),
                E(Sfx.UpdraftEnter, 0.45f, 0.05f, 0.5f, 30f, G + "sfx_updraft_enter.wav"),
                E(Sfx.SeesawThunk, 0.85f, 0.05f, 1f, 35f, I + "impactPlank_medium_000.ogg", I + "impactPlank_medium_001.ogg"),
                E(Sfx.CrateLand, 0.75f, 0.06f, 1f, 35f, I + "impactMetal_heavy_000.ogg", I + "impactMetal_heavy_001.ogg"),
                E(Sfx.Checkpoint, 0.55f, 0f, 0f, 30f, G + "sfx_checkpoint.wav"),
                E(Sfx.Respawn, 0.5f, 0.02f, 0f, 30f, G + "sfx_respawn.wav"),
                E(Sfx.Victory, 0.8f, 0f, 0f, 30f, G + "sfx_victory_jingle.wav"),
                E(Sfx.UIHover, 0.35f, 0.04f, 0f, 10f, U + "rollover2.ogg"),
                E(Sfx.UIClick, 0.5f, 0.02f, 0f, 10f, U + "click1.ogg"),
            };
            foreach (var e in a.sfx)
                if (e.clips.Length == 0) Debug.LogWarning($"[Growth Spurt] No audio clip found for {e.id}.");

            a.fanHum = Clip(G + "loop_fan_hum.wav");
            a.alarmSiren = Clip(G + "loop_alarm_siren.wav");
            a.crateScrape = Clip(G + "loop_crate_scrape.wav");
            a.musicMenu = Clip("Music/menu_loading_screen_loop.wav");
            a.musicLevel = Clip("Music/level_net_infiltration_loop.mp3");
            a.musicFinale = Clip("Music/finale_brute_force_loop.mp3");
            a.musicVolume = 0.45f;
            a.particleMaterial = GSMaterials.Particle;
            a.font = GSUI.Font;
            a.fontNarrow = GSUI.FontNarrow;
            a.tiledMaterials = new[] { GSMaterials.LabWall, GSMaterials.LabFloor, GSMaterials.Platform };
            a.tileSize = 2f;
            EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets();
            GSAssets.ClearCache();
        }

        // =====================================================================
        // 5. Post-processing
        // =====================================================================

        private static VolumeProfile EnsurePostProfile()
        {
            GrowthSpurtSetup.EnsureFolder(SettingsDir);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProfilePath);
            }
            Post<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var bloom = Post<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);
            var vignette = Post<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.4f);
            vignette.color.Override(new Color(0.02f, 0.04f, 0.07f));
            var grade = Post<ColorAdjustments>(profile);
            grade.postExposure.Override(0.35f);
            grade.contrast.Override(12f);
            grade.saturation.Override(8f);
            var wb = Post<WhiteBalance>(profile);
            wb.temperature.Override(-6f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T Post<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T c)) return c;
            c = profile.Add<T>();
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        /// <summary>A global post-processing volume at the scene root (named S4_PostVolume), created if missing.</summary>
        public static Volume EnsurePostVolume(List<string> log)
        {
            var existing = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include).FirstOrDefault(v => v.name == "S4_PostVolume");
            var profile = EnsurePostProfile();
            if (existing != null)
            {
                existing.sharedProfile = profile;
                return existing;
            }
            var go = new GameObject("S4_PostVolume");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;
            log?.Add("added S4_PostVolume (global post-processing volume) at the scene root");
            return vol;
        }

        /// <summary>Post-processing + SMAA on a camera.</summary>
        public static void EnablePost(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.Medium;
            EditorUtility.SetDirty(data);
        }

        // =====================================================================
        // Credits
        // =====================================================================

        private static void WriteCredits()
        {
            // Keep whatever the user already wrote for their own name/testers; only the asset list is generated.
            string path = FlowBuilder.CreditsPath;
            string existing = File.Exists(path) ? File.ReadAllText(path) : "";
            string you = ExtractLine(existing, "Design, code and level design", "[Your name]");
            string testers = ExtractLine(existing, "Playtesters", "[Names]");
            string thanks = ExtractLine(existing, "Thanks", "[Names]");
            File.WriteAllText(path, CreditsText(you, testers, thanks));
            AssetDatabase.ImportAsset(path);
        }

        private static string ExtractLine(string text, string header, string fallback)
        {
            int i = text.IndexOf(header + "</color>", System.StringComparison.Ordinal);
            if (i < 0) return fallback;
            int start = text.IndexOf('\n', i) + 1;
            int end = text.IndexOf("\n\n", start, System.StringComparison.Ordinal);
            if (start <= 0) return fallback;
            string line = (end < 0 ? text.Substring(start) : text.Substring(start, end - start)).Trim();
            return string.IsNullOrEmpty(line) ? fallback : line;
        }

        public static string CreditsText(string you, string testers, string thanks) =>
            "<size=140%><b>GROWTH SPURT</b></size>\n\n" +
            "<color=#9FE8FF>Design, code and level design</color>\n" + you + "\n\n" +
            "<color=#9FE8FF>Original sound effects, textures, icon and UI art</color>\n" +
            "Made for this game (Tools/generate_s4_assets.py)\n\n" +
            "<color=#9FE8FF>Character and controller</color>\n" +
            "Starter Assets: Third Person (Unity Technologies)\n<size=75%>Unity Asset Store, Standard Unity Asset Store EULA</size>\n\n" +
            "<color=#9FE8FF>Sound effects</color>\n" +
            "Impact Sounds, Sci-Fi Sounds, Interface Sounds, UI Audio by Kenney\n<size=75%>kenney.nl · CC0 1.0 (public domain)</size>\n\n" +
            "<color=#9FE8FF>Music</color>\n" +
            "\"Loading Screen Loop\" by HaelDB\n<size=75%>opengameart.org/content/loading-screen-loop · CC0 1.0</size>\n" +
            "\"Net Infiltration\" by vitalezzz\n<size=75%>opengameart.org/content/net-infiltration · CC0 1.0</size>\n" +
            "\"Brute Force\" by vitalezzz\n<size=75%>opengameart.org/content/brute-force · CC0 1.0</size>\n\n" +
            "<color=#9FE8FF>Fonts</color>\n" +
            "Kenney Future, Kenney Future Narrow by Kenney\n<size=75%>kenney.nl · CC0 1.0</size>\n" +
            "Liberation Sans (TextMesh Pro default)\n<size=75%>SIL Open Font License 1.1</size>\n\n" +
            "<color=#9FE8FF>Made with</color>\n" +
            "Unity 6 · Universal Render Pipeline · Input System · Cinemachine · TextMesh Pro\n\n" +
            "<color=#9FE8FF>Playtesters</color>\n" + testers + "\n\n" +
            "<color=#9FE8FF>Thanks</color>\n" + thanks + "\n";

        // =====================================================================
        // 6. Prefabs
        // =====================================================================

        /// <summary>Size pips become robot icons (small / medium / big) with the letter underneath; game font.</summary>
        private static void RestyleSizeHud()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{UIDir}/UI_SizeRobot.png");
            var root = PrefabUtility.LoadPrefabContents(GrowthSpurtSetup.HudPrefabPath);
            try
            {
                foreach (var img in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (!img.name.StartsWith("Pip_")) continue;
                    if (sprite != null) img.sprite = sprite;
                    img.preserveAspect = true;
                    var label = img.transform.Find("Label") as RectTransform;
                    if (label == null) continue;
                    label.anchorMin = label.anchorMax = new Vector2(0.5f, 0f);
                    label.pivot = new Vector2(0.5f, 1f);
                    label.anchoredPosition = new Vector2(0f, -4f);
                    label.sizeDelta = new Vector2(80f, 28f);
                    var t = label.GetComponent<TMP_Text>();
                    t.fontSize = 22f;
                }
                var row = root.transform.Find("SizePips") as RectTransform;
                if (row != null) row.anchoredPosition = new Vector2(0f, 64f);
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                    if (GSUI.Font != null) t.font = GSUI.Font;
                PrefabUtility.SaveAsPrefabAsset(root, GrowthSpurtSetup.HudPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Vents get the teal function colour; every interactable re-lays out with the new font.</summary>
        private static void RestyleInteractablePrefabs()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { InteractablePrefabs.Dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.TryGetComponent(out Vent vent)) vent.grateMaterial = VentMaterial;
                    foreach (var layout in root.GetComponents<GSLayoutBehaviour>()) layout.Layout();
                    foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                        if (GSUI.Font != null) t.font = GSUI.Font;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        /// <summary>The K-7 robot for the main menu: GS_Player's model with every gameplay component removed.</summary>
        public static GameObject CreateMenuRobot(Transform parent, Vector3 localPos, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrowthSpurtSetup.PlayerPrefabPath);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "UnitK7";
            // dependents first, so RequireComponent never blocks a removal
            void Kill<T>() where T : Component
            {
                foreach (var c in go.GetComponents<T>()) Object.DestroyImmediate(c);
            }
            Kill<PlayerJuice>(); Kill<PlayerAudio>(); Kill<SizeShiftInput>(); Kill<PlayerLevelInput>(); Kill<SizeShifter>();
            Kill<CinemachineImpulseSource>(); Kill<BasicRigidBodyPush>(); Kill<ThirdPersonController>(); Kill<StarterAssetsInputs>();
            Kill<PlayerInput>(); Kill<CharacterController>();
            var camRoot = go.transform.Find("PlayerCameraRoot");
            if (camRoot != null) Object.DestroyImmediate(camRoot.gameObject);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            var robot = go.AddComponent<MenuRobot>();
            var flashGo = new GameObject("SizeFlash");
            flashGo.transform.SetParent(go.transform, false);
            flashGo.transform.localPosition = Vector3.up;
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(0.35f, 1f, 0.85f);
            flash.range = 8f;
            flash.intensity = 0f;
            flash.enabled = false;
            GSUI.SetRef(robot, "flash", flash);
            GSUI.SetRef(robot, "skeleton", go.transform.Find("Skeleton"));
            return go;
        }

        // =====================================================================
        // World-space UVs for static boxes (paneled textures tile instead of stretching)
        // =====================================================================

        /// <summary>
        /// Gives every built-in-cube box under <paramref name="root"/> that uses a tiled material (walls, floors, steel)
        /// its own world-UV mesh, saved in one asset at <paramref name="assetPath"/> (replaced on every run).
        /// Prefab instances are skipped. Returns the names of the boxes changed.
        /// </summary>
        public static List<string> BakeWorldUVs(Transform root, string assetPath) => BakeWorldUVs(new[] { root }, assetPath);

        public static List<string> BakeWorldUVs(IEnumerable<Transform> roots, string assetPath)
        {
            var changed = new List<string>();
            var assets = AssetDatabase.LoadAssetAtPath<GSAssets>(AssetsPath);
            var tiled = assets != null ? assets.tiledMaterials : new[] { GSMaterials.LabWall, GSMaterials.LabFloor, GSMaterials.Platform };
            float tile = assets != null ? assets.tileSize : 2f;
            GrowthSpurtSetup.EnsureFolder(MeshesDir);

            // one container asset; old meshes are removed so re-runs don't pile up
            var container = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (container == null)
            {
                container = new Mesh { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(container, assetPath);
            }
            foreach (var old in AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath))
                Object.DestroyImmediate(old, true);

            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (var root in roots)
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(mf)) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !tiled.Contains(mr.sharedMaterial)) continue;
                var current = mf.sharedMesh;
                bool isCube = current == cube || current == null || (current.name.StartsWith("GSBox_") && current.vertexCount == 24) ||
                              (current != null && current.name == "Cube");
                if (!isCube) continue;
                var mesh = GSBoxMesh.Build(mf.transform.localToWorldMatrix, tile, $"GSBox_{mf.name}_{changed.Count}");
                AssetDatabase.AddObjectToAsset(mesh, container);
                mf.sharedMesh = mesh;
                EditorUtility.SetDirty(mf);
                changed.Add(GetPath(mf.transform));
            }
            AssetDatabase.SaveAssets();
            return changed;
        }

        private static string GetPath(Transform t)
        {
            var parts = new List<string>();
            for (var x = t; x != null; x = x.parent) parts.Insert(0, x.name);
            return string.Join("/", parts);
        }

        // =====================================================================
        // Set-dressing helpers
        // =====================================================================

        public static GameObject Deco(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, PrimitiveType type = PrimitiveType.Cube,
                                       Quaternion? rot = null, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        /// <summary>A wall monitor (frame + glowing screen + text). <paramref name="yaw"/> turns the screen to face the room.</summary>
        public static GameObject Monitor(Transform parent, Vector3 localPos, float yaw, string text)
        {
            var root = new GameObject("Monitor").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Deco(root, "Frame", Vector3.zero, new Vector3(1.6f, 1f, 0.1f), MonitorMaterial);
            Deco(root, "Screen", new Vector3(0f, 0f, -0.055f), new Vector3(1.44f, 0.84f, 0.01f), ScreenMaterial);
            var tGo = new GameObject("Text", typeof(RectTransform));
            tGo.transform.SetParent(root, false);
            tGo.transform.localPosition = new Vector3(0f, 0f, -0.07f);
            var tmp = tGo.AddComponent<TextMeshPro>();
            if (GSUI.Font != null) tmp.font = GSUI.Font;
            tmp.text = text;
            tmp.enableAutoSizing = true; // Kenney Future is wide: shrink long words to fit the screen instead of wrapping letters
            tmp.fontSizeMin = 0.4f;
            tmp.fontSizeMax = 1.6f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.75f, 1f, 0.95f);
            tmp.rectTransform.sizeDelta = new Vector2(1.36f, 0.78f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return root.gameObject;
        }

        // =====================================================================
        // 8. Targeted L01_Escape edits
        // =====================================================================

        private static readonly string[][] MonitorLines =
        {
            new[] { "TEST BAY 7\n<size=60%>UNIT K-7: <color=#FF5A4A>ACTIVE</color></size>", "SIZE-SHIFT CORE\n<size=60%>CHARGE 100%</size>" },
            new[] { "VENT ACCESS\n<size=60%>SMALL UNITS ONLY</size>", "UPDRAFT 02\n<size=60%>ONLINE</size>" },
            new[] { "PLATE LOAD\n<size=60%>MIN: BIG UNIT</size>", "FLOOR 3B\n<size=60%>CRACKED - DO NOT JUMP</size>" },
            new[] { "REINFORCED FLOOR\n<size=60%>IMPACT RATED 12 m/s</size>", "SLAM TEST\n<size=60%>PENDING</size>" },
            new[] { "TIMED DOOR\n<size=60%>5 s HOLD</size>", "CRATE 60 kg\n<size=60%>HEAVY LIFT ONLY</size>" },
            new[] { "WIND TUNNEL\n<size=60%>GUSTS EVERY 5.5 s</size>", "GLASS LOAD\n<size=60%>MAX: NORMAL</size>" },
            new[] { "SEESAW RIG\n<size=60%>CALIBRATED</size>", "LOWER CORRIDOR\n<size=60%>SEALED?</size>" },
            new[] { "<color=#FF5A4A>LOCKDOWN</color>\n<size=60%>EVACUATE</size>", "<color=#FF5A4A>ALERT</color>\n<size=60%>UNIT K-7 LOOSE</size>" },
        };

        /// <summary>
        /// Opens L01_Escape and changes only:
        ///  - per section: (re)creates one child "S4_Dressing" (lights, light strips, beams, pipes, monitors, sector sign,
        ///    S1 decor crates). Everything decorative has no collider except the S1 crates (in the corners behind the start).
        ///  - static boxes with the wall/floor/steel materials get world-UV meshes (listed in the log);
        ///  - the wayfinding signs "LOCKED", "EXIT >>" and "ALARM!..." are kept in Time Trial (hideInTimeTrial off);
        ///  - "Sun": cooler overhead light; MainCamera: post-processing, SMAA, dark solid background;
        ///  - scene lighting (ambient colours, fog) and an S4_PostVolume at the root.
        /// </summary>
        public static List<string> ApplyLevelEdits()
        {
            var log = new List<string>();
            if (!File.Exists(Level01Builder.ScenePath)) { Debug.LogError("[Growth Spurt] L01_Escape.unity not found."); return log; }
            Scene scene = EditorSceneManager.OpenScene(Level01Builder.ScenePath, OpenSceneMode.Single);

            // ---------- lighting ----------
            var sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Include).FirstOrDefault(l => l.name == "Sun" && l.type == LightType.Directional);
            if (sun != null)
            {
                sun.color = new Color(0.88f, 0.93f, 1f);
                sun.intensity = 1.1f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(72f, -30f, 0f);
                log.Add("Sun: cooler colour, intensity 1.1, steeper angle");
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.4f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.16f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.08f, 0.1f, 0.14f);
            RenderSettings.fogDensity = 0.012f;
            log.Add("scene lighting: cool trilight ambient, light exponential fog");

            var mainCam = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include).FirstOrDefault(c => c.CompareTag("MainCamera"));
            if (mainCam != null)
            {
                EnablePost(mainCam);
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = new Color(0.06f, 0.07f, 0.1f);
                foreach (var c in mainCam.GetComponents<Component>())
                    if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                log.Add($"{mainCam.name}: post-processing on, SMAA, dark solid background (open-top rooms read as a dark ceiling)");
            }
            EnsurePostVolume(log);

            // ---------- wayfinding signs stay in Time Trial ----------
            foreach (var sign in Object.FindObjectsByType<WorldSign>(FindObjectsInactive.Include))
            {
                if (sign.transform.parent != null && sign.transform.parent.name == DressingName) continue;
                bool wayfinding = sign.text == "LOCKED" || sign.text.StartsWith("EXIT") || sign.text.StartsWith("ALARM!");
                if (sign.hideInTimeTrial == !wayfinding) continue;
                sign.hideInTimeTrial = !wayfinding;
                PrefabUtility.RecordPrefabInstancePropertyModifications(sign);
                if (wayfinding) log.Add($"sign \"{sign.text.Replace("\n", " / ")}\" in {sign.transform.parent?.name}: kept visible in Time Trial");
            }

            // ---------- per-section dressing ----------
            var sections = Object.FindObjectsByType<LevelSection>(FindObjectsInactive.Include).OrderBy(s => s.index).ToList();
            foreach (var sec in sections)
            {
                var old = sec.transform.Find(DressingName);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var d = new GameObject(DressingName).transform;
                d.SetParent(sec.transform, false);
                int count = DressSection(sec, d);
                log.Add($"{sec.name}/{DressingName}: {count} decorative objects (lights, strips, beams, pipes, monitors, sign)");
            }

            // ---------- world UVs for the level's static boxes ----------
            var boxes = BakeWorldUVs(sections.Select(s => s.transform), LevelMeshesPath);
            log.Add($"world-UV meshes on {boxes.Count} static boxes (walls/floors/steel): " + string.Join(", ", boxes.Select(b => b.Substring(b.IndexOf('/') + 1))));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            foreach (var l in log) Debug.Log("[Growth Spurt] L01 S4 edit: " + l);
            return log;
        }

        /// <summary>Dresses one section; returns the number of objects made. Works from the section's own side walls.</summary>
        private static int DressSection(LevelSection sec, Transform d)
        {
            int n = 0;
            // the tallest pair of side walls defines the room
            var lefts = sec.GetComponentsInChildren<Renderer>(true)
                           .Where(r => r.name.StartsWith("WallLeft_") && r.transform.parent == sec.transform).ToList();
            if (lefts.Count == 0) return 0;
            var main = lefts.OrderByDescending(r => r.bounds.max.y).First();
            Vector3 wmin = sec.transform.InverseTransformPoint(main.bounds.min), wmax = sec.transform.InverseTransformPoint(main.bounds.max);
            bool finale = sec.GetComponent<FinaleAlarm>() != null;
            var lines = MonitorLines[Mathf.Clamp(sec.index - 1, 0, MonitorLines.Length - 1)];
            n += DressRoom(d, wmin.z + 0.5f, wmax.z - 0.5f, 0f, wmax.y, finale, lines,
                           $"SECTOR {sec.index:00}\n<size=55%>{sec.displayName.ToUpperInvariant()}</size>");
            // a few crates in the corners behind the start (S1 only; solid, out of the way)
            if (sec.index == 1)
            {
                Deco(d, "DecoCrate", new Vector3(-3.2f, 0.5f, -2.3f), Vector3.one, GSMaterials.CrateLight, collider: true); n++;
                Deco(d, "DecoCrate", new Vector3(-2.05f, 0.4f, -2.4f), Vector3.one * 0.8f, GSMaterials.CrateLight, collider: true); n++;
                Deco(d, "DecoCrate", new Vector3(-3.15f, 1.4f, -2.35f), Vector3.one * 0.8f, GSMaterials.CrateHeavy, collider: true); n++;
                Deco(d, "DecoCrate", new Vector3(3.1f, 0.8f, -2.1f), Vector3.one * 1.6f, GSMaterials.CrateHeavy, collider: true); n++;
            }
            return n;
        }

        /// <summary>
        /// Dresses one 8 m wide room (local x -4..4) from z0 to z1 with its floor at floorY and wall tops at top:
        /// beams, pipes, light strips, point lights (warm red when <paramref name="alarm"/>), and, when
        /// <paramref name="monitorLines"/> / <paramref name="sectorSign"/> are given, two wall monitors and a sector sign.
        /// Nothing has a collider. Returns the number of objects made. Used by L01 (per section) and the alarm levels.
        /// </summary>
        public static int DressRoom(Transform d, float z0, float z1, float floorY, float top, bool alarm,
                                    string[] monitorLines = null, string sectorSign = null)
        {
            int n = 0;
            bool finale = alarm;
            const float hw = 4f;

            // overhead beams (no colliders, at the top of the walls)
            for (float z = z0 + 2.5f; z < z1; z += 6f)
            {
                Deco(d, "Beam", new Vector3(0f, top - 0.35f, z), new Vector3(2f * hw + 0.9f, 0.45f, 0.45f), GSMaterials.Trim); n++;
                Deco(d, "BeamStripe", new Vector3(0f, top - 0.6f, z), new Vector3(2f * hw, 0.06f, 0.47f), GSMaterials.Hazard); n++;
            }
            // pipes along both walls, near the top
            float len = z1 - z0, mid = (z0 + z1) * 0.5f;
            var along = Quaternion.Euler(90f, 0f, 0f);
            Deco(d, "PipeL", new Vector3(-hw + 0.25f, top - 1.6f, mid), new Vector3(0.32f, len * 0.5f, 0.32f), PipeMaterial, PrimitiveType.Cylinder, along); n++;
            Deco(d, "PipeL2", new Vector3(-hw + 0.2f, top - 2.15f, mid), new Vector3(0.18f, len * 0.5f, 0.18f), VentMaterial, PrimitiveType.Cylinder, along); n++;
            Deco(d, "PipeR", new Vector3(hw - 0.25f, top - 1.9f, mid), new Vector3(0.26f, len * 0.5f, 0.26f), PipeMaterial, PrimitiveType.Cylinder, along); n++;
            // emissive light strips along both walls (low strip at 2.6 m, high strip under the pipes)
            foreach (float y in new[] { floorY + 2.6f, top - 3f })
            {
                Deco(d, "StripL", new Vector3(-hw + 0.03f, y, mid), new Vector3(0.06f, 0.1f, len), finale ? WarnStrip : StripMaterial); n++;
                Deco(d, "StripR", new Vector3(hw - 0.03f, y, mid), new Vector3(0.06f, 0.1f, len), finale ? WarnStrip : StripMaterial); n++;
            }
            // realtime lights (no shadows: the overhead Sun casts them), cool white; warm red in the finale
            int lights = Mathf.Clamp(Mathf.RoundToInt(len / 12f), 2, 5);
            for (int i = 0; i < lights; i++)
            {
                float z = Mathf.Lerp(z0 + 3f, z1 - 3f, lights == 1 ? 0.5f : i / (float)(lights - 1));
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(d, false);
                l.transform.localPosition = new Vector3(0f, Mathf.Min(top - 1f, floorY + 7f), z);
                l.type = LightType.Point;
                l.color = finale ? new Color(1f, 0.62f, 0.5f) : new Color(0.82f, 0.9f, 1f);
                l.range = 16f;
                l.intensity = finale ? 2.2f : 3f;
                l.shadows = LightShadows.None;
                n++;
            }
            // monitors on the walls above Big's head (left wall faces +x, right wall faces -x)
            if (monitorLines != null && monitorLines.Length >= 2)
            {
                Monitor(d, new Vector3(-hw + 0.06f, floorY + 5f, z0 + len * 0.3f), -90f, monitorLines[0]); n++;
                Monitor(d, new Vector3(hw - 0.06f, floorY + 5f, z0 + len * 0.7f), 90f, monitorLines[1]); n++;
            }
            // sector sign high on the left wall near the start
            var signPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractablePrefabs.PathOf("GS_WorldSign"));
            if (signPrefab != null && !string.IsNullOrEmpty(sectorSign))
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(signPrefab, d);
                s.name = "SectorSign";
                s.transform.localPosition = new Vector3(-hw + 0.08f, floorY + 6.6f, z0 + 2f);
                s.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                var sign = s.GetComponent<WorldSign>();
                sign.text = sectorSign;
                sign.fontSize = 2.4f;
                sign.color = new Color(0.55f, 0.95f, 0.85f);
                sign.hideInTimeTrial = false;
                sign.Layout();
                foreach (var c in s.GetComponentsInChildren<Component>(true))
                    if (c != null && PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                n++;
            }
            return n;
        }

        public static Material WarnStrip => Emissive("M_GS_WarnStrip", new Color(1f, 0.35f, 0.25f), 2.4f);

        // =====================================================================
        // 9. Player Settings, quality, build settings
        // =====================================================================

        private static void ProjectSettingsPass()
        {
            PlayerSettings.productName = "Growth Spurt";
            PlayerSettings.companyName = "clogas24";
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.visibleInBackground = false;

            // Quality: VSync on for every level; the PC level (Standalone default) gets laptop-friendly URP settings.
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = qs.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++) levels.GetArrayElementAtIndex(i).FindPropertyRelative("vSyncCount").intValue = 1;
            qs.ApplyModifiedPropertiesWithoutUndo();

            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (pc != null)
            {
                pc.shadowDistance = 45f;
                pc.msaaSampleCount = 1;          // SMAA on the camera instead
                pc.renderScale = 1f;
                var so = new SerializedObject(pc);
                var p = so.FindProperty("m_AdditionalLightShadowsSupported");
                if (p != null) p.boolValue = false; // only the overhead light casts shadows
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pc);
            }

            FlowBuilder.SetBuildOrder(); // MainMenu, L01_Escape, then the alarm levels that exist
            Debug.Log("[Growth Spurt] Player Settings, quality and Build Settings updated.");
        }
    }
}
