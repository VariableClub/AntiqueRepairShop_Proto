using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dokkaebi
{
    // 대사 표시 (UI-01). 기획서 18장.
    //  - 한 번에 한 줄, 한 구절 20자 이내, 표시 시간 1초 + 글자당 0.1초 (공백 제외, 문장부호 포함 Q-096)
    //  - 도깨비 글자는 그 도깨비나 물건 옆, 주인공 글자는 작업대 위 시선 높이 (대사 시작 때 정하고 그 대사 동안 고정, Q-101)
    //  - 새 대사는 대기열 (Q-095). 대사가 떠 있어도 조작할 수 있다 (21-4)
    //  - 서체·색은 UI 시안(11/13, 강민우) 방향으로 맞춤
    //  - 구절 나누기·표시 시간 (UI-02, WBS 6주차 강민우 4번): '/'로 나눈 구절(대본 6장 순번)이 20자를 넘으면 따로 넘기지 않고
    //    같은 구절 안에서 두 줄로 보여 준다 (대본의 순번은 지키고, 한 줄 20자는 지킨다)
    //  - 빨리 넘기기 (INP-09, WBS 6주차 강민우 4번): 양손 트리거(에디터는 스페이스)를 누르면 지금 구절을 넘긴다.
    //    잡기는 그립이라 트리거와 겹치지 않는다. 구절이 뜬 직후(skipGuard초)에는 받지 않아 한 번 눌러 두 구절이 넘어가지 않게 한다.
    //    음성이 있으면 음성도 다음 구절 자리로 건너뛴다. 마지막 구절을 넘기면 그 대사가 끝난다
    //  - 도깨비 고유음 (NPC-04, 기획서 10장·17장): 도깨비(또는 도깨비가 변한 물건)의 글자가 떠 있는 동안 물건을 닮은 소리를
    //    화자 자리에서 반복 재생한다. 도깨비 모습일 때(D01·D02)뿐 아니라 물건 모습일 때(힌트 H01·H02, 기억 주인 M01)에도 같은 소리가 난다.
    //    소리는 GameFlow가 밤마다 골동품 데이터(AntiqueData.dokkaebiVoice)로 바꿔 넣는다 (5주차 강민우 9번)
    public class DialogueDisplay : MonoBehaviour
    {
        public DialogueTable table;
        public TMP_FontAsset font;
        [Tooltip("다른 물체에 가려지지 않게 그리는 글자 재질 (TMP Distance Field Overlay). 비우면 도깨비 머리·손에 글자가 잘릴 수 있다")]
        public Material overlayMaterial;
        [Tooltip("글자 크기 (m, 대략 글자 높이). 1m 거리 가독성은 Quest 3 실기에서 정한다 (T20)")]
        public float letterHeight = 0.03f;
        public int maxChars = 20;
        public float baseTime = 1f;
        public float perCharTime = 0.1f;
        public Color dokkaebiColor = new Color(1f, 0.86f, 0.55f);
        public Color protagonistColor = new Color(0.9f, 0.95f, 1f);
        public Color systemColor = Color.white;
        [Tooltip("도깨비 글자를 화자 위쪽에 띄우는 높이 (m)")]
        public float speakerOffset = 0.18f;
        [Tooltip("주인공 글자: 눈높이보다 얼마나 아래 (m)")]
        public float protagonistDrop = 0.12f;
        public float protagonistDistance = 0.75f;
        [Tooltip("주인공 글자: 고개를 숙이거나 든 만큼 따라가는 한계 (도, 아래 / 위)")]
        public float protagonistPitchDown = 40f;
        public float protagonistPitchUp = 15f;

        [Header("시야 밖 대사 따라오기 (11/25 실행 확인: 대사가 고정이라 다른 곳을 보면 안 보임)")]
        [Tooltip("화자 없는 대사: 보는 방향에서 이 각도(도)보다 벗어나면 시야 앞으로 따라온다")]
        public float followViewAngle = 30f;
        [Tooltip("화자 있는 대사: 화자가 보는 방향에서 이 각도(도)보다 벗어나 있으면 글자만 시야 앞으로 옮긴다. 화자를 다시 보면 화자 옆으로 돌아간다")]
        public float anchorViewAngle = 40f;
        [Tooltip("따라올 때의 부드러움. 클수록 빨리 따라온다 (머리에 붙은 듯 딱 붙으면 멀미가 나므로 천천히)")]
        public float followSharpness = 6f;

        [Header("도깨비 고유음 (NPC-04)")]
        [Tooltip("도깨비 대사 동안 반복되는 물건 고유음. 비우면 소리 없이 글자만 나온다. GameFlow가 밤 시작 때 골동품 데이터의 소리로 채운다")]
        public AudioClip dokkaebiSound;
        [Range(0f, 1f)] public float dokkaebiSoundVolume = 0.5f;
        [Tooltip("글자가 사라질 때 고유음을 줄이는 시간 (초). 뚝 끊기지 않게")]
        public float dokkaebiSoundFade = 0.2f;

        [Header("빨리 넘기기 (INP-09)")]
        [Tooltip("트리거로 구절을 넘길 수 있게 할지")]
        public bool allowSkip = true;
        [Tooltip("구절이 뜬 뒤 이 시간(초) 동안은 넘기기를 받지 않는다 (실수로 두 구절이 넘어가지 않게)")]
        public float skipGuard = 0.35f;

        [Header("대사 음성 (실험)")]
        [Range(0f, 1f)] public float voiceVolume = 1f;
        [Tooltip("음성이 끝난 뒤 글자를 더 보여주는 시간 (초)")]
        public float voiceTailPad = 0.25f;

        struct Request { public DialogueLine line; public Transform anchor; public int ticket; }

        readonly Queue<Request> queue = new Queue<Request>();
        TextMeshPro label;
        AudioSource voiceSource;
        AudioSource speakerSource;
        Coroutine speakerFade;
        Transform follow;
        Vector3 fixedPos;
        bool useFixed;
        bool snapNext;
        int issued, finished;
        bool running;
        InputAction skipAction;
        bool skipRequested;

        public bool IsBusy => running || queue.Count > 0;

        void Awake()
        {
            var go = new GameObject("대사 글자");
            go.transform.SetParent(transform, false);
            label = go.AddComponent<TextMeshPro>();
            if (font != null) label.font = font;
            if (overlayMaterial != null) label.fontSharedMaterial = overlayMaterial;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(0, 0, 0, 200);
            // TextMeshPro 3D의 fontSize 10 ≒ 1m 줄 높이. 글자 높이 기준으로 맞춘다
            label.fontSize = letterHeight * 10f / 0.72f;
            label.rectTransform.sizeDelta = new Vector2(1.2f, 0.2f);
            label.gameObject.SetActive(false);

            var vgo = new GameObject("대사 음성");
            vgo.transform.SetParent(transform, false);
            voiceSource = vgo.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false;
            voiceSource.loop = false;
            voiceSource.minDistance = 0.5f;
            voiceSource.maxDistance = 6f;
            voiceSource.rolloffMode = AudioRolloffMode.Linear;

            var sgo = new GameObject("도깨비 고유음");
            sgo.transform.SetParent(transform, false);
            speakerSource = sgo.AddComponent<AudioSource>();
            speakerSource.playOnAwake = false;
            speakerSource.loop = true;
            speakerSource.minDistance = 0.5f;
            speakerSource.maxDistance = 6f;
            speakerSource.rolloffMode = AudioRolloffMode.Linear;

            // INP-09: 양손 트리거. 에디터 확인용 스페이스
            skipAction = new InputAction("대사 넘기기", InputActionType.Button);
            skipAction.AddBinding("<XRController>{LeftHand}/triggerPressed");
            skipAction.AddBinding("<XRController>{RightHand}/triggerPressed");
            skipAction.AddBinding("<Keyboard>/space");
        }

        void OnEnable() { if (skipAction != null) { skipAction.performed += OnSkip; skipAction.Enable(); } }
        void OnDisable() { if (skipAction != null) { skipAction.performed -= OnSkip; skipAction.Disable(); } }
        void OnDestroy() { skipAction?.Dispose(); }

        void OnSkip(InputAction.CallbackContext _) { if (allowSkip && running && label != null && label.gameObject.activeSelf) skipRequested = true; }

        // 대사를 대기열에 넣는다. 돌려받은 번호로 끝났는지 확인할 수 있다.
        public int Say(string id, Transform anchor = null)
        {
            var line = table != null ? table.Find(id) : null;
            if (line == null) { Debug.LogWarning($"[대사] {id}: 대사 표에 없음"); return -1; }
            int ticket = ++issued;
            queue.Enqueue(new Request { line = line, anchor = anchor, ticket = ticket });
            if (!running) StartCoroutine(Run());
            return ticket;
        }

        public IEnumerator SayAndWait(string id, Transform anchor = null)
        {
            int ticket = Say(id, anchor);
            if (ticket < 0) yield break;
            while (finished < ticket) yield return null;
        }

        // 다음 단계로 바뀌면 이전 단계 힌트 대사를 지운다 (21-4). 힌트(H) 대사는 4주차에 연결
        public void DropQueued(System.Predicate<DialogueLine> match)
        {
            var keep = new List<Request>();
            while (queue.Count > 0)
            {
                var r = queue.Dequeue();
                if (match(r.line)) finished = Mathf.Max(finished, r.ticket); else keep.Add(r);
            }
            foreach (var r in keep) queue.Enqueue(r);
        }

        IEnumerator Run()
        {
            running = true;
            while (queue.Count > 0)
            {
                var r = queue.Dequeue();
                var phrases = Split(r.line.text, maxChars);
                Debug.Log($"[대사] {r.line.id} ({r.line.speaker}): {string.Join(" / ", phrases)}");
                PreparePosition(r);
                label.color = ColorFor(r.line.speaker);
                label.gameObject.SetActive(true);
                var clip = r.line.voice;
                PlayVoice(clip, r.anchor, r.line.speaker);
                StartSpeakerSound(r.anchor, r.line.speaker);
                var times = PhraseTimes(phrases, clip);
                float voiceAt = 0f; // 이 구절이 음성에서 시작하는 자리 (초)
                for (int i = 0; i < phrases.Count; i++)
                {
                    label.text = phrases[i];
                    bool skipped = false;
                    skipRequested = false;
                    for (float t = 0f; t < times[i]; t += Time.deltaTime)
                    {
                        if (skipRequested && t >= skipGuard) { skipped = true; break; }
                        skipRequested = false; // 막 뜬 구절에서 눌린 것은 버린다
                        yield return null;
                    }
                    skipRequested = false;
                    voiceAt += times[i];
                    if (skipped)
                    {
                        Debug.Log($"[대사] {r.line.id} {i + 1}/{phrases.Count}구절 넘김 (INP-09)");
                        // 음성도 다음 구절 자리로. 마지막 구절이면 아래에서 멈춘다
                        if (clip != null && voiceSource != null && voiceSource.isPlaying && i < phrases.Count - 1 && voiceAt < clip.length)
                            voiceSource.time = voiceAt;
                    }
                }
                if (voiceSource != null) voiceSource.Stop();
                StopSpeakerSound();
                label.gameObject.SetActive(false);
                finished = Mathf.Max(finished, r.ticket);
            }
            running = false;
        }

        // 음성이 있으면 음성 길이를 글자 수 비율로 나눠 구절마다 보여주고, 없으면 글자 수로 계산한다
        List<float> PhraseTimes(List<string> phrases, AudioClip clip)
        {
            var times = new List<float>();
            if (clip == null)
            {
                foreach (var p in phrases) times.Add(DurationOf(p));
                return times;
            }
            var weights = new List<int>();
            int sum = 0;
            foreach (var p in phrases)
            {
                int n = 0;
                foreach (char c in p) if (!char.IsWhiteSpace(c)) n++;
                n = Mathf.Max(1, n);
                weights.Add(n);
                sum += n;
            }
            foreach (var w in weights) times.Add(clip.length * w / sum);
            if (times.Count > 0) times[times.Count - 1] += voiceTailPad;
            return times;
        }

        void PlayVoice(AudioClip clip, Transform anchor, Speaker speaker)
        {
            if (voiceSource == null) return;
            voiceSource.Stop();
            if (clip == null) return;
            bool spatial = anchor != null && speaker != Speaker.Protagonist;
            voiceSource.spatialBlend = spatial ? 1f : 0f;
            if (spatial) voiceSource.transform.position = anchor.position;
            voiceSource.clip = clip;
            voiceSource.volume = voiceVolume;
            voiceSource.Play();
        }

        // 도깨비 대사일 때만 고유음을 켠다. 화자 자리가 없으면 머리 고정(2D)으로 낸다
        void StartSpeakerSound(Transform anchor, Speaker speaker)
        {
            if (speakerSource == null) return;
            if (speaker != Speaker.Dokkaebi || dokkaebiSound == null) { StopSpeakerSound(true); return; }
            if (speakerFade != null) { StopCoroutine(speakerFade); speakerFade = null; }
            bool spatial = anchor != null;
            speakerSource.spatialBlend = spatial ? 1f : 0f;
            if (spatial) speakerSource.transform.position = anchor.position;
            speakerSource.volume = dokkaebiSoundVolume;
            if (speakerSource.clip != dokkaebiSound || !speakerSource.isPlaying)
            {
                speakerSource.clip = dokkaebiSound;
                speakerSource.Play();
            }
        }

        void StopSpeakerSound(bool immediate = false)
        {
            if (speakerSource == null || !speakerSource.isPlaying) return;
            if (speakerFade != null) { StopCoroutine(speakerFade); speakerFade = null; }
            if (immediate || dokkaebiSoundFade <= 0f) { speakerSource.Stop(); return; }
            speakerFade = StartCoroutine(FadeOutSpeaker());
        }

        IEnumerator FadeOutSpeaker()
        {
            float from = speakerSource.volume;
            for (float t = 0f; t < dokkaebiSoundFade; t += Time.deltaTime)
            {
                speakerSource.volume = Mathf.Lerp(from, 0f, t / dokkaebiSoundFade);
                yield return null;
            }
            speakerSource.Stop();
            speakerSource.volume = dokkaebiSoundVolume;
            speakerFade = null;
        }

        void PreparePosition(Request r)
        {
            var cam = Camera.main;
            follow = null;
            useFixed = false;
            if (r.line.speaker == Speaker.Protagonist || r.anchor == null)
            {
                if (cam != null)
                {
                    fixedPos = ViewPos(cam);
                    useFixed = true;
                }
            }
            else follow = r.anchor;
            snapNext = true; // 새 대사는 제자리에 바로 뜬다. 따라오기는 그다음부터
            LateUpdate();
        }

        // 보는 방향 앞 자리. 작업대를 내려다보고 있어도 시야 안에 들어오게, 보는 방향의 위아래 기울기를 따라간다
        Vector3 ViewPos(Camera cam)
        {
            Vector3 flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            Vector3 fwd = flat.sqrMagnitude < 0.01f ? Vector3.forward : flat.normalized;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(cam.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg, -protagonistPitchDown, protagonistPitchUp);
            Vector3 dir = Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, fwd)) * fwd;
            return cam.transform.position + dir * protagonistDistance + Vector3.down * protagonistDrop;
        }

        static bool OutOfView(Camera cam, Vector3 pos, float maxAngle)
        {
            Vector3 to = pos - cam.transform.position;
            return to.sqrMagnitude > 1e-4f && Vector3.Angle(cam.transform.forward, to) > maxAngle;
        }

        void LateUpdate()
        {
            if (voiceSource != null && voiceSource.isPlaying && voiceSource.spatialBlend > 0f && follow != null)
                voiceSource.transform.position = follow.position;
            if (speakerSource != null && speakerSource.isPlaying && speakerSource.spatialBlend > 0f && follow != null)
                speakerSource.transform.position = follow.position;
            if (label == null || !label.gameObject.activeSelf) return;
            var cam = Camera.main;
            Vector3 target;
            float sharp = 12f; // 화자가 움직이면 부드럽게 따라간다 (Q-100)
            if (useFixed)
            {
                // 화자 없는 대사: 보던 곳을 벗어나면 시야 앞으로 천천히 따라온다 (11/25)
                if (cam != null && !snapNext && OutOfView(cam, label.transform.position, followViewAngle)) fixedPos = ViewPos(cam);
                target = fixedPos;
                sharp = followSharpness;
            }
            else if (follow != null)
            {
                // 화자 있는 대사: 기본은 화자 옆(12장 '물건 옆에 글자로 뜬다'). 화자가 시야 밖이면 글자만 시야 앞으로 (11/25)
                Vector3 anchorPos = follow.position + Vector3.up * speakerOffset;
                bool away = cam != null && OutOfView(cam, anchorPos, anchorViewAngle);
                target = away ? ViewPos(cam) : anchorPos;
                if (away) sharp = followSharpness;
            }
            else target = label.transform.position;
            label.transform.position = snapNext ? target : Vector3.Lerp(label.transform.position, target, 1f - Mathf.Exp(-sharp * Time.deltaTime));
            snapNext = false;
            if (cam != null)
            {
                Vector3 dir = label.transform.position - cam.transform.position;
                if (dir.sqrMagnitude > 1e-4f) label.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
        }

        Color ColorFor(Speaker s)
        {
            switch (s)
            {
                case Speaker.Dokkaebi: return dokkaebiColor;
                case Speaker.Protagonist: return protagonistColor;
                default: return systemColor;
            }
        }

        public float DurationOf(string phrase)
        {
            int n = 0;
            foreach (char c in phrase) if (!char.IsWhiteSpace(c)) n++;
            return baseTime + perCharTime * n;
        }

        // '/'가 있으면 그 자리에서, 없으면 maxChars 안에서 어절 단위로 나눈다 (Q-097)
        public static List<string> Split(string text, int maxChars)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text)) return result;
            if (text.Contains("/"))
            {
                foreach (var part in text.Split('/'))
                {
                    var t = part.Trim();
                    if (t.Length == 0) continue;
                    // 대본 순번 하나가 20자를 넘으면(예: "나는 아직 누굴 기다리고 있는 것 같아.") 한 구절 안에서 두 줄로 (UI-02)
                    if (t.Length > maxChars && t.Contains(" "))
                    {
                        var lines = new List<string>();
                        SplitEven(new List<string>(t.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries)), maxChars, lines);
                        t = string.Join("\n", lines);
                    }
                    result.Add(t);
                }
                return result;
            }

            // 문장 단위로 먼저 끊고, 긴 문장은 구절 길이가 비슷해지게 나눈다 (끝에 한두 어절만 남지 않게)
            var sentence = new List<string>();
            foreach (var w in text.Trim().Split(' '))
            {
                if (w.Length == 0) continue;
                sentence.Add(w);
                if (w.EndsWith(".") || w.EndsWith("?") || w.EndsWith("!") || w.EndsWith("…"))
                { SplitEven(sentence, maxChars, result); sentence.Clear(); }
            }
            if (sentence.Count > 0) SplitEven(sentence, maxChars, result);
            return result;
        }

        static void SplitEven(List<string> words, int maxChars, List<string> result)
        {
            int total = words.Count - 1;
            foreach (var w in words) total += w.Length;
            int parts = Mathf.Max(1, Mathf.CeilToInt(total / (float)Mathf.Max(1, maxChars)));
            while (true)
            {
                var lines = new List<string>();
                float target = total / (float)parts;
                string cur = "";
                foreach (var w in words)
                {
                    string next = cur.Length == 0 ? w : cur + " " + w;
                    // 목표 길이에 더 가까운 쪽에서 끊는다. 남은 구절 수를 넘기지 않는다
                    bool breakHere = cur.Length > 0 && lines.Count < parts - 1
                                     && (next.Length > maxChars || Mathf.Abs(cur.Length - target) < Mathf.Abs(next.Length - target));
                    if (breakHere) { lines.Add(cur); cur = w; }
                    else cur = next;
                }
                if (cur.Length > 0) lines.Add(cur);
                bool fits = true;
                foreach (var l in lines) if (l.Length > maxChars && l.Contains(" ")) fits = false;
                if (fits || parts >= words.Count) { result.AddRange(lines); return; }
                parts++;
            }
        }
    }
}
