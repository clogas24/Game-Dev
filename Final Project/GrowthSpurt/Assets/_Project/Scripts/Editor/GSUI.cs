using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GrowthSpurt.EditorTools
{
    /// <summary>Editor helpers that build the S3 menus (buttons, sliders, toggles, panels) in one consistent style.</summary>
    internal static class GSUI
    {
        public static readonly Color PanelColor = new Color(0.06f, 0.08f, 0.1f, 0.94f);
        public static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);
        public static readonly Color Accent = new Color(0.36f, 0.86f, 0.62f, 1f);
        public static readonly Color TextColor = new Color(0.95f, 0.97f, 1f, 1f);
        public static readonly Color MutedText = new Color(0.65f, 0.7f, 0.78f, 1f);

        private static Sprite _ui, _bg, _knob, _check;
        public const string FontPath = "Assets/_Project/Resources/Fonts/GS_Future SDF.asset";
        public const string FontNarrowPath = "Assets/_Project/Resources/Fonts/GS_FutureNarrow SDF.asset";
        public const string ButtonSpritePath = "Assets/_Project/Art/UI/UI_Button.png";

        /// <summary>The game's font (Kenney Future, CC0) once S4 has baked it; null before (TMP default is used).</summary>
        public static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        public static TMP_FontAsset FontNarrow => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontNarrowPath) ?? Font;

        // Rounded 9-slice sprite from S4 (Art/UI/UI_Button.png); falls back to Unity's built-in UI sprite.
        private static Sprite UISprite
        {
            get
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(ButtonSpritePath);
                if (s != null) return s;
                return _ui != null ? _ui : _ui = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            }
        }
        private static Sprite Background => _bg != null ? _bg : _bg = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        private static Sprite Knob => _knob != null ? _knob : _knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        private static Sprite Checkmark => _check != null ? _check : _check = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd");

        public static GameObject Canvas(string name, int sortingOrder)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.layer = LayerMask.NameToLayer("UI");
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            return root;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            GrowthSpurtSetup.Stretch(rt);
            return rt;
        }

        public static Image Fill(GameObject go, Color color, bool sliced = false, bool raycast = true)
        {
            var img = go.AddComponent<Image>();
            if (sliced)
            {
                img.sprite = UISprite;
                img.type = Image.Type.Sliced;
            }
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>Full-screen panel root (dim background + CanvasGroup + panel script), starting hidden.</summary>
        public static T Panel<T>(Transform parent, string name, Color background) where T : UIPanel
        {
            var rt = Stretch(name, parent);
            Fill(rt.gameObject, background);
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            return rt.gameObject.AddComponent<T>();
        }

        /// <summary>A centred box with a vertical layout for menu content.</summary>
        public static RectTransform Box(Transform parent, string name, Vector2 size, float spacing = 18f, int padding = 40)
        {
            var rt = Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Fill(rt.gameObject, PanelColor, true);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.spacing = spacing;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return rt;
        }

        public static RectTransform Column(Transform parent, string name, float spacing = 16f)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return rt;
        }

        public static RectTransform Row(Transform parent, string name, float height, float spacing = 20f)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            Size(rt.gameObject, -1f, height);
            return rt;
        }

        public static void Size(GameObject go, float width, float height, float flexibleWidth = -1f)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            if (width >= 0f) { le.preferredWidth = width; le.minWidth = width; }
            if (height >= 0f) { le.preferredHeight = height; le.minHeight = height; }
            le.flexibleWidth = flexibleWidth;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float fontSize, TextAlignmentOptions align,
                                           Color color, float height = -1f, float width = -1f)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            if (height >= 0f || width >= 0f) Size(rt.gameObject, width, height);
            return t;
        }

        public static ColorBlock Colors()
        {
            var c = ColorBlock.defaultColorBlock;
            c.normalColor = new Color(0.17f, 0.2f, 0.25f, 1f);
            c.highlightedColor = new Color(0.24f, 0.36f, 0.34f, 1f);
            c.selectedColor = new Color(0.25f, 0.68f, 0.5f, 1f);
            c.pressedColor = new Color(0.18f, 0.5f, 0.38f, 1f);
            c.disabledColor = new Color(0.17f, 0.2f, 0.25f, 0.4f);
            c.fadeDuration = 0.08f;
            return c;
        }

        public static Button Button(Transform parent, string name, string label, float width = -1f, float height = 72f, float fontSize = 34f)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            var img = Fill(rt.gameObject, Color.white, true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.colors = Colors();
            Size(rt.gameObject, width, height);
            var t = Text(rt, "Label", label, fontSize, TextAlignmentOptions.Center, TextColor);
            GrowthSpurtSetup.Stretch(t.rectTransform);
            t.fontStyle = FontStyles.Bold;
            return b;
        }

        public static Slider Slider(Transform parent, string name, float width = 440f, float height = 34f)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            Size(rt.gameObject, width, height);
            var s = rt.gameObject.AddComponent<Slider>();

            var bg = Stretch("Background", rt);
            bg.anchorMin = new Vector2(0f, 0.3f);
            bg.anchorMax = new Vector2(1f, 0.7f);
            var bgImg = Fill(bg.gameObject, new Color(0.12f, 0.14f, 0.18f, 1f), true);
            bgImg.sprite = Background;

            var fillArea = Stretch("Fill Area", rt);
            fillArea.anchorMin = new Vector2(0f, 0.3f);
            fillArea.anchorMax = new Vector2(1f, 0.7f);
            fillArea.offsetMin = new Vector2(6f, 0f);
            fillArea.offsetMax = new Vector2(-16f, 0f);
            var fill = GrowthSpurtSetup.NewUI("Fill", fillArea);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.sizeDelta = new Vector2(10f, 0f);
            Fill(fill.gameObject, Accent, true, false);

            var handleArea = Stretch("Handle Slide Area", rt);
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);
            var handle = GrowthSpurtSetup.NewUI("Handle", handleArea);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = new Vector2(0f, 1f);
            handle.sizeDelta = new Vector2(30f, 0f);
            var handleImg = Fill(handle.gameObject, Color.white);
            handleImg.sprite = Knob;

            s.fillRect = fill;
            s.handleRect = handle;
            s.targetGraphic = handleImg;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.colors = Colors();
            var c = s.colors;
            c.normalColor = new Color(0.85f, 0.88f, 0.92f, 1f);
            c.selectedColor = Accent;
            c.highlightedColor = new Color(0.7f, 0.95f, 0.85f, 1f);
            s.colors = c;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = 1f;
            return s;
        }

        public static Toggle Toggle(Transform parent, string name, float size = 40f)
        {
            var rt = GrowthSpurtSetup.NewUI(name, parent);
            Size(rt.gameObject, size, size);
            var t = rt.gameObject.AddComponent<Toggle>();
            var bg = Stretch("Background", rt);
            var bgImg = Fill(bg.gameObject, Color.white, true);
            var check = Stretch("Checkmark", bg);
            check.offsetMin = new Vector2(4f, 4f);
            check.offsetMax = new Vector2(-4f, -4f);
            var checkImg = Fill(check.gameObject, Accent, false, false);
            checkImg.sprite = Checkmark;
            t.targetGraphic = bgImg;
            t.graphic = checkImg;
            t.colors = Colors();
            var c = t.colors;
            c.normalColor = new Color(0.55f, 0.6f, 0.68f, 1f);   // light box so it reads against the dark panel
            c.highlightedColor = new Color(0.75f, 0.95f, 0.85f, 1f);
            c.selectedColor = new Color(0.85f, 1f, 0.92f, 1f);
            t.colors = c;
            checkImg.color = new Color(0.05f, 0.35f, 0.22f, 1f);    // dark tick on the light box
            t.isOn = false;
            return t;
        }

        public static void SetRef(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogError($"[Growth Spurt] {target.GetType().Name} has no field '{property}'.");
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetRefs(Object target, string property, Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
