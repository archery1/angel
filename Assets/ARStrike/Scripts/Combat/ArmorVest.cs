using System;
using UnityEngine;

namespace ARStrike.Combat
{
    /// <summary>
    /// Prototype rule: the vest absorbs one hit, regardless of hit damage,
    /// then remains unavailable until ResetForNewRound is called.
    /// Network synchronization is not implemented in this component.
    /// </summary>
    public sealed class ArmorVest : MonoBehaviour
    {
        [SerializeField]
        private bool isAvailable = true;

        public bool IsAvailable
        {
            get { return isAvailable; }
        }

        public event Action Consumed;

        public bool TryAbsorbOneHit()
        {
            if (!isAvailable)
                return false;

            isAvailable = false;
            Consumed?.Invoke();
            return true;
        }

        public void ResetForNewRound()
        {
            isAvailable = true;
        }
    }
}
