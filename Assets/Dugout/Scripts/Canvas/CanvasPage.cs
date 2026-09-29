using UnityEngine;
using UnityEngine.UI;

namespace Dugout
{
    public enum ClubPage { Home, Roster, Schools, Calendar, Growth, Battle }
    public sealed class CanvasPage : MonoBehaviour
    {
        public ClubPage page;
        [Tooltip("제목은 정적 텍스트입니다. 플레이 중에도 코드가 덮어쓰지 않습니다.")]
        public Text heading;
        public Text summary;
        public CanvasList list;
        public Button[] formation = new Button[0];
        public Text[] formationLabels = new Text[0];
    }
}
