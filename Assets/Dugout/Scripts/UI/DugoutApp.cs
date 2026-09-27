using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dugout
{
    [RequireComponent(typeof(UIDocument))]
    public partial class DugoutApp : MonoBehaviour
    {
        [NonSerialized] public GameSave save;
        public string CurrentPage => currentPage;
        public CampaignState State => save.campaign;
        public BattleState Battle => save != null && save.inBattle ? save.battle : null;
        CampaignEngine campaign;
        VisualElement root, app, main, overlay;
        string currentPage = "home", selectedPlayer, selectedActionTarget;
        SkillId? selectedSkill;
        bool resolving;
        Font runtimeFont;
        float toastUntil;
        string toastMessage;

        void OnEnable()
        {
            Application.targetFrameRate = 60;
            save = SaveStore.Load() ?? new GameSave { campaign = CampaignEngine.NewGame() };
            campaign = new CampaignEngine(State);
            var document = GetComponent<UIDocument>();
            if (document.panelSettings == null)
            {
                var settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                settings.referenceResolution = new Vector2Int(1600, 1000);
                settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                settings.match = 0.5f;
                document.panelSettings = settings;
            }
            root = document.rootVisualElement;
            root.style.flexGrow = 1;
            runtimeFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Arial" }, 18);
            root.style.unityFontDefinition = FontDefinition.FromFont(runtimeFont);
            var sheet = Resources.Load<StyleSheet>("DugoutTheme");
            if (sheet != null) root.styleSheets.Add(sheet);
            if (Battle != null) currentPage = "battle";
            Render();
            if (Battle != null && (Battle.phase == BattlePhase.FriendlyResolution || Battle.phase == BattlePhase.EnemyResolution)) StartCoroutine(ResolveActions());
        }

        void OnDisable()
        {
            StopAllCoroutines();
            resolving = false;
            if (save != null) SaveStore.Save(save);
        }

        void Update()
        {
            if (toastUntil > 0 && Time.unscaledTime >= toastUntil)
            {
                toastUntil = 0;
                toastMessage = null;
                root?.Q("toast")?.RemoveFromHierarchy();
            }
        }

        public void Render()
        {
            if (root == null || save == null) return;
            root.Clear();
            overlay = null;
            app = Box(root, "app");
            Sidebar(app);
            main = Box(app, "main");
            Topbar(main);
            if (Battle != null) BattlePage(main);
            else
            {
                var scroll = new ScrollView(ScrollViewMode.Vertical);
                scroll.AddToClassList("page-scroll");
                main.Add(scroll);
                var page = Box(scroll, "page");
                switch (currentPage)
                {
                    case "roster": RosterPage(page); break;
                    case "schools": SchoolsPage(page); break;
                    case "calendar": CalendarPage(page); break;
                    case "alumni": AlumniPage(page); break;
                    default: HomePage(page); break;
                }
            }
            if (!string.IsNullOrEmpty(toastMessage)) DrawToast();
        }

        void Sidebar(VisualElement parent)
        {
            var side = Box(parent, "sidebar");
            Text(side, "DH", "brand-mark");
            Text(side, "더그아웃 히어로즈", "brand").style.fontSize = 18;
            Text(side, "DUGOUT HEROES", "eyebrow");
            Text(side, "CLUB MANAGEMENT", "nav-label");
            Nav(side, "01   구단 홈", "home");
            Nav(side, "02   선수단", "roster");
            Nav(side, "03   학교 대결", "schools");
            Nav(side, "04   시즌 일정", "calendar");
            Nav(side, "05   학교 성장", "alumni");
            var footer = Box(side, "sidebar-footer");
            Text(footer, "한울고등학교", "teal");
            Text(footer, "오늘의 선택이\n내일의 에이스를 만든다.", "muted").style.marginTop = 8;
            Divider(footer);
            Button(footer, "저장하기", () => Toast(SaveStore.Save(save) ? "현재 진행 상황을 저장했습니다." : "저장 실패: " + SaveStore.LastError));
            Button(footer, "도움말", Help).style.marginTop = 8;
            Text(footer, "v0.5  /  SCHOOL LEGACY", "footer-label").style.marginTop = 17;
        }

        void Nav(VisualElement parent, string title, string page)
        {
            var button = Button(parent, title, () => { currentPage = page; Render(); }, "nav");
            if (Battle == null && currentPage == page) button.AddToClassList("selected");
            button.SetEnabled(Battle == null);
        }

        void Topbar(VisualElement parent)
        {
            var bar = Box(parent, "topbar");
            Text(bar, "H", "school-seal");
            var school = Box(bar);
            Text(school, "한울고 야구부").style.unityFontStyleAndWeight = FontStyle.Bold;
            Text(school, "우리의 이야기는 더그아웃에서 시작된다", "small muted");
            Box(bar, "spacer");
            Resource(bar, $"{State.year}년 · {State.semester}학기 · {State.week}주", "SEASON CALENDAR");
            Resource(bar, State.funds.ToString("N0"), "운영비");
            Resource(bar, State.materials.ToString(), "훈련 재료");
            Resource(bar, $"{State.slots} / 3", "남은 준비 활동");
        }

        void Resource(VisualElement p, string value, string label)
        {
            var box = Box(p, "resource");
            Text(box, value, "resource-value");
            Text(box, label, "resource-title");
        }

        void Header(VisualElement p, string over, string title, string subtitle)
        {
            Text(p, over, "eyebrow");
            var row = Box(p, "page-header");
            var col = Box(row);
            Text(col, title, "title");
            Text(col, subtitle, "subtitle");
        }

        void HomePage(VisualElement page)
        {
            Header(page, "THE NEXT GENERATION", "감독님, 오늘도 그라운드로.", "선수를 키우고, 한 수 앞을 읽고, 우리 학교의 전통을 만드세요.");
            var romancePlayer = Player(State.romanceEventPlayerId);
            if (romancePlayer != null && campaign.IsEligible(romancePlayer) && !romancePlayer.romanceResolved)
            {
                var relationship = Box(page, "card gap-bottom");
                Text(relationship, "선수 이야기 · " + romancePlayer.name + "의 연애 소식", "card-title");
                Text(relationship, "연인이 경기를 보고 싶다고 합니다. 관람을 초대하면 이번 주 경기에서 이 선수의 컨택·수비가 +5 됩니다. 다음 주부터 관람 여부는 주간 일정으로 결정됩니다.", "muted");
                var choices = Box(relationship, "inline-buttons");
                Button(choices, "축하하고 경기 관람 초대", () => Act(() => campaign.ResolveRomance(true)), "primary");
                Button(choices, "조용히 축하하기", () => Act(() => campaign.ResolveRomance(false)));
            }
            var upper = Box(page, "row");
            var hero = Box(upper, "card hero gap-right");
            var diamond = new DiamondField { Tactical = false };
            diamond.style.position = Position.Absolute;
            diamond.style.left = 0; diamond.style.right = 0; diamond.style.top = 0; diamond.style.bottom = 0;
            hero.Add(diamond);
            Text(hero, "HANUL HIGH  ·  BASEBALL CLUB", "hero-tag");
            Text(hero, "우리가 함께 만드는\n다음 이닝.", "hero-heading");
            var bottom = Box(hero, "hero-bottom");
            var detail = Box(bottom);
            Text(detail, "한울고 홈 그라운드", "teal").style.unityFontStyleAndWeight = FontStyle.Bold;
            Text(detail, $"현역 {State.roster.Count}명  /  리그 {State.leagueWins}승 {State.leagueLosses}패", "muted").style.marginTop = 5;
            Box(bottom, "spacer");
            Button(bottom, "경기 준비  →", () => { currentPage = "schools"; Render(); }, "primary");

            var week = Box(upper, "card week-card");
            Text(week, "THIS WEEK", "eyebrow");
            Text(week, $"{State.semester}학기 {State.week}주차", "card-title");
            var slots = Box(week, "row");
            for (int i = 0; i < 3; i++) Box(slots, i < State.slots ? "slot filled" : "slot");
            Text(week, $"준비 활동 {State.slots}회 남음", "teal");
            Divider(week);
            Text(week, campaign.CalendarTitle, "card-title").style.fontSize = 16;
            Text(week, campaign.HasScheduledMatch ? "정규경기는 준비 활동과 별도로 진행됩니다." : "훈련과 휴식으로 다음 경기를 준비하세요.", "muted");
            Box(week, "spacer");
            var next = Button(week, campaign.HasScheduledMatch ? "정규경기 출전  →" : "다음 주로  →", () =>
            {
                if (campaign.HasScheduledMatch) MatchPreview(campaign.ScheduledSchoolId, false);
                else AdvanceWeek();
            }, "primary");
            next.style.marginTop = 18;

            var lower = Box(page, "row");
            var activities = Box(lower); activities.style.flexGrow = 1; activities.style.flexBasis = 0;
            Section(activities, "이번 주의 준비", "활동 확정 시 준비 슬롯 1 소모");
            var grid = Box(activities, "action-grid");
            Activity(grid, "01   개인 훈련", "성장 보장 · 확률적 특성 습득", () => TrainingDialog(false));
            Activity(grid, "02   합동 훈련", "둘의 호흡을 맞추는 시간", () => TrainingDialog(true));
            Activity(grid, "03   상대 분석", "예비 전력과 전술 파악", AnalysisDialog);
            Activity(grid, "04   스카우트", "다음 세대의 에이스 찾기", ScoutDialog);
            Activity(grid, "05   친선경기", "세 학교와 자유롭게 대결", () => { currentPage = "schools"; Render(); });
            Activity(grid, "06   휴식", "컨디션 회복 · 다음 경기 준비", RestDialog);
            var news = Box(lower); news.style.width = 310; news.style.marginLeft = 18;
            Section(news, "더그아웃 소식", "CLUB JOURNAL");
            var newsCard = Box(news, "card");
            foreach (var item in State.news.Take(4))
            {
                Text(newsCard, item, "log");
                if (item != State.news.FirstOrDefault()) Divider(newsCard).style.marginTop = 4;
            }
            Section(page, "오늘의 선발 명단", "편성·기술 장착은 준비 슬롯을 소모하지 않습니다");
            var lineup = Box(page, "row");
            foreach (string id in State.fieldIds.Where(x => !string.IsNullOrEmpty(x)))
            {
                var player = Player(id); if (player == null) continue;
                var chip = Box(lineup, "player-chip");
                Text(chip, player.captain ? "CAPTAIN  /  " + player.PositionName : player.PositionName, "eyebrow");
                Text(chip, player.name, "player-name");
                Text(chip, $"{player.year}학년  ·  Lv.{player.level}  ·  {player.trait}", "muted small");
                Meter(chip, player.condition, 100);
                Text(chip, $"컨디션 {player.condition}  {player.ConditionName}", "small teal");
                chip.RegisterCallback<ClickEvent>(_ => PlayerDialog(player));
            }
        }

        void Activity(VisualElement p, string title, string description, Action action)
        {
            var button = Button(p, "", action, "activity");
            Text(button, title, "activity-title");
            Text(button, description, "activity-desc");
            button.SetEnabled(State.slots > 0);
        }

        void Section(VisualElement p, string title, string right)
        {
            var row = Box(p, "section-header");
            Text(row, title, "section-title"); Text(row, right, "muted small");
        }

        PlayerData Player(string id) => State.roster.FirstOrDefault(p => p.id == id);
        void Act(Func<bool> action)
        {
            bool success = action();
            if (success) SaveStore.Save(save);
            CloseModal(); Render(); Toast(campaign.LastMessage);
        }

        void AdvanceWeek()
        {
            if (State.slots > 0)
            {
                Toast("준비 활동을 모두 사용한 뒤 다음 주로 진행할 수 있습니다.");
                return;
            }
            Act(() => campaign.AdvanceWeek());
        }

        void Help()
        {
            var body = Modal("감독을 위한 플레이 가이드", "야구의 기술을 전술로 사용하는 고교 야구부 전략 RPG입니다.");
            Text(body, "01  한 주에 준비 활동 3회\n훈련은 기본 성장을 보장하고 관련 특성을 확률적으로 습득합니다. 성장 적성과 같은 훈련은 추가 성장을 받습니다. 같은 능력치 훈련 5회 내 관련 특성을 보장합니다.\n\n02  필드 3~5명 + 대기 2명\n타자·투수 각 1명 이상이 필요합니다. 야구 포지션은 케미, 전열·후열 칸은 사거리를 결정합니다. 케미는 해당 포지션 선수들이 실제 필드에 있을 때만 적용됩니다.\n\n03  선택에는 이유가 있습니다\n기본 공격은 AP를 비축하고, 강타는 큰 피해를 노립니다. 보호된 상대는 수비 돌파를 먼저 쓰세요. 견제구(AP 1)는 예고된 공격을 약화하고, 호수비는 아군을 보호합니다. 전술 해제는 표식·약화를 지웁니다.\n아군 → 명령 → 대상 → 실행 순서를 지정하세요. 자동 공격은 없습니다.\n\n04  AP와 교체\nAP 3 시작 / 매 라운드 +3 / 최대 6. 아웃·교체 퇴장은 경기 재출전 불가, 새 선수는 다음 라운드부터 행동합니다.\n\n05  선수의 끝, 학교의 성장\n3학년은 2학기 대회 은퇴 후 연말에 졸업합니다. 졸업 선수는 다시 지원하거나 기술을 전수하지 않습니다. 출전·공격·보호·지원·훈련 성과가 학교 시설과 스카우트를 해금합니다.\n\n연인의 관람 일정과 훈련 난수도 저장됩니다. 활동과 전투 행동 후 자동 저장. 시제품은 학기당 6주, 리그 2승 시 본선 진출입니다.", "muted").style.fontSize = 16;
        }

        VisualElement Modal(string title, string subtitle = null)
        {
            CloseModal();
            overlay = Box(root, "overlay");
            var panel = Box(overlay, "modal");
            Text(panel, title, "modal-title");
            if (subtitle != null) Text(panel, subtitle, "muted").style.marginBottom = 18;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("modal-body"); panel.Add(scroll);
            var footer = Box(panel, "modal-footer");
            Button(footer, "닫기", CloseModal);
            return scroll;
        }

        void CloseModal() { overlay?.RemoveFromHierarchy(); overlay = null; }
        void Toast(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            toastMessage = message; toastUntil = Time.unscaledTime + 5;
            DrawToast();
        }
        void DrawToast()
        {
            root.Q("toast")?.RemoveFromHierarchy();
            var label = Text(root, toastMessage, "notification"); label.name = "toast";
            label.pickingMode = PickingMode.Ignore;
        }
        static VisualElement Box(VisualElement parent, string classes = "")
        {
            var element = new VisualElement(); Classes(element, classes); parent?.Add(element); return element;
        }
        static Label Text(VisualElement parent, string value, string classes = "")
        {
            var label = new Label(value ?? ""); Classes(label, classes); parent?.Add(label); return label;
        }
        static Button Button(VisualElement parent, string title, Action clicked, string classes = "")
        {
            var button = new Button(clicked) { text = title }; Classes(button, classes); parent?.Add(button); return button;
        }
        static void Classes(VisualElement e, string classes)
        {
            foreach (string c in classes.Split(' ')) if (c.Length > 0) e.AddToClassList(c);
        }
        static VisualElement Divider(VisualElement parent) => Box(parent, "divider");
        static void Meter(VisualElement parent, float value, float max)
        {
            var meter = Box(parent, "meter");
            Box(meter, "meter-fill").style.width = Length.Percent(Mathf.Clamp01(value / Mathf.Max(1, max)) * 100);
        }
    }
}
