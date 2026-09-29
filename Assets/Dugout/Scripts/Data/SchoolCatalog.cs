using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dugout
{
    [CreateAssetMenu(menuName = "Dugout/상대 학교 설정", fileName = "SchoolCatalog")]
    public sealed class SchoolCatalog : ScriptableObject
    {
        [Tooltip("ID는 저장 데이터 연결 키입니다. 기존 3개 ID를 유지하세요. 초기 수준은 새 캠페인, 배율은 다음 경기부터 적용됩니다.")]
        public List<SchoolDefinition> schools = new List<SchoolDefinition>
        {
            new SchoolDefinition { id = "fortress", schoolName = "철벽고", style = SchoolStyle.Fortress, initialLevel = 1, tactic = "엄호와 수비 케미로 버팁니다. 보호를 돌파한 뒤 집중 공격하세요." },
            new SchoolDefinition { id = "slugger", schoolName = "강타고", style = SchoolStyle.Slugger, initialLevel = 2, tactic = "AP를 모아 강타를 준비합니다. 예고된 칸에서 이동하거나 방어로 대응하세요." },
            new SchoolDefinition { id = "relay", schoolName = "균형고", style = SchoolStyle.Relay, initialLevel = 3, tactic = "보호·표식·집중 공격을 연결합니다. 전술 해제와 견제로 연결을 끊으세요." }
        };
        static SchoolCatalog loaded, fallback;
        public static SchoolCatalog Override { get; set; }
        public static SchoolCatalog Current
        {
            get
            {
                if (Override != null) return Override;
                if (loaded == null) loaded = Resources.Load<SchoolCatalog>("SchoolCatalog");
                if (loaded != null) return loaded;
                if (fallback == null) { fallback = CreateInstance<SchoolCatalog>(); fallback.hideFlags = HideFlags.HideAndDontSave; }
                return fallback;
            }
        }
        public SchoolDefinition Find(string id) => schools?.Find(s => s.id == id);
    }
    [Serializable]
    public sealed class SchoolDefinition
    {
        public string id, schoolName;
        public SchoolStyle style;
        [Range(1, 3)] public int initialLevel = 1;
        [TextArea(2, 4)] public string tactic;
        [Range(.25f, 3)] public float matchHpMultiplier = 1, matchAttackMultiplier = 1, matchDefenseMultiplier = 1;
    }
}
