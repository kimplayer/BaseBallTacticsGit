using UnityEngine;
using UnityEngine.UI;

namespace Dugout
{
    public sealed class CanvasBattleView : MonoBehaviour
    {
        public CanvasSlot[] slots;
        public Text matchTitle, phase, ap, selectedPlayer, commandDescription, chemistry;
        public CanvasList intents, orders, log;
        public Button[] skills;
        public Text[] skillLabels;
        public GameObject[] skillSelected;
        public CanvasCommand execute, fillWait, continueButton;
        public Text continueLabel;
    }
}
