using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Tracks per-spell remaining cooldown durations, blocks casts while on cooldown,
    /// and notifies UI listeners as cooldowns progress or complete.
    /// </summary>
    public class SpellCooldownManager : MonoBehaviour
    {
        private readonly Dictionary<SpellData, float> _remainingBySpell = new Dictionary<SpellData, float>();
        private readonly List<SpellData> _activeSpellKeys = new List<SpellData>();
        private readonly List<SpellData> _finishedBuffer = new List<SpellData>();

        public event Action<SpellData, float, float> OnCooldownUpdated;
        public event Action<SpellData> OnCooldownFinished;
        public event Action<SpellData, float> OnSpellCastBlockedByCooldown;
        public event Action OnCooldownsReset;

        private void Update()
        {
            if (_activeSpellKeys.Count == 0)
            {
                return;
            }

            float dt = Time.deltaTime;
            _finishedBuffer.Clear();

            for (int i = 0; i < _activeSpellKeys.Count; i++)
            {
                SpellData spell = _activeSpellKeys[i];
                if (spell == null)
                {
                    _finishedBuffer.Add(spell);
                    continue;
                }

                float remaining = _remainingBySpell[spell] - dt;
                if (remaining <= 0f)
                {
                    _remainingBySpell[spell] = 0f;
                    _finishedBuffer.Add(spell);
                    OnCooldownUpdated?.Invoke(spell, 0f, spell.cooldownSeconds);
                    OnCooldownFinished?.Invoke(spell);
                }
                else
                {
                    _remainingBySpell[spell] = remaining;
                    OnCooldownUpdated?.Invoke(spell, remaining, spell.cooldownSeconds);
                }
            }

            for (int i = 0; i < _finishedBuffer.Count; i++)
            {
                SpellData done = _finishedBuffer[i];
                _activeSpellKeys.Remove(done);
                if (done != null)
                {
                    _remainingBySpell.Remove(done);
                }
            }
        }

        public bool IsOnCooldown(SpellData spell)
        {
            return spell != null &&
                   _remainingBySpell.TryGetValue(spell, out float remaining) &&
                   remaining > 0f;
        }

        public float GetRemainingCooldown(SpellData spell)
        {
            if (spell == null)
            {
                return 0f;
            }

            return _remainingBySpell.TryGetValue(spell, out float remaining) ? Mathf.Max(0f, remaining) : 0f;
        }

        public float GetNormalizedCooldown(SpellData spell)
        {
            if (spell == null || spell.cooldownSeconds <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(GetRemainingCooldown(spell) / spell.cooldownSeconds);
        }

        /// <summary>
        /// Attempts to start the spell's cooldown. Returns false if the spell is currently on cooldown.
        /// </summary>
        public bool TryStartCooldown(SpellData spell)
        {
            if (spell == null)
            {
                return false;
            }

            if (IsOnCooldown(spell))
            {
                OnSpellCastBlockedByCooldown?.Invoke(spell, GetRemainingCooldown(spell));
                return false;
            }

            if (spell.cooldownSeconds > 0f)
            {
                _remainingBySpell[spell] = spell.cooldownSeconds;
                if (!_activeSpellKeys.Contains(spell))
                {
                    _activeSpellKeys.Add(spell);
                }

                OnCooldownUpdated?.Invoke(spell, spell.cooldownSeconds, spell.cooldownSeconds);
            }

            return true;
        }

        public void ResetAll()
        {
            for (int i = 0; i < _activeSpellKeys.Count; i++)
            {
                SpellData spell = _activeSpellKeys[i];
                if (spell != null)
                {
                    OnCooldownUpdated?.Invoke(spell, 0f, spell.cooldownSeconds);
                    OnCooldownFinished?.Invoke(spell);
                }
            }

            _remainingBySpell.Clear();
            _activeSpellKeys.Clear();
            _finishedBuffer.Clear();
            OnCooldownsReset?.Invoke();
        }
    }
}
