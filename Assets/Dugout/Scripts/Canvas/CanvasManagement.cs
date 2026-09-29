using System;
using System.Collections.Generic;
using System.Linq;

namespace Dugout
{
    public sealed partial class CanvasApp
    {
        void RenderRoster(CanvasPage view)
        {
            var chemistry = TeamChemistry.Describe(State.fieldIds.Select(Player).Where(p => p != null));
            bool valid = Campaign.ValidateRoster(out string error);
            view.summary.text = "필드 3~5명 + 대기 2명 · 타자/투수 최소 1명\n" + (valid ? "출전 가능" : error) + "\n케미: " + (chemistry.Count == 0 ? "없음" : string.Join(" / ", chemistry));
            for (int i = 0; i < view.formation.Length; i++)
            {
                string id = i < 6 ? State.fieldIds[i] : State.benchIds.ElementAtOrDefault(i - 6);
                view.formationLabels[i].text = (i < 6 ? SlotName(i) : "대기 " + (i - 5)) + "\n" + (Player(id)?.name ?? "빈 칸 +");
            }
            foreach (var player in State.roster)
            {
                var p = player;
                var card = view.list.Add(p.name + (p.captain ? "  · 주장" : ""), PlayerSummary(p),
                    $"컨디션 {p.condition} ({p.ConditionName}) · {CampaignEngine.StatName(p.aptitude)} 적성 · " + (Campaign.IsEligible(p) ? "출전 가능" : "은퇴 / 졸업 준비"));
                card.Action(0, "상세 / 장착 기술", () => PlayerDialog(p));
                card.Action(1, "개인 훈련", () => TrainingDialog(false, p.id), State.slots > 0 && Campaign.IsEligible(p));
            }
        }
        void AssignDialog(int index)
        {
            bool bench = index >= 6; int slot = bench ? index - 6 : index;
            modal.Open(bench ? "대기 " + (slot + 1) + " 편성" : SlotName(slot) + " 편성", "이미 등록된 선수를 선택하면 기존 위치에서 이동합니다.");
            foreach (var player in State.roster.Where(Campaign.IsEligible))
            {
                var p = player;
                var card = modal.list.Add(p.name, PlayerSummary(p), "컨디션 " + p.condition, State.fieldIds.Contains(p.id) || State.benchIds.Contains(p.id));
                card.Action(0, "이 칸에 배치", () => Act(() => bench ? Campaign.SetBench(p.id, slot) : Campaign.SetField(p.id, slot)));
            }
            if (!bench) modal.list.Add("빈 칸으로 변경", "필드 인원은 최소 3명입니다.").Action(0, "배치 해제", () => Act(() => Campaign.SetField(null, slot)));
            FinishModal();
        }
        void PlayerDialog(PlayerData p)
        {
            modal.Open(p.name + " · 선수 상세", PlayerSummary(p));
            modal.list.Add("개성과 성장", p.trait + " / " + CampaignEngine.StatName(p.aptitude) + " 성장 적성\n" + string.Join(" / ", p.trainingTraits.Select(t => PlayerDevelopment.TraitName(t) + ": " + PlayerDevelopment.TraitEffect(t))), $"경험치 {p.xp} · 출전 {p.appearances}경기 · 컨디션 {p.condition}");
            modal.list.Add("졸업 평가", $"누적 피해 {p.career.damage} · 아웃 {p.career.knockouts} · 보호 {p.career.prevented}\n지원 {p.career.support}회 · 정규 {p.career.officialWins}승 · 우승 기여 {p.career.championships}회", p.romanceResolved ? "연인 " + p.partnerName + (p.visitorThisWeek ? " / 이번 주 관람" : " / 관람 없음") : "연애 이벤트 미발생");
            foreach (TrainingStat stat in Enum.GetValues(typeof(TrainingStat)))
                modal.list.Add(CampaignEngine.StatName(stat) + " 훈련", p.trainingCounts[(int)stat] + "회 · " + (p.trainingTraits.Contains((TrainingTrait)(int)stat) ? "특성 습득 완료" : "다음 특성 확률 " + PlayerDevelopment.TraitChance(p, stat) + "%"));
            foreach (var skill in p.learned)
            {
                var id = skill; bool equipped = p.equipped.Contains(id);
                var card = modal.list.Add(SkillBook.Name(id) + " · AP " + SkillBook.Cost(id), SkillBook.Description(id), "장착 " + p.equipped.Count + "/4", equipped);
                card.Action(0, equipped ? "장착 해제" : "기술 장착", () =>
                {
                    var next = new List<SkillId>(p.equipped);
                    if (next.Contains(id)) next.Remove(id); else next.Add(id);
                    if (!Campaign.SetEquipped(p.id, next)) { Notify(Campaign.LastMessage); return; }
                    Persist(); PlayerDialog(p);
                });
            }
            var captain = modal.list.Add("팀에서의 역할", "주장은 합동 훈련의 성장을 돕습니다. 후배 육성 약속은 다음 경기 실제 출전으로 판정합니다.");
            captain.Action(0, "주장으로 임명", () => Act(() => Campaign.SetCaptain(p.id)), !p.captain && Campaign.IsEligible(p));
            if (p.year < 3 && !State.mentorEventSeen && State.roster.Any(x => x.year == 3)) captain.Action(1, "후배 육성 약속", () => Act(() => Campaign.PromiseJunior(p.id)));
            foreach (var relation in State.relationships.Where(r => r.a == p.id || r.b == p.id))
            {
                var partner = Player(relation.a == p.id ? relation.b : relation.a);
                if (partner != null) modal.list.Add(partner.name + "과의 호흡", $"합동 훈련 {relation.trainingCount}/3 · 공동 출전 {relation.sharedMatches}회");
            }
            FinishModal();
        }
        public void TrainingDialog(bool joint, string preselected = null)
        {
            var chosen = new List<string>(); if (preselected != null) chosen.Add(preselected);
            TrainingStat stat = TrainingStat.Power; bool advanced = false;
            Action draw = null;
            draw = () =>
            {
                var tuning = DugoutBalance.Current;
                bool unlocked = Campaign.HasFeature(PlayerDevelopment.TrainingFacility(stat));
                if (!unlocked) advanced = false;
                int cost = joint ? tuning.jointTrainingCost : advanced ? tuning.advancedTrainingCost : tuning.trainingCost;
                int material = joint ? 0 : advanced ? tuning.advancedTrainingMaterials : tuning.trainingMaterials;
                modal.Open(joint ? "합동 훈련" : "개인 훈련", $"준비 1회 · 운영비 {cost} · 재료 {material} · 컨디션 -{tuning.trainingConditionCost}", "훈련 확정", () =>
                {
                    if (chosen.Count != (joint ? 2 : 1)) { Notify(joint ? "두 선수를 선택하세요." : "선수를 선택하세요."); return; }
                    Act(() => joint ? Campaign.JointTrain(chosen[0], chosen[1]) : Campaign.Train(chosen[0], stat, advanced));
                });
                if (!joint)
                {
                    var p = chosen.Count == 1 ? Player(chosen[0]) : null;
                    int growth = stat == TrainingStat.HP ? tuning.hpGrowth : tuning.statGrowth;
                    if (p != null && p.aptitude == stat) growth += stat == TrainingStat.HP ? 2 : 1;
                    if (advanced) growth += stat == TrainingStat.HP ? tuning.advancedHpGrowth : tuning.advancedStatGrowth;
                    var info = modal.list.Add("선택한 훈련: " + CampaignEngine.StatName(stat), "보장 성장 +" + growth + " · 경험치 +" + tuning.trainingXp + "\n" + (p == null ? "선수 선택 필요" : p.name + " · " + CampaignEngine.StatName(p.aptitude) + " 적성 / " + (p.trainingTraits.Contains((TrainingTrait)(int)stat) ? "특성 습득 완료" : "특성 확률 " + PlayerDevelopment.TraitChance(p, stat) + "%")), advanced ? "전문 훈련 선택됨" : unlocked ? "전문 시설 사용 가능" : "전문 시설 잠김");
                    info.Action(0, advanced ? "기본 훈련으로" : "전문 훈련으로", () => { advanced = !advanced; draw(); }, unlocked);
                    foreach (TrainingStat value in Enum.GetValues(typeof(TrainingStat)))
                    {
                        var selected = value;
                        modal.list.Add(CampaignEngine.StatName(value), PlayerDevelopment.TraitName((TrainingTrait)(int)value), "집중 능력치", value == stat)
                            .Action(0, "이 능력치 선택", () => { stat = selected; draw(); });
                    }
                }
                else modal.list.Add("두 선수의 호흡", "타자·투수가 3회 함께 훈련하면 해당 두 선수의 연계 기술을 습득합니다.", Campaign.HasFeature(SchoolFeature.TacticalLab) ? "전술 연구실: XP +10 / 수비 +2" : "포지션 케미와는 별개입니다.");
                foreach (var candidate in State.roster.Where(Campaign.IsEligible))
                {
                    var p = candidate;
                    modal.list.Add(p.name, PlayerSummary(p), "컨디션 " + p.condition, chosen.Contains(p.id)).Action(0, chosen.Contains(p.id) ? "선택 해제" : "훈련 선수 선택", () =>
                    {
                        if (chosen.Contains(p.id)) chosen.Remove(p.id);
                        else { if (chosen.Count >= (joint ? 2 : 1)) chosen.RemoveAt(0); chosen.Add(p.id); }
                        draw();
                    });
                }
                FinishModal();
            };
            draw();
        }
        void RestDialog()
        {
            var players = State.roster.Where(Campaign.IsEligible).OrderBy(p => p.condition).Take(3).ToList();
            int recovery = Campaign.HasFeature(SchoolFeature.RecoveryRoom) ? DugoutBalance.Current.recoveryRoomRecovery : DugoutBalance.Current.restRecovery;
            modal.Open("휴식", "준비 1회 · 컨디션이 낮은 현역 3명 · 운영비 없음", "휴식 확정", () => Act(() => Campaign.Rest(players.Select(p => p.id))));
            foreach (var p in players) modal.list.Add(p.name, $"컨디션 {p.condition} → {Math.Min(100, p.condition + recovery)}");
            FinishModal();
        }
        void AnalysisDialog()
        {
            modal.Open("상대 분석", "준비 1회 · 대기 선수의 장착 기술 확인. 위험한 적 행동 예고는 항상 공개됩니다.");
            foreach (var school in State.schools)
            { var s = school; modal.list.Add(s.name, s.tactic).Action(0, "분석하기", () => Act(() => Campaign.Analyze(s.id))); }
            FinishModal();
        }
        void ScoutDialog()
        {
            var tuning = DugoutBalance.Current;
            modal.Open("스카우트", $"준비 1회 · 지역 {tuning.scoutCost} / 광역 {tuning.regionalScoutCost} · " + (Campaign.HasFeature(SchoolFeature.RegionalScouting) ? "광역 해금" : "광역 잠김"));
            foreach (var candidate in State.scoutCandidates)
            { var p = candidate; modal.list.Add(p.name, PlayerSummary(p), p.origin + " · " + p.trait).Action(0, "영입하기", () => Act(() => Campaign.Scout(p.id))); }
            if (State.scoutCandidates.Count == 0) modal.list.Add("후보 없음", "다음 주에 새 후보가 찾아옵니다.");
            FinishModal();
        }
        void RenderSchools(CanvasPage view)
        {
            view.summary.text = Campaign.CalendarTitle + "\n정규경기는 준비 슬롯을 모두 사용한 뒤, 친선은 준비 1회를 사용합니다.";
            foreach (var school in State.schools)
            {
                var s = school;
                var card = view.list.Add(s.name + " · " + StyleName(s.style), s.tactic, MatchFlow.LevelDescription(s.level));
                card.Action(0, "친선 준비", () => MatchPreview(s.id, true), State.slots > 0);
                card.Action(1, "상대 전력", () => OpponentDialog(s.id));
            }
        }
        void OpponentDialog(string id)
        {
            var school = Campaign.GetSchool(id);
            bool analyzed = school.analyzedYear == State.year && school.analyzedSemester == State.semester && school.analyzedWeek == State.week;
            modal.Open(school.name + " · " + MatchFlow.LevelDescription(school.level), school.tactic, "이번 주 분석 활동", () => Act(() => Campaign.Analyze(id)));
            foreach (var p in school.roster.Where(Campaign.IsEligible)) modal.list.Add(p.name, PlayerSummary(p), analyzed ? string.Join(" / ", p.equipped.Select(SkillBook.Name)) : "장착 기술은 분석 활동으로 공개");
            FinishModal();
        }
        void MatchPreview(string schoolId, bool friendly)
        {
            var school = Campaign.GetSchool(schoolId);
            if (school == null || !friendly && !Campaign.HasScheduledMatch) { Notify("이번 주 예정된 정규경기가 없습니다."); return; }
            bool valid = Campaign.ValidateRoster(out string error);
            modal.Open((friendly ? "친선" : Campaign.CalendarTitle) + " · " + school.name, school.tactic, "경기 시작", () => StartMatch(schoolId, friendly));
            modal.confirm.interactable = valid && (friendly ? State.slots > 0 : State.slots == 0);
            modal.list.Add("경기 준비", friendly ? "단일 구역 · 준비 1회 · 실제 출전 컨디션 -15" : "슬롯 소모 없음 · 실제 출전 컨디션 -20", valid ? "명단 조건 충족" : error);
            if (!friendly && State.slots > 0) modal.list.Add("준비 활동이 남아 있습니다", "준비 슬롯을 모두 사용한 뒤 출전하세요.");
            var chemistry = TeamChemistry.Describe(State.fieldIds.Select(Player).Where(p => p != null));
            modal.list.Add(MatchFlow.LevelDescription(school.level), "아군 케미: " + (chemistry.Count == 0 ? "없음" : string.Join(" / ", chemistry)), "상대 대기 2명");
            foreach (var id in State.fieldIds.Concat(State.benchIds).Where(id => Player(id) != null))
            {
                var p = Player(id); modal.list.Add(p.name, PlayerSummary(p), "컨디션 " + p.condition + (p.visitorThisWeek ? " · 연인 관람 예정" : ""));
            }
            FinishModal();
        }
        void RenderCalendar(CanvasPage view)
        {
            view.summary.text = $"{State.year}년 {State.semester}학기 · 리그 {State.leagueWins}승 {State.leagueLosses}패\n준비 슬롯 소진과 정규경기 완료 후 다음 주로 진행합니다.";
            string cup = Campaign.TournamentName;
            string[] events = { "선수단 정비 / 개막 준비", "주말리그 1차전", "주말리그 2차전", "주말리그 3차전", cup + " 준결승 / 미진출 시 자유 육성", cup + " 결승 / 학기 마무리" };
            for (int i = 1; i <= 6; i++) view.list.Add("W" + i.ToString("00"), events[i - 1], i == State.week ? Campaign.CalendarTitle : i < State.week ? "지난 일정" : "예정", i == State.week);
            view.list.Add("학기 전환", State.semester == 1 ? "3학년 경기 은퇴 · 신입생 입부" : "졸업 · 성과에 따른 시설 해금 · 재학생 진급", "컨디션은 주가 바뀌어도 자동 회복되지 않습니다.");
        }
        void RenderGrowth(CanvasPage view)
        {
            view.summary.text = "졸업은 선수 활동의 끝입니다. 성과는 학교의 새 기능을 엽니다.\n" + $"해금 {State.unlocks.Count} / 졸업 기록 {State.alumni.Count}";
            foreach (SchoolFeature value in Enum.GetValues(typeof(SchoolFeature)))
            {
                var feature = value; var unlock = State.unlocks.FirstOrDefault(u => u.feature == feature);
                bool hidden = feature == SchoolFeature.TacticalLab && unlock == null;
                var card = view.list.Add(hidden ? "??? · 숨겨진 가능성" : PlayerDevelopment.FeatureName(feature) + (unlock == null ? " [잠김]" : " [해금]"), hidden ? "선수 사이의 협력이 학교에 남기는 변화" : PlayerDevelopment.FeatureEffect(feature), unlock == null ? PlayerDevelopment.FeatureRequirement(feature) : unlock.year + "년 · " + unlock.graduateName + "의 졸업 성과");
                if (unlock != null) card.Action(0, "시설 이용", () =>
                {
                    if (feature == SchoolFeature.RegionalScouting) ScoutDialog();
                    else if (feature == SchoolFeature.RecoveryRoom) RestDialog();
                    else TrainingDialog(feature == SchoolFeature.TacticalLab);
                });
            }
            foreach (var graduate in State.alumni)
            {
                var p = graduate.player;
                view.list.Add(p.name + " · " + graduate.graduatedYear + "년 졸업", $"출전 {p.appearances}경기 · 정규 {p.career.officialWins}승 · 피해 {p.career.damage} · 보호 {p.career.prevented} · 지원 {p.career.support}", "남긴 성과: " + (graduate.unlocked.Count == 0 ? "기록 보존" : string.Join(" / ", graduate.unlocked.Select(PlayerDevelopment.FeatureName))));
            }
        }
        void TransferDialog()
        {
            modal.Open("전학 제안", "수락하면 상대 학교의 현역 명단에서 제외됩니다.", "이번 제안 거절", () => Act(() => Campaign.DeclineTransfer()));
            foreach (var id in State.pendingTransferIds.ToArray())
            {
                var p = State.schools.SelectMany(s => s.roster).FirstOrDefault(x => x.id == id);
                if (p != null) modal.list.Add(p.name, PlayerSummary(p), p.origin).Action(0, "전학 수락", () => Act(() => Campaign.AcceptTransfer(p.id)));
            }
            FinishModal();
        }
    }
}
