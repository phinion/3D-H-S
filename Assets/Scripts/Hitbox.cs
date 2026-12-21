using Attack;
using UnityEngine;

public class Hitbox : MonoBehaviour, IHitDetector
{
    [SerializeField] private BoxCollider boxCollider;
    [SerializeField] private LayerMask layerMask;
    [SerializeField] private HurtboxMask hurtboxMask = HurtboxMask.Enemy;

    // Which teams this hitbox can damage.
    public HurtboxMask Targets { get => hurtboxMask; set => hurtboxMask = value; }

    private Collider[] overlaps = new Collider[16];
    public Vector3 Tip => boxCollider
        ? boxCollider.transform.TransformPoint(boxCollider.center + Vector3.up * (boxCollider.size.y * 0.5f))
        : transform.position;

    public event System.Action<HitData> Confirmed;
    public AttackTiming Phase { get; set; }
    public IHitResponder HitResponder { get; set; }

    public void CheckHit() => CheckHit(null, transform);

    public void CheckHit(HitboxShape[] shapes, Transform player)
    {
        if (shapes == null || shapes.Length == 0)
        {
            CheckShape(default, player);
            return;
        }

        foreach (var shape in shapes)
        {
            CheckShape(shape, player);
        }
    }

    // Shared by physics checks and the editor preview. Resolve a copy, leaving the asset untouched.
    public bool TryResolveShape(ref HitboxShape shape, Transform player, out Vector3 center, out Quaternion rotation)
    {
        if (shape.kind == HitboxKind.WeaponCollider)
        {
            if (boxCollider == null)
            {
                center = default;
                rotation = Quaternion.identity;
                return false;
            }
            var blade = boxCollider.transform;
            center = blade.TransformPoint(boxCollider.center);
            rotation = blade.rotation;
            var scale = blade.lossyScale;
            shape.size = Vector3.Scale(boxCollider.size,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        }
        else
        {
            var anchor = shape.anchor == HitboxAnchor.Owner ? player : transform;
            center = anchor.position + anchor.rotation * shape.offset;
            rotation = anchor.rotation * Quaternion.Euler(shape.rotation);
        }

        return true;
    }

    public void CheckShape(HitboxShape shape, Transform player)
    {
        if (!TryResolveShape(ref shape, player, out var center, out var rotation)) return;
        var axis = rotation * Vector3.up * Mathf.Max(0f, shape.height * 0.5f - shape.radius);
        int count;
        while (true)
        {
            const QueryTriggerInteraction triggers = QueryTriggerInteraction.Collide;
            switch (shape.kind)
            {
                case HitboxKind.WeaponCollider:
                case HitboxKind.Box:
                    if (shape.size.x <= 0 || shape.size.y <= 0 || shape.size.z <= 0) return;
                    count = Physics.OverlapBoxNonAlloc(center, shape.size * 0.5f, overlaps, rotation, layerMask, triggers);
                    break;
                case HitboxKind.Sphere:
                    if (shape.radius <= 0)
                    {
                        return;
                    }
                    count = Physics.OverlapSphereNonAlloc(center, shape.radius, overlaps, layerMask, triggers);
                    break;
                case HitboxKind.Capsule:
                    if (shape.radius <= 0)
                    {
                        return;
                    }
                    count = Physics.OverlapCapsuleNonAlloc(center - axis, center + axis, shape.radius, overlaps, layerMask, triggers);
                    break;
                default:
                    return;
            }

            if (count < overlaps.Length)
            {
                break;
            }
            System.Array.Resize(ref overlaps, overlaps.Length * 2);
        }

#if UNITY_EDITOR
        previews.Add((shape, center, rotation, Time.time));
#endif
        for (int i = 0; i < count; ++i)
        {
            TryHit(overlaps[i], center);
            overlaps[i] = null;
        }
    }

    private void TryHit(Collider target, Vector3 center)
    {
        if (!target || !target.TryGetComponent<IHurtbox>(out var hurtbox) || !hurtbox.Active ||
            (hurtboxMask & (HurtboxMask)hurtbox.Type) == 0)
        {
            return;
        }

        var point = target.ClosestPoint(center);
        var normal = center - point;
        if (normal.sqrMagnitude < 0.000001f) normal = center - target.bounds.center;

        var hit = new HitData
        {
            damage = Phase?.reaction?.damage > 0 ? Phase.reaction.damage : HitResponder?.Damage ?? 0,
            attacker = HitResponder?.Attacker,
            reaction = Phase?.reaction,
            hitPoint = point,
            hitNormal = normal.sqrMagnitude > 0 ? normal.normalized : Vector3.up,
            hurtbox = hurtbox,
            hitDetector = this
        };
        if (!hit.Validate()) return;
        HitResponder?.Response(hit);
        hurtbox.HurtResponder?.Response(hit);
        Confirmed?.Invoke(hit);
    }

#if UNITY_EDITOR
    // Keep single-frame impact checks visible briefly in the Scene view.
    private readonly System.Collections.Generic.List<(HitboxShape shape, Vector3 center,
        Quaternion rotation, float time)> previews = new();

    private void LateUpdate() => previews.RemoveAll(sample => Time.time - sample.time > 0.08f);

    private void OnDrawGizmos()
    {
        var matrix = Gizmos.matrix;
        var color = Gizmos.color;
        foreach (var (shape, center, rotation, _) in previews)
        {
            Gizmos.matrix = Matrix4x4.TRS(center, rotation, Vector3.one);
            Gizmos.color = Color.yellow;
            if (shape.kind == HitboxKind.Box || shape.kind == HitboxKind.WeaponCollider)
            {
                Gizmos.DrawWireCube(Vector3.zero, shape.size);
                continue;
            }

            Gizmos.color = Color.cyan;
            if (shape.kind == HitboxKind.Sphere)
            {
                Gizmos.DrawWireSphere(Vector3.zero, shape.radius);
                continue;
            }

            var end = Vector3.up * Mathf.Max(0f, shape.height * 0.5f - shape.radius);
            Gizmos.DrawWireSphere(end, shape.radius);
            Gizmos.DrawWireSphere(-end, shape.radius);
            for (int i = 0; i < 4; i++)
            {
                var edge = Quaternion.Euler(0, i * 90, 0) * Vector3.right * shape.radius;
                Gizmos.DrawLine(edge - end, edge + end);
            }
        }
        Gizmos.matrix = matrix;
        Gizmos.color = color;
    }
#endif
}
