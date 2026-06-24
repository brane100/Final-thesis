using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DanceOverlay
{
    /// <summary>
    /// Drives the dancer's glow colour (via the shader's <c>_MatchColor</c> property) from
    /// the smoothed match score: red on mismatch, green on match, with a neutral colour
    /// while scoring is unavailable (tracking fallback). Also updates the score bar/readout.
    /// </summary>
    public class GlowFeedback : MonoBehaviour
    {
        [SerializeField] Renderer[] _renderers;
        [SerializeField] Color _missColor = new Color(1f, 0.15f, 0.1f);
        [SerializeField] Color _matchColor = new Color(0.15f, 1f, 0.2f);
        [SerializeField] Color _neutralColor = new Color(0.55f, 0.55f, 0.2f);
        [SerializeField] float _colorDamping = 6f;

        [Header("UI (optional)")]
        [SerializeField] Image _scoreBar;
        [SerializeField] TMP_Text _scoreText;

        static readonly int MatchColorId = Shader.PropertyToID("_MatchColor");

        PoseScorer _scorer;
        MaterialPropertyBlock _mpb;
        Color _current;

        public void Init(PoseScorer scorer) => _scorer = scorer;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _current = _neutralColor;
            if (_renderers == null || _renderers.Length == 0)
                _renderers = GetComponentsInChildren<Renderer>();
        }

        void Update()
        {
            Color target;
            float shown; // 0..1 when scoring, <0 when unavailable

            if (_scorer != null && _scorer.Valid)
            {
                target = Color.Lerp(_missColor, _matchColor, _scorer.Score);
                shown = _scorer.Score;
            }
            else
            {
                target = _neutralColor;
                shown = -1f;
            }

            _current = Color.Lerp(_current, target, 1f - Mathf.Exp(-_colorDamping * Time.deltaTime));

            if (_renderers != null)
            {
                foreach (Renderer rend in _renderers)
                {
                    if (rend == null) continue;
                    rend.GetPropertyBlock(_mpb);
                    _mpb.SetColor(MatchColorId, _current);
                    rend.SetPropertyBlock(_mpb);
                }
            }

            if (_scoreBar != null)
            {
                if (shown >= 0f) _scoreBar.fillAmount = shown;
                _scoreBar.color = _current;
            }
            if (_scoreText != null)
                _scoreText.text = shown < 0f ? "--" : Mathf.RoundToInt(shown * 100f) + "%";
        }
    }
}
