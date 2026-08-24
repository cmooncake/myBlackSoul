using UnityEngine;

namespace BlackSoul.Presentation.Animation
{
    public sealed class CharacterAnimationPresenter :
        MonoBehaviour
    {
        [SerializeField] private Animator animator;

        private static readonly int WalkingHash =
            Animator.StringToHash("walking");

        private void Reset()
        {
            animator = GetComponentInChildren<Animator>();
        }

        private void Awake()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        public void SetMoveAmount(float amount)
        {
            animator.SetBool(
                WalkingHash,
                amount > 0.01f);
        }
    }
}