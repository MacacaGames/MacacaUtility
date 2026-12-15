using UnityEditor;
using UnityEngine;

namespace MacacaGames.EditorTools
{
    [CustomEditor(typeof(PaletteControl), true)]
    [CanEditMultipleObjects]
    public class PaletteControlEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
            var palette = serializedObject.FindProperty("palette");
            using (new EditorGUI.DisabledScope(!palette.hasMultipleDifferentValues && !palette.objectReferenceValue))
            {
                DrawPreviewButton("Normal", p => p.GetNormalColor());
                DrawPreviewButton("Highlighted", p => p.GetHighlightedColor());
                DrawPreviewButton("Pressed", p => p.GetPressedColor());
                DrawPreviewButton("Selected", p => p.GetSelectedColor());
                DrawPreviewButton("Disabled", p => p.GetDisabledColor());
            }
        }

        void DrawPreviewButton(string label, System.Func<SelectablePalette, SelectablePalette.PaletteSet> getColors)
        {
            if (!GUILayout.Button(label)) return;

            foreach (PaletteControl control in targets)
            {
                var properties = new SerializedObject(control);
                var palette = properties.FindProperty("palette").objectReferenceValue as SelectablePalette;
                if (!palette) continue;

                string action = "Preview " + label;
                if (control.gradient) Undo.RecordObject(control.gradient, action);
                if (control.shadowImage) Undo.RecordObject(control.shadowImage, action);
                if (control.shadowComponent) Undo.RecordObject(control.shadowComponent, action);

                palette.ChangeColor(getColors(palette), control.shadowImage, control.shadowComponent, control.gradient);
            }
        }
    }
}
