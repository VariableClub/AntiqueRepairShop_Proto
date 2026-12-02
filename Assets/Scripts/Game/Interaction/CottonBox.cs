using UnityEngine;

namespace Dokkaebi
{
    // 솜 상자. 상자 안에 솜 덩어리가 늘 하나 놓여 있고, 꺼내 가면 새 덩어리가 생긴다 (Q-050·Q-178 '꺼낼 때마다 새 덩어리').
    //  - 솜을 다 넣은 뒤 (12/2): 솜 넣는 자리(InsertZone, acceptKey "cotton")의 Count가 required에 닿으면 더 만들지 않고,
    //    상자에 남아 있는 덩어리도 숨긴다 (3단계가 끝났는데 솜을 계속 집을 수 있던 문제). 씬 연결은 바꾸지 않고 실행 때 찾아 캐시한다
    public class CottonBox : MonoBehaviour
    {
        [Tooltip("복제할 솜 덩어리 (꺼진 상태로 둔다)")]
        public Grabbable template;
        public Transform spawnPoint;
        [Tooltip("상자에서 이만큼 멀어지면 새 덩어리를 만든다")]
        public float leaveDistance = 0.08f;
        public int maxPieces = 12;

        Grabbable current;
        int made;
        InsertZone cottonZone;
        float nextZoneSearch;
        bool finished;

        void Start()
        {
            if (template != null) template.gameObject.SetActive(false);
            Spawn();
        }

        // 솜 넣는 자리 찾기 (acceptKey "cotton"). 못 찾으면 1초마다 다시
        InsertZone CottonZone()
        {
            if (cottonZone != null || Time.time < nextZoneSearch) return cottonZone;
            nextZoneSearch = Time.time + 1f;
            foreach (var z in FindObjectsByType<InsertZone>(FindObjectsSortMode.None))
                if (z.acceptKey == "cotton") { cottonZone = z; break; }
            return cottonZone;
        }

        bool AllInserted
        {
            get { var z = CottonZone(); return z != null && z.Count >= z.required; }
        }

        void Update()
        {
            if (finished) return;
            if (AllInserted)
            {
                // 상자에 남은 덩어리를 숨긴다. 손에 들고 있으면 놓을 때까지 기다린다
                if (current != null && current.gameObject.activeInHierarchy)
                {
                    if (current.IsHeld) return;
                    current.gameObject.SetActive(false);
                }
                finished = true;
                Debug.Log($"[솜] 솜 {cottonZone.required}개를 다 넣어 상자를 닫음 (새 덩어리 만들지 않음, 남은 덩어리 숨김)");
                return;
            }
            if (current == null || !current.gameObject.activeInHierarchy)
            {
                Spawn();
                return;
            }
            if (Vector3.Distance(current.transform.position, spawnPoint.position) > leaveDistance) Spawn();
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
            current.ApplyGate();
            Debug.Log($"[솜] {go.name} 생성 (kinematic={(rb != null && rb.isKinematic)}, 잡기 허용={(current.Grab != null && current.Grab.enabled)})");
        }
    }
}
