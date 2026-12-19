using System;
using Game.Combat;
using UnityEngine;

namespace Game.Run
{
    /// <summary>
    /// Snapshot returned when a run concludes (Victory or Defeat) including new-record flags.
    /// </summary>
    public struct RunSummaryData
    {
        public bool IsVictory;
        public float DurationSeconds;
        public int TotalSpellsCast;
        public int PerfectDrawCount;
        public int AverageAccuracyPercent;
        public int MaxFlowCombo;
        public int EnemiesDefeated;
        public int ReachedFloor;
        public int AttackDamageBonus;
        public int AscensionLevel;
        public int NewlyUnlockedAscension;
        public bool IsNewBestCombo;
        public bool IsNewBestFloor;
    }

    /// <summary>
    /// Tracks active roguelike run statistics (ignoring Dojo/PracticeMode and Pause time)
    /// and persists career records via PlayerPrefs.
    /// </summary>
    public class RunStatsTracker : MonoBehaviour
    {
        public const string PrefTotalRuns = "IntoBoku_TotalRuns";
        public const string PrefTotalVictories = "IntoBoku_TotalVictories";
        public const string PrefBestFloor = "IntoBoku_BestFloor";
        public const string PrefBestCombo = "IntoBoku_BestCombo";
        public const string PrefMaxAscensionUnlocked = "IntoBoku_MaxAscensionUnlocked";
        public const string PrefSelectedAscension = "IntoBoku_SelectedAscension";
        public const int MaxAscensionLevel = 3;

        [SerializeField] private CombatController combatController;

        public int TotalSpellsCast { get; private set; }
        public int PerfectDrawCount { get; private set; }
        public int AverageAccuracyPercent => TotalSpellsCast > 0
            ? Mathf.Clamp(Mathf.RoundToInt((_accuracyScoreSum / TotalSpellsCast) * 100f), 0, 100)
            : 0;
        public int MaxFlowCombo { get; private set; }
        public int EnemiesDefeated { get; private set; }
        public int ReachedFloor { get; private set; }
        public float RunDurationSeconds { get; private set; }

        public static int CareerTotalRuns => PlayerPrefs.GetInt(PrefTotalRuns, 0);
        public static int CareerTotalVictories => PlayerPrefs.GetInt(PrefTotalVictories, 0);
        public static int CareerBestFloor => PlayerPrefs.GetInt(PrefBestFloor, 0);
        public static int CareerBestCombo => PlayerPrefs.GetInt(PrefBestCombo, 0);

        public static int MaxAscensionUnlocked
        {
            get
            {
                int stored = PlayerPrefs.GetInt(PrefMaxAscensionUnlocked, 0);
                if (CareerTotalVictories >= 1 && stored < 1)
                {
                    stored = 1;
                    PlayerPrefs.SetInt(PrefMaxAscensionUnlocked, stored);
                    PlayerPrefs.Save();
                }

                return Mathf.Clamp(stored, 0, MaxAscensionLevel);
            }
        }

        public static int SelectedAscension
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PrefSelectedAscension, 0), 0, MaxAscensionUnlocked);
            set
            {
                int clamped = Mathf.Clamp(value, 0, MaxAscensionUnlocked);
                PlayerPrefs.SetInt(PrefSelectedAscension, clamped);
                PlayerPrefs.Save();
            }
        }

        public static int TryUnlockNextAscension(int clearedAscension)
        {
            int currentMax = MaxAscensionUnlocked;
            if (clearedAscension == currentMax && currentMax < MaxAscensionLevel)
            {
                int next = currentMax + 1;
                PlayerPrefs.SetInt(PrefMaxAscensionUnlocked, next);
                PlayerPrefs.Save();
                return next;
            }

            return 0;
        }

        public static string GetAscensionName(int level)
        {
            switch (Mathf.Clamp(level, 0, MaxAscensionLevel))
            {
                case 1: return "Lanet I";
                case 2: return "Lanet II";
                case 3: return "Lanet III";
                default: return "Normal";
            }
        }

        public static string GetAscensionRoman(int level)
        {
            switch (Mathf.Clamp(level, 0, MaxAscensionLevel))
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                default: return string.Empty;
            }
        }

        public static string GetAscensionShortTag(int level)
        {
            int clamped = Mathf.Clamp(level, 0, MaxAscensionLevel);
            return clamped > 0 ? $"L{clamped}" : string.Empty;
        }

        public static string GetAscensionSummary(int level)
        {
            switch (Mathf.Clamp(level, 0, MaxAscensionLevel))
            {
                case 1: return "Düşmanlar +%15 Can, +%10 Hasar";
                case 2: return "Düşmanlar +%15 Can, +%10 Hasar • 85 HP";
                case 3: return "Düşmanlar +%25 Can, +%20 Hasar • 85 HP • +%20 Fiyat";
                default: return "Standart koşu kuralları";
            }
        }

        public static float GetEnemyHpMultiplier(int level)
        {
            switch (Mathf.Clamp(level, 0, MaxAscensionLevel))
            {
                case 1:
                case 2: return 1.15f;
                case 3: return 1.25f;
                default: return 1f;
            }
        }

        public static float GetEnemyDamageMultiplier(int level)
        {
            switch (Mathf.Clamp(level, 0, MaxAscensionLevel))
            {
                case 1:
                case 2: return 1.10f;
                case 3: return 1.20f;
                default: return 1f;
            }
        }

        public static int GetStartingMaxHp(int level, int defaultMaxHp)
        {
            return level >= 2 ? 85 : defaultMaxHp;
        }

        public static float GetMerchantPriceMultiplier(int level)
        {
            return level >= 3 ? 1.20f : 1f;
        }

        public static int ApplyPriceMultiplierRoundedToFive(int baseCost, float multiplier)
        {
            if (multiplier <= 1.001f)
            {
                return baseCost;
            }

            return Mathf.Max(5, Mathf.RoundToInt((baseCost * multiplier) / 5f) * 5);
        }

        private bool _isTrackingRun;
        private float _accuracyScoreSum;

        private void Awake()
        {
            if (combatController == null)
            {
                combatController = FindFirstObjectByType<CombatController>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            if (combatController != null)
            {
                combatController.OnSpellCastDetailed += HandleSpellCastDetailed;
            }
        }

        private void OnDisable()
        {
            if (combatController != null)
            {
                combatController.OnSpellCastDetailed -= HandleSpellCastDetailed;
            }
        }

        private void Update()
        {
            // Time.deltaTime is automatically 0 during Pause (Time.timeScale == 0f).
            if (_isTrackingRun)
            {
                RunDurationSeconds += Time.deltaTime;
            }
        }

        public void BeginRun()
        {
            TotalSpellsCast = 0;
            PerfectDrawCount = 0;
            _accuracyScoreSum = 0f;
            MaxFlowCombo = 0;
            EnemiesDefeated = 0;
            ReachedFloor = 1;
            RunDurationSeconds = 0f;
            _isTrackingRun = true;
        }

        public void AbortRunWithoutSaving()
        {
            _isTrackingRun = false;
        }

        public void RecordFloorReached(int floorNumber)
        {
            if (!_isTrackingRun)
            {
                return;
            }

            if (floorNumber > ReachedFloor)
            {
                ReachedFloor = floorNumber;
            }
        }

        public void RecordEnemyDefeated()
        {
            if (!_isTrackingRun)
            {
                return;
            }

            EnemiesDefeated++;
        }

        /// <summary>
        /// Stops run timer, persists career PlayerPrefs records, and returns the RunSummaryData snapshot.
        /// </summary>
        public RunSummaryData FinalizeRun(bool isVictory, int attackDamageBonus, int ascensionLevel = 0)
        {
            _isTrackingRun = false;

            int prevTotalRuns = CareerTotalRuns;
            int prevVictories = CareerTotalVictories;
            int prevBestFloor = CareerBestFloor;
            int prevBestCombo = CareerBestCombo;
            int prevMaxAsc = MaxAscensionUnlocked;

            bool isNewBestFloor = ReachedFloor > prevBestFloor;
            bool isNewBestCombo = MaxFlowCombo > 0 && MaxFlowCombo > prevBestCombo;

            PlayerPrefs.SetInt(PrefTotalRuns, prevTotalRuns + 1);
            int newlyUnlockedAscension = 0;
            if (isVictory)
            {
                PlayerPrefs.SetInt(PrefTotalVictories, prevVictories + 1);
                if (ascensionLevel == prevMaxAsc && prevMaxAsc < MaxAscensionLevel)
                {
                    newlyUnlockedAscension = prevMaxAsc + 1;
                    PlayerPrefs.SetInt(PrefMaxAscensionUnlocked, newlyUnlockedAscension);
                }
            }

            if (isNewBestFloor)
            {
                PlayerPrefs.SetInt(PrefBestFloor, ReachedFloor);
            }

            if (isNewBestCombo)
            {
                PlayerPrefs.SetInt(PrefBestCombo, MaxFlowCombo);
            }

            PlayerPrefs.Save();

            return new RunSummaryData
            {
                IsVictory = isVictory,
                DurationSeconds = RunDurationSeconds,
                TotalSpellsCast = TotalSpellsCast,
                PerfectDrawCount = PerfectDrawCount,
                AverageAccuracyPercent = AverageAccuracyPercent,
                MaxFlowCombo = MaxFlowCombo,
                EnemiesDefeated = EnemiesDefeated,
                ReachedFloor = ReachedFloor,
                AttackDamageBonus = attackDamageBonus,
                AscensionLevel = ascensionLevel,
                NewlyUnlockedAscension = newlyUnlockedAscension,
                IsNewBestCombo = isNewBestCombo,
                IsNewBestFloor = isNewBestFloor
            };
        }

        public static string FormatDuration(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }

        private void HandleSpellCastDetailed(SpellData spell, float score, bool isPerfect, int currentCombo)
        {
            // Never record Dojo / PracticeMode casts or non-run draws.
            if (!_isTrackingRun || (combatController != null && combatController.IsPracticeMode))
            {
                return;
            }

            TotalSpellsCast++;
            _accuracyScoreSum += Mathf.Clamp01(score);
            if (isPerfect)
            {
                PerfectDrawCount++;
            }

            if (currentCombo > MaxFlowCombo)
            {
                MaxFlowCombo = currentCombo;
            }
        }
    }
}
