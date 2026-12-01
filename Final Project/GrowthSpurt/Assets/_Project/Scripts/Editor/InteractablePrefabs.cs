using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrowthSpurt.EditorTools
{
    /// <summary>Greybox materials, coloured by function. Created once; edit the assets freely afterwards.</summary>
    public static class GSMaterials
    {
        public static Material LabFloor => GrowthSpurtSetup.Mat("M_GS_LabFloor", new Color(0.62f, 0.64f, 0.67f));
        public static Material LabWall => GrowthSpurtSetup.Mat("M_GS_LabWall", new Color(0.40f, 0.45f, 0.53f));
        public static Material Platform => GrowthSpurtSetup.Mat("M_GS_Platform", new Color(0.3f, 0.48f, 0.85f));
        public static Material Pit => GrowthSpurtSetup.Mat("M_GS_Pit", new Color(0.07f, 0.07f, 0.09f));
        public static Material Trim => GrowthSpurtSetup.Mat("M_GS_Trim", new Color(0.2f, 0.22f, 0.26f));
        public static Material PlateTop => GrowthSpurtSetup.Mat("M_GS_PlateTop", new Color(0.95f, 0.72f, 0.2f));
        public static Material DoorPanel => GrowthSpurtSetup.Mat("M_GS_DoorPanel", new Color(0.85f, 0.45f, 0.18f));
        public static Material FanBlade => GrowthSpurtSetup.Mat("M_GS_FanBlade", new Color(0.7f, 0.9f, 0.95f));
        public static Material Cracked => GrowthSpurtSetup.Mat("M_GS_Cracked", new Color(0.78f, 0.74f, 0.66f));
        public static Material CrackLine => GrowthSpurtSetup.Mat("M_GS_CrackLine", new Color(0.12f, 0.1f, 0.1f));
        public static Material Reinforced => GrowthSpurtSetup.Mat("M_GS_Reinforced", new Color(0.25f, 0.27f, 0.3f));
        public static Material Hazard => GrowthSpurtSetup.Mat("M_GS_Hazard", new Color(0.95f, 0.78f, 0.1f));
        public static Material BigPad => GrowthSpurtSetup.Mat("M_GS_BigPad", new Color(1f, 0.55f, 0.15f));
        public static Material Seesaw => GrowthSpurtSetup.Mat("M_GS_Seesaw", new Color(0.55f, 0.4f, 0.75f));
        public static Material CrateLight => GrowthSpurtSetup.Mat("M_GS_CrateLight", new Color(0.86f, 0.72f, 0.42f));
        public static Material CrateHeavy => GrowthSpurtSetup.Mat("M_GS_CrateHeavy", new Color(0.22f, 0.24f, 0.28f));

        /// <summary>Lit + emission keyword on, so GSTint can drive the glow per renderer.</summary>
        public static Material Light
        {
            get
            {
                var m = GrowthSpurtSetup.Mat("M_GS_Light", new Color(0.9f, 0.9f, 0.9f));
                if (!m.IsKeywordEnabled("_EMISSION"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(0.3f, 0.3f, 0.3f));
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    EditorUtility.SetDirty(m);
                }
                return m;
            }
        }

        public static Material Glass
        {
            get
            {
                var m = GrowthSpurtSetup.Mat("M_GS_Glass", new Color(0.55f, 0.9f, 1f, 0.35f));
                if (m.GetFloat("_Surface") < 0.5f) MakeTransparent(m, new Color(0.55f, 0.9f, 1f, 0.35f), 0.95f);
                return m;
            }
        }

        public static Material Particle
        {
            get
            {
                string path = $"{GrowthSpurtSetup.MaterialsDir}/M_GS_Particle.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null) return m;
                GrowthSpurtSetup.EnsureFolder(GrowthSpurtSetup.MaterialsDir);
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                m = new Material(shader) { name = "M_GS_Particle" };
                MakeTransparent(m, Color.white, 0f);
                AssetDatabase.CreateAsset(m, path);
                return m;
            }
        }

        private static void MakeTransparent(Material m, Color color, float smoothness)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
        }
    }

    /// <summary>Builds one prefab per interactable in Assets/_Project/Prefabs/Interactables.</summary>
    public static class InteractablePrefabs
    {
        public const string Dir = GrowthSpurtSetup.PrefabsDir + "/Interactables";
        public const string LevelHudPath = GrowthSpurtSetup.PrefabsDir + "/GS_LevelHUD.prefab";

        public static string PathOf(string name) => $"{Dir}/{name}.prefab";

        [MenuItem("Tools/Growth Spurt/Rebuild Interactable Prefabs (overwrite)", priority = 21)]
        public static void RebuildAllMenu()
        {
            if (!Application.isBatchMode &&
                !EditorUtility.DisplayDialog("Rebuild interactable prefabs?",
                    "Every prefab in Prefabs/Interactables is regenerated from code. Changes you made to those prefab assets are lost " +
                    "(scene instances keep their own overrides).", "Rebuild", "Cancel"))
                return;
            BuildAll(true);
        }

        /// <summary>Creates the prefabs that don't exist yet (or all of them when overwrite is true).</summary>
        public static void BuildAll(bool overwrite)
        {
            GrowthSpurtSetup.EnsureFolder(Dir);

            Make<PressurePlate>("GS_PressurePlate", overwrite, p =>
            {
                p.baseMaterial = GSMaterials.Trim;
                p.topMaterial = GSMaterials.PlateTop;
            });
            Make<Door>("GS_Door", overwrite, d =>
            {
                d.wallMaterial = GSMaterials.LabWall;
                d.panelMaterial = GSMaterials.DoorPanel;
                d.frameMaterial = GSMaterials.Trim;
                d.lightMaterial = GSMaterials.Light;
            });
            Make<Vent>("GS_Vent", overwrite, v =>
            {
                v.wallMaterial = GSMaterials.LabWall;
                v.grateMaterial = GSMaterials.Trim;
                v.cueMaterial = GSMaterials.Light;
            });
            Make<Updraft>("GS_Updraft", overwrite, u =>
            {
                u.housingMaterial = GSMaterials.Trim;
                u.bladeMaterial = GSMaterials.FanBlade;
                u.particleMaterial = GSMaterials.Particle;
            });
            Make<WindGust>("GS_WindGust", overwrite, w =>
            {
                w.lightMaterial = GSMaterials.Light;
                w.particleMaterial = GSMaterials.Particle;
            });
            Make<CrackedFloor>("GS_CrackedFloor", overwrite, f =>
            {
                f.slabMaterial = GSMaterials.Cracked;
                f.detailMaterial = GSMaterials.CrackLine;
            });
            Make<ReinforcedFloor>("GS_ReinforcedFloor", overwrite, f =>
            {
                f.slabMaterial = GSMaterials.Reinforced;
                f.detailMaterial = GSMaterials.Hazard;
                f.minImpactSpeed = 12f;
            });
            Make<GlassFloor>("GS_GlassFloor", overwrite, g =>
            {
                g.slabMaterial = GSMaterials.Glass;
                g.detailMaterial = GSMaterials.Trim;
                g.thickness = 0.2f;
                g.debrisPerSide = 6;
                g.size = new Vector2(3f, 6f);
            });
            Make<CrackedWall>("GS_CrackedWall", overwrite, w =>
            {
                w.wallMaterial = GSMaterials.Cracked;
                w.crackMaterial = GSMaterials.CrackLine;
            });
            Make<Seesaw>("GS_Seesaw", overwrite, s =>
            {
                s.plankMaterial = GSMaterials.Seesaw;
                s.baseMaterial = GSMaterials.Trim;
                s.padMaterial = GSMaterials.BigPad;
            });
            MakeCrate("GS_CrateLight", 1f, 10f, GSMaterials.CrateLight, overwrite);
            MakeCrate("GS_CrateHeavy", 1.6f, 60f, GSMaterials.CrateHeavy, overwrite);
            Make<KillZone>("GS_KillZone", overwrite, _ => { });
            Make<Checkpoint>("GS_Checkpoint", overwrite, c =>
            {
                c.padMaterial = GSMaterials.Light;
                c.lightMaterial = GSMaterials.Light;
            });
            Make<LevelExit>("GS_LevelExit", overwrite, e =>
            {
                e.frameMaterial = GSMaterials.Trim;
                e.glowMaterial = GSMaterials.Light;
            });
            Make<WorldSign>("GS_WorldSign", overwrite, _ => { });
            BuildLevelHud(overwrite);
            AssetDatabase.SaveAssets();
        }

        private static void Make<T>(string name, bool overwrite, Action<T> configure) where T : MonoBehaviour
        {
            string path = PathOf(name);
            if (!overwrite && File.Exists(path)) return;
            var go = new GameObject(name);
            try
            {
                var c = go.AddComponent<T>();
                configure(c);
                if (c is GSLayoutBehaviour layout) layout.Layout();
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static void MakeCrate(string name, float size, float mass, Material material, bool overwrite)
        {
            string path = PathOf(name);
            if (!overwrite && File.Exists(path)) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            try
            {
                go.transform.localScale = Vector3.one * size;
                go.GetComponent<Renderer>().sharedMaterial = material;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = mass;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; // slide, don't tumble
                rb.linearDamping = 0.5f;
                go.AddComponent<PushCrate>();
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---------- level HUD ----------

        /// <summary>
        /// GS_LevelHUD: Story run timer (top right), Time Trial big timer / splits / split pop-up, alarm countdown,
        /// and the respawn fade with its cause text. Rebuilt by Tools > Growth Spurt > S3 (it holds no scene data).
        /// </summary>
        internal static void BuildLevelHud(bool overwrite)
        {
            if (!overwrite && File.Exists(LevelHudPath)) return;
            var root = new GameObject("GS_LevelHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 20;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;

                var timer = Label(root.transform, "RunTimer", new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(520f, 90f),
                                  30f, TextAlignmentOptions.TopRight, new Color(1f, 1f, 1f, 0.85f));
                var bigTimer = Label(root.transform, "BigTimer", new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(700f, 120f),
                                     96f, TextAlignmentOptions.Top, Color.white);
                bigTimer.fontStyle = FontStyles.Bold;
                bigTimer.outlineWidth = 0.15f;
                bigTimer.outlineColor = new Color32(10, 12, 18, 255);
                var splits = Label(root.transform, "Splits", new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(620f, 520f),
                                   26f, TextAlignmentOptions.TopRight, new Color(1f, 1f, 1f, 0.9f));
                var popup = Label(root.transform, "SplitPopup", new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(900f, 140f),
                                  64f, TextAlignmentOptions.Top, new Color(0.45f, 1f, 0.6f));
                popup.fontStyle = FontStyles.Bold;
                var alarm = Label(root.transform, "Alarm", new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(900f, 90f),
                                  64f, TextAlignmentOptions.Top, new Color(1f, 0.2f, 0.15f));
                alarm.fontStyle = FontStyles.Bold;

                var fadeRt = GrowthSpurtSetup.NewUI("Fade", root.transform);
                GrowthSpurtSetup.Stretch(fadeRt);
                var fade = fadeRt.gameObject.AddComponent<Image>();
                fade.color = new Color(0f, 0f, 0f, 0f);
                fade.raycastTarget = false;
                var cause = Label(fadeRt, "Cause", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 200f),
                                  110f, TextAlignmentOptions.Center, new Color(1f, 0.35f, 0.3f));
                cause.fontStyle = FontStyles.Bold;


                var hud = root.AddComponent<LevelHUD>();
                var so = new SerializedObject(hud);
                so.FindProperty("timerText").objectReferenceValue = timer;
                so.FindProperty("bigTimerText").objectReferenceValue = bigTimer;
                so.FindProperty("splitsText").objectReferenceValue = splits;
                so.FindProperty("splitPopup").objectReferenceValue = popup;
                so.FindProperty("alarmText").objectReferenceValue = alarm;
                so.FindProperty("fade").objectReferenceValue = fade;
                so.FindProperty("causeText").objectReferenceValue = cause;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, LevelHudPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        internal static TextMeshProUGUI Label(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size,
                                             float fontSize, TextAlignmentOptions align, Color color)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (GSUI.Font != null) t.font = GSUI.Font;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.text = "";
            return t;
        }
    }
}
