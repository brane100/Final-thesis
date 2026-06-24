using UnityEngine;

namespace DanceOverlay.Tools
{
    /// <summary>Dumps live runtime state of the dance pipeline for verification.</summary>
    public static class ProbeRuntime
    {
        public static string Execute()
        {
            var systems = GameObject.Find("DanceSystems");
            if (systems == null) return "DanceSystems not found (in Play mode?)";

            var app = systems.GetComponent<DanceOverlay.AppController>();
            var anchor = systems.GetComponent<DanceOverlay.HybridAnchorController>();
            var scorer = systems.GetComponent<DanceOverlay.PoseScorer>();
            var pose = systems.GetComponent<DanceOverlay.PoseEstimator>();

            var sb = new System.Text.StringBuilder();
            sb.Append("APP running=").Append(app.Running).Append(" status='").Append(app.StatusMessage).Append("'\n");

            var cam = app.Webcam;
            sb.Append("CAM status=").Append(cam.Status).Append(" ready=").Append(cam.IsReady)
              .Append(" tex=").Append(cam.Texture != null ? cam.Texture.width + "x" + cam.Texture.height : "null").Append('\n');

            var r = pose.Result;
            sb.Append("POSE ready=").Append(pose.Ready).Append(" valid=").Append(r != null && r.Valid)
              .Append(" conf=").Append(r != null ? r.OverallConfidence.ToString("F2") : "n/a").Append('\n');

            sb.Append("ANCHOR tracking=").Append(anchor.Tracking).Append('\n');
            sb.Append("SCORE valid=").Append(scorer.Valid).Append(" score=").Append(scorer.Score.ToString("F2")).Append('\n');

            var dc = app.Dancer;
            if (dc != null && dc.Animator != null)
            {
                var an = dc.Animator;
                sb.Append("DANCER hasClip=").Append(dc.HasClip)
                  .Append(" isHuman=").Append(an.isHuman)
                  .Append(" avatar=").Append(an.avatar != null)
                  .Append(" normTime=").Append(dc.NormalizedTime.ToString("F3")).Append('\n');

                // Confirm a few bones project on-screen (viewport 0..1).
                var camMain = Camera.main;
                var lh = an.GetBoneTransform(HumanBodyBones.LeftHand);
                var head = an.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) sb.Append(" headVP=").Append(((Vector2)(Vector3)camMain.WorldToViewportPoint(head.position)).ToString("F2"));
                if (lh != null) sb.Append(" leftHandVP=").Append(((Vector2)(Vector3)camMain.WorldToViewportPoint(lh.position)).ToString("F2"));
                sb.Append('\n');
            }
            else sb.Append("DANCER null or no animator\n");

            return sb.ToString();
        }
    }
}
