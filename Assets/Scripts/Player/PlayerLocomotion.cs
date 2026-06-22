using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BS
{
    public class PlayerLocomotion : MonoBehaviour
    {
        Transform cameraObj;
        InputHandler inputHandler;
        Vector3 moveDirection;

        [HideInInspector]
        public Transform myTransform;
        [HideInInspector]
        public AnimatorHandler animatorHandler;

        public new Rigidbody rigidbody;
        public GameObject normalCamera;

        [Header("Stats")]
        [SerializeField]
        float movementSpeed = 5;

        [SerializeField]
        float rotationSpeed = 10;
        void Start()
        {
            rigidbody = GetComponent<Rigidbody>();
            inputHandler = GetComponent<InputHandler>();
            animatorHandler = GetComponentInChildren<AnimatorHandler>();
            cameraObj = Camera.main.transform;
            myTransform = transform;
            animatorHandler.Initialize();
        }

        #region Movement
        Vector3 normalVector;
        Vector3 targetPosition;

        private void HandleRotation(float delta)
        {
            Vector3 targetDir = Vector3.zero;
            float moveOverride = inputHandler.mouseAmount;

            targetDir = cameraObj.forward * inputHandler.vertical;
            targetDir += cameraObj.right * inputHandler.horizontal;

            targetDir.Normalize();
            targetDir.y = 0;

            if(targetDir == Vector3.zero)
            {
                targetDir = myTransform.forward;
            }

            float rs = rotationSpeed;

            Quaternion tr = Quaternion.LookRotation(targetDir);
            Quaternion targetRotation = Quaternion.Slerp(myTransform.rotation,tr,rs*delta);

            myTransform.rotation = targetRotation;
          }


        #endregion

        // Update is called once per frame
        void Update()
        {
            float delta = Time.deltaTime;

            inputHandler.TickInput(delta);
            if (inputHandler.mouseAmount < 0.01f)
            {
                animatorHandler.isNotWalking();
            }
            else
            {
                animatorHandler.isWalking();
            }
            moveDirection = cameraObj.forward * inputHandler.vertical;
            moveDirection += cameraObj.right * inputHandler.horizontal;
            moveDirection.Normalize();

            float speed = movementSpeed;
            moveDirection *= speed;
            moveDirection.y = rigidbody.velocity.y;
            Vector3 projectedVelocity = Vector3.ProjectOnPlane(moveDirection, normalVector);
            rigidbody.velocity = projectedVelocity;

            if(animatorHandler.canRotate)
            {
                HandleRotation(delta);
            }
        }
    }
}
