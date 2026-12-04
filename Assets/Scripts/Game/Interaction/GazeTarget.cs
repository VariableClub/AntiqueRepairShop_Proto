using System;
using UnityEngine;

namespace Dokkaebi
{
    // 시선 판정 (INP-07). 머리 정면과 물체 방향 사이가 15° 이내인 시간이 2초 쌓이면 확인.
    //  - 0.3초 이내로 잠깐 벗어난 것은 무시하고, 그보다 길면 처음부터 (Q-060, Q-173)
    //  - 레이 판정 (7주차 P0 '문 보기', 12/5 작업 지침): useRay를 켜면 각도 대신 카메라 정면 레이가 이 오브젝트(자식 포함)의
    //    충돌체에 처음 닿는지로 본다. dwell을 0으로 두면 닿는 순간 바로 확인 (지속 응시 없음)
    public class GazeTarget : MonoBehaviour
    {
        public float angle = 15f;
        public float dwell = 2f;
        public float grace = 0.3f;
        public float maxDistance = 2.5f;
        public bool active;

        [Header("레이 판정 (7주차 문 보기)")]
        [Tooltip("켜면 시선 각도 대신 카메라 정면 레이가 이 오브젝트(자식 포함)의 충돌체에 닿는지로 판정")]
        public bool useRay;
        [Tooltip("레이가 맞힐 수 있는 레이어")]
        public LayerMask rayMask = ~0;

        public float Progress => Mathf.Clamp01(looked / dwell);
        public bool Confirmed { get; private set; }
        public event Action OnConfirmed;

        float looked, away;

        public void Activate() { active = true; Confirmed = false; looked = away = 0f; }

        void Update()
        {
            if (!active || Confirmed) return;
            var cam = Camera.main;
            if (cam == null) return;

            bool looking = useRay ? RayHits(cam.transform) : AngleHits(cam.transform);
            if (looking) { looked += Time.deltaTime; away = 0f; }
            else
            {
                away += Time.deltaTime;
                if (away > grace) looked = 0f;
            }

            // 바라보는 동안에만 확정한다 (dwell 0일 때 보지 않아도 확정되지 않게. dwell > 0이면 이전과 같다)
            if (looking && looked >= dwell)
            {
                Confirmed = true;
                active = false;
                Debug.Log($"[시선] {name}: {dwell}초 확인");
                OnConfirmed?.Invoke();
            }
        }

        bool AngleHits(Transform cam)
        {
            Vector3 to = transform.position - cam.position;
            return to.magnitude <= maxDistance && Vector3.Angle(cam.forward, to) <= angle;
        }

        // 카메라 정면 레이가 처음 맞힌 충돌체가 이 오브젝트이거나 그 자식인지 (트리거는 무시)
        bool RayHits(Transform cam)
        {
            if (!Physics.Raycast(cam.position, cam.forward, out var hit, maxDistance, rayMask, QueryTriggerInteraction.Ignore)) return false;
            var t = hit.collider.transform; // hit.transform은 리지드바디가 있으면 그쪽을 준다
            return t == transform || t.IsChildOf(transform);
        }

        // 에디터 확인용: 시선 누적값을 건드리지 않고 바로 확정한다.
        // (looked만 채우면 Update가 "벗어남 0.3초 초과"로 0으로 되돌려 확정되지 않는다)
        public void ForceConfirm()
        {
            if (Confirmed) return;
            Confirmed = true;
            active = false;
            Debug.Log($"[시선] {name}: 확인용 강제 확정");
            OnConfirmed?.Invoke();
        }
    }
}
