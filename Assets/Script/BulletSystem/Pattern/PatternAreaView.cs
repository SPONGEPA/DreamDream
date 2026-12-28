using DreamNet;
using UnityEngine;

namespace Script.Charactor.Pattern
{
    [DisallowMultipleComponent]
    public sealed class PatternAreaView : HPElement
    {
        public GameObject warning;
        public Transform progress;
        public GameObject impact;

        public BattleFrame.Area State { get; private set; }

        private GameObject _effect, _source;
        private WarningRangeMeshes _meshes;

        private void OnDestroy() => _meshes?.Release();

        internal void Present(BattleFrame.Area area, GameObject effect)
        {
            bool restart = State.Id != area.Id || State.Impact != area.Impact || _source != effect;
            if (!State.Range.SameDimensions(area.Range))
            {
                bool circle = area.Range.Shape == AreaShape.Circle;
                if (!circle && _meshes == null) _meshes = new WarningRangeMeshes(warning, progress, impact);
                _meshes?.Apply(area.Range);
                transform.localScale = circle ? new Vector3(area.Radius, 1f, area.Radius) : Vector3.one;
            }
            State = area;
            transform.SetPositionAndRotation(new Vector3(area.X, area.Y, area.Z), Quaternion.Euler(0f, area.Range.Yaw, 0f));
            warning.SetActive(!area.Impact);
            impact.SetActive(area.Impact);
            float fill = WarningGeometry.ProgressScale(area.Range, Mathf.Lerp(0.04f, 1f, 1f - area.Remaining / area.Duration));
            progress.localScale = new Vector3(fill, 1f, fill);
            if (!restart) return;
            ClearEffect();
            if (effect == null) return;
            _source = effect;
            _effect = Instantiate(effect, transform.position, transform.rotation * effect.transform.localRotation, transform);
            _effect.SetActive(true);
            foreach (var particles in _effect.GetComponentsInChildren<ParticleSystem>())
                if (!particles.isPlaying && !particles.main.playOnAwake) particles.Play(false);
        }

        private void OnDisable() => ClearEffect();

        private void ClearEffect()
        {
            _source = null;
            if (_effect == null) return;
            _effect.SetActive(false);
            Object.Destroy(_effect);
            _effect = null;
        }

        protected override void Destroy() => gameObject.SetActive(false);
        protected override void Die() => Destroy();
    }
}
