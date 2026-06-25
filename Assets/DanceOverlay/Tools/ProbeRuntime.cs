using System.IO;
using UnityEngine;

namespace DanceOverlay.Tools
{
    /// <summary>Dev probes: runtime state dump + a Main-Camera game-view PNG capture.</summary>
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
                sb.Append("DANCER isHuman=").Append(dc.Animator.isHuman)
                  .Append(" normTime=").Append(dc.NormalizedTime.ToString("F3")).Append('\n');

            sb.Append("CAPTURE=").Append(CaptureGameView());
            return sb.ToString();
        }

        static string CaptureGameView()
        {
            var cam = Camera.main;
            if (cam == null) return "no main camera";

            int w = 1024, h = 576;
            var rt = new RenderTexture(w, h, 24);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;

            byte[] png = tex.EncodeToPNG();
            Object.Destroy(tex);
            Object.Destroy(rt);

            string dir = Path.Combine(Application.dataPath, "..", "Temp");
            Directory.CreateDirectory(dir);
            string path = Path.GetFullPath(Path.Combine(dir, "gameview.png"));
            File.WriteAllBytes(path, png);
            return path;
        }
    }
}
