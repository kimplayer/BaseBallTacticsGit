using UnityEngine;
using UnityEngine.UI;

namespace Dugout
{
    public sealed class CanvasSlot : MonoBehaviour
    {
        public bool enemy;
        [Range(0, 5)] public int slot;
        public Button button;
        public Text playerName, position, health, status;
        public Image healthFill;
        public GameObject selected, target;
        public void Bind(BattleUnit unit, bool isSelected, bool isTarget, bool enabled)
        {
            playerName.text = unit == null ? "빈 칸" : unit.Name;
            position.text = unit == null ? (slot < 3 ? "전열" : "후열") + " " + (slot % 3 + 1) : unit.player.PositionName;
            health.text = unit == null ? "—" : unit.hp + " / " + unit.maxHp;
            if (healthFill != null) healthFill.fillAmount = unit == null ? 0 : (float)unit.hp / unit.maxHp;
            if (selected != null) selected.SetActive(isSelected);
            if (target != null) target.SetActive(isTarget);
            button.interactable = enabled;
        }
    }
}
