using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dokkaebi
{
    // 기억 소리 (MEM-01 쌓기, MEM-02 손상 단계 갈라진 소리, MEM-03 소리 → 영상 교차 페이드). 기획서 14장 '기억 소리'.
    //  - 단계 완료마다 그 단계의 한 겹을 반복 재생으로 더한다. 겹끼리 박자를 맞추려고 모두 같은 시각(dspTime) 기준으로 시작한다
    //  - 억지가 일어난 단계의 겹은 갈라진 소리로: 따로 만든 소리가 있으면 그것을, 없으면 같은 소리를
    //    음높이를 낮추고(늘어진 소리) 찌그러뜨리고(Distortion) 높은음을 깎아(Low Pass) 재생한다 (가안)
    //  - 기억 트리거: 은은하게 쌓인 겹을 memoryLayerGain 배로 키우고, 영상 소리를 처음부터 재생 (12/9 저녁 플레이테스트 반영)
    //    12/9: 겹 = 곰 인형 기억 속 방의 환경음(초침·비·난로·오르골 등)으로 바꿈. 단계마다 그 방의 소리가 하나씩 살아나고,
    //    수선이 끝나면 완성된 방의 소리가 기억 장면으로 그대로 이어진다. 기억이 끝나면 줄여서 멈춘다
    //  - 12/9 저녁 플레이테스트: 겹은 곰 인형에게서 흘러나오게(3D) 한다. 가까이 갈수록 커지고, 평소 자리에서는 작게.
    //    기억 장면이 시작되면 3D 비율을 낮춰 방 전체로 퍼지게 한다 (memorySpatialBlend)
    //  - 쌓이는 순서 (기획서 12/21 2.5): 어느 단계를 먼저 마쳐도 '몇 번째로 마쳤는지'로 소리를 고른다
    //    (첫 번째 초침 → 두 번째 빗소리 → 세 번째 난로 → 네 번째 오르골 → 다섯 번째 화음 = 수선 완료). 갈라짐은 손상된 단계를 마칠 때의 겹에 준다
    public class MemorySoundLayers : MonoBehaviour
    {
        public AntiqueData data;
        [Range(0f, 1f)] public float layerVolume = 0.35f; // 수선 중 겹 크기 (곰 인형 바로 앞 nearDistance에서의 크기. 멀어질수록 작아진다). 12/9 저녁 플레이테스트: 쌓이는 소리가 커서 뭔 소리인지 모르겠다 → 아주 은은하게 쌓고, 기억 장면에서 키워 '이 소리였구나'를 보여준다
        [Tooltip("몇 번째 겹(1~5)인지에 따른 크기 비율. layerVolume × 이 값. 환경음마다 체감 크기가 달라 따로 맞춘다 (12/9 가안)")]
        public float[] layerMix = { 0.8f, 1.0f, 0.55f, 0.75f, 0.6f };
        [Tooltip("기억 장면에서 겹을 키우는 배수 (수선 중 크기 × 이 값, 최대 1). 0이면 예전처럼 사라짐")]
        [Range(0f, 8f)] public float memoryLayerGain = 1.6f;

        [Header("곰 인형에서 흘러나오는 소리 (12/9 저녁)")]
        [Tooltip("소리가 나는 곳. 비우면 장면의 BearRepair(곰 인형)를 찾는다")]
        public Transform emitter;
        [Tooltip("이 거리 안에서는 가장 크게 (m). 멀어지면 거리에 반비례해 작아진다 (Unity 로그 감쇠)")]
        public float nearDistance = 0.12f;
        public float farDistance = 3f;
        [Tooltip("기억 장면에서의 3D 비율. 낮을수록 방 전체에서 들린다")]
        [Range(0f, 1f)] public float memorySpatialBlend = 0.35f;
        [Tooltip("한 겹이 들어올 때 커지는 시간 (초)")]
        public float layerFadeIn = 1.2f;
        public float crossFade = 1.5f;
        [Range(0f, 1f)] public float memoryVolume = 0.9f;

        [Header("갈라진 소리 (따로 만든 소리가 없을 때)")]
        public float damagedPitch = 0.86f;
        [Range(0f, 1f)] public float damagedDistortion = 0.55f;
        public float damagedLowPass = 2600f;

        readonly List<AudioSource> layers = new List<AudioSource>();
        Transform anchor;
        readonly List<float> layerTargets = new List<float>();
        readonly Dictionary<AudioSource, Coroutine> fades = new Dictionary<AudioSource, Coroutine>();
        AudioSource memorySource;
        double startDsp = -1;
        bool memoryPlaying;
        int completedCount;

        public int LayerCount => layers.Count;
        public AudioSource MemorySource => memorySource;

        void OnEnable()
        {
            GameEvents.StepCompleted += OnStep;
            GameEvents.MemoryTriggered += OnMemory;
            GameEvents.MemoryEnded += OnMemoryEnded;
        }

        void OnDisable()
        {
            GameEvents.StepCompleted -= OnStep;
            GameEvents.MemoryTriggered -= OnMemory;
            GameEvents.MemoryEnded -= OnMemoryEnded;
        }

        void OnStep(string item, int step)
        {
            if (data == null || item != data.itemId) return;
            bool damaged = RepairRecord.IsStepDamaged(item, step);
            int order = ++completedCount; // 몇 번째로 마친 단계인지
            var clip = damaged && data.DamagedLayerFor(order) != null ? data.DamagedLayerFor(order) : data.LayerFor(order);
            if (clip == null) { Debug.Log($"[기억 소리] {item}: {order}번째 소리 파일 없음 (신주연 단계별 소리 5개)"); return; }

            var go = new GameObject($"기억 소리 {order}겹{(damaged ? " (갈라짐)" : "")}");
            go.transform.SetParent(Anchor(), false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = memoryPlaying ? memorySpatialBlend : 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = nearDistance;
            src.maxDistance = farDistance;
            src.dopplerLevel = 0f;
            src.spread = 60f;
            src.volume = 0f;

            bool synthDamage = damaged && data.DamagedLayerFor(order) == null;
            if (synthDamage)
            {
                src.pitch = damagedPitch;
                var dist = go.AddComponent<AudioDistortionFilter>();
                dist.distortionLevel = damagedDistortion;
                var lp = go.AddComponent<AudioLowPassFilter>();
                lp.cutoffFrequency = damagedLowPass;
            }

            // 첫 겹의 시작 시각에 맞춰 같은 박자 위치에서 들어온다
            double now = AudioSettings.dspTime;
            if (startDsp < 0) startDsp = now + 0.05;
            double when = now + 0.05;
            if (!synthDamage && clip.length > 0.1f)
            {
                double offset = (when - startDsp) % clip.length;
                src.time = (float)offset;
            }
            src.PlayScheduled(when);
            layers.Add(src);
            float mix = layerMix != null && order <= layerMix.Length ? layerMix[order - 1] : 1f;
            float target = Mathf.Min(1f, layerVolume * mix * (memoryPlaying ? memoryLayerGain : 1f));
            layerTargets.Add(layerVolume * mix);
            FadeTo(src, target, layerFadeIn);
            var cam = Camera.main;
            float d = cam != null ? Vector3.Distance(cam.transform.position, anchor.position) : -1f;
            Debug.Log($"[기억 소리] {item}: {step}단계 완료 → {order}번째 소리 추가{(damaged ? " (손상 단계 → 갈라진 소리)" : "")}, 지금 {layers.Count}겹 · 곰 인형까지 {d:0.00}m, 거리 감쇠 {Mathf.Min(1f, nearDistance / Mathf.Max(d, 0.001f)):0.00}배");
        }

        void OnMemory(string item)
        {
            if (data == null || item != data.itemId || memoryPlaying) return;
            memoryPlaying = true;
            for (int i = 0; i < layers.Count; i++)
            {
                FadeTo(layers[i], Mathf.Min(1f, layerTargets[i] * memoryLayerGain), crossFade * 1.5f, stopAtEnd: memoryLayerGain <= 0f);
                StartCoroutine(BlendTo(layers[i], memorySpatialBlend, crossFade * 1.5f)); // 곰 인형에서 방 전체로 퍼진다
            }

            if (data.memoryAudio != null)
            {
                if (memorySource == null)
                {
                    var go = new GameObject("기억 영상 소리");
                    go.transform.SetParent(transform, false);
                    memorySource = go.AddComponent<AudioSource>();
                    memorySource.playOnAwake = false;
                    memorySource.spatialBlend = 0f;
                }
                memorySource.clip = data.memoryAudio;
                memorySource.time = 0f;
                memorySource.volume = 0f;
                memorySource.Play();
                FadeTo(memorySource, memoryVolume, crossFade);
                Debug.Log($"[기억 소리] {item}: 은은하게 쌓인 {layers.Count}겹을 {memoryLayerGain}배로 키우며 영상 소리를 처음부터 재생");
            }
            else Debug.Log($"[기억 소리] {item}: 영상 소리 파일 없음. 쌓인 겹만 줄임");
        }

        void OnMemoryEnded(string item)
        {
            if (data == null || item != data.itemId) return;
            if (memorySource != null && memorySource.isPlaying) FadeTo(memorySource, 0f, 1f, stopAtEnd: true);
            foreach (var l in layers) FadeTo(l, 0f, 2f, stopAtEnd: true); // 기억이 끝나면 방의 소리도 물러난다
        }

        // 소리 위치: 곰 인형을 따라간다. 곰 인형 자식으로 두지 않는 것은 변신 때 곰 인형이 꺼져도 소리가 끊기지 않게
        Transform Anchor()
        {
            if (anchor == null)
            {
                anchor = new GameObject("기억 소리 위치 (곰 인형을 따라감)").transform;
                anchor.SetParent(transform, false);
            }
            if (emitter == null)
            {
                var bear = FindFirstObjectByType<BearRepair>();
                if (bear != null) emitter = bear.transform;
            }
            if (emitter != null) anchor.position = emitter.position;
            return anchor;
        }

        void LateUpdate()
        {
            if (anchor != null && emitter != null && emitter.gameObject.activeInHierarchy) anchor.position = emitter.position;
        }

        IEnumerator BlendTo(AudioSource src, float to, float time)
        {
            if (src == null) yield break;
            float from = src.spatialBlend;
            for (float t = 0f; t < time && src != null; t += Time.deltaTime)
            {
                src.spatialBlend = Mathf.Lerp(from, to, t / time);
                yield return null;
            }
            if (src != null) src.spatialBlend = to;
        }

        // 다음 물건을 위해 비운다
        public void ResetLayers()
        {
            StopAllCoroutines();
            foreach (var l in layers) if (l != null) Destroy(l.gameObject);
            layers.Clear();
            layerTargets.Clear();
            fades.Clear();
            startDsp = -1;
            completedCount = 0;
            memoryPlaying = false;
            if (memorySource != null) memorySource.Stop();
        }

        // 같은 소리 칸에 크기 변화가 겹치지 않게 앞의 것을 멈추고 새로 시작한다 (12/9: 5단계 겹이 커지는 중에 기억 트리거가 줄이던 충돌)
        void FadeTo(AudioSource src, float to, float time, bool stopAtEnd = false)
        {
            if (src == null) return;
            if (fades.TryGetValue(src, out var c) && c != null) StopCoroutine(c);
            fades[src] = StartCoroutine(Fade(src, to, time, stopAtEnd));
        }

        IEnumerator Fade(AudioSource src, float to, float time, bool stopAtEnd = false)
        {
            if (src == null) yield break;
            float from = src.volume;
            for (float t = 0f; t < time && src != null; t += Time.deltaTime)
            {
                src.volume = Mathf.Lerp(from, to, t / time);
                yield return null;
            }
            if (src == null) yield break;
            src.volume = to;
            if (stopAtEnd && to <= 0f) src.Stop();
        }
    }
}
