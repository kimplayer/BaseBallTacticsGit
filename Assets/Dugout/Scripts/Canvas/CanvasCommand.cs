using UnityEngine;
using UnityEngine.UI;

namespace Dugout
{
    public enum ClubCommand { Navigate, Save, Help, Train, JointTrain, Rest, Scout, Analyze, AdvanceWeek, ScheduledMatch, Transfers, Invite, DeclineRomance, Execute, FillWait, BattleRoster, BattleContinue }
    public sealed class CanvasCommand : MonoBehaviour
    {
        public ClubCommand command;
        public ClubPage page;
        public Button button;
        public CanvasApp owner;
        public void Invoke() { if (owner != null && Application.isPlaying) owner.Dispatch(this); }
        public void Bind(CanvasApp app)
        {
            owner = app;
            button.onClick.RemoveAllListeners();
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == this) return;
            button.onClick.AddListener(Invoke);
        }
    }
}
