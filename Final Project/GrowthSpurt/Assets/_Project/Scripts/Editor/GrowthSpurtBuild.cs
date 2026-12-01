using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GrowthSpurt.EditorTools
{
    /// <summary>
    /// Tools > Growth Spurt > Build Windows: a release (non-development) Windows 64-bit build of the whole game
    /// (MainMenu, L01_Escape, the three alarm levels) into the repository's "builds" folder, plus a zip of it:
    ///   builds/Growth Spurt Windows/GrowthSpurt.exe
    ///   builds/Growth Spurt Windows.zip
    /// The repo's .gitignore leaves /builds/ out of git; the zip is the file to hand out or attach to a release.
    /// Batch mode, Editor closed:
    /// <code>
    /// Unity.exe -batchmode -nographics -projectPath . -executeMethod GrowthSpurt.EditorTools.GrowthSpurtBuild.BuildWindowsBatch -logFile build.log
    /// </code>
    /// </summary>
    public static class GrowthSpurtBuild
    {
        private const string Version = "1.0.0";
        // The project is "Final Project/GrowthSpurt"; the builds folder is at the top of the repository.
        private const string BuildsRoot = "../../builds";
        private const string FolderName = "Growth Spurt Windows";
        private const string ExeName = "GrowthSpurt.exe";

        [MenuItem("Tools/Growth Spurt/Build Windows (repo builds folder)", priority = 60)]
        public static void BuildWindowsMenu()
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (BuildWindows())
                EditorUtility.RevealInFinder(Path.GetFullPath(Path.Combine(BuildsRoot, FolderName + ".zip")));
        }

        // -executeMethod entry point
        public static void BuildWindowsBatch() => EditorApplication.Exit(BuildWindows() ? 0 : 1);

        public static bool BuildWindows()
        {
            // Every scene of the game must exist: the alarm levels come from the S5 menu.
            var missing = new[] { FlowBuilder.MainMenuScenePath, Level01Builder.ScenePath }.Concat(AlarmLevelsBuilder.ScenePaths)
                                                                                            .Where(p => !File.Exists(p)).ToList();
            if (missing.Count > 0)
            {
                string msg = "Missing scenes: " + string.Join(", ", missing.Select(Path.GetFileNameWithoutExtension)) +
                             ". Run the Tools > Growth Spurt menus (S4, then S5) first.";
                Debug.LogError("[Growth Spurt] " + msg);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("Can't build yet", msg, "OK");
                return false;
            }
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                Debug.LogError("[Growth Spurt] Windows Build Support is not installed in this Editor.");
                return false;
            }

            FlowBuilder.SetBuildOrder(); // MainMenu (starts the game), L01_Escape, L02-L04
            PlayerSettings.productName = "Growth Spurt";
            PlayerSettings.companyName = "clogas24";
            PlayerSettings.bundleVersion = Version;
            EditorUserBuildSettings.development = false;
            AssetDatabase.SaveAssets();

            string folder = Path.GetFullPath(Path.Combine(BuildsRoot, FolderName));
            string zip = folder + ".zip";
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            if (File.Exists(zip)) File.Delete(zip);
            Directory.CreateDirectory(folder);

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(folder, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None, // release: no Development Build
            });
            var summary = report.summary;
            string text = $"[Growth Spurt] Windows build: {summary.result}, {summary.totalErrors} error(s), {summary.totalWarnings} warning(s), " +
                          $"{summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime.TotalSeconds:0} s -> {summary.outputPath}";
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError(text);
                return false;
            }
            Debug.Log(text);

            // Debug-symbol folders Unity writes next to the build are not for players.
            foreach (string sub in Directory.GetDirectories(folder))
            {
                string name = Path.GetFileName(sub);
                if (name.EndsWith("_DoNotShip") || name.EndsWith("_BackUpThisFolder_ButDontShipItWithYourGame")) Directory.Delete(sub, true);
            }

            ZipFile.CreateFromDirectory(folder, zip, System.IO.Compression.CompressionLevel.Optimal, true);
            Debug.Log($"[Growth Spurt] Zip: {zip} ({new FileInfo(zip).Length / (1024f * 1024f):0.0} MB)");
            return true;
        }
    }
}
