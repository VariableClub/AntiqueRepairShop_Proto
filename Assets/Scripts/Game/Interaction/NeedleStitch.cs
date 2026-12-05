using System;
using UnityEngine;

namespace Dokkaebi
{
    // 맞추기(순서) - 바늘구멍 꿰매기 (곰 인형 5단계, 13장).
    //  - 바늘을 쥔 채 바늘 끝이 구멍 중심 1.5cm 안에 들어오면 통과 (Q-054 예외: 놓지 않고 판정)
    //  - 순서가 틀린 구멍이면 틀린 조작 (오조작 +1, 둔탁한 진동). 쥔 바늘은 튕길 수 없어 진동으로 알린다
    //  - 4번째 구멍을 통과한 뒤 바늘을 15cm 이상 당기면 완료 (마지막 실 당기기)
    //  - 놓아도 진행도는 유지 (Q-183). 실은 미리 만든 모델을 켠다 (Q-181)
    //  - 바늘은 양 끝이 똑같이 생겨서 어느 끝으로 찔러도 통과로 본다
    //  - 다음에 꿸 구멍은 밝게 커졌다 작아지며 알려 준다 (순서를 몰라 틀린 구멍만 찌르는 일을 막는다)
    // 7주차 P1 (12/5 작업 지침 '바느질 수선 수정'): useBands를 켜면 구멍 순서 대신 '양쪽 띠' 판정
    //  - 찢어진 곳 양옆(왼쪽·오른쪽 가장자리)을 따라 긴 상자 콜라이더(트리거) 2개를 둔다
    //  - 바늘 끝(어느 끝이든)이 두 띠를 모두 지나면 1땀. 순서·방향 무관. 총 stitchesRequired(3)땀이면 완료
    //  - 한 띠 안에 머무는 동안은 다시 세지 않는다: 띠에 '들어가는 순간'만 센다. 1땀을 센 뒤에는 두 띠 밖으로 나와야 다음 땀을 센다
    //  - 땀마다 부품 결합 이벤트(힌트 타이머 처음부터)와 HolePassed(실 모델 한 가닥 켜기)를 보낸다 (이전 구멍 통과와 같은 연결)
    //  - 틀린 조작은 없다 (순서가 없으므로). 마지막 실 당기기(15cm)는 pullAfterStitches를 켤 때만 (기본 꺼짐: 3땀이면 바로 완료)
    //  - 아직 지나지 않은 띠가 밝게 숨 쉬며 다음에 지날 쪽을 알려 준다 (구멍 밝히기와 같은 방식)
    public class NeedleStitch : MonoBehaviour
    {
        public string itemId = "bear";
        public int step = 5;
        public Grabbable needle;
        public Transform tip;
        public Transform[] holes;
        [Tooltip("바늘 끝이 구멍 중심에서 이 거리 안이면 통과 (m). 13장 시작값 1.5cm에서 실기 확인 뒤 넓힘")]
        public float tolerance = 0.02f;
        public float pullDistance = 0.15f;
        public float wrongCooldown = 0.6f;
        public bool active;

        [Header("양쪽 띠 판정 (7주차 P1)")]
        [Tooltip("켜면 구멍 순서 대신 양쪽 띠 판정")]
        public bool useBands;
        [Tooltip("찢어진 곳 양옆 긴 상자 콜라이더 2개 (트리거). 바늘 끝이 둘 다 지나면 1땀")]
        public BoxCollider[] bands = new BoxCollider[0];
        [Tooltip("완료에 필요한 땀 수")]
        public int stitchesRequired = 3;
        [Tooltip("마지막 땀 뒤 실 당기기(pullDistance)까지 해야 완료인지")]
        public bool pullAfterStitches;
        [Tooltip("띠 콜라이더를 이만큼(m) 사방으로 넓혀 판정 (손 떨림 여유)")]
        public float bandMargin = 0.004f;

        [Tooltip("다음에 꿸 구멍 색")]
        public Color nextHoleColor = new Color(1f, 0.85f, 0.3f);
        [Tooltip("다음에 꿸 구멍이 커지는 배율")]
        public float nextHoleScale = 1.8f;

        public int Passed { get; private set; }  // 구멍 모드: 통과한 구멍 수 / 띠 모드: 성공한 땀 수
        public int Required => useBands ? Mathf.Max(1, stitchesRequired) : holes != null ? holes.Length : 0;
        public bool Completed { get; private set; }
        public event Action<int> HolePassed;
        public event Action OnCompleted;

        float nextWrong;
        bool[] bandTouched, bandInside;
        bool waitClear;
        Renderer[] bandRenderers;
        Color[] bandBaseColors;
        Vector3[] holeScales;
        Renderer[] holeRenderers;
        MaterialPropertyBlock block;
        int shown = -1;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            // 바늘은 이 단계(5단계 바느질)에서만 잡힌다 (12/5 실행 확인: 프롤로그에서 바늘만 만짐)
            if (needle != null) needle.SetOnlyInRepairStep(step);
            block = new MaterialPropertyBlock();
            int n = holes != null ? holes.Length : 0;
            holeScales = new Vector3[n];
            holeRenderers = new Renderer[n];
            for (int i = 0; i < n; i++)
            {
                if (holes[i] == null) continue;
                holeScales[i] = holes[i].localScale;
                holeRenderers[i] = holes[i].GetComponent<Renderer>();
            }
            int b = bands != null ? bands.Length : 0;
            bandTouched = new bool[b];
            bandInside = new bool[b];
            bandRenderers = new Renderer[b];
            bandBaseColors = new Color[b];
            for (int i = 0; i < b; i++)
            {
                if (bands[i] == null) continue;
                bandRenderers[i] = bands[i].GetComponentInChildren<Renderer>(true); // 보이는 띠는 콜라이더의 자식 판
                var m = bandRenderers[i] != null ? bandRenderers[i].sharedMaterial : null;
                bandBaseColors[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : new Color(1f, 0.85f, 0.3f, 0.3f);
            }
        }

        // 다음 구멍 하나만 밝게 키운다. next가 범위 밖이면 모두 원래대로
        void ShowNext(int next)
        {
            if (holeScales == null) return;
            if (next != shown)
            {
                for (int i = 0; i < holeScales.Length; i++)
                {
                    if (holes[i] == null) continue;
                    holes[i].localScale = holeScales[i];
                    if (holeRenderers[i] == null) continue;
                    if (i == next) { block.SetColor(BaseColorId, nextHoleColor); holeRenderers[i].SetPropertyBlock(block); }
                    else holeRenderers[i].SetPropertyBlock(null);
                }
                shown = next;
            }
            if (next >= 0 && next < holeScales.Length && holes[next] != null)
                holes[next].localScale = holeScales[next] * Mathf.Lerp(1f, nextHoleScale, 0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
        }

        // 구멍에 더 가까운 쪽 바늘 끝까지의 거리 (양 끝이 똑같이 생겼다)
        float EndDistance(Vector3 point)
        {
            Vector3 other = needle.transform.TransformPoint(-needle.transform.InverseTransformPoint(tip.position));
            return Mathf.Min(Vector3.Distance(tip.position, point), Vector3.Distance(other, point));
        }

        // ---- 7주차 P1: 양쪽 띠 판정 ----

        // 점이 띠 상자(조금 넓힌) 안에 있는지
        bool InBand(BoxCollider box, Vector3 world)
        {
            Vector3 p = box.transform.InverseTransformPoint(world) - box.center;
            Vector3 s = box.transform.lossyScale;
            Vector3 half = box.size * 0.5f;
            // 여유(bandMargin, m)를 로컬 단위로 바꿔 더한다
            half.x += bandMargin / Mathf.Max(1e-4f, Mathf.Abs(s.x));
            half.y += bandMargin / Mathf.Max(1e-4f, Mathf.Abs(s.y));
            half.z += bandMargin / Mathf.Max(1e-4f, Mathf.Abs(s.z));
            return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
        }

        // 바늘 양 끝 중 하나라도 띠 안이면 안에 있다 (바늘 양 끝이 똑같이 생겼다)
        bool NeedleInBand(BoxCollider box)
        {
            Vector3 other = needle.transform.TransformPoint(-needle.transform.InverseTransformPoint(tip.position));
            return InBand(box, tip.position) || InBand(box, other);
        }

        // 아직 지나지 않은 띠가 숨 쉬듯 밝아진다. show가 false면 모두 원래대로
        void ShowBands(bool show)
        {
            if (bandRenderers == null) return;
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < bandRenderers.Length; i++)
            {
                var r = bandRenderers[i];
                if (r == null) continue;
                if (r.enabled != show) r.enabled = show;
                if (!show) continue;
                var c = bandBaseColors[i];
                bool next = !bandTouched[i];
                c.a = next ? Mathf.Lerp(c.a, Mathf.Min(1f, c.a * 2.2f), k) : c.a * 0.5f;
                block.SetColor(BaseColorId, c);
                r.SetPropertyBlock(block);
            }
        }

        void UpdateBands()
        {
            bool ready = active && !Completed && needle != null && tip != null && bands != null && bands.Length >= 2;
            ShowBands(ready && Passed < Required);
            if (!ready || !needle.IsHeld) return;

            if (Passed >= Required)
            {
                // pullAfterStitches일 때만 여기로 온다: 마지막 띠에서 실을 당긴다
                float pulled = float.MaxValue;
                foreach (var b in bands) if (b != null) pulled = Mathf.Min(pulled, Vector3.Distance(tip.position, b.bounds.ClosestPoint(tip.position)));
                if (pulled >= pullDistance) Finish($"마지막 실을 {pulled * 100f:0}cm 당김");
                return;
            }

            bool anyInside = false;
            for (int i = 0; i < bands.Length; i++)
            {
                if (bands[i] == null) continue;
                bool inside = NeedleInBand(bands[i]);
                anyInside |= inside;
                bool entered = inside && !bandInside[i];
                bandInside[i] = inside;
                if (entered && !waitClear && !bandTouched[i])
                {
                    bandTouched[i] = true;
                    Haptics.Play(needle.Hand, Haptics.Rattle); // 띠 하나를 지남: 약한 진동
                    Debug.Log($"[바느질] {itemId}: {(i == 0 ? "왼쪽" : i == 1 ? "오른쪽" : $"{i + 1}번")} 띠 지남 ({Passed + 1}땀째)");
                }
            }
            if (waitClear && !anyInside) waitClear = false; // 두 띠 밖으로 나왔으니 다음 땀을 센다

            bool all = true;
            for (int i = 0; i < bands.Length; i++) if (bands[i] != null && !bandTouched[i]) all = false;
            if (!all) return;

            Passed++;
            for (int i = 0; i < bandTouched.Length; i++) bandTouched[i] = false;
            waitClear = true;
            Haptics.Play(needle.Hand, Haptics.Fit);
            Debug.Log($"[바느질] {itemId}: {Passed}/{Required}땀");
            GameEvents.RaisePartFitted(itemId, $"stitch{Passed}"); // 땀 하나 = 부품 결합 (21-2, 힌트 타이머 처음부터)
            HolePassed?.Invoke(Passed);
            if (Passed >= Required && !pullAfterStitches) Finish($"{Required}땀 완료");
        }

        void Finish(string why)
        {
            Completed = true;
            ShowBands(false);
            Haptics.Play(needle.Hand, Haptics.RepairDone);
            Debug.Log($"[바느질] {itemId}: {why} → 완료");
            OnCompleted?.Invoke();
        }

        // 힌트 3단계 빛 점 자리: 띠 모드면 아직 지나지 않은 띠, 구멍 모드면 다음 구멍
        public Transform HintTarget()
        {
            if (useBands && bands != null)
            {
                for (int i = 0; i < bands.Length; i++) if (bands[i] != null && (bandTouched == null || i >= bandTouched.Length || !bandTouched[i])) return bands[i].transform;
                return null;
            }
            return holes != null && Passed < holes.Length ? holes[Passed] : null;
        }

        void Update()
        {
            if (useBands) { ShowNext(-1); UpdateBands(); return; }
            bool ready = active && !Completed && needle != null && tip != null && holes != null && holes.Length > 0;
            ShowNext(ready && Passed < holes.Length ? Passed : -1);
            if (!ready || !needle.IsHeld) return;

            if (Passed < holes.Length)
            {
                for (int i = 0; i < holes.Length; i++)
                {
                    if (i < Passed) continue; // 이미 통과한 구멍은 무시
                    if (EndDistance(holes[i].position) > tolerance) continue;

                    if (i == Passed)
                    {
                        Passed++;
                        Haptics.Play(needle.Hand, Haptics.Fit);
                        Debug.Log($"[꿰매기] {itemId}: 바늘구멍 {Passed}/{holes.Length} 통과");
                        GameEvents.RaisePartFitted(itemId, $"hole{Passed}"); // 순서 맞추기 성공 = 부품 결합 (21-2)
                        HolePassed?.Invoke(Passed);
                    }
                    else if (Time.time >= nextWrong)
                    {
                        nextWrong = Time.time + wrongCooldown;
                        Haptics.Play(needle.Hand, Haptics.Wrong);
                        Debug.Log($"[꿰매기] {itemId}: {i + 1}번 구멍은 순서가 아님 (다음은 {Passed + 1}번)");
                        RepairRecord.AddWrong(itemId, step);
                        GameEvents.RaiseWrong(itemId, step);
                    }
                    break;
                }
            }
            else
            {
                float pulled = EndDistance(holes[holes.Length - 1].position);
                if (pulled >= pullDistance)
                {
                    Completed = true;
                    Haptics.Play(needle.Hand, Haptics.RepairDone);
                    Debug.Log($"[꿰매기] {itemId}: 마지막 실을 {pulled * 100f:0}cm 당김 → 완료");
                    OnCompleted?.Invoke();
                }
            }
        }

        // 에디터 확인용
        public void DebugPassAll()
        {
            while (Passed < Required) { Passed++; HolePassed?.Invoke(Passed); }
            ShowBands(false);
            Completed = true;
            OnCompleted?.Invoke();
        }
    }
}
