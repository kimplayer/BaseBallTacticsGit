using System;
using System.Collections.Generic;

namespace Dugout
{
    public enum PlayerRole { Batter, Pitcher }
    public enum SkillId { Attack, Move, Defend, Swap, Wait, Single, Double, HomeRun, Cover, Fastball, Curveball, Strikeout, Pickoff, Dispel, Combo, Breakthrough }
    public enum SchoolStyle { Fortress, Slugger, Relay }

    [Serializable]
    public class PlayerStats
    {
        public int hp = 120, contact = 70, power = 50, defense = 40, velocity = 55, breaking = 45;
    }

    [Serializable]
    public class PlayerData
    {
        public string id, name, origin = "한울고", trait = "성실", tag = "배터리";
        public PlayerRole role;
        public int year = 1, level = 1, xp, condition = 100, appearances;
        public PlayerStats stats = new PlayerStats();
        public List<SkillId> learned = new List<SkillId>();
        public List<SkillId> equipped = new List<SkillId>();
        public List<string> comboPartners = new List<string>();
        public bool captain;
        public FieldPosition position;
        public TrainingStat aptitude;
        public int developmentVersion;
        public int[] trainingCounts = new int[6];
        public List<TrainingTrait> trainingTraits = new List<TrainingTrait>();
        public CareerRecord career = new CareerRecord();
        public bool graduated, romanceResolved, visitorInvited, visitorThisWeek;
        public string partnerName;
        public string PositionName => PlayerDevelopment.PositionName(position);
        public string RoleName => role == PlayerRole.Batter ? "타자" : "투수";
        public string ConditionName => condition >= 70 ? "좋음" : condition >= 40 ? "보통" : "저하";
    }

    public static class SkillBook
    {
        public static int Cost(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Single: case SkillId.Fastball: case SkillId.Pickoff: return 1;
                case SkillId.Double: case SkillId.Cover: case SkillId.Curveball:
                case SkillId.Breakthrough: case SkillId.Dispel: return 2;
                case SkillId.Strikeout: case SkillId.Combo: return 3;
                case SkillId.HomeRun: return 4;
                default: return 0;
            }
        }
        public static string Name(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Attack: return "기본 공격";
                case SkillId.Move: return "이동";
                case SkillId.Defend: return "기본 방어";
                case SkillId.Swap: return "교체";
                case SkillId.Wait: return "대기";
                case SkillId.Single: return "안타";
                case SkillId.Double: return "2루타";
                case SkillId.HomeRun: return "홈런";
                case SkillId.Cover: return "호수비";
                case SkillId.Fastball: return "직구";
                case SkillId.Curveball: return "변화구";
                case SkillId.Strikeout: return "삼진";
                case SkillId.Pickoff: return "견제구";
                case SkillId.Dispel: return "전술 해제";
                case SkillId.Combo: return "배터리 연계";
                case SkillId.Breakthrough: return "수비 돌파";
                default: return skill.ToString();
            }
        }
        public static string Description(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Attack: return "타자: 전열에서 적 전열 타격 / 투수: 원거리 투구";
                case SkillId.Move: return "우리 진영의 빈칸으로 이동. 자동 전진하지 않습니다.";
                case SkillId.Defend: return "다음 아군 단계까지 자신의 다음 피격을 경감합니다.";
                case SkillId.Swap: return "미투입 대기선수와 교체. 내려온 선수는 이번 경기 재출전 불가.";
                case SkillId.Wait: return "이번 행동을 넘깁니다. AP를 다음 라운드로 이월하세요.";
                case SkillId.Single: return "높은 명중률의 전열 타격. 파워 기반 피해.";
                case SkillId.Double: return "적 전열 한 명에게 2연속 타격.";
                case SkillId.HomeRun: return "적 전열 전체에 강력한 타격.";
                case SkillId.Cover: return "공격 기회를 써서 아군 한 명의 다음 피격을 크게 경감. 강타 예고에 대응하세요.";
                case SkillId.Fastball: return "원거리 구속 기반 피해와 표식 1개.";
                case SkillId.Curveball: return "변화구 기반 피해, 공격 약화와 표식 1개.";
                case SkillId.Strikeout: return "표식 2개를 소모하는 강력한 투구. 즉시 아웃은 아닙니다.";
                case SkillId.Pickoff: return "AP 1 · 전/후열 한 명에게 낮은 피해와 다음 공격 35% 약화. 위험한 공격 예고를 견제하세요.";
                case SkillId.Dispel: return "적 보호 또는 아군 표식·약화를 모두 해제. 공격 대신 상태를 정리합니다.";
                case SkillId.Combo: return "타자·투수 두 명의 행동과 AP 3을 함께 쓰는 연계 공격.";
                case SkillId.Breakthrough: return "AP 2 · 적 보호를 먼저 제거하고 약한 타격. 보호 대상에게 먼저 사용한 뒤 동료의 강타를 연결하세요.";
                default: return "";
            }
        }
    }
}
