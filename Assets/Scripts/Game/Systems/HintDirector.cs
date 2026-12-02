using System.Collections;
using UnityEngine;

namespace Dokkaebi
{
    // 힌트 (HNT-01 힌트 타이머, HNT-02 1단계 움직임, HNT-03 2단계 간접 대사, HNT-04 3단계 빛 점). 기획서 12장, 21-2, 21-4, 21-5.
    //  - 타이머는 S2 수선에서만 흐르고, 기억 장면(S3)부터 멈춘다 (21-5)
    //  - 물건 상태가 바뀔 때(부품 결합·단계 완료)만 처음부터 센다. 만지기만 하거나 틀린 조작·억지 경고가 나도 계속 흐른다 (12장·21-4)
    //  - 반복 실패 횟수에 따른 별도 힌트는 없다 (12장)
    //  - 시작값: 일반 단계 10·20·30초, 발견 단계(곰 1·2단계) 20·30·40초 (기능명세서 HNT-01)
    //  - 1단계: 물건이 살펴볼 쪽으로 움찔한다. 곰 1~3단계는 배 쪽 움찔, 4·5단계는 눈 자리·다음 바늘구멍 쪽으로 기움 (12장 표)
    //  - 2단계: 그 단계 데이터의 힌트 대사(H01 등)를 물건 옆에. 대사가 없는 단계는 건너뛴다.
    //    단계가 바뀌면 대기열에 남은 이전 단계 힌트 대사는 지운다. 연출 대사가 먼저 나온다(대기열 순서) (21-4)
    //  - 3단계: 정답 위치에 작은 빛 점이 깜박인다. 처리 자리 빛 윤곽(물건 모양)과는 모양으로 구분 (12장)
    //  - 반복 (11/25 실행 확인 '한 번만 나와서 계속 만지작거려도 모름'): 도달한 힌트는 물건 상태가 바뀔 때까지 되풀이한다.
    //    1단계는 level1Repeat초마다, 힌트 대사는 lineRepeat초마다(다른 대사가 떠 있으면 미룸). 빛 점은 켜진 채로 계속 깜박인다
    //  - 단계 진행 규칙 (12/2 점검): 단계·타이머는 ① 부품 결합(PartFitted) ② 단계 완료(StepCompleted) ③ 수선 단계 번호가 바뀔 때만 처음부터.
    //    잡기·틀린 조작(TouchCue)은 지금 단계 힌트를 다시 보여 주기만 하고 Level·Elapsed를 건드리지 않는다.
    //    잡고 있는 동안에도 타이머는 흐른다. 기억 연출(MemoryTriggered)부터는 멈춘다.
    //    반복 연출은 단계 상승(Update의 while) 뒤에 실행되고 Elapsed를 바꾸지 않으므로 다음 단계 진행을 막지 않는다
    //  - 만질 때 다시 보여 주기 (11/25): 이미 나온 힌트가 있으면 곰 인형을 잡거나 틀린 조작을 할 때 그 힌트를 한 번 더 (touchCooldown초 간격).
    //    힌트 단계를 앞당기지는 않는다 (12장 '반복 실패 횟수에 따른 별도 힌트는 없다', 만지기로 타이머가 리셋되지도 않는다)
    //  - 1단계 스탠드 조명 (12/2, 곰 인형): 인형 전체 움찔 대신 작업대 스탠드 갓이 lampTurnTime초에 걸쳐 막힘 지점 쪽으로 돌고,
    //    Spot Light(poolLight)로 그 자리에 부드러운 빛 웅덩이를 만든다. 주변을 어둡게 하지 않는다.
    //    (12/2 2차) 씬에 이름에 '힌트'가 든 Spot Light가 없으면 스탠드 빛(LightingDirector.lamp) 자리에 실행 때 하나 만든다.
    //    한 번의 1단계 = 조준하며 poolFadeIn초에 걸쳐 켜짐 → poolHold초 유지 → poolFadeOut초에 걸쳐 꺼짐. level1Repeat초마다 되풀이
    //    스탠드 빛(LightingDirector.lamp, 팀원 조명 연출 대상)은 건드리지 않는다. 기억 연출 중(LightingDirector.InMemory)에는 하지 않는다.
    //    빛 웅덩이는 크고 둥근 원이라 반환 선반 빛 윤곽(물건 모양)·3단계 빛 점(지름 1.4cm)과 모양이 다르다.
    //    씬 파일은 바꾸지 않는다: 비어 있는 칸은 실행 때 이름으로 찾고, 힌트용 Spot Light만 없으면 실행 때 만든다 (씬에 저장되지 않음)
    // 시작값은 5주차 플레이테스트와 12월 힌트 타이밍 테스트(n=6, 기획서 7장)에서 조정한다.
    public class HintDirector : MonoBehaviour
    {
        public BearRepair repair;
        public AntiqueData data;
        public DialogueDisplay dialogue;
        [Tooltip("힌트 대사가 뜨는 자리 (물건 옆)")]
        public Transform lineAnchor;
        [Tooltip("단계별 정답 위치 (1단계부터). 5단계는 바늘구멍이 있으면 다음 구멍을 따라간다")]
        public Transform[] stepTargets = new Transform[0];
        [Tooltip("3단계 빛 점 (작은 구). 처리 자리 빛 윤곽과 모양으로 구분")]
        public GameObject lightDot;

        [Header("시간 (초, 기능명세서 HNT-01 시작값)")]
        public float[] normalTimes = { 10f, 20f, 30f };
        [Tooltip("발견 단계 (단계 데이터의 discovery)")]
        public float[] discoveryTimes = { 20f, 30f, 40f };

        [Header("반복·만질 때 (11/25, 12/2 단계별 간격)")]
        [Tooltip("힌트 1단계 이상이면 이 간격(초)마다 1단계 연출을 다시 (12/2 제안값 15초. 이전 필드 nudgeRepeat 8초를 대신한다)")]
        public float level1Repeat = 15f;
        [Tooltip("힌트 2단계 이상이면 이 간격(초)마다 힌트 대사를 다시 (12/2 제안값 20초)")]
        public float lineRepeat = 20f;
        [Tooltip("곰 인형을 잡거나 틀린 조작을 할 때 이미 나온 힌트를 다시 보여 주는 최소 간격 (초)")]
        public float touchCooldown = 5f;

        [Header("힌트 1단계: 스탠드 조명 (곰 인형, 12/2)")]
        [Tooltip("켜면 1단계를 스탠드 조명으로, 끄면 예전 인형 움찔로")]
        public bool useLampLevel1 = true;
        [Tooltip("돌릴 스탠드 머리(갓). 비우면 실행 때 씬의 SM_Lamp1 아래 SM_Hanji를 찾는다")]
        public Transform lampHead;
        [Tooltip("갓도 막힘 지점 쪽으로 기울일지 (보조 연출). 갓 회전 기준점이 맞지 않으면 끈다")]
        public bool tiltLampHead = true;
        [Tooltip("갓의 로컬 축 중 빛이 나가는 방향. 모델 축에 맞춰 Inspector에서 조정")]
        public Vector3 lampHeadAimAxis = Vector3.down;
        [Tooltip("갓이 원래 방향에서 최대 몇 도까지 도는지")]
        public float lampMaxTurn = 35f;
        [Tooltip("막힘 지점 쪽으로 도는 시간 (초)")]
        public float lampTurnTime = 2f;
        [Tooltip("힌트가 끝나면 원래 방향으로 돌아오는 시간 (초)")]
        public float lampReturnTime = 1f;
        [Tooltip("빛 웅덩이용 Spot Light. 비우면 스탠드(SM_Lamp1) 아래에서 이름에 '힌트'가 들어간 Light를 찾고, 없으면 실행 때 만든다")]
        public Light poolLight;
        [Tooltip("찾지 못하면 실행 때 Spot Light를 만들지")]
        public bool createPoolLightIfMissing = true;
        [Tooltip("빛 웅덩이 세기")]
        public float poolIntensity = 2f;
        [Tooltip("스포트 각도 (도)")]
        [Range(10f, 80f)] public float poolSpotAngle = 50f; // 12/2 실행 확인: 28°는 점처럼 보여 부위 주변까지 비추게 넓힘
        [Tooltip("안쪽 각도 비율 (작을수록 가장자리가 부드럽다)")]
        [Range(0f, 1f)] public float poolInnerRatio = 0.2f;
        [Tooltip("스포트 도달 거리 (m)")]
        public float poolRange = 2.5f;
        [Tooltip("스탠드 기본색을 따를지 (LightingDirector.lampBaseColor를 읽기만 한다). 끄면 poolColor")]
        public bool poolUseLampColor = true;
        public Color poolColor = new Color(1f, 0.82f, 0.6f);
        [Tooltip("켜지는 시간 (초, 조준과 함께)")]
        public float poolFadeIn = 2f;
        [Tooltip("켜진 채 유지하는 시간 (초)")]
        public float poolHold = 5f;
        [Tooltip("꺼지는 시간 (초, 갓도 이때 돌아온다)")]
        public float poolFadeOut = 1.5f;
        [Tooltip("막힘 지점별 1단계 대상 (곰 1~5단계). 비우면 실행 때 기본값: 1·2단계(단추 위치) = 인형 몸통, 5단계(바늘 순서) = 바늘판(없으면 바늘꽂이). 3단계(솜 넣기)·4단계(단추 맞추기)는 비워 둔다")]
        public Transform[] lampTargets = new Transform[5];
        [Tooltip("막힘 지점 이름 (로그용, 곰 1~5단계)")]
        public string[] stuckPoints = { "단추 위치", "단추 위치", "솜 넣기", "단추 맞추기", "바늘 순서" };
        [Tooltip("대상이 비어 있는 단계에서 예전 인형 움찔로 대신할지")]
        public bool twitchWhenNoLampTarget = false;

        [Header("힌트 2단계 자동 달그락 (12/2, 단추가 배 안에 있는 동안)")]
        [Tooltip("자동 달그락 간격 (초, 최소·최대 사이에서 고른다)")]
        public Vector2 autoRattleInterval = new Vector2(6f, 8f);
        [Tooltip("인형 흔들림 세기 (힌트 움찔 대비 배율)")]
        [Range(0f, 1f)] public float autoRattleShake = 0.4f;
        [Tooltip("자동 달그락 음량 배율")]
        [Range(0f, 1f)] public float autoRattleVolume = 0.6f;

        [Header("빛 점")]
        [Tooltip("빛 점을 정답 위치에서 보는 사람(카메라) 쪽으로 이만큼(m) 띄운다. 정답 위치가 인형 몸 표면이라 모델에 묻히지 않게 (12/2)")]
        public float dotTowardViewer = 0.03f;
        [Tooltip("깜박임 한 번의 길이 (초)")]
        public float blinkPeriod = 0.7f;
        [Tooltip("켜져 있는 비율 (0~1)")]
        [Range(0.1f, 0.9f)] public float blinkOn = 0.55f;

        public int Level { get; private set; }   // 지금 도달한 힌트 단계 (0 = 없음)
        public float Elapsed { get; private set; }

        bool running;
        int timedStep;
        float nextNudge, nextLine, nextAutoRattle, lastTouchCue = -999f;
        Grabbable watchedBear;
        LightingDirector lighting;
        Quaternion lampHeadBase;
        bool lampResolved, lampHeadBaseSet, lampMissingLogged;
        Transform lampAimedAt, needleBoard;
        Coroutine lampRoutine;
        Renderer dotRenderer;
        Vector3 dotScale = Vector3.one;

        string ItemId => repair != null ? repair.itemId : "bear";

        void Awake()
        {
            if (lightDot != null)
            {
                dotRenderer = lightDot.GetComponent<Renderer>();
                dotScale = lightDot.transform.localScale;
                lightDot.SetActive(false);
            }
        }

        void OnEnable()
        {
            GameEvents.StateChanged += OnState;
            GameEvents.PartFitted += OnPartFitted;
            GameEvents.StepCompleted += OnStepCompleted;
            GameEvents.MemoryTriggered += OnMemory;
            GameEvents.WrongOperation += OnWrong;
            WatchBear();
        }

        void Start() { WatchBear(); ResolveLamp(); }

        // ---- 스탠드 찾기 (씬에 있는 것만 쓴다) ----
        void ResolveLamp()
        {
            if (lampResolved) return;
            lampResolved = true;
            lighting = FindAnyObjectByType<LightingDirector>();
            var lampRoot = GameObject.Find("SM_Lamp1");
            if (lampHead == null && lampRoot != null) lampHead = FindChild(lampRoot.transform, "SM_Hanji");
            if (poolLight == null)
            {
                var searchRoot = lampRoot != null ? lampRoot.transform : lampHead;
                if (searchRoot != null)
                    foreach (var l in searchRoot.GetComponentsInChildren<Light>(true))
                        if (l.name.Contains("힌트")) { poolLight = l; break; }
            }
            bool created = false;
            if (poolLight == null && createPoolLightIfMissing) { poolLight = CreatePoolLight(); created = poolLight != null; }
            if (poolLight != null) { poolLight.intensity = 0f; poolLight.enabled = false; }
            Debug.Log($"[힌트] {ItemId}: 1단계 스탠드 조명 — 갓 {(lampHead != null ? lampHead.name : "없음")}, 빛 웅덩이 {(poolLight != null ? poolLight.name + (created ? " (실행 때 만듦)" : "") : "없음 (스탠드 자리를 못 찾아 생략)")}");
        }

        // 힌트용 Spot Light를 스탠드 빛 자리에 만든다. 스탠드 빛(LightingDirector.lamp)은 위치만 읽고 세기·색은 건드리지 않는다
        Light CreatePoolLight()
        {
            Transform anchor = lighting != null && lighting.lamp != null ? lighting.lamp.transform : lampHead;
            if (anchor == null) return null;
            var go = new GameObject("스탠드 힌트 빛 (Spot, 실행 때 생성)");
            go.transform.SetParent(anchor.parent, false); // 작업대 높이(SYS-01)를 따라 움직이게 같은 부모 아래
            go.transform.position = anchor.position;
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = poolSpotAngle;
            l.innerSpotAngle = poolSpotAngle * poolInnerRatio;
            l.range = poolRange;
            l.color = poolUseLampColor && lighting != null ? lighting.lampBaseColor : poolColor;
            l.shadows = LightShadows.None;
            l.intensity = 0f;
            l.enabled = false;
            return l;
        }

        static Transform FindChild(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var f = FindChild(c, name);
                if (f != null) return f;
            }
            return null;
        }

        // 막힘 지점별 1단계 대상. 비어 있으면 기본값 (1·2단계 인형 몸통, 5단계 바늘판)
        Transform LampTargetFor(int step)
        {
            if (lampTargets != null && step >= 1 && step <= lampTargets.Length && lampTargets[step - 1] != null) return lampTargets[step - 1];
            if ((step == 1 || step == 2) && repair != null && repair.bear != null) return repair.bear.transform;
            if (step == 5)
            {
                if (needleBoard == null)
                {
                    var go = GameObject.Find("바늘판");
                    if (go == null) go = GameObject.Find("바늘꽂이");
                    needleBoard = go != null ? go.transform : null;
                }
                return needleBoard;
            }
            return null;
        }

        string StuckPoint(int step) { return stuckPoints != null && step >= 1 && step <= stuckPoints.Length ? stuckPoints[step - 1] : $"{step}단계"; }

        void WatchBear()
        {
            var b = repair != null ? repair.bear : null;
            if (b == watchedBear) return;
            if (watchedBear != null) watchedBear.Grabbed -= OnBearGrabbed;
            watchedBear = b;
            if (watchedBear != null) watchedBear.Grabbed += OnBearGrabbed;
        }

        void OnDisable()
        {
            GameEvents.StateChanged -= OnState;
            GameEvents.PartFitted -= OnPartFitted;
            GameEvents.StepCompleted -= OnStepCompleted;
            GameEvents.MemoryTriggered -= OnMemory;
            GameEvents.WrongOperation -= OnWrong;
            if (watchedBear != null) watchedBear.Grabbed -= OnBearGrabbed;
            watchedBear = null;
            // 꺼질 때 스탠드를 원래대로 (돌아간 채 남지 않게)
            lampRoutine = null;
            lampAimedAt = null;
            if (lampHead != null && lampHeadBaseSet) lampHead.localRotation = lampHeadBase;
            if (poolLight != null) { poolLight.intensity = 0f; poolLight.enabled = false; }
        }

        // ---- 만질 때 이미 나온 힌트를 다시 (11/25) ----
        void OnBearGrabbed(Grabbable g) { TouchCue("곰 인형 잡음"); }
        void OnWrong(string item, int step) { if (item == ItemId) TouchCue("틀린 조작"); }

        void TouchCue(string why)
        {
            if (!running || Level < 1 || repair == null) return;
            if (Time.time - lastTouchCue < touchCooldown) return;
            lastTouchCue = Time.time;
            int step = repair.CurrentStep;
            bool said = Level >= 2 && dialogue != null && !dialogue.IsBusy && SayHint(step);
            if (said) nextLine = Elapsed + lineRepeat;            // 곧바로 또 나오지 않게
            else if (Level >= 2) { ShowLevel2Cue(step); nextAutoRattle = Elapsed + autoRattleInterval.x; } // 대사 없는 단계는 2단계 신호(달그락·부위 빛)
            else { ShowLevel1(step); nextNudge = Elapsed + level1Repeat; }
            // Level·Elapsed는 그대로 (잡기·틀린 조작으로 단계를 되돌리거나 앞당기지 않는다, 12장)
            Debug.Log($"[힌트] {ItemId}: {why} → 힌트 {Level}단계 다시 ({(said ? "대사" : Level >= 2 ? "2단계 신호" : "1단계 연출")})");
        }

        // ---- 타이머 켜고 끄기 (21-5: S2 켬 / S3 멈춤 / 그 외 끔) ----

        void OnState(NightState s)
        {
            bool on = s == NightState.S2_Repair;
            if (on && !running) { running = true; ResetTimer("수선 시작"); }
            else if (!on && running) { running = false; ClearHints($"상태 {s}"); Debug.Log($"[힌트] {ItemId}: 타이머 정지 ({s})"); }
        }

        void OnMemory(string item)
        {
            if (item != ItemId) return;
            running = false;
            ClearHints("기억 연출 시작 (타이머 정지)");
        }

        // ---- 물건 상태가 바뀔 때만 처음부터 (부품 결합·단계 완료) ----

        void OnPartFitted(string item, string key) { if (item == ItemId && running) ResetTimer($"부품 결합 {key}"); }

        void OnStepCompleted(string item, int step)
        {
            if (item != ItemId || !running) return;
            // 이전 단계 힌트 대사가 대기열에 남아 있으면 지운다 (21-4)
            if (dialogue != null) dialogue.DropQueued(IsHintLine);
            ResetTimer($"{step}단계 완료");
        }

        void ResetTimer(string why)
        {
            if (Level > 0) Debug.Log($"[힌트] {ItemId}: {why} → 힌트 {Level}단계에서 처음부터");
            ClearHints(why); // 막힌 시간을 남기려고 Elapsed를 0으로 하기 전에 기록
            Elapsed = 0f;
        }

        // 힌트 단계가 바뀔 때마다 기록 (12/2, AlphaLog가 '['로 시작하는 로그를 시각과 함께 파일에 남긴다)
        //  형식: [힌트 단계] 시각 · 물건 · 막힘 지점 · 단계 이전 → 이후 · 막힌 시간 · 이유
        void SetLevel(int level, string why)
        {
            if (level == Level) return;
            int step = repair != null ? repair.CurrentStep : 0;
            Debug.Log($"[힌트 단계] {System.DateTime.Now:HH:mm:ss} · 물건 {ItemId} · 막힘 지점 {StuckPoint(step)} ({step}단계) · 힌트 {Level} → {level} · 막힘 {Elapsed:0.0}초 · {why}");
            Level = level;
        }

        void ClearHints(string why = "힌트 끝")
        {
            SetLevel(0, why);
            if (lightDot != null) lightDot.SetActive(false);
            ReleaseLamp();
        }

        static bool IsHintLine(DialogueLine l) { return l != null && !string.IsNullOrEmpty(l.id) && l.id.StartsWith("H"); }

        // ---- 시간이 차면 한 단계씩 ----

        void Update()
        {
            if (!running || repair == null) return;
            int step = repair.CurrentStep;
            if (step < 1 || step > 5) return;
            if (step != timedStep) { timedStep = step; ClearHints($"{step}단계 시작"); Elapsed = 0f; }

            Elapsed += Time.deltaTime;
            var times = IsDiscovery(step) ? discoveryTimes : normalTimes;
            while (Level < 3 && Level < times.Length && Elapsed >= times[Level]) Raise(step, Level + 1);

            // 도달한 힌트를 진행할 때까지 되풀이 (11/25). 단계 상승 뒤에 실행되고 Elapsed를 바꾸지 않는다
            if (Level >= 1 && Elapsed >= nextNudge)
            {
                ShowLevel1(step);
                nextNudge = Elapsed + level1Repeat;
            }
            if (Level >= 2 && Elapsed >= nextLine && dialogue != null && !dialogue.IsBusy)
            {
                SayHint(step);
                nextLine = Elapsed + lineRepeat;
            }
            // 힌트 2단계 (12/2: 모든 단계에서 보이게): 6~8초마다
            //  단추가 배 안에 있으면(1·2단계) 자동 달그락 + 배 틈 빛, 단추를 꺼낸 뒤에는 그 단계 수선 부위가 희미하게 빛난다.
            //  대사(H01·H02)가 있는 단계는 대사도 함께 (위 lineRepeat)
            if (Level >= 2 && Elapsed >= nextAutoRattle)
            {
                ShowLevel2Cue(step);
                nextAutoRattle = Elapsed + Random.Range(autoRattleInterval.x, Mathf.Max(autoRattleInterval.x, autoRattleInterval.y));
            }
        }

        void ShowLevel2Cue(int step)
        {
            if (repair.ButtonInside && (step == 1 || step == 2)) repair.HintRattle(autoRattleShake, autoRattleVolume);
            else repair.HintGlow(step);
        }

        bool IsDiscovery(int step)
        {
            var s = data != null ? data.Step(step) : null;
            return s != null && s.discovery;
        }

        void Raise(int step, int level)
        {
            SetLevel(level, "무진행 시간 도달");
            Debug.Log($"[힌트] {ItemId}: {step}단계 {Elapsed:0.#}초 무진행 → 힌트 {level}단계{(IsDiscovery(step) ? " (발견 단계)" : "")}");
            GameEvents.RaiseHint(ItemId, step, level);
            RepairRecord.MarkHint(ItemId, step, level);

            var target = TargetFor(step);
            switch (level)
            {
                case 1: ShowLevel1(step); nextNudge = Elapsed + level1Repeat; break;
                case 2: SayHint(step); nextLine = Elapsed + lineRepeat; nextAutoRattle = Elapsed; break;
                case 3: ShowDot(target); break;
            }
        }

        // 힌트 1단계 연출 한 번 (HNT-02). 반복·만질 때 다시 보여 주기도 여기를 거친다
        void ShowLevel1(int step)
        {
            if (!useLampLevel1) { Nudge(step, TargetFor(step)); return; }
            ResolveLamp();
            if (lampHead == null && poolLight == null)
            {
                // 스탠드를 못 찾으면 힌트가 비지 않게 예전 움찔로
                if (!lampMissingLogged) { lampMissingLogged = true; Debug.LogWarning($"[힌트] {ItemId}: 스탠드(SM_Lamp1/SM_Hanji)와 힌트용 Spot Light를 못 찾아 1단계를 인형 움찔로 대신함"); }
                Nudge(step, TargetFor(step));
                return;
            }
            var target = LampTargetFor(step);
            if (target == null) target = TargetFor(step); // 12/2: 대상 칸이 빈 단계(솜 넣기·단추 맞추기)도 1단계가 보이게 정답 위치를 비춘다
            if (target == null)
            {
                Debug.Log($"[힌트] {ItemId}: {step}단계({StuckPoint(step)}) 1단계 스탠드 대상이 비어 있음{(twitchWhenNoLampTarget ? " → 인형 움찔로 대신" : "")}");
                if (twitchWhenNoLampTarget) Nudge(step, TargetFor(step));
                return;
            }
            if (lighting != null && lighting.InMemory) return; // 기억 연출 조명과 겹치지 않게
            if (lampRoutine != null && lampAimedAt == target) return; // 같은 대상을 비추는 중이면 그대로 (반복은 끝난 뒤 다음 주기에)
            if (lampRoutine != null) StopCoroutine(lampRoutine);
            lampRoutine = StartCoroutine(LampCue(target));
        }

        // 1단계 한 번: 조준하며 서서히 켜짐(갓도 최대 lampMaxTurn도 기울임) → 유지 → 서서히 꺼짐(갓 복귀)
        IEnumerator LampCue(Transform target)
        {
            lampAimedAt = target;
            bool tilt = tiltLampHead && lampHead != null;
            Quaternion from = Quaternion.identity, to = Quaternion.identity;
            if (tilt)
            {
                if (!lampHeadBaseSet) { lampHeadBase = lampHead.localRotation; lampHeadBaseSet = true; }
                Quaternion parentRot = lampHead.parent != null ? lampHead.parent.rotation : Quaternion.identity;
                Quaternion baseWorld = parentRot * lampHeadBase;
                Vector3 dir = target.position - lampHead.position;
                Quaternion delta = dir.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(baseWorld * lampHeadAimAxis.normalized, dir.normalized) : Quaternion.identity;
                float ang = Quaternion.Angle(Quaternion.identity, delta);
                if (ang > lampMaxTurn && ang > 0.01f) delta = Quaternion.Slerp(Quaternion.identity, delta, lampMaxTurn / ang);
                from = lampHead.localRotation;
                to = Quaternion.Inverse(parentRot) * (delta * baseWorld);
            }
            float i0 = 0f;
            if (poolLight != null)
            {
                poolLight.spotAngle = poolSpotAngle;
                poolLight.innerSpotAngle = poolSpotAngle * poolInnerRatio;
                poolLight.enabled = true;
                i0 = poolLight.intensity;
            }
            Debug.Log($"[힌트] {ItemId}: 1단계 스포트라이트 → {target.name} (켜짐 {poolFadeIn:0.#}초 · 유지 {poolHold:0.#}초 · 꺼짐 {poolFadeOut:0.#}초)");

            // 켜짐 (조준 + 갓 기울이기)
            for (float t = 0f; t < poolFadeIn; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / poolFadeIn);
                if (tilt) lampHead.localRotation = Quaternion.Slerp(from, to, k);
                AimPool(target, Mathf.Lerp(i0, poolIntensity, k));
                yield return null;
            }
            if (tilt) lampHead.localRotation = to;
            // 유지 (대상이 움직이면 따라간다)
            for (float t = 0f; t < poolHold; t += Time.deltaTime)
            {
                AimPool(target, poolIntensity);
                yield return null;
            }
            // 꺼짐 (갓 복귀)
            for (float t = 0f; t < poolFadeOut; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / poolFadeOut);
                if (tilt) lampHead.localRotation = Quaternion.Slerp(to, lampHeadBase, k);
                AimPool(target, Mathf.Lerp(poolIntensity, 0f, k));
                yield return null;
            }
            if (tilt) lampHead.localRotation = lampHeadBase;
            if (poolLight != null) { poolLight.intensity = 0f; poolLight.enabled = false; }
            lampAimedAt = null;
            lampRoutine = null;
        }

        // 빛 웅덩이: 막힘 지점을 바라보게 하고 세기를 맞춘다
        void AimPool(Transform target, float intensity)
        {
            if (poolLight == null) return;
            if (target != null)
            {
                Vector3 d = target.position - poolLight.transform.position;
                if (d.sqrMagnitude > 1e-6f) poolLight.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
            poolLight.intensity = intensity;
        }

        // 힌트가 끝나면(상태 변화·기억 연출) 갓은 원래 방향으로, 빛 웅덩이는 꺼진다
        void ReleaseLamp()
        {
            if (lampAimedAt == null && lampRoutine == null) return;
            lampAimedAt = null;
            if (lampRoutine != null) StopCoroutine(lampRoutine);
            lampRoutine = isActiveAndEnabled ? StartCoroutine(ReturnLamp()) : null;
        }

        IEnumerator ReturnLamp()
        {
            Quaternion from = lampHead != null ? lampHead.localRotation : Quaternion.identity;
            float i0 = poolLight != null ? poolLight.intensity : 0f;
            for (float t = 0f; t < lampReturnTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / lampReturnTime);
                if (lampHead != null && lampHeadBaseSet) lampHead.localRotation = Quaternion.Slerp(from, lampHeadBase, k);
                if (poolLight != null) poolLight.intensity = Mathf.Lerp(i0, 0f, k);
                yield return null;
            }
            if (lampHead != null && lampHeadBaseSet) lampHead.localRotation = lampHeadBase;
            if (poolLight != null) { poolLight.intensity = 0f; poolLight.enabled = false; }
            lampRoutine = null;
        }

        // HNT-02: 곰 인형 전체가 정답 쪽(1~3단계 찢어진 배, 4단계 눈 자리, 5단계 다음 바늘구멍)으로 두 번 움찔.
        // 손에 들고 있으면 그 손에 약한 진동 (11/25 변경, 이전: 몸통만 커졌다 작아짐 / 모델만 기울어짐)
        void Nudge(int step, Transform target)
        {
            var view = repair.view;
            if (view == null) return;
            view.HintTwitch(target != null ? target.position : view.transform.position + view.transform.forward);
        }

        // HNT-03: 대본의 고정 대사를 물건 옆에. 셋째 밤처럼 대사가 없는 단계는 건너뛴다
        bool SayHint(int step)
        {
            var s = data != null ? data.Step(step) : null;
            if (s == null || string.IsNullOrEmpty(s.hintLine) || dialogue == null)
            {
                Debug.Log($"[힌트] {ItemId}: {step}단계는 힌트 대사가 없어 2단계 대사를 건너뜀");
                return false;
            }
            dialogue.Say(s.hintLine, lineAnchor != null ? lineAnchor : repair.bear != null ? repair.bear.transform : null);
            return true;
        }

        // HNT-04: 정답 위치 빛 점
        void ShowDot(Transform target)
        {
            if (lightDot == null || target == null) return;
            lightDot.transform.position = DotPosition(target);
            lightDot.SetActive(true);
        }

        Transform TargetFor(int step)
        {
            // 5단계: 다음 바늘구멍
            var st = repair.stitch;
            if (step == 5 && st != null && st.holes != null && st.Passed < st.holes.Length && st.holes[st.Passed] != null)
                return st.holes[st.Passed];
            return stepTargets != null && step >= 1 && step <= stepTargets.Length ? stepTargets[step - 1] : null;
        }

        // 빛 점은 정답 위치를 따라가며 깜박인다 (물건을 들고 돌려도 그 자리에)
        // 정답 위치에서 카메라 쪽으로 dotTowardViewer만큼 (모델 표면에 묻히지 않게)
        Vector3 DotPosition(Transform target)
        {
            var cam = Camera.main;
            if (cam == null || dotTowardViewer <= 0f) return target.position;
            Vector3 d = cam.transform.position - target.position;
            return d.sqrMagnitude > 1e-6f ? target.position + d.normalized * dotTowardViewer : target.position;
        }

        void LateUpdate()
        {
            if (lightDot == null || !lightDot.activeSelf || repair == null) return;
            var target = TargetFor(repair.CurrentStep);
            if (target != null) lightDot.transform.position = DotPosition(target);
            float phase = Mathf.Repeat(Time.time, blinkPeriod) / blinkPeriod;
            bool on = phase < blinkOn;
            if (dotRenderer != null) dotRenderer.enabled = on;
            lightDot.transform.localScale = dotScale * (on ? 1f + 0.25f * Mathf.Sin(phase / blinkOn * Mathf.PI) : 1f);
        }

        // ---- 에디터 확인용: 지금 단계의 힌트를 한 단계 올린다 ----
        public void DebugRaise()
        {
            if (!running || repair == null || repair.CurrentStep < 1 || repair.CurrentStep > 5) { Debug.Log("[확인용] 힌트는 S2 수선 중에만"); return; }
            if (Level >= 3) { Debug.Log("[확인용] 이미 힌트 3단계"); return; }
            var times = IsDiscovery(repair.CurrentStep) ? discoveryTimes : normalTimes;
            Elapsed = Mathf.Max(Elapsed, times[Mathf.Min(Level, times.Length - 1)]);
        }
    }
}
