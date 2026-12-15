using UnityEditor;

namespace MacacaGames.EditorTools
{
    [CustomEditor(typeof(SelectablePalette))]
    [CanEditMultipleObjects]
    public class SelectablePaletteEditor : Editor
    {
        bool showGradient = true;
        bool showShadow = true;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(true))
                DrawField("m_Script");

            DrawField(nameof(SelectablePalette.addHighlightedColor));
            DrawField(nameof(SelectablePalette.addPressedColor));

            showGradient = EditorGUILayout.Foldout(showGradient, "Main Gradient Color", true);
            if (showGradient)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    DrawField(nameof(SelectablePalette.normalColorV1));
                    DrawField(nameof(SelectablePalette.normalColorV2));
                    DrawField(nameof(SelectablePalette.disabledColorV1));
                    DrawField(nameof(SelectablePalette.disabledColorV2));
                }
            }

            showShadow = EditorGUILayout.Foldout(showShadow, "Shadow Image Color", true);
            if (showShadow)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    DrawField(nameof(SelectablePalette.shadowNormalColor));
                    DrawField(nameof(SelectablePalette.shadowDisabledColor));
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        void DrawField(string propertyName)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName));
        }
    }
}
