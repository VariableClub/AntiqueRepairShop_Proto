using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Dokkaebi
{
    // 물건별 수선 기록 (REP-04 손상 기록, REP-02 오조작 횟수, HNT 힌트 도달 단계).
    // 기획서 11장: 한 물건에서 억지가 여러 번 일어나도 손상은 한 번으로 기록하고,
    // 손상된 단계는 단계마다 남긴다(21-4). 저장(SaveSystem)이 Export·Import로 이 값을 파일에 쓰고 되살린다.
    // 일지용 행동 기록 (SAV-07, 기획서 12/21 3.4): 수선 순서·걸린 시간·귀에 댄 횟수·확인한 단서·처리 결과
    public static class RepairRecord
    {
        class Entry
        {
            public bool damaged;
            public readonly List<int> damagedSteps = new List<int>();
            public readonly List<string> reasons = new List<string>();
            public int wrongCount;
            public readonly Dictionary<int, int> hintLevels = new Dictionary<int, int>(); // 단계 → 도달한 힌트 단계 (SAV-07 '힌트 도달 단계')
            public readonly List<int> order = new List<int>();
            public float seconds;
            public int earCount;
            public readonly List<string> clues = new List<string>();
            public string processed = "";
        }

        static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { entries.Clear(); }

        static Entry Get(string item)
        {
            if (!entries.TryGetValue(item, out var e)) { e = new Entry(); entries.Add(item, e); }
            return e;
        }

        // 억지 손상 기록. 이 단계가 처음 손상되면 true.
        public static bool MarkDamage(string item, int step, string reason)
        {
            var e = Get(item);
            bool firstForItem = !e.damaged;
            e.damaged = true;
            e.reasons.Add($"{step}단계: {reason}");
            bool newStep = !e.damagedSteps.Contains(step);
            if (newStep) e.damagedSteps.Add(step);
            Debug.Log($"[손상 기록] {item}: {step}단계 {reason} → 물건 손상 {(firstForItem ? "기록(1회)" : "이미 기록됨")}, 손상 단계 [{string.Join(", ", e.damagedSteps)}]");
            return newStep;
        }

        public static void AddWrong(string item, int step)
        {
            var e = Get(item);
            e.wrongCount++;
            Debug.Log($"[오조작] {item}: {step}단계 틀린 조작 (누적 {e.wrongCount}회, 기억에는 영향 없음)");
        }

        // 힌트 도달 단계 기록 (HNT-01). 단계마다 가장 높이 올라간 힌트 단계만 남긴다
        public static void MarkHint(string item, int step, int level)
        {
            var e = Get(item);
            if (!e.hintLevels.TryGetValue(step, out int prev) || level > prev) e.hintLevels[step] = level;
        }

        public static int HintLevel(string item, int step)
        {
            return entries.TryGetValue(item, out var e) && e.hintLevels.TryGetValue(step, out int l) ? l : 0;
        }

        public static bool IsDamaged(string item) { return entries.TryGetValue(item, out var e) && e.damaged; }
        public static bool IsStepDamaged(string item, int step) { return entries.TryGetValue(item, out var e) && e.damagedSteps.Contains(step); }
        public static IReadOnlyList<int> DamagedSteps(string item)
        {
            return entries.TryGetValue(item, out var e) ? e.damagedSteps : (IReadOnlyList<int>)System.Array.Empty<int>();
        }
        public static int WrongCount(string item) { return entries.TryGetValue(item, out var e) ? e.wrongCount : 0; }

        public static string Summary(string item)
        {
            if (!entries.TryGetValue(item, out var e)) return $"{item}: 손상 없음, 오조작 0회";
            var sb = new StringBuilder();
            sb.Append($"{item}: 손상 {(e.damaged ? "있음" : "없음")}");
            if (e.damaged) sb.Append($" (단계 [{string.Join(", ", e.damagedSteps)}] / {string.Join(" · ", e.reasons)})");
            sb.Append($", 오조작 {e.wrongCount}회");
            if (e.hintLevels.Count > 0)
            {
                var hints = new List<string>();
                foreach (var kv in e.hintLevels) hints.Add($"{kv.Key}단계 {kv.Value}");
                sb.Append($", 힌트 [{string.Join(", ", hints)}]");
            }
            if (e.order.Count > 0) sb.Append($", 순서 [{string.Join("→", e.order)}], {e.seconds:0}초, 귀에 댐 {e.earCount}회, 단서 [{string.Join(", ", e.clues)}]");
            return sb.ToString();
        }

        // ---- 일지용 행동 기록 (SAV-07) ----

        public static void AddOrder(string item, int step) { var e = Get(item); if (!e.order.Contains(step)) e.order.Add(step); }
        public static IReadOnlyList<int> Order(string item) { return entries.TryGetValue(item, out var e) ? e.order : (IReadOnlyList<int>)System.Array.Empty<int>(); }
        public static void AddTime(string item, float dt) { Get(item).seconds += dt; }
        public static void SetProcessed(string item, string kind) { Get(item).processed = kind; }
        public static string Processed(string item) { return entries.TryGetValue(item, out var e) ? e.processed : ""; }

        public static void AddEar(string item)
        {
            var e = Get(item);
            e.earCount++;
            Debug.Log($"[기록] {item}: 귀에 댐 {e.earCount}회");
        }

        public static void AddClue(string item, string clue)
        {
            var e = Get(item);
            if (e.clues.Contains(clue)) return;
            e.clues.Add(clue);
            Debug.Log($"[기록] {item}: 단서 확인 ({clue})");
        }

        // ---- 저장 (SAV-01·03) ----

        public static List<SaveItem> Export()
        {
            var list = new List<SaveItem>();
            foreach (var kv in entries)
            {
                var e = kv.Value;
                var s = new SaveItem
                {
                    id = kv.Key, wrongCount = e.wrongCount, seconds = e.seconds, earCount = e.earCount, processed = e.processed,
                    order = new List<int>(e.order), damagedSteps = new List<int>(e.damagedSteps),
                    reasons = new List<string>(e.reasons), clues = new List<string>(e.clues),
                };
                foreach (var h in e.hintLevels) { s.hintSteps.Add(h.Key); s.hintLevels.Add(h.Value); }
                list.Add(s);
            }
            return list;
        }

        public static void Import(List<SaveItem> items)
        {
            entries.Clear();
            if (items == null) return;
            foreach (var s in items)
            {
                if (s == null || string.IsNullOrEmpty(s.id)) continue;
                var e = Get(s.id);
                e.wrongCount = s.wrongCount; e.seconds = s.seconds; e.earCount = s.earCount; e.processed = s.processed ?? "";
                e.order.AddRange(s.order); e.damagedSteps.AddRange(s.damagedSteps); e.reasons.AddRange(s.reasons); e.clues.AddRange(s.clues);
                e.damaged = e.damagedSteps.Count > 0;
                for (int i = 0; i < s.hintSteps.Count && i < s.hintLevels.Count; i++) e.hintLevels[s.hintSteps[i]] = s.hintLevels[i];
            }
        }

        public static void Clear() { entries.Clear(); }
    }
}
