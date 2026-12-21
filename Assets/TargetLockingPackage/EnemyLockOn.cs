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
    public bool CanTrack => enemyLocked && blockedTime <= 0;
    Transform cam;
    float blockedTime;
    readonly List<Transform> candidates = new();
    readonly RaycastHit[] contacts = new RaycastHit[32];

    [SerializeField] LayerMask environment = (1 << 0) | (1 << 6);
    Vector3 aimHeading;

    void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(ProtectCamera);

    // Check the final blended pose as well as the two individual rigs.
    void ProtectCamera(CinemachineBrain brain)
    {
        if (!cam || !followCamera || !followCamera.Follow || !brain.OutputCamera ||
            brain.OutputCamera.transform != cam) return;
        var origin = followCamera.Follow.position;
        var offset = cam.position - origin;
        float radius = Mathf.Max(0.25f, brain.OutputCamera.nearClipPlane + 0.08f);
        if (Physics.SphereCast(origin, radius, offset.normalized, out var hit, offset.magnitude,
                environment, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
            cam.position = origin + offset.normalized * Mathf.Max(0, hit.distance - 0.02f);
    }

    void Aim(Vector3 target)
    {
        if (!enemyTarget_Locator) return;
        if (!followCamera || !followCamera.Follow) { enemyTarget_Locator.position = target; return; }
        var pivot = followCamera.Follow.position;
        var delta = target - pivot;
        var flat = Vector3.ProjectOnPlane(delta, Vector3.up);
        if (flat.sqrMagnitude > 0.04f) aimHeading = flat.normalized;
        else if (aimHeading == Vector3.zero) aimHeading = transform.forward;
        // Keep a stable pitch even when the target is directly above or below us.
        float range = Mathf.Max(5, flat.magnitude);
        float height = Mathf.Clamp(delta.y, -0.55f * range, 0.06f * range);
        enemyTarget_Locator.position = pivot + aimHeading * range + Vector3.up * height;
    }

    void Start()
    {
        if (Camera.main) cam = Camera.main.transform;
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

    public void Cycle(int direction)
    {
        if (!enemyLocked) return;
        Scan();
        if (candidates.Count == 0) return;
        int i = candidates.IndexOf(currentTarget);
        Select(candidates[i < 0 ? 0 : (i + direction + candidates.Count) % candidates.Count]);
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

    bool Blocked(Transform target)
    {
        var start = transform.position + Vector3.up * 0.85f;
        var ray = target.position - start;
        int count = Physics.RaycastNonAlloc(start, ray.normalized, contacts, ray.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = contacts[i].transform;
            if (!hit.IsChildOf(transform) && !hit.IsChildOf(target)) return true;
        }
        return false;
    }

    void Select(Transform target)
    {
        bool acquiring = !enemyLocked;
        currentTarget = target;
        blockedTime = 0;
        if (lockOnCanvas) lockOnCanvas.gameObject.SetActive(true);
        Aim(target.position);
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
            followCamera.ForceCameraPosition(cam.position, cam.rotation);
        }
        if (cinemachineAnimator && cinemachineAnimator.isActiveAndEnabled) cinemachineAnimator.Play("FollowCamera");
    }

    void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(ProtectCamera);
        if (!ReferenceEquals(currentTarget, null)) Release();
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
        if (blockedTime > blockedGrace) { Release(); return; }
        var pos = currentTarget.position;
        Aim(pos);
        if (lockOnCanvas)
        {
            lockOnCanvas.position = pos;
            lockOnCanvas.localScale = Vector3.one * (Vector3.Distance(cam.position, pos) * crossHair_Scale);
        }
    }

    void OnDrawGizmosSelected() => Gizmos.DrawWireSphere(transform.position, noticeZone);
}
