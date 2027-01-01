using UnityEngine;

namespace Dokkaebi
{
    // 들여다보기 (INP-06). 접안부를 눈에 대면 본체를 감추고 뷰파인더 장면을 보여 준다. 떼면 사라진다.
    //  - 방을 한 번 더 그리지 않고 준비한 장면을 앞에 띄운다 (카메라 구간 설계, 72fps)
    //  - 초점이 어긋난 만큼 의자 윤곽 두 개가 좌우로 벌어지고, 맞으면 하나로 겹친다. 정식 흐림 이미지가 오면 바꾼다
    public class PeekWindow : MonoBehaviour
    {
        [Tooltip("눈을 대는 곳. 앞(Z)이 보는 방향")]
        public Transform eyepiece;
        [Tooltip("뷰파인더로 볼 때만 켜는 장면")]
        public GameObject view;
        public Transform ghostLeft, ghostRight;
        [Tooltip("들여다보는 동안 감출 본체 모습")]
        public Renderer[] hideWhilePeeking;
        [Tooltip("접안부와 헤드셋 거리 (기획서 15cm)")]
        public float enterDistance = 0.15f;
        public float exitDistance = 0.18f;
        public float maxLookAngle = 35f;
        [Tooltip("초점이 1도 어긋날 때 윤곽 하나가 벌어지는 거리 (m)")]
        public float ghostPerDegree = 0.002f;

        public bool IsPeeking { get; private set; }

        Vector3 leftHome, rightHome;

        void Awake()
        {
            if (ghostLeft != null) leftHome = ghostLeft.localPosition;
            if (ghostRight != null) rightHome = ghostRight.localPosition;
            Show(false);
        }

        // canLook: 렌즈가 고정되어 상이 맺히는 상태에서 본체를 들고 있는지
        public void Tick(bool canLook, float focusError)
        {
            var cam = Camera.main;
            bool on = false;
            if (canLook && cam != null && eyepiece != null)
            {
                float dist = Vector3.Distance(cam.transform.position, eyepiece.position);
                float angle = Vector3.Angle(cam.transform.forward, eyepiece.forward);
                on = dist <= (IsPeeking ? exitDistance : enterDistance) && angle <= maxLookAngle;
            }
            if (on != IsPeeking) Show(on);
            if (!on) return;
            Vector3 gap = Vector3.right * (Mathf.Abs(focusError) * ghostPerDegree);
            if (ghostLeft != null) ghostLeft.localPosition = leftHome - gap;
            if (ghostRight != null) ghostRight.localPosition = rightHome + gap;
        }

        void Show(bool on)
        {
            IsPeeking = on;
            if (view != null) view.SetActive(on);
            if (hideWhilePeeking == null) return;
            foreach (var r in hideWhilePeeking) if (r != null) r.enabled = !on;
        }
    }
}
