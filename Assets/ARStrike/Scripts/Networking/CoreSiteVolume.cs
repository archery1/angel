using UnityEngine;

namespace ARStrike.Networking
{
    /// <summary>
    /// Server-queried interaction area for one of the two Core sites.
    /// Client overlap events are never used as proof that a plant/disarm is valid.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CoreSiteVolume : MonoBehaviour
    {
        [SerializeField] private string siteId = "A";
        [SerializeField, Range(0, 1)] private byte siteIndex;

        private BoxCollider siteCollider;

        public string SiteId { get { return siteId; } }
        public byte SiteIndex { get { return siteIndex; } }

        private void Awake()
        {
            siteCollider = GetComponent<BoxCollider>();
            siteCollider.isTrigger = true;
        }

        public bool Contains(Vector3 worldPosition)
        {
            if (siteCollider == null)
                siteCollider = GetComponent<BoxCollider>();

            Bounds bounds = siteCollider.bounds;
            Vector3 expanded = bounds.ClosestPoint(worldPosition);
            return (expanded - worldPosition).sqrMagnitude <= 0.01f;
        }

        public static CoreSiteVolume FindContaining(Vector3 worldPosition)
        {
            CoreSiteVolume[] sites = FindObjectsByType<CoreSiteVolume>(FindObjectsSortMode.None);
            for (int i = 0; i < sites.Length; i++)
            {
                if (sites[i] != null && sites[i].Contains(worldPosition))
                    return sites[i];
            }

            return null;
        }
    }
}
