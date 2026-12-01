using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// Fades to black, loads the next scene asynchronously (showing "LOADING" if it takes a moment), then fades in.
    /// Created on first use and kept across scenes. All timing is unscaled.
    /// </summary>
    public class SceneFader : MonoBehaviour
    {
        private const float FadeOut = 0.35f, FadeIn = 0.45f, ShowLoadingAfter = 0.25f;

        private static SceneFader _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        public static bool IsLoading => _instance != null && _instance._loading;

        private Image _black;
        private TMP_Text _loadingText;
        private bool _loading;

        private static SceneFader Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("GS_SceneFader", typeof(Canvas), typeof(CanvasScaler));
                DontDestroyOnLoad(go);
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 1000;
                var scaler = go.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                _instance = go.AddComponent<SceneFader>();

                var img = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
                img.transform.SetParent(go.transform, false);
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = false;
                _instance._black = img;

                var text = new GameObject("Loading", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                text.transform.SetParent(go.transform, false);
                var trt = text.rectTransform;
                trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(1f, 0f);
                trt.anchoredPosition = new Vector2(-48f, 40f);
                trt.sizeDelta = new Vector2(600f, 60f);
                text.alignment = TextAlignmentOptions.BottomRight;
                text.fontSize = 34f;
                text.text = "LOADING";
                text.color = new Color(0.36f, 0.86f, 0.62f, 0f);
                text.raycastTarget = false;
                var assets = GSAssets.Instance;
                if (assets != null && assets.font != null) text.font = assets.font;
                _instance._loadingText = text;
                return _instance;
            }
        }

        /// <summary>Fade out, load <paramref name="scene"/>, fade in.</summary>
        public static void Load(string scene)
        {
            var f = Instance;
            if (f._loading) return;
            f.StartCoroutine(f.LoadRoutine(scene));
        }

        private IEnumerator LoadRoutine(string scene)
        {
            _loading = true;
            _black.raycastTarget = true; // swallow clicks while switching
            for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
            {
                SetAlpha(t / FadeOut);
                yield return null;
            }
            SetAlpha(1f);

            var op = SceneManager.LoadSceneAsync(scene);
            float start = Time.unscaledTime;
            while (op != null && !op.isDone)
            {
                _loadingText.alpha = Time.unscaledTime - start > ShowLoadingAfter ? 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f) : 0f;
                yield return null;
            }
            _loadingText.alpha = 0f;
            yield return null; // let the new scene run its Start before revealing it

            _black.raycastTarget = false;
            _loading = false;
            for (float t = 0f; t < FadeIn; t += Time.unscaledDeltaTime)
            {
                SetAlpha(1f - t / FadeIn);
                yield return null;
            }
            SetAlpha(0f);
        }

        private void SetAlpha(float a) => _black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
    }
}
