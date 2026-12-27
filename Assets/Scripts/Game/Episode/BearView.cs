using UnityEngine;

namespace Dokkaebi
{
    // 곰 인형 상태 표현 (REP-06 연결부). 상태 이름은 MVP 정의서 6장.
    //  S0 시작 / S1 배 벌림(단추·쪽지 꺼냄) / S2 솜 채움 / S3 눈 채움 / S4 꿰맴 1~4 / S5 완성
    //  손상 A(2단계 억지): 배의 찢어진 곳이 더 벌어짐 / 손상 B(4단계 억지): 단추에 금
    //  손상 C(3단계 억지, 회색 박스 임시): 솜이 뭉쳐 눈 자리 표시가 틀어짐 (판정 위치는 그대로, Q-010)
    // 회색 박스에서는 오브젝트 켜고 끄기와 크기·색 변화로 보여 준다 (상태 표현 S0~S5·손상 A·B 구현은 4주차 REP-06, 강민우).
    // 신주연 모델(11/17): S0~S4는 수선 전 모델(SM_Bear_Torn), S5 완성에서 수선 후 모델(SM_Bear_Repaired)로 바꾼다.
    public class BearView : MonoBehaviour
    {
        public string itemId = "bear";

        [Header("배")]
        public GameObject tearSmall;
        public GameObject tearLarge;      // 손상 A
        public Transform bellyFill;       // 솜 채움 (납작 → 둥글게)
        public Vector3 fillFlatScale = new Vector3(0.12f, 0.12f, 0.015f);
        public Vector3 fillFullScale = new Vector3(0.13f, 0.13f, 0.07f);
        public Transform bellyPatch;      // 흔들 때 들썩이는 천 (Q-254 소리 없이도 보이는 단서)
        [Tooltip("솜을 다 채웠을 때 몸(bellyPatch)이 커지는 비율. 13장 3단계 '배가 둥글게 부풂'을 영상에서도 보이게 (교수님 피드백 3)")]
        public float stuffedGrow = 0.04f;
        [Tooltip("들썩일 때 커지는 비율. 회색 박스 배 천은 0.25, 모델 몸 전체를 들썩이면 작게")]
        public float pulseAmount = 0.25f;
        public GameObject[] threads;      // 실 4개
        public GameObject[] needleHoles;  // 바늘구멍 4개
        public GameObject seamClosed;     // 완성 봉합선

        [Header("모델 (신주연, 비우면 회색 박스)")]
        public GameObject modelBefore;    // 수선 전 (S0~S4)
        public GameObject modelAfter;     // 수선 후 (S5)

        [Header("눈")]
        public GameObject emptyEyeMark;
        public Transform eyeMarkRoot;     // 손상 C 때 틀어짐
        public GameObject buttonCrack;    // 손상 B

        [Header("힌트 1단계 움찔 (HNT-02, 11/25 변경)")]
        [Tooltip("움찔할 때 위로 튀는 속도 (m/s). 0.35면 약 6mm 뜬다")]
        public float twitchHop = 0.35f;
        [Tooltip("정답 쪽으로 기우는 회전 속도 (rad/s)")]
        public float twitchTilt = 1.2f;
        [Tooltip("두 번 움찔하는 사이 간격 (초)")]
        public float twitchGap = 0.35f;

        [Header("(사용 안 함) 이전 기울기 — 모델만 기울어 배·단추가 따로 놀아 11/25 움찔로 바꿈")]
        [Tooltip("정답 쪽으로 기우는 각도 (도)")]
        public float leanAngle = 7f;
        [Tooltip("기울었다 돌아오는 시간 (초). 두 번 반복")]
        public float leanTime = 0.45f;

        public string StateName { get; private set; } = "S0";

        [Header("손상 결과 크게 보이기 (12/2 실행 확인: 헤드셋·영상에서 거의 안 보임)")]
        [Tooltip("손상 C(3단계): 눈 자리 표시가 옮겨 가는 거리 (m, 물건 기준 x·y)")]
        public Vector2 eyeMarkShift = new Vector2(0.012f, -0.01f);
        [Tooltip("손상 C(3단계): 찢어진 틈 밖으로 삐져나온 솜 뭉치 크기 (m). 0이면 만들지 않는다")]
        public float cottonLumpSize = 0.022f;
        [Tooltip("손상 B(4단계): 금 굵기 배율")]
        public float crackWidthScale = 2.5f;

        [Header("바느질할수록 좁아지는 틈 (기획서 12/21 3.3, 교수님 피드백 12/15)")]
        [Tooltip("땀 수에 따라 틈이 닫히는 비율 (0 = 그대로, 1 = 맞닿음). 마지막 땀에서는 수선 후 모델로 바뀐다")]
        public float[] tearClose = { 0.4f, 0.75f, 1f };
        [Tooltip("한 땀에 천이 당겨지는 시간 (초)")]
        public float tearCloseTime = 0.45f;
        // 아래 자리와 크기는 SM_Bear_Torn에서 잰 값 (12/27, 곰 인형 기준점 기준 m)
        [Tooltip("틈 가운데")] public Vector3 tearCenter = new Vector3(0.005f, 0.0955f, 0.058f);
        [Tooltip("틈 폭의 절반 (이 안쪽은 끝까지 당겨진다)")] public float tearHalfWidth = 0.018f;
        [Tooltip("여기까지의 천이 함께 늘어난다")] public float tearReach = 0.034f;
        [Tooltip("틈 길이의 절반")] public float tearHalfLength = 0.034f;
        [Tooltip("다 닫혔을 때 솜이 배 안쪽으로 들어가는 깊이 (m). 닫힌 천 밖으로 솜이 나오지 않게")] public float cottonSink = 0.03f;
        [Tooltip("다 닫혔을 때 실이 천 위로 올라오는 높이 (m). 모인 천에 실이 묻히지 않게")] public float threadLift = 0.007f;

        GameObject cottonLump;
        bool crackEnlarged;
        float pulse;
        Vector3 patchBaseScale = Vector3.one;
        Vector3 patchOriginal;

        void Awake()
        {
            if (bellyPatch != null) { patchBaseScale = bellyPatch.localScale; patchOriginal = patchBaseScale; }
            SetStuffing(0f);
            SetThreads(0);
            if (tearLarge != null) tearLarge.SetActive(false);
            if (seamClosed != null) seamClosed.SetActive(false);
            if (buttonCrack != null) buttonCrack.SetActive(false);
            if (modelAfter != null) modelAfter.SetActive(false);
        }

        void OnEnable() { GameEvents.ForceDamaged += OnForceDamaged; }
        void OnDisable() { GameEvents.ForceDamaged -= OnForceDamaged; }

        void Update()
        {
            UpdateTear();
            if (bellyPatch == null || pulse <= 0f) return;
            pulse = Mathf.Max(0f, pulse - Time.deltaTime * 4f);
            bellyPatch.localScale = patchBaseScale * (1f + pulseAmount * Mathf.Sin(pulse * Mathf.PI));
        }

        public void PulseBelly() { pulse = 1f; }

        // HNT-02 힌트 1단계 (11/25 변경): 곰 인형 전체가 정답 쪽으로 두 번 움찔한다 (12장 '물건이 스스로 움찔하거나 기운다').
        //  - 이전에는 모델 몸통만 키우거나(PulseBelly) 모델만 기울여(Lean) 찢어진 배·단추 자리·실은 그대로 있어 부자연스러웠다 (11/25 실행 확인)
        //  - 바닥에 놓여 있으면 물리로 살짝 튀며 기운다 → 몸에 붙은 것이 모두 같이 움직인다
        //  - 손에 들고 있으면 물리가 손을 따라가므로 대신 그 손에 약한 진동 두 번 (Haptics.HintTwitch)
        // scale: 움찔 세기 배율 (12/2 힌트 2단계 자동 달그락은 약하게). 기본 1이면 예전과 같다
        public void HintTwitch(Vector3 worldTarget, float scale = 1f)
        {
            if (twitching != null) StopCoroutine(twitching);
            twitching = StartCoroutine(TwitchRoutine(worldTarget, scale));
        }

        Coroutine twitching;

        System.Collections.IEnumerator TwitchRoutine(Vector3 worldTarget, float scale)
        {
            var g = GetComponent<Grabbable>();
            for (int rep = 0; rep < 2; rep++)
            {
                var rb = g != null ? g.Body : null;
                if (g != null && g.IsHeld) Haptics.Play(g.Hand, Haptics.HintTwitch);
                else if (rb != null && !rb.isKinematic && (g == null || !g.Locked))
                {
                    Vector3 dir = Vector3.ProjectOnPlane(worldTarget - rb.worldCenterOfMass, Vector3.up);
                    rb.WakeUp();
                    rb.AddForce(Vector3.up * twitchHop * scale, ForceMode.VelocityChange);
                    if (dir.sqrMagnitude > 1e-6f) rb.AddTorque(Vector3.Cross(Vector3.up, dir.normalized) * twitchTilt * scale, ForceMode.VelocityChange);
                }
                else break; // 고정된 상태(잠김·키네마틱)면 움직이지 않는다. 대사·빛 점 힌트는 그대로 나온다
                yield return new WaitForSeconds(twitchGap);
            }
            twitching = null;
        }

        // HNT-02: 수선 전 모델이 정답 쪽(눈 자리·다음 바늘구멍)으로 살짝 두 번 기울었다 돌아온다 (12장 '움찔하거나 기운다').
        // 판정 자리(소켓·구멍)는 몸체에 붙어 있으므로 보이는 모델만 기울인다
        public void Lean(Vector3 worldTarget)
        {
            var m = modelBefore != null && modelBefore.activeInHierarchy ? modelBefore.transform : null;
            if (m == null) { PulseBelly(); return; }
            if (leaning != null) { StopCoroutine(leaning); m.localRotation = leanBase; }
            leaning = StartCoroutine(LeanRoutine(m, worldTarget));
        }

        Coroutine leaning;
        Quaternion leanBase;

        System.Collections.IEnumerator LeanRoutine(Transform m, Vector3 worldTarget)
        {
            leanBase = m.localRotation;
            Vector3 dir = Vector3.ProjectOnPlane(worldTarget - m.position, Vector3.up);
            if (dir.sqrMagnitude < 1e-6f) dir = m.forward;
            // 위쪽 축을 정답 방향으로 기울이는 회전 축 (월드 → 부모 기준)
            Vector3 axisWorld = Vector3.Cross(Vector3.up, dir.normalized);
            Vector3 axis = m.parent != null ? m.parent.InverseTransformDirection(axisWorld) : axisWorld;
            for (int rep = 0; rep < 2; rep++)
            {
                for (float t = 0f; t < leanTime; t += Time.deltaTime)
                {
                    float k = Mathf.Sin(t / leanTime * Mathf.PI);
                    m.localRotation = Quaternion.AngleAxis(leanAngle * k, axis) * leanBase;
                    yield return null;
                }
            }
            m.localRotation = leanBase;
            leaning = null;
        }

        public void SetStuffing(float t)
        {
            t = Mathf.Clamp01(t);
            if (bellyFill != null) bellyFill.localScale = Vector3.Lerp(fillFlatScale, fillFullScale, t);
            // 몸 전체가 솜만큼 조금 부푼다 (흔들 때 들썩임도 이 크기를 기준으로)
            if (bellyPatch != null && patchOriginal != Vector3.zero)
            {
                patchBaseScale = patchOriginal * (1f + stuffedGrow * t);
                if (pulse <= 0f) bellyPatch.localScale = patchBaseScale;
            }
        }

        public void SetThreads(int n)
        {
            if (threads == null) return;
            for (int i = 0; i < threads.Length; i++) if (threads[i] != null) threads[i].SetActive(i < n);
            if (n > 0 && tearClose != null && tearClose.Length > 0) tearTarget = tearClose[Mathf.Min(n, tearClose.Length) - 1];
            if (n > 0) SetState($"S4 (꿰맴 {n}/{threads.Length})");
        }

        // ---- 틈 좁히기: 수선 전 모델의 틈 둘레 천을 가운데로 모은다. 모델 파일은 바꾸지 않고 실행 중 복사본만 움직인다 ----
        float tearNow, tearTarget;
        Mesh tearMesh;
        Vector3[] tearRest, tearMoved; // 메시 기준 꼭짓점 (원래 / 옮긴)
        int[] tearIndex;               // 움직일 꼭짓점 번호
        Vector3[] tearShift;           // 완전히 닫혔을 때의 이동 (메시 기준)
        Vector3 fillRest;              // 솜·실의 원래 자리 (인형 기준, 앞 = +z)
        Vector3[] threadRest = new Vector3[0];
        bool tearTried;

        void UpdateTear()
        {
            if (Mathf.Approximately(tearNow, tearTarget)) return;
            tearNow = Mathf.MoveTowards(tearNow, tearTarget, Time.deltaTime * 0.4f / Mathf.Max(0.05f, tearCloseTime));
            if (!tearTried) PrepareTear();
            if (tearMesh == null) return;
            for (int i = 0; i < tearIndex.Length; i++) tearMoved[tearIndex[i]] = tearRest[tearIndex[i]] + tearShift[i] * tearNow;
            tearMesh.vertices = tearMoved;
            if (bellyFill != null) bellyFill.localPosition = fillRest + Vector3.back * cottonSink * tearNow;
            for (int i = 0; i < threadRest.Length; i++)
                if (threads[i] != null) threads[i].transform.localPosition = threadRest[i] + Vector3.forward * threadLift * tearNow;
        }

        void PrepareTear()
        {
            tearTried = true;
            var mf = bellyPatch != null ? bellyPatch.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null || modelBefore == null || !mf.transform.IsChildOf(modelBefore.transform)) return;
            if (!mf.sharedMesh.isReadable)
            {
                Debug.LogWarning($"[상태] {mf.sharedMesh.name}: Read/Write가 꺼져 있어 바느질할 때 틈이 좁아지지 않음 (모델 임포트 설정)");
                return;
            }
            tearRest = mf.sharedMesh.vertices;
            var toBear = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var toMesh = toBear.inverse;
            var index = new System.Collections.Generic.List<int>();
            var shift = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < tearRest.Length; i++)
            {
                Vector3 p = toBear.MultiplyPoint3x4(tearRest[i]);
                // 배 표면만: 등 쪽 천과 앞으로 나온 다리는 건드리지 않는다
                if (p.z < tearCenter.z - 0.038f || p.z > tearCenter.z + 0.017f) continue;
                float dx = p.x - tearCenter.x, dy = Mathf.Abs(p.y - tearCenter.y);
                float w = (1f - Smooth(tearHalfWidth, tearReach, Mathf.Abs(dx))) * (1f - Smooth(tearHalfLength, tearHalfLength + 0.012f, dy));
                if (w <= 0.001f) continue;
                index.Add(i);
                shift.Add(toMesh.MultiplyVector(new Vector3(-dx * w, 0f, 0f)));
            }
            if (index.Count == 0) { Debug.LogWarning("[상태] 틈 둘레 꼭짓점을 찾지 못함 (tearCenter 확인)"); return; }
            tearIndex = index.ToArray();
            tearShift = shift.ToArray();
            tearMoved = (Vector3[])tearRest.Clone();
            tearMesh = mf.mesh; // 이 인형만의 복사본
            tearMesh.MarkDynamic();
            if (bellyFill != null) fillRest = bellyFill.localPosition;
            if (threads != null)
            {
                threadRest = new Vector3[threads.Length];
                for (int i = 0; i < threads.Length; i++) if (threads[i] != null) threadRest[i] = threads[i].transform.localPosition;
            }
            Debug.Log($"[상태] 틈 좁히기 준비: 꼭짓점 {tearIndex.Length}개");
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        void OnDestroy() { if (tearMesh != null) Destroy(tearMesh); }

        public void OnStepCompleted(int step)
        {
            switch (step)
            {
                case 2: SetState("S1 배 벌림"); break;
                case 3: SetState("S2 솜 채움"); break;
                case 4:
                    if (emptyEyeMark != null) emptyEyeMark.SetActive(false);
                    SetState("S3 눈 채움");
                    break;
                case 5:
                    SetThreads(0);

                    // 수선 완료 후 바늘구멍 숨기기
                    if (needleHoles != null)
                    {
                        foreach (var hole in needleHoles)
                        {
                            if (hole != null)
                                hole.SetActive(false);
                        }
                    }

                    if (tearSmall != null) tearSmall.SetActive(false);
                    if (tearLarge != null && !RepairRecord.IsStepDamaged(itemId, 2)) tearLarge.SetActive(false);
                    if (seamClosed != null) seamClosed.SetActive(true);

                    if (modelAfter != null)
                    {
                        // 수선 후 모델은 배가 닫혀 있다.
                        // 배 속 솜은 감추고, 손상 A는 남긴다.
                        if (modelBefore != null) modelBefore.SetActive(false);
                        modelAfter.SetActive(true);
                        if (bellyFill != null) bellyFill.gameObject.SetActive(false);
                        if (cottonLump != null) cottonLump.SetActive(false); // 배가 닫힌 모델에서는 감춘다
                    }

                    SetState("S5 완성");
                    break;
            }
        }

        void OnForceDamaged(string item, int step, string reason) { if (item == itemId) ApplyDamage(step); }

        public void ApplyDamage(int step)
        {
            switch (step)
            {
                case 2:
                    if (tearSmall != null) tearSmall.SetActive(false);
                    if (tearLarge != null) tearLarge.SetActive(true);
                    break;
                case 3:
                    // 이전에는 둥근 표시를 축 방향으로 돌려(안 보임) 8mm만 옮겼다 → 더 옮기고, 틈 밖으로 솜 뭉치가 삐져나오게 한다
                    if (eyeMarkRoot != null) eyeMarkRoot.localPosition += new Vector3(eyeMarkShift.x, eyeMarkShift.y, 0f);
                    MakeCottonLump();
                    break;
                case 4:
                    if (buttonCrack != null) { buttonCrack.SetActive(true); EnlargeCrack(); }
                    break;
            }
            Debug.Log($"[상태] {itemId}: {StateName}, 손상 [{DamageLetters()}]");
        }

        // 손상 C: 찢어진 틈(솜 채움 자리) 바깥으로 뭉친 솜 세 덩이
        void MakeCottonLump()
        {
            if (cottonLump != null || cottonLumpSize <= 0f || bellyFill == null) return;
            var mr = bellyFill.GetComponent<Renderer>();
            cottonLump = new GameObject("손상 C - 뭉쳐 삐져나온 솜");
            cottonLump.transform.SetParent(bellyFill.parent, false);
            Vector3 outward = bellyFill.forward; // 솜 채움은 배 바깥(찢어진 면의 법선)을 앞으로 둔다
            Vector3 up = bellyFill.parent != null ? bellyFill.parent.up : Vector3.up;
            cottonLump.transform.position = bellyFill.position + outward * cottonLumpSize * 0.5f + up * cottonLumpSize * 0.6f;
            Vector3[] offs = { Vector3.zero, new Vector3(0.6f, -0.35f, 0.1f), new Vector3(-0.5f, -0.45f, 0.05f) };
            float[] sizes = { 1f, 0.7f, 0.6f };
            for (int i = 0; i < offs.Length; i++)
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(ball.GetComponent<Collider>());
                ball.name = $"솜 뭉치 {i + 1}";
                ball.transform.SetParent(cottonLump.transform, false);
                ball.transform.localPosition = offs[i] * cottonLumpSize;
                ball.transform.localScale = Vector3.one * cottonLumpSize * sizes[i];
                if (mr != null) ball.GetComponent<Renderer>().sharedMaterial = mr.sharedMaterial;
            }
        }

        // 손상 B: 금을 굵게 하고 엇갈린 금을 하나 더
        void EnlargeCrack()
        {
            if (crackEnlarged || buttonCrack == null) return;
            crackEnlarged = true;
            var t = buttonCrack.transform;
            var s = t.localScale;
            t.localScale = new Vector3(s.x, s.y * 2f, s.z * crackWidthScale);
            var second = Instantiate(buttonCrack, t.parent);
            second.name = buttonCrack.name + " 2";
            second.transform.localPosition = t.localPosition;
            second.transform.localRotation = Quaternion.Euler(0f, -70f, 0f) * t.localRotation;
            second.transform.localScale = new Vector3(s.x * 0.7f, s.y * 2f, s.z * crackWidthScale);
        }

        void SetState(string s)
        {
            StateName = s;
            Debug.Log($"[상태] {itemId}: {StateName}{(RepairRecord.IsDamaged(itemId) ? $", 손상 [{DamageLetters()}]" : "")}");
        }

        string DamageLetters()
        {
            var steps = RepairRecord.DamagedSteps(itemId);
            var parts = new System.Collections.Generic.List<string>();
            foreach (int s in steps) parts.Add(s == 2 ? "A(2단계)" : s == 4 ? "B(4단계)" : s == 3 ? "C(3단계)" : $"{s}단계");
            return string.Join(", ", parts);
        }
    }
}
