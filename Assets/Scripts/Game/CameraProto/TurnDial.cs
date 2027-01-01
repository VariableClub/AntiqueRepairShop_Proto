using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Dokkaebi
{
    // 돌리기 (INP-05). 쥔 손의 비틀림만 재서 축 둘레 각도로 바꾼다. 렌즈 고정, 초점 링, 필름 레버가 같이 쓴다.
    //  - 물건 본체를 든 손이 움직여도 값이 변하지 않게, 손의 회전을 이 오브젝트의 부모(본체) 기준으로 잰다
    //  - 끝을 지나 overTurnLimit(90°)보다 더 돌리면 억지 손상을 한 번 알린다 (카메라 구간 설계 '억지 손상')
    //  - 각도·진동 값은 시작값이다. Quest에서 조정한다
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class TurnDial : MonoBehaviour
    {
        [Tooltip("돌림 축 (부모 기준 방향)")]
        public Vector3 axis = Vector3.forward;
        [Tooltip("함께 도는 모습. 부모가 이 다이얼의 부모와 같아야 한다")]
        public Transform visual;
        public float maxAngle = 120f;
        public float overTurnLimit = 90f;
        [Tooltip("손을 놓으면 0으로 돌아온다 (필름 레버)")]
        public bool returnOnRelease;
        [Tooltip("이만큼 돌 때마다 짧은 진동 (0이면 없음)")]
        public float detentAngle = 10f;

        public float Angle { get; private set; }
        public bool IsTurning => hand != null;
        public Transform Hand => hand;

        public event Action<TurnDial> ReachedMax;   // 한 번 쥔 동안 한 번만
        public event Action<TurnDial> OverTurned;   // 한 번 쥔 동안 한 번만

        XRSimpleInteractable grip;
        Transform hand;
        Quaternion lastHandRot;
        Quaternion visualBase;
        float raw;
        int lastDetent;
        bool maxSent, overSent;

        void Awake() { EnsureGrip(); }

        void EnsureGrip() { if (grip == null) grip = GetComponent<XRSimpleInteractable>(); }

        void OnEnable()
        {
            EnsureGrip();
            grip.enabled = true;
            grip.selectEntered.AddListener(OnGrip);
            grip.selectExited.AddListener(OnRelease);
            if (visual != null) visualBase = visual.localRotation;
            SetAngle(0f);
        }

        void OnDisable()
        {
            grip.selectEntered.RemoveListener(OnGrip);
            grip.selectExited.RemoveListener(OnRelease);
            grip.enabled = false;
            hand = null;
        }

        void OnGrip(SelectEnterEventArgs args)
        {
            hand = args.interactorObject.transform;
            lastHandRot = HandInParent();
            raw = Angle;
            maxSent = overSent = false;
        }

        void OnRelease(SelectExitEventArgs args)
        {
            hand = null;
            if (returnOnRelease) SetAngle(0f);
        }

        Quaternion HandInParent()
        {
            return transform.parent != null ? Quaternion.Inverse(transform.parent.rotation) * hand.rotation : hand.rotation;
        }

        void Update()
        {
            if (hand == null) return;
            Quaternion now = HandInParent();
            raw += TwistAngle(now * Quaternion.Inverse(lastHandRot), axis);
            lastHandRot = now;
            // 반대쪽 끝에서는 더 돌린 만큼 쌓이지 않게 해, 되돌리면 바로 반응한다
            raw = Mathf.Max(raw, 0f);
            SetAngle(Mathf.Min(raw, maxAngle));

            if (!maxSent && raw >= maxAngle) { maxSent = true; ReachedMax?.Invoke(this); }
            // ReachedMax를 받은 쪽이 이 다이얼을 껐을 수 있다
            if (hand == null) return;
            if (!overSent && raw > maxAngle + overTurnLimit) { overSent = true; OverTurned?.Invoke(this); }
        }

        void SetAngle(float value)
        {
            Angle = value;
            if (visual != null) visual.localRotation = Quaternion.AngleAxis(Angle, axis) * visualBase;
            int d = detentAngle > 0f ? Mathf.FloorToInt(Angle / detentAngle) : 0;
            if (d != lastDetent && hand != null) Haptics.Send(hand, 0.15f, 0.03f);
            lastDetent = d;
        }

        // 회전에서 축 둘레 성분만 뽑는다 (-180~180도)
        public static float TwistAngle(Quaternion q, Vector3 axis)
        {
            float along = Vector3.Dot(new Vector3(q.x, q.y, q.z), axis.normalized);
            return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(along, q.w) * Mathf.Rad2Deg);
        }
    }
}
