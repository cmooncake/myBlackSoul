using BlackSoul.Gameplay.Character.Movement;
using BlackSoul.Infrastructure.Input;
using BlackSoul.Presentation.Animation;
using UnityEngine;

namespace BlackSoul.Bootstrap.Player
{
    public sealed class PlayerMovementCoordinator :
        MonoBehaviour
    {
        [Header("References")]
        [SerializeField]
        private UnityPlayerInputSource inputSource;

        [SerializeField]
        private CharacterMotor characterMotor;

        [SerializeField]
        private CharacterAnimationPresenter animationPresenter;

        [SerializeField]
        private Transform cameraTransform;

        private void Update()
        {
            var input = inputSource.CurrentFrame;

            Vector3 forward =
                Vector3.ProjectOnPlane(
                    cameraTransform.forward,
                    Vector3.up).normalized;

            Vector3 right =
                Vector3.ProjectOnPlane(
                    cameraTransform.right,
                    Vector3.up).normalized;

            Vector3 worldDirection =
                forward * input.Move.y +
                right * input.Move.x;

            float moveAmount =
                Mathf.Clamp01(input.Move.magnitude);

            characterMotor.SetMoveIntent(
                worldDirection,
                moveAmount);

            animationPresenter.SetMoveAmount(
                moveAmount);
        }

        private void OnDisable()
        {
            if (characterMotor != null)
            {
                characterMotor.SetMoveIntent(
                    Vector3.zero,
                    0f);
            }

            if (animationPresenter != null)
            {
                animationPresenter.SetMoveAmount(0f);
            }
        }
    }
}