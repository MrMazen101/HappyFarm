using UnityEngine;

namespace HappyFarm
{
    /// <summary>
    /// Describes the farm enclosure (an axis-aligned rectangle with a gate in the south fence).
    /// Every wandering animal and the thief use this instead of a baked NavMesh.
    /// </summary>
    public class FarmArea : MonoBehaviour
    {
        public static FarmArea Instance { get; private set; }

        [Header("Interior (world XZ)")]
        public Vector2 min = new Vector2(-14f, -10f);
        public Vector2 max = new Vector2(14f, 10f);

        [Header("Zones")]
        public Rect cowZone = new Rect(3f, 0.5f, 10f, 8.5f);
        public Rect chickenZone = new Rect(2.5f, -8.5f, 10f, 7.5f);

        [Header("Gate / Thief route")]
        public Transform gateOutsidePoint;
        public Transform gateInsidePoint;
        public Transform thiefSpawnPoint;
        public Transform thiefEscapePoint;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        public bool IsInside(Vector3 p, float margin = 0f)
        {
            return p.x > min.x + margin && p.x < max.x - margin && p.z > min.y + margin && p.z < max.y - margin;
        }

        public Vector3 ClampInside(Vector3 p, float margin)
        {
            p.x = Mathf.Clamp(p.x, min.x + margin, max.x - margin);
            p.z = Mathf.Clamp(p.z, min.y + margin, max.y - margin);
            return p;
        }

        public static Vector3 RandomPointIn(Rect r)
        {
            return new Vector3(Random.Range(r.xMin, r.xMax), 0f, Random.Range(r.yMin, r.yMax));
        }

        public Vector3 RandomInteriorPoint(float margin)
        {
            return new Vector3(Random.Range(min.x + margin, max.x - margin), 0f, Random.Range(min.y + margin, max.y - margin));
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Vector3 c = new Vector3((min.x + max.x) * 0.5f, 0.1f, (min.y + max.y) * 0.5f);
            Gizmos.DrawWireCube(c, new Vector3(max.x - min.x, 0.2f, max.y - min.y));
            Gizmos.color = new Color(1f, 0.6f, 0.2f);
            Gizmos.DrawWireCube(new Vector3(cowZone.center.x, 0.1f, cowZone.center.y), new Vector3(cowZone.width, 0.2f, cowZone.height));
            Gizmos.color = Color.white;
            Gizmos.DrawWireCube(new Vector3(chickenZone.center.x, 0.1f, chickenZone.center.y), new Vector3(chickenZone.width, 0.2f, chickenZone.height));
        }
    }
}
