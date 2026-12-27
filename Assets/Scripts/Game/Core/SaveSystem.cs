using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Dokkaebi
{
    // 저장 파일 내용 (JsonUtility라 공개 필드만 쓴다)
    [Serializable]
    public class SaveItem
    {
        public string id;
        public List<int> order = new List<int>();        // 마친 단계 (마친 순서대로)
        public List<int> damagedSteps = new List<int>(); // 손상된 단계
        public List<string> reasons = new List<string>();
        public int wrongCount;
        public List<int> hintSteps = new List<int>();    // hintSteps[i] 단계에서 hintLevels[i]까지 힌트가 올라감
        public List<int> hintLevels = new List<int>();
        public float seconds;                            // 수선에 걸린 시간 (S2 상태인 동안)
        public int earCount;                             // 귀에 댄 횟수
        public List<string> clues = new List<string>();  // 확인한 단서
        public string processed = "";                    // 처리 결과. 비어 있으면 아직
    }

    [Serializable]
    public class SaveData
    {
        public int version;
        public int night;         // 0 도입부, 1~3 밤
        public bool ended;        // 엔딩을 봄 → 타이틀에 새로 시작만
        public string ending = "";
        public List<SaveItem> items = new List<SaveItem>();
    }

    // 자동 저장 (SAV-01·02·03·04·07). 기획서 12/21 3.5.
    //  - 저장 1개. 기기 안 JSON 파일(버전 번호 포함). 임시 파일에 먼저 쓴 뒤 바꾸고 직전 파일 하나를 백업으로 남긴다
    //  - 저장 시점: 수선 단계를 마쳤을 때, 손상이 생긴 순간, 물건을 처리한 직후, 다음 밤이 시작될 때, 엔딩을 선택할 때
    //  - 헤드셋을 벗어 앱이 멈추면 그때까지의 내용을 파일에 쓴다
    //  - 파일이 깨졌으면 저장을 비우고 새로 시작만 보여 준다
    //  - 일지용 행동 기록(순서·시간·힌트·오조작·귀에 댄 횟수·단서)은 RepairRecord에 모으고 저장할 때 함께 쓴다
    //  - 기억 소리는 저장하지 않는다. 마친 단계와 손상 기록으로 다시 쌓는다
    // GameFlow가 실행 때 붙인다 (씬에 따로 놓지 않아도 된다)
    public class SaveSystem : MonoBehaviour
    {
        const int Version = 1;
        static string MainPath => Path.Combine(Application.persistentDataPath, "save.json");
        static string TempPath => Path.Combine(Application.persistentDataPath, "save.tmp");
        static string BackupPath => Path.Combine(Application.persistentDataPath, "save.bak.json");

        // 불러와서 장면을 다시 세우는 동안에는 기록·저장하지 않는다
        public static bool Suspended;

        public GameFlow flow;
        SaveData data;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Suspended = false; }

        void OnEnable()
        {
            GameEvents.StepCompleted += OnStep;
            GameEvents.ForceDamaged += OnDamaged;
            GameEvents.ProcessCompleted += OnProcessed;
            GameEvents.NightStarted += OnNight;
            GameEvents.EndingChosen += OnEnding;
        }

        void OnDisable()
        {
            GameEvents.StepCompleted -= OnStep;
            GameEvents.ForceDamaged -= OnDamaged;
            GameEvents.ProcessCompleted -= OnProcessed;
            GameEvents.NightStarted -= OnNight;
            GameEvents.EndingChosen -= OnEnding;
        }

        void Update()
        {
            if (data != null && !Suspended && flow != null && flow.State == NightState.S2_Repair && flow.bear != null)
                RepairRecord.AddTime(flow.bear.itemId, Time.deltaTime);
        }

        void OnApplicationPause(bool paused) { if (paused) Save("앱 멈춤"); }
        void OnApplicationQuit() { Save("앱 끝"); }

        void OnStep(string item, int step)
        {
            if (Suspended) return;
            RepairRecord.AddOrder(item, step);
            Save($"{item} {step}단계 완료");
        }

        void OnDamaged(string item, int step, string reason) { Save($"{item} {step}단계 손상"); }

        void OnProcessed(string item, string kind)
        {
            if (Suspended) return;
            RepairRecord.SetProcessed(item, kind);
            Save($"{item} 처리 ({kind})");
        }

        void OnNight(int night, string label)
        {
            if (Suspended || data == null) return;
            data.night = night;
            Save($"{label} 시작");
        }

        void OnEnding(string kind)
        {
            if (Suspended || data == null) return;
            data.ending = kind;
            data.ended = true;
            Save($"엔딩 ({kind})");
        }

        // 새로 시작: 기존 저장을 덮어쓴다
        public void NewGame()
        {
            RepairRecord.Clear();
            data = new SaveData { version = Version };
            Save("새로 시작");
        }

        public void Continue(SaveData loaded)
        {
            data = loaded;
            RepairRecord.Import(loaded.items);
        }

        public void Save(string why)
        {
            if (Suspended || data == null) return; // 타이틀에서 고르기 전에는 쓰지 않는다
            data.items = RepairRecord.Export();
            try
            {
                using (var fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write))
                {
                    byte[] bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true); // 기기 저장 공간까지 확실히 쓴다
                }
                if (File.Exists(MainPath))
                {
                    File.Copy(MainPath, BackupPath, true);
                    File.Delete(MainPath);
                }
                File.Move(TempPath, MainPath);
                Debug.Log($"[저장] {why}");
            }
            catch (Exception e) { Debug.LogWarning($"[저장] 실패 ({why}): {e.Message}"); }
        }

        // 저장을 읽는다. 없거나 깨졌으면 null (깨진 파일은 비운다)
        public static SaveData Load()
        {
            // 파일을 바꾸는 순간 앱이 꺼졌으면 다 쓴 임시 파일만 남아 있다
            string path = File.Exists(MainPath) ? MainPath : File.Exists(TempPath) ? TempPath : null;
            if (path == null) return null;
            try
            {
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path, Encoding.UTF8));
                if (d == null || d.version != Version || d.items == null || d.night < 0 || d.night > 3)
                    throw new InvalidDataException(d == null ? "내용 없음" : $"버전 {d.version}, 밤 {d.night}");
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[저장] 파일을 읽지 못해 비움: {e.Message}");
                try { File.Delete(path); } catch (Exception e2) { Debug.LogWarning($"[저장] 지우지 못함: {e2.Message}"); }
                return null;
            }
        }
    }
}
