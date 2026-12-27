using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dokkaebi
{
    // 타이틀 화면 (SYS-02). 기획서 12/21 3.5 '시작 화면', 3.3 컨트롤러 입력.
    //  - 검은 화면 앞에 제목과 「이어하기」「새로 시작」. 컨트롤러 레이로 가리키고 검지 트리거로 고른다
    //  - 저장이 없거나 엔딩을 본 저장이면 「새로 시작」만 보인다
    //  - 글자는 밤 전환 글자(암전 위에 그리는 글꼴 재질)를 복제해 쓴다. 고르는 순간 사라진다
    //  - 에디터 확인: N 또는 Enter = 맨 위 항목, 1 = 이어하기, 2 = 새로 시작
    // GameFlow가 실행 때 붙인다
    public class TitleMenu : MonoBehaviour
    {
        public string gameTitle = "도깨비 골동품 수선소";
        public float distance = 1.8f;
        public Color normalColor = new Color(0.72f, 0.68f, 0.6f);
        public Color hoverColor = new Color(1f, 0.92f, 0.6f);
        public Vector2 optionSize = new Vector2(0.7f, 0.16f); // 레이가 닿는 넓이 (m)

        class Option { public TextMeshPro text; public bool isContinue; }

        class Hand
        {
            public InputAction pointerPos, pointerRot, devicePos, deviceRot, trigger;
            public Transform ray;
            IEnumerable<InputAction> All() { yield return pointerPos; yield return pointerRot; yield return devicePos; yield return deviceRot; yield return trigger; }

            public Hand(string side)
            {
                string c = $"<XRController>{{{side}}}/";
                pointerPos = new InputAction(side + " 가리키기 위치", InputActionType.Value, c + "pointerPosition");
                pointerRot = new InputAction(side + " 가리키기 회전", InputActionType.Value, c + "pointerRotation");
                devicePos = new InputAction(side + " 위치", InputActionType.Value, c + "devicePosition");
                deviceRot = new InputAction(side + " 회전", InputActionType.Value, c + "deviceRotation");
                trigger = new InputAction(side + " 고르기", InputActionType.Button, c + "triggerPressed");
                foreach (var a in All()) a.Enable();
            }

            // 컨트롤러가 가리키는 방향 (트래킹 공간 기준). 가리키기 값이 없는 기기면 컨트롤러 자세를 쓴다
            public bool Pose(out Vector3 pos, out Quaternion rot)
            {
                bool pointer = pointerPos.controls.Count > 0 && pointerRot.controls.Count > 0;
                pos = (pointer ? pointerPos : devicePos).ReadValue<Vector3>();
                rot = (pointer ? pointerRot : deviceRot).ReadValue<Quaternion>();
                float len = rot.x * rot.x + rot.y * rot.y + rot.z * rot.z + rot.w * rot.w;
                return len > 0.5f && pos.sqrMagnitude > 1e-6f; // 트래킹 전에는 0이 온다
            }

            public void Dispose() { foreach (var a in All()) { a.Disable(); a.Dispose(); } }
        }

        readonly List<Option> options = new List<Option>();
        readonly List<Hand> hands = new List<Hand>();
        Transform root;
        Material rayMat;

        // 끝나면 onChosen(이어하기인지)을 부른다
        public IEnumerator Choose(bool canContinue, TextMeshPro template, Material fadeMaterial, Action<bool> onChosen)
        {
            if (template == null)
            {
                Debug.LogWarning("[타이틀] 글자 원본(밤 전환 글자)이 없어 타이틀을 건너뜀");
                onChosen(canContinue);
                yield break;
            }
            yield return new WaitForSeconds(0.6f); // 머리 위치가 잡히기를 기다린다

            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : new Vector3(0f, 1.4f, 0f);
            Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            root = new GameObject("타이틀 화면 (실행 때 생성)").transform;
            root.SetPositionAndRotation(eye + fwd.normalized * distance, Quaternion.LookRotation(fwd.normalized, Vector3.up));

            MakeText(template, gameTitle, 0.26f, 0.75f, new Color(0.95f, 0.92f, 0.85f));
            float y = 0f;
            if (canContinue) { options.Add(new Option { text = MakeText(template, "이어하기", y, 0.6f, normalColor), isContinue = true }); y -= 0.2f; }
            options.Add(new Option { text = MakeText(template, "새로 시작", y, 0.6f, normalColor) });

            hands.Add(new Hand("LeftHand"));
            hands.Add(new Hand("RightHand"));
            if (fadeMaterial != null)
            {
                rayMat = new Material(fadeMaterial) { renderQueue = 4001 }; // 암전 판(4000) 위에 그린다
                rayMat.SetColor("_Color", new Color(1f, 0.95f, 0.8f, 0.5f));
                foreach (var h in hands) h.ray = MakeRay();
            }
            Debug.Log($"[타이틀] 표시 ({(canContinue ? "이어하기·새로 시작" : "새로 시작만")})");

            Option chosen = null;
            while (chosen == null)
            {
                Option hovered = null;
                var space = cam != null ? cam.transform.parent : null;
                foreach (var h in hands)
                {
                    if (!h.Pose(out var p, out var r)) { if (h.ray != null) h.ray.gameObject.SetActive(false); continue; }
                    if (space != null) { p = space.TransformPoint(p); r = space.rotation * r; }
                    var hit = Hit(p, r * Vector3.forward, out float len);
                    if (hit != null) hovered = hit;
                    if (h.ray != null)
                    {
                        h.ray.gameObject.SetActive(true);
                        h.ray.SetPositionAndRotation(p + r * Vector3.forward * (len * 0.5f), r);
                        h.ray.localScale = new Vector3(0.004f, 0.004f, len);
                    }
                    if (hit != null && h.trigger.WasPressedThisFrame()) chosen = hit;
                }
                foreach (var o in options)
                {
                    o.text.color = o == hovered ? hoverColor : normalColor;
                    o.text.transform.localScale = Vector3.one * (o == hovered ? 1.08f : 1f);
                }
#if UNITY_EDITOR
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.nKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) chosen = options[0];
                    else if (kb.digit1Key.wasPressedThisFrame && options[0].isContinue) chosen = options[0];
                    else if (kb.digit2Key.wasPressedThisFrame) chosen = options[options.Count - 1];
                }
#endif
                yield return null;
            }

            Sfx.Play(SfxKey.Fit, chosen.text.transform.position);
            Debug.Log($"[타이틀] {(chosen.isContinue ? "이어하기" : "새로 시작")} 선택");
            bool result = chosen.isContinue;
            Clear();
            onChosen(result);
        }

        TextMeshPro MakeText(TextMeshPro template, string text, float y, float scale, Color color)
        {
            var t = Instantiate(template, root);
            t.name = text;
            t.gameObject.SetActive(true);
            t.transform.localPosition = new Vector3(0f, y, 0f);
            t.transform.localRotation = Quaternion.identity;
            t.transform.localScale = Vector3.one;
            t.text = text;
            t.fontSize = template.fontSize * scale;
            t.color = color;
            t.alpha = 1f;
            return t;
        }

        Transform MakeRay()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "타이틀 레이";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, true);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = rayMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        // 레이가 메뉴 면의 어느 항목에 닿는지. len = 레이를 그릴 길이
        Option Hit(Vector3 origin, Vector3 dir, out float len)
        {
            len = distance;
            var plane = new Plane(root.forward, root.position);
            if (!plane.Raycast(new Ray(origin, dir), out float d) || d > 6f) return null;
            len = Mathf.Max(0.05f, d);
            Vector3 local = root.InverseTransformPoint(origin + dir * d);
            foreach (var o in options)
            {
                Vector3 c = o.text.transform.localPosition;
                if (Mathf.Abs(local.x - c.x) <= optionSize.x * 0.5f && Mathf.Abs(local.y - c.y) <= optionSize.y * 0.5f) return o;
            }
            return null;
        }

        void Clear()
        {
            foreach (var h in hands) h.Dispose();
            hands.Clear();
            options.Clear();
            if (root != null) Destroy(root.gameObject);
            root = null;
            if (rayMat != null) Destroy(rayMat);
            rayMat = null;
        }

        void OnDestroy() { Clear(); }
    }
}
