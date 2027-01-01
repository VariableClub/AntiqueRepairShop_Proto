using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

namespace Dokkaebi
{
    // 카메라 수선 6단계를 회색 상자로 해 보는 프로토타입 (WBS 계획 1 강민우 #12, EP3-01 사전 확인).
    // 저장·힌트·기억 영상과는 아직 연결하지 않는다. 둘째 밤에 켜고 봉인함으로 잇는 일은 SecondNightCamera가 한다. 단계와 수치는 「카메라 구간 설계와 피드백 정리」(12/27) 2부.
    //  1 셔터 시험 · 2 렌즈(끼우고 60° 돌리기) · 3 필름(끼우고 레버 한 칸) · 4 초점 링 · 5 뷰파인더 · 6 첫 셔터
    //  1·2·3은 순서가 없고, 4·5는 2가, 6은 3·4·5가 먼저다. 첫 기억 뒤 레버 한 칸 → 두 번째 셔터 → 사진
    // 셔터는 카메라를 쥔 손의 검지 트리거다.
    public class CameraProto : MonoBehaviour
    {
        enum Phase { Repair, Memory1, WaitLever, Ready2, Memory2, Done }

        public event System.Action Finished; // 사진이 나온 뒤 (봉인 단계로)

        public Grabbable body;
        public FitSocket lensSeat, filmSeat;
        public TurnDial lensLock, focusRing, filmLever;
        public PeekWindow peek;
        public GameObject photo;
        public TextMeshPro board;

        [Header("완료 조건 (설계 문서의 [제안] 값)")]
        public float focusTarget = 70f;
        public float focusTolerance = 8f;
        public float focusHold = 0.5f;
        public float peekHold = 1f;
        [Tooltip("기억 영상 대신 기다리는 시간. 실제 길이는 40초·20초")]
        public float memoryStandIn = 3f;

        Phase phase = Phase.Repair;
        bool tested, lensDone, filmDone, focusDone, peekDone;
        float focusTime, peekTime, memoryTime, startTime;
        int counter;
        string damage = "";

        void Start()
        {
            startTime = Time.time;
            lensLock.enabled = false;
            focusRing.enabled = false;
            filmLever.enabled = false;
            if (photo != null) photo.SetActive(false);

            body.Grab.activated.AddListener(OnTrigger);
            lensSeat.Fitted += OnLensFitted;
            lensSeat.ForceDamaged += OnLensForced;
            filmSeat.Fitted += OnFilmFitted;
            lensLock.ReachedMax += OnLensLocked;
            focusRing.OverTurned += OnFocusOver;
            filmLever.ReachedMax += OnLever;
            filmLever.OverTurned += OnLeverOver;
        }

        void OnDestroy()
        {
            if (body != null && body.Grab != null) body.Grab.activated.RemoveListener(OnTrigger);
            if (lensSeat != null) { lensSeat.Fitted -= OnLensFitted; lensSeat.ForceDamaged -= OnLensForced; }
            if (filmSeat != null) filmSeat.Fitted -= OnFilmFitted;
            if (lensLock != null) lensLock.ReachedMax -= OnLensLocked;
            if (focusRing != null) focusRing.OverTurned -= OnFocusOver;
            if (filmLever != null) { filmLever.ReachedMax -= OnLever; filmLever.OverTurned -= OnLeverOver; }
        }

        void OnLensFitted(FitSocket s, Grabbable g) { Sound(SfxKey.Fit); lensLock.enabled = true; }
        void OnFilmFitted(FitSocket s, Grabbable g) { Sound(SfxKey.Insert); filmLever.enabled = true; }

        void OnLensLocked(TurnDial d)
        {
            Haptics.Play(d.Hand, Haptics.StepDone);
            lensLock.enabled = false;
            focusRing.enabled = true;
            lensDone = true;
            tested = true; // 먼저 끝낸 단계가 있으면 셔터 시험은 한 것으로 본다
            StepDone("렌즈");
        }

        void OnLever(TurnDial d)
        {
            if (phase == Phase.Repair && !filmDone)
            {
                filmDone = true;
                tested = true;
                counter++;
                Haptics.Play(d.Hand, Haptics.StepDone);
                StepDone("필름");
            }
            else if (phase == Phase.WaitLever)
            {
                phase = Phase.Ready2;
                counter++;
                Haptics.Play(d.Hand, Haptics.StepDone);
                StepDone("레버 한 칸 (두 번째 촬영 준비)");
            }
        }

        void OnTrigger(ActivateEventArgs args)
        {
            var hand = args.interactorObject.transform;
            if (phase == Phase.Repair)
            {
                if (filmDone && focusDone && peekDone) { Shoot(hand, Phase.Memory1, "첫 셔터"); return; }
                // 조건이 갖춰지기 전에는 반쯤 걸린 소리만 난다
                Sound(SfxKey.WrongCloth);
                Haptics.Play(hand, Haptics.Wrong);
                if (!tested) { tested = true; StepDone("셔터 시험"); }
            }
            else if (phase == Phase.Ready2) Shoot(hand, Phase.Memory2, "두 번째 셔터");
            else if (phase == Phase.WaitLever) { Sound(SfxKey.WrongCloth); Haptics.Play(hand, Haptics.Wrong); }
        }

        void Shoot(Transform hand, Phase next, string label)
        {
            phase = next;
            memoryTime = memoryStandIn;
            Sound(SfxKey.RepairDone);
            Haptics.Play(hand, Haptics.RepairDone);
            Debug.Log($"[카메라 시험] {label} ({Time.time - startTime:0}초)");
        }

        void OnLensForced(FitSocket s, Grabbable g, string reason) { Damage("렌즈에 흠"); }
        void OnFocusOver(TurnDial d) { Haptics.Play(d.Hand, Haptics.Damage); Damage("초점 링이 헐거워짐"); }
        void OnLeverOver(TurnDial d) { Haptics.Play(d.Hand, Haptics.Damage); Damage("필름이 찢어짐"); }

        void Damage(string what)
        {
            if (damage.Contains(what)) return;
            damage += (damage.Length > 0 ? ", " : "") + what;
            Sound(SfxKey.Crack);
            Debug.Log($"[카메라 시험] 억지 손상: {what}");
        }

        void Update()
        {
            float error = focusDone ? 0f : focusRing.Angle - focusTarget;
            bool canLook = lensDone && body.IsHeld && (phase == Phase.Repair || phase == Phase.Ready2);
            peek.Tick(canLook, error);

            if (phase == Phase.Repair && peek.IsPeeking)
            {
                if (!peekDone && (peekTime += Time.deltaTime) >= peekHold) { peekDone = true; StepDone("뷰파인더"); }
                if (!focusDone)
                {
                    focusTime = Mathf.Abs(error) <= focusTolerance ? focusTime + Time.deltaTime : 0f;
                    if (focusTime >= focusHold) FinishFocus();
                }
            }
            else { peekTime = 0f; focusTime = 0f; }

            if (phase == Phase.Memory1 || phase == Phase.Memory2)
            {
                memoryTime -= Time.deltaTime;
                if (memoryTime <= 0f)
                {
                    if (phase == Phase.Memory1) phase = Phase.WaitLever;
                    else
                    {
                        phase = Phase.Done;
                        if (photo != null) photo.SetActive(true);
                        Debug.Log($"[카메라 시험] 끝 ({Time.time - startTime:0}초), 손상: {(damage.Length > 0 ? damage : "없음")}");
                        Finished?.Invoke();
                    }
                }
            }

#if UNITY_EDITOR
            // 헤드셋 없이 흐름만 볼 때: N = 다음 단계
            if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame) DebugNext();
#endif
            UpdateBoard();
        }

        void FinishFocus()
        {
            focusDone = true;
            if (focusRing.Hand != null) Haptics.Play(focusRing.Hand, Haptics.StepDone);
            focusRing.enabled = false; // 두 번째 촬영까지 초점을 유지한다
            StepDone("초점 링");
        }

#if UNITY_EDITOR
        void DebugNext()
        {
            if (phase == Phase.Repair)
            {
                if (!tested) { tested = true; StepDone("셔터 시험 (N)"); }
                else if (!lensDone) { lensSeat.active = false; lensLock.enabled = false; focusRing.enabled = true; lensDone = true; StepDone("렌즈 (N)"); }
                else if (!filmDone) { filmSeat.active = false; filmLever.enabled = true; filmDone = true; counter++; StepDone("필름 (N)"); }
                else if (!focusDone) FinishFocus();
                else if (!peekDone) { peekDone = true; StepDone("뷰파인더 (N)"); }
                else Shoot(null, Phase.Memory1, "첫 셔터 (N)");
            }
            else if (phase == Phase.WaitLever) { phase = Phase.Ready2; counter++; }
            else if (phase == Phase.Ready2) Shoot(null, Phase.Memory2, "두 번째 셔터 (N)");
        }
#endif

        void StepDone(string what)
        {
            Sound(SfxKey.StepDone);
            Debug.Log($"[카메라 시험] 완료: {what} ({Time.time - startTime:0}초)");
        }

        void Sound(SfxKey key) { Sfx.Play(key, body.transform.position); }

        void UpdateBoard()
        {
            if (board == null) return;
            string M(bool b) => b ? "[v]" : "[ ]";
            string now = phase switch
            {
                Phase.Repair => "수선 중",
                Phase.Memory1 => "기억 1 (영상 자리)",
                Phase.WaitLever => "필름 레버를 한 칸 감으세요",
                Phase.Ready2 => "두 번째 셔터를 누르세요",
                Phase.Memory2 => "기억 2 (영상 자리)",
                _ => "끝: 가족사진이 나옴"
            };
            board.text = $"{M(tested)} 1 셔터 시험\n{M(lensDone)} 2 렌즈  {(lensLock.enabled ? $"{lensLock.Angle:0} / {lensLock.maxAngle:0}도" : "")}\n"
                + $"{M(filmDone)} 3 필름  카운터 {counter}\n{M(focusDone)} 4 초점 링  {(focusRing.enabled ? $"{focusRing.Angle:0}도" : "")}\n"
                + $"{M(peekDone)} 5 뷰파인더  {(peek.IsPeeking ? "보는 중" : "")}\n{M(phase != Phase.Repair)} 6 첫 셔터\n{now}\n손상: {(damage.Length > 0 ? damage : "없음")}";
        }
    }
}
