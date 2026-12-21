using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerLocamotion : MonoBehaviour
{
    public Rigidbody rb;

    PlayerManager owner;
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
    public bool JumpPending => jumpQueued;
    private bool risingFromJump;
    private Vector3? takeoffMomentum;
    private bool jumpInProgress;
    private float airSpeed;
    private float steeringLeft;
    [Min(0)] public float maxAirVelocityChange = 2.4f;

    [Header("Dodge")]
    [Min(0)] public float dodgeForce = 20f;
    [Min(0.05f)] public float rollDuration = 0.44f;
    [Min(0.05f)] public float spinDuration = 0.35f;
    [Min(1)] public float spinSpeedMultiplier = 1.25f;

    public float movementMultiplier = 10f;
    public float groundDrag = 6f;
    public float airDrag = 0.5f;
    public float fallMultiplier = 2.5f;

    [Header("Jump Steering")]
    [Tooltip("How quickly input changes horizontal velocity in the air, in units per second squared.")]
    [Min(0f)] public float airAcceleration = 5f;
    [Min(0f)] public float airRotationSpeed = 6f;

    [Header("Locked attacks")]
    [Tooltip("Opt in to attack tracking and targeted dash movement. Lock-on facing works independently.")]
    [SerializeField] bool assistLockedAttacks;
    [Min(0)] public float turnDegreesPerSecond = 540;
    [Min(0)] public float assistDistance = 3.2f;
    [Min(0)] public float strikeDistance = 1.2f;
    [Min(0)] public float correctionSpeed = 5;

    [Header("Ground Check Settings")] public float groundedDistanceCheck = 0.2f;
    public bool isGrounded = false;

    public float animatorSpeedModifier = 0.5f;

    private void Awake()
    {
        groundMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Enemies", "Hurtbox");
        owner = GetComponent<PlayerManager>();
        inputManager = GetComponent<InputManager>();
        animatorManager = GetComponentInChildren<AnimatorManager>();
        rb = GetComponent<Rigidbody>();
        cameraObject = Camera.main.transform;

        enemyTargetting = GetComponent<EnemyLockOn>();
    }

    int groundMask;
    Attack.CharacterContacts contacts;
    void OnEnable()
    {
        if (rb) contacts = new Attack.CharacterContacts(rb);
    }

    void OnDisable() => contacts?.Detach();

    private void FixedUpdate()
    {
        if (owner && owner.HitPause && owner.HitPause.Active) return;
        if (jumpQueued)
        {
            jumpQueued = false;
            risingFromJump = true;
            
            Vector3 velocity = takeoffMomentum ?? rb.linearVelocity;
            takeoffMomentum = null;
            velocity.y = 0f;
            
            airSpeed = Mathf.Max(movementSpeed, velocity.magnitude);
            if (!jumpInProgress) steeringLeft = maxAirVelocityChange;
            jumpInProgress = true;
            velocity.y = jumpForce / rb.mass;
            rb.linearVelocity = velocity;
            isGrounded = false;
        }

        HandleDragAndGravity();
        if (jumpInProgress && !isGrounded && rb.useGravity)
        {
            SteerJump();
            if (owner.ActiveState != owner.attackState) HandleRotation();
        }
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
            0.5f + groundedDistanceCheck, groundMask,
            QueryTriggerInteraction.Ignore
        );
        
        isGrounded = !risingFromJump && touchingGround;
        if (isGrounded)
        {
            jumpInProgress = false;
        }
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
        var input = new Vector3(inputManager.horizontalInput, 0, inputManager.verticalInput);
        float yaw = cameraObject.eulerAngles.y;
        if (enemyTargetting && owner.ActiveState == owner.moveState && enemyTargetting.MovementYaw is float heldYaw)
            yaw = heldYaw;
        return Quaternion.Euler(0, yaw, 0) * input.normalized;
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

    public void HandleRotation(bool faceLock = true)
    {
        if (faceLock && FaceLock()) return;
        Vector3 targetDirection = GetNormalizedMoveDirection();

        if (targetDirection == Vector3.zero)
        {
            targetDirection = transform.forward;
        }

        TurnTowards(targetDirection);
    }

    public bool FaceLock()
    {
        if (!enemyTargetting || !enemyTargetting.CanTrack) return false;
        var offset = enemyTargetting.currentTarget.position - rb.position;
        TurnTowards(Vector3.ProjectOnPlane(offset, Vector3.up));
        return true;
    }

    public void TrackAttack(bool closeGap, bool suspended)
    {
        var target = AttackTarget;
        if (!target) return;
        Vector3 toTarget = target.position - rb.position;
        var planar = Vector3.ProjectOnPlane(toTarget, Vector3.up);
        float dt = Time.fixedDeltaTime;
        if (planar.sqrMagnitude > 0.001f)
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(planar), turnDegreesPerSecond * dt));

        if (!closeGap || toTarget.sqrMagnitude > assistDistance * assistDistance) return;
        var correction = planar.normalized * Mathf.Max(0, planar.magnitude - strikeDistance);
        if (suspended && target.TryGetComponent<ICombatTarget>(out var enemy) && enemy.Juggled)
            correction.y = Mathf.Clamp(toTarget.y - 0.95f, -0.5f, 0.5f);
        float distance = Mathf.Min(correction.magnitude, correctionSpeed * dt);
        if (distance <= 0) return;
        if (rb.SweepTest(correction.normalized, out var hit, distance, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(0, hit.distance - 0.02f);
        rb.MovePosition(rb.position + correction.normalized * distance);
    }

    public Transform AttackTarget => assistLockedAttacks && enemyTargetting && enemyTargetting.CanTrack
        ? enemyTargetting.currentTarget : null;

    private void TurnTowards(Vector3 targetDirection)
    {
        if (targetDirection == Vector3.zero)
        {
            return;
        }
        
        var targetRotation = Quaternion.LookRotation(targetDirection);
        if (jumpInProgress && !isGrounded)
        {
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRotation, airRotationSpeed * Time.fixedDeltaTime));
            return;
        }

        var playerRotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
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

    private bool gravityOverridden;
    private bool savedGravity;
    public float Height => rb.position.y;

    public void Suspend()
    {
        if (!gravityOverridden) savedGravity = rb.useGravity;
        gravityOverridden = true;
        rb.useGravity = false;
        SetVelocity(Vector3.zero);
    }

    public void RestoreGravity()
    {
        if (!gravityOverridden) return;
        rb.useGravity = savedGravity;
        gravityOverridden = false;
        SetVelocity(Vector3.zero);
    }

    public void SetVelocity(Vector3 velocity) => rb.linearVelocity = velocity;

    public void CaptureTakeoffMomentum()
    {
        takeoffMomentum = rb.linearVelocity;
    }

    private void SteerJump()
    {
        var strength = Mathf.Clamp01(inputManager.MovementInput.magnitude);
        if (strength == 0f)
        {
            return;
        }

        var velocity = rb.linearVelocity;
        var horizontal = new Vector3(velocity.x, 0f, velocity.z);
        var target = GetNormalizedMoveDirection() * airSpeed;
        // A double jump retains the remaining steering allowance from takeoff.
        float step = Mathf.Min(steeringLeft, airAcceleration * strength * Time.fixedDeltaTime);
        var change = Vector3.ClampMagnitude(target - horizontal, step);
        steeringLeft = Mathf.Max(0, steeringLeft - change.magnitude);
        rb.linearVelocity = velocity + change;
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
