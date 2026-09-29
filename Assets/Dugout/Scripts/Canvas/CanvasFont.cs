using UnityEngine;
using UnityEngine.UI;

namespace Dugout
{
    // Uses the bundled font in Edit and Play Mode; never replaces a designer's assigned font.
    // A font assigned by the designer on an individual Text always takes precedence.
    [ExecuteAlways]
    public sealed class CanvasFont : MonoBehaviour
    {
        public Font fallbackFont;
        void OnEnable() { Apply(); }
        public void Apply()
        {
            if (fallbackFont == null) return;
            foreach (var text in GetComponentsInChildren<Text>(true))
                if (text.font == null) text.font = fallbackFont;
        }
    }
}
