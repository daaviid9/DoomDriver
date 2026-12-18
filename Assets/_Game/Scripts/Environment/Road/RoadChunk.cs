using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Defines the navigational type of a road segment.
/// </summary>
public enum RoadChunkType
{
    Straight,
    TurnLeft,
    TurnRight,
    Crossroads,
    YFork
}

/// <summary>
/// Attached to road segment prefabs.
/// Provides chunk metadata (type, length, intersection center) for procedural generation and turn detection.
/// </summary>
public class RoadChunk : MonoBehaviour
{
    [Header("Chunk Properties")]
    [Tooltip("The navigational type of this road segment.")]
    [SerializeField] private RoadChunkType chunkType = RoadChunkType.Straight;

    [Tooltip("Exact length of this chunk along the Z-axis in world units (default 44.75m).")]
    [SerializeField] private float chunkLength = 44.75f;

    [Header("Intersection Geometry & Tuning")]
    [Tooltip("Local Z coordinate of the intersection center within this chunk (default 19m). Editable for fine-tuning.")]
    [SerializeField] private float intersectionCenterZ = 19f;

    [Tooltip("Local offset for attaching or visualizing the left-turn side branch (-25.8, 0, 19).")]
    [SerializeField] private Vector3 leftBranchOffset = new Vector3(-25.8f, 0f, 19f);

    [Tooltip("Local offset for attaching or visualizing the right-turn side branch (25.8, 0, 19).")]
    [SerializeField] private Vector3 rightBranchOffset = new Vector3(25.8f, 0f, 19f);

    [Tooltip("Detection tolerance window (+/- meters around intersectionCenterZ) for evaluating player turn.")]
    [SerializeField] private float turnTriggerWindow = 4f;

    [Tooltip("Distance from intersection center (Z=19) to where the next chunk attaches along the branch after a turn (default 25.8m). Tune this to eliminate gaps or overlaps.")]
    [SerializeField] private float branchExitDistance = 25.8f;

    [Header("Y-Fork Branch Anchors")]
    [Tooltip("Target or expected maneuver for this chunk (Left/Right). Primarily used for Y-Fork branches.")]
    [SerializeField] private DashboardNavigationSource.Maneuver targetManeuver = DashboardNavigationSource.Maneuver.Straight;

    [Tooltip("Local position of the left fork exit branch anchor.")]
    [SerializeField] private Vector3 leftForkExitPosition = new Vector3(-27.086f, 0f, 45.456f);

    [Tooltip("Local rotation (Euler angles) of the left fork exit branch anchor.")]
    [SerializeField] private Vector3 leftForkExitRotation = new Vector3(0f, -45f, 0f);

    [Tooltip("Local position of the right fork exit branch anchor.")]
    [SerializeField] private Vector3 rightForkExitPosition = new Vector3(27.086f, 0f, 45.456f);

    [Tooltip("Local rotation (Euler angles) of the right fork exit branch anchor.")]
    [SerializeField] private Vector3 rightForkExitRotation = new Vector3(0f, 45f, 0f);

    [Header("Turn Animation Tuning")]
    [Tooltip("Turn transition duration in seconds. Lower values = faster turn, higher values = slower and smoother turn. Default is 0.95s. If set to 0, RouteController defaults are used.")]
    [SerializeField] private float turnDuration = 0.95f;

    public RoadChunkType ChunkType => chunkType;
    public float ChunkLength => chunkLength;
    public bool IsIntersection => chunkType != RoadChunkType.Straight;
    public bool IsFork => chunkType == RoadChunkType.YFork;
    public float TurnAngle => (chunkType == RoadChunkType.YFork) ? 45.0f : 90.0f;
    public DashboardNavigationSource.Maneuver TargetManeuver { get => targetManeuver; set => targetManeuver = value; }
    public float IntersectionCenterZ { get => intersectionCenterZ; set => intersectionCenterZ = value; }
    public Vector3 LeftBranchOffset => leftBranchOffset;
    public Vector3 RightBranchOffset => rightBranchOffset;
    public float TurnTriggerWindow => turnTriggerWindow;
    public float BranchExitDistance { get => branchExitDistance; set => branchExitDistance = value; }
    public Vector3 LeftForkExitPosition { get => leftForkExitPosition; set => leftForkExitPosition = value; }
    public Vector3 LeftForkExitRotation { get => leftForkExitRotation; set => leftForkExitRotation = value; }
    public Vector3 RightForkExitPosition { get => rightForkExitPosition; set => rightForkExitPosition = value; }
    public Vector3 RightForkExitRotation { get => rightForkExitRotation; set => rightForkExitRotation = value; }
    public float TurnDuration { get => turnDuration; set => turnDuration = value; }

    // Attached preview road segments for side branches (visible before and during turn maneuver)
    private readonly List<GameObject> leftBranchChunks = new List<GameObject>();
    private readonly List<GameObject> rightBranchChunks = new List<GameObject>();

    public GameObject LeftBranchChunk => leftBranchChunks.Count > 0 ? leftBranchChunks[0] : null;
    public GameObject RightBranchChunk => rightBranchChunks.Count > 0 ? rightBranchChunks[0] : null;
    public IReadOnlyList<GameObject> LeftBranchChunks => leftBranchChunks;
    public IReadOnlyList<GameObject> RightBranchChunks => rightBranchChunks;

    public void SetBranchChunk(DashboardNavigationSource.Maneuver direction, GameObject chunk)
    {
        List<GameObject> list = GetBranchList(direction);
        if (list == null) return;
        list.Clear();
        if (chunk != null) list.Add(chunk);
    }

    public void AddBranchChunk(DashboardNavigationSource.Maneuver direction, GameObject chunk)
    {
        if (chunk == null) return;
        GetBranchList(direction)?.Add(chunk);
    }

    public GameObject DetachBranchChunk(DashboardNavigationSource.Maneuver direction)
    {
        List<GameObject> list = GetBranchList(direction);
        if (list == null || list.Count == 0) return null;

        GameObject first = list[0];
        list.RemoveAt(0);
        return first;
    }

    public void DetachBranchChunks(DashboardNavigationSource.Maneuver direction, List<GameObject> destination)
    {
        if (destination == null) return;
        List<GameObject> list = GetBranchList(direction);
        if (list == null || list.Count == 0) return;

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null) destination.Add(list[i]);
        }
        list.Clear();
    }

    private List<GameObject> GetBranchList(DashboardNavigationSource.Maneuver direction)
    {
        if (direction == DashboardNavigationSource.Maneuver.Left || direction == DashboardNavigationSource.Maneuver.ForkLeft)
            return leftBranchChunks;

        if (direction == DashboardNavigationSource.Maneuver.Right || direction == DashboardNavigationSource.Maneuver.ForkRight)
            return rightBranchChunks;

        return null;
    }

    private void Awake()
    {
        // Ensure WorldMover component is present so the chunk moves with the world
        if (GetComponent<WorldMover>() == null)
        {
            gameObject.AddComponent<WorldMover>();
        }

        // Ensure TurnTrigger is present on intersection chunks
        if (IsIntersection && GetComponent<TurnTrigger>() == null)
        {
            gameObject.AddComponent<TurnTrigger>();
        }

        // Ensure ForkCrashBarrier and physical BoxCollider are attached to Road_Barrier_Crash on Y-Fork chunks
        if (IsFork)
        {
            EnsureForkBarrierCollider();
        }

        // Prevent accidental obstacle tagging
        if (gameObject.CompareTag("Obstacle"))
        {
            gameObject.tag = "Untagged";
        }
    }

    /// <summary>
    /// Ensures the central divider barrier ('Road_Barrier_Crash') on Y-fork chunks has an active BoxCollider
    /// (configured as trigger) and ForkCrashBarrier script for physical collision detection.
    /// </summary>
    public void EnsureForkBarrierCollider()
    {
        Transform barrier = transform.Find("Props/Road_Barrier_Crash");
        if (barrier == null)
        {
            barrier = FindChildRecursive(transform, "Road_Barrier_Crash");
        }

        if (barrier != null)
        {
            BoxCollider box = barrier.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = barrier.gameObject.AddComponent<BoxCollider>();
            }
            box.isTrigger = true;
            box.size = new Vector3(3.5f, 2.0f, 2.5f);
            box.center = new Vector3(0f, 1.0f, 0f);

            if (barrier.GetComponent<ForkCrashBarrier>() == null)
            {
                barrier.gameObject.AddComponent<ForkCrashBarrier>();
            }
        }
    }

    private Transform FindChildRecursive(Transform parent, string childName)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == childName || child.name.Contains(childName)) return child;
            Transform found = FindChildRecursive(child, childName);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>
    /// Calculates the world-space distance from vehicle position (Z=0 by default) to this intersection's center.
    /// When this returns <= 0, the intersection center has reached or passed the vehicle.
    /// </summary>
    public float GetDistanceToCenter(float originZ = 0f)
    {
        return (transform.position.z + intersectionCenterZ) - originZ;
    }

    /// <summary>
    /// Returns the local exit position for attaching preview chunks or continuing road generation.
    /// Supports both standard 90-degree side branches and extended Y-fork dual branch exits.
    /// </summary>
    public Vector3 GetBranchExitLocalPosition(DashboardNavigationSource.Maneuver direction)
    {
        bool isLeft = (direction == DashboardNavigationSource.Maneuver.Left || direction == DashboardNavigationSource.Maneuver.ForkLeft);
        if (chunkType == RoadChunkType.YFork)
        {
            return isLeft ? leftForkExitPosition : rightForkExitPosition;
        }

        float exitDistance = (branchExitDistance > 0.1f) ? branchExitDistance : 25.8f;

        return isLeft
            ? new Vector3(-exitDistance, 0f, intersectionCenterZ)
            : new Vector3(exitDistance, 0f, intersectionCenterZ);
    }

    /// <summary>
    /// Returns the local exit rotation for attaching preview chunks or continuing road generation.
    /// Supports both standard 90-degree side branches and extended Y-fork dual branch exits.
    /// </summary>
    public Quaternion GetBranchExitLocalRotation(DashboardNavigationSource.Maneuver direction)
    {
        bool isLeft = (direction == DashboardNavigationSource.Maneuver.Left || direction == DashboardNavigationSource.Maneuver.ForkLeft);
        if (chunkType == RoadChunkType.YFork)
        {
            Vector3 euler = isLeft ? leftForkExitRotation : rightForkExitRotation;
            return Quaternion.Euler(euler);
        }

        return isLeft
            ? Quaternion.Euler(0f, -90f, 0f)
            : Quaternion.Euler(0f, 90f, 0f);
    }

    /// <summary>
    /// Calculates the world-space position where the next road chunk attaches along the branch.
    /// Calling TransformPoint accurately maps this to world space under any position or rotation.
    /// </summary>
    public Vector3 GetBranchExitWorldPosition(DashboardNavigationSource.Maneuver direction)
    {
        return transform.TransformPoint(GetBranchExitLocalPosition(direction));
    }

    /// <summary>
    /// Calculates the world-space rotation for attaching road chunks along the branch.
    /// </summary>
    public Quaternion GetBranchExitWorldRotation(DashboardNavigationSource.Maneuver direction)
    {
        return transform.rotation * GetBranchExitLocalRotation(direction);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers == null || renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        // Draw bounding box
        Gizmos.color = new Color(1f, 0.92f, 0.016f, 0.6f);
        Gizmos.DrawWireCube(bounds.center, bounds.size);

        if (IsIntersection)
        {
            // Draw intersection center line across the road
            Vector3 centerPos = transform.TransformPoint(new Vector3(0f, 0.2f, intersectionCenterZ));
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(centerPos + Vector3.left * 10f, centerPos + Vector3.right * 10f);
            Gizmos.DrawWireSphere(centerPos, 1.5f);

            // Draw branch anchor points
            Gizmos.color = Color.cyan;
            if (chunkType == RoadChunkType.TurnLeft || chunkType == RoadChunkType.Crossroads || chunkType == RoadChunkType.YFork)
            {
                Vector3 leftAnchor = GetBranchExitWorldPosition(DashboardNavigationSource.Maneuver.Left);
                Gizmos.DrawWireSphere(leftAnchor, 1.2f);
                Gizmos.DrawLine(centerPos, leftAnchor);
            }

            Gizmos.color = Color.green;
            if (chunkType == RoadChunkType.TurnRight || chunkType == RoadChunkType.Crossroads || chunkType == RoadChunkType.YFork)
            {
                Vector3 rightAnchor = GetBranchExitWorldPosition(DashboardNavigationSource.Maneuver.Right);
                Gizmos.DrawWireSphere(rightAnchor, 1.2f);
                Gizmos.DrawLine(centerPos, rightAnchor);
            }
        }
    }
#endif
}
