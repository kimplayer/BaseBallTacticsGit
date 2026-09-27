using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dugout
{
    public partial class DugoutApp
    {
        void RosterPage(VisualElement page)
        {
            Header(page, "ROSTER & DEVELOPMENT", "선수단", "전열을 지키는 타자, 후열에서 흐름을 바꾸는 투수. 함께 싸울 선수와 기술을 선택하세요.");
            var formation = Box(page, "card gap-bottom");
            Text(formation, "경기 등록 명단", "card-title");
            Text(formation, "필드 3~5명 · 타자/투수 각 1명 이상 · 미투입 대기 2명", "muted");
            for (int r = 0; r < 2; r++)
            {
                var row = Box(formation, "inline-buttons");
                Text(row, r == 0 ? "전열" : "후열", "teal").style.width = 55;
                for (int c = 0; c < 3; c++)
                {
                    int slot = r * 3 + c;
                    var player = Player(State.fieldIds[slot]);
                    Button(row, player == null ? $"{slot % 3 + 1}  빈칸 +" : $"{player.name}  /  {player.PositionName}", () => AssignDialog(slot, false));
                }
            }
            var benchRow = Box(formation, "inline-buttons");
            Text(benchRow, "대기", "gold-text").style.width = 55;
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                string id = State.benchIds.Count > index ? State.benchIds[index] : null;
                Button(benchRow, Player(id)?.name ?? "대기선수 등록 +", () => AssignDialog(index, true));
            }
            if (!campaign.ValidateRoster(out string reason)) Text(formation, reason, "danger-text").style.marginTop = 13;
            var chemistry = TeamChemistry.Describe(State.fieldIds.Select(Player).Where(p => p != null));
            Text(formation, "현재 필드 케미 · " + (chemistry.Count == 0 ? "없음" : string.Join(" / ", chemistry)), "teal").style.marginTop = 12;
            Text(formation, TeamChemistry.AllRules + "\n케미는 해당 포지션의 실제 출전 선수에게만 적용됩니다. 같은 포지션의 인원수로 중첩되지 않습니다.", "muted small").style.marginTop = 8;
            Section(page, $"현역 선수 {State.roster.Count}명", "카드를 눌러 성장 정보와 장착 기술을 확인하세요");
            var grid = Box(page, "row wrap");
            foreach (var p in State.roster)
            {
                var card = Box(grid, "card roster-card");
                Text(card, p.PositionName + " / " + p.RoleName + (p.captain ? "  /  CAPTAIN" : ""), "eyebrow teal");
                Text(card, p.name, "title").style.fontSize = 24;
                Text(card, $"{p.year}학년  ·  Lv.{p.level}  ·  {p.origin}", "muted").style.marginTop = 5;
                Text(card, p.trait + "  /  " + CampaignEngine.StatName(p.aptitude) + " 성장 적성", "badge").style.marginTop = 13;
                Text(card, p.trainingTraits.Count == 0 ? "훈련 특성: 아직 없음" : string.Join(" · ", p.trainingTraits.Select(PlayerDevelopment.TraitName)), "muted small");
                Stat(card, "체력 / 수비", $"{p.stats.hp} / {p.stats.defense}");
                Stat(card, p.role == PlayerRole.Batter ? "컨택 / 파워" : "구속 / 변화구", p.role == PlayerRole.Batter ? $"{p.stats.contact} / {p.stats.power}" : $"{p.stats.velocity} / {p.stats.breaking}");
                Meter(card, p.condition, 100);
                Text(card, $"컨디션 {p.condition}  ·  {p.ConditionName}", p.condition < 40 ? "danger-text small" : "teal small");
                if (!campaign.IsEligible(p)) Text(card, "3학년 대회 은퇴 · 졸업 준비", "gold-text small").style.marginTop = 8;
                var buttons = Box(card, "inline-buttons");
                Button(buttons, "상세 / 기술", () => PlayerDialog(p));
                Button(buttons, "훈련", () => TrainingDialog(false, p.id)).SetEnabled(State.slots > 0 && campaign.IsEligible(p));
            }
        }

        void Stat(VisualElement parent, string name, string value)
        {
            var row = Box(parent, "stat-row"); Text(row, name, "stat-name"); Text(row, value, "stat-value");
        }

        void AssignDialog(int slot, bool bench)
        {
            var body = Modal(bench ? $"대기선수 {slot + 1} 등록" : $"{(slot < 3 ? "전열" : "후열")} {slot % 3 + 1} 편성", "현재 등록된 선수를 선택하면 기존 위치에서 이동합니다. 경기 시작 전에 전체 명단 조건을 검사합니다.");
            foreach (var p in State.roster.Where(campaign.IsEligible))
            {
                var btn = Button(body, $"{p.name}  ·  {p.PositionName} / {p.RoleName}  ·  {p.year}학년  ·  컨디션 {p.condition}", () => Act(() => bench ? campaign.SetBench(p.id, slot) : campaign.SetField(p.id, slot)), "choice");
                if (State.fieldIds.Contains(p.id) || State.benchIds.Contains(p.id)) btn.AddToClassList("selected");
            }
            if (!bench) Button(body, "이 칸 비우기", () => Act(() => campaign.SetField(null, slot)), "choice");
        }

        void PlayerDialog(PlayerData p)
        {
            var body = Modal(p.name + (p.captain ? "  ·  주장" : ""), $"{p.PositionName} / {p.RoleName} / {p.year}학년 / Lv.{p.level} / {p.origin}");
            Stat(body, "체력", p.stats.hp.ToString()); Stat(body, "컨택", p.stats.contact.ToString());
            Stat(body, "파워", p.stats.power.ToString()); Stat(body, "수비", p.stats.defense.ToString());
            Stat(body, "구속", p.stats.velocity.ToString()); Stat(body, "변화구", p.stats.breaking.ToString());
            Stat(body, "경험치 / 실전 출전", $"{p.xp} XP / {p.appearances}경기");
            Stat(body, "컨디션 / 출전 자격", $"{p.condition} ({p.ConditionName}) / {(campaign.IsEligible(p) ? "출전 가능" : "대회 은퇴")}");
            Text(body, p.role == PlayerRole.Batter ? "다음 레벨: 체력 +8 · 컨택 +2 · 파워 +5 · 수비 +2~4 · 구속/변화구 +1" : "다음 레벨: 체력 +8 · 컨택 +2 · 파워 +1 · 수비 +2~4 · 구속/변화구 +4", "muted small");
            Text(body, "타고난 특성: " + p.trait + " / 성장 적성: " + CampaignEngine.StatName(p.aptitude) + " (해당 훈련 성장 +1, 체력은 +2)", "teal").style.marginTop = 12;
            Text(body, "철벽: 보호 +5%p / 해결사: 남은 적 2명 이하 피해 +10% / 제구왕: 표식 1라운드 연장", "muted small");
            foreach (var trait in p.trainingTraits) Text(body, PlayerDevelopment.TraitName(trait) + " · " + PlayerDevelopment.TraitEffect(trait), "gold-text small");
            Stat(body, "졸업 평가 · 공격", $"누적 피해 {p.career.damage} / 아웃 {p.career.knockouts}");
            Stat(body, "졸업 평가 · 수비·지원", $"실제 보호량 {p.career.prevented} / 지원 {p.career.support}회");
            Stat(body, "졸업 평가 · 성적", $"정규경기 {p.career.officialWins}승 / 우승 기여 {p.career.championships}회");
            if (p.romanceResolved) Text(body, "연인 " + p.partnerName + (p.visitorThisWeek ? " · 이번 주 관람: 경기 컨택·수비 +5" : " · 이번 주 관람 없음"), "muted");
            foreach (TrainingStat training in Enum.GetValues(typeof(TrainingStat)))
                Text(body, CampaignEngine.StatName(training) + " 훈련 " + p.trainingCounts[(int)training] + "회 / " + (p.trainingTraits.Contains((TrainingTrait)(int)training) ? "관련 특성 습득 완료" : "다음 특성 확률 " + PlayerDevelopment.TraitChance(p, training) + "%"), "muted small");
            Divider(body);
            Text(body, $"장착 기술  {p.equipped.Count} / 4", "card-title");
            Text(body, "선택된 기술이 경기 명령에 표시됩니다. 공통 명령은 장착 칸을 쓰지 않습니다.", "muted").style.marginBottom = 13;
            foreach (SkillId id in p.learned)
            {
                var captured = id;
                bool equipped = p.equipped.Contains(id);
                var btn = Button(body, $"{(equipped ? "●" : "○")}  {SkillBook.Name(id)}  /  AP {SkillBook.Cost(id)}\n{SkillBook.Description(id)}", () =>
                {
                    var next = new List<SkillId>(p.equipped);
                    if (next.Contains(captured)) next.Remove(captured); else next.Add(captured);
                    if (!campaign.SetEquipped(p.id, next)) { Toast(campaign.LastMessage); return; }
                    SaveStore.Save(save); PlayerDialog(p);
                }, equipped ? "choice selected" : "choice");
            }
            Divider(body);
            Button(body, "주장으로 임명", () => Act(() => campaign.SetCaptain(p.id)), "choice").SetEnabled(!p.captain && campaign.IsEligible(p));
            if (p.year < 3 && !State.mentorEventSeen && State.roster.Any(x => x.year == 3))
                Button(body, "후배 육성 약속: 다음 경기 필드에 투입", () => Act(() => campaign.PromiseJunior(p.id)), "choice");
            foreach (var relation in State.relationships.Where(r => r.a == p.id || r.b == p.id))
            {
                var partner = Player(relation.a == p.id ? relation.b : relation.a);
                if (partner != null) Stat(body, partner.name + "과의 호흡", $"합동 훈련 {relation.trainingCount}/3 · 공동 출전 {relation.sharedMatches}회");
            }
        }

        void TrainingDialog(bool joint, string preselected = null)
        {
            var chosen = new List<string>();
            if (preselected != null) chosen.Add(preselected);
            TrainingStat stat = TrainingStat.Power;
            bool advanced = false;
            var body = Modal(joint ? "합동 훈련" : "개인 훈련", joint ? "준비 1회 · 운영비 40 · 두 선수 컨디션 -10 / 타자·투수가 3회 함께 훈련 시 연계 습득" : "준비 1회 · 운영비 60 · 재료 1 · 컨디션 -10 · 선택 능력치 및 경험치 성장");
            var trainingInfo = Text(body, "", "muted");
            var advancedToggle = new Toggle("전문 훈련: 운영비 100 · 재료 2 · 추가 성장 (졸업 성과로 해금)");
            Action updateInfo = () =>
            {
                if (joint) { trainingInfo.text = campaign.HasFeature(SchoolFeature.TacticalLab) ? "전술 연구실 활성: 경험치 +10 · 두 선수 수비 +2" : "포지션 케미와 합동 훈련 연계 기술은 별개입니다."; return; }
                bool unlocked = campaign.HasFeature(PlayerDevelopment.TrainingFacility(stat));
                advancedToggle.SetEnabled(unlocked);
                if (!unlocked) { advanced = false; advancedToggle.SetValueWithoutNotify(false); }
                var p = chosen.Count == 1 ? Player(chosen[0]) : null;
                trainingInfo.text = p == null ? "선수를 선택하면 성장 적성과 특성 획득 확률을 확인할 수 있습니다." :
                    "기본 성장 보장 / 성장 적성: " + CampaignEngine.StatName(p.aptitude) + "\n" + PlayerDevelopment.TraitName((TrainingTrait)(int)stat) + " · " +
                    (p.trainingTraits.Contains((TrainingTrait)(int)stat) ? "이미 습득" : "다음 획득 확률 " + PlayerDevelopment.TraitChance(p, stat) + "% (같은 훈련 5회 내 보장)");
            };
            if (!joint) { body.Add(advancedToggle); advancedToggle.RegisterValueChangedCallback(e => advanced = e.newValue); }
            Text(body, joint ? "참여할 선수 2명을 선택하세요." : "훈련할 선수 1명을 선택하세요.", "card-title");
            var choiceButtons = new Dictionary<string, Button>();
            foreach (var p in State.roster.Where(campaign.IsEligible))
            {
                var btn = Button(body, $"{p.name}  /  {p.RoleName}  /  Lv.{p.level}  /  컨디션 {p.condition}", () =>
                {
                    if (chosen.Contains(p.id)) chosen.Remove(p.id);
                    else { if (chosen.Count >= (joint ? 2 : 1)) chosen.RemoveAt(0); chosen.Add(p.id); }
                    foreach (var item in choiceButtons) item.Value.EnableInClassList("selected", chosen.Contains(item.Key));
                    updateInfo();
                }, "choice");
                choiceButtons[p.id] = btn;
                btn.EnableInClassList("selected", chosen.Contains(p.id));
            }
            if (!joint)
            {
                Divider(body); Text(body, "집중 능력치", "card-title");
                var statRow = Box(body, "row wrap");
                var stats = (TrainingStat[])Enum.GetValues(typeof(TrainingStat));
                var labels = new[] { "체력", "컨택", "파워", "수비", "구속", "변화구" };
                var buttons = new List<Button>();
                for (int i = 0; i < stats.Length; i++)
                {
                    var value = stats[i];
                    var b = Button(statRow, i < labels.Length ? labels[i] : value.ToString(), () =>
                    {
                        stat = value;
                        for (int j = 0; j < buttons.Count; j++) buttons[j].EnableInClassList("selected", stats[j].Equals(stat));
                        updateInfo();
                    }, "choice");
                    b.style.marginRight = 8; b.EnableInClassList("selected", value.Equals(stat)); buttons.Add(b);
                }
            }
            Button(body, "훈련 확정  →", () =>
            {
                if (chosen.Count != (joint ? 2 : 1)) { Toast(joint ? "두 선수를 선택하세요." : "선수를 선택하세요."); return; }
                Act(() => joint ? campaign.JointTrain(chosen[0], chosen[1]) : campaign.Train(chosen[0], stat, advanced));
            }, "primary").style.marginTop = 15;
            updateInfo();
        }

        void RestDialog()
        {
            var players = State.roster.Where(campaign.IsEligible).OrderBy(p => p.condition).Take(3).ToList();
            int recovery = campaign.HasFeature(SchoolFeature.RecoveryRoom) ? 35 : 25;
            var body = Modal("하루의 쉼, 다음 경기의 힘", "준비 활동 1회 · 컨디션이 낮은 현역 3명에게 +" + recovery + " · 운영비 소모 없음");
            foreach (var p in players) Stat(body, p.name, $"{p.condition} → {Math.Min(100, p.condition + recovery)}");
            Button(body, "휴식 확정", () => Act(() => campaign.Rest(players.Select(p => p.id))), "primary").style.marginTop = 16;
        }

        void AnalysisDialog()
        {
            var body = Modal("상대 분석", "준비 활동 1회 · 분석한 학교의 후보 전력과 전술 정보를 확인합니다. 위험한 행동 예고는 분석 없이도 공개됩니다.");
            foreach (var school in State.schools)
                Button(body, school.name + "  /  " + StyleName(school.style), () => Act(() => campaign.Analyze(school.id)), "choice");
        }

        void ScoutDialog()
        {
            var body = Modal("새로운 재능을 찾아서", "준비 1회 · 지역 후보 180 / 광역 후보 260. 광역 조사는 졸업 성적으로 해금됩니다.");
            Text(body, campaign.HasFeature(SchoolFeature.RegionalScouting) ? "광역 스카우트 활성" : "광역 스카우트 잠김: 졸업 선수의 정규경기 2승 필요", "gold-text");
            foreach (var p in State.scoutCandidates)
            {
                var card = Box(body, "card gap-bottom");
                Text(card, p.name + "  /  " + p.PositionName + "  /  " + p.origin, "card-title");
                Text(card, $"{p.year}학년 · {p.trait} · HP {p.stats.hp} · 파워 {p.stats.power} · 수비 {p.stats.defense} · 구속 {p.stats.velocity}", "muted");
                Button(card, "이 선수 영입", () => Act(() => campaign.Scout(p.id)), "primary").style.marginTop = 12;
            }
            if (State.scoutCandidates.Count == 0) Text(body, "현재 조사된 후보를 모두 영입했습니다. 다음 주에 새 후보가 찾아옵니다.", "muted");
        }

        static string StyleName(SchoolStyle style) => style == SchoolStyle.Fortress ? "수비형" : style == SchoolStyle.Slugger ? "공격형" : "밸런스형";
        static string StyleDescription(SchoolStyle style)
        {
            if (style == SchoolStyle.Fortress) return "엄호와 수비 케미로 버팁니다. 보호를 돌파한 뒤 집중 공격하세요. 수비에 행동을 쓰는 동안 공격 압력은 낮습니다.";
            if (style == SchoolStyle.Slugger) return "위협적인 강타를 준비합니다. 공개된 공격 칸에서 이동하거나 방어와 호수비로 피해를 줄이세요.";
            return "체력이 낮은 아군을 보호하면서 표식과 집중 공격을 연결합니다. 표식 해제·견제로 연결을 끊으세요. 분야별 최대 화력·보호는 전문 팀보다 낮습니다.";
        }

        void SchoolsPage(VisualElement page)
        {
            Header(page, "SCOUT THE OPPOSITION", "학교 대결", "세 학교, 세 가지 전술. 친선 상대는 처음부터 모두 열려 있습니다.");
            if (campaign.HasScheduledMatch)
            {
                var scheduled = Box(page, "card gap-bottom row");
                var description = Box(scheduled); description.style.flexGrow = 1;
                Text(description, "이번 주 정규경기  /  " + campaign.CalendarTitle, "card-title");
                Text(description, "준비 슬롯과 별도 · 정규경기 컨디션 -20 · 주간 진행 전에 완료 필요", "muted");
                Button(scheduled, "출전 준비  →", () => MatchPreview(campaign.ScheduledSchoolId, false), "primary");
            }
            var schools = Box(page, "row");
            int i = 1;
            foreach (var school in State.schools)
            {
                var card = Box(schools, "card match-school");
                Text(card, (i++).ToString("00"), "school-number");
                Text(card, school.name, "title");
                Text(card, StyleName(school.style), "badge").style.marginTop = 13;
                Text(card, MatchFlow.LevelDescription(school.level), "teal small").style.marginTop = 10;
                Divider(card);
                Text(card, StyleDescription(school.style), "muted").style.minHeight = 100;
                Text(card, "친선 · 단일 구역\n준비 1회 / 출전 컨디션 -15", "muted small");
                Button(card, "친선경기 준비  →", () => MatchPreview(school.id, true), "primary").style.marginTop = 20;
                Button(card, "상대 전력 보기", () => OpponentDialog(school.id), "choice").style.marginTop = 9;
            }
            Section(page, "경기 전 체크", "MATCH PREPARATION");
            var help = Box(page, "card");
            Text(help, "타자를 전열에, 투수를 후열에 배치하세요. 장착 기술과 컨디션은 경기 시작 시 고정됩니다.\n기본 공격은 AP를 쓰지 않습니다. 적의 예고된 공격 칸을 확인하고 AP를 다음 라운드로 아껴보세요.", "muted").style.fontSize = 16;
            if (State.pendingTransferIds.Count > 0)
                Button(help, "전학 제안 확인", TransferDialog, "gold").style.marginTop = 20;
        }

        void OpponentDialog(string id)
        {
            var school = State.schools.First(s => s.id == id);
            var body = Modal(school.name + " 전력 분석", MatchFlow.LevelDescription(school.level) + "\n" + StyleDescription(school.style));
            Text(body, $"{State.year}년 {State.semester}학기 명단 · 같은 학기에는 명단이 다시 추첨되지 않습니다.", "muted");
            foreach (var p in school.roster.Where(campaign.IsEligible))
                Stat(body, $"{p.name} / {p.PositionName} / {p.year}학년", $"HP {p.stats.hp}  수비 {p.stats.defense}");
            Button(body, "이번 주 분석 활동", () => Act(() => campaign.Analyze(id)), "primary").style.marginTop = 15;
        }

        void MatchPreview(string schoolId, bool friendly)
        {
            if (string.IsNullOrEmpty(schoolId)) { Toast("이번 주 예정된 정규경기가 없습니다."); return; }
            var school = State.schools.First(s => s.id == schoolId);
            var body = Modal((friendly ? "친선경기" : campaign.CalendarTitle) + "  ·  " + school.name, StyleDescription(school.style));
            Text(body, friendly ? "단일 구역 · 준비 활동 1회 · 실제 출전 선수 컨디션 -15" : "정규 일정 · 슬롯 소모 없음 · 실제 출전 선수 컨디션 -20", "teal");
            Divider(body);
            foreach (var id in State.fieldIds.Where(x => !string.IsNullOrEmpty(x)))
            {
                var p = Player(id); if (p != null) Stat(body, p.name + " / " + p.RoleName, "컨디션 " + p.condition);
            }
            Text(body, "대기  " + string.Join(" · ", State.benchIds.Select(id => Player(id)?.name ?? "미등록")), "muted").style.marginTop = 12;
            bool valid = campaign.ValidateRoster(out string error);
            if (!valid) Text(body, error, "danger-text").style.marginTop = 12;
            Text(body, MatchFlow.LevelDescription(school.level) + " · 상대 대기 2명", "teal");
            var chemistry = TeamChemistry.Describe(State.fieldIds.Select(Player).Where(p => p != null));
            Text(body, "활성 케미: " + (chemistry.Count == 0 ? "없음" : string.Join(" / ", chemistry)), "muted");
            foreach (var p in State.roster.Where(p => p.visitorThisWeek && (State.fieldIds.Contains(p.id) || State.benchIds.Contains(p.id))))
                Text(body, p.name + "의 연인 관람 예정 · 실제 출전 시 컨택·수비 +5", "gold-text");
            if (!friendly && State.week >= 5) Text(body, State.week == 5 ? "특별 경기: 일반 조 → 에이스 조" : "결승: 일반 조 → 정예 조 → 에이스 조", "gold-text").style.marginTop = 15;
            if (!friendly && State.slots > 0) Text(body, "준비 활동을 모두 사용한 뒤 정규경기를 시작하세요.", "gold-text").style.marginTop = 12;
            Button(body, "경기 시작  →", () => StartMatch(schoolId, friendly), "primary").SetEnabled(valid && (friendly ? State.slots > 0 : State.slots == 0));
        }

        void CalendarPage(VisualElement page)
        {
            Header(page, "SEASON ROADMAP", $"{State.year}년 · {State.semester}학기 시즌", "학기당 6주 · 2~4주 리그 · 리그 2승 이상이면 전국대회 진출");
            string cup = State.semester == 1 ? "선수배" : "대통령배";
            var events = new[] { "시즌 준비 / 선수단 정비", "주말리그 1차전", "주말리그 2차전", "주말리그 3차전", cup + " 준결승 / 미진출 시 자유 준비", cup + " 결승 / 학기 마무리" };
            for (int i = 1; i <= 6; i++)
            {
                var row = Box(page, "card week-row");
                if (i == State.week) row.style.borderLeftColor = new Color(.4f, .86f, .75f);
                if (i == State.week) row.style.borderLeftWidth = 4;
                Text(row, "W" + i.ToString("00"), "week-number");
                var labels = Box(row); labels.style.flexGrow = 1;
                Text(labels, events[i - 1], "card-title");
                Text(labels, i == State.week ? campaign.CalendarTitle : i < State.week ? "완료된 주간 일정" : "예정된 일정", "muted");
                Text(row, i == State.week ? "이번 주" : i < State.week ? "지난 일정" : "예정", "badge");
            }
            var end = Box(page, "card");
            Text(end, State.semester == 1 ? "학기 종료: 3학년 대회 은퇴 · 신입생 입부" : "연말: 3학년 졸업 · 재학생 진급 · 다음 세대의 시작", "card-title");
            Text(end, "주간 슬롯을 모두 사용하고 정규경기를 마치면 다음 주로 진행합니다. 컨디션은 주가 바뀌어도 자동 회복되지 않습니다.", "muted");
            Button(end, "주간 정산 / 다음 주  →", AdvanceWeek, "primary").style.marginTop = 16;
        }

        void AlumniPage(VisualElement page)
        {
            Header(page, "SCHOOL PROGRESSION", "학교 성장", "선수의 활동은 졸업으로 끝납니다. 성과는 기록이 되고, 학교의 새로운 기능을 엽니다.");
            foreach (SchoolFeature feature in Enum.GetValues(typeof(SchoolFeature)))
            {
                var unlock = State.unlocks.FirstOrDefault(u => u.feature == feature);
                bool hidden = feature == SchoolFeature.TacticalLab && unlock == null;
                var card = Box(page, "card gap-bottom");
                Text(card, hidden ? "??? · 아직 발견하지 못한 가능성" : PlayerDevelopment.FeatureName(feature) + (unlock == null ? "  [잠김]" : "  [해금]"), "card-title");
                if (!hidden) Text(card, PlayerDevelopment.FeatureEffect(feature), "muted");
                Text(card, unlock == null ? PlayerDevelopment.FeatureRequirement(feature) : unlock.year + "년 · " + unlock.graduateName + "의 졸업 성과로 해금", unlock == null ? "muted small" : "teal").style.marginTop = 12;
                if (unlock != null && feature != SchoolFeature.TacticalLab)
                    Button(card, feature == SchoolFeature.RegionalScouting ? "스카우트 보기" : "훈련 / 시설 이용", () => { if (feature == SchoolFeature.RegionalScouting) ScoutDialog(); else TrainingDialog(false); }, "choice").style.marginTop = 12;
                if (unlock != null && feature == SchoolFeature.TacticalLab) Button(card, "합동 훈련", () => TrainingDialog(true), "choice").style.marginTop = 12;
            }
            Section(page, "졸업 기록", "선수의 활동 종료 · 직접 지원 없음");
            if (State.alumni.Count == 0)
            {
                var empty = Box(page, "card");
                Text(empty, "아직 졸업한 선수가 없습니다.", "card-title");
                Text(empty, "선수 상세에서 출전·공격·보호·지원·훈련 성과를 확인하세요. 조건은 졸업 시 평가합니다.", "muted");
            }
            foreach (var alumni in State.alumni)
            {
                var card = Box(page, "card gap-bottom");
                var p = alumni.player;
                Text(card, p.name + " · " + alumni.graduatedYear + "년 졸업", "card-title");
                Text(card, $"{p.PositionName} · 출전 {p.appearances}경기 · 정규 {p.career.officialWins}승 · 피해 {p.career.damage} · 보호 {p.career.prevented} · 지원 {p.career.support}회", "muted");
                Text(card, alumni.unlocked.Count == 0 ? "새 기능 해금 없음 · 기록 보존" : "학교에 남긴 성과: " + string.Join(" / ", alumni.unlocked.Select(PlayerDevelopment.FeatureName)), "teal").style.marginTop = 10;
            }
            Section(page, "학교 연혁", "CLUB HISTORY");
            var journal = Box(page, "card");
            foreach (var entry in State.news) Text(journal, entry, "log");
        }

        void TransferDialog()
        {
            var body = Modal("우리 팀과 함께하고 싶습니다", "승리 후 도착한 전학 제안입니다. 수락하면 상대 학교의 현역 명단에서 제외됩니다.");
            foreach (var id in State.pendingTransferIds.ToArray())
            {
                var p = State.schools.SelectMany(s => s.roster).FirstOrDefault(x => x.id == id);
                if (p != null) Button(body, $"{p.name} / {p.RoleName} / {p.origin}  →  영입", () => Act(() => campaign.AcceptTransfer(id)), "choice");
            }
            Button(body, "이번 제안 거절", () => { campaign.DeclineTransfer(); SaveStore.Save(save); CloseModal(); Render(); }, "choice");
        }
    }
}
