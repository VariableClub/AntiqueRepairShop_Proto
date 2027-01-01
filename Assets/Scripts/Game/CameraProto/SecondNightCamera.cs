using System.Collections;
using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace Dokkaebi
{
    // 둘째 밤에 카메라 프로토타입을 잇는다: 종이 울린 뒤 카메라가 나타남 → 수선·두 번의 셔터·사진 → 왼쪽 봉인함에 빛 → 넣으면 끝.
    //  - GameFlow는 둘째 밤에서 Done 상태로 멈춘다. 그 상태 이벤트만 듣고 시작하므로 첫째 밤 흐름과 이어하기는 그대로다
    //  - 도깨비 등장·대사(CAM_001~011)·기억 영상·저장은 아직 없다 (계획 2)
    public class SecondNightCamera : MonoBehaviour
    {
        public CameraProto proto;
        [Tooltip("왼쪽 봉인함의 처리 자리")]
        public PlaceZone sealZone;
        [Tooltip("종이 울린 뒤 카메라가 나타나기까지 (초)")]
        public float appearDelay = 1.5f;
        [Tooltip("사진이 나온 뒤 봉인함에 빛이 들어오기까지 (초, 설계 문서의 [제안] 값)")]
        public float sealDelay = 8f;

        bool started;

        void OnEnable()
        {
            GameEvents.StateChanged += OnState;
            if (proto != null) proto.Finished += OnFinished;
            if (sealZone != null) sealZone.Placed += OnSealed;
        }

        void OnDisable()
        {
            GameEvents.StateChanged -= OnState;
            if (proto != null) proto.Finished -= OnFinished;
            if (sealZone != null) sealZone.Placed -= OnSealed;
        }

        void OnState(NightState s)
        {
            if (s != NightState.Done || started || proto == null) return;
            started = true;
            StartCoroutine(Begin());
        }

        IEnumerator Begin()
        {
            yield return new WaitForSeconds(appearDelay);
            proto.gameObject.SetActive(true);
            Sfx.Play(SfxKey.Appear, proto.body.transform.position);
            Debug.Log("[둘째 밤] 카메라 프로토타입 시작");
        }

        void OnFinished() { StartCoroutine(AskSeal()); }

        IEnumerator AskSeal()
        {
            yield return new WaitForSeconds(sealDelay);
            if (sealZone == null) yield break;
            sealZone.SetActive(true);
            Debug.Log("[둘째 밤] 왼쪽 봉인함에 빛 → 카메라를 넣으면 끝");
        }

        void OnSealed(PlaceZone zone, Grabbable g)
        {
            Sfx.Play(SfxKey.Place, zone.transform.position);
            Debug.Log("[둘째 밤] 카메라 봉인. 여기까지 (셋째 밤은 아직 없음)");
        }

#if UNITY_EDITOR
        // 헤드셋 없이 볼 때: 봉인함에 빛이 들어온 뒤 N = 넣기
        void Update()
        {
            if (sealZone != null && sealZone.active && Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
                sealZone.Place(proto.body);
        }
#endif
    }
}
