using UnityEngine;

namespace Dokkaebi
{
    // 솜 상자. 상자 안에 솜 덩어리가 하나 놓여 있다 (Q-050·Q-178).
    //  - 한 번에 한 덩어리만 (12/5 실행 확인 '솜이 계속 증식하고 단계가 끝나도 늘어난 솜이 안 사라짐'):
    //    이전에는 덩어리를 상자에서 8cm만 꺼내도 새 덩어리를 만들어(최대 12개) 넣지 않은 솜이 작업대에 쌓였다.
    //    이제는 지금 덩어리를 배에 넣어야(InsertZone이 받아 숨기면) 다음 덩어리가 생긴다. 하나 넣으면 하나 생긴다.
    //    넣지 않고 작업대에 둔 덩어리는 그대로 하나뿐이고, 바닥 등 손이 닿지 않는 곳에 떨어지면 Grabbable이 상자 자리로 돌려놓는다
    //  - 솜은 3단계(넣기)에서만 잡힌다 (12/5, 단계 번호는 솜 넣는 자리의 step). 도입부·다른 단계에서는 보이기만 한다
    //  - 솜을 다 넣은 뒤 (12/2): 솜 넣는 자리(InsertZone, acceptKey "cotton")의 Count가 required에 닿으면 더 만들지 않고,
    //    남아 있는 덩어리도 숨긴다. 씬 연결은 바꾸지 않고 실행 때 찾아 캐시한다
    public class CottonBox : MonoBehaviour
    {
        [Tooltip("복제할 솜 덩어리 (꺼진 상태로 둔다)")]
        public Grabbable template;
        public Transform spawnPoint;
        [Tooltip("만들 수 있는 덩어리 수 상한 (안전장치. 하나 넣어야 하나 생기므로 보통 솜 넣는 자리의 required만큼)")]
        public int maxPieces = 12;

        Grabbable current;
        int made;
        InsertZone cottonZone;
        float nextZoneSearch;
        bool finished;

        // 12/9 저녁: 솜 상자째 도구 상자에 넣는다. 옮기는 동안 솜이 쏟아지지 않게, 솜 상자가 자리에 고정된 뒤에 솜을 만든다
        Grabbable holder;
        bool HolderMoving => holder != null && !holder.Locked;

        void Start()
        {
            holder = GetComponentInParent<Grabbable>();
            if (template != null) template.gameObject.SetActive(false);
            if (!HolderMoving) Spawn();
        }

        // 솜 넣는 자리 찾기 (acceptKey "cotton"). 곰 인형 세트가 꺼져 있어도 찾는다. 못 찾으면 1초마다 다시
        InsertZone CottonZone()
        {
            if (cottonZone != null || Time.time < nextZoneSearch) return cottonZone;
            nextZoneSearch = Time.time + 1f;
            foreach (var z in FindObjectsByType<InsertZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (z.acceptKey == "cotton") { cottonZone = z; break; }
            return cottonZone;
        }

        bool AllInserted
        {
            get { var z = CottonZone(); return z != null && z.Count >= z.required; }
        }

        // 지금 덩어리가 배에 들어갔는지 (InsertZone이 잠그고 숨긴다)
        bool CurrentGone => current == null || current.Locked || !current.gameObject.activeSelf;

        void Update()
        {
            if (finished || HolderMoving) return;
            if (AllInserted)
            {
                // 남은 덩어리를 숨긴다. 손에 들고 있으면 놓을 때까지 기다린다
                if (!CurrentGone)
                {
                    if (current.IsHeld) return;
                    current.gameObject.SetActive(false);
                }
                finished = true;
                Debug.Log($"[솜] 솜 {cottonZone.required}개를 다 넣어 상자를 닫음 (새 덩어리 만들지 않음, 남은 덩어리 숨김)");
                return;
            }
            // 하나 넣으면 하나 생긴다 (꺼내기만 해서는 생기지 않는다)
            if (CurrentGone) Spawn();
        }

        void Spawn()
        {
            if (template == null || spawnPoint == null || made >= maxPieces || AllInserted) { current = null; return; }
            var go = Instantiate(template.gameObject, spawnPoint.position, spawnPoint.rotation, transform.parent);
            go.name = $"솜 덩어리 {++made}";
            // 원본이 게임 시작 때 '정지' 상태(kinematic)로 잡혀 있었다면 복제본도 그 상태를 물려받아
            // 영원히 움직이지 않는다 (손으로 잡아도 따라오지 않음). 솜은 항상 물리로 움직이는 물건이다
            var rb = go.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = false;
            go.SetActive(true);
            current = go.GetComponent<Grabbable>();
            current.SetHome(spawnPoint.position, spawnPoint.rotation);
            var zone = CottonZone();
            current.onlyInRepairStep = zone != null ? zone.step : 3; // 솜 넣기 단계에서만 잡힌다 (ApplyGate가 적용)
            current.ApplyGate();
            Debug.Log($"[솜] {go.name} 생성 (kinematic={(rb != null && rb.isKinematic)}, 잡기 허용={(current.Grab != null && current.Grab.enabled)})");
        }
    }
}
