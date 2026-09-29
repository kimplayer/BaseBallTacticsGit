using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dugout.Editor
{
    [CustomEditor(typeof(CanvasApp))]
    public sealed class CanvasAppInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var app = (CanvasApp)target;
            EditorGUILayout.HelpBox("Play 없이 아래 버튼으로 편집할 화면을 선택하세요. Pages 아래의 Text / Image / RectTransform을 직접 편집합니다. 동적 선수 카드 모양은 Prefabs/Canvas의 프리팹에서 수정하세요.", MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                string[] labels = { "홈", "선수단", "학교 대결", "시즌 일정", "학교 성장", "전투" };
                for (int i = 0; i < labels.Length; i++)
                    if (GUILayout.Button(labels[i] + " 화면 편집")) Preview(app, (ClubPage)i);
                if (GUILayout.Button("팝업 창 편집"))
                { Undo.RecordObject(app.modal.gameObject, "Preview dialog"); app.modal.gameObject.SetActive(!app.modal.gameObject.activeSelf); EditorUtility.SetDirty(app.modal.gameObject); }
            }
            EditorGUILayout.Space(); DrawDefaultInspector();
        }
        public static void Preview(CanvasApp app, ClubPage page)
        {
            if (Application.isPlaying || app == null || app.pages == null) return;
            foreach (var view in app.pages)
            { Undo.RecordObject(view.gameObject, "Preview Canvas page"); view.gameObject.SetActive(view.page == page); EditorUtility.SetDirty(view.gameObject); }
            if (app.modal != null) { Undo.RecordObject(app.modal.gameObject, "Preview Canvas page"); app.modal.gameObject.SetActive(false); }
            if (app.notificationPanel != null) app.notificationPanel.SetActive(false);
            app.GetComponent<CanvasFont>()?.Apply();
            if (app.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(app.gameObject.scene);
            Selection.activeGameObject = app.gameObject;
            FrameCanvas(app);
        }
        public static void FrameCanvas(CanvasApp app)
        {
            var viewWindow = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)app.transform;
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            float width = Vector3.Distance(corners[0], corners[3]), height = Vector3.Distance(corners[0], corners[1]);
            float aspect = Mathf.Max(.1f, viewWindow.camera.aspect);
            viewWindow.in2DMode = true;
            viewWindow.LookAt((corners[0] + corners[2]) * .5f, Quaternion.identity, Mathf.Max(height, width / aspect) * .58f, true, true);
            foreach (var text in app.GetComponentsInChildren<UnityEngine.UI.Text>()) text.SetAllDirty();
            Canvas.ForceUpdateCanvases();
            viewWindow.Focus(); viewWindow.Repaint();
        }
    }
}
