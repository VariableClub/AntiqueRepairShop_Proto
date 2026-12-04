using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Dokkaebi
{
    // 경첩 뚜껑 잡아 올리기 (7주차 P0 프롤로그 '상자 열기', 12/5 작업 지침).
    //  - 도구 상자는 조금 열린 상태(startAngle)로 시작한다. 뚜껑을 잡고 위로 올리면 경첩(이 오브젝트의 로컬 X축)을 따라 돈다
    //  - 각도는 손 위치로만 정한다: 경첩 축에 수직인 평면에서 '잡은 순간의 손 방향 → 지금 손 방향' 각만큼 뚜껑이 따라 돈다.
    //    VR Template의 XRKnob은 손목 비틀기로도 돌아가서(손잡이 돌리기용) 뚜껑에는 맞지 않아 쓰지 않았다
    //  - openAngle을 넘기면 열린 것으로 보고, 손을 놓게 한 뒤 fullAngle까지 저절로 젖혀져 고정된다 (다시 닫지 않는다)
    //  - 물리(HingeJoint)를 쓰지 않는다: 작업대 높이를 앱 시작 때 옮기므로(SYS-01) 월드에 묶인 관절 기준점이 어긋나기 때문
    //  - 잡을 수 있는지는 allowGrab으로 켜고 끈다 (PrologueController가 상자 열기 단계에서만 켠다)
    //  충돌체는 자식(뚜껑 판·손잡이)의 것을 쓴다 (XRBaseInteractable 기본 동작)
    public class LidHinge : XRBaseInteractable
    {
        [Header("각도 (도, 경첩 로컬 X축. 양수 = 앞 가장자리가 위·뒤로 들림)")]
        [Tooltip("닫힌 뚜껑(0°)일 때 경첩의 로컬 회전")]
        public Vector3 closedEuler = Vector3.zero;
        [Tooltip("시작 각도 (조금 열린 상태)")]
        public float startAngle = 15f;
        [Tooltip("이 각도를 넘기면 열린 것으로 본다")]
        public float openAngle = 75f;
        [Tooltip("열린 뒤 젖혀져 머무는 각도 (뚜껑 안쪽 메모가 플레이어를 본다)")]
        public float fullAngle = 117f;
        [Tooltip("열린 뒤 fullAngle까지 젖혀지는 시간 (초)")]
        public float settleTime = 0.6f;
        [Tooltip("손이 경첩 축에서 이 거리(m)보다 가까우면 방향이 흔들리므로 각도를 바꾸지 않는다")]
        public float minHandRadius = 0.03f;

        [Header("상태")]
        [Tooltip("켜져 있을 때만 잡힌다")]
        public bool allowGrab;

        public float Angle { get; private set; }
        public bool Opened { get; private set; }
        public event Action<LidHinge> OnOpened;
        /// <summary>뚜껑을 잡을 때 (힌트 '만질 때 다시 보여 주기'용)</summary>
        public event Action<LidHinge> Grabbed;

        float grabHandAngle, grabLidAngle;
        bool grabValid;
        Coroutine settle;

        protected override void Awake()
        {
            base.Awake();
            SetAngle(startAngle);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            selectEntered.AddListener(OnGrab);
        }

        protected override void OnDisable()
        {
            selectEntered.RemoveListener(OnGrab);
            base.OnDisable();
        }

        public override bool IsSelectableBy(UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor interactor)
        {
            return allowGrab && !Opened && base.IsSelectableBy(interactor);
        }

        public override bool IsHoverableBy(UnityEngine.XR.Interaction.Toolkit.Interactors.IXRHoverInteractor interactor)
        {
            return allowGrab && !Opened && base.IsHoverableBy(interactor);
        }

        // 처음 상태로 (조금 열림, 닫히지 않은 채 잡을 수 없음)
        public void ResetLid()
        {
            if (settle != null) { StopCoroutine(settle); settle = null; }
            Opened = false;
            allowGrab = false;
            SetAngle(startAngle);
        }

        void SetAngle(float a)
        {
            Angle = a;
            transform.localRotation = Quaternion.Euler(closedEuler) * Quaternion.Euler(a, 0f, 0f);
        }

        // 경첩 축(월드)과 닫혔을 때 뚜껑이 뻗는 방향(월드, 경첩 → 앞 가장자리)
        Quaternion BaseWorld => (transform.parent != null ? transform.parent.rotation : Quaternion.identity) * Quaternion.Euler(closedEuler);

        bool TryHandAngle(Vector3 handPos, out float angle)
        {
            var bw = BaseWorld;
            Vector3 axis = bw * Vector3.right;
            Vector3 refDir = bw * Vector3.back;
            Vector3 v = Vector3.ProjectOnPlane(handPos - transform.position, axis);
            angle = 0f;
            if (v.magnitude < minHandRadius) return false;
            angle = Vector3.SignedAngle(refDir, v, axis);
            return true;
        }

        void OnGrab(SelectEnterEventArgs args)
        {
            var hand = args.interactorObject != null ? args.interactorObject.GetAttachTransform(this) : null;
            grabValid = hand != null && TryHandAngle(hand.position, out grabHandAngle);
            grabLidAngle = Angle;
            Grabbed?.Invoke(this);
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || !isSelected || Opened) return;

            var interactor = interactorsSelecting.Count > 0 ? interactorsSelecting[0] : null;
            var hand = interactor != null ? interactor.GetAttachTransform(this) : null;
            if (hand == null || !TryHandAngle(hand.position, out float now)) return;
            if (!grabValid) { grabHandAngle = now; grabLidAngle = Angle; grabValid = true; return; }

            float a = Mathf.Clamp(grabLidAngle + Mathf.DeltaAngle(grabHandAngle, now), 0f, fullAngle);
            SetAngle(a);
            if (a >= openAngle) Open(interactor.transform);
        }

        void Open(Transform hand)
        {
            if (Opened) return;
            Opened = true;
            allowGrab = false; // IsSelectableBy가 false가 되어 XRI가 다음 갱신에서 손을 놓게 한다
            if (hand != null) Haptics.Play(hand, Haptics.Fit);
            Debug.Log($"[상자 열기] {name}: 뚜껑 {Angle:0}° → 열림");
            settle = StartCoroutine(Settle());
            OnOpened?.Invoke(this);
        }

        IEnumerator Settle()
        {
            float from = Angle;
            for (float t = 0f; t < settleTime; t += Time.deltaTime)
            {
                SetAngle(Mathf.Lerp(from, fullAngle, Mathf.SmoothStep(0f, 1f, t / settleTime)));
                yield return null;
            }
            SetAngle(fullAngle);
            settle = null;
        }

        // 힌트 2단계 신호 (프롤로그 '상자 열기'): 뚜껑이 한 번 살짝 들썩였다 내려온다. 잡고 있거나 열린 뒤에는 하지 않는다
        public void Wiggle(float amount, float time = 0.5f)
        {
            if (Opened || isSelected || settle != null) return;
            StartCoroutine(WiggleRoutine(amount, time));
        }

        IEnumerator WiggleRoutine(float amount, float time)
        {
            float a0 = Angle;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                if (Opened || isSelected) yield break; // 그 사이 잡거나 열리면 손에 맡긴다
                SetAngle(a0 + amount * Mathf.Sin(t / time * Mathf.PI));
                yield return null;
            }
            if (!Opened && !isSelected) SetAngle(a0);
        }

        // 에디터 확인용: 잡지 않고 연다
        public void ForceOpen()
        {
            if (Opened) return;
            SetAngle(openAngle);
            Open(null);
        }
    }
}
