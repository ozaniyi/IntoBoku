using System;
using Game.Audio;
using Game.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Displays player HP/shield, enemy identity/armor/enrage/HP/attack progress,
    /// quick test enemy switching, and the Victory/Defeat result panel.
    /// </summary>
    public class CombatHudUI : MonoBehaviour
    {
        [Header("Combat References")]
        [SerializeField] private CombatController combatController;
        [SerializeField] private EnemyCombatUnit enemy;

        [Header("Player HUD")]
        [SerializeField] private Image playerHpFill;
        [SerializeField] private Text playerHpText;
        [SerializeField] private Image shieldBadgeBackground;
        [SerializeField] private Image shieldInnerFill;
        [SerializeField] private Text shieldCountText;
        [SerializeField] private Color shieldInactiveColor = new Color(0.173f, 0.145f, 0.133f, 1f); // #2C2522
        [SerializeField] private Color shieldActiveColor = new Color(0.227f, 0.431f, 0.596f, 1f);   // #3A6E98
        [SerializeField] private Color shieldTextInactiveColor = new Color(0.722f, 0.682f, 0.604f, 1f); // #B8AE9A
        [SerializeField] private Color shieldTextActiveColor = new Color(0.957f, 0.925f, 0.847f, 1f);   // #F4ECD8

        [Header("Enemy HUD")]
        [SerializeField] private Text enemyInfoText;
        [SerializeField] private Color enemyInfoNormalColor = new Color(0.16f, 0.13f, 0.10f, 1f);
        [SerializeField] private Color enemyInfoEnragedColor = new Color(0.68f, 0.08f, 0.12f, 1f);
        [SerializeField] private Image enemyHpFill;
        [SerializeField] private Text enemyHpText;
        [SerializeField] private Image enemyAttackFill;

        [Header("Test Controls")]
        [SerializeField] private Button nextEnemyButton;

        [Header("Result Panel")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultTitleText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Text restartButtonLabel;
        [SerializeField] private Color victoryTextColor = new Color(0.15f, 0.48f, 0.19f, 1f);
        [SerializeField] private Color defeatTextColor = new Color(0.68f, 0.14f, 0.14f, 1f);

        private Action _customResultAction;

        private void Awake()
        {
            if (combatController == null)
            {
                combatController = FindFirstObjectByType<CombatController>();
            }

            if (enemy == null && combatController != null)
            {
                enemy = combatController.Enemy;
            }

            if (enemy == null)
            {
                enemy = FindFirstObjectByType<EnemyCombatUnit>();
            }

            if (restartButtonLabel == null && restartButton != null)
            {
                restartButtonLabel = restartButton.GetComponentInChildren<Text>(true);
            }

            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }

            RefreshTestControlsVisibility();
        }

        private void OnEnable()
        {
            if (combatController != null)
            {
                combatController.OnPlayerHealthChanged += HandlePlayerHealthChanged;
                combatController.OnShieldChanged += HandleShieldChanged;
                combatController.OnCombatEnded += HandleCombatEnded;
                combatController.OnCombatRestarted += HandleCombatRestarted;
            }

            if (enemy != null)
            {
                enemy.OnEnemyInitialized += HandleEnemyInitialized;
                enemy.OnHealthChanged += HandleEnemyHealthChanged;
                enemy.OnAttackProgressChanged += HandleEnemyAttackProgressChanged;
                enemy.OnEnrageStateChanged += HandleEnemyEnrageChanged;
            }

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(HandleRestartClicked);
            }

            if (nextEnemyButton != null)
            {
                nextEnemyButton.onClick.AddListener(HandleNextEnemyClicked);
            }
        }

        private void OnDisable()
        {
            if (combatController != null)
            {
                combatController.OnPlayerHealthChanged -= HandlePlayerHealthChanged;
                combatController.OnShieldChanged -= HandleShieldChanged;
                combatController.OnCombatEnded -= HandleCombatEnded;
                combatController.OnCombatRestarted -= HandleCombatRestarted;
            }

            if (enemy != null)
            {
                enemy.OnEnemyInitialized -= HandleEnemyInitialized;
                enemy.OnHealthChanged -= HandleEnemyHealthChanged;
                enemy.OnAttackProgressChanged -= HandleEnemyAttackProgressChanged;
                enemy.OnEnrageStateChanged -= HandleEnemyEnrageChanged;
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(HandleRestartClicked);
            }

            if (nextEnemyButton != null)
            {
                nextEnemyButton.onClick.RemoveListener(HandleNextEnemyClicked);
            }
        }

        private void Start()
        {
            RefreshTestControlsVisibility();

            if (combatController != null)
            {
                HandlePlayerHealthChanged(combatController.CurrentPlayerHp, combatController.MaxPlayerHp);
                HandleShieldChanged(combatController.ShieldCharges);
            }

            if (enemy != null)
            {
                RefreshEnemyInfoLabel();
                HandleEnemyHealthChanged(enemy.CurrentHp, enemy.MaxHp);
                HandleEnemyAttackProgressChanged(enemy.AttackProgress);
            }
        }

        /// <summary>
        /// Hides standalone test controls (Next Enemy button) when running inside RunManager.
        /// </summary>
        public void RefreshTestControlsVisibility()
        {
            if (nextEnemyButton != null && combatController != null)
            {
                nextEnemyButton.gameObject.SetActive(!combatController.IsManagedByRun);
            }
        }

        /// <summary>
        /// Displays a custom result overlay (used by RunManager for Map Return / Run Victory / Run Defeat).
        /// </summary>
        public void ShowCustomResultOverlay(string title, bool isPositive, string buttonText, Action onAction)
        {
            _customResultAction = onAction;

            if (resultPanel != null)
            {
                resultPanel.SetActive(true);
            }

            if (resultTitleText != null)
            {
                resultTitleText.text = title;
                resultTitleText.color = isPositive ? victoryTextColor : defeatTextColor;
            }

            if (restartButtonLabel != null && !string.IsNullOrEmpty(buttonText))
            {
                restartButtonLabel.text = buttonText;
            }
        }

        public void HideResultOverlay()
        {
            _customResultAction = null;
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }
        }

        private void HandleEnemyInitialized(EnemyData data)
        {
            RefreshEnemyInfoLabel();
        }

        private void HandleEnemyEnrageChanged(bool enraged)
        {
            RefreshEnemyInfoLabel();
        }

        private void RefreshEnemyInfoLabel()
        {
            if (enemyInfoText == null || enemy == null)
            {
                return;
            }

            string label = enemy.EnemyName;
            if (enemy.FlatArmor > 0)
            {
                label += $" [Zırh: {enemy.FlatArmor}]";
            }

            if (enemy.IsEnraged)
            {
                label += " [ÖFKELİ!]";
            }

            enemyInfoText.text = label;
            enemyInfoText.color = enemy.IsEnraged ? enemyInfoEnragedColor : enemyInfoNormalColor;
        }

        private void HandlePlayerHealthChanged(int current, int max)
        {
            if (playerHpFill != null)
            {
                playerHpFill.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            }

            if (playerHpText != null)
            {
                playerHpText.text = $"HP {current}/{max}";
            }
        }

        private void HandleShieldChanged(int shieldCharges)
        {
            bool active = shieldCharges > 0;

            if (shieldCountText != null)
            {
                shieldCountText.text = $"Kalkan: {shieldCharges}";
                shieldCountText.color = active ? shieldTextActiveColor : shieldTextInactiveColor;
            }

            if (shieldInnerFill != null)
            {
                shieldInnerFill.color = active ? shieldActiveColor : shieldInactiveColor;
            }
            else if (shieldBadgeBackground != null)
            {
                shieldBadgeBackground.color = active ? shieldActiveColor : Color.white;
            }
        }

        private void HandleEnemyHealthChanged(int current, int max)
        {
            if (enemyHpFill != null)
            {
                enemyHpFill.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            }

            if (enemyHpText != null)
            {
                enemyHpText.text = $"{current} / {max}";
            }
        }

        private void HandleEnemyAttackProgressChanged(float normalizedProgress)
        {
            if (enemyAttackFill != null)
            {
                enemyAttackFill.fillAmount = Mathf.Clamp01(normalizedProgress);
            }
        }

        private void HandleCombatEnded(CombatState finalState)
        {
            // When managed by RunManager, RunManager controls the result overlay title and action button.
            if (combatController != null && combatController.IsManagedByRun)
            {
                return;
            }

            _customResultAction = null;

            if (resultPanel != null)
            {
                resultPanel.SetActive(true);
            }

            if (resultTitleText != null)
            {
                bool isVictory = finalState == CombatState.Victory;
                resultTitleText.text = isVictory ? "VICTORY" : "DEFEAT";
                resultTitleText.color = isVictory ? victoryTextColor : defeatTextColor;
            }

            if (restartButtonLabel != null)
            {
                restartButtonLabel.text = "Yeniden Başla";
            }
        }

        private void HandleCombatRestarted()
        {
            _customResultAction = null;
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }

            RefreshEnemyInfoLabel();
        }

        private void HandleRestartClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();

            if (_customResultAction != null)
            {
                Action action = _customResultAction;
                _customResultAction = null;
                action.Invoke();
                return;
            }

            combatController?.RestartCombat();
        }

        private void HandleNextEnemyClicked()
        {
            ProceduralSfxManager.PlayUiClickGlobal();
            combatController?.NextTestEnemy();
        }
    }
}
