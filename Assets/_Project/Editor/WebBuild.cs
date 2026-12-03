using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Mosaic.Editor
{
    public static class WebBuild
    {
        [MenuItem("Mosaic/Web/Build and Run")]
        public static void BuildAndRun() => Build(BuildOptions.AutoRunPlayer);

        public static void BuildForPages()
        {
            PlayerSettings.WebGL.decompressionFallback = true;
            Build(BuildOptions.None);
        }

        private static void Build(BuildOptions options)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                throw new BuildFailedException("File > Build Profiles에서 Web을 선택하고 Switch Platform 후 다시 실행하세요.");

            const string output = "Builds/WebGL";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/_Project/Scenes/MainScene.unity" },
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = options
            });

            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Web 빌드 결과: {report.summary.result}. Console에서 빌드 로그를 확인하세요.");

            Debug.Log($"Web 빌드 완료: {output}");
        }
    }
}
