using System;
using System.Collections.Generic;
using Game.Audio;
using UnityEngine;

namespace Game.Relics
{
    /// <summary>
    /// Holds all available Relics and the player's currently owned Relics for the active run.
    /// Provides random unowned draft choices, passive lookup, and trigger notifications for HUD juice.
    /// </summary>
    public class RelicManager : MonoBehaviour
    {
        [Header("Relic Pool")]
        public List<RelicData> allRelics = new List<RelicData>();

        public IReadOnlyList<RelicData> OwnedRelics => _ownedRelics;

        public event Action OnRelicsChanged;
        public event Action<RelicData> OnRelicTriggered;

        private readonly List<RelicData> _ownedRelics = new List<RelicData>();
        private readonly Dictionary<RelicId, RelicData> _ownedById = new Dictionary<RelicId, RelicData>();

        /// <summary>
        /// Clears all owned Relics at the start of a new run.
        /// </summary>
        public void ClearRelics()
        {
            _ownedRelics.Clear();
            _ownedById.Clear();
            OnRelicsChanged?.Invoke();
        }

        /// <summary>
        /// Adds a Relic to the active run if not already owned.
        /// </summary>
        public bool AddRelic(RelicData relic)
        {
            if (relic == null || _ownedById.ContainsKey(relic.id))
            {
                return false;
            }

            _ownedRelics.Add(relic);
            _ownedById[relic.id] = relic;
            OnRelicsChanged?.Invoke();
            return true;
        }

        public bool HasRelic(RelicId id)
        {
            return _ownedById.ContainsKey(id);
        }

        public RelicData GetOwnedRelic(RelicId id)
        {
            return _ownedById.TryGetValue(id, out RelicData data) ? data : null;
        }

        /// <summary>
        /// Notifies listeners (e.g., RelicHudBar) that a passive Relic triggered in combat.
        /// </summary>
        public void NotifyTriggered(RelicId id)
        {
            if (_ownedById.TryGetValue(id, out RelicData relic) && relic != null)
            {
                AudioManager.Instance?.PlayRelicTrigger();
                OnRelicTriggered?.Invoke(relic);
            }
        }

        /// <summary>
        /// Returns up to count random unowned Relics from allRelics.
        /// </summary>
        public List<RelicData> GetDraftChoices(int count = 3)
        {
            List<RelicData> candidates = new List<RelicData>();
            if (allRelics != null)
            {
                for (int i = 0; i < allRelics.Count; i++)
                {
                    RelicData r = allRelics[i];
                    if (r != null && !_ownedById.ContainsKey(r.id) && !candidates.Contains(r))
                    {
                        candidates.Add(r);
                    }
                }
            }

            // Fisher-Yates shuffle
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                RelicData tmp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = tmp;
            }

            int take = Mathf.Min(Mathf.Max(0, count), candidates.Count);
            List<RelicData> result = new List<RelicData>(take);
            for (int i = 0; i < take; i++)
            {
                result.Add(candidates[i]);
            }

            return result;
        }
    }
}
