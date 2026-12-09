using UnityEditor;
using UnityEngine;
using UnityEngine.XR;

namespace Dokkaebi.EditorTools
{
    // 에디터 플레이테스트용 PC 조작 (키보드·마우스). 12월 9일 요청: 헤드셋 없이 에디터에서 바로 확인하기 위함.
    //  - XRI가 기본 제공하는 샘플 「XR Interaction Simulator」 프리팹을 재생 시작 때 씬에 넣는다. 직접 만든 입력 코드는 없다.
    //  - Editor 폴더 스크립트라 빌드(Quest APK)에는 들어가지 않는다. 재생이 끝나면 씬에 넣은 오브젝트는 사라진다 (씬 파일은 바뀌지 않음).
    //  - XR 기기가 실제로 켜져 있으면(Link·Air Link 등) 넣지 않는다 → 컨트롤러·기기 기준 동작은 그대로.
    //  - 메뉴 「도깨비 > 에디터 PC 조작 켜기」로 끌 수 있다 (EditorPrefs, 기본값 켜짐).
    [InitializeOnLoad]
    public static class EditorPlaytestSimulator
    {
        const string PrefKey = "Dokkaebi.EditorPlaytestSimulator";
        const string MenuPath = "도깨비/에디터 PC 조작 켜기";
        const string PrefabName = "XR Interaction Simulator";
        const string PrefabSuffix = "/XR Interaction Simulator/XR Interaction Simulator.prefab";

        static EditorPlaytestSimulator()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static bool Enabled
        {
            get { return EditorPrefs.GetBool(PrefKey, true); }
            set { EditorPrefs.SetBool(PrefKey, value); }
        }

        [MenuItem(MenuPath, priority = 300)]
        static void Toggle() { Enabled = !Enabled; }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate() { Menu.SetChecked(MenuPath, Enabled); return true; }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!Enabled) return;
            if (XRSettings.isDeviceActive) return; // 실제 XR 기기가 켜져 있으면 시뮬레이터를 넣지 않는다
            if (GameObject.Find(PrefabName) != null) return; // 이미 있으면 중복으로 넣지 않는다

            string path = null;
            foreach (var guid in AssetDatabase.FindAssets(PrefabName + " t:Prefab"))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith(PrefabSuffix)) { path = p; break; }
            }
            if (path == null)
            {
                Debug.LogWarning("[에디터 PC 조작] 샘플 「XR Interaction Simulator」가 없습니다. Package Manager > XR Interaction Toolkit > Samples에서 가져오세요.");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)Object.Instantiate(prefab);
            go.name = PrefabName;
            Debug.Log("[에디터 PC 조작] XR Interaction Simulator를 켰습니다. (에디터 재생 중에만 · 빌드에는 포함되지 않음)");
        }
    }
}
