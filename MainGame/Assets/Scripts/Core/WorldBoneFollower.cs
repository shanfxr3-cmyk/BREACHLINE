using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Tracks a Skeleton/Animator bone in world space without inheriting non-unit FBX bone scale (e.g. 100x cm armature scales).
    /// Runs after FPSController TwoBoneIK (order 10).
    /// </summary>
    [DefaultExecutionOrder(25)]
    public sealed class WorldBoneFollower : MonoBehaviour
    {
        private Transform _startBone;
        private Transform _endBone;
        private Vector3 _localOffset;
        private Quaternion _localRotOffset = Quaternion.identity;
        private bool _segmentMode;
        private float _segmentRadius;

        public void ConfigureAttachment(Transform bone, Vector3 localPosOffset, Quaternion localRotOffset)
        {
            _startBone = bone;
            _endBone = null;
            _localOffset = localPosOffset;
            _localRotOffset = localRotOffset;
            _segmentMode = false;
            SnapNow();
        }

        public void ConfigureSegment(Transform fromBone, Transform toBone, float radius)
        {
            _startBone = fromBone;
            _endBone = toBone;
            _segmentRadius = radius;
            _segmentMode = true;
            SnapNow();
        }

        private void LateUpdate()
        {
            SnapNow();
        }

        public void SnapNow()
        {
            if (_startBone == null) return;

            if (_segmentMode && _endBone != null)
            {
                Vector3 p0 = _startBone.position;
                Vector3 p1 = _endBone.position;
                Vector3 delta = p1 - p0;
                float len = delta.magnitude;
                if (len < 0.03f || len > 0.70f)
                {
                    transform.localScale = Vector3.zero;
                    return;
                }
                transform.position = (p0 + p1) * 0.5f;
                transform.up = delta / len;
                transform.localScale = new Vector3(_segmentRadius * 2f, len * 0.52f, _segmentRadius * 2f);
                return;
            }

            Quaternion boneRot = _startBone.rotation;
            transform.position = _startBone.position + (boneRot * _localOffset);
            transform.rotation = boneRot * _localRotOffset;
        }
    }
}
