using UnityEngine;

namespace BlackSoul.Gameplay.Character.Grounding
{
    [RequireComponent(typeof(CapsuleCollider))]
    public sealed class GroundProbe : MonoBehaviour
    {
        [Header("References")]
        [SerializeField]
        private CapsuleCollider capsule;

        [Header("Ground Detection")]
        [SerializeField]
        private LayerMask groundMask;

        [SerializeField, Range(0.5f, 0.99f)]
        private float radiusScale = 0.9f;

        [SerializeField, Min(0.01f)]
        private float startOffset = 0.05f;

        [SerializeField, Min(0.01f)]
        private float castDistance = 0.25f;

        public bool IsGrounded { get; private set; }

        public Vector3 GroundNormal { get; private set; }
            = Vector3.up;

        public float SlopeAngle { get; private set; }

        public RaycastHit GroundHit { get; private set; }

        private void Reset()
        {
            capsule = GetComponent<CapsuleCollider>();
        }

        private void Awake()
        {
            if (capsule == null)
            {
                capsule = GetComponent<CapsuleCollider>();
            }
        }

        public void Evaluate()
        {
            Bounds bounds = capsule.bounds;

            float radius =
                Mathf.Min(
                    bounds.extents.x,
                    bounds.extents.z) *
                radiusScale;

            Vector3 origin = new Vector3(
                bounds.center.x,
                bounds.min.y + radius + startOffset,
                bounds.center.z);

            float distance =
                castDistance + startOffset;

            IsGrounded = Physics.SphereCast(
                origin,
                radius,
                Vector3.down,
                out RaycastHit hit,
                distance,
                groundMask,
                QueryTriggerInteraction.Ignore);

            if (IsGrounded)
            {
                GroundHit = hit;
                GroundNormal = hit.normal;
                SlopeAngle = Vector3.Angle(
                    hit.normal,
                    Vector3.up);
            }
            else
            {
                GroundHit = default;
                GroundNormal = Vector3.up;
                SlopeAngle = 0f;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (capsule == null)
            {
                capsule = GetComponent<CapsuleCollider>();
            }

            if (capsule == null)
            {
                return;
            }

            Bounds bounds = capsule.bounds;

            float radius =
                Mathf.Min(
                    bounds.extents.x,
                    bounds.extents.z) *
                radiusScale;

            Vector3 origin = new Vector3(
                bounds.center.x,
                bounds.min.y + radius + startOffset,
                bounds.center.z);

            Vector3 end =
                origin +
                Vector3.down *
                (castDistance + startOffset);

            Gizmos.color =
                IsGrounded ? Color.green : Color.red;

            Gizmos.DrawWireSphere(origin, radius);
            Gizmos.DrawWireSphere(end, radius);
            Gizmos.DrawLine(origin, end);
        }
    }
}