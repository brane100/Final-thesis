using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// BlazePose (MediaPipe Pose) 33-landmark order. Names used by the scorer/anchor/
    /// calibration (shoulders, elbows, wrists, hips, knees, ankles, eyes, ears) keep their
    /// identifiers so those scripts need no change; the extra hand/foot/face points are new.
    /// </summary>
    public enum Joint
    {
        Nose = 0,
        LeftEyeInner = 1,
        LeftEye = 2,
        LeftEyeOuter = 3,
        RightEyeInner = 4,
        RightEye = 5,
        RightEyeOuter = 6,
        LeftEar = 7,
        RightEar = 8,
        MouthLeft = 9,
        MouthRight = 10,
        LeftShoulder = 11,
        RightShoulder = 12,
        LeftElbow = 13,
        RightElbow = 14,
        LeftWrist = 15,
        RightWrist = 16,
        LeftPinky = 17,
        RightPinky = 18,
        LeftIndex = 19,
        RightIndex = 20,
        LeftThumb = 21,
        RightThumb = 22,
        LeftHip = 23,
        RightHip = 24,
        LeftKnee = 25,
        RightKnee = 26,
        LeftAnkle = 27,
        RightAnkle = 28,
        LeftHeel = 29,
        RightHeel = 30,
        LeftFootIndex = 31,
        RightFootIndex = 32,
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
        public const int JointCount = 33;
        public readonly Landmark[] Landmarks = new Landmark[JointCount];

        /// <summary>Mean confidence of the torso joints (shoulders + hips); drives the hybrid fallback.</summary>
        public float OverallConfidence;

        /// <summary>True when a pose was produced this frame (independent of confidence).</summary>
        public bool Valid;

        public Landmark this[Joint j] => Landmarks[(int)j];

        public bool IsConfident(Joint j, float min) => Landmarks[(int)j].Confidence >= min;
    }
}
