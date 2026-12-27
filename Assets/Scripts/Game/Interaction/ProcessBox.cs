using System;
using UnityEngine;

namespace Dokkaebi
{
    // 처리 상자 (PRC-01 반환 상자 · PRC-02 봉인함). 기획서 12/21 2.3·2.4.4.
    //  - 도깨비가 부탁을 마치면(S5) 상자에 빛이 들어온다
    //  - 물건을 쥐고 가까이 가면 뚜껑이 열리고, 안에 놓으면 닫히며 처리가 끝난다
    //  - 다른 곳에 놓으면 처리되지 않고 빛이 한 번 깜박인다
    //  - 놓임 판정은 새로 만들지 않고 PlaceZone(처리 자리)을 그대로 쓴다. 이 스크립트는 뚜껑과 빛만 맡는다
    //  - zone을 비우면 닫힌 채로 있는 상자 (첫째 밤의 봉인함)
    //  - 뚜껑·벽에는 충돌체를 두지 않는다: 쥔 물건이 물리로 따라오므로(Velocity Tracking) 벽에 걸리면 넣기 어렵다
    public class ProcessBox : MonoBehaviour, IReleaseReceiver
    {
        [Serializable]
        public class Lid
        {
            public Transform hinge;
            [Tooltip("다 열렸을 때 경첩의 로컬 회전 (닫힘 = 0)")]
            public Vector3 openEuler;
        }

        [Tooltip("이 상자가 받는 처리 자리. 비우면 닫힌 채로 둔다")]
        public PlaceZone zone;
        public Lid[] lids = new Lid[0];
        [Tooltip("거리를 재는 상자 입구. 비우면 이 오브젝트")]
        public Transform mouth;

        [Header("뚜껑 (시작값, Quest에서 조정)")]
        [Tooltip("쥔 물건이 입구에서 이 거리(m)보다 가까우면 열리기 시작")]
        public float openStart = 0.45f;
        [Tooltip("이 거리(m)면 다 열림")]
        public float openFull = 0.25f;
        [Tooltip("다 열리거나 닫히는 데 걸리는 시간 (초)")]
        public float moveTime = 0.6f;

        [Header("빛")]
        public Light guideLight;
        [Tooltip("잘못 놓았을 때 빛이 꺼졌다 켜지는 시간 (초)")]
        public float blinkTime = 0.35f;

        public float Openness { get; private set; }
        public bool Closed { get; private set; } // 물건을 받은 뒤 다 닫혔는지

        float blinkUntil = -1f;

        // 다른 자리가 모두 받지 않은 물건만 온다 (가장 낮은 우선순위)
        public int Priority => 0;

        void OnEnable()
        {
            ReleaseRouter.Register(this);
            if (zone != null) zone.Flashed += Blink;
            Apply();
        }

        void OnDisable()
        {
            ReleaseRouter.Unregister(this);
            if (zone != null) zone.Flashed -= Blink;
        }

        public bool TryReceive(Grabbable g)
        {
            // 상자 밖에 놓음: 물건은 그대로 두고 올바른 자리만 한 번 깜박인다
            if (zone != null && zone.active && g != null && g.key == zone.acceptKey) zone.FlashOutline();
            return false;
        }

        void Blink() { blinkUntil = Time.time + blinkTime; }

        void Update()
        {
            bool waiting = zone != null && zone.active;
            float target = 0f;
            if (waiting)
            {
                Vector3 at = mouth != null ? mouth.position : transform.position;
                foreach (var g in Grabbable.All)
                {
                    if (g == null || !g.IsHeld || g.key != zone.acceptKey) continue;
                    Vector3 c = g.Body != null ? g.Body.worldCenterOfMass : g.transform.position;
                    target = Mathf.Max(target, Mathf.InverseLerp(openStart, openFull, Vector3.Distance(c, at)));
                }
            }
            Openness = Mathf.MoveTowards(Openness, target, Time.deltaTime / Mathf.Max(0.05f, moveTime));
            Apply();

            if (guideLight != null) guideLight.enabled = waiting && Time.time >= blinkUntil;

            if (!Closed && zone != null && zone.Done && Openness <= 0f)
            {
                Closed = true;
                Sfx.Play(SfxKey.BoxClose, transform.position);
                Debug.Log($"[처리 상자] {name}: 닫힘");
            }
        }

        void Apply()
        {
            foreach (var l in lids)
                if (l != null && l.hinge != null)
                    l.hinge.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(l.openEuler), Mathf.SmoothStep(0f, 1f, Openness));
        }
    }
}
