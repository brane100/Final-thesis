using Unity.InferenceEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DanceOverlay.Tools
{
    /// <summary>Imports the BlazePose assets and assigns the detector/landmarker ModelAssets
    /// onto the scene's PoseEstimator. One-shot editor utility.</summary>
    public static class WireBlazePose
    {
        const string Detector = "Assets/DanceOverlay/Models/pose_detection.onnx";
        const string Landmarker = "Assets/DanceOverlay/Models/pose_landmarks_detector_full.onnx";
        const string Anchors = "Assets/DanceOverlay/Resources/anchors.csv";
        const string Compute = "Assets/DanceOverlay/Resources/ComputeShaders/ImageTransform.compute";

        public static string Execute()
        {
            foreach (var p in new[] { Detector, Landmarker, Anchors, Compute })
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh();

            var det = AssetDatabase.LoadAssetAtPath<ModelAsset>(Detector);
            var lm = AssetDatabase.LoadAssetAtPath<ModelAsset>(Landmarker);
            var anchors = AssetDatabase.LoadAssetAtPath<TextAsset>(Anchors);
            var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(Compute);

            var systems = GameObject.Find("DanceSystems");
            var est = systems != null ? systems.GetComponent<DanceOverlay.PoseEstimator>() : null;
            if (est == null) return "ERROR: PoseEstimator not found";

            var so = new SerializedObject(est);
            so.FindProperty("_poseDetector").objectReferenceValue = det;
            so.FindProperty("_poseLandmarker").objectReferenceValue = lm;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(est);
            EditorSceneManager.MarkSceneDirty(est.gameObject.scene);
            EditorSceneManager.SaveScene(est.gameObject.scene);

            return "detector=" + (det != null) + " landmarker=" + (lm != null) +
                   " anchors=" + (anchors != null) + " compute=" + (compute != null) +
                   " | assigned det=" + (so.FindProperty("_poseDetector").objectReferenceValue != null) +
                   " lm=" + (so.FindProperty("_poseLandmarker").objectReferenceValue != null);
        }
    }
}
