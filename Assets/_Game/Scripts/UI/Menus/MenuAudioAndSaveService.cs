using System;
using System.Globalization;
using UnityEngine;

namespace DoomDriver.UI
{
    /// <summary>
    /// Immutable snapshot of saved career progress read from PlayerPrefs for the Main Menu.
    /// </summary>
    public readonly struct MenuSaveSnapshot
    {
        public readonly bool HasSave;
        public readonly int CurrentDay;
        public readonly float WalletBalance;
        public readonly int BestDayReached;
        public readonly int CareerDeliveries;

        public MenuSaveSnapshot(bool hasSave, int currentDay, float walletBalance, int bestDayReached, int careerDeliveries)
        {
            HasSave = hasSave;
            CurrentDay = Math.Max(1, currentDay);
            WalletBalance = walletBalance;
            BestDayReached = Math.Max(CurrentDay, bestDayReached);
            CareerDeliveries = Math.Max(0, careerDeliveries);
        }

        public string FormatWallet()
        {
            return WalletBalance < 0f
                ? $"-€{Math.Abs(WalletBalance).ToString("F2", CultureInfo.InvariantCulture)}"
                : $"€{WalletBalance.ToString("F2", CultureInfo.InvariantCulture)}";
        }

        public string FormatCareerBadge()
        {
            if (!HasSave) return "NO ACTIVE SHIFT  •  START A NEW CAREER";

            return $"DAY {CurrentDay}  •  {FormatWallet()}  •  BEST: DAY {BestDayReached}";
        }
    }

    /// <summary>
    /// Pure C# & PlayerPrefs helper for Main Menu career snapshots, save resets (preserving audio settings),
    /// and persistent audio volume settings.
    /// </summary>
    public static class MenuAudioAndSaveService
    {
        public const string KeyMasterVolume = "DoomDriver_MasterVolume";
        public const string KeyMusicVolume = "DoomDriver_MusicVolume";
        public const string KeyReelsVolume = "DoomDriver_ReelsVolume";

        private const string KeyCurrentDay = "DoomDriver_CurrentDay";
        private const string KeyDeliveriesToday = "DoomDriver_DeliveriesToday";
        private const string KeyDailyQuota = "DoomDriver_DailyQuota";
        private const string KeyCareerDeliveries = "DoomDriver_CareerDeliveries";
        private const string KeyRunDeliveries = "DoomDriver_RunDeliveries";
        private const string KeyBestDayReached = "DoomDriver_BestDayReached";
        private const string KeyShiftEarnings = "DoomDriver_ShiftEarnings";
        private const string KeyIsShiftActive = "DoomDriver_IsShiftActive";
        private const string KeyPlayerBalance = "PlayerBalance";
        private const string KeyBillsData = "DoomDriver_BillsData";
        private const string KeyLastGeneratedDay = "DoomDriver_LastGeneratedDay";

        public static float MasterVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVolume, 1f));
            set { PlayerPrefs.SetFloat(KeyMasterVolume, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static float MusicVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVolume, 0.75f));
            set { PlayerPrefs.SetFloat(KeyMusicVolume, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static float ReelsVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyReelsVolume, 1f));
            set { PlayerPrefs.SetFloat(KeyReelsVolume, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static MenuSaveSnapshot LoadSaveSnapshot()
        {
            bool hasSave = PlayerPrefs.HasKey(KeyCurrentDay) || PlayerPrefs.HasKey(KeyPlayerBalance);
            if (!hasSave)
            {
                return new MenuSaveSnapshot(false, 1, 50f, 1, 0);
            }

            int day = PlayerPrefs.GetInt(KeyCurrentDay, 1);
            float balance = PlayerPrefs.GetFloat(KeyPlayerBalance, 50f);
            int bestDay = PlayerPrefs.GetInt(KeyBestDayReached, day);
            int careerDeliveries = PlayerPrefs.GetInt(KeyCareerDeliveries, 0);

            return new MenuSaveSnapshot(true, day, balance, bestDay, careerDeliveries);
        }

        /// <summary>
        /// Clears all gameplay/career save keys while preserving the player's audio volume settings.
        /// </summary>
        public static void ResetCareerSavePreservingSettings()
        {
            float master = MasterVolume;
            float music = MusicVolume;
            float reels = ReelsVolume;

            PlayerPrefs.DeleteKey(KeyCurrentDay);
            PlayerPrefs.DeleteKey(KeyDeliveriesToday);
            PlayerPrefs.DeleteKey(KeyDailyQuota);
            PlayerPrefs.DeleteKey(KeyCareerDeliveries);
            PlayerPrefs.DeleteKey(KeyRunDeliveries);
            PlayerPrefs.DeleteKey(KeyBestDayReached);
            PlayerPrefs.DeleteKey(KeyShiftEarnings);
            PlayerPrefs.DeleteKey(KeyIsShiftActive);
            PlayerPrefs.DeleteKey(KeyPlayerBalance);
            PlayerPrefs.DeleteKey(KeyBillsData);
            PlayerPrefs.DeleteKey(KeyLastGeneratedDay);
            PlayerPrefs.DeleteAll();

            PlayerPrefs.SetFloat(KeyMasterVolume, master);
            PlayerPrefs.SetFloat(KeyMusicVolume, music);
            PlayerPrefs.SetFloat(KeyReelsVolume, reels);
            PlayerPrefs.Save();
        }
    }
}
