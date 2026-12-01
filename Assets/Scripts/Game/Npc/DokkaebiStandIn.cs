using System.Collections;
using UnityEngine;

namespace Dokkaebi
{
    // 도깨비 임시 연출 (NPC-01 등장, NPC-02 도깨비 ↔ 물건 변신, NPC-04 고유음 자리). 기획서 10장, 대본, 17장.
    //  - 등장: 출입문 종소리 뒤 빛·연기와 함께 작업대 너머에 나타난다 (1.5초)
    //  - 변신: 대사가 끝나면 빛·연기와 모델 교체로 물건이 되어 작업대에 놓인다 / 기억 뒤 다시 도깨비로 (1.5초)
    //  - 고유음: 대사 글자가 뜨는 동안 물건을 닮은 소리 (곰 인형은 천이 스치는 소리). 5주차부터 DialogueDisplay가 낸다(NPC-04, 강민우).
    //    StartVoice·StopVoice는 GameFlow에서 더 부르지 않는다 (같은 소리가 두 번 겹치지 않게). 나중에 지워도 된다
    //  효과·모델·idle은 신주연 확정본(11/20, NPC-03은 11/27 Animator 연결)으로 바꾼다. 지금은 모델(없으면 기둥)을 키우고 줄인다.
    //  - idle·인사 (NPC-03, WBS 6주차 강민우 5번 Animator 연결 / 대본 v1.2 9장 '도깨비 기본 애니메이션은 Idle, Bow 2종'):
    //    빌더가 도깨비 FBX의 Idle·Bow 클립으로 Animator Controller를 만들어 animator에 넣는다.
    //    클립이 없으면(11/30 리깅본에는 클립 없음) 정지 모델로 두고, 인사는 모델 전체를 앞으로 살짝 기울였다 세우는 임시 동작으로 대신한다.
    //    대본 SCENE 09: BEAR_002 "고마워." 다음 Bow, Bow가 끝나면 마지막 줄 (GameFlow가 Bow를 부른다)
    public class DokkaebiStandIn : MonoBehaviour
    {
        [Tooltip("도깨비 모습 (도깨비 베이스 모델 또는 임시 기둥)")]
        public Transform visual;
        public PuffEffect puff;
        [Tooltip("연기가 피어오르는 높이 (도깨비 가슴께)")]
        public Transform puffPoint;
        public AudioSource voice;
        public float appearTime = 1.5f;
        public float transformTime = 1.5f;

        [Header("idle·인사 (NPC-03)")]
        [Tooltip("도깨비 모델의 Animator. Controller가 없으면 정지 모델 + 임시 인사")]
        public Animator animator;
        public string idleState = "Idle";
        public string bowState = "Bow";
        [Tooltip("인사 길이 (초). Bow 클립이 있으면 클립 길이를 쓴다")]
        public float bowTime = 1.6f;
        [Tooltip("임시 인사(클립 없을 때)에서 앞으로 기울이는 각도 (도)")]
        public float fallbackBowAngle = 12f;

        Vector3 baseScale = Vector3.one;

        void Awake()
        {
            if (visual != null) baseScale = visual.localScale;
            if (voice != null) { voice.loop = true; voice.playOnAwake = false; voice.spatialBlend = 1f; }
        }

        Vector3 PuffAt => puffPoint != null ? puffPoint.position : transform.position + Vector3.up * 1.1f;

        public IEnumerator Appear()
        {
            AlphaLog.BeginSection("도깨비 등장");
            gameObject.SetActive(true);
            Sfx.Play(SfxKey.Appear, PuffAt);
            if (puff != null) puff.Play(PuffAt);
            PlayIdle();
            yield return Scale(0f, 1f, appearTime);
            AlphaLog.EndSection();
            Debug.Log("[도깨비] 등장 (빛·연기, 임시 연출)");
        }

        // 도깨비 → 물건: 연기가 가장 짙을 때 물건이 나타난다
        public IEnumerator BecomeItem(GameObject item)
        {
            AlphaLog.BeginSection("도깨비 변신");
            Sfx.Play(SfxKey.Transform, PuffAt);
            if (puff != null) puff.Play(PuffAt);
            yield return Scale(1f, 0f, transformTime * 0.4f);
            if (item != null) item.SetActive(true);
            gameObject.SetActive(false);
            yield return new WaitForSeconds(transformTime * 0.6f);
            AlphaLog.EndSection();
            Debug.Log("[도깨비] 물건으로 변신 (임시 연출)");
        }

        // 물건 → 도깨비 (기억 뒤 다시 나타나기)
        public IEnumerator BecomeDokkaebi(GameObject item)
        {
            AlphaLog.BeginSection("도깨비 변신");
            Sfx.Play(SfxKey.Transform, PuffAt);
            if (puff != null) puff.Play(item != null ? item.transform.position : PuffAt);
            yield return new WaitForSeconds(transformTime * 0.3f);
            if (item != null) item.SetActive(false);
            gameObject.SetActive(true);
            PlayIdle();
            yield return Scale(0f, 1f, transformTime * 0.7f);
            AlphaLog.EndSection();
            Debug.Log("[도깨비] 다시 도깨비 모습으로 (임시 연출)");
        }

        bool HasController => animator != null && animator.runtimeAnimatorController != null;

        bool HasState(string state) => HasController && animator.HasState(0, Animator.StringToHash(state));

        // 다시 켜질 때(등장·재등장) idle부터. Controller가 없으면 아무것도 하지 않는다 (정지 모델)
        void PlayIdle()
        {
            if (HasState(idleState)) animator.Play(idleState, 0, 0f);
        }

        // 인사 (대본 v1.2 SCENE 09 Bow). Bow 클립이 있으면 재생 후 idle로, 없으면 모델을 앞으로 기울였다 세운다
        public IEnumerator Bow()
        {
            Debug.Log($"[Bow 확인] Animator: {animator != null}");
            if (animator != null)
            {
                Debug.Log($"[Bow 확인] Controller: {animator.runtimeAnimatorController != null}");
                Debug.Log($"[Bow 확인] Bow State: {bowState}");
                Debug.Log($"[Bow 확인] Animator 초기화: {animator.isInitialized}");
                Debug.Log($"[Bow 확인] Bow 상태 존재: {animator.HasState(0, Animator.StringToHash("Bow"))}");
                Debug.Log($"[Bow 확인] 전체 경로 상태 존재: {animator.HasState(0, Animator.StringToHash("Base Layer.Bow"))}");
                Debug.Log($"[Bow 확인] 연결된 오브젝트: {animator.gameObject.name}");
                Debug.Log($"[Bow 확인] 연결된 Controller: {animator.runtimeAnimatorController?.name}");

            }

            if (HasController && animator.isInitialized)
            {
                animator.ResetTrigger("BowTrigger");
                animator.SetTrigger("BowTrigger");

                yield return new WaitForSeconds(bowTime);

                Debug.Log("[도깨비] BowTrigger 실행");
                yield break;
            }
            if (visual == null) { yield return new WaitForSeconds(bowTime); yield break; }
            // 임시 인사: 발을 축으로 앞(플레이어 쪽, 로컬 +z)으로 기울였다가 세운다. 숙이는 데 40%, 머무는 데 20%, 세우는 데 40%
            Quaternion r0 = visual.localRotation;
            Quaternion r1 = r0 * Quaternion.Euler(fallbackBowAngle, 0f, 0f);
            float down = bowTime * 0.4f, hold = bowTime * 0.2f;
            for (float t = 0f; t < down; t += Time.deltaTime) { visual.localRotation = Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, t / down)); yield return null; }
            visual.localRotation = r1;
            yield return new WaitForSeconds(hold);
            for (float t = 0f; t < down; t += Time.deltaTime) { visual.localRotation = Quaternion.Slerp(r1, r0, Mathf.SmoothStep(0f, 1f, t / down)); yield return null; }
            visual.localRotation = r0;
            Debug.Log("[도깨비] 인사 (임시: Bow 클립 없음, 모델 기울이기)");
        }

        public void StartVoice() { if (voice != null && voice.clip != null && !voice.isPlaying) voice.Play(); }
        public void StopVoice() { if (voice != null) voice.Stop(); }

        IEnumerator Scale(float from, float to, float time)
        {
            if (visual == null) { yield return new WaitForSeconds(time); yield break; }
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(from, to, t / time);
                visual.localScale = baseScale * Mathf.Max(0.001f, k);
                yield return null;
            }
            visual.localScale = baseScale * Mathf.Max(0.001f, to);
        }
    }
}
