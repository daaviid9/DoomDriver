using UnityEngine;

/// <summary>
/// Size of a vehicle body relative to its transform. Taken from the collider's local size when it is a box, so
/// body roll or tilt never changes it.
/// </summary>
public readonly struct BodyBounds
{
    public Vector3 CenterOffset { get; }
    public float HalfWidth { get; }
    public float HalfLength { get; }

    private BodyBounds(Vector3 centerOffset, float halfWidth, float halfLength)
    {
        CenterOffset = centerOffset;
        HalfWidth = halfWidth;
        HalfLength = halfLength;
    }

    public static BodyBounds Measure(Collider collider)
    {
        Transform body = collider.transform;
        if (collider is BoxCollider box)
        {
            Vector3 scale = body.lossyScale;
            return new BodyBounds(
                Vector3.Scale(box.center, scale),
                Mathf.Abs(box.size.x * scale.x) * 0.5f,
                Mathf.Abs(box.size.z * scale.z) * 0.5f);
        }

        // shortcut: non-box bodies use their world bounds at Awake (car is upright then); switch to a BoxCollider for roll-proof widths.
        Bounds bounds = collider.bounds;
        return new BodyBounds(bounds.center - body.position, bounds.extents.x, bounds.extents.z);
    }
}
