using UnityEngine;

namespace Script.Map.Domino
{
    public sealed class DominoDealerView : MonoBehaviour
    {
        private Transform _target, _head, _palm, _thumb, _finger, _upper, _lower, _elbow;
        private Vector3 _rest;

        internal void Bind(Transform target)
        {
            _target = target;
            _rest = target.position;
            var blue = new Color(.47f, .69f, .94f);
            var skin = new Color(1f, .83f, .69f);
            var dark = new Color(.22f, .16f, .23f);
            var blush = new Color(1f, .56f, .55f);
            Part("DreamerBody", transform, new Vector3(0, 2.8f, 0), new Vector3(9.5f, 11.8f, 6.2f), blue);
            _head = Part("DreamerHead", transform, new Vector3(0, 11.1f, -.6f), new Vector3(8.8f, 7.8f, 6.9f), blue);
            Part("Face", _head, new Vector3(0, -.05f, -.24f), new Vector3(.84f, .76f, .61f), skin);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Part("Ear", _head, new Vector3(sign * .35f, .37f, 0), Vector3.one * .29f, blue);
                Part("Eye", _head, new Vector3(sign * .16f, -.04f, -.526f), new Vector3(.048f, .075f, .04f), dark);
                Part("Cheek", _head, new Vector3(sign * .25f, -.135f, -.475f), new Vector3(.11f, .054f, .04f), blush);
            }
            Part("Mouth", _head, new Vector3(0, -.16f, -.53f), new Vector3(.066f, .025f, .03f), dark);
            Part("Sleeve", transform, new Vector3(3.6f, 2, -1.2f), new Vector3(2.6f, 3.8f, 3.2f), blue);
            Part("RestingHand", transform, new Vector3(4, .85f, -3.2f), new Vector3(2.7f, 1.7f, 2.6f), skin);
            _upper = Part("UpperSleeve", transform, Vector3.zero, Vector3.one, blue);
            _lower = Part("LowerSleeve", transform, Vector3.zero, Vector3.one, blue);
            _elbow = Part("Elbow", transform, Vector3.zero, Vector3.one * 1.42f, blue);
            _palm = Part("DreamerHand", transform, Vector3.zero, new Vector3(1.45f, 1.18f, 1.38f), skin);
            _thumb = Part("Thumb", transform, Vector3.zero, new Vector3(.48f, 1.14f, .45f), skin);
            _finger = Part("Fingers", transform, Vector3.zero, new Vector3(.82f, 1.22f, .46f), skin);
            Pose();
        }

        private static Transform Part(string name, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var part = WhiteBoxPrimitive.Create(PrimitiveType.Sphere, color);
            var collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            return part.transform;
        }

        private void LateUpdate()
        {
            if (_target != null) Pose();
        }

        private bool _remote;
        private float _sampleTime;
        private Vector3 _previousGrip, _grip;
        private Quaternion _previousRotation, _rotation;

        internal void SampleRemotePose()
        {
            _previousGrip = _remote ? _grip : _target.position;
            _previousRotation = _remote ? _rotation : _target.rotation;
            _remote = true;
            _sampleTime = Time.time;
        }

        private void Pose()
        {
            float t = Mathf.Clamp01((Time.time - _sampleTime + Time.deltaTime) * 20f);
            _grip = _remote ? Vector3.Lerp(_previousGrip, _target.position, t) : _target.position;
            _rotation = _remote ? Quaternion.Slerp(_previousRotation, _target.rotation, t) : _target.rotation;
            var grip = _grip;
            float reach = Mathf.SmoothStep(0, 1, Vector3.Distance(_rest, grip) / 10f);
            float gap = .32f + .31f * Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(0, _rotation.eulerAngles.x)) / 28f);
            var axis = Vector3.ProjectOnPlane(_rotation * Vector3.forward, Vector3.up).normalized;
            var palm = grip + Vector3.up * 1.08f;
            _palm.SetPositionAndRotation(palm, _rotation);
            _thumb.SetPositionAndRotation(grip + Vector3.up * .37f - axis * gap, _rotation);
            _finger.SetPositionAndRotation(grip + Vector3.up * .37f + axis * gap, _rotation);
            var shoulder = transform.position + new Vector3(-3, 3.6f, -.7f);
            var elbow = Vector3.Lerp(shoulder, palm, .55f) + new Vector3(-1.8f - reach * 2, .45f + reach * 3.6f, 0);
            _elbow.position = elbow;
            Sleeve(_upper, shoulder, elbow, 1.76f);
            Sleeve(_lower, elbow, palm, 1.18f);
            _head.localPosition = new Vector3(0, 11.1f - .42f * reach, -.6f - reach * .58f);
            _head.localRotation = Quaternion.Euler(-8f - 12f * reach, -Mathf.Clamp(grip.x * 2, -18, 18) * reach, 0);
        }

        private static void Sleeve(Transform part, Vector3 from, Vector3 to, float width)
        {
            var delta = to - from;
            part.SetPositionAndRotation((from + to) * .5f, Quaternion.FromToRotation(Vector3.up, delta));
            part.localScale = new Vector3(width, delta.magnitude + .85f, width);
        }
    }
}
