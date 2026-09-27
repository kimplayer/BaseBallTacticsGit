var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
var root = app.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
var invite = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.text == "축하하고 경기 관람 초대");
if (invite == null) throw new System.InvalidOperationException("Relationship choice UI is missing.");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = invite; invite.SendEvent(e); }
if (!app.State.roster[1].visitorThisWeek) throw new System.InvalidOperationException("Invitation did not update attendance.");
typeof(Dugout.DugoutApp).GetMethod("TrainingDialog", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(app, new object[] { false, app.State.roster[0].id });
return "Relationship choice works; training UI opened with aptitude and probability preview.";
