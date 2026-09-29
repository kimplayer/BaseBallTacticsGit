using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dugout
{
    public sealed class CanvasModal : MonoBehaviour
    {
        public Text title, description;
        public CanvasList list;
        public ScrollRect scroll;
        public Button close, confirm;
        public Text confirmLabel;
        public void Open(string heading, string message, string actionLabel = null, Action action = null)
        {
            gameObject.SetActive(true); title.text = heading; description.text = message;
            list.Begin();
            confirm.gameObject.SetActive(action != null); confirm.interactable = true; confirm.onClick.RemoveAllListeners();
            if (action != null) { confirmLabel.text = actionLabel; confirm.onClick.AddListener(() => action()); }
            close.onClick.RemoveAllListeners(); close.onClick.AddListener(() => gameObject.SetActive(false));
            if (scroll != null) scroll.verticalNormalizedPosition = 1;
        }
    }
}
