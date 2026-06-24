using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DanceOverlay
{
    /// <summary>
    /// Drives the Humanoid dancer from a single AnimationClip via a PlayableGraph
    /// (no AnimatorController asset required). Supports play/pause, restart, slow-mo,
    /// scrub and an optional looped practice section.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class DancerController : MonoBehaviour
    {
        [SerializeField] Animator _animator;
        [SerializeField] AnimationClip _clip;
        [SerializeField] bool _loopSection;
        [SerializeField, Range(0f, 1f)] float _loopStart = 0f;
        [SerializeField, Range(0f, 1f)] float _loopEnd = 1f;

        PlayableGraph _graph;
        AnimationClipPlayable _clipPlayable;
        float _speed = 1f;
        bool _paused;

        public Animator Animator => _animator;
        public float NormalizedTime { get; private set; }
        public bool HasClip => _clip != null;

        void Awake()
        {
            if (_animator == null) _animator = GetComponent<Animator>();
        }

        void OnEnable()
        {
            if (_clip != null) BuildGraph();
        }

        void OnDisable()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        /// <summary>Assign (or replace) the dance clip at runtime, e.g. after the FBX is wired.</summary>
        public void SetClip(AnimationClip clip)
        {
            _clip = clip;
            if (isActiveAndEnabled && _clip != null) BuildGraph();
        }

        void BuildGraph()
        {
            if (_graph.IsValid()) _graph.Destroy();
            _graph = PlayableGraph.Create("DancerGraph");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            var output = AnimationPlayableOutput.Create(_graph, "Anim", _animator);
            _clipPlayable = AnimationClipPlayable.Create(_graph, _clip);
            _clipPlayable.SetApplyFootIK(false);
            output.SetSourcePlayable(_clipPlayable);

            _clipPlayable.SetSpeed(_paused ? 0f : _speed);
            _graph.Play();
        }

        void Update()
        {
            if (!_graph.IsValid() || _clip == null || _clip.length <= 0f) return;

            double dur = _clip.length;
            double t = _clipPlayable.GetTime();

            if (_loopSection)
            {
                double a = Mathf.Min(_loopStart, _loopEnd) * dur;
                double b = Mathf.Max(_loopStart, _loopEnd) * dur;
                if (t > b || t < a) { t = a; _clipPlayable.SetTime(a); }
            }
            else if (t >= dur)
            {
                t %= dur;
                _clipPlayable.SetTime(t);
            }

            NormalizedTime = (float)(t / dur);
        }

        public void Play() { _paused = false; if (_clipPlayable.IsValid()) _clipPlayable.SetSpeed(_speed); }
        public void Pause() { _paused = true; if (_clipPlayable.IsValid()) _clipPlayable.SetSpeed(0f); }
        public void TogglePause() { if (_paused) Play(); else Pause(); }
        public void Restart() { if (_clipPlayable.IsValid()) _clipPlayable.SetTime(0d); }

        public void SetSpeed(float speed)
        {
            _speed = Mathf.Max(0f, speed);
            if (!_paused && _clipPlayable.IsValid()) _clipPlayable.SetSpeed(_speed);
        }

        public void Scrub(float normalized)
        {
            if (_clipPlayable.IsValid()) _clipPlayable.SetTime(Mathf.Clamp01(normalized) * _clip.length);
        }

        public void SetLoopSection(bool enabled, float start, float end)
        {
            _loopSection = enabled;
            _loopStart = start;
            _loopEnd = end;
        }
    }
}
