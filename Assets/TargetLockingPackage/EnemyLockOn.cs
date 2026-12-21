using System.Collections.Generic;
using UnityEngine;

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

    void Start()
    {
        if (Camera.main) cam = Camera.main.transform;
        if (lockOnCanvas) lockOnCanvas.gameObject.SetActive(false);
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
        if (enemyTarget_Locator) enemyTarget_Locator.position = target.position;
        if (followCamera) followCamera.LookAt = target;
        if (acquiring && cinemachineAnimator) cinemachineAnimator.Play("TargetCamera");
    }

    void Release()
    {
        currentTarget = null;
        blockedTime = 0;
        if (lockOnCanvas) lockOnCanvas.gameObject.SetActive(false);
        if (followCamera) followCamera.LookAt = followCamera.Follow;
        if (cinemachineAnimator && cinemachineAnimator.isActiveAndEnabled) cinemachineAnimator.Play("FollowCamera");
    }

    void OnDisable()
    {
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
        if (enemyTarget_Locator) enemyTarget_Locator.position = pos;
        if (lockOnCanvas)
        {
            lockOnCanvas.position = pos;
            lockOnCanvas.localScale = Vector3.one * (Vector3.Distance(cam.position, pos) * crossHair_Scale);
        }
    }

    void OnDrawGizmosSelected() => Gizmos.DrawWireSphere(transform.position, noticeZone);
}
