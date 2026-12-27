using System.Collections;
using UnityEngine;

namespace Dokkaebi
{
    // 힌트 (HNT-01 힌트 타이머, HNT-02 1단계 움직임, HNT-03 2단계 간접 대사, HNT-04 3단계 빛 점). 기획서 12장, 21-2, 21-4, 21-5.
    //  - 타이머는 S2 수선에서만 흐르고, 기억 장면(S3)부터 멈춘다 (21-5)
    //  - 물건 상태가 바뀔 때(부품 결합·단계 완료)만 처음부터 센다. 만지기만 하거나 틀린 조작·억지 경고가 나도 계속 흐른다 (12장·21-4)
    //  - 반복 실패 횟수에 따른 별도 힌트는 없다 (12장)
    //  - 시작값: 일반 단계 10·20·30초, 발견 단계(곰 1·2단계) 20·30·40초 (기능명세서 HNT-01)
    //  - 1단계 (곰 인형): 천장에서 막힘 지점 '부위'(단추 위치·솜 넣기 = 몸통, 단추 맞추기 = 머리, 바늘 순서 = 바늘판)로 스포트라이트가 내려온다 (12/2 수정, 아래 참고)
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
    //  - 1단계 천장 스포트라이트 (12/2 3차, 곰 인형): 스탠드 모델(갓)은 움직이지 않는다. 천장 높이에서 막힘 지점 부위로 Spot Light가 곧게 내려온다.
    //    비추는 범위는 눈·배 한 점이 아니라 부위 전체다: 단추 위치(1·2단계)·솜 넣기(3단계) = 몸통, 단추 맞추기(4단계) = 머리, 바늘 순서(5단계) = 바늘판.
    //    중심은 곰 인형 기준 로컬 좌표(regionCenters)라 인형을 들거나 옮겨도 따라가고, 스포트 각도는 부위 반지름과 천장 높이로 계산한다.
    //    씬에 이름에 '힌트'가 든 Spot Light가 없으면 실행 때 월드에 하나 만든다(씬에 저장되지 않음). 켜져 있는 동안 스탠드·보조광·주변광을 surroundDuringSpot 비율까지 낮춘다 (LightingDirector.SetHintDim, 12/2).
    //    한 번의 1단계 = poolFadeIn초에 걸쳐 켜짐 → poolHold초 유지 → poolFadeOut초에 걸쳐 꺼짐. level1Repeat초마다 되풀이. 주변을 어둡게 하지 않는다.
    //    기억 연출 중(LightingDirector.InMemory)에는 하지 않는다. 빛 웅덩이는 크고 둥근 원이라 반환 선반 빛 윤곽(물건 모양)·3단계 빛 점(지름 1.4cm)과 모양이 다르다.
    // 시작값은 5주차 플레이테스트와 12월 힌트 타이밍 테스트(n=6, 기획서 7장)에서 조정한다.
    // 도입부 적용 (7주차 P0, 12/5 작업 지침 '상자 열기 단계부터 힌트 시스템 전부 적용'):
    //  - 상태가 Intro이면 IntroController를 막힘 단계로 쓴다: 1 = 상자 열기, 2 = 도구 정리, 3 = 문 보기 (intro.HintStep)
    //  - 시간·반복·만질 때 다시·기록 규칙은 곰 인형과 같다. 시간은 일반 단계 값(normalTimes), 발견 단계 없음
    //  - 1단계 스포트라이트: 도구 상자(1·2단계) / 문(3단계). 2단계: 도입부에는 힌트 대사가 없으므로 2단계 신호만
    //    (뚜껑 들썩 / 홈·도구 빛 / 띵동 다시, IntroController.HintCue). 3단계 빛 점: 뚜껑 손잡이 / 빈 홈 / 문 손잡이
    //  - 부품 결합(도구가 홈에 고정, itemId "intro")과 막힘 단계가 바뀔 때 처음부터 센다
    // 기획서 12/21 2.4.2 반영:
    //  - 기획서의 1~4단계 = 이 스크립트의 Level 0~3 (자유 관찰 / 스포트라이트 / 간접 대사 / 파티클 위치 힌트)
    //  - 마지막 단계는 빛 점 대신 파티클이 정답 위치에서 피어오른다 (positionParticles. 비우면 예전 빛 점)
    //  - 같은 단계에서 틀린 조작이 3번 반복되면 시간과 관계없이 마지막 단계 (wrongForPosition). 도입부는 홈 반짝임이 따로 있어 세지 않는다
    //  - 안내할 곳은 BearRepair.GuideStep 하나. 손에 든 부품으로 바뀌지 않으므로 물건을 집기만 해서는 시간이 초기화되지 않는다
    public class HintDirector : MonoBehaviour
    {
        public BearRepair repair;
        [Tooltip("도입부 (7주차 P0). 상태가 Intro일 때 이것을 막힘 단계로 쓴다")]
        public IntroController intro;
        public AntiqueData data;
        public DialogueDisplay dialogue;
        [Tooltip("힌트 대사가 뜨는 자리 (물건 옆)")]
        public Transform lineAnchor;
        [Tooltip("단계별 정답 위치 (1단계부터). 5단계는 바늘구멍이 있으면 다음 구멍을 따라간다")]
        public Transform[] stepTargets = new Transform[0];
        [Tooltip("3단계 빛 점 (작은 구). 처리 자리 빛 윤곽과 모양으로 구분")]
        public GameObject lightDot;

        [Tooltip("마지막 단계: 정답 위치에서 피어오르는 파티클 (기획서 12/21). 비우면 lightDot을 쓴다")]
        public ParticleSystem positionParticles;
        [Tooltip("같은 단계에서 틀린 조작이 이만큼 반복되면 시간과 관계없이 마지막 단계를 보여 준다")]
        public int wrongForPosition = 3;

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

        [Header("힌트 1단계: 천장 스포트라이트 (곰 인형, 12/2)")]
        [Tooltip("켜면 1단계를 천장 스포트라이트로, 끄면 예전 인형 움찔로")]
        public bool useLampLevel1 = true;
        [Tooltip("스포트라이트용 Spot Light. 비우면 씬에서 이름에 '힌트'가 들어간 Light를 찾고, 없으면 실행 때 천장 높이에 만든다")]
        public Light poolLight;
        [Tooltip("찾지 못하면 실행 때 Spot Light를 만들지")]
        public bool createPoolLightIfMissing = true;
        [Tooltip("천장 높이 (월드 Y, m). 0 이하면 씬의 '천장 보조광' 조명 높이를 따르고, 그것도 없으면 부위 위 fallbackHeight")]
        public float ceilingY = 0f;
        [Tooltip("천장 조명을 못 찾을 때 비추는 부위 위 높이 (m)")]
        public float fallbackHeight = 1.5f;
        [Tooltip("막힘 지점별 비추는 부위의 중심 (곰 인형 기준 로컬 좌표, 곰 1~5단계). 곰 기준점: 발 아래 가운데 = 원점, +y 머리, +z 배 (GrayboxSceneBuilder 곰 기준점). 1~3단계 몸통, 4단계 머리, 5단계는 바늘판이 있으면 바늘판")]
        public Vector3[] regionCenters =
        {
            new Vector3(0f, 0.09f, 0.03f), new Vector3(0f, 0.09f, 0.03f), new Vector3(0f, 0.09f, 0.03f),
            new Vector3(0f, 0.21f, 0.02f), new Vector3(0f, 0.09f, 0.03f),
        };
        [Tooltip("막힘 지점별 비추는 범위의 반지름 (m, 곰 1~5단계). 몸통은 폭 25cm·높이 30cm 인형 기준")]
        public float[] regionRadius = { 0.13f, 0.13f, 0.13f, 0.11f, 0.15f };
        [Tooltip("범위 가장자리까지 빛이 닿도록 하는 여유 배율")]
        [Range(1f, 2f)] public float spotCoverMargin = 1.25f;
        [Tooltip("안쪽 각도 비율 (작을수록 가장자리가 부드럽다)")]
        [Range(0f, 1f)] public float spotInnerRatio = 0.4f;
        [Tooltip("부위 표면에 닿는 밝기 목표. 스포트 세기는 이 값 × 높이²로 정해 높이가 달라도 같게 보인다 (12/2 Quest 확인: 3은 '조금 밝아짐' 정도라 올림)")]
        public float spotPower = 10f;
        [Tooltip("스포트라이트가 켜져 있는 동안 스탠드·천장 보조광·주변광을 이 비율까지 낮춰 부위가 도드라지게 한다 (1 = 낮추지 않음)")]
        [Range(0.2f, 1f)] public float surroundDuringSpot = 0.55f;
        [Tooltip("스탠드 기본색을 따를지 (LightingDirector.lampBaseColor를 읽기만 한다). 끄면 poolColor")]
        public bool poolUseLampColor = true;
        public Color poolColor = new Color(1f, 0.82f, 0.6f);
        [Tooltip("켜지는 시간 (초)")]
        public float poolFadeIn = 1.5f;
        [Tooltip("켜진 채 유지하는 시간 (초)")]
        public float poolHold = 5f;
        [Tooltip("꺼지는 시간 (초)")]
        public float poolFadeOut = 1.5f;
        [Tooltip("막힘 지점별 중심을 직접 지정할 때 (곰 1~5단계). 비우면 regionCenters를 쓴다")]
        public Transform[] lampTargets = new Transform[5];
        [Tooltip("막힘 지점 이름 (로그용, 곰 1~5단계)")]
        public string[] stuckPoints = { "단추 위치", "단추 위치", "솜 넣기", "단추 맞추기", "바느질" }; // 5단계: 7주차 P1 양쪽 띠 바느질 (이전 "바늘 순서")
        [Tooltip("범위를 못 정한 단계에서 예전 인형 움찔로 대신할지")]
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
        bool introMode; // 지금 힌트 대상이 도입부인지 (Intro 상태)
        int timedStep;
        int wrongStep, wrongCount; // 같은 단계에서 반복된 틀린 조작
        float nextNudge, nextLine, nextAutoRattle, lastTouchCue = -999f;
        Grabbable watchedBear;
        LightingDirector lighting;
        bool spotResolved, lampMissingLogged;
        float ceilingLightY;
        Transform needleBoard;
        int spotStep;
        Coroutine spotRoutine;
        Renderer dotRenderer;
        Vector3 dotScale = Vector3.one;

        string ItemId => introMode ? "intro" : repair != null ? repair.itemId : "bear";
        // 지금 막힘 단계 (도입부 1~3, 곰 인형 1~5, 0 = 없음)
        int CurrentStep => introMode ? (intro != null ? intro.HintStep : 0) : (repair != null ? repair.GuideStep : 0);
        int MaxStep => introMode ? 3 : 5;
        bool HasSubject => introMode ? intro != null : repair != null;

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
            WatchLid();
        }

        void Start() { WatchBear(); WatchLid(); ResolveSpot(); }

        // ---- 스포트라이트 준비 (씬에 있는 것만 쓴다) ----
        void ResolveSpot()
        {
            if (spotResolved) return;
            spotResolved = true;
            lighting = FindAnyObjectByType<LightingDirector>();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (poolLight == null && l.name.Contains("힌트")) poolLight = l;
                if (ceilingLightY <= 0f && l.name.Contains("천장")) ceilingLightY = l.transform.position.y;
            }
            bool created = false;
            if (poolLight == null && createPoolLightIfMissing) { poolLight = CreatePoolLight(); created = poolLight != null; }
            if (poolLight != null)
            {
                poolLight.type = LightType.Spot;
                poolLight.shadows = LightShadows.None;
                poolLight.color = poolUseLampColor && lighting != null ? lighting.lampBaseColor : poolColor;
                poolLight.intensity = 0f;
                poolLight.enabled = false;
            }
            Debug.Log($"[힌트] {ItemId}: 1단계 천장 스포트라이트 — 조명 {(poolLight != null ? poolLight.name + (created ? " (실행 때 만듦)" : "") : "없음")}, 천장 높이 {(ceilingY > 0f ? ceilingY : ceilingLightY):0.00}m (0이면 부위 위 {fallbackHeight:0.0}m)");
        }

        // 힌트용 Spot Light를 월드에 만든다 (위치·방향·각도는 켜질 때마다 부위에 맞춘다). 스탠드 빛은 건드리지 않는다
        Light CreatePoolLight()
        {
            var go = new GameObject("천장 힌트 스포트라이트 (Spot, 실행 때 생성)");
            go.transform.position = Vector3.up * 2f;
            go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.shadows = LightShadows.None;
            l.intensity = 0f;
            l.enabled = false;
            return l;
        }

        Transform NeedleBoard()
        {
            if (needleBoard == null)
            {
                var go = GameObject.Find("바늘판");
                if (go == null) go = GameObject.Find("바늘꽂이");
                needleBoard = go != null ? go.transform : null;
            }
            return needleBoard;
        }

        // 막힘 지점별로 비출 부위: 중심(월드)과 반지름. 곰 인형이 움직이면 따라간다 (1~3단계 몸통, 4단계 머리, 5단계 바늘판)
        bool TryRegion(int step, out Vector3 center, out float radius)
        {
            if (introMode) { radius = 0f; center = Vector3.zero; return intro != null && intro.HintRegion(step, out center, out radius); }
            int i = step - 1;
            center = Vector3.zero;
            radius = regionRadius != null && i >= 0 && i < regionRadius.Length ? regionRadius[i] : 0.13f;
            if (lampTargets != null && i >= 0 && i < lampTargets.Length && lampTargets[i] != null) { center = lampTargets[i].position; return true; }
            if (step == 5) { var nb = NeedleBoard(); if (nb != null) { center = nb.position; return true; } }
            var bear = repair != null ? repair.bear : null;
            if (bear == null) return false;
            Vector3 local = regionCenters != null && i >= 0 && i < regionCenters.Length ? regionCenters[i] : new Vector3(0f, 0.09f, 0.03f);
            center = bear.transform.TransformPoint(local);
            return true;
        }

        // 천장 높이에서 부위 바로 위로 놓고 곧게 내려 비춘다. 각도는 부위 반지름과 높이로, 세기는 높이²에 비례해 정한다
        void PlaceSpot(int step, float level)
        {
            if (poolLight == null || !TryRegion(step, out var c, out var r)) return;
            float topY = ceilingY > 0f ? ceilingY : ceilingLightY > 0f ? ceilingLightY : c.y + fallbackHeight;
            topY = Mathf.Max(topY, c.y + 0.8f);
            float h = topY - c.y;
            var t = poolLight.transform;
            t.position = new Vector3(c.x, topY, c.z);
            t.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            float ang = Mathf.Clamp(2f * Mathf.Atan(r * spotCoverMargin / h) * Mathf.Rad2Deg, 10f, 80f);
            poolLight.spotAngle = ang;
            poolLight.innerSpotAngle = ang * spotInnerRatio;
            poolLight.range = h + r + 0.5f;
            poolLight.intensity = spotPower * h * h * level;
            if (lighting != null) lighting.SetHintDim(level, surroundDuringSpot);
        }

        string StuckPoint(int step)
        {
            if (introMode) return step >= 1 && step <= IntroController.HintStepNames.Length ? IntroController.HintStepNames[step - 1] : $"도입부 {step}단계";
            return stuckPoints != null && step >= 1 && step <= stuckPoints.Length ? stuckPoints[step - 1] : $"{step}단계";
        }

        void WatchBear()
        {
            var b = repair != null ? repair.bear : null;
            if (b == watchedBear) return;
            if (watchedBear != null) watchedBear.Grabbed -= OnBearGrabbed;
            watchedBear = b;
            if (watchedBear != null) watchedBear.Grabbed += OnBearGrabbed;
        }

        LidHinge watchedLid;
        void WatchLid()
        {
            var l = intro != null ? intro.lid : null;
            if (l == watchedLid) return;
            if (watchedLid != null) watchedLid.Grabbed -= OnLidGrabbed;
            watchedLid = l;
            if (watchedLid != null) watchedLid.Grabbed += OnLidGrabbed;
        }
        void OnLidGrabbed(LidHinge l) { TouchCue("도구 상자 뚜껑 잡음"); }

        void OnDisable()
        {
            GameEvents.StateChanged -= OnState;
            GameEvents.PartFitted -= OnPartFitted;
            GameEvents.StepCompleted -= OnStepCompleted;
            GameEvents.MemoryTriggered -= OnMemory;
            GameEvents.WrongOperation -= OnWrong;
            if (watchedBear != null) watchedBear.Grabbed -= OnBearGrabbed;
            watchedBear = null;
            if (watchedLid != null) watchedLid.Grabbed -= OnLidGrabbed;
            watchedLid = null;
            // 꺼질 때 스포트라이트도 끈다
            spotRoutine = null;
            if (poolLight != null) { poolLight.intensity = 0f; poolLight.enabled = false; }
            if (lighting != null) lighting.SetHintDim(0f, surroundDuringSpot);
        }

        // ---- 만질 때 이미 나온 힌트를 다시 (11/25) ----
        void OnBearGrabbed(Grabbable g) { if (!introMode) TouchCue("곰 인형 잡음"); }
        void OnWrong(string item, int step)
        {
            if (item != ItemId) return;
            if (running && !introMode)
            {
                if (step != wrongStep) { wrongStep = step; wrongCount = 0; }
                wrongCount++;
                if (wrongCount >= wrongForPosition && Level < 3 && step == CurrentStep)
                {
                    Raise(step, 3, $"틀린 조작 {wrongCount}회");
                    // 건너뛴 단계의 힌트가 한꺼번에 나오지 않게 다음 반복부터
                    nextNudge = Elapsed + level1Repeat;
                    nextLine = Elapsed + lineRepeat;
                    nextAutoRattle = Elapsed + autoRattleInterval.y;
                    return;
                }
            }
            TouchCue("틀린 조작");
        }

        void TouchCue(string why)
        {
            if (!running || Level < 1 || !HasSubject) return;
            if (Time.time - lastTouchCue < touchCooldown) return;
            lastTouchCue = Time.time;
            int step = CurrentStep;
            if (step < 1 || step > MaxStep) return;
            bool said = Level >= 2 && dialogue != null && !dialogue.IsBusy && SayHint(step);
            if (said) nextLine = Elapsed + lineRepeat;            // 곧바로 또 나오지 않게
            else if (Level >= 2) { ShowLevel2Cue(step); nextAutoRattle = Elapsed + autoRattleInterval.x; } // 대사 없는 단계는 2단계 신호(달그락·부위 빛)
            else { ShowLevel1(step); nextNudge = Elapsed + level1Repeat; }
            // Level·Elapsed는 그대로 (잡기·틀린 조작으로 단계를 되돌리거나 앞당기지 않는다, 12장)
            Debug.Log($"[힌트] {ItemId}: {why} → 힌트 {Level}단계 다시 ({(said ? "대사" : Level >= 2 ? "2단계 신호" : "1단계 연출")})");
        }

        // ---- 타이머 켜고 끄기 (21-5: S2 켬 / S3 멈춤 / 그 외 끔. 7주차: Intro도 켬) ----

        void OnState(NightState s)
        {
            bool wantIntro = s == NightState.Intro && intro != null;
            bool on = s == NightState.S2_Repair || wantIntro;
            if (running && (!on || wantIntro != introMode))
            {
                ClearHints($"상태 {s}");
                Debug.Log($"[힌트] {ItemId}: 타이머 정지 ({s})");
                running = false;
            }
            if (on && !running)
            {
                introMode = wantIntro;
                running = true;
                timedStep = 0;
                ResetTimer(introMode ? "도입부 시작" : "수선 시작");
            }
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
            int step = CurrentStep;
            Debug.Log($"[힌트 단계] {System.DateTime.Now:HH:mm:ss} · 물건 {ItemId} · 막힘 지점 {StuckPoint(step)} ({step}단계) · 힌트 {Level} → {level} · 막힘 {Elapsed:0.0}초 · {why}");
            Level = level;
        }

        void ClearHints(string why = "힌트 끝")
        {
            SetLevel(0, why);
            wrongCount = 0;
            if (lightDot != null) lightDot.SetActive(false);
            if (positionParticles != null) positionParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            ReleaseSpot();
            if (intro != null) intro.ClearHintCue();
        }

        static bool IsHintLine(DialogueLine l) { return l != null && !string.IsNullOrEmpty(l.id) && l.id.StartsWith("H"); }

        // ---- 시간이 차면 한 단계씩 ----

        void Update()
        {
            if (!running || !HasSubject) return;
            int step = CurrentStep;
            if (step < 1 || step > MaxStep)
            {
                // 막힘 단계가 없는 구간 (도입부 문 열림 연출 등): 켜진 힌트를 끈다
                if (timedStep != 0) { timedStep = 0; ClearHints("힌트 단계 없음"); Elapsed = 0f; }
                return;
            }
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
            if (introMode) { if (intro != null) intro.HintCue(step); return; }
            if (repair.ButtonInside && (step == 1 || step == 2)) repair.HintRattle(autoRattleShake, autoRattleVolume);
            else repair.HintGlow(step);
        }

        bool IsDiscovery(int step)
        {
            if (introMode) return false;
            var s = data != null ? data.Step(step) : null;
            return s != null && s.discovery;
        }

        void Raise(int step, int level, string why = "무진행 시간 도달")
        {
            SetLevel(level, why);
            Debug.Log($"[힌트] {ItemId}: {step}단계 {Elapsed:0.#}초, {why} → 힌트 {level}단계{(IsDiscovery(step) ? " (발견 단계)" : "")}");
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
            ResolveSpot();
            if (poolLight == null)
            {
                // 스포트라이트를 만들 수 없으면 힌트가 비지 않게 예전 움찔로
                if (!lampMissingLogged) { lampMissingLogged = true; Debug.LogWarning($"[힌트] {ItemId}: 힌트용 Spot Light를 만들 수 없어 1단계를 인형 움찔로 대신함"); }
                Nudge(step, TargetFor(step));
                return;
            }
            if (!TryRegion(step, out _, out _))
            {
                Debug.Log($"[힌트] {ItemId}: {step}단계({StuckPoint(step)}) 비출 부위를 못 정함{(twitchWhenNoLampTarget ? " → 인형 움찔로 대신" : "")}");
                if (twitchWhenNoLampTarget) Nudge(step, TargetFor(step));
                return;
            }
            if (lighting != null && lighting.InMemory) return;   // 기억 연출 조명과 겹치지 않게
            if (spotRoutine != null && spotStep == step) return; // 같은 부위를 비추는 중이면 그대로 (반복은 끝난 뒤 다음 주기에)
            if (spotRoutine != null) StopCoroutine(spotRoutine);
            spotRoutine = StartCoroutine(SpotCue(step));
        }

        // 1단계 한 번: 천장에서 부위로 서서히 켜짐 → 유지(인형이 움직이면 따라감) → 서서히 꺼짐
        IEnumerator SpotCue(int step)
        {
            spotStep = step;
            if (TryRegion(step, out var c, out var r))
                Debug.Log($"[힌트] {ItemId}: 1단계 천장 스포트라이트 → {StuckPoint(step)} 부위 (반지름 {r:0.00}m, 켜짐 {poolFadeIn:0.#}초 · 유지 {poolHold:0.#}초 · 꺼짐 {poolFadeOut:0.#}초)");
            poolLight.enabled = true;
            for (float t = 0f; t < poolFadeIn; t += Time.deltaTime)
            {
                PlaceSpot(step, Mathf.SmoothStep(0f, 1f, t / poolFadeIn));
                yield return null;
            }
            for (float t = 0f; t < poolHold; t += Time.deltaTime)
            {
                PlaceSpot(step, 1f);
                yield return null;
            }
            for (float t = 0f; t < poolFadeOut; t += Time.deltaTime)
            {
                PlaceSpot(step, 1f - Mathf.SmoothStep(0f, 1f, t / poolFadeOut));
                yield return null;
            }
            poolLight.intensity = 0f;
            poolLight.enabled = false;
            if (lighting != null) lighting.SetHintDim(0f, surroundDuringSpot);
            spotRoutine = null;
        }

        // 힌트가 끝나면(상태 변화·기억 연출) 스포트라이트를 서서히 끈다
        void ReleaseSpot()
        {
            if (spotRoutine == null) return;
            StopCoroutine(spotRoutine);
            spotRoutine = isActiveAndEnabled ? StartCoroutine(FadeOutSpot()) : null;
        }

        IEnumerator FadeOutSpot()
        {
            float i0 = poolLight != null ? poolLight.intensity : 0f;
            float dur = Mathf.Max(0.05f, poolFadeOut);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = 1f - Mathf.SmoothStep(0f, 1f, t / dur);
                if (poolLight != null) poolLight.intensity = i0 * k;
                if (lighting != null) lighting.SetHintDim(Mathf.Min(lighting.HintDim, k), surroundDuringSpot);
                yield return null;
            }
            if (poolLight != null) { poolLight.intensity = 0f; poolLight.enabled = false; }
            if (lighting != null) lighting.SetHintDim(0f, surroundDuringSpot);
            spotRoutine = null;
        }

        // HNT-02: 곰 인형 전체가 정답 쪽(1~3단계 찢어진 배, 4단계 눈 자리, 5단계 다음 바늘구멍)으로 두 번 움찔.
        // 손에 들고 있으면 그 손에 약한 진동 (11/25 변경, 이전: 몸통만 커졌다 작아짐 / 모델만 기울어짐)
        void Nudge(int step, Transform target)
        {
            var view = !introMode && repair != null ? repair.view : null;
            if (view == null) return;
            view.HintTwitch(target != null ? target.position : view.transform.position + view.transform.forward);
        }

        // HNT-03: 대본의 고정 대사를 물건 옆에. 셋째 밤처럼 대사가 없는 단계는 건너뛴다
        bool SayHint(int step)
        {
            if (introMode) return false; // 도입부는 힌트 대사가 없다 → 2단계 신호(ShowLevel2Cue)로 대신
            var s = data != null ? data.Step(step) : null;
            if (s == null || string.IsNullOrEmpty(s.hintLine) || dialogue == null)
            {
                Debug.Log($"[힌트] {ItemId}: {step}단계는 힌트 대사가 없어 2단계 대사를 건너뜀");
                return false;
            }
            dialogue.Say(s.hintLine, lineAnchor != null ? lineAnchor : repair.bear != null ? repair.bear.transform : null);
            return true;
        }

        // HNT-04: 정답 위치 파티클 (없으면 빛 점)
        void ShowDot(Transform target)
        {
            if (positionParticles != null && target != null)
            {
                positionParticles.transform.position = target.position;
                positionParticles.Play(true);
                return;
            }
            if (lightDot == null || target == null) return;
            lightDot.transform.position = DotPosition(target);
            lightDot.SetActive(true);
        }

        Transform TargetFor(int step)
        {
            if (introMode) return intro != null ? intro.HintTarget(step) : null;
            // 5단계: 다음 바늘구멍 (7주차 P1 띠 모드면 아직 지나지 않은 띠, NeedleStitch.HintTarget)
            var st = repair.stitch;
            if (step == 5 && st != null)
            {
                var ht = st.HintTarget();
                if (ht != null) return ht;
            }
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
            if (positionParticles != null && positionParticles.isEmitting && HasSubject)
            {
                var at = TargetFor(CurrentStep); // 물건을 들고 돌려도 정답 위치를 따라간다
                if (at != null) positionParticles.transform.position = at.position;
            }
            if (lightDot == null || !lightDot.activeSelf || !HasSubject) return;
            var target = TargetFor(CurrentStep);
            if (target != null) lightDot.transform.position = DotPosition(target);
            float phase = Mathf.Repeat(Time.time, blinkPeriod) / blinkPeriod;
            bool on = phase < blinkOn;
            if (dotRenderer != null) dotRenderer.enabled = on;
            lightDot.transform.localScale = dotScale * (on ? 1f + 0.25f * Mathf.Sin(phase / blinkOn * Mathf.PI) : 1f);
        }

        // ---- 에디터 확인용: 지금 단계의 힌트를 한 단계 올린다 ----
        public void DebugRaise()
        {
            if (!running || !HasSubject || CurrentStep < 1 || CurrentStep > MaxStep) { Debug.Log("[확인용] 힌트는 도입부·S2 수선 중에만"); return; }
            if (Level >= 3) { Debug.Log("[확인용] 이미 힌트 3단계"); return; }
            var times = IsDiscovery(CurrentStep) ? discoveryTimes : normalTimes;
            Elapsed = Mathf.Max(Elapsed, times[Mathf.Min(Level, times.Length - 1)]);
        }
    }
}
