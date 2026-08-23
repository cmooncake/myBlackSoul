using BlackSoul.Gameplay.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlackSoul.Infrastructure.Input
{
    public sealed class UnityPlayerInputSource : MonoBehaviour,IPlayerInputSource
    {
        [Header("Input Asset")]
        [SerializeField]
        private InputActionAsset inputActionsAsset;

        [Header("Runtime Debug")]
        [SerializeField]
        private Vector2 move;

        [SerializeField]
        private Vector2 look;

        private InputActionAsset runtimeActions;
        private InputAction moveAction;
        private InputAction lookAction;
        private bool subscribed;

        public PlayerInputFrame CurrentFrame =>
            new PlayerInputFrame(move, look);

        private void Awake()
        {
            if (inputActionsAsset == null)
            {
                Debug.LogError(
                    "Input Actions Asset is not assigned.",
                    this);

                enabled = false;
                return;
            }

            // 克隆一份运行时资产，避免多个对象共享启用状态。
            runtimeActions = Instantiate(inputActionsAsset);

            InputActionMap playerMovement =
                runtimeActions.FindActionMap(
                    "PlayerMovement",
                    throwIfNotFound: true);

            moveAction = playerMovement.FindAction(
                "Movement",
                throwIfNotFound: true);

            lookAction = playerMovement.FindAction(
                "Camera",
                throwIfNotFound: true);
        }

        private void OnEnable()
        {
            if (runtimeActions == null)
            {
                return;
            }

            Subscribe();
            runtimeActions.Enable();
        }

        private void OnDisable()
        {
            if (runtimeActions == null)
            {
                return;
            }

            runtimeActions.Disable();
            Unsubscribe();
            ResetInput();
        }

        private void OnDestroy()
        {
            Unsubscribe();

            if (runtimeActions != null)
            {
                Destroy(runtimeActions);
            }
        }

        private void Subscribe()
        {
            if (subscribed)
            {
                return;
            }

            moveAction.performed += OnMovePerformed;
            moveAction.canceled += OnMoveCanceled;

            lookAction.performed += OnLookPerformed;
            lookAction.canceled += OnLookCanceled;

            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed)
            {
                return;
            }

            moveAction.performed -= OnMovePerformed;
            moveAction.canceled -= OnMoveCanceled;

            lookAction.performed -= OnLookPerformed;
            lookAction.canceled -= OnLookCanceled;

            subscribed = false;
        }

        private void OnMovePerformed(
            InputAction.CallbackContext context)
        {
            move = context.ReadValue<Vector2>();
        }

        private void OnMoveCanceled(
            InputAction.CallbackContext context)
        {
            move = Vector2.zero;
        }

        private void OnLookPerformed(
            InputAction.CallbackContext context)
        {
            look = context.ReadValue<Vector2>();
        }

        private void OnLookCanceled(
            InputAction.CallbackContext context)
        {
            look = Vector2.zero;
        }

        private void ResetInput()
        {
            move = Vector2.zero;
            look = Vector2.zero;
        }
    }

}