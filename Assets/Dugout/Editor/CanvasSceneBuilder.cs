using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

namespace Dugout.Editor
{
    // One-time authoring tool, not a runtime UI generator. Existing assets are NEVER regenerated.
    public static class CanvasSceneBuilder
    {
        public const string PrefabRoot = "Assets/Dugout/Prefabs/Canvas";
        public const string CanvasPath = PrefabRoot + "/DugoutCanvas.prefab";
        static readonly Color Background = Hex("0b1720"), Panel = Hex("152733"), Teal = Hex("67d6c0"), Muted = Hex("a8bbc6"), Ink = Hex("ebf3f6");
        static CanvasCard cardPrefab, playerPrefab, infoPrefab, orderPrefab;
        static CanvasSlot friendlyPrefab, enemyPrefab;
        static Font editorFont;

        [MenuItem("Dugout/Open Editable Canvas Scene")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            PreserveDirtyScenes();
            Folder(PrefabRoot); Folder("Assets/Dugout/Resources"); Folder("Assets/Dugout/Scenes/Archive");
            var scene = EditorSceneManager.OpenScene(DugoutSetup.ScenePath, OpenSceneMode.Single);
            const string backup = "Assets/Dugout/Scenes/Archive/DugoutHeroes-CodeUI.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(backup) == null && !AssetDatabase.CopyAsset(DugoutSetup.ScenePath, backup)) throw new IOException("Could not preserve the code UI scene.");
            Asset<DugoutBalance>("Assets/Dugout/Resources/DugoutBalance.asset");
            Asset<SchoolCatalog>("Assets/Dugout/Resources/SchoolCatalog.asset");
            EnsurePrefabs();
            var existing = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CanvasApp>(true)).FirstOrDefault();
            if (existing == null)
            {
                foreach (var old in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DugoutApp>(true)))
                { Undo.RecordObject(old.gameObject, "Preserve legacy UI"); old.gameObject.SetActive(false); }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath), scene);
                instance.name = "Dugout Canvas"; existing = instance.GetComponent<CanvasApp>();
                Undo.RegisterCreatedObjectUndo(instance, "Create editable Dugout UI");
            }
            if (!scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EventSystem>(true)).Any())
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                SceneManager.MoveGameObjectToScene(events, scene);
                Undo.RegisterCreatedObjectUndo(events, "Create UI input");
            }
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(DugoutSetup.ScenePath);
            var otherScenes = EditorBuildSettings.scenes.Where(s => s.path != DugoutSetup.ScenePath).ToList();
            otherScenes.Insert(0, new EditorBuildSettingsScene(DugoutSetup.ScenePath, true)); EditorBuildSettings.scenes = otherScenes.ToArray();
            existing.GetComponent<CanvasFont>().Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            UnityEditor.Selection.activeGameObject = existing.gameObject;
            CanvasAppInspector.FrameCanvas(existing);
            Debug.Log("Editable Canvas installed. Expand Dugout Canvas / Pages. Layouts and templates are persistent scene/prefab assets.");
        }
        static void EnsurePrefabs()
        {
            const string fontPath = "Assets/Dugout/Fonts/NanumGothic-Regular.ttf";
            editorFont = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (editorFont == null)
                throw new InvalidOperationException("The bundled Korean font is missing: " + fontPath);
            cardPrefab = EnsureCard("ActionCard", 200, true);
            playerPrefab = EnsureCard("PlayerCard", 210, true);
            infoPrefab = EnsureCard("InfoCard", 96, false);
            orderPrefab = EnsureCard("OrderCard", 200, true);
            friendlyPrefab = EnsureSlot("FriendlySlot", false); enemyPrefab = EnsureSlot("EnemySlot", true);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath) != null) return;
            var root = new GameObject("Dugout Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1600, 1000); scaler.matchWidthOrHeight = .5f;
                var app = root.AddComponent<CanvasApp>();
                app.balance = AssetDatabase.LoadAssetAtPath<DugoutBalance>("Assets/Dugout/Resources/DugoutBalance.asset");
                app.schools = AssetDatabase.LoadAssetAtPath<SchoolCatalog>("Assets/Dugout/Resources/SchoolCatalog.asset");
                Stretch(PanelObject(root.transform, "Background", Background), 0, 0, 1, 1);
                var sidebar = PanelObject(root.transform, "Sidebar", Hex("101f29")); Stretch(sidebar, 0, 0, 0, 1); sidebar.sizeDelta = new Vector2(220, 0); sidebar.pivot = new Vector2(0, .5f);
                Label(sidebar, "Brand", "DH", 36, Teal, 24, 24, 170, 58);
                Label(sidebar, "GameName", "더그아웃 히어로즈", 22, Ink, 24, 95, 176, 76);
                Label(sidebar, "ClubLabel", "CLUB MANAGEMENT", 12, Muted, 24, 185, 176, 26);
                string[] labels = { "01  구단 홈", "02  선수단", "03  학교 대결", "04  시즌 일정", "05  학교 성장" };
                for (int i = 0; i < labels.Length; i++) Command(sidebar, "Nav_" + (ClubPage)i, labels[i], ClubCommand.Navigate, 16, 228 + 65 * i, 188, 52, (ClubPage)i);
                Command(sidebar, "Save", "저장하기", ClubCommand.Save, 16, 650, 188, 48);
                Command(sidebar, "Help", "도움말", ClubCommand.Help, 16, 710, 188, 48);
                Label(sidebar, "Version", "v0.6 / EDITABLE CANVAS", 12, Muted, 24, 784, 180, 40);
                var header = PanelObject(root.transform, "Topbar", Hex("0e1d27")); Stretch(header, 0, 1, 1, 1); header.offsetMin = new Vector2(220, -88); header.offsetMax = Vector2.zero;
                app.resources = Label(header, "Resources (dynamic)", "1년  1학기  1주     운영비 800     재료 12     준비 3/3", 21, Ink, 28, 20, 1240, 48);
                var pagesRoot = Rect(root.transform, "Pages"); Stretch(pagesRoot, 0, 0, 1, 1); pagesRoot.offsetMin = new Vector2(250, 26); pagesRoot.offsetMax = new Vector2(-30, -114);
                app.pages = new CanvasPage[6];
                string[] pageNames = { "구단 홈", "선수단", "학교 대결", "시즌 일정", "학교 성장", "전투" };
                for (int i = 0; i < 6; i++)
                {
                    var rect = Rect(pagesRoot, ((ClubPage)i).ToString()); Stretch(rect, 0, 0, 1, 1);
                    var page = rect.gameObject.AddComponent<CanvasPage>(); page.page = (ClubPage)i;
                    page.heading = Label(rect, "Title (editable)", pageNames[i], 34, Ink, 0, 0, 780, 54);
                    page.summary = Label(rect, "Summary (dynamic)", "실행 전 편집용 미리보기 · 제목, 버튼, 카드와 배경을 직접 선택해서 수정하세요.", 17, Muted, 0, 65, 1250, 108);
                    app.pages[i] = page;
                    if (i == 5) app.battleView = BuildBattle(rect, page);
                    else
                    {
                        float top = i == 0 ? 400 : i == 1 ? 350 : i == 2 || i == 3 ? 240 : 195;
                        page.list = Scroll(rect, "Content", 0, 0, 1, 1, new Vector2(0, 0), new Vector2(0, -top), i == 1 ? playerPrefab : cardPrefab);
                        Sample(page.list, i == 1 ? "강태오 · 선수 카드" : i == 2 ? "철벽고 · 수비형" : i == 4 ? "전문 타격 훈련 [잠김]" : "편집 가능한 카드", "이 항목은 프리팹 인스턴스입니다. 모양은 프리팹에서, 내용은 게임 데이터에서 관리합니다.", "샘플 데이터는 실제 저장 데이터를 변경하지 않습니다.");
                    }
                    page.gameObject.SetActive(i == 0);
                }
                BuildHome(app.pages[0]); BuildRoster(app.pages[1]);
                Command(app.pages[2].transform, "ScheduledMatch", "이번 주 정규경기 준비", ClubCommand.ScheduledMatch, 0, 172, 330, 48);
                Command(app.pages[2].transform, "Transfers", "전학 제안 확인", ClubCommand.Transfers, 350, 172, 240, 48);
                Command(app.pages[3].transform, "AdvanceWeek", "주간 정산 / 다음 주", ClubCommand.AdvanceWeek, 0, 172, 330, 48);
                app.modal = BuildModal(root.transform);
                var notice = PanelObject(root.transform, "Notification", Hex("254c45")); Stretch(notice, 0, 0, 1, 0); notice.offsetMin = new Vector2(250, 16); notice.offsetMax = new Vector2(-30, 94);
                app.notificationPanel = notice.gameObject; app.notification = Label(notice, "Message (dynamic)", "알림 메시지", 19, Ink, 16, 10, 1200, 58); notice.gameObject.SetActive(false);
                foreach (var command in root.GetComponentsInChildren<CanvasCommand>(true))
                { command.owner = app; UnityEventTools.AddPersistentListener(command.button.onClick, command.Invoke); }
                root.AddComponent<CanvasFont>().fallbackFont = editorFont;
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        static void BuildHome(CanvasPage page)
        {
            var p = page.transform;
            string[] names = { "개인 훈련", "합동 훈련", "휴식", "스카우트", "상대 분석", "정규경기 준비", "관람 초대", "조용히 축하", "다음 주" };
            ClubCommand[] actions = { ClubCommand.Train, ClubCommand.JointTrain, ClubCommand.Rest, ClubCommand.Scout, ClubCommand.Analyze, ClubCommand.ScheduledMatch, ClubCommand.Invite, ClubCommand.DeclineRomance, ClubCommand.AdvanceWeek };
            for (int i = 0; i < actions.Length; i++) Command(p, actions[i].ToString(), names[i], actions[i], (i % 3) * 238, 185 + (i / 3) * 66, 220, 52);
            var diamond = BuildDiamond(p, "HomeGround (editable Images)"); Stretch(diamond, .6f, .56f, 1, .82f);
        }
        static void BuildRoster(CanvasPage page)
        {
            page.formation = new Button[8]; page.formationLabels = new Text[8];
            for (int i = 0; i < 8; i++)
            {
                var button = MakeButton(page.transform, "Formation_" + i, i < 6 ? (i < 3 ? "전열 " : "후열 ") + (i % 3 + 1) + "\n선수 배치" : "대기 " + (i - 5), i < 6 ? i % 3 * 215 : 670 + (i - 6) * 210, i < 6 ? 185 + i / 3 * 68 : 185, 200, 58);
                page.formation[i] = button; page.formationLabels[i] = button.GetComponentInChildren<Text>();
            }
        }
        static CanvasBattleView BuildBattle(RectTransform parent, CanvasPage page)
        {
            page.heading.gameObject.SetActive(false); page.summary.gameObject.SetActive(false);
            var view = parent.gameObject.AddComponent<CanvasBattleView>();
            view.matchTitle = Label(parent, "MatchTitle", "한울고 vs 균형고", 30, Ink, 0, 0, 650, 52);
            view.phase = Label(parent, "Phase", "ROUND 01 · 구역 1/1 · 작전 계획", 17, Muted, 0, 54, 640, 30);
            view.ap = Label(parent, "AP", "AP 3/6 · 예약 0", 25, Teal, 800, 0, 480, 52);
            var field = BuildDiamond(parent, "BattleField (editable Images)"); Stretch(field, 0, .47f, .72f, .86f);
            var positions = Rect(field, "Slots"); Stretch(positions, .025f, .02f, .975f, .98f);
            view.slots = new CanvasSlot[12];
            for (int team = 0; team < 2; team++) for (int slot = 0; slot < 6; slot++)
            {
                bool enemy = team == 1;
                var obj = (GameObject)PrefabUtility.InstantiatePrefab((enemy ? enemyPrefab : friendlyPrefab).gameObject);
                obj.transform.SetParent(positions, false); obj.name = (enemy ? "Enemy_" : "Friendly_") + (slot < 3 ? "Front_" : "Back_") + (slot % 3 + 1);
                var rect = (RectTransform)obj.transform;
                float y = enemy ? (slot < 3 ? .56f : .80f) : slot < 3 ? .32f : .08f;
                rect.anchorMin = new Vector2(.03f + slot % 3 * .33f, y); rect.anchorMax = new Vector2(.31f + slot % 3 * .33f, y + .20f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var component = obj.GetComponent<CanvasSlot>(); component.enemy = enemy; component.slot = slot; view.slots[team * 6 + slot] = component;
            }
            Label(parent, "IntentHeading", "상대 행동 예고", 22, Ink, 0, 0, 300, 35).rectTransform.SetParent(parent, false);
            var intentHeading = parent.Find("IntentHeading").GetComponent<RectTransform>(); Stretch(intentHeading, .75f, .86f, 1, .92f);
            view.intents = Scroll(parent, "EnemyIntents", .75f, .47f, 1, .86f, Vector2.zero, Vector2.zero, infoPrefab);
            for (int i = 0; i < 5; i++) Sample(view.intents, "상대 선수 " + (i + 1), "직구 → 전열 1 · AP 1", "");
            view.chemistry = Label(parent, "Chemistry", "아군 케미: 투수 · 포수", 16, Teal, 0, 0, 1000, 38); Stretch(view.chemistry.rectTransform, 0, .42f, .72f, .47f);
            var commandPanel = PanelObject(parent, "Commands", Panel); Stretch(commandPanel, 0, .17f, .72f, .41f);
            view.selectedPlayer = Label(commandPanel, "SelectedPlayer", "선수의 명령", 22, Ink, 16, 10, 770, 36);
            view.commandDescription = Label(commandPanel, "Description", "아군 칸 → 명령 → 대상 칸 → 실행", 16, Muted, 16, 0, 760, 45); Stretch(view.commandDescription.rectTransform, .02f, .02f, .98f, .24f);
            view.skills = new Button[9]; view.skillLabels = new Text[9]; view.skillSelected = new GameObject[9];
            for (int i = 0; i < 9; i++)
            {
                var button = MakeButton(commandPanel, "Command_" + i, i == 0 ? "기본 공격 0 AP" : "명령", 0, 0, 160, 44);
                var rect = (RectTransform)button.transform; float x = .02f + i % 5 * .195f, y = i < 5 ? .53f : .29f;
                Stretch(rect, x, y, x + .18f, y + .20f);
                view.skills[i] = button; view.skillLabels[i] = button.GetComponentInChildren<Text>(); view.skillSelected[i] = Selection(rect);
            }
            view.orders = Scroll(parent, "FriendlyOrders", .75f, .17f, 1, .41f, Vector2.zero, Vector2.zero, orderPrefab);
            Sample(view.orders, "1. 선수 이름", "기본 공격 · AP 0", "실행 순서 ↑ ↓ / 취소");
            view.log = Scroll(parent, "BattleLog", 0, .075f, .72f, .15f, Vector2.zero, Vector2.zero, infoPrefab);
            Sample(view.log, "경기 기록", "전투 로그를 스크롤로 확인합니다.", "");
            var footer = Rect(parent, "Footer"); Stretch(footer, 0, 0, 1, .065f);
            Command(footer, "Roster", "출전 현황", ClubCommand.BattleRoster, 0, 0, 180, 48);
            view.fillWait = Command(footer, "FillWait", "미지정 선수 대기", ClubCommand.FillWait, 200, 0, 225, 48);
            view.execute = Command(footer, "Execute", "명령 일괄 실행", ClubCommand.Execute, 445, 0, 230, 48);
            view.continueButton = Command(footer, "Continue", "다음 단계", ClubCommand.BattleContinue, 700, 0, 200, 48); view.continueLabel = view.continueButton.GetComponentInChildren<Text>();
            return view;
        }
        static CanvasModal BuildModal(Transform parent)
        {
            var overlay = PanelObject(parent, "Modal", new Color(0, 0, 0, .78f)); Stretch(overlay, 0, 0, 1, 1); overlay.GetComponent<Image>().raycastTarget = true;
            var panel = PanelObject(overlay, "Dialog", Panel); Stretch(panel, .20f, .04f, .87f, .96f);
            var modal = overlay.gameObject.AddComponent<CanvasModal>();
            modal.title = Label(panel, "Title (dynamic)", "훈련 / 선수 상세 / 경기 결과", 27, Ink, 24, 18, 900, 52);
            modal.description = Label(panel, "Description (dynamic)", "선택 화면 안내", 17, Muted, 24, 80, 900, 106);
            modal.list = Scroll(panel, "Choices", 0, 0, 1, 1, new Vector2(24, 86), new Vector2(-24, -188), cardPrefab);
            modal.scroll = modal.list.GetComponentInParent<ScrollRect>();
            Sample(modal.list, "선택 항목", "선수나 능력치에 따른 설명", "");
            var footer = Rect(panel, "Footer"); Stretch(footer, 0, 0, 1, 0); footer.offsetMin = new Vector2(24, 16); footer.offsetMax = new Vector2(-24, 70);
            modal.close = MakeButton(footer, "Close", "닫기", 0, 0, 180, 50);
            modal.confirm = MakeButton(footer, "Confirm", "선택 확정", 210, 0, 330, 50); modal.confirmLabel = modal.confirm.GetComponentInChildren<Text>();
            overlay.gameObject.SetActive(false); return modal;
        }
        static CanvasCard EnsureCard(string name, float height, bool actions)
        {
            string path = PrefabRoot + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing.GetComponent<CanvasCard>();
            var rect = PanelObject(null, name, Panel); rect.sizeDelta = new Vector2(760, height);
            try
            {
                var layout = rect.gameObject.AddComponent<LayoutElement>(); layout.minHeight = height; layout.preferredHeight = height;
                var view = rect.gameObject.AddComponent<CanvasCard>();
                view.title = Label(rect, "Title (dynamic)", "카드 제목", actions ? 22 : 17, Ink, 16, 9, 720, 32);
                Stretch(view.title.rectTransform, 0, 1, 1, 1); view.title.rectTransform.offsetMin = new Vector2(16, -43); view.title.rectTransform.offsetMax = new Vector2(-16, -9);
                view.body = Label(rect, "Body (dynamic)", "설명과 수치", actions ? 17 : 15, Muted, 16, 47, 720, actions ? 60 : 40);
                Stretch(view.body.rectTransform, 0, 1, 1, 1); view.body.rectTransform.offsetMin = new Vector2(16, actions ? -108 : -85); view.body.rectTransform.offsetMax = new Vector2(-16, -44);
                view.detail = Label(rect, "Detail (dynamic)", "부가 정보", 14, Teal, 16, 111, 720, 33);
                Stretch(view.detail.rectTransform, 0, 1, 1, 1); view.detail.rectTransform.offsetMin = new Vector2(16, -144); view.detail.rectTransform.offsetMax = new Vector2(-16, -111);
                if (!actions) view.detail.gameObject.SetActive(false);
                if (actions)
                {
                    var row = Rect(rect, "Actions"); Stretch(row, 0, 0, 1, 0); row.offsetMin = new Vector2(12, 8); row.offsetMax = new Vector2(-12, 46);
                    var buttons = new Button[3];
                    for (int i = 0; i < 3; i++)
                    { buttons[i] = MakeButton(row, "Action" + (i + 1), i == 0 ? "선택" : i == 1 ? "보조" : "취소", 0, 0, 160, 38); Stretch((RectTransform)buttons[i].transform, i * .333f, 0, (i + 1) * .333f - .025f, 1); }
                    view.primary = buttons[0]; view.secondary = buttons[1]; view.tertiary = buttons[2];
                    view.primaryLabel = buttons[0].GetComponentInChildren<Text>(); view.secondaryLabel = buttons[1].GetComponentInChildren<Text>(); view.tertiaryLabel = buttons[2].GetComponentInChildren<Text>();
                }
                view.selection = Selection(rect);
                rect.gameObject.AddComponent<CanvasFont>().fallbackFont = editorFont;
                return PrefabUtility.SaveAsPrefabAsset(rect.gameObject, path).GetComponent<CanvasCard>();
            }
            finally { UnityEngine.Object.DestroyImmediate(rect.gameObject); }
        }
        static CanvasSlot EnsureSlot(string name, bool enemy)
        {
            string path = PrefabRoot + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing.GetComponent<CanvasSlot>();
            var root = PanelObject(null, name, enemy ? Hex("4b2c30") : Hex("1c4945")); root.sizeDelta = new Vector2(245, 92);
            try
            {
                var slot = root.gameObject.AddComponent<CanvasSlot>(); slot.enemy = enemy;
                slot.button = root.gameObject.AddComponent<Button>(); slot.button.targetGraphic = root.GetComponent<Image>(); root.GetComponent<Image>().raycastTarget = true;
                slot.playerName = Label(root, "PlayerName", enemy ? "상대 선수" : "아군 선수", 19, Ink, 9, 2, 140, 27);
                slot.position = Label(root, "Position", "투수", 14, Teal, 155, 5, 78, 25);
                slot.health = Label(root, "HP", "120 / 120", 14, Ink, 9, 33, 190, 22);
                slot.status = Label(root, "Status", "표식 0 · 보호 0%", 12, Muted, 9, 60, 227, 23);
                Stretch(slot.playerName.rectTransform, .04f, .62f, .66f, .98f); slot.playerName.fontSize = 16;
                Stretch(slot.position.rectTransform, .68f, .62f, .96f, .98f); slot.position.fontSize = 12;
                Stretch(slot.health.rectTransform, .04f, .33f, .96f, .63f); slot.health.fontSize = 12;
                Stretch(slot.status.rectTransform, .04f, .06f, .96f, .34f); slot.status.fontSize = 10;
                var fill = PanelObject(root, "HealthFill", enemy ? Hex("ef9c91") : Teal); Stretch(fill, .04f, .01f, .96f, .045f);
                slot.healthFill = fill.GetComponent<Image>(); slot.healthFill.type = Image.Type.Filled; slot.healthFill.fillMethod = Image.FillMethod.Horizontal; slot.healthFill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                slot.selected = Selection(root); slot.target = Selection(root, "TargetHighlight", Hex("ecd092"));
                root.gameObject.AddComponent<CanvasFont>().fallbackFont = editorFont;
                return PrefabUtility.SaveAsPrefabAsset(root.gameObject, path).GetComponent<CanvasSlot>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }
        static RectTransform BuildDiamond(Transform parent, string name)
        {
            var field = PanelObject(parent, name, Hex("163c37")); field.gameObject.AddComponent<RectMask2D>();
            for (int i = 0; i < 7; i++)
            { var stripe = PanelObject(field, "GrassStripe_" + i, i % 2 == 0 ? Hex("204b42") : Hex("1b433d")); Stretch(stripe, 0, i / 7f, 1, (i + 1) / 7f); }
            var diamond = PanelObject(field, "InfieldDirt", Hex("77634b")); Stretch(diamond, .37f, .18f, .63f, .82f); diamond.localRotation = Quaternion.Euler(0, 0, 45);
            var inner = PanelObject(diamond, "InfieldGrass", Hex("335a43")); Stretch(inner, .12f, .12f, .88f, .88f);
            for (int i = 0; i < 4; i++)
            { var plate = PanelObject(diamond, "Base_" + i, Hex("e6e0bd")); plate.anchorMin = plate.anchorMax = i == 0 ? Vector2.zero : i == 1 ? Vector2.right : i == 2 ? Vector2.one : Vector2.up; plate.sizeDelta = new Vector2(10, 10); plate.anchoredPosition = Vector2.zero; }
            return field;
        }
        static CanvasList Scroll(Transform parent, string name, float x0, float y0, float x1, float y1, Vector2 min, Vector2 max, CanvasCard template)
        {
            var rect = Rect(parent, name); Stretch(rect, x0, y0, x1, y1); rect.offsetMin = min; rect.offsetMax = max;
            var scroll = rect.gameObject.AddComponent<ScrollRect>(); scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 36; scroll.movementType = ScrollRect.MovementType.Clamped;
            var viewport = PanelObject(rect, "Viewport", new Color(0, 0, 0, .02f)); Stretch(viewport, 0, 0, 1, 1); viewport.offsetMax = new Vector2(-14, 0); viewport.GetComponent<Image>().raycastTarget = true; viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Items"); Stretch(content, 0, 1, 1, 1); content.pivot = new Vector2(.5f, 1);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>(); layout.spacing = 12; layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content;
            var track = PanelObject(rect, "Scrollbar", Hex("101f29")); Stretch(track, 1, 0, 1, 1); track.offsetMin = new Vector2(-10, 0); track.offsetMax = Vector2.zero;
            var handle = PanelObject(track, "Handle", Hex("4b716c")); Stretch(handle, 0, 0, 1, 1); handle.GetComponent<Image>().raycastTarget = true;
            var scrollbar = track.gameObject.AddComponent<Scrollbar>(); scrollbar.direction = Scrollbar.Direction.BottomToTop; scrollbar.handleRect = handle; scrollbar.targetGraphic = handle.GetComponent<Image>(); scroll.verticalScrollbar = scrollbar;
            var list = content.gameObject.AddComponent<CanvasList>(); list.itemPrefab = template; return list;
        }
        static void Sample(CanvasList list, string title, string body, string detail)
        {
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(list.itemPrefab.gameObject); obj.transform.SetParent(list.transform, false);
            var card = obj.GetComponent<CanvasCard>(); card.title.text = title; card.body.text = body; card.detail.text = detail;
            list.items.Add(card);
        }
        static CanvasCommand Command(Transform parent, string name, string label, ClubCommand command, float x, float y, float width, float height, ClubPage page = ClubPage.Home)
        {
            var button = MakeButton(parent, name, label, x, y, width, height);
            var binding = button.gameObject.AddComponent<CanvasCommand>(); binding.button = button; binding.command = command; binding.page = page; return binding;
        }
        static Button MakeButton(Transform parent, string name, string label, float x, float y, float width, float height)
        {
            var rect = PanelObject(parent, name, Hex("25454d")); Position(rect, x, y, width, height); rect.GetComponent<Image>().raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = rect.GetComponent<Image>();
            var colors = button.colors; colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f); colors.pressedColor = new Color(.7f, .95f, .88f); colors.disabledColor = new Color(.48f, .48f, .48f); button.colors = colors;
            var text = Label(rect, "Label (editable)", label, 17, Ink, 8, 2, width - 16, height - 4); Stretch(text.rectTransform, 0, 0, 1, 1); text.rectTransform.offsetMin = new Vector2(6, 2); text.rectTransform.offsetMax = new Vector2(-6, -2); text.alignment = TextAnchor.MiddleCenter;
            return button;
        }
        static GameObject Selection(RectTransform parent, string name = "SelectedHighlight", Color? color = null)
        {
            var bar = PanelObject(parent, name, color ?? Teal); Stretch(bar, 0, 0, 0, 1); bar.offsetMax = new Vector2(4, 0); bar.gameObject.SetActive(false); return bar.gameObject;
        }
        static Text Label(Transform parent, string name, string text, int size, Color color, float x, float y, float width, float height)
        {
            var rect = Rect(parent, name); Position(rect, x, y, width, height);
            var label = rect.gameObject.AddComponent<Text>(); label.font = editorFont; label.text = text; label.fontSize = size; label.color = color;
            label.alignment = TextAnchor.UpperLeft; label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate; label.raycastTarget = false;
            return label;
        }
        static RectTransform PanelObject(Transform parent, string name, Color color)
        {
            var rect = Rect(parent, name); var image = rect.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return rect;
        }
        static RectTransform Rect(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); if (parent != null) rect.SetParent(parent, false); return rect;
        }
        static void Position(RectTransform rect, float x, float y, float width, float height)
        { rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height); }
        static void Stretch(RectTransform rect, float x0, float y0, float x1, float y1)
        { rect.anchorMin = new Vector2(x0, y0); rect.anchorMax = new Vector2(x1, y1); rect.offsetMin = rect.offsetMax = Vector2.zero; }
        static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color color); return color; }
        static void Folder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; Folder(Path.GetDirectoryName(path).Replace('\\', '/')); AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path)); }
        static T Asset<T>(string path) where T : ScriptableObject
        { var existing = AssetDatabase.LoadAssetAtPath<T>(path); if (existing != null) return existing; var asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); return asset; }
        static void PreserveDirtyScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i); if (!scene.isLoaded || !scene.isDirty) continue;
                string path = scene.path;
                if (string.IsNullOrEmpty(path)) { Folder("Assets/Dugout/Scenes"); path = AssetDatabase.GenerateUniqueAssetPath("Assets/Dugout/Scenes/PreservedUntitledScene.unity"); }
                if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Could not preserve " + scene.name);
            }
        }
    }
}
