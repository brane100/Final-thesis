using UnityEngine;

namespace DanceOverlay
{
    /// <summary>COCO-17 keypoint order, matching MoveNet SinglePose output.</summary>
    public enum Joint
    {
        Nose = 0,
        LeftEye = 1,
        RightEye = 2,
        LeftEar = 3,
        RightEar = 4,
        LeftShoulder = 5,
        RightShoulder = 6,
        LeftElbow = 7,
        RightElbow = 8,
        LeftWrist = 9,
        RightWrist = 10,
        LeftHip = 11,
        RightHip = 12,
        LeftKnee = 13,
        RightKnee = 14,
        LeftAnkle = 15,
        RightAnkle = 16,
    }

    public struct Landmark
    {
        /// <summary>Normalised viewport coords in the mirrored display space: x right [0..1], y up [0..1].</summary>
        public Vector2 Viewport;
        public float Confidence;
    }

    /// <summary>
    /// Per-frame pose detection result. Reused/allocated once to avoid GC churn.
    /// Coordinates are already mirrored to match the selfie-style display feed.
    /// </summary>
    public class PoseResult
    {
        public const int JointCount = 17;
        public readonly Landmark[] Landmarks = new Landmark[JointCount];

        /// <summary>Mean confidence of the torso joints (shoulders + hips); drives the hybrid fallback.</summary>
        public float OverallConfidence;

        /// <summary>True when a pose was produced this frame (independent of confidence).</summary>
        public bool Valid;

        public Landmark this[Joint j] => Landmarks[(int)j];

        public bool IsConfident(Joint j, float min) => Landmarks[(int)j].Confidence >= min;
    }
}
