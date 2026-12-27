using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dokkaebi
{
    // 조작 피드백 소리 (REP-01 부품 결합, REP-02 틀린 조작, REP-03 억지 경고, REP-04 억지 손상, SND-01).
    // 이벤트 버스(GameEvents)만 듣고, 판정 스크립트는 소리를 모른다 (21-2 '받는 시스템: 효과음·햅틱').
    // 진동은 판정 스크립트가 쥔 손에 바로 보낸다 (Haptics 패턴 표). 같은 결과에는 같은 소리·진동을 함께 낸다(18장).
    public class FeedbackAudio : MonoBehaviour
    {
        [Serializable]
        public class ItemSpot
        {
            public string itemId;
            [Tooltip("소리가 나는 곳 (물건 본체)")]
            public Transform where;
            [Tooltip("억지 손상 소리 등 물건별 값")]
            public AntiqueData data;
            [Tooltip("틀린 조작 소리: 곰 인형은 둔탁한 클릭, 거울은 낮은 유리음 (11장)")]
            public SfxKey wrongSound = SfxKey.WrongCloth;
        }

        public List<ItemSpot> items = new List<ItemSpot>();
        [Tooltip("억지 경고 삐걱 소리의 최대 크기")]
        [Range(0f, 1f)] public float creakMaxVolume = 0.9f;
        [Tooltip("경고가 끊기고 이만큼 지나면 삐걱 소리가 줄어든다 (초)")]
        public float creakRelease = 0.15f;

        AudioSource creak;
        float creakTarget, lastWarnTime = -10f;

        void Start()
        {
            if (Sfx.Instance != null) creak = Sfx.Instance.MakeLoop(SfxKey.Creak, transform);
        }

        void OnEnable()
        {
            GameEvents.PartFitted += OnFitted;
            GameEvents.WrongOperation += OnWrong;
            GameEvents.ForceWarning += OnWarning;
            GameEvents.ForceDamaged += OnDamaged;
            GameEvents.StepCompleted += OnStep;
            GameEvents.WrongProcessPlace += OnWrongPlace;
            GameEvents.ProcessCompleted += OnProcessed;
            GameEvents.MemoryTriggered += OnMemory;
        }

        void OnDisable()
        {
            GameEvents.PartFitted -= OnFitted;
            GameEvents.WrongOperation -= OnWrong;
            GameEvents.ForceWarning -= OnWarning;
            GameEvents.ForceDamaged -= OnDamaged;
            GameEvents.StepCompleted -= OnStep;
            GameEvents.WrongProcessPlace -= OnWrongPlace;
            GameEvents.ProcessCompleted -= OnProcessed;
            GameEvents.MemoryTriggered -= OnMemory;
        }

        ItemSpot Spot(string item)
        {
            foreach (var s in items) if (s != null && s.itemId == item) return s;
            return null;
        }

        Vector3 Where(string item)
        {
            var s = Spot(item);
            if (s != null && s.where != null) return s.where.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position + cam.transform.forward * 0.5f : Vector3.zero;
        }

        [Tooltip("단계 완료 소리를 부품 결합 소리(탕)보다 이만큼 늦춰 겹치지 않게 (초, 12/9)")]
        public float stepDoneDelay = 0.5f;

        float lastMemoryTime = -10f;
        string lastMemoryItem;

        // 기획서 12/21 2.5: 재질에 맞는 소리로 나눈다 (솜 = 천 스치는 소리, 눈 단추 = 딸깍, 바느질 = 실 당기는 소리). 이전 12/9 '탕' 하나를 대신한다
        void OnFitted(string item, string key)
        {
            bool stitch = key != null && (key.StartsWith("stitch") || key.StartsWith("hole"));
            if (item == "intro") { Sfx.Play(SfxKey.ToolPlace, Where(item)); return; } // 12/9 저녁: 도구 상자에 넣는 소리는 '툭'
            Sfx.Play(stitch ? SfxKey.StitchPull : key == "cotton" ? SfxKey.InsertCotton : key == "button" ? SfxKey.InsertButton : SfxKey.Fit, Where(item));
        }

        void OnWrong(string item, int step)
        {
            if (item == "intro") return; // 12/9 저녁: 도구 상자 홈을 틀리면 소리 대신 맞는 홈과 그 도구가 반짝인다 (IntroController)
            var s = Spot(item);
            Sfx.Play(s != null ? s.wrongSound : SfxKey.WrongCloth, Where(item));
        }

        void OnStep(string item, int step)
        {
            if (item == "intro") return;
            if (item == "bear" && step == 5) return; // 바느질만 마쳤을 때는 별도 완료음이 없다 (기획서 12/21 2.5 '전체 수선 완료')
            StartCoroutine(PlayLater(SfxKey.StepDone, Where(item), 0.6f, stepDoneDelay, item)); // 같은 순간의 탕·꺼냄 소리와 겹치지 않게
        }

        // 마지막 단계(바느질)가 끝나면 GameFlow가 같은 프레임에 수선 완료음을 낸다 → 단계 완료음은 건너뛴다 (12/9 소리 기록 82.49초: 6~7개 동시)
        void OnMemory(string item) { lastMemoryTime = Time.time; lastMemoryItem = item; }

        IEnumerator PlayLater(SfxKey key, Vector3 at, float volume, float delay, string item = null)
        {
            float queued = Time.time;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (key == SfxKey.StepDone && item != null && item == lastMemoryItem && lastMemoryTime >= queued - 0.05f) yield break;
            Sfx.Play(key, at, volume);
        }

        void OnWarning(string item, int step, float ratio)
        {
            lastWarnTime = Time.time;
            creakTarget = Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(ratio)) * creakMaxVolume;
            if (creak != null)
            {
                creak.transform.position = Where(item);
                if (!creak.isPlaying && creak.clip != null) creak.Play();
            }
        }

        void OnDamaged(string item, int step, string reason)
        {
            creakTarget = 0f;
            if (creak != null) creak.volume = 0f;
            var s = Spot(item);
            SfxKey key = SfxKey.Tear;
            if (s != null && s.data != null) key = s.data.DamageSoundFor(step);
            Sfx.Play(key, Where(item));
        }

        void OnWrongPlace(string item, string zone) { Sfx.Play(SfxKey.WrongPlace, Where(item)); }

        void OnProcessed(string item, string kind) { Sfx.Play(SfxKey.Place, Where(item)); }

        void Update()
        {
            if (creak == null) return;
            if (Time.time - lastWarnTime > creakRelease) creakTarget = 0f;
            creak.volume = Mathf.MoveTowards(creak.volume, creakTarget, Time.deltaTime * 6f);
            if (creak.volume <= 0.001f && creakTarget <= 0f && creak.isPlaying) creak.Stop();
        }
    }
}
