using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;

public class EnemyLockOn : MonoBehaviour
{
    [SerializeField] Unity.Cinemachine.CinemachineFreeLook followCamera;
    [SerializeField] LayerMask targetLayers;
    [SerializeField] Transform enemyTarget_Locator;
    [SerializeField] Animator cinemachineAnimator;
    [SerializeField] Transform lockOnCanvas;
    [SerializeField, Min(1)] float noticeZone = 10;
    [SerializeField, Range(1, 180)] float maxNoticeAngle = 60;
    [SerializeField, Min(0)] float crossHair_Scale = 0.1f;
    [SerializeField, Min(0)] float blockedGrace = 0.35f;

    public Transform currentTarget { get; private set; }
    public bool enemyLocked => currentTarget && currentTarget.gameObject.activeInHierarchy;
    // A target hidden for a blink is still tracked, so the player does not stop facing it at every pillar edge.
    public bool CanTrack => enemyLocked && blockedTime < 0.15f;
    Transform cam;
    float blockedTime;
    readonly List<Transform> candidates = new();
    readonly RaycastHit[] contacts = new RaycastHit[32];

    [SerializeField] LayerMask environment = (1 << 0) | (1 << 6);

    [Header("Return from lock-on")]
    [SerializeField, Min(0.1f)] float turnSmoothTime = 0.65f;
    [SerializeField, Min(1)] float maxTurnSpeed = 75f;
    CinemachineStateDrivenCamera rigs;
    CinemachineInputProvider look;
    CharacterManager player;
    bool returning;
    float turnVelocity;
    Vector2 heldInput;
    float heldYaw;
    Vector3 outgoingAim;

    // Keep a held direction stable while the camera turns behind it.
    public float? MovementYaw => heldInput != Vector2.zero ? heldYaw : null;

    void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(ProtectCamera);

    float LowestOrbitSlope
    {
        get
        {
            var bottom = followCamera.m_Orbits[2];
            return Mathf.Max(0, bottom.m_Height) / Mathf.Max(0.01f, bottom.m_Radius);
        }
    }

    // Aim at the middle of the body, not the feet. Targets without a collider get a chest height guess.
    static Vector3 AimPoint(Transform target)
    {
        // Collider.bounds only changes on physics steps. The transform is interpolated, so aim through it
        // or a moving target makes the camera and reticle stutter.
        if (target.TryGetComponent<Collider>(out var body) && !body.isTrigger)
        {
            switch (body)
            {
                case CapsuleCollider capsule: return target.TransformPoint(capsule.center);
                case BoxCollider box: return target.TransformPoint(box.center);
                case SphereCollider sphere: return target.TransformPoint(sphere.center);
            }
        }
        return target.position + Vector3.up;
    }

    void AimAtTarget(Vector3 position)
    {
        if (!enemyTarget_Locator) return;
        if (followCamera && followCamera.Follow)
        {
            // Only the camera aim is limited. The reticle stays on the actual enemy.
            var pivot = followCamera.Follow.position;
            var distance = Vector3.ProjectOnPlane(position - pivot, Vector3.up).magnitude;
            position.y = Mathf.Min(position.y, pivot.y - distance * LowestOrbitSlope);
        }
        enemyTarget_Locator.position = position;
    }

    // Check the final blended pose as well as the two individual rigs.
    void ProtectCamera(CinemachineBrain brain)
    {
        if (!cam || !followCamera || !followCamera.Follow || !brain.OutputCamera ||
            brain.OutputCamera.transform != cam) return;
        var origin = followCamera.Follow.position;
        var offset = cam.position - origin;
        if (enemyLocked || (rigs && rigs.IsBlending))
        {
            // A fast launch can outrun the rig's damping even with a safe aim point.
            float floor = Vector3.ProjectOnPlane(offset, Vector3.up).magnitude * LowestOrbitSlope;
            if (offset.y < floor)
            {
                offset.y = floor;
                cam.position = origin + offset;
            }
            if (cam.forward.y > 0)
                cam.rotation = Quaternion.Euler(0, cam.eulerAngles.y, 0);
        }
        float radius = Mathf.Max(0.25f, brain.OutputCamera.nearClipPlane + 0.08f);
        if (Physics.SphereCast(origin, radius, offset.normalized, out var hit, offset.magnitude,
                environment, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
            cam.position = origin + offset.normalized * Mathf.Max(0, hit.distance - 0.02f);
    }

    void Start()
    {
        if (Camera.main) cam = Camera.main.transform;
        player = GetComponent<CharacterManager>();
        if (followCamera) look = followCamera.GetComponent<CinemachineInputProvider>();
        if (cinemachineAnimator) rigs = cinemachineAnimator.GetComponent<CinemachineStateDrivenCamera>();
        if (lockOnCanvas) lockOnCanvas.gameObject.SetActive(false);
    }

    public void EnableCameraInput(bool enabled)
    {
        if (followCamera && followCamera.TryGetComponent<CinemachineInputProvider>(out var provider))
            provider.enabled = enabled;
    }

    public void TryTargetLock()
    {
        if (currentTarget) { Release(); return; }
        Scan();
        if (candidates.Count > 0) Select(candidates[0]);
    }

    public void ClearTarget()
    {
        if (!ReferenceEquals(currentTarget, null)) Release();
    }

    public void Cycle(int direction)
    {
        if (!enemyLocked) return;
        Scan();
        if (candidates.Count == 0) return;
        int i = candidates.IndexOf(currentTarget);
        Select(candidates[i < 0 ? 0 : (i + direction + candidates.Count) % candidates.Count]);
    }

    // Moves the lock to the nearest visible target on one side of the current one, as seen from the camera.
    // Does nothing when nothing is there, so a stray flick never drops the lock.
    public void Switch(int side)
    {
        if (!enemyLocked || side == 0) return;
        Scan();
        float from = Bearing(currentTarget);
        Transform best = null;
        float bestGap = float.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (candidate == currentTarget) continue;
            float gap = Mathf.DeltaAngle(from, Bearing(candidate)) * Mathf.Sign(side);
            if (gap <= 1f || gap >= bestGap) continue;
            bestGap = gap;
            best = candidate;
        }
        if (best) Select(best);
    }

    // Horizontal angle of a target as the camera sees it, positive to the right.
    float Bearing(Transform target)
    {
        var local = cam.InverseTransformPoint(AimPoint(target));
        return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
    }

    void Scan()
    {
        candidates.Clear();
        if (!cam) cam = Camera.main ? Camera.main.transform : transform;
        foreach (var collider in Physics.OverlapSphere(transform.position, noticeZone, targetLayers))
        {
            var target = collider.attachedRigidbody ? collider.attachedRigidbody.transform : collider.transform;
            if (target.IsChildOf(transform) || candidates.Contains(target) || Angle(target) > maxNoticeAngle ||
                (target.position - transform.position).sqrMagnitude > noticeZone * noticeZone || Blocked(target)) continue;
            candidates.Add(target);
        }
        candidates.Sort((a, b) => Score(a).CompareTo(Score(b)));
    }

    float Angle(Transform target) => Vector3.Angle(cam.forward, target.position - cam.position);
    float Score(Transform target) => Angle(target) + 10 * Vector3.Distance(target.position, transform.position) / noticeZone;

    // The target counts as hidden only when every sight line is cut. One grazing ray, for example a corner or
    // a low step, must not drop the lock on a target that is plainly in view.
    bool Blocked(Transform target)
    {
        var chest = AimPoint(target);
        var start = transform.position + Vector3.up * 0.85f;
        return LineBlocked(start, chest, target) &&
               LineBlocked(start, chest + Vector3.up * 0.6f, target) &&
               LineBlocked(start + Vector3.up * 0.5f, chest + Vector3.up * 0.6f, target);
    }

    bool LineBlocked(Vector3 start, Vector3 end, Transform target)
    {
        var ray = end - start;
        int count = Physics.RaycastNonAlloc(start, ray.normalized, contacts, ray.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = contacts[i].transform;
            if (hit.IsChildOf(transform) || hit.IsChildOf(target)) continue;
            lastBlocker = hit;
            return true;
        }
        return false;
    }

    Transform lastBlocker;

    void Select(Transform target)
    {
        EndReturn();
        bool acquiring = !enemyLocked;
        currentTarget = target;
        blockedTime = 0;
        if (lockOnCanvas) lockOnCanvas.gameObject.SetActive(true);
        AimAtTarget(AimPoint(target));
        if (followCamera) followCamera.LookAt = enemyTarget_Locator ? enemyTarget_Locator : target;
        if (acquiring && cinemachineAnimator) cinemachineAnimator.Play("TargetCamera");
    }

    void Release()
    {
        currentTarget = null;
        blockedTime = 0;
        if (lockOnCanvas) lockOnCanvas.gameObject.SetActive(false);
        if (followCamera && cam && followCamera.Follow)
        {
            followCamera.LookAt = followCamera.Follow;
            followCamera.m_XAxis.Reset();
            followCamera.m_YAxis.Reset();
            // Carry over the visible heading at the normal third-person height and radius.
            var pivot = followCamera.Follow.position;
            var orbit = followCamera.GetLocalPositionForCameraFromInput(0.5f);
            var offset = Quaternion.Euler(0, cam.eulerAngles.y, 0) * orbit;
            followCamera.ForceCameraPosition(pivot + offset, Quaternion.LookRotation(-offset));
            if (enemyTarget_Locator) outgoingAim = enemyTarget_Locator.position - pivot;
            returning = true;
        }
        if (cinemachineAnimator && cinemachineAnimator.isActiveAndEnabled) cinemachineAnimator.Play("FollowCamera");
    }

    void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(ProtectCamera);
        if (!ReferenceEquals(currentTarget, null)) Release();
        EndReturn();
    }

    void EndReturn()
    {
        returning = false;
        heldInput = Vector2.zero;
        turnVelocity = 0;
    }

    void Update()
    {
        if (!returning || !followCamera || !cam || !player) return;

        // Don't orbit the old enemy while the outgoing rig still contributes to the blend.
        bool blending = rigs && (rigs.IsBlending || !ReferenceEquals(rigs.LiveChild, followCamera));
        if (blending && enemyTarget_Locator && followCamera.Follow)
            enemyTarget_Locator.position = followCamera.Follow.position + outgoingAim;
        if (look && (Mathf.Abs(look.GetAxisValue(0)) > 0.01f || Mathf.Abs(look.GetAxisValue(1)) > 0.01f))
        {
            EndReturn();
            return;
        }
        if (blending) return;

        var input = player.inputManager.MovementInput;
        if (player.ActiveState != player.moveState || input == Vector2.zero)
        {
            if (heldInput != Vector2.zero) EndReturn();
            return;
        }
        if (heldInput == Vector2.zero)
        {
            heldInput = input;
            heldYaw = cam.eulerAngles.y;
        }
        else if (Vector2.Angle(input, heldInput) > 15f)
        {
            EndReturn();
            return;
        }

        float yaw = Mathf.SmoothDampAngle(followCamera.m_XAxis.Value, transform.eulerAngles.y,
            ref turnVelocity, turnSmoothTime, maxTurnSpeed);
        followCamera.m_XAxis.Value = Mathf.DeltaAngle(0, yaw);
    }

    void LateUpdate()
    {
        if (ReferenceEquals(currentTarget, null)) return;
        if (!enemyLocked || !cam || Vector3.Distance(transform.position, currentTarget.position) > noticeZone * 1.2f)
        {
            Release();
            return;
        }
        blockedTime = Blocked(currentTarget) ? blockedTime + Time.deltaTime : 0;
        if (blockedTime > blockedGrace)
        {
            Debug.Log("Lock-on released: " + currentTarget.name + " hidden behind " + (lastBlocker ? lastBlocker.name : "something"), this);
            Release();
            return;
        }
        var pos = AimPoint(currentTarget);
        AimAtTarget(pos);
        if (lockOnCanvas)
        {
            lockOnCanvas.position = pos;
            lockOnCanvas.localScale = Vector3.one * (Vector3.Distance(cam.position, pos) * crossHair_Scale);
        }
    }

    void OnDrawGizmosSelected() => Gizmos.DrawWireSphere(transform.position, noticeZone);
}
