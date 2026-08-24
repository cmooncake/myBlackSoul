using BlackSoul.Gameplay.Character.Grounding;
using Codice.Client.Common.GameUI;
using UnityEngine;

namespace BlackSoul.Gameplay.Character.Movement
{
    [RequireComponent(typeof(Rigidbody))]
    public class CharacterMotor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Rigidbody body;
        [SerializeField] private GroundProbe groundProbe;

        [Header("Movement")]
        [SerializeField, Min(0f)]
        private float movementSpeed = 5f;

        [SerializeField, Min(0f)]
        private float rotationSpeed = 540f;

        [SerializeField, Min(0f)]
        private float groundStickSpeed = 2f;

        [SerializeField, Range(0f, 89f)]
        private float maximumSlopeAngle = 50f;

        private Vector3 desiredDirection;
        private float desiredAmount;

        public Vector3 Velocity => body.velocity;

        private void Reset()
        {
            body = GetComponent<Rigidbody>();
            groundProbe = GetComponent<GroundProbe>();
        }

        private void Awake()
        {
            if (body == null)
            {
                body = GetComponent<Rigidbody>();
            }

            if (groundProbe == null)
            {
                groundProbe = GetComponent<GroundProbe>();
            }
        }

        public void SetMoveIntent(
            Vector3 worldDirection,
            float amount)
        {
            worldDirection.y = 0f;

            desiredDirection =
                worldDirection.sqrMagnitude > 0.0001f
                    ? worldDirection.normalized
                    : Vector3.zero;

            desiredAmount = Mathf.Clamp01(amount);
        }

        private void FixedUpdate()
        {
            groundProbe.Evaluate();

            bool hasWalkableGround = groundProbe.IsGrounded &&
                groundProbe.SlopeAngle <= maximumSlopeAngle;

            Vector3 velocity = body.velocity;

            if(hasWalkableGround)
            {
                Vector3 slopeDirection = Vector3.ProjectOnPlane(desiredDirection, groundProbe.GroundNormal);

                if(slopeDirection.sqrMagnitude > 0.0001f)
                {
                    slopeDirection.Normalize();
                }
                velocity = slopeDirection * desiredAmount * movementSpeed;

                velocity += -groundProbe.GroundNormal * groundStickSpeed;
            }
            else
            {
                Vector3 airDirection = desiredDirection * desiredAmount * movementSpeed;

                velocity.x = airDirection.x;
                velocity.z = airDirection.z;
            }

            body.velocity = velocity;

            HandleRotation();
        }

        private void HandleRotation()
        {
            if (desiredAmount <= 0.01f ||
                desiredDirection.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            Quaternion targetRotation =
                Quaternion.LookRotation(
                    desiredDirection,
                    Vector3.up);

            Quaternion nextRotation =
                Quaternion.RotateTowards(
                    body.rotation,
                    targetRotation,
                    rotationSpeed * Time.fixedDeltaTime);

            body.MoveRotation(nextRotation);
        }
    }
}
