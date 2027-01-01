using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Dokkaebi.EditorTools
{
    // 카메라 프로토타입 (WBS 계획 1 강민우 #12). 메뉴 두 개:
    //  - 시험 씬 만들기: 카메라만 따로 본다. Game_Logic은 건드리지 않고 빌드 목록에도 넣지 않는다
    //  - 열린 씬에 반영: Game_Logic의 둘째 밤에 잇는다
    //  본체 앞(+Z)이 렌즈 쪽, 뒤(-Z)가 눈을 대는 쪽. 치수는 손으로 다루기 쉽게 실물보다 조금 크게 잡은 시작값
    public static partial class GrayboxSceneBuilder
    {
        const string CameraProtoScene = "Assets/Scenes/Proto_Camera.unity";
        const string CameraSetName = "카메라 프로토타입 세트 (둘째 밤)";
        const string SealZoneName = "봉인 처리 자리 (PRC-02)";
        const string SecondNightName = "둘째 밤 카메라 연결";

        [MenuItem("도깨비/카메라 프로토타입 씬 만들기 (회색 상자)")]
        public static void BuildCameraProto()
        {
            var opened = SceneManager.GetSceneByPath(CameraProtoScene);
            if (opened.IsValid() && opened.isLoaded) { Debug.LogWarning("[카메라 시험] Proto_Camera 씬을 닫고 다른 씬을 연 뒤 실행"); return; }
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            if (rigPrefab == null) { Debug.LogError($"[카메라 시험] XR 리그 프리팹을 찾지 못함: {RigPath}"); return; }

            mats.Clear();
            EnsureFolder(MatDir);
            font = EnsureFont();
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
            var sun = new GameObject("조명").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.8f;
            sun.transform.rotation = Quaternion.Euler(50f, 20f, 0f);

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            rig.AddComponent<DirectHandSetup>();
            rig.AddComponent<NoLocomotion>();
            new GameObject("XR Interaction Manager").AddComponent<UnityEngine.XR.Interaction.Toolkit.XRInteractionManager>();

            var sfx = new GameObject("효과음").AddComponent<Sfx>();
            sfx.bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);

            var wood = Mat("카메라시험_작업대", new Color(0.42f, 0.33f, 0.26f));
            var env = new GameObject("공간").transform;
            Prim(PrimitiveType.Cube, "바닥", env, new Vector3(0f, -0.05f, 0f), new Vector3(4f, 0.1f, 4f), wood, true);
            Prim(PrimitiveType.Cube, "작업대", env, new Vector3(0f, H - 0.025f, 0.55f), new Vector3(1.4f, 0.05f, 0.7f), wood, true);

            var set = new GameObject(CameraSetName).transform;
            var proto = BuildCameraSet(set);
            var board = Text("단계 표시 (시험용)", env, new Vector3(0f, 1.45f, 1.3f), "", 0.035f, Color.white);
            board.alignment = TextAlignmentOptions.Left;
            board.rectTransform.sizeDelta = new Vector2(1.1f, 0.7f);

            proto.board = board;

            EditorSceneManager.SaveScene(scene, CameraProtoScene);
            if (previous.IsValid() && previous != scene)
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[카메라 시험] {CameraProtoScene} 저장 완료. 열고 플레이: 카메라를 쥔 손의 트리거 = 셔터, 에디터에서는 N = 다음 단계");
        }

        // 카메라 본체·렌즈·필름·사진 자리. 시험 씬과 둘째 밤이 같은 것을 쓴다 (작업대 높이 H 기준)
        static CameraProto BuildCameraSet(Transform set)
        {
            var dark = Mat("카메라시험_본체", new Color(0.22f, 0.22f, 0.24f));
            var metal = Mat("카메라시험_금속", new Color(0.62f, 0.62f, 0.65f));
            var mark = Mat("카메라시험_표시", new Color(0.85f, 0.35f, 0.2f));
            var paper = Mat("카메라시험_종이", new Color(0.9f, 0.88f, 0.82f));

            // ---- 본체 ----
            var size = new Vector3(0.15f, 0.10f, 0.06f);
            var body = NewGrabbable("카메라 본체", set, new Vector3(0f, H + 0.055f, 0.45f), Quaternion.identity, "proto_camera", GrabCategory.Item, 0.6f);
            var bodyCol = AddBox(body, size);
            // 다이얼 충돌체까지 본체 잡기로 묶이지 않게 본체 상자만 지정한다
            var bodyGrab = body.GetComponent<XRGrabInteractable>();
            bodyGrab.colliders.Clear();
            bodyGrab.colliders.Add(bodyCol);
            var bodyG = body.GetComponent<Grabbable>();
            bodyG.itemFollowPosition = 0.8f; // 눈에 대고 맞춰야 해서 곰 인형보다 덜 늦게 따라온다
            bodyG.itemFollowRotation = 0.8f;
            var shell = NoCol(Child(PrimitiveType.Cube, "모습 - 몸통", body, Vector3.zero, Quaternion.identity, size, dark));
            var hump = NoCol(Child(PrimitiveType.Cube, "모습 - 뷰파인더 창", body, new Vector3(0f, 0.035f, -0.033f), Quaternion.identity, new Vector3(0.03f, 0.02f, 0.008f), metal));
            var button = NoCol(Child(PrimitiveType.Cylinder, "모습 - 셔터 버튼", body, new Vector3(0.03f, 0.053f, 0f), Quaternion.identity, new Vector3(0.014f, 0.004f, 0.014f), mark));

            // ---- 렌즈 자리: 자리의 위(Y) = 렌즈 축(본체 앞) ----
            var alongAxis = Quaternion.FromToRotation(Vector3.up, Vector3.forward);
            var lensPivot = new GameObject("렌즈 축 (고정·초점 때 돎)").transform;
            lensPivot.SetParent(body, false);
            lensPivot.localPosition = new Vector3(0f, 0f, 0.05f);
            var mount = NoCol(Child(PrimitiveType.Cylinder, "모습 - 마운트", body, new Vector3(0f, 0f, 0.031f), alongAxis, new Vector3(0.07f, 0.002f, 0.07f), metal));
            var lensSeat = ProtoSeat("렌즈 자리", body, lensPivot.localPosition, alongAxis, "proto_lens", 0.025f, 20f, false);
            lensSeat.lockParent = lensPivot;
            lensSeat.forceJudge = true;

            var lens = NewGrabbable("렌즈", set, new Vector3(0.20f, H + 0.02f, 0.42f), Quaternion.identity, "proto_lens", GrabCategory.Part, 0.15f);
            AddBox(lens, new Vector3(0.065f, 0.036f, 0.065f));
            var lensMesh = NoCol(Child(PrimitiveType.Cylinder, "모습", lens, Vector3.zero, Quaternion.identity, new Vector3(0.065f, 0.018f, 0.065f), metal));
            var lensMark = NoCol(Child(PrimitiveType.Cube, "맞춤 표시", lens, new Vector3(0f, 0f, 0.033f), Quaternion.identity, new Vector3(0.005f, 0.03f, 0.004f), mark));

            var lensLock = ProtoDial("렌즈 고정 (60도)", body, new Vector3(0f, 0f, 0.055f), new Vector3(0.085f, 0.085f, 0.05f), Vector3.forward, lensPivot, 60f, false);
            var focus = ProtoDial("초점 링", body, new Vector3(0f, 0f, 0.055f), new Vector3(0.085f, 0.085f, 0.05f), Vector3.forward, lensPivot, 120f, false);

            // ---- 필름 ----
            var filmSeat = ProtoSeat("필름 자리", body, new Vector3(-0.05f, 0f, -0.045f), Quaternion.identity, "proto_film", 0.025f, 25f, true);
            var filmHole = NoCol(Child(PrimitiveType.Cube, "모습 - 필름실", body, new Vector3(-0.05f, 0f, -0.031f), Quaternion.identity, new Vector3(0.036f, 0.06f, 0.003f), mark));
            var film = NewGrabbable("필름", set, new Vector3(-0.17f, H + 0.03f, 0.40f), Quaternion.identity, "proto_film", GrabCategory.Part, 0.05f);
            AddBox(film, new Vector3(0.03f, 0.05f, 0.03f));
            var filmMesh = NoCol(Child(PrimitiveType.Cylinder, "모습", film, Vector3.zero, Quaternion.identity, new Vector3(0.028f, 0.025f, 0.028f), paper));

            var leverPivot = new GameObject("레버 축").transform;
            leverPivot.SetParent(body, false);
            leverPivot.localPosition = new Vector3(0.058f, 0.058f, 0f);
            var leverMesh = NoCol(Child(PrimitiveType.Cube, "모습", leverPivot, new Vector3(0f, 0f, -0.018f), Quaternion.identity, new Vector3(0.012f, 0.008f, 0.045f), metal));
            var lever = ProtoDial("필름 레버", body, new Vector3(0.058f, 0.066f, -0.012f), new Vector3(0.04f, 0.025f, 0.055f), Vector3.up, leverPivot, 45f, true);

            // ---- 뷰파인더 ----
            var eye = new GameObject("접안부").transform;
            eye.SetParent(body, false);
            eye.localPosition = new Vector3(0f, 0.035f, -0.037f);
            var view = new GameObject("뷰파인더 장면").transform;
            view.SetParent(eye, false);
            view.localPosition = new Vector3(0f, 0f, 1f);
            NoCol(Child(PrimitiveType.Cube, "배경", view, new Vector3(0f, 0f, 0.05f), Quaternion.identity, new Vector3(1f, 0.7f, 0.01f), paper));
            NoCol(Child(PrimitiveType.Cube, "틀 위", view, new Vector3(0f, 0.37f, 0f), Quaternion.identity, new Vector3(1.1f, 0.06f, 0.02f), dark));
            NoCol(Child(PrimitiveType.Cube, "틀 아래", view, new Vector3(0f, -0.37f, 0f), Quaternion.identity, new Vector3(1.1f, 0.06f, 0.02f), dark));
            NoCol(Child(PrimitiveType.Cube, "틀 왼쪽", view, new Vector3(-0.53f, 0f, 0f), Quaternion.identity, new Vector3(0.06f, 0.7f, 0.02f), dark));
            NoCol(Child(PrimitiveType.Cube, "틀 오른쪽", view, new Vector3(0.53f, 0f, 0f), Quaternion.identity, new Vector3(0.06f, 0.7f, 0.02f), dark));
            var peek = body.gameObject.AddComponent<PeekWindow>();
            peek.eyepiece = eye;
            peek.view = view.gameObject;
            peek.ghostLeft = ProtoChair("의자 윤곽 1", view, 0f, dark);
            peek.ghostRight = ProtoChair("의자 윤곽 2", view, 0.012f, metal);
            peek.hideWhilePeeking = new[]
            {
                shell.GetComponent<Renderer>(), hump.GetComponent<Renderer>(), button.GetComponent<Renderer>(), mount.GetComponent<Renderer>(),
                lensMesh.GetComponent<Renderer>(), lensMark.GetComponent<Renderer>(), filmHole.GetComponent<Renderer>(), filmMesh.GetComponent<Renderer>(),
                leverMesh.GetComponent<Renderer>()
            };

            // ---- 결과·안내 ----
            var photo = Prim(PrimitiveType.Cube, "가족사진 (자리)", set, new Vector3(0.20f, H + 0.004f, 0.66f), new Vector3(0.13f, 0.004f, 0.09f), paper, false);
            photo.isStatic = false;
            var proto = set.gameObject.AddComponent<CameraProto>();
            proto.body = bodyG;
            proto.lensSeat = lensSeat;
            proto.filmSeat = filmSeat;
            proto.lensLock = lensLock;
            proto.focusRing = focus;
            proto.filmLever = lever;
            proto.peek = peek;
            proto.photo = photo;
            return proto;
        }

        // 둘째 밤 연결: Game_Logic에 카메라 세트를 꺼 둔 채 넣고 왼쪽 봉인함에 처리 자리를 잇는다. 신주연 배치는 건드리지 않고 여러 번 실행해도 같다
        [MenuItem("도깨비/열린 씬에 카메라 프로토타입 반영 (둘째 밤, 1월 1일)")]
        public static void ApplyCameraProtoToOpenScene()
        {
            mats.Clear();
            EnsureFolder(MatDir);
            var flow = Object.FindFirstObjectByType<GameFlow>(FindObjectsInactive.Include);
            var hr = FindInScene(HeightRootName);
            var seal = hr != null ? hr.Find(SealBoxName) : null;
            if (flow == null || seal == null || !seal.TryGetComponent<ProcessBox>(out var sealBox))
            {
                Debug.LogWarning("[카메라 시험] GameFlow나 봉인함을 찾지 못함 (바꾼 것 없음). Game_Logic 씬을 열고, 봉인함이 없으면 12월 21일 기획서 반영을 먼저 실행");
                return;
            }

            foreach (var old in new[] { hr.Find(CameraSetName), seal.Find(SealZoneName), flow.transform.Find(SecondNightName) })
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            var set = new GameObject(CameraSetName).transform;
            Undo.RegisterCreatedObjectUndo(set.gameObject, "카메라 프로토타입");
            set.SetParent(hr, false);
            var proto = BuildCameraSet(set);
            set.gameObject.SetActive(false); // 둘째 밤이 되면 SecondNightCamera가 켠다

            // 봉인함 처리 자리. 부탁 전에는 active가 꺼져 있어 첫째 밤에는 지금처럼 닫혀 있다
            var zoneGo = new GameObject(SealZoneName);
            Undo.RegisterCreatedObjectUndo(zoneGo, "카메라 프로토타입");
            zoneGo.transform.SetParent(seal, false);
            zoneGo.transform.localPosition = new Vector3(0f, 0.11f, 0f);
            var seat = new GameObject("놓이는 자리").transform;
            seat.SetParent(zoneGo.transform, false);
            seat.localPosition = new Vector3(0f, -0.05f, 0f);
            var zone = zoneGo.AddComponent<PlaceZone>();
            zone.acceptKey = "proto_camera";
            zone.itemId = "camera";
            zone.processKind = "봉인";
            zone.tolerance = ReturnTolerance;
            zone.seat = seat;
            zone.raiseProcessEvent = false; // 저장은 곰 인형까지만 안다. 정식 카메라 데이터가 생기면 켠다

            var lamp = new GameObject("봉인함 빛").AddComponent<Light>();
            lamp.transform.SetParent(zoneGo.transform, false);
            lamp.transform.localPosition = new Vector3(0f, BoxInner.y + 0.14f, 0f);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.85f, 0.55f);
            lamp.intensity = 1.2f;
            lamp.range = 0.9f;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            Undo.RecordObject(sealBox, "카메라 프로토타입");
            sealBox.zone = zone;
            sealBox.guideLight = lamp;
            EditorUtility.SetDirty(sealBox);

            var link = new GameObject(SecondNightName).AddComponent<SecondNightCamera>();
            Undo.RegisterCreatedObjectUndo(link.gameObject, "카메라 프로토타입");
            link.transform.SetParent(flow.transform, false);
            link.proto = proto;
            link.sealZone = zone;

            AssetDatabase.SaveAssets();
            var scene = flow.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[카메라 시험] 둘째 밤에 카메라 프로토타입 연결, 봉인함 처리 자리 추가. 저장: {scene.path}");
        }

        static FitSocket ProtoSeat(string name, Transform parent, Vector3 localPos, Quaternion localRot, string key, float posTol, float angTol, bool twoSided)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var s = go.AddComponent<FitSocket>();
            s.acceptKey = key;
            s.positionTolerance = posTol;
            s.angleMode = AngleMode.Tilt;
            s.angleTolerance = angTol;
            s.tiltTwoSided = twoSided;
            s.itemId = ""; // 수선 기록·이벤트에 남기지 않는다 (곰 인형 흐름과 분리)
            return s;
        }

        static TurnDial ProtoDial(string name, Transform body, Vector3 localPos, Vector3 size, Vector3 axis, Transform visual, float max, bool spring)
        {
            var go = new GameObject(name);
            go.transform.SetParent(body, false);
            go.transform.localPosition = localPos;
            var col = go.AddComponent<BoxCollider>();
            col.size = size;
            var grip = go.AddComponent<XRSimpleInteractable>();
            grip.colliders.Clear();
            grip.colliders.Add(col);
            var d = go.AddComponent<TurnDial>();
            d.axis = axis;
            d.visual = visual;
            d.maxAngle = max;
            d.returnOnRelease = spring;
            return d;
        }

        static Transform ProtoChair(string name, Transform view, float z, Material mat)
        {
            var t = new GameObject(name).transform;
            t.SetParent(view, false);
            t.localPosition = new Vector3(0f, -0.08f, z);
            NoCol(Child(PrimitiveType.Cube, "좌판", t, Vector3.zero, Quaternion.identity, new Vector3(0.36f, 0.03f, 0.008f), mat));
            NoCol(Child(PrimitiveType.Cube, "등받이", t, new Vector3(0f, 0.15f, 0f), Quaternion.identity, new Vector3(0.36f, 0.03f, 0.008f), mat));
            foreach (float x in new[] { -0.165f, 0.165f })
            {
                NoCol(Child(PrimitiveType.Cube, "기둥", t, new Vector3(x, 0.075f, 0f), Quaternion.identity, new Vector3(0.02f, 0.15f, 0.008f), mat));
                NoCol(Child(PrimitiveType.Cube, "다리", t, new Vector3(x, -0.08f, 0f), Quaternion.identity, new Vector3(0.02f, 0.15f, 0.008f), mat));
            }
            return t;
        }
    }
}
