using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Dugout
{
    public sealed partial class CanvasApp : MonoBehaviour
    {
        [Header("씬 / 프리팹에 저장된 화면 (코드는 배치와 색상을 변경하지 않음)")]
        public CanvasPage[] pages;
        public CanvasModal modal;
        public CanvasBattleView battleView;
        public Text resources, notification;
        public GameObject notificationPanel;
        [Header("Inspector에서 조정하는 규칙")]
        public DugoutBalance balance;
        public SchoolCatalog schools;
        [Min(.05f)] public float actionDelay = .48f;
        [NonSerialized] public GameSave save;
        public CampaignState State => save?.campaign;
        public BattleState Battle => save != null && save.inBattle ? save.battle : null;
        public CampaignEngine Campaign { get; private set; }
        public ClubPage CurrentPage { get; private set; }
        string selectedPlayer;
        SkillId? selectedSkill;
        bool resolving;
        float noticeUntil;
        CanvasCommand[] commands;

        void Start()
        {
            DugoutBalance.Override = balance; SchoolCatalog.Override = schools;
            save = SaveStore.Load() ?? new GameSave { campaign = CampaignEngine.NewGame() };
            Initialize(save);
        }
        public void Initialize(GameSave data)
        {
            StopAllCoroutines(); resolving = false; save = data;
            Campaign = new CampaignEngine(data.campaign);
            commands = GetComponentsInChildren<CanvasCommand>(true);
            foreach (var command in commands) command.Bind(this);
            foreach (var page in pages)
                for (int i = 0; i < page.formation.Length; i++)
                { int slot = i; page.formation[i].onClick.RemoveAllListeners(); page.formation[i].onClick.AddListener(() => AssignDialog(slot)); }
            foreach (var slot in battleView.slots)
            { var captured = slot; slot.button.onClick.RemoveAllListeners(); slot.button.onClick.AddListener(() => ClickSlot(captured.enemy, captured.slot)); }
            CurrentPage = Battle != null ? ClubPage.Battle : ClubPage.Home;
            selectedPlayer = Battle?.friendlies.FirstOrDefault(u => u.IsField)?.Id;
            selectedSkill = null; modal.gameObject.SetActive(false); notificationPanel.SetActive(false);
            Render();
            if (Battle != null && IsResolving) StartCoroutine(ResolveActions());
            else if (Battle?.phase == BattlePhase.Replacement) ReplacementDialog();
        }
        void OnDisable()
        {
            StopAllCoroutines(); resolving = false;
            // Edit Mode never reads or writes the player's campaign.
            if (Application.isPlaying && save != null) SaveStore.Save(save);
        }
        void Update()
        { if (noticeUntil > 0 && Time.unscaledTime > noticeUntil) { noticeUntil = 0; notificationPanel.SetActive(false); } }
        public void Dispatch(CanvasCommand command)
        {
            if (save == null) return;
            switch (command.command)
            {
                case ClubCommand.Navigate: Navigate(command.page); break;
                case ClubCommand.Save: Notify(SaveStore.Save(save) ? "저장했습니다." : SaveStore.LastError); break;
                case ClubCommand.Help: HelpDialog(); break;
                case ClubCommand.Train: TrainingDialog(false); break;
                case ClubCommand.JointTrain: TrainingDialog(true); break;
                case ClubCommand.Rest: RestDialog(); break;
                case ClubCommand.Scout: ScoutDialog(); break;
                case ClubCommand.Analyze: AnalysisDialog(); break;
                case ClubCommand.AdvanceWeek: Act(() => Campaign.AdvanceWeek()); break;
                case ClubCommand.ScheduledMatch: MatchPreview(Campaign.ScheduledSchoolId, false); break;
                case ClubCommand.Transfers: TransferDialog(); break;
                case ClubCommand.Invite: Act(() => Campaign.ResolveRomance(true)); break;
                case ClubCommand.DeclineRomance: Act(() => Campaign.ResolveRomance(false)); break;
                case ClubCommand.Execute: ExecuteTurn(); break;
                case ClubCommand.FillWait: if (Battle?.phase == BattlePhase.Planning) { BattleEngine.FillWait(Battle); Persist(); Render(); } break;
                case ClubCommand.BattleRoster: BattleRosterDialog(); break;
                case ClubCommand.BattleContinue: ContinueBattle(); break;
            }
        }
        public void Navigate(ClubPage page)
        {
            if (Battle != null && page != ClubPage.Battle) { Notify("경기를 마친 뒤 구단 화면으로 돌아갈 수 있습니다."); return; }
            if (page == ClubPage.Battle && Battle == null) return;
            CurrentPage = page; CloseModal(); Render();
        }
        public void Render()
        {
            if (State == null) return;
            if (Battle != null) CurrentPage = ClubPage.Battle;
            resources.text = $"{State.year}년  {State.semester}학기  {State.week}주     운영비 {State.funds:N0}     재료 {State.materials}     준비 {State.slots}/3";
            foreach (var page in pages) page.gameObject.SetActive(page.page == CurrentPage);
            foreach (var command in commands)
            {
                bool enabled = true;
                switch (command.command)
                {
                    case ClubCommand.Navigate: enabled = Battle == null; break;
                    case ClubCommand.Train: case ClubCommand.JointTrain: case ClubCommand.Rest: case ClubCommand.Scout: case ClubCommand.Analyze: enabled = Battle == null && State.slots > 0; break;
                    case ClubCommand.ScheduledMatch: enabled = Battle == null && Campaign.HasScheduledMatch; break;
                    case ClubCommand.Transfers: enabled = Battle == null && State.pendingTransferIds.Count > 0; break;
                    case ClubCommand.Invite: case ClubCommand.DeclineRomance: enabled = Battle == null && Campaign.IsEligible(Player(State.romanceEventPlayerId)); break;
                    case ClubCommand.AdvanceWeek: enabled = Battle == null; break;
                }
                command.button.interactable = enabled;
            }
            if (Battle != null) { RenderBattle(); return; }
            var view = pages.First(p => p.page == CurrentPage);
            view.list.Begin();
            switch (CurrentPage)
            {
                case ClubPage.Home: RenderHome(view); break;
                case ClubPage.Roster: RenderRoster(view); break;
                case ClubPage.Schools: RenderSchools(view); break;
                case ClubPage.Calendar: RenderCalendar(view); break;
                case ClubPage.Growth: RenderGrowth(view); break;
            }
            view.list.End(); GetComponent<CanvasFont>()?.Apply();
        }
        void RenderHome(CanvasPage view)
        {
            var romantic = Player(State.romanceEventPlayerId);
            view.summary.text = Campaign.CalendarTitle + "\n" + (romantic == null ? "선수를 키우고, 명단을 편성하고, 다음 경기를 준비하세요." : romantic.name + "의 연애 소식 · 아래 관람 초대로 이번 주 보너스를 선택하세요.");
            foreach (var item in State.news.Take(8)) view.list.Add("구단 소식", item);
        }
        PlayerData Player(string id) => Campaign.GetPlayer(id);
        void Act(Func<bool> action)
        {
            if (!action()) { Notify(Campaign.LastMessage); return; }
            string result = Campaign.LastMessage; Persist(); CloseModal(); Render(); Notify(result);
        }
        void Persist() { if (!SaveStore.Save(save)) Notify("저장 실패: " + SaveStore.LastError); }
        void CloseModal() { modal.gameObject.SetActive(false); }
        void Notify(string message) { notification.text = message; notificationPanel.SetActive(true); noticeUntil = Time.unscaledTime + 5; }
        void FinishModal() { modal.list.End(); GetComponent<CanvasFont>()?.Apply(); }
        static string StyleName(SchoolStyle style) => style == SchoolStyle.Fortress ? "수비형" : style == SchoolStyle.Slugger ? "공격형" : "밸런스형";
        static string SlotName(int slot) => slot < 0 ? "대기" : (slot < 3 ? "전열 " : "후열 ") + (slot % 3 + 1);
        static string PlayerSummary(PlayerData p) => $"{p.PositionName} / {p.RoleName} / {p.year}학년 / Lv.{p.level}\nHP {p.stats.hp} · 컨택 {p.stats.contact} · 파워 {p.stats.power} · 수비 {p.stats.defense} · 구속 {p.stats.velocity} · 변화구 {p.stats.breaking}";
        void HelpDialog()
        {
            modal.Open("감독 가이드", "3~5명 필드와 대기 2명 · 타자/투수 최소 1명씩 · 기본 명령 AP 0");
            modal.list.Add("한 주의 흐름", "준비 3회 → 정규경기 → 다음 주. 개인/합동 훈련, 휴식, 스카우트, 분석, 친선 중 선택하세요.");
            modal.list.Add("명령 지정", "아군 칸 → 명령 → 대상 칸. ↑↓로 실행 순서를 바꾸고 취소할 수 있습니다. 모든 선수에게 명령을 지정한 뒤 일괄 실행하세요.");
            modal.list.Add("AP와 생존", "AP는 첫 3, 라운드마다 +3, 최대 6. 기본 공격·이동·방어·교체·대기는 무료입니다. 아웃·교체 퇴장은 경기 재출전 불가, 투입 선수는 다음 라운드 행동.");
            modal.list.Add("선수의 개성", "적성 훈련 추가 성장, 특성 확률 획득(같은 능력치 5회 내 보장). 관람한 연인은 해당 선수의 컨택·수비 +5.");
            modal.list.Add("포지션 케미", TeamChemistry.AllRules);
            modal.list.Add("졸업과 학교 성장", "3학년은 2학기 경기 은퇴, 연말 졸업으로 활동 종료. 누적 성적이 학교 시설과 광역 스카우트 등을 해금합니다.");
            modal.list.Add("전술 선택", "보호 제거 → 강타 순서, 견제로 공격 약화, 표식 해제, 이동과 방어로 공개된 적 행동에 대응하세요.");
            FinishModal();
        }
    }
}
