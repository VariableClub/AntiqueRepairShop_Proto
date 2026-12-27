using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dokkaebi.EditorTools
{
    // 12/21 제출 기획서 2.3(배치도)·2.4.2(힌트)·2.4.4(반환·봉인)·2.4.5(수선 기록 메모)를 씬에 반영한다.
    //  - 씬을 다시 만들지 않는다: 신주연 배치(재질·작업대·스탠드)는 그대로 두고 아래 것만 옮기거나 바꾼다. 여러 번 실행해도 같다
    //  - 배치도: 왼쪽 = 스탠드·도구 상자, 가운데 = 매트, 오른쪽 위 = 메모 놓는 곳, 오른쪽 아래 = 탁상 달력, 양옆 별도 가구 = 봉인함(왼쪽)·반환 상자(오른쪽)
    //  - 기획서 기준 '몸을 뒤로 돌리거나 팔을 과하게 뻗지 않고 닿는다'에 맞춰 상자는 작업대 앞 모서리 옆(z 0.12)에 둔다.
    //    작업대 바로 옆(x ±1.17)은 어깨에서 1m가 넘는다. 배치도는 '실제 축척 생략'. 좌표는 시작값이며 Quest에서 확인한다
    //  - 모양은 회색 박스. 정식 모델이 오면 「모습」 아래만 바꾸고 경첩·처리 자리·빛 이름은 유지한다
    public static partial class GrayboxSceneBuilder
    {
        // ---- 배치 (m, 원점 = 플레이어. 여기만 바꾸고 메뉴를 다시 실행하면 된다) ----
        const float SideBoxX = 0.80f, SideBoxZ = 0.12f;       // 오른쪽 반환 상자. 봉인함은 x 부호만 반대
        const float SideTopOffset = -0.25f;                   // 받침장 윗면 = H - 0.25
        static readonly Vector2 ToolboxXZ = new Vector2(-0.42f, 0.50f);
        static readonly Vector2 CalendarXZ = new Vector2(0.72f, 0.45f);
        static readonly Vector2 MemoSpotXZ = new Vector2(0.45f, 0.68f);
        static readonly Vector2 MemoStartXZ = new Vector2(0f, 0.50f);
        static readonly Vector2 PhotoXZ = new Vector2(0.82f, 0.92f);   // 가족사진 자리: 작업대 모서리
        static readonly Vector2[] KitStartXZ = { new Vector2(0.30f, 0.42f), new Vector2(0.41f, 0.42f), new Vector2(0.50f, 0.42f) }; // 솜 상자·바늘꽂이·필름 통

        const string ReturnBoxName = "반환 상자 (PRC-01, 택배 상자형)";
        const string SealBoxName = "봉인함 (PRC-02, 금고형)";
        const string ReturnStandName = "반환 상자 받침장", SealStandName = "봉인함 받침장";
        const string MemoName = "수선 기록 메모", MemoSpotName = "메모 놓는 곳 (작업대 오른쪽 위)";
        const string LetterName = "감사 편지 (둘째 밤, 반환 상자 자리)";
        const string HintParticleName = "위치 안내 파티클 (HNT-04)";
        const string HeightRootName = "높이 기준 (작업대 H, SYS-01이 앱 시작 때 옮김)";
        static readonly Vector3 BoxInner = new Vector3(0.34f, 0.33f, 0.28f); // 앉은 곰 인형(25.5×30×17cm)이 들어가는 크기

        // 감사 편지 (기획서 12/21 2.1.2 '예시')
        const string LetterText = "할머니가 돌아가신 지 벌써 오래됐어요.\n이제는 목소리조차 잘 기억나지 않았는데,\n어제는 할머니가 저를 데리러 오셨던\n그날이 생각났어요.\n인형을 고쳐 주셔서 감사합니다.";

        [MenuItem("도깨비/열린 씬에 12월 21일 기획서 반영 (배치·처리 상자·메모·힌트 파티클·소리)")]
        public static void ApplyGdd1221ToOpenScene()
        {
            mats.Clear();
            EnsureFolder(MatDir);
            var flow = Object.FindFirstObjectByType<GameFlow>(FindObjectsInactive.Include);
            var env = GameObject.Find("공간 (회색 박스)");
            var hr = FindInScene(HeightRootName);
            if (flow == null || env == null || hr == null) { Debug.LogWarning("[12/21 기획서] GameFlow·'공간 (회색 박스)'·높이 기준을 찾지 못함. Game_Logic 씬을 열고 다시 실행"); return; }
            if (flow.returnShelf == null || flow.intro == null) { Debug.LogWarning("[12/21 기획서] GameFlow의 처리 자리나 도입부 연결이 비어 있어 멈춤 (바꾼 것 없음)"); return; }
            font = EnsureFont();
            var log = new System.Text.StringBuilder("[12/21 기획서]");
            ApplyGdd1221(flow, env.transform, hr, log);

            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank != null) { AddGdd1221Sounds(bank); log.Append(" 재질별 소리."); }

            AssetDatabase.SaveAssets();
            var scene = flow.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log(log.Append($" 저장: {scene.path}").ToString());
        }

        static void ApplyGdd1221(GameFlow flow, Transform env, Transform hr, System.Text.StringBuilder log)
        {
            var zone = flow.returnShelf;
            var pc = flow.intro;

            // 1. 처리 자리(판정·빛 윤곽)는 살려 두고 옛 가구를 지운다
            zone.transform.SetParent(hr, true);
            int removed = 0;
            void Remove(Transform t) { if (t != null) { Undo.DestroyObjectImmediate(t.gameObject); removed++; } }
            foreach (var n in new[] { "반환 선반 (뒤쪽 작은 창 앞)", ReturnBoxName, SealBoxName, MemoName, MemoSpotName, LetterName, "잘못된 처리 자리 - 기억 선반 (PRC-04)" }) Remove(hr.Find(n));
            foreach (var n in new[] { "받침", "기억 선반 (블록아웃, 격자 책장은 레벨 명세 v0.3)", "봉인함 (블록아웃)", ReturnStandName, SealStandName }) Remove(env.Find(n));
            flow.ledger = null; // 옛 장부 카드는 반환 선반과 함께 지워졌다. 기록은 메모에 적는다
            log.Append($" 옛 처리 가구 {removed}개 지움.");
            var drawer = env.Find("할머니 서랍 (블록아웃)");
            if (drawer != null) { drawer.gameObject.SetActive(false); log.Append(" 작업대 옆 서랍 블록아웃 끔(셋째 밤에 작업대 아래로)."); }

            // 2. 작업대 위 배치
            void MoveXZ(Transform t, Vector2 xz)
            {
                if (t == null) return;
                Undo.RecordObject(t, "12/21 기획서");
                t.position = new Vector3(xz.x, t.position.y, xz.y);
                EditorUtility.SetDirty(t);
            }
            var toolbox = FindDeep(pc.transform, ToolboxInstanceName);
            MoveXZ(toolbox, ToolboxXZ);
            int kit = 0;
            for (int i = 0; i < ToolKeys.Length; i++)
            {
                var t = FindDeep(pc.transform, ToolName(i));
                if (t != null) { MoveXZ(t, KitStartXZ[i]); kit++; }
            }
            MoveXZ(FindDeep(hr, "사진 자리 (셋째 밤)"), PhotoXZ);
            // 달력은 칸·동그라미·X 표시가 따로 있어 같은 만큼 함께 옮긴다
            var cal = FindDeep(hr, "탁상 달력");
            if (cal != null)
            {
                Vector3 delta = new Vector3(CalendarXZ.x - cal.position.x, 0f, CalendarXZ.y - cal.position.z);
                foreach (Transform c in cal.parent)
                    if (c == cal || c.name == "첫째 날 동그라미" || c.name.StartsWith("날짜 칸") || c.name.StartsWith("X 표시"))
                    {
                        Undo.RecordObject(c, "12/21 기획서");
                        c.position += delta;
                        EditorUtility.SetDirty(c);
                    }
            }
            if (pc.name == "프롤로그") pc.name = "도입부";
            log.Append($" 도구 상자 {(toolbox != null ? "왼쪽" : "못 찾음")}, 물품 {kit}개, 달력 {(cal != null ? "오른쪽" : "못 찾음")}.");

            // 3. 반환 상자(오른쪽)·봉인함(왼쪽)
            var ret = BuildReturnBox(env, hr, zone);
            var seal = BuildSealBox(env, hr);
            var sealWrong = FindDeep(hr, "잘못된 처리 자리 - 봉인함 (PRC-04)");
            if (sealWrong != null && sealWrong.TryGetComponent<WrongPlaceZone>(out var wrong))
            {
                sealWrong.position = seal.transform.position + Vector3.up * (BoxInner.y * 0.6f);
                wrong.halfExtents = new Vector3(0.22f, 0.28f, 0.18f);
                wrong.correct = zone;
                flow.wrongPlaces = new[] { wrong };
                EditorUtility.SetDirty(wrong);
            }
            flow.returnBox = ret;
            log.Append(" 반환 상자·봉인함.");

            // 4. 수선 기록 메모 + 놓는 곳
            flow.recordMemo = BuildRecordMemo(hr, out var memoText);
            flow.recordMemoText = memoText;
            flow.memoZone = BuildMemoSpot(hr);
            log.Append(" 수선 기록 메모.");

            // 5. 다음 날 감사 편지: 암전 동안 반환 상자가 사라지고 그 자리에 놓인다 (NightTransition.returnRemnants)
            if (flow.transition != null)
            {
                flow.transition.returnRemnants = BuildLetter(hr);
                EditorUtility.SetDirty(flow.transition);
                log.Append(" 감사 편지.");
            }

            // 6. 힌트 마지막 단계 파티클
            var hints = Object.FindFirstObjectByType<HintDirector>(FindObjectsInactive.Include);
            if (hints != null)
            {
                var old = hints.transform.Find(HintParticleName);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
                hints.positionParticles = BuildHintParticles(hints.transform);
                EditorUtility.SetDirty(hints);
                log.Append(" 힌트 파티클.");
            }
            EditorUtility.SetDirty(pc);
            EditorUtility.SetDirty(flow);
        }

        // 바닥에서 올라오는 받침장 (작업대 높이를 따라 늘고 준다)
        static void BuildStand(Transform env, string name, float x)
        {
            float top = H + SideTopOffset;
            var go = Prim(PrimitiveType.Cube, name, env, new Vector3(x, top / 2f, SideBoxZ), new Vector3(0.40f, top, 0.32f), Mat("선반", new Color(0.42f, 0.3f, 0.2f)), true);
            go.isStatic = false;
            go.AddComponent<FloorToHeight>().topOffset = SideTopOffset;
            Undo.RegisterCreatedObjectUndo(go, "12/21 기획서");
        }

        // 뚜껑 없는 상자 몸통 (바닥 + 벽 4장). 충돌체 없음: 물건은 받침장 윗면에 얹힌다
        static Transform BuildBoxBody(Transform hr, string name, float x, Material mat)
        {
            var root = new GameObject(name).transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "12/21 기획서");
            root.SetParent(hr, false);
            root.position = new Vector3(x, H + SideTopOffset, SideBoxZ);
            var look = new GameObject("모습").transform;
            look.SetParent(root, false);
            const float w = 0.008f;
            float hx = BoxInner.x / 2f, hy = BoxInner.y, hz = BoxInner.z / 2f;
            void Wall(string n, Vector3 pos, Vector3 size) => NoCol(Child(PrimitiveType.Cube, n, look, pos, Quaternion.identity, size, mat));
            Wall("바닥", new Vector3(0f, w / 2f, 0f), new Vector3(BoxInner.x, w, BoxInner.z));
            Wall("벽 왼쪽", new Vector3(-hx, hy / 2f, 0f), new Vector3(w, hy, BoxInner.z));
            Wall("벽 오른쪽", new Vector3(hx, hy / 2f, 0f), new Vector3(w, hy, BoxInner.z));
            Wall("벽 앞", new Vector3(0f, hy / 2f, -hz), new Vector3(BoxInner.x, hy, w));
            Wall("벽 뒤", new Vector3(0f, hy / 2f, hz), new Vector3(BoxInner.x, hy, w));
            return root;
        }

        static Transform Hinge(Transform root, string name, Vector3 localPos)
        {
            var h = new GameObject(name).transform;
            h.SetParent(root, false);
            h.localPosition = localPos;
            return h;
        }

        static ProcessBox BuildReturnBox(Transform env, Transform hr, PlaceZone zone)
        {
            BuildStand(env, ReturnStandName, SideBoxX);
            var card = Mat("택배 상자 (그레이박스)", new Color(0.72f, 0.55f, 0.36f));
            var root = BuildBoxBody(hr, ReturnBoxName, SideBoxX, card);
            float hx = BoxInner.x / 2f, hy = BoxInner.y;
            // 윗날개 두 장: 양옆 경첩에서 바깥으로 젖혀진다
            var left = Hinge(root, "뚜껑 경첩 왼쪽", new Vector3(-hx, hy, 0f));
            NoCol(Child(PrimitiveType.Cube, "날개", left, new Vector3(hx / 2f, 0f, 0f), Quaternion.identity, new Vector3(hx, 0.006f, BoxInner.z), card));
            var right = Hinge(root, "뚜껑 경첩 오른쪽", new Vector3(hx, hy, 0f));
            NoCol(Child(PrimitiveType.Cube, "날개", right, new Vector3(-hx / 2f, 0f, 0f), Quaternion.identity, new Vector3(hx, 0.006f, BoxInner.z), card));

            // 처리 자리: 앉는 자리(판정점 10cm 아래)가 상자 바닥에 오게
            zone.transform.SetParent(root, true);
            zone.transform.position = root.position + new Vector3(0f, 0.11f, 0f);
            zone.tolerance = ReturnTolerance;
            // 빛 윤곽(곰 인형 모양)도 상자 안에 앉은 높이로 내린다. 뚜껑이 닫혀 있을 때 위로 나오지 않게
            var shape = zone.outline != null ? zone.outline.GetComponentInChildren<MeshFilter>(true) : null;
            if (shape != null && shape.sharedMesh != null)
            {
                var mb = shape.sharedMesh.bounds;
                float bottom = float.MaxValue;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    bottom = Mathf.Min(bottom, shape.transform.TransformPoint(corner).y);
                }
                Undo.RecordObject(zone.outline.transform, "12/21 기획서");
                zone.outline.transform.position += Vector3.up * (root.position.y + 0.01f - bottom);
                EditorUtility.SetDirty(zone.outline.transform);
            }
            EditorUtility.SetDirty(zone);

            var lamp = new GameObject("상자 빛").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0f, hy + 0.25f, 0f);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.85f, 0.55f);
            lamp.intensity = 1.2f;
            lamp.range = 0.9f;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;

            var box = root.gameObject.AddComponent<ProcessBox>();
            box.zone = zone;
            box.mouth = Hinge(root, "입구", new Vector3(0f, hy, 0f));
            box.guideLight = lamp;
            box.lids = new[]
            {
                new ProcessBox.Lid { hinge = left, openEuler = new Vector3(0f, 0f, 115f) },
                new ProcessBox.Lid { hinge = right, openEuler = new Vector3(0f, 0f, -115f) },
            };
            return box;
        }

        // 봉인함: 첫째 밤에는 처리 자리를 연결하지 않아 닫혀 있다. 둘째 밤(카메라)에서 zone·guideLight를 연결한다
        static ProcessBox BuildSealBox(Transform env, Transform hr)
        {
            BuildStand(env, SealStandName, -SideBoxX);
            var iron = Mat("봉인함", new Color(0.3f, 0.25f, 0.22f));
            var brass = Mat("봉인함 황동 (그레이박스)", new Color(0.62f, 0.47f, 0.2f));
            var root = BuildBoxBody(hr, SealBoxName, -SideBoxX, iron);
            float hy = BoxInner.y, hz = BoxInner.z / 2f;
            var lid = Hinge(root, "뚜껑 경첩", new Vector3(0f, hy, hz)); // 뒤쪽 경첩, 앞이 위로 들린다
            NoCol(Child(PrimitiveType.Cube, "뚜껑", lid, new Vector3(0f, 0.015f, -hz), Quaternion.identity, new Vector3(BoxInner.x + 0.02f, 0.03f, BoxInner.z + 0.02f), iron));
            NoCol(Child(PrimitiveType.Cube, "자물쇠", lid, new Vector3(0f, -0.02f, -BoxInner.z - 0.012f), Quaternion.identity, new Vector3(0.06f, 0.07f, 0.012f), brass));
            var box = root.gameObject.AddComponent<ProcessBox>();
            box.mouth = Hinge(root, "입구", new Vector3(0f, hy, 0f));
            box.lids = new[] { new ProcessBox.Lid { hinge = lid, openEuler = new Vector3(100f, 0f, 0f) } };
            return box;
        }

        // 평평하게 놓인 종이 위 글자. 종이의 +z가 글자 위쪽
        static TextMeshPro FlatText(string name, Transform paper, string text, float letterHeight, Vector2 size)
        {
            var t = Text(name, paper, new Vector3(0f, 0.004f, 0f), text, letterHeight, new Color(0.18f, 0.12f, 0.08f, 1f));
            t.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            t.rectTransform.sizeDelta = size;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        static Grabbable BuildRecordMemo(Transform hr, out TextMeshPro text)
        {
            var memo = NewGrabbable(MemoName, hr, new Vector3(MemoStartXZ.x, H + 0.015f, MemoStartXZ.y), Quaternion.identity, "memo", GrabCategory.Tool, 0.05f);
            Undo.RegisterCreatedObjectUndo(memo.gameObject, "12/21 기획서");
            AddBox(memo, new Vector3(0.20f, 0.02f, 0.14f)); // 종이보다 두껍게 (집기 쉽게)
            NoCol(Child(PrimitiveType.Cube, "종이", memo, Vector3.zero, Quaternion.identity, new Vector3(0.20f, 0.003f, 0.14f), Mat("메모 종이", new Color(0.92f, 0.88f, 0.78f))));
            text = FlatText("메모 글자", memo, "", 0.0095f, new Vector2(0.18f, 0.125f));
            memo.gameObject.SetActive(false); // 처리가 끝나면 GameFlow가 켠다
            return memo.GetComponent<Grabbable>();
        }

        static PlaceZone BuildMemoSpot(Transform hr)
        {
            var go = new GameObject(MemoSpotName);
            Undo.RegisterCreatedObjectUndo(go, "12/21 기획서");
            go.transform.SetParent(hr, false);
            go.transform.position = new Vector3(MemoSpotXZ.x, H + 0.012f, MemoSpotXZ.y);
            var z = go.AddComponent<PlaceZone>();
            z.acceptKey = "memo";
            z.itemId = "memo";
            z.processKind = "수선 기록";
            z.tolerance = 0.12f;
            z.raiseProcessEvent = false;
            z.useSeatRotation = true;
            z.outline = NoCol(Child(PrimitiveType.Cube, "메모 빛 윤곽", go.transform, Vector3.zero, Quaternion.identity, new Vector3(0.21f, 0.003f, 0.15f), TransparentMat("빛 윤곽", new Color(1f, 0.92f, 0.6f, 0.35f))));
            z.outline.SetActive(false);
            return z;
        }

        static GameObject BuildLetter(Transform hr)
        {
            var go = new GameObject(LetterName);
            Undo.RegisterCreatedObjectUndo(go, "12/21 기획서");
            go.transform.SetParent(hr, false);
            go.transform.SetPositionAndRotation(new Vector3(SideBoxX, H + SideTopOffset + 0.004f, SideBoxZ), Quaternion.Euler(0f, 90f, 0f)); // 가운데 선 플레이어가 오른쪽을 보고 읽는 방향
            NoCol(Child(PrimitiveType.Cube, "종이", go.transform, Vector3.zero, Quaternion.identity, new Vector3(0.28f, 0.003f, 0.20f), Mat("메모 종이", new Color(0.92f, 0.88f, 0.78f))));
            FlatText("편지 글자", go.transform, LetterText, 0.0102f, new Vector2(0.27f, 0.18f));
            go.SetActive(false);
            return go;
        }

        // 정답 위치에서 피어오르는 작은 빛 알갱이. 동시에 최대 20개, 조명 계산 없음 (72fps)
        static ParticleSystem BuildHintParticles(Transform parent)
        {
            var go = new GameObject(HintParticleName);
            Undo.RegisterCreatedObjectUndo(go, "12/21 기획서");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 1.5f;
            main.startSpeed = 0.01f;
            main.startSize = 0.01f;
            main.startColor = new Color(1f, 0.92f, 0.6f, 0.9f);
            main.maxParticles = 20;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 12f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.015f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = 0f;
            vel.y = 0.06f;
            vel.z = 0f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            fade.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = HintParticleMat();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Material HintParticleMat()
        {
            string path = $"{MatDir}/위치 안내 파티클.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // 재질별 조작음 (기획서 2.5). 지금은 이미 있는 소리로 자리를 채운 임시 연결이다. 녹음한 소리가 오면 효과음 묶음의 칸만 바꾼다
        static void AddGdd1221Sounds(SoundBank bank)
        {
            void Add(SfxKey key, string file, float volume, float jitter)
            {
                if (bank.Find(key) != null) return; // 이미 바꿔 넣은 소리는 건드리지 않는다
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{file}");
                if (clip == null) { Debug.LogWarning($"[12/21 기획서] 소리 파일 없음: {AudioDir}/{file}"); return; }
                bank.entries.Add(new SoundBank.Entry { key = key, clip = clip, volume = volume, spatial = 1f, pitchJitter = jitter });
                EditorUtility.SetDirty(bank);
            }
            Add(SfxKey.InsertCotton, "SFX_Extract.wav", 0.7f, 0.05f);  // 천 미끄러지는 소리
            Add(SfxKey.InsertButton, "SFX_Fit.wav", 0.8f, 0.02f);      // 나무 딸깍
            Add(SfxKey.StitchPull, "SFX_Extract.wav", 0.4f, 0.1f);
            Add(SfxKey.BoxClose, "SFX_Thud.wav", 0.6f, 0.02f);
            Add(SfxKey.MemoPlace, "SFX_Place.wav", 0.5f, 0.02f);
        }
    }
}
