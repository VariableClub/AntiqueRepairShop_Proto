using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Dokkaebi.EditorTools
{
    // Quest 3 APK 빌드 (WBS 6주차 강민우 7번 ★빌드 동결, 6번 OPS-03 프레임 검수용 빌드).
    //  메뉴 「도깨비 > Quest APK 빌드」 : Builds/Quest/ 에 APK를 만든다
    //  메뉴 「도깨비 > Quest APK 빌드 후 기기에서 실행」 : USB로 연결된 Quest에 바로 설치·실행 (Build And Run)
    //  명령줄(에디터를 닫은 상태):
    //    Unity -batchmode -quit -projectPath <프로젝트> -buildTarget Android -executeMethod Dokkaebi.EditorTools.QuestApkBuilder.BuildCli -logFile build.log
    //  - 씬은 Game_Logic 하나만 넣는다 (다른 씬을 불러오는 코드가 없음. BasicScene·SampleScene은 템플릿 씬)
    //  - 파일 이름: Dokkaebi_<날짜_시각>_<git 커밋 7자리>.apk → 동결 기록에 커밋과 APK를 짝지어 남길 수 있다
    //  - 개발 빌드가 아니다 (동결본 = 발표에서 실행할 것과 같은 설정). 로그는 AlphaLog 파일로 남는다
    public static class QuestApkBuilder
    {
        const string ScenePath = "Assets/Scenes/Game_Logic.unity";
        const string OutDir = "Builds/Quest";

        [MenuItem("도깨비/Quest APK 빌드", priority = 200)]
        public static void BuildMenu() { Build(false, true); }

        [MenuItem("도깨비/Quest APK 빌드 후 기기에서 실행", priority = 201)]
        public static void BuildAndRunMenu() { Build(true, true); }

        // 명령줄용. 실패하면 종료 코드 1
        public static void BuildCli()
        {
            bool ok = Build(false, false);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build(bool run, bool interactive)
        {
            // 1) 플랫폼: Android가 아니면 바꾼다 (처음 한 번은 오래 걸림)
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (interactive && !EditorUtility.DisplayDialog("Quest APK 빌드", "지금 플랫폼이 Android가 아닙니다. Android로 바꾼 뒤 빌드할까요? (처음에는 몇 분 걸립니다)", "바꾸고 빌드", "취소"))
                    return false;
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                { Debug.LogError("[APK 빌드] Android로 바꾸지 못함. Unity Hub에서 Android Build Support 모듈(OpenJDK·SDK·NDK 포함)을 설치했는지 확인"); return false; }
            }

            // 2) 씬: 열린 씬에 저장 안 한 변경이 있으면 묻는다
            if (interactive && !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            { Debug.LogError($"[APK 빌드] {ScenePath}가 없음. 「도깨비 > 3주차 알파 씬 만들기」로 먼저 만든다"); return false; }

            // 3) XR: Android에서 OpenXR이 켜져 있는지 (꺼져 있으면 Quest에서 평면 화면 앱으로 뜬다)
            var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            if (xr == null || xr.Manager == null || xr.Manager.activeLoaders.Count == 0)
                Debug.LogWarning("[APK 빌드] Android XR 플러그인(OpenXR)이 꺼져 있음 → Project Settings > XR Plug-in Management > Android 탭에서 OpenXR을 켠다");

            // 4) 빌드
            Directory.CreateDirectory(OutDir);
            string commit = GitShort();
            string file = $"Dokkaebi_{DateTime.Now:yyyyMMdd_HHmm}{(string.IsNullOrEmpty(commit) ? "" : "_" + commit)}.apk";
            string path = Path.Combine(OutDir, file);
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = run ? BuildOptions.AutoRunPlayer : BuildOptions.None,
            };
            EditorUserBuildSettings.buildAppBundle = false; // Quest에는 .aab가 아니라 .apk
            Debug.Log($"[APK 빌드] 시작: {path} (패키지 {PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)}, 버전 {PlayerSettings.bundleVersion}, 커밋 {commit})");
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            var sum = report.summary;
            if (sum.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[APK 빌드] 실패: {sum.result}, 에러 {sum.totalErrors}개. 콘솔의 빨간 줄을 확인");
                return false;
            }
            double mb = sum.totalSize / (1024.0 * 1024.0);
            Debug.Log($"[APK 빌드] 끝: {Path.GetFullPath(path)} ({mb:0.0}MB, {sum.totalTime.TotalMinutes:0.0}분, 경고 {sum.totalWarnings}개)");
            if (interactive && !run) EditorUtility.RevealInFinder(path);
            return true;
        }

        // 지금 커밋 7자리. git이 없거나 실패하면 빈 문자열
        static string GitShort()
        {
            try
            {
                var psi = new ProcessStartInfo("git", "rev-parse --short=7 HEAD")
                { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Directory.GetCurrentDirectory() };
                using (var p = Process.Start(psi))
                {
                    string s = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit(3000);
                    return p.ExitCode == 0 ? s : "";
                }
            }
            catch { return ""; }
        }
    }
}
