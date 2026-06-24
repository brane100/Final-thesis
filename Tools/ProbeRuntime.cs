using UnityEngine;
using DanceOverlay;

public static class ProbeRuntime
{
    public static void Execute()
    {
        var app = Object.FindObjectOfType<AppController>();
        if (app == null) { Debug.Log("[Probe] No AppController found (not playing?)"); return; }

        var webcam = Object.FindObjectOfType<WebcamManager>();
        var pose = Object.FindObjectOfType<PoseEstimator>();
        var anchor = Object.FindObjectOfType<HybridAnchorController>();
        var scorer = Object.FindObjectOfType<PoseScorer>();

        string camInfo = webcam != null
            ? $"status={webcam.Status} ready={webcam.IsReady} tex={(webcam.Texture != null ? webcam.Texture.width + "x" + webcam.Texture.height : "null")}"
            : "no webcam";

        string poseInfo = pose != null
            ? $"ready={pose.Ready} valid={pose.Result.Valid} conf={pose.Result.OverallConfidence:0.00}"
            : "no pose";

        string trackInfo = anchor != null ? $"tracking={anchor.Tracking}" : "no anchor";
        string scoreInfo = scorer != null ? $"scoreValid={scorer.Valid} score={scorer.Score:0.00}" : "no scorer";

        Debug.Log($"[Probe] devices={WebcamManager.Devices.Length} | status='{app.StatusMessage}' running={app.Running} | CAM {camInfo} | POSE {poseInfo} | {trackInfo} | {scoreInfo}");
    }
}
