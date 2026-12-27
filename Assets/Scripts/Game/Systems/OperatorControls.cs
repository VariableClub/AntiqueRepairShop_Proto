using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Dokkaebi
{
    // 전시 운영 조작 (SAV-05 자동 초기화, SAV-06 진행자 초기화, OPS-01 작업대 높이 보정). 기획서 12/21 3.5 '전시 운영과 초기화', 기능명세서.
    //  - 양손 X·Y·A·B를 동시에 3초 → '처음 화면으로' 1초 → 타이틀. 저장은 남는다. 3초를 채우기 전에 하나라도 떼면 처음부터 다시 센다
    //  - 버튼 입력도 10cm 넘는 컨트롤러 움직임도 5분 동안 없으면 저장된 상태로 타이틀. 연출 중에는 세지 않는다
    //  - 왼손 썸스틱을 누른 채 위/아래 = 작업대 높이 +5cm/-5cm. 한 번 밀 때 한 번 (가운데로 돌아와야 다음)
    //  - 에디터 확인: T = 처음 화면으로, PageUp·PageDown = 높이
    // GameFlow가 실행 때 붙인다
    public class OperatorControls : MonoBehaviour
    {
        public GameFlow flow;
        public float resetHold = 3f;
        public float idleLimit = 300f;
        [Tooltip("이만큼(m) 넘게 움직이면 조작으로 본다")]
        public float idleMove = 0.1f;
        public float heightStep = 0.05f;

        InputAction[] resetButtons;
        InputAction anyButton, stick, stickClick;
        InputAction[] handPos;
        readonly Vector3[] lastPos = new Vector3[2];
        float held, idle;
        bool resetFired, stickReady = true;

        void Awake()
        {
            const string L = "<XRController>{LeftHand}/", R = "<XRController>{RightHand}/";
            resetButtons = new[]
            {
                new InputAction("진행자 X", InputActionType.Button, L + "{PrimaryButton}"),
                new InputAction("진행자 Y", InputActionType.Button, L + "{SecondaryButton}"),
                new InputAction("진행자 A", InputActionType.Button, R + "{PrimaryButton}"),
                new InputAction("진행자 B", InputActionType.Button, R + "{SecondaryButton}"),
            };
            anyButton = new InputAction("아무 버튼", InputActionType.PassThrough);
            foreach (var h in new[] { L, R })
                foreach (var b in new[] { "{PrimaryButton}", "{SecondaryButton}", "{GripButton}", "{TriggerButton}", "{Primary2DAxisClick}" })
                    anyButton.AddBinding(h + b);
            anyButton.performed += OnAnyButton;
            stick = new InputAction("작업대 높이", InputActionType.Value, L + "{Primary2DAxis}");
            stickClick = new InputAction("작업대 높이 누르기", InputActionType.Button, L + "{Primary2DAxisClick}");
            handPos = new[]
            {
                new InputAction("왼손 위치", InputActionType.Value, L + "devicePosition"),
                new InputAction("오른손 위치", InputActionType.Value, R + "devicePosition"),
            };
        }

        System.Collections.Generic.IEnumerable<InputAction> All()
        {
            foreach (var a in resetButtons) yield return a;
            yield return anyButton; yield return stick; yield return stickClick;
            foreach (var a in handPos) yield return a;
        }

        void OnEnable() { foreach (var a in All()) a.Enable(); }
        void OnDisable() { foreach (var a in All()) a.Disable(); }
        void OnDestroy() { anyButton.performed -= OnAnyButton; foreach (var a in All()) a.Dispose(); }

        void OnAnyButton(InputAction.CallbackContext _) { idle = 0f; }

        // 플레이어의 조작을 기다리는 상태에서만 무조작 시간을 센다 (그 밖은 연출 중)
        static bool WaitsForPlayer(NightState s) => s == NightState.Intro || s == NightState.S2_Repair || s == NightState.S5_Process
                                                    || s == NightState.S5_Memo || s == NightState.Done;

        void Update()
        {
            if (flow == null || flow.InTitle || flow.Leaving) { held = idle = 0f; return; }

            // ---- 진행자 초기화 ----
            bool all = true;
            foreach (var a in resetButtons) all &= a.IsPressed();
            held = all ? held + Time.unscaledDeltaTime : 0f;
            if (!all) resetFired = false;
            if (held >= resetHold && !resetFired)
            {
                resetFired = true;
                GameEvents.RaiseOperatorReset();
                flow.ReturnToTitle("진행자 초기화", true);
                return;
            }

            // ---- 작업대 높이 ----
            float y = stick.ReadValue<Vector2>().y;
            if (Mathf.Abs(y) < 0.3f) stickReady = true;
            else if (stickReady && stickClick.IsPressed() && Mathf.Abs(y) > 0.6f)
            {
                stickReady = false;
                flow.NudgeTableHeight(Mathf.Sign(y) * heightStep);
            }

            // ---- 무조작 ----
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = handPos[i].ReadValue<Vector3>();
                if ((p - lastPos[i]).magnitude > idleMove) { lastPos[i] = p; idle = 0f; }
            }
            if (!WaitsForPlayer(flow.State)) idle = 0f;
            else if (XRSettings.isDeviceActive) idle += Time.unscaledDeltaTime; // 에디터에서 헤드셋 없이 볼 때는 세지 않는다
            if (idle >= idleLimit)
            {
                flow.ReturnToTitle($"{idleLimit / 60f:0.#}분 동안 조작 없음", false);
                return;
            }

#if UNITY_EDITOR
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.tKey.wasPressedThisFrame) flow.ReturnToTitle("확인용 T 키", true);
            else if (kb.pageUpKey.wasPressedThisFrame) flow.NudgeTableHeight(heightStep);
            else if (kb.pageDownKey.wasPressedThisFrame) flow.NudgeTableHeight(-heightStep);
#endif
        }
    }
}
