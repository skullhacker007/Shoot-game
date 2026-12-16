using UnityEditor;
using UnityEngine;

namespace Conquerror.Interaction.EditorTools
{
    [CustomEditor(typeof(Interactor))]
    public class InteractorEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty mode = serializedObject.FindProperty("mode");

            EditorGUILayout.PropertyField(serializedObject.FindProperty("viewCamera"));
            EditorGUILayout.PropertyField(mode);

            if ((DetectionMode)mode.enumValueIndex == DetectionMode.CameraRaycast)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("maxDistance"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("castRadius"));
            }
            else
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("sphereRadius"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("viewAngle"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("sphereOriginOffset"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("requireLineOfSight"));
            }

            EditorGUILayout.PropertyField(serializedObject.FindProperty("layerMask"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("triggerInteraction"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("key"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("keyRing"));

            serializedObject.ApplyModifiedProperties();

            if (!Application.isPlaying) return;

            Interactor interactor = (Interactor)target;
            IInteractable focused = interactor.Focused;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Focused", focused == null ? "None" : focused.GetPrompt(interactor));
            EditorGUILayout.LabelField("Hold Progress", interactor.HoldProgress.ToString("0.00"));
        }
    }
}
