using UnityEngine;

namespace Script.Charactor.Pattern
{
    internal sealed class PatternClock
    {
        private float _wait;
        private int _wave;
        private BulletPatternData _pattern;

        internal bool Playing => _pattern != null;

        internal void Begin(BulletPatternData pattern, float wait = 0f)
        {
            _pattern = pattern;
            _wait = Mathf.Max(0f, wait) + (pattern != null ? Mathf.Max(0f, pattern.delay) : 0f);
            _wave = 0;
        }

        internal bool Next(float delta, out int index)
        {
            index = _wave;
            if (!Playing || delta <= 0f) return false;
            _wait -= delta;
            if (_wait > 0f) return false;
            _wait = _pattern.fireRate > 0f ? Mathf.Max(0f, _wait + 1f / _pattern.fireRate) : 0f;
            if (++_wave >= Mathf.Max(1, _pattern.waveCount))
            {
                _wave = 0;
                if (!_pattern.loop) _pattern = null;
            }
            return true;
        }
    }
}
