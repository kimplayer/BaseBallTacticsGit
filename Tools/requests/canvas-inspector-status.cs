var result=new System.Collections.Generic.List<object>();
foreach(var window in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEditor.EditorWindow>()) {
    if(window.GetType().Name!="InspectorWindow") continue;
    var prop=window.GetType().GetProperty("isLocked",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
    result.Add(new { title=window.titleContent.text, locked=prop==null?"unknown":prop.GetValue(window,null).ToString() });
}
return new { selection=UnityEditor.Selection.activeGameObject==null?"none":UnityEditor.Selection.activeGameObject.name, inspectors=result };
