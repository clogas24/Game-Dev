using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GrowthSpurt.EditorTools
{
    /// <summary>
    /// Editor only: pressing Play always starts the game from MainMenu, whatever scene is open, the same way the built
    /// game starts (MainMenu is scene 0 in Build Settings). When Play stops, the scene you were editing is still open.
    /// Tools > Growth Spurt > Play From Main Menu turns this off, to test the open level directly (remembered per
    /// machine in EditorPrefs; on by default).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromMainMenu
    {
        private const string MenuPath = "Tools/Growth Spurt/Play From Main Menu";
        private const string PrefKey = "GrowthSpurt.PlayFromMainMenu";

        static PlayFromMainMenu() => EditorApplication.delayCall += Apply;

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath, priority = 1)]
        private static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
            Debug.Log(Enabled
                ? "[Growth Spurt] Play now starts from MainMenu."
                : "[Growth Spurt] Play now starts from the open scene.");
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return !EditorApplication.isPlaying;
        }

        private static void Apply()
        {
            var menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(FlowBuilder.MainMenuScenePath);
            EditorSceneManager.playModeStartScene = Enabled ? menu : null;
        }
    }
}
