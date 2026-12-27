using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dokkaebi
{
    // 곰 인형 5단계 (EP1-01) + 단계 완료 판정 (REP-05). 기획서 13장, 11장 공통 규칙.
    //  1 살피기: 흔들기 2회
    //  2 꺼내기: 단추와 쪽지를 둘 다 배 밖으로 10cm
    //  3 넣기: 솜 3번
    //  4 맞추기: 단추를 눈 자리에 (1.5cm, 기울기 ±20°)
    //  5 바느질: 찢어진 곳 양옆 띠를 둘 다 지나기 = 1땀, 3땀 (7주차 P1, NeedleStitch.useBands. 이전: 바늘구멍 4개 순서 → 실 15cm 당기기)
    // 순서 해제 (12/9 교수님 피드백 '수리 순서를 강제하지 않도록'): 단계를 한 줄로 세우지 않고 '완료한 단계 + 선행 조건'으로 본다.
    //  선행 조건: 3 솜 ← 2 꺼내기 / 4 눈 ← 2 꺼내기 / 5 바느질 ← 3 솜. 1 살피기·2 꺼내기는 조건 없음.
    //  → 눈 맞추기(4)는 꺼낸 뒤 솜(3)·바느질(5)과 순서 없이 할 수 있다. 솜 없이 꿰맬 수 없고(5←3), 단추를 꺼내기 전에는 끼울 수 없다(4←2)는 물리적 제약만 남긴다.
    //  꺼내기(2)가 먼저 끝나면 살피기(1)도 함께 완료한다 (11장, 21-4, 결정 1 재검토 11/6).
    //  CurrentStep은 외부(힌트·흐름)용 '지금 가장 먼저 해야 할 단계': 손에 든 부품이 속한 단계가 있으면 그것, 없으면 가능한 단계 중 가장 앞
    //
    // 수선 부위 반응 (교수님 피드백 3, 11/24 '수선 행동과 결과의 연결'): 화면 글자 안내 없이(11장) 행동과 부위를 잇는다
    //  - 그 단계에 맞는 도구·부품을 쥐고 수선 부위에 가까이 가면 부위가 희미하게 빛난다 (3단계 솜 → 찢어진 배, 4단계 단추 → 빈 눈 자리)
    //    5단계는 NeedleStitch가 다음 바늘구멍을 이미 밝힌다
    //  - 단계가 끝나는 순간 고친 부위가 한 번 크게 빛나, 영상에서도 '어디가 끝났는지' 보이게 한다
    //  - 힌트 3단계 빛 점(작은 점, 정답 위치)과는 크기·조건으로 구분: 이 빛은 맞는 것을 쥐고 다가갈 때만 켜지는 반응이다
    public class BearRepair : MonoBehaviour
    {
        public string itemId = "bear";
        public Grabbable bear;
        public ShakeDetector shake;
        public PullOutJudge buttonPull;
        public PullOutJudge notePull;
        public InsertZone belly;
        public FitSocket eye;
        public NeedleStitch stitch;
        public BearView view;
        public int shakesRequired = 2;
        [Tooltip("자동 완료된 단계 사이의 간격 (기억 소리 1·2겹을 차례로 더함, Q-281)")]
        public float autoCompleteGap = 0.5f;

        [Header("수선 부위 반응 (교수님 피드백 3)")]
        [Tooltip("수선 부위에 겹쳐 보이는 반투명 구 (빌더가 만든다). 비우면 반응 없음")]
        public Renderer spotGlow;
        [Tooltip("맞는 도구·부품이 이 거리(m) 안에 오면 빛나기 시작")]
        public float spotRange = 0.15f;
        [Range(0f, 1f)] public float spotMaxAlpha = 0.35f;
        [Tooltip("단계 완료 때 고친 부위가 빛나는 시간 (초)")]
        public float doneFlashTime = 0.8f;
        public Color spotColor = new Color(1f, 0.9f, 0.6f, 1f);

        [Header("달그락 (12/2): 단추가 배 안에 있는 동안 흔들 때마다")]
        [Tooltip("달그락 소리 사이 최소 간격 (초)")]
        public float rattleMinInterval = 0.25f;
        [Tooltip("이 가속도(m/s²)에서 가장 크게. 시작은 흔들기 판정 임계값(ShakeDetector.threshold, 15m/s²)")]
        public float rattleAccelMax = 40f;
        [Tooltip("임계값일 때 / 가장 셀 때 음량 배율")]
        public Vector2 rattleVolume = new Vector2(0.6f, 1f);
        [Tooltip("임계값일 때 / 가장 셀 때 음높이 배율")]
        public Vector2 rattlePitch = new Vector2(0.95f, 1.1f);

        [Header("수선 부위 희미한 빛 (12/2 힌트 2단계: 달그락의 배 틈 빛, 그 밖의 단계는 그 단계 수선 부위)")]
        [Range(0f, 1f)] public float hintGlowAlpha = 0.25f;
        public float hintGlowTime = 1.2f;

        [Header("귀에 댄 횟수 (일지용, 기획서 12/21 3.4)")]
        [Tooltip("머리 가운데에서 귀까지 (m)")]
        public float earOffset = 0.08f;
        [Tooltip("쥔 인형의 가운데가 귀에서 이 거리(m) 안이면 1회. earLeave보다 멀어졌다가 다시 대면 1회 더 (Quest에서 조정)")]
        public float earNear = 0.2f;
        public float earLeave = 0.3f;
        bool atEar;

        float lastRattle = -999f, hintGlowUntil = -1f;
        Transform hintGlowAt;

        // 단추가 아직 배 안에 있는지 (달그락이 나는 동안)
        public bool ButtonInside => buttonPull != null && !buttonPull.Extracted;

        MaterialPropertyBlock spotBlock;
        Vector3 spotScale = Vector3.one;
        float flashUntil = -1f;
        Transform flashAt;
        static readonly int SpotColorId = Shader.PropertyToID("_BaseColor");

        // 선행 조건 (인덱스 = 단계). 0 = 조건 없음
        static readonly int[] Prereq = { 0, 0, 0, 2, 2, 3 };
        readonly HashSet<int> done = new HashSet<int>();
        bool started;

        public bool IsDone(int step) => done.Contains(step);
        public bool IsAvailable(int step) => started && step >= 1 && step <= 5 && !done.Contains(step) && (Prereq[step] == 0 || done.Contains(Prereq[step]));
        // 지금 할 수 있는 단계들 (비트 마스크 1<<단계). Grabbable 잡기 제한에 쓴다
        public int AvailableMask { get { int m = 0; for (int i = 1; i <= 5; i++) if (IsAvailable(i)) m |= 1 << i; return m; } }

        // 0 = 시작 전, 1~5 = 지금 가장 먼저 해야 할 단계, 6 = 수선 완료
        public int CurrentStep
        {
            get
            {
                if (!started) return 0;
                if (done.Count >= 5) return 6;
                int held = HeldStep();
                if (held > 0) return held;
                for (int i = 1; i <= 5; i++) if (IsAvailable(i)) return i;
                return 6;
            }
        }
        public bool IsRepaired => started && done.Count >= 5;

        // 힌트가 안내할 한 곳 (기획서 12/21 2.4.2): 정해진 순서에서 아직 끝내지 않은, 지금 할 수 있는 단계.
        //  순서는 기획서 예시를 따라 살피기 → 꺼내기 → 눈 단추 → 솜 → 바느질. 솜을 먼저 넣어도 눈을 달지 않았으면 눈 단추를 안내한다.
        //  CurrentStep과 달리 손에 든 부품으로 바뀌지 않는다 (물건을 집기만 해서 힌트 시간이 처음으로 돌아가지 않게)
        static readonly int[] GuideOrder = { 1, 2, 4, 3, 5 };
        public int GuideStep
        {
            get
            {
                if (!started) return 0;
                foreach (int s in GuideOrder) if (IsAvailable(s)) return s;
                return 6;
            }
        }

        // 손에 든 부품이 속한 가능한 단계 (솜 3, 꺼낸 단추 4, 바늘 5). 없으면 0
        int HeldStep()
        {
            for (int step = 3; step <= 5; step++)
            {
                if (!IsAvailable(step)) continue;
                string key = step == 3 && belly != null ? belly.acceptKey : step == 4 && eye != null ? eye.acceptKey : step == 5 && stitch != null && stitch.needle != null ? stitch.needle.key : null;
                if (key == null) continue;
                foreach (var g in Grabbable.All) if (g != null && g.IsHeld && g.key == key) return step;
            }
            return 0;
        }
        public event Action<int> StepCompleted;
        public event Action Repaired;

        void OnEnable()
        {
            if (shake != null) shake.Shaken += OnShaken;
            if (buttonPull != null) buttonPull.OnExtracted += OnExtracted;
            if (notePull != null) notePull.OnExtracted += OnExtracted;
            if (belly != null) belly.Inserted += OnInserted;
            if (eye != null) eye.Fitted += OnEyeFitted;
            if (stitch != null) { stitch.HolePassed += OnHolePassed; stitch.OnCompleted += OnStitchDone; }
        }

        void OnDisable()
        {
            if (shake != null) shake.Shaken -= OnShaken;
            if (buttonPull != null) buttonPull.OnExtracted -= OnExtracted;
            if (notePull != null) notePull.OnExtracted -= OnExtracted;
            if (belly != null) belly.Inserted -= OnInserted;
            if (eye != null) eye.Fitted -= OnEyeFitted;
            if (stitch != null) { stitch.HolePassed -= OnHolePassed; stitch.OnCompleted -= OnStitchDone; }
        }

        void Awake()
        {
            if (spotGlow != null)
            {
                spotBlock = new MaterialPropertyBlock();
                spotScale = spotGlow.transform.localScale;
                spotGlow.enabled = false;
            }
        }

        // 단계별 수선 부위: 1~3·5단계 찢어진 배, 4단계 빈 눈 자리
        Transform SpotFor(int step)
        {
            if (step == 4 && eye != null) return eye.transform;
            return belly != null ? belly.transform : (bear != null ? bear.transform : null);
        }

        // 그 단계에 맞는 도구·부품 (3단계 솜, 4단계 단추). 없으면 반응 없음
        string ToolKeyFor(int step)
        {
            if (step == 3 && belly != null) return belly.acceptKey;
            if (step == 4 && eye != null) return eye.acceptKey;
            return null;
        }

        // 인형을 귀에 대면 1회. 댄 채로 두면 한 번만 센다
        void WatchEar()
        {
            if (!started || bear == null || !bear.IsHeld) { atEar = false; return; }
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = bear.Body != null ? bear.Body.worldCenterOfMass : bear.transform.position;
            Vector3 side = cam.transform.right * earOffset;
            float d = Mathf.Min(Vector3.Distance(c, cam.transform.position + side), Vector3.Distance(c, cam.transform.position - side));
            if (!atEar && d <= earNear) { atEar = true; RepairRecord.AddEar(itemId); }
            else if (atEar && d > earLeave) atEar = false;
        }

        void Update()
        {
            WatchEar();
            if (spotGlow == null) return;
            Transform at = null;
            float alpha = 0f, grow = 1f;

            if (Time.time < flashUntil && flashAt != null)
            {
                // 단계 완료: 고친 부위가 한 번 크게 빛났다 사라진다
                float t = 1f - (flashUntil - Time.time) / doneFlashTime;
                at = flashAt;
                alpha = Mathf.Sin(t * Mathf.PI) * Mathf.Min(1f, spotMaxAlpha * 2.2f);
                grow = 1f + 0.8f * t;
            }
            else if (Time.time < hintGlowUntil && hintGlowAt != null)
            {
                // 힌트 2단계: 수선 부위(달그락이면 배 틈)가 희미하게 한 번 빛난다
                float t = 1f - (hintGlowUntil - Time.time) / hintGlowTime;
                at = hintGlowAt;
                alpha = Mathf.Sin(t * Mathf.PI) * hintGlowAlpha;
            }
            else if (started)
            {
                // 맞는 도구·부품을 쥐고 다가가면 그 부위가 희미하게 빛난다 (지금 할 수 있는 단계 모두, 12/9 순서 해제)
                float best = float.MaxValue;
                for (int step = 1; step <= 5; step++)
                {
                    if (!IsAvailable(step)) continue;
                    string key = ToolKeyFor(step);
                    var spot = SpotFor(step);
                    if (key == null || spot == null) continue;
                    float d = float.MaxValue;
                    foreach (var g in Grabbable.All)
                        if (g != null && g.IsHeld && g.key == key) d = Mathf.Min(d, Vector3.Distance(g.transform.position, spot.position));
                    if (d < spotRange && d < best)
                    {
                        best = d;
                        at = spot;
                        alpha = spotMaxAlpha * Mathf.InverseLerp(spotRange, spotRange * 0.25f, d);
                    }
                }
            }

            bool on = at != null && alpha > 0.01f;
            spotGlow.enabled = on;
            if (!on) return;
            spotGlow.transform.position = at.position;
            spotGlow.transform.localScale = spotScale * grow;
            var c = spotColor;
            c.a = alpha;
            spotBlock.SetColor(SpotColorId, c);
            spotGlow.SetPropertyBlock(spotBlock);
        }

        void FlashDone(int step)
        {
            flashAt = SpotFor(step);
            flashUntil = Time.time + doneFlashTime;
        }

        public void Begin()
        {
            done.Clear();
            started = true;
            Debug.Log($"[수선] {itemId}: 수선 시작 (1단계 살피기, 순서 해제: 선행 조건만 지킴)");
            ApplyStep();
        }

        void ApplyStep()
        {
            Grabbable.SetRepairMask(AvailableMask); // 솜(3단계)·바늘(5단계)은 그 단계를 할 수 있을 때만 잡힌다 (12/5, 12/9 순서 해제)
            if (shake != null) shake.active = started && done.Count < 5; // 흔들기 자체는 계속 가능 (Q-045, Q-179 '흔들기는 소리만')
            bool pulling = IsAvailable(1) || IsAvailable(2);
            if (buttonPull != null) buttonPull.active = pulling;
            if (notePull != null) notePull.active = pulling;
            if (belly != null) belly.active = IsAvailable(3);
            if (eye != null) eye.active = IsAvailable(4);
            if (stitch != null) stitch.active = IsAvailable(5);

            // 꺼내기 단계가 아닐 때는 배 안의 부품을 잡을 수 없다 (꺼낸 부품은 눈 맞추기 등에 쓰므로 계속 잡힌다)
            SetPartGrab(buttonPull, pulling || (buttonPull != null && buttonPull.Extracted));
            SetPartGrab(notePull, pulling || (notePull != null && notePull.Extracted));
        }

        void SetPartGrab(PullOutJudge p, bool allowed)
        {
            if (p == null) return;
            var g = p.GetComponent<Grabbable>();
            if (g != null) g.SetAllowed(allowed && !g.Locked);
        }

        // 상태 게이트(GameFlow)가 잡기를 다시 켰을 때 단계 조건을 다시 적용한다
        public void ReapplyGrabRules() { if (started) ApplyStep(); }

        void OnShaken(int count)
        {
            // 단추가 배 안에 있으면 달그락 (진동 + 배 천이 들썩임, Q-254)
            bool rattle = ButtonInside;
            if (rattle)
            {
                Haptics.Play(bear.Hand, Haptics.Rattle);
                if (view != null) view.PulseBelly();
                PlayRattle(shake != null ? shake.LastAcceleration : 0f); // 소리는 진동과 함께 (소리만으로 정보를 주지 않는다, 18장)
            }
            Debug.Log($"[살피기] {itemId}: 흔들기 {count}회{(rattle ? " (배 쪽에서 달그락)" : "")}");
            if (!IsDone(1) && count >= shakesRequired) Complete(1);
        }

        // 달그락 소리: 흔들림이 셀수록 크고 조금 높게. rattleMinInterval보다 촘촘하면 건너뛴다
        void PlayRattle(float accel)
        {
            if (Time.time - lastRattle < rattleMinInterval || bear == null) return;
            lastRattle = Time.time;
            float min = shake != null ? shake.threshold : 15f;
            float k = Mathf.InverseLerp(min, Mathf.Max(min + 0.01f, rattleAccelMax), accel);
            Sfx.Play(SfxKey.Rattle, bear.transform.position, Mathf.Lerp(rattleVolume.x, rattleVolume.y, k), Mathf.Lerp(rattlePitch.x, rattlePitch.y, k));
        }

        // 힌트 2단계 자동 달그락 (12/2): 인형이 약하게 흔들리며 달그락 + 배 틈 희미한 빛. 들고 있으면 진동.
        // 흔들기 판정(ShakeDetector)을 거치지 않으므로 1단계 완료 조건(흔들기 2회)에는 세지 않는다
        public void HintRattle(float shakeScale, float volume)
        {
            if (!ButtonInside || bear == null) return;
            if (view != null) view.HintTwitch(belly != null ? belly.transform.position : bear.transform.position, shakeScale);
            if (bear.IsHeld) Haptics.Play(bear.Hand, Haptics.Rattle);
            lastRattle = Time.time;
            Sfx.Play(SfxKey.Rattle, bear.transform.position, volume);
            hintGlowAt = belly != null ? belly.transform : bear.transform;
            hintGlowUntil = Time.time + hintGlowTime;
        }

        // 힌트 2단계 (12/2): 그 단계 수선 부위(1~3·5단계 찢어진 배, 4단계 빈 눈 자리)가 희미하게 한 번 빛난다.
        // 대사가 없는 단계나 단추를 꺼낸 뒤에도 2단계가 보이게 한다
        public void HintGlow(int step)
        {
            hintGlowAt = SpotFor(step);
            if (hintGlowAt != null) hintGlowUntil = Time.time + hintGlowTime;
        }

        void OnExtracted(PullOutJudge p)
        {
            bool both = buttonPull.Extracted && notePull.Extracted;
            if (!both) return;
            if (!IsDone(1)) StartCoroutine(CompleteOneAndTwo());
            else if (!IsDone(2)) Complete(2);
        }

        IEnumerator CompleteOneAndTwo()
        {
            Debug.Log($"[수선] {itemId}: 흔들기 전에 꺼내기를 마쳐 1·2단계를 함께 완료");
            Complete(1);
            yield return new WaitForSeconds(autoCompleteGap);
            Complete(2);
        }

        void OnInserted(int count)
        {
            if (view != null) view.SetStuffing(count / (float)belly.required);
            if (IsAvailable(3) && count >= belly.required) Complete(3);
        }

        void OnEyeFitted(FitSocket s, Grabbable g)
        {
            if (IsAvailable(4)) Complete(4);
        }

        void OnHolePassed(int n) { if (view != null) view.SetThreads(n); }

        void OnStitchDone() { if (IsAvailable(5)) Complete(5); }

        public void Complete(int step)
        {
            if (!IsAvailable(step)) return;
            // 솜 채움 완료 후 쪽지 숨기기: 배 속(솜 넣는 자리)에 남아 있을 때만 솜에 덮인 것으로 보고 숨긴다.
            // 12/2 실행 확인: 꺼내서 작업대에 둔 쪽지(편지)까지 솜과 함께 사라짐 → 배 밖에 있으면 그대로 둔다
            if (step == 3 && notePull != null && notePull.gameObject.activeSelf && belly != null && belly.Contains(notePull.transform.position))
            {
                notePull.gameObject.SetActive(false);
                Debug.Log("[쪽지] 배 속에 남아 있어 솜 채움과 함께 숨김");
            }
            Debug.Log($"[단계 완료] {itemId}: {step}단계{(RepairRecord.IsStepDamaged(itemId, step) ? " (손상된 단계 → 기억 소리는 갈라진 소리로)" : "")}");
            if (view != null) view.OnStepCompleted(step);
            FlashDone(step);
            GameEvents.RaiseStepCompleted(itemId, step);
            StepCompleted?.Invoke(step);
            done.Add(step);
            ApplyStep();
            if (done.Count >= 5)
            {
                Debug.Log($"[수선] {itemId}: 수선 완료 → {RepairRecord.Summary(itemId)}");
                if (!restoring) Repaired?.Invoke();
            }
        }

        // ---- 저장 불러오기 (SAV-03) ----
        //  마친 단계를 마친 순서대로 다시 완료해 모습·부품·기억 소리를 다시 세운다. 하던 단계는 처음부터 한다.
        //  GameFlow가 검은 화면에서, 효과음과 저장을 끈 채 부른다. 다섯 단계를 다 마쳤어도 Repaired는 보내지 않는다 (GameFlow가 기억 장면으로 이어 간다)
        bool restoring;

        public IEnumerator Restore(System.Collections.Generic.IReadOnlyList<int> order, System.Collections.Generic.IReadOnlyList<int> damagedSteps)
        {
            restoring = true;
            yield return null; // 막 켜진 부품들의 Start가 끝나기를 기다린다
            foreach (int step in damagedSteps) GameEvents.RaiseForceDamaged(itemId, step, "불러오기"); // 손상 모양만 되살린다 (기록은 RepairRecord가 이미 가지고 있다)
            foreach (int step in order)
            {
                if (!IsAvailable(step)) continue;
                switch (step)
                {
                    case 1: Complete(1); break;
                    case 2:
                        buttonPull.Extract();
                        notePull.Extract();
                        PutBeside(buttonPull, 0.18f, Quaternion.identity);
                        PutBeside(notePull, -0.18f, Quaternion.Euler(90f, 0f, 0f)); // 접힌 면이 위로 오게 눕힌다
                        break;
                    case 3: StartCoroutine(DebugInsertAll()); break;
                    case 4: eye.Fit(buttonPull.GetComponent<Grabbable>()); break;
                    case 5: stitch.DebugPassAll(); break;
                }
                for (float t = 0f; t < 3f && !IsDone(step); t += Time.deltaTime) yield return null;
                if (!IsDone(step)) { Debug.LogWarning($"[불러오기] {itemId}: {step}단계를 되살리지 못함 → 이 단계부터 다시"); break; }
            }
            restoring = false;
            Debug.Log($"[불러오기] {itemId}: 마친 단계 [{string.Join("→", order)}], 손상 [{string.Join(", ", damagedSteps)}]");
        }

        // 꺼낸 단추·쪽지를 인형 옆 매트 위에 둔다
        void PutBeside(PullOutJudge p, float side, Quaternion rot)
        {
            var g = p.GetComponent<Grabbable>();
            if (g == null || g.Locked) return;
            g.StopMotion();
            g.transform.SetPositionAndRotation(bear.transform.position + new Vector3(side, -0.05f, 0.1f), rot);
            Physics.SyncTransforms();
            g.SetHome();
        }

        // ---- 에디터 확인용 (헤드셋 없이 흐름 확인) ----
        public void DebugCompleteCurrent()
        {
            switch (CurrentStep)
            {
                case 1: Complete(1); break;
                case 2: buttonPull.Extract(); notePull.Extract(); break;
                case 3: StartCoroutine(DebugInsertAll()); break;
                case 4:
                    var g = buttonPull.GetComponent<Grabbable>();
                    eye.Fit(g);
                    break;
                case 5: stitch.DebugPassAll(); break;
            }
        }

        // 솜 상자는 한 번에 한 덩어리만 내놓으므로, 새 덩어리가 생기기를 기다리며 채운다
        IEnumerator DebugInsertAll()
        {
            for (int guard = 0; guard < 120 && IsAvailable(3) && belly.Count < belly.required; guard++)
            {
                DebugInsertCotton();
                yield return null;
            }
        }

        void DebugInsertCotton()
        {
            foreach (var g in Grabbable.All)
            {
                if (g.key != belly.acceptKey || !g.gameObject.activeInHierarchy) continue;
                g.transform.position = belly.transform.position;
                belly.TryReceive(g);
                return;
            }
        }

        public void DebugDamageCurrent()
        {
            int step = CurrentStep;
            if (step < 2 || step > 4) { Debug.Log("[확인용] 억지 지점은 2·3·4단계"); return; }
            string reason = "확인용 억지";
            RepairRecord.MarkDamage(itemId, step, reason);
            GameEvents.RaiseForceDamaged(itemId, step, reason);
        }
    }
}
