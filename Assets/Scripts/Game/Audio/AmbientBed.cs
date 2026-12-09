using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dokkaebi
{
    // 밤의 수선소 환경음 (기획서 18장 사운드 설계 '환경음: 밤의 수선소 — 낮은 실내 울림과 바깥 바람. 음악은 최소화').
    //  - 12/9 저녁 플레이테스트: 가게 안에서 바람 소리는 부자연스럽다 → 실내 울림만 쓴다
    //  - 12/9 교수님 피드백(소리 보완) 대응: 그동안 환경음이 없어 효과음 사이가 비어 있었다. 반복 재생 소리 몇 개를 낮게 깔아 둔다
    //  - 머리에서 들리게(2D). 효과음·기억 소리보다 항상 낮게. 시작할 때 천천히 커진다
    //  - 기억 장면에서는 줄이고(기억 소리와 섞이지 않게) 기억이 끝나면 돌아온다
    //  - 소리 파일 출처: Docs/사운드_출처.md
    public class AmbientBed : MonoBehaviour
    {
        [System.Serializable]
        public class Layer
        {
            public string name;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.15f;
        }

        public List<Layer> layers = new List<Layer>();
        [Tooltip("시작할 때 커지는 시간 (초)")]
        public float fadeIn = 4f;
        [Tooltip("기억 장면 동안의 크기 비율")]
        [Range(0f, 1f)] public float memoryDuck = 0.35f;
        public float duckTime = 1.5f;

        readonly List<AudioSource> sources = new List<AudioSource>();
        float gain = 1f;
        Coroutine gainFade;

        void OnEnable()
        {
            GameEvents.MemoryTriggered += OnMemory;
            GameEvents.MemoryEnded += OnMemoryEnded;
        }

        void OnDisable()
        {
            GameEvents.MemoryTriggered -= OnMemory;
            GameEvents.MemoryEnded -= OnMemoryEnded;
        }

        void Start()
        {
            foreach (var l in layers)
            {
                if (l == null || l.clip == null) continue;
                var go = new GameObject($"환경음 - {l.name}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.clip = l.clip;
                src.loop = true;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.volume = 0f;
                src.time = Random.Range(0f, Mathf.Max(0f, l.clip.length - 0.1f)); // 겹끼리 같은 위치에서 시작하지 않게
                src.Play();
                sources.Add(src);
            }
            gain = 0f;
            FadeGain(1f, fadeIn);
            Debug.Log($"[환경음] 밤의 수선소 {sources.Count}겹 시작");
        }

        void Update()
        {
            int i = 0;
            foreach (var l in layers)
            {
                if (l == null || l.clip == null) continue;
                if (i < sources.Count && sources[i] != null) sources[i].volume = l.volume * gain;
                i++;
            }
        }

        void OnMemory(string item) { FadeGain(memoryDuck, duckTime); }
        void OnMemoryEnded(string item) { FadeGain(1f, duckTime * 2f); }

        void FadeGain(float to, float time)
        {
            if (gainFade != null) StopCoroutine(gainFade);
            gainFade = StartCoroutine(GainTo(to, time));
        }

        IEnumerator GainTo(float to, float time)
        {
            float from = gain;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                gain = Mathf.Lerp(from, to, t / time);
                yield return null;
            }
            gain = to;
        }
    }
}
