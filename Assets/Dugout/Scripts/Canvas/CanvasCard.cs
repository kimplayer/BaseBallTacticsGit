using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dugout
{
    // A real prefab view. Binding changes content only, never RectTransforms, colors or fonts.
    public sealed class CanvasCard : MonoBehaviour
    {
        public Text title, body, detail;
        public Button primary, secondary, tertiary;
        public Text primaryLabel, secondaryLabel, tertiaryLabel;
        public GameObject selection;
        public void Bind(string heading, string description, string extra = "", bool selected = false)
        {
            title.text = heading; body.text = description; detail.text = extra;
            if (selection != null) selection.SetActive(selected);
            Action(0, null, null); Action(1, null, null); Action(2, null, null);
        }
        public void Action(int index, string label, Action action, bool enabled = true)
        {
            var button = index == 0 ? primary : index == 1 ? secondary : tertiary;
            var text = index == 0 ? primaryLabel : index == 1 ? secondaryLabel : tertiaryLabel;
            if (button == null) return;
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(action != null);
            button.interactable = enabled;
            if (text != null && label != null) text.text = label;
            if (action != null) button.onClick.AddListener(() => action());
        }
    }
}
