using System;
using UnityEngine;

namespace RoadTrip.Core
{
    /// <summary>
    /// Tracks the player's cash balance (in Deutsche Marks / DM, matching Jalopy's Eastern Bloc era)
    /// and recent transaction toast notifications for the HUD.
    /// </summary>
    public sealed class PlayerEconomy : MonoBehaviour
    {
        public static PlayerEconomy Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [SerializeField] private int startingBalanceDm = 150;
        [SerializeField] private string currencySymbol = "DM";

        private int _balance;
        private string _lastNotification = string.Empty;
        private float _lastNotificationTime = -100f;
        private bool _lastNotificationPositive = true;

        public int Balance => _balance;
        public string CurrencySymbol => currencySymbol;
        public string LastNotification => _lastNotification;
        public float LastNotificationTime => _lastNotificationTime;
        public bool LastNotificationPositive => _lastNotificationPositive;

        public event Action<int, int, string> BalanceChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _balance = Mathf.Max(0, startingBalanceDm);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static PlayerEconomy EnsureExists()
        {
            if (Instance != null)
            {
                return Instance;
            }

            PlayerEconomy found = FindAnyObjectByType<PlayerEconomy>();
            if (found != null)
            {
                Instance = found;
                return found;
            }

            GameObject go = new GameObject("PlayerEconomy");
            Instance = go.AddComponent<PlayerEconomy>();
            return Instance;
        }

        public void AddMoney(int amount, string reason = null)
        {
            if (amount <= 0)
            {
                return;
            }

            _balance += amount;
            string msg = string.IsNullOrEmpty(reason)
                ? $"+{amount} {currencySymbol}"
                : $"+{amount} {currencySymbol} — {reason}";
            PushNotification(msg, positive: true);
            BalanceChanged?.Invoke(_balance, amount, reason ?? string.Empty);
        }

        public bool TrySpend(int amount, string reason = null)
        {
            if (amount <= 0)
            {
                return true;
            }

            if (_balance < amount)
            {
                PushNotification($"Need {amount} {currencySymbol} (have {_balance} {currencySymbol})", positive: false);
                return false;
            }

            _balance -= amount;
            string msg = string.IsNullOrEmpty(reason)
                ? $"-{amount} {currencySymbol}"
                : $"-{amount} {currencySymbol} — {reason}";
            PushNotification(msg, positive: false);
            BalanceChanged?.Invoke(_balance, -amount, reason ?? string.Empty);
            return true;
        }

        public void PushNotification(string message, bool positive = true)
        {
            _lastNotification = message ?? string.Empty;
            _lastNotificationTime = Time.unscaledTime;
            _lastNotificationPositive = positive;
        }
    }
}
