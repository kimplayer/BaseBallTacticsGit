using System;
using System.Collections.Generic;
using System.Linq;

namespace Dugout
{
    public enum FieldPosition { Unknown, Pitcher, Catcher, FirstBase, SecondBase, ThirdBase, Shortstop, LeftField, CenterField, RightField }
    public enum TrainingTrait { Durable, Precision, Slugger, Guardian, PowerPitch, Control }
    public enum SchoolFeature { BattingLab, PitchingLab, DefenseLab, RegionalScouting, RecoveryRoom, TacticalLab }

    [Serializable]
    public class CareerRecord
    {
        public int damage, prevented, support, knockouts, wins, officialWins, championships;
    }

    [Serializable]
    public class SchoolUnlock
    {
        public SchoolFeature feature;
        public string graduateId, graduateName;
        public int year;
    }

    public static class PlayerDevelopment
    {
        public static readonly FieldPosition[] BatterPositions = { FieldPosition.Catcher, FieldPosition.Shortstop,
            FieldPosition.SecondBase, FieldPosition.CenterField, FieldPosition.LeftField, FieldPosition.RightField,
            FieldPosition.FirstBase, FieldPosition.ThirdBase };

        public static void Normalize(PlayerData p, int index = 0)
        {
            if (p == null) return;
            if (p.position == FieldPosition.Unknown || p.role == PlayerRole.Pitcher && p.position != FieldPosition.Pitcher)
                p.position = p.role == PlayerRole.Pitcher ? FieldPosition.Pitcher : BatterPositions[Math.Abs(index) % BatterPositions.Length];
            if (p.developmentVersion == 0)
            {
                p.aptitude = p.role == PlayerRole.Pitcher ? (index % 2 == 0 ? TrainingStat.Velocity : TrainingStat.Breaking)
                    : (TrainingStat)new[] { 1, 2, 3, 0 }[Math.Abs(index) % 4];
                p.developmentVersion = 1;
            }
            if (p.trainingCounts == null || p.trainingCounts.Length != 6) p.trainingCounts = new int[6];
            if (p.trainingTraits == null) p.trainingTraits = new List<TrainingTrait>();
            if (p.career == null) p.career = new CareerRecord();
            if (p.comboPartners == null) p.comboPartners = new List<string>();
        }

        public static string PositionName(FieldPosition p)
        {
            switch (p)
            {
                case FieldPosition.Pitcher: return "투수"; case FieldPosition.Catcher: return "포수";
                case FieldPosition.FirstBase: return "1루수"; case FieldPosition.SecondBase: return "2루수";
                case FieldPosition.ThirdBase: return "3루수"; case FieldPosition.Shortstop: return "유격수";
                case FieldPosition.LeftField: return "좌익수"; case FieldPosition.CenterField: return "중견수";
                case FieldPosition.RightField: return "우익수"; default: return "미정";
            }
        }

        public static string TraitName(TrainingTrait t) => new[] { "강인한 체력", "정밀 타격", "장타 본능", "수비 장인", "강속구", "정교한 제구" }[(int)t];
        public static string TraitEffect(TrainingTrait t) => new[] { "경기 최대 HP +15", "명중률 +5%p", "타격 피해 +8%", "경기 수비 +6 / 보호 +5%p", "투구 피해 +8%", "표식 지속 +1라운드 / 약화 +5%p" }[(int)t];
        public static bool Has(PlayerData p, TrainingTrait t) => p.trainingTraits != null && p.trainingTraits.Contains(t);
        public static int TraitChance(PlayerData p, TrainingStat stat)
        {
            int trained = p.trainingCounts[(int)stat];
            return trained >= 4 ? 100 : 20 + trained * 15;
        }

        public static string FeatureName(SchoolFeature f) => new[] { "전문 타격 훈련", "전문 투구 훈련", "수비 협력 훈련", "광역 스카우트", "회복실", "전술 연구실" }[(int)f];
        public static string FeatureEffect(SchoolFeature f) => new[] {
            "컨택·파워 전문 훈련 선택 가능. 성장량 증가, 운영비 100·재료 2.",
            "구속·변화구 전문 훈련 선택 가능. 성장량 증가, 운영비 100·재료 2.",
            "수비 전문 훈련 선택 가능. 성장량 증가, 운영비 100·재료 2.",
            "매주 광역 후보 2명 추가. 더 높은 기본 능력치, 영입비 260.",
            "체력 전문 훈련 선택 가능 / 휴식 회복량 25 → 35.",
            "합동 훈련 경험치 +10, 두 선수 수비 +2. 졸업생의 참여 없이 학교가 제공." }[(int)f];
        public static string FeatureRequirement(SchoolFeature f) => new[] {
            "졸업 선수: 출전 3회 + 누적 피해 500 또는 컨택·파워 훈련 합계 6회",
            "졸업 투수: 출전 3회 + 지원 8회 또는 구속·변화구 훈련 합계 6회",
            "졸업 선수: 출전 3회 + 실제 보호량 180 또는 수비 훈련 6회",
            "졸업 선수: 실제 출전한 정규경기 2승",
            "졸업 선수: 출전 3회 + 체력 훈련 6회",
            "여러 동료의 위기를 해결한 선수의 졸업이 새로운 길을 엽니다." }[(int)f];
        public static SchoolFeature TrainingFacility(TrainingStat s) => s == TrainingStat.HP ? SchoolFeature.RecoveryRoom
            : s == TrainingStat.Defense ? SchoolFeature.DefenseLab
            : s == TrainingStat.Contact || s == TrainingStat.Power ? SchoolFeature.BattingLab : SchoolFeature.PitchingLab;

        public static List<SchoolFeature> GraduationFeatures(PlayerData p)
        {
            Normalize(p);
            var result = new List<SchoolFeature>();
            if (p.career.officialWins >= 2) result.Add(SchoolFeature.RegionalScouting);
            if (p.appearances < 3) return result;
            if (p.career.damage >= 500 || p.trainingCounts[1] + p.trainingCounts[2] >= 6) result.Add(SchoolFeature.BattingLab);
            if (p.role == PlayerRole.Pitcher && (p.career.support >= 8 || p.trainingCounts[4] + p.trainingCounts[5] >= 6)) result.Add(SchoolFeature.PitchingLab);
            if (p.career.prevented >= 180 || p.trainingCounts[3] >= 6) result.Add(SchoolFeature.DefenseLab);
            if (p.trainingCounts[0] >= 6) result.Add(SchoolFeature.RecoveryRoom);
            if (p.career.support >= 12) result.Add(SchoolFeature.TacticalLab);
            return result;
        }
    }

    public static class TeamChemistry
    {
        static readonly FieldPosition[][] Groups = {
            new[] { FieldPosition.Shortstop, FieldPosition.SecondBase, FieldPosition.CenterField },
            new[] { FieldPosition.Pitcher, FieldPosition.Catcher },
            new[] { FieldPosition.LeftField, FieldPosition.RightField },
            new[] { FieldPosition.FirstBase, FieldPosition.ThirdBase }
        };
        static readonly string[] Names = { "중앙 수비: 해당 3명 수비 +12", "배터리: 투수 구속·변화구 +6 / 포수 컨택 +6",
            "외야 협력: 해당 2명 수비 +8·컨택 +4", "코너 수비: 해당 2명 수비 +8·파워 +4" };
        public static List<string> Describe(IEnumerable<PlayerData> field)
        {
            var positions = new HashSet<FieldPosition>(field.Select(p => p.position));
            return Enumerable.Range(0, Groups.Length).Where(i => Groups[i].All(positions.Contains)).Select(i => Names[i]).ToList();
        }
        public static string AllRules => string.Join("\n", Names);
        public static PlayerStats Effective(BattleState battle, BattleUnit unit)
        {
            var p = unit.player; var s = p.stats;
            var value = new PlayerStats { hp = s.hp, contact = s.contact, power = s.power, defense = s.defense, velocity = s.velocity, breaking = s.breaking };
            if (PlayerDevelopment.Has(p, TrainingTrait.Guardian)) value.defense += 6;
            if (PlayerDevelopment.Has(p, TrainingTrait.Durable)) value.hp += 15;
            if (!unit.IsField) return value;
            var positions = new HashSet<FieldPosition>((unit.friendly ? battle.friendlies : battle.enemies).Where(u => u.IsField).Select(u => u.player.position));
            for (int i = 0; i < Groups.Length; i++)
            {
                if (!Groups[i].Contains(p.position) || !Groups[i].All(positions.Contains)) continue;
                if (i == 0) value.defense += 12;
                if (i == 1 && p.position == FieldPosition.Pitcher) { value.velocity += 6; value.breaking += 6; }
                if (i == 1 && p.position == FieldPosition.Catcher) value.contact += 6;
                if (i == 2) { value.defense += 8; value.contact += 4; }
                if (i == 3) { value.defense += 8; value.power += 4; }
            }
            if (unit.visitorPresent) { value.contact += 5; value.defense += 5; }
            return value;
        }
    }
}
