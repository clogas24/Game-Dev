using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GrowthSpurt.EditorTools
{
    /// <summary>
    /// Release (non-development) builds of the whole game (MainMenu, L01_Escape, the three alarm levels) into the
    /// repository's "builds" folder, each with a zip next to it (the zips are what go on Box):
    ///   builds/Growth Spurt Windows/GrowthSpurt.exe        + builds/Growth Spurt Windows.zip
    ///   builds/Growth Spurt Mac/GrowthSpurt.app             + builds/Growth Spurt Mac.zip   (Intel + Apple Silicon)
    ///   builds/Growth Spurt Linux/GrowthSpurt.x86_64        + builds/Growth Spurt Linux.zip
    /// The repo's .gitignore leaves /builds/ out of git.
    /// Menus: Tools > Growth Spurt > Build Windows / Build All Platforms. Batch mode, Editor closed:
    /// <code>
    /// Unity.exe -batchmode -nographics -projectPath . -executeMethod GrowthSpurt.EditorTools.GrowthSpurtBuild.BuildAllBatch -logFile build.log
    /// </code>
    /// </summary>
    public static class GrowthSpurtBuild
    {
        private const string Version = "1.0.0";
        // The project is "Final Project/GrowthSpurt"; the builds folder is at the top of the repository.
        private const string BuildsRoot = "../../builds";

        private static readonly (BuildTarget target, string folder, string file)[] Platforms =
        {
            (BuildTarget.StandaloneWindows64, "Growth Spurt Windows", "GrowthSpurt.exe"),
            (BuildTarget.StandaloneOSX, "Growth Spurt Mac", "GrowthSpurt.app"),
            (BuildTarget.StandaloneLinux64, "Growth Spurt Linux", "GrowthSpurt.x86_64"),
        };

        [MenuItem("Tools/Growth Spurt/Build Windows (repo builds folder)", priority = 60)]
        public static void BuildWindowsMenu()
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (BuildWindows()) EditorUtility.RevealInFinder(ZipPath(Platforms[0].folder));
        }

        [MenuItem("Tools/Growth Spurt/Build All Platforms (Windows, Mac, Linux)", priority = 61)]
        public static void BuildAllMenu()
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (BuildAll()) EditorUtility.RevealInFinder(ZipPath(Platforms[0].folder));
        }

        // -executeMethod entry points
        public static void BuildWindowsBatch() => EditorApplication.Exit(BuildWindows() ? 0 : 1);
        public static void BuildAllBatch() => EditorApplication.Exit(BuildAll() ? 0 : 1);
        public static void BuildMacLinuxBatch() => EditorApplication.Exit(BuildPlatforms(Platforms.Skip(1).ToArray()) ? 0 : 1);

        public static bool BuildWindows() => BuildPlatforms(Platforms[0]);
        public static bool BuildAll() => BuildPlatforms(Platforms);

        private static bool BuildPlatforms(params (BuildTarget target, string folder, string file)[] platforms)
        {
            if (!Prepare()) return false;
            BuildTarget original = EditorUserBuildSettings.activeBuildTarget;
            bool ok = true;
            foreach (var p in platforms) ok &= Build(p.target, p.folder, p.file);
            // Leave the project on the platform it was on.
            if (EditorUserBuildSettings.activeBuildTarget != original)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(original), original);
            return ok;
        }

        private static bool Prepare()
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
            FlowBuilder.SetBuildOrder(); // MainMenu (starts the game), L01_Escape, L02-L04
            PlayerSettings.productName = "Growth Spurt";
            PlayerSettings.companyName = "clogas24";
            PlayerSettings.bundleVersion = Version;
            EditorUserBuildSettings.development = false;
            AssetDatabase.SaveAssets();
            return true;
        }

        private static string ZipPath(string folderName) => Path.GetFullPath(Path.Combine(BuildsRoot, folderName)) + ".zip";

        private static bool Build(BuildTarget target, string folderName, string fileName)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            {
                Debug.LogError($"[Growth Spurt] {target}: build support for this platform is not installed in this Editor.");
                return false;
            }
            string folder = Path.GetFullPath(Path.Combine(BuildsRoot, folderName));
            string zip = ZipPath(folderName);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            if (File.Exists(zip)) File.Delete(zip);
            Directory.CreateDirectory(folder);
            // One Mac app for both Intel and Apple Silicon (the default is the Editor's own architecture only).
            if (target == BuildTarget.StandaloneOSX)
                EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "x64ARM64");

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(folder, fileName),
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None, // release: no Development Build
            });
            var summary = report.summary;
            string text = $"[Growth Spurt] {target} build: {summary.result}, {summary.totalErrors} error(s), {summary.totalWarnings} warning(s), " +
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

            File.WriteAllText(Path.Combine(folder, "HOW TO RUN.txt"), HowToRun(target));
            ZipFile.CreateFromDirectory(folder, zip, System.IO.Compression.CompressionLevel.Optimal, true);
            if (target != BuildTarget.StandaloneWindows64) MarkUnixPermissions(zip);
            Debug.Log($"[Growth Spurt] Zip: {zip} ({new FileInfo(zip).Length / (1024f * 1024f):0.0} MB)");
            return true;
        }

        private static string HowToRun(BuildTarget target)
        {
            string common = "Growth Spurt " + Version + "\r\nStart from the main menu: Story Mode (the main level, about 5-10 minutes) or Time Trial (three alarm levels).\r\n" +
                            "Controls: WASD move, mouse look, Space jump, Shift sprint, E grow, Q shrink, R back to checkpoint, Esc pause. Gamepads work too.\r\n\r\n";
            switch (target)
            {
                case BuildTarget.StandaloneOSX:
                    return common +
                           "macOS (Intel and Apple Silicon):\r\n" +
                           "1. Unzip, then right-click GrowthSpurt.app > Open, and click Open in the dialog (the app isn't from the App Store).\r\n" +
                           "2. If macOS says the app is damaged or can't be opened, open Terminal in this folder and run:\r\n" +
                           "   xattr -cr GrowthSpurt.app && codesign --force --deep -s - GrowthSpurt.app\r\n" +
                           "   then open it again.\r\n";
                case BuildTarget.StandaloneLinux64:
                    return common +
                           "Linux (x86_64):\r\n" +
                           "1. Unzip and run ./GrowthSpurt.x86_64\r\n" +
                           "2. If it won't start, run: chmod +x GrowthSpurt.x86_64 and try again.\r\n";
                default:
                    return common +
                           "Windows (64-bit):\r\n" +
                           "1. Unzip the whole folder, then run GrowthSpurt.exe.\r\n" +
                           "2. If Windows SmartScreen appears, click More info > Run anyway.\r\n";
            }
        }

        /// <summary>
        /// Zips written on Windows carry no Unix permissions, so macOS and Linux would unpack the game without its
        /// executable bit. This marks every entry in the zip's central directory as made on Unix, with mode 755 for the
        /// executables (the Linux binary and .so files, everything in a Mac app's Contents/MacOS, .dylib files) and
        /// 644 for everything else.
        /// </summary>
        private static void MarkUnixPermissions(string zipPath)
        {
            byte[] data = File.ReadAllBytes(zipPath);
            // End of central directory record: find it from the end.
            int eocd = -1;
            for (int i = data.Length - 22; i >= 0; i--)
                if (data[i] == 0x50 && data[i + 1] == 0x4b && data[i + 2] == 0x05 && data[i + 3] == 0x06) { eocd = i; break; }
            if (eocd < 0) { Debug.LogWarning("[Growth Spurt] Zip: no central directory found; permissions not set."); return; }
            int count = System.BitConverter.ToUInt16(data, eocd + 10);
            int pos = (int)System.BitConverter.ToUInt32(data, eocd + 16);
            for (int n = 0; n < count; n++)
            {
                if (System.BitConverter.ToUInt32(data, pos) != 0x02014b50) break;
                int nameLen = System.BitConverter.ToUInt16(data, pos + 28);
                int extraLen = System.BitConverter.ToUInt16(data, pos + 30);
                int commentLen = System.BitConverter.ToUInt16(data, pos + 32);
                string name = System.Text.Encoding.UTF8.GetString(data, pos + 46, nameLen).Replace('\\', '/');
                bool dir = name.EndsWith("/");
                bool exec = name.EndsWith(".x86_64") || name.EndsWith(".so") || name.Contains(".so.") || name.EndsWith(".dylib") ||
                            name.Contains(".app/Contents/MacOS/");
                uint mode = dir ? 0x41EDu /* drwxr-xr-x */ : exec ? 0x81EDu /* -rwxr-xr-x */ : 0x81A4u /* -rw-r--r-- */;
                data[pos + 5] = 3; // "version made by": Unix
                System.BitConverter.GetBytes((mode << 16) | (dir ? 0x10u : 0u)).CopyTo(data, pos + 38);
                pos += 46 + nameLen + extraLen + commentLen;
            }
            File.WriteAllBytes(zipPath, data);
        }
    }
}
