using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public class PlayerLocamotion : MonoBehaviour
{
    public Rigidbody rb;

    InputManager inputManager;
    AnimatorManager animatorManager;
    EnemyLockOn enemyTargetting;
    Transform cameraObject;

    [Header("Movement Settings")] public float walkingSpeed = 3f;
    public float movementSpeed = 7f;
    public float runningSpeed = 14f;

    public float rotationSpeed = 15f;

    public float jumpForce = 5f;
    [Min(0.01f)] public float fullFallSpeed = 3f;
    private bool jumpQueued;
    private bool risingFromJump;

    public float dodgeForce = 20f;

    public float movementMultiplier = 10f;
    public float groundDrag = 6f;
    public float airDrag = 0.5f;
    public float fallMultiplier = 2.5f;

    [Header("Ground Check Settings")] public float groundedDistanceCheck = 0.2f;
    public bool isGrounded = false;

    public float animatorSpeedModifier = 0.5f;

    private void Awake()
    {
        inputManager = GetComponent<InputManager>();
        animatorManager = GetComponentInChildren<AnimatorManager>();
        rb = GetComponent<Rigidbody>();
        cameraObject = Camera.main.transform;

        enemyTargetting = GetComponent<EnemyLockOn>();
    }

    private void FixedUpdate()
    {
        if (jumpQueued)
        {
            jumpQueued = false;
            risingFromJump = true;
            Vector3 velocity = rb.linearVelocity;
            velocity.y = jumpForce / rb.mass;
            rb.linearVelocity = velocity;
            isGrounded = false;
        }

        HandleDragAndGravity();
        HandleMovementAnimation();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + (Vector3.down * groundedDistanceCheck));
    }

    public void DoPhysicsChecks()
    {
        if (rb.linearVelocity.y <= 0f)
        {
            risingFromJump = false;
        }

        var touchingGround = Physics.Raycast(
            rb.position + (Vector3.up * 0.5f), Vector3.down,
            0.5f + groundedDistanceCheck
        );
        
        isGrounded = !risingFromJump && touchingGround;
    }

    public void HandleAllMovement(float _speed)
    {
        HandleMovement(_speed);
        HandleRotation();
    }

    public Vector2 GetCharacterRelativeDirection(Vector2 input)
    {
        var relativeYaw = cameraObject.eulerAngles.y - transform.eulerAngles.y;
        var localDirection = Quaternion.AngleAxis(relativeYaw, Vector3.up) * new Vector3(input.x, 0f, input.y);
        return new Vector2(localDirection.x, localDirection.z).normalized;
    }

    public Vector3 GetNormalizedMoveDirection()
    {
        Vector3 moveDir;
        moveDir = cameraObject.forward * inputManager.verticalInput;
        moveDir = moveDir + cameraObject.right * inputManager.horizontalInput;
        moveDir.y = 0;
        moveDir.Normalize();
        return moveDir;
    }

    #region Movement and Rotation given input

    public void HandleMovement(float _speed, bool useForward = false)
    {
        Vector3 movementVelocity = (useForward ? transform.forward : GetNormalizedMoveDirection()) * _speed;

        //rb.velocity = movementVelocity;
        rb.AddForce(movementVelocity * movementMultiplier, ForceMode.Acceleration);

        //HandleMovementAnimation();
    }

    private void HandleDragAndGravity()
    {
        if (isGrounded)
        {
            // Apply ground drag
            rb.linearDamping = groundDrag;
        }
        else
        {
            // Apply air drag
            rb.linearDamping = airDrag;

            if (rb.useGravity && rb.linearVelocity.y < 0f)
            {
                float blend = Mathf.SmoothStep(0f, 1f, -rb.linearVelocity.y / Mathf.Max(0.01f, fullFallSpeed));
                rb.AddForce(Physics.gravity * ((fallMultiplier - 1f) * blend), ForceMode.Acceleration);
            }
        }
    }

    public void HandleRotation(bool useDefault = true, bool ignoreTarget = false)
    {
        if (enemyTargetting.enemyLocked && !ignoreTarget)
        {
            LockedRotation();
        }
        else if (useDefault)
        {
            BasicRotation();
        }
    }

    private void BasicRotation()
    {
        Vector3 targetDirection = GetNormalizedMoveDirection();

        if (targetDirection == Vector3.zero)
        {
            targetDirection = transform.forward;
        }

        Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
        Quaternion playerRotation =
            Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

        transform.rotation = playerRotation;
    }

    private void LockedRotation()
    {
        Vector3 targetDirection = (enemyTargetting.currentTarget.transform.position - transform.position).normalized;
        targetDirection.y = 0;

        Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
        Quaternion playerRotation =
            Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

        transform.rotation = playerRotation;
    }

    #endregion

    #region Movement and Rotation given direction

    public void HandleMovement(Vector3 _normalizedTargetDirection)
    {
        Vector3 movementVelocity = _normalizedTargetDirection * movementSpeed;

        //rb.velocity = movementVelocity;
        rb.AddForce(movementVelocity * movementMultiplier, ForceMode.Acceleration);

        //HandleMovementAnimation();
    }

    public void HandleRotation(Vector3 _normalizedTargetDirection)
    {
        Quaternion targetRotation = Quaternion.LookRotation(_normalizedTargetDirection);
        Quaternion playerRotation =
            Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

        transform.rotation = playerRotation;
    }

    public void HandleAllMovement(Vector3 _normalizedTargetDirection)
    {
        HandleMovement(_normalizedTargetDirection);
        HandleRotation(_normalizedTargetDirection);
    }

    #endregion

    public void DashForward(float _force)
    {
        Vector3 moveDir = GetNormalizedMoveDirection();
        Dash(_force, moveDir);
    }

    public void Dash(float _force, Vector3 _normalizedTargetDirection)
    {
        //Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
        //transform.rotation = targetRotation;

        rb.AddForce(_force * movementMultiplier * _normalizedTargetDirection, ForceMode.Acceleration);

        rb.linearVelocity = Vector3.ClampMagnitude(rb.linearVelocity, 5f);
    }

    public void Jump()
    {
        jumpQueued = true;
    }

    private void HandleMovementAnimation()
    {
        //Vector2 test = Vector2.zero;
        //test.y = (transform.forward * moveDirection.z).z;

        //Vector3 cameraDir = cameraObject.forward;
        //cameraDir.y = 0f;
        //Quaternion residentialShift = Quaternion.FromToRotation(transform.forward, moveDirection);

        //Vector3 moveDir = residentialShift * transform.forward;

        //float angle = Vector3.Angle(transform.forward, moveDirection);

        //float y = moveDirection.magnitude * Mathf.Cos(angle);
        //float x = moveDirection.magnitude * Mathf.Sin(angle);

        Vector3 moveDir = GetNormalizedMoveDirection();

        moveDir = transform.InverseTransformDirection(moveDir);

        moveDir *= (rb.linearVelocity.magnitude * animatorSpeedModifier);

        animatorManager.UpdateAnimatorValues(moveDir.x, moveDir.z, rb.linearVelocity.magnitude);
    }

    public void RootAnimMove(Vector3 animDeltaPosition, bool useY = false)
    {
        transform.position += new Vector3(animDeltaPosition.x, (useY ? animDeltaPosition.y : 0), animDeltaPosition.z);
    }
}
