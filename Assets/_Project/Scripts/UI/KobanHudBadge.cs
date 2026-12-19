using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Displays the active run's Koban (Gold) balance in Map and Combat top HUD bars,
    /// automatically updating via RunManager.OnKobanChanged.
    /// </summary>
    public class KobanHudBadge : MonoBehaviour
    {
        [SerializeField] private RunManager runManager;
        [SerializeField] private Text amountText;

        private void Awake()
        {
            if (runManager == null)
            {
                runManager = FindFirstObjectByType<RunManager>(FindObjectsInactive.Include);
            }

            if (amountText == null)
            {
                amountText = GetComponentInChildren<Text>(true);
            }
        }

        private void OnEnable()
        {
            if (runManager == null)
            {
                runManager = FindFirstObjectByType<RunManager>(FindObjectsInactive.Include);
            }

            if (runManager != null)
            {
                runManager.OnKobanChanged += HandleKobanChanged;
                HandleKobanChanged(runManager.Koban);
            }
        }

        private void OnDisable()
        {
            if (runManager != null)
            {
                runManager.OnKobanChanged -= HandleKobanChanged;
            }
        }

        private void HandleKobanChanged(int koban)
        {
            if (amountText != null)
            {
                amountText.text = koban.ToString();
            }
        }
    }
}
