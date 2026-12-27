using System;
using System.Collections;
using UnityEngine;

namespace Dokkaebi
{
    // 도입부 (기획서 10장, 도입부 연출 정의서 v0.1 → 7주차 P0 대폭 수정, 12/5 작업 지침)
    //  7주차 흐름: 상자 열기 → 메모 읽기 → 도구 정리 → 문소리(띵동) → 문 열림 → 첫째 밤 시작
    //   ① 상자 열기: 트레이·도구함 두 개를 도구 상자 하나로 합쳤다. 상자는 조금 열린 채 시작하고, 뚜껑을 잡고 위로 올리면 열린다 (LidHinge)
    //      이 단계부터 힌트 시스템(HintDirector)을 그대로 적용한다: 단계 1 = 상자 열기, 2 = 도구 정리, 3 = 문 보기
    //   ② 메모 읽기: 판정·시스템 없음. 뚜껑 안쪽에 할머니 메모가 붙어 있기만 하다 (이전 EP0-03 '시선 2초 → 종소리'와 10초 메모 빛 삭제)
    //   ③ 도구 정리 (EP0-02): 물건을 상자 안 같은 모양 홈에 넣는다. 순서 자유(Q-169), 틀린 홈은 튕김(Q-170), 맞으면 고정(Q-171)
    //      12/9 저녁 (교수님 피드백 3번): 물건 = 솜 상자·바늘꽂이(바늘 꽂힌 채)·오래된 필름. 이전 도구 4개(핀셋·드라이버·돋보기·가위)는 뺐다.
    //      솜은 상자 안 솜 상자에서 꺼내고, 바늘은 상자 안 바늘꽂이에서 뽑는다 (CottonBox·Grabbable.stuckInHolder)
    //      판정 허용 범위는 FitSocket 값으로 완화했다 (위치 2→4cm, 각도 20→40°, 빌더 ToolSlot* 상수)
    //   ④ 도구를 다 넣으면 띵동(출입문 종) → 문을 보면 문이 열리고 도깨비가 나온다. 문 보기는 카메라 정면 레이가 문에 닿는 즉시 (GazeTarget useRay, dwell 0)
    //      띵동 소리: 12/9 상점 문 종(CC0 wyzowl/sfx-kit props-shop-bell)으로 교체. 파일 자리는 그대로 Audio/Placeholder/SFX_DoorBell.wav (Docs/사운드_출처.md).
    //      신주연 효과음 폴더에 Audio/SFX/SFX_Door_Bell/shopdoorbell.WAV·「문 종소리.WAV」가 있으나 '띵동'인지 확인 전이라 연결하지 않았다
    //  EP0-01 스탠드 점등(0~5초)은 GameFlow.Boot에서 한 뒤 Begin을 부른다. 도깨비 등장은 OnFinished를 받은 GameFlow가 한다
    //  홈·도구 빛 (11/25): 아직 빈 홈에 홈 모양 빛, 아직 넣지 않은 도구는 숨 쉬듯 빛. 도구를 들면 그 도구 빛은 꺼지고 맞는 홈 빛이 가까울수록 진해진다.
    //    7주차부터 이 빛은 자체 타이머(10초)가 아니라 HintDirector 2단계 신호(HintCue)로 켜진다 (힌트 시스템 하나로 통일)
    //  틀린 홈 (12/9 저녁 플레이테스트): 실패 소리 대신, 튕겨 나온 도구와 그 도구의 맞는 홈이 같은 빛으로 몇 번 반짝인다 (flashTime).
    //    실패 소리('툭')는 넣었을 때 소리로 옮겼다 (FeedbackAudio, SfxKey.ToolPlace)
    public class IntroController : MonoBehaviour
    {
        public enum Stage { None, Lid, Tidy, Door, Opening, Done }

        [Header("① 상자 열기")]
        [Tooltip("도구 상자 뚜껑 경첩 (뚜껑 안쪽에 메모가 붙어 있다)")]
        public LidHinge lid;
        [Tooltip("뚜껑 앞 가장자리 손잡이 (힌트 3단계 빛 점 자리)")]
        public Transform lidHandle;

        [Header("③ 도구 정리")]
        public FitSocket[] toolSlots;
        [Tooltip("toolSlots와 같은 순서. 홈 모양의 반투명 판")]
        public Renderer[] slotGlows = new Renderer[0];
        [Tooltip("toolSlots와 같은 순서. 각 도구를 감싸는 반투명 상자 (도구의 자식)")]
        public Renderer[] toolGlows = new Renderer[0];
        [Tooltip("도구 빛이 숨 쉬듯 밝아졌다 어두워지는 주기 (초)")]
        public float toolGlowPeriod = 1.6f;
        [Range(0f, 1f)] public float glowFarAlpha = 0.18f;
        [Range(0f, 1f)] public float glowNearAlpha = 0.6f;
        [Tooltip("맞는 도구가 이 거리(m)보다 멀면 가장 희미하게, nearDistance 안이면 가장 진하게")]
        public float glowFarDistance = 0.5f;
        public float glowNearDistance = 0.1f;
        [Tooltip("틀린 홈에 넣어 튕겼을 때 맞는 홈과 그 도구가 반짝이는 시간 (초)")]
        public float flashTime = 2f;
        [Tooltip("반짝임 한 번의 주기 (초)")]
        public float flashPeriod = 0.5f;
        [Range(0f, 1f)] public float flashAlpha = 0.8f;

        [Header("④ 문소리 → 문 열림")]
        [Tooltip("출입문 종 (띵동 소리 위치)")]
        public Transform doorBell;
        [Tooltip("문 보기 판정 (GazeTarget, useRay·dwell 0). 문 경첩에 붙이고 문짝 충돌체를 맞힌다")]
        public GazeTarget doorLook;
        [Tooltip("문 경첩 (돌아가는 부분)")]
        public Transform doorHinge;
        [Tooltip("닫힌 문 경첩의 로컬 회전")]
        public Vector3 doorClosedEuler = Vector3.zero;
        [Tooltip("열린 문 경첩의 로컬 회전. 음수 Y = 바깥(벽 너머)으로 열림")]
        public Vector3 doorOpenEuler = new Vector3(0f, -75f, 0f);
        public float doorOpenTime = 1.2f;
        [Tooltip("띵동 뒤 문 보기 판정을 켜기까지 (초). 띵동 전에 이미 문을 보고 있었다면 소리를 들은 뒤 열리게")]
        public float lookDelayAfterBell = 0.4f;
        [Tooltip("마지막 도구를 끼운 뒤 띵동까지 (초). 끼움 소리와 같은 프레임에 겹치던 것 (12/9 소리 기록 25.11초)")]
        public float bellDelayAfterLastTool = 0.8f;
        [Tooltip("문 손잡이 (힌트 3단계 빛 점 자리)")]
        public Transform doorHandle;

        [Header("힌트 부위 (HintDirector 1단계 스포트라이트)")]
        [Tooltip("도구 상자 가운데 (상자 열기·도구 정리 단계에서 비춘다)")]
        public Transform toolboxCenter;
        public float toolboxRadius = 0.2f;
        public float doorRadius = 0.5f;
        [Tooltip("힌트 2단계: 상자 열기 단계에서 뚜껑이 들썩이는 각도 (도)")]
        public float lidWiggleAngle = 6f;

        public Stage Current { get; private set; }
        public bool Finished { get; private set; }
        public event Action OnFinished;

        // HintDirector가 읽는 '막힘 단계' (0 = 힌트 없음)
        public int HintStep => Current == Stage.Lid ? 1 : Current == Stage.Tidy ? 2 : Current == Stage.Door ? 3 : 0;
        public static readonly string[] HintStepNames = { "상자 열기", "도구 정리", "문 보기" };

        int placed;
        bool glowHint;
        bool[] flashing = new bool[0];
        Coroutine[] flashRoutines = new Coroutine[0];
        MaterialPropertyBlock block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            block = new MaterialPropertyBlock();
            SetGlows(false);
        }

        void OnEnable()
        {
            if (toolSlots != null) foreach (var s in toolSlots) if (s != null) { s.Fitted += OnToolFitted; s.Rejected += OnToolRejected; }
            if (lid != null) lid.OnOpened += OnLidOpened;
            if (doorLook != null) doorLook.OnConfirmed += OnDoorLooked;
        }

        void OnDisable()
        {
            if (toolSlots != null) foreach (var s in toolSlots) if (s != null) { s.Fitted -= OnToolFitted; s.Rejected -= OnToolRejected; }
            if (lid != null) lid.OnOpened -= OnLidOpened;
            if (doorLook != null) doorLook.OnConfirmed -= OnDoorLooked;
        }

        public void Begin()
        {
            placed = 0;
            Finished = false;
            glowHint = false;
            SetGlows(false);
            if (toolSlots != null) foreach (var s in toolSlots) if (s != null) s.active = false;
            if (doorLook != null) { doorLook.active = false; doorLook.useRay = true; doorLook.dwell = 0f; }
            CloseDoor();
            Current = Stage.Lid;
            if (lid != null) { lid.ResetLid(); lid.allowGrab = true; }
            else { Debug.LogWarning("[도입부] 도구 상자 뚜껑(LidHinge)이 없어 상자 열기를 건너뜀"); StartTidy(); return; }
            Debug.Log("[도입부] 시작: ① 조금 열린 도구 상자의 뚜껑을 들어 올린다");
        }

        // ---- ① 상자 열기 → ② 메모(판정 없음) → ③ 도구 정리 ----

        void OnLidOpened(LidHinge h)
        {
            if (Current != Stage.Lid) return;
            Debug.Log("[도입부] 상자 열림 → ② 뚜껑 안쪽 메모(판정 없음) · ③ 도구 정리 시작");
            StartTidy();
        }

        void StartTidy()
        {
            Current = Stage.Tidy;
            glowHint = false;
            SetGlows(false);
            if (toolSlots != null) foreach (var s in toolSlots) if (s != null) s.active = true;
        }

        // ---- 틀린 홈 → 맞는 홈과 그 도구가 반짝임 (12/9 저녁) ----
        void OnToolRejected(FitSocket slot, Grabbable tool)
        {
            if (Current != Stage.Tidy || tool == null || toolSlots == null) return;
            int i = System.Array.FindIndex(toolSlots, s => s != null && s.acceptKey == tool.key);
            if (i < 0) return;
            EnsureFlashArrays();
            if (flashRoutines[i] != null) StopCoroutine(flashRoutines[i]);
            flashRoutines[i] = StartCoroutine(FlashPair(i));
            Debug.Log($"[도입부] {tool.name}: {slot.name}에서 튕김 → 맞는 홈({toolSlots[i].name})과 도구가 반짝임");
        }

        void EnsureFlashArrays()
        {
            int n = toolSlots != null ? toolSlots.Length : 0;
            if (flashing.Length != n) { flashing = new bool[n]; flashRoutines = new Coroutine[n]; }
        }

        Renderer GlowAt(Renderer[] arr, int i) => arr != null && i < arr.Length ? arr[i] : null;

        IEnumerator FlashPair(int i)
        {
            flashing[i] = true;
            var rs = new[] { GlowAt(slotGlows, i), GlowAt(toolGlows, i) };
            for (float t = 0f; t < flashTime; t += Time.deltaTime)
            {
                if (toolSlots[i] == null || toolSlots[i].IsFilled) break;
                float k = 0.5f + 0.5f * Mathf.Cos(t / Mathf.Max(0.05f, flashPeriod) * Mathf.PI * 2f); // 켜진 채 시작
                foreach (var r in rs)
                {
                    if (r == null) continue;
                    if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
                    var col = r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId) ? r.sharedMaterial.GetColor(BaseColorId) : Color.white;
                    col.a = Mathf.Lerp(0.05f, flashAlpha, k);
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, col);
                    r.SetPropertyBlock(block);
                }
                yield return null;
            }
            flashing[i] = false;
            flashRoutines[i] = null;
            if (!glowHint) foreach (var r in rs) if (r != null) r.gameObject.SetActive(false); // 힌트 빛이 켜져 있으면 Update가 이어받는다
        }

        void OnToolFitted(FitSocket slot, Grabbable tool)
        {
            if (Current != Stage.Tidy) return;
            placed++;
            Debug.Log($"[도입부] 도구 정리 {placed}/{toolSlots.Length}");
            // 진행했으니 켜진 빛은 끈다 (힌트 타이머는 HintDirector가 부품 결합 이벤트로 처음부터 센다)
            glowHint = false;
            SetGlows(false);
            if (placed >= toolSlots.Length) StartCoroutine(BellThenDoor());
        }

        // ---- ④ 띵동 → 문 보기 → 문 열림 ----

        IEnumerator BellThenDoor()
        {
            Current = Stage.Door;
            yield return new WaitForSeconds(bellDelayAfterLastTool);
            RingBell();
            Debug.Log($"[도입부] 도구 정리 끝 → {bellDelayAfterLastTool}초 뒤 띵동. 문을 보면 열린다");
            yield return new WaitForSeconds(lookDelayAfterBell);
            if (doorLook != null) doorLook.Activate();
            else { Debug.LogWarning("[도입부] 문 보기 판정(GazeTarget)이 없어 바로 문을 연다"); OnDoorLooked(); }
        }

        void RingBell()
        {
            Sfx.Play(SfxKey.DoorBell, doorBell != null ? doorBell.position : transform.position + Vector3.forward);
        }

        void OnDoorLooked()
        {
            if (Current != Stage.Door) return;
            Current = Stage.Opening;
            Debug.Log("[도입부] 문을 봄 → 문 열림");
            StartCoroutine(OpenDoorThenFinish());
        }

        IEnumerator OpenDoorThenFinish()
        {
            if (doorHinge != null)
            {
                Quaternion from = doorHinge.localRotation;
                Quaternion to = Quaternion.Euler(doorOpenEuler);
                for (float t = 0f; t < doorOpenTime; t += Time.deltaTime)
                {
                    doorHinge.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / doorOpenTime));
                    yield return null;
                }
                doorHinge.localRotation = to;
            }
            Current = Stage.Done;
            Finished = true;
            Debug.Log("[도입부] 끝 → 첫째 밤 (도깨비 등장)");
            OnFinished?.Invoke();
        }

        // 저장을 불러올 때 (SAV-03): 도입부를 이미 마친 모습으로. 뚜껑은 열리고 물품 3개는 제 홈에 들어가 있다
        public void RestoreFinished(bool doorOpen)
        {
            Current = Stage.Done;
            Finished = true;
            glowHint = false;
            SetGlows(false);
            if (doorLook != null) doorLook.active = false;
            if (lid != null) { lid.ResetLid(); lid.ForceOpen(); }
            if (toolSlots != null)
                foreach (var s in toolSlots)
                {
                    if (s == null) continue;
                    s.active = false;
                    if (s.IsFilled) continue;
                    foreach (var g in Grabbable.All)
                        if (g.key == s.acceptKey && !g.Locked) { s.Fit(g); break; }
                }
            if (doorHinge != null) doorHinge.localRotation = Quaternion.Euler(doorOpen ? doorOpenEuler : doorClosedEuler);
        }

        // 밤 전환 암전 때 GameFlow가 부른다 (다음 밤 손님을 위해 문을 닫아 둔다)
        public void CloseDoor()
        {
            if (doorHinge != null) doorHinge.localRotation = Quaternion.Euler(doorClosedEuler);
        }

        // ---- 힌트 연결 (HintDirector가 부른다) ----

        // 1단계 스포트라이트로 비출 부위
        public bool HintRegion(int step, out Vector3 center, out float radius)
        {
            center = Vector3.zero;
            radius = toolboxRadius;
            if (step == 1 || step == 2)
            {
                var c = toolboxCenter != null ? toolboxCenter : lid != null ? lid.transform : null;
                if (c == null) return false;
                center = c.position;
                return true;
            }
            if (step == 3 && doorHinge != null)
            {
                radius = doorRadius;
                var col = doorHinge.GetComponentInChildren<Collider>();
                center = col != null ? col.bounds.center : doorHinge.position;
                return true;
            }
            return false;
        }

        // 3단계 빛 점 자리: 뚜껑 손잡이 / 아직 빈 홈 하나 / 문 손잡이
        public Transform HintTarget(int step)
        {
            if (step == 1) return lidHandle != null ? lidHandle : lid != null ? lid.transform : null;
            if (step == 2 && toolSlots != null)
            {
                foreach (var s in toolSlots) if (s != null && !s.IsFilled) return s.transform;
                return null;
            }
            if (step == 3) return doorHandle != null ? doorHandle : doorHinge;
            return null;
        }

        // 2단계 신호 (도입부에는 힌트 대사가 없다): 뚜껑이 들썩 / 홈·도구 빛 / 띵동 다시
        public void HintCue(int step)
        {
            switch (step)
            {
                case 1: if (lid != null) lid.Wiggle(lidWiggleAngle); break;
                case 2: glowHint = true; break;
                case 3: RingBell(); break;
            }
        }

        public void ClearHintCue()
        {
            glowHint = false;
            SetGlows(false);
        }

        // ---- 홈·도구 빛 (11/25, 7주차부터 힌트 2단계에서 켜짐) ----

        void Update()
        {
            if (Current != Stage.Tidy || !glowHint) return;
            // 아직 넣지 않은 도구: 들고 있지 않을 때만 숨 쉬듯 빛난다
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, toolGlowPeriod));
            for (int i = 0; toolGlows != null && i < toolGlows.Length && i < toolSlots.Length; i++)
            {
                var r = toolGlows[i];
                var s = toolSlots[i];
                if (r == null || s == null) continue;
                if (i < flashing.Length && flashing[i]) continue; // 틀린 홈 반짝임 중
                var tool = r.GetComponentInParent<Grabbable>();
                bool on = !s.IsFilled && (tool == null || !tool.IsHeld);
                if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
                if (!on) continue;
                var col = r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId) ? r.sharedMaterial.GetColor(BaseColorId) : Color.white;
                col.a = Mathf.Lerp(glowFarAlpha, glowNearAlpha, breathe * 0.6f);
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, col);
                r.SetPropertyBlock(block);
            }

            for (int i = 0; slotGlows != null && i < slotGlows.Length && i < toolSlots.Length; i++)
            {
                var r = slotGlows[i];
                var s = toolSlots[i];
                if (r == null || s == null) continue;
                if (i < flashing.Length && flashing[i]) continue; // 틀린 홈 반짝임 중
                bool on = !s.IsFilled;
                if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
                if (!on) continue;
                // 맞는 도구를 들고 가까이 올수록 진하게 (UI-05와 같은 방식)
                float d = float.MaxValue;
                foreach (var g in Grabbable.All)
                    if (g.key == s.acceptKey && g.IsHeld) d = Mathf.Min(d, Vector3.Distance(g.transform.position, s.transform.position));
                float k = d == float.MaxValue ? 0f : Mathf.InverseLerp(glowFarDistance, glowNearDistance, d);
                var baseCol = r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId) ? r.sharedMaterial.GetColor(BaseColorId) : Color.white;
                baseCol.a = Mathf.Lerp(glowFarAlpha, glowNearAlpha, k);
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, baseCol);
                r.SetPropertyBlock(block);
            }
        }

        void SetGlows(bool on)
        {
            if (slotGlows != null) foreach (var r in slotGlows) if (r != null) r.gameObject.SetActive(on);
            if (toolGlows != null) foreach (var r in toolGlows) if (r != null) r.gameObject.SetActive(on);
        }

        // ---- 에디터 확인용 (N 키: 상자 열기 → 도구 정리 → 문 보기 순서로 한 단계씩) ----
        public void DebugAdvance()
        {
            switch (Current)
            {
                case Stage.Lid:
                    if (lid != null) lid.ForceOpen();
                    break;
                case Stage.Tidy:
                    foreach (var s in toolSlots)
                    {
                        if (s == null || s.IsFilled) continue;
                        foreach (var g in Grabbable.All)
                            if (g.key == s.acceptKey && !g.Locked) { s.Fit(g); break; }
                    }
                    break;
                case Stage.Door:
                    if (doorLook != null && doorLook.active) doorLook.ForceConfirm();
                    break;
                default:
                    Debug.Log($"[확인용] 도입부 {Current}: 기다리면 다음으로 넘어감");
                    break;
            }
        }
    }
}
