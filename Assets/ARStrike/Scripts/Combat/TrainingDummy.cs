using System.Collections;
using ARStrike.Core;
using UnityEngine;

namespace ARStrike.Combat
{
    /// <summary>Stationary practice target that reappears after being eliminated.</summary>
    [RequireComponent(typeof(PlayerHealth))]
    public sealed class TrainingDummy : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float respawnDelay = 2.5f;

        private PlayerHealth health;
        private Renderer[] cachedRenderers;
        private Collider[] cachedColliders;
        private Coroutine respawnRoutine;

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            cachedColliders = GetComponentsInChildren<Collider>(true);
            health.Eliminated += HandleEliminated;
        }

        private void HandleEliminated()
        {
            if (respawnRoutine != null)
                StopCoroutine(respawnRoutine);

            respawnRoutine = StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            SetVisible(false);
            yield return new WaitForSeconds(respawnDelay);

            health.ResetForNewRound();
            SetVisible(true);
            respawnRoutine = null;
        }

        private void SetVisible(bool visible)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
                cachedRenderers[i].enabled = visible;

            for (int i = 0; i < cachedColliders.Length; i++)
                cachedColliders[i].enabled = visible;
        }

        private void OnDestroy()
        {
            if (health != null)
                health.Eliminated -= HandleEliminated;

            if (respawnRoutine != null)
                StopCoroutine(respawnRoutine);
        }
    }
}
