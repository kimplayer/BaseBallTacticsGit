string json = UnityEditor.SessionState.GetString("Dugout.ValidationSnapshot", "");
if (string.IsNullOrEmpty(json)) return "No validation snapshot to restore";
var restored = UnityEngine.JsonUtility.FromJson<Dugout.GameSave>(json);
if (restored.campaign.pendingMatch != null && string.IsNullOrEmpty(restored.campaign.pendingMatch.id)) restored.campaign.pendingMatch = null;
restored.inBattle = restored.campaign.pendingMatch != null && restored.battle != null && restored.battle.friendlies.Count > 0;
if (!restored.inBattle) restored.battle = null;
var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
if (app != null) {
    app.save = restored;
    typeof(Dugout.DugoutApp).GetField("campaign", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, new Dugout.CampaignEngine(restored.campaign));
    typeof(Dugout.DugoutApp).GetField("currentPage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, restored.inBattle ? "battle" : "home");
    app.Render();
}
Dugout.SaveStore.Save(restored);
return "Restored pre-validation player progress";
