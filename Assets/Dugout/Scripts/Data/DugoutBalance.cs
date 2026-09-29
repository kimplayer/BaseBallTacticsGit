using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dugout
{
    [CreateAssetMenu(menuName = "Dugout/게임 밸런스", fileName = "DugoutBalance")]
    public sealed class DugoutBalance : ScriptableObject
    {
        [Header("훈련 / 운영비")]
        [Min(0)] public int trainingCost = 60;
        [Min(0)] public int advancedTrainingCost = 100, jointTrainingCost = 40;
        [Min(0)] public int trainingMaterials = 1, advancedTrainingMaterials = 2;
        [Min(0)] public int trainingXp = 35, trainingConditionCost = 10;
        [Min(0)] public int hpGrowth = 8, statGrowth = 3;
        [Min(0)] public int advancedHpGrowth = 6, advancedStatGrowth = 3;
        [Header("스카우트 / 회복")]
        [Min(0)] public int scoutCost = 180, regionalScoutCost = 260;
        [Range(0, 100)] public int restRecovery = 25, recoveryRoomRecovery = 35;
        [Header("기본 공격 / 보호")]
        [Min(0)] public float batterBase = 12, batterPower = .8f, pitcherBase = 10, pitcherVelocity = .7f;
        [Range(0, 90)] public int defendBase = 30, defendCap = 65, coverBase = 35, coverCap = 70;
        [Min(1)] public int defendDefenseDivisor = 4, coverDefenseDivisor = 3;
        [Header("기술별 수치 (행동 방식과 사거리는 규칙 코드에서 관리)")]
        public List<SkillTuning> skills = Defaults();

        static DugoutBalance loaded, fallback;
        // Override is also used by isolated tests. No scene or save is modified by reading tuning.
        public static DugoutBalance Override { get; set; }
        public static DugoutBalance Current
        {
            get
            {
                if (Override != null) return Override;
                if (loaded == null) loaded = Resources.Load<DugoutBalance>("DugoutBalance");
                if (loaded != null) return loaded;
                if (fallback == null) { fallback = CreateInstance<DugoutBalance>(); fallback.hideFlags = HideFlags.HideAndDontSave; }
                return fallback;
            }
        }
        public SkillTuning Skill(SkillId id) => skills?.Find(s => s.skill == id) ?? Defaults().Find(s => s.skill == id);
        static List<SkillTuning> Defaults() => new List<SkillTuning>
        {
            new SkillTuning(SkillId.Single, 1, 15, 1.1f, 0, 0, 10),
            new SkillTuning(SkillId.Double, 2, 10, .75f),
            new SkillTuning(SkillId.HomeRun, 4, 20, 1.5f, 0, 0, -8),
            new SkillTuning(SkillId.Cover, 2),
            new SkillTuning(SkillId.Fastball, 1, 14, 0, .95f),
            new SkillTuning(SkillId.Curveball, 2, 12, 0, 0, .85f),
            new SkillTuning(SkillId.Strikeout, 3, 20, 0, 1.6f, .5f),
            new SkillTuning(SkillId.Pickoff, 1, 10, 0, 0, .65f),
            new SkillTuning(SkillId.Dispel, 2),
            new SkillTuning(SkillId.Combo, 3, 20, 1.3f, 1.2f),
            new SkillTuning(SkillId.Breakthrough, 2, 8, .55f)
        };
    }

    [Serializable]
    public sealed class SkillTuning
    {
        public SkillId skill;
        [Range(0, 6)] public int ap;
        [Min(0)] public float baseDamage, powerScale, velocityScale, breakingScale;
        [Range(-40, 40)] public int accuracyBonus;
        public SkillTuning(SkillId id, int cost, float damage = 0, float power = 0, float velocity = 0, float breaking = 0, int accuracy = 0)
        { skill = id; ap = cost; baseDamage = damage; powerScale = power; velocityScale = velocity; breakingScale = breaking; accuracyBonus = accuracy; }
        public float Damage(float power, float velocity, float breaking) => baseDamage + power * powerScale + velocity * velocityScale + breaking * breakingScale;
    }
}
