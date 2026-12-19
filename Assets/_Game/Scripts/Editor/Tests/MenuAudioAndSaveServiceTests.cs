using NUnit.Framework;
using UnityEngine;
using DoomDriver.UI;

namespace DoomDriver.Tests.Editor
{
    public class MenuAudioAndSaveServiceTests
    {
        private float _savedMaster;
        private float _savedMusic;
        private float _savedReels;
        private bool _hadMaster;
        private bool _hadMusic;
        private bool _hadReels;

        [SetUp]
        public void SetUp()
        {
            _hadMaster = PlayerPrefs.HasKey(MenuAudioAndSaveService.KeyMasterVolume);
            _hadMusic = PlayerPrefs.HasKey(MenuAudioAndSaveService.KeyMusicVolume);
            _hadReels = PlayerPrefs.HasKey(MenuAudioAndSaveService.KeyReelsVolume);

            _savedMaster = PlayerPrefs.GetFloat(MenuAudioAndSaveService.KeyMasterVolume, 1f);
            _savedMusic = PlayerPrefs.GetFloat(MenuAudioAndSaveService.KeyMusicVolume, 0.75f);
            _savedReels = PlayerPrefs.GetFloat(MenuAudioAndSaveService.KeyReelsVolume, 1f);
        }

        [TearDown]
        public void TearDown()
        {
            RestoreKey(MenuAudioAndSaveService.KeyMasterVolume, _hadMaster, _savedMaster);
            RestoreKey(MenuAudioAndSaveService.KeyMusicVolume, _hadMusic, _savedMusic);
            RestoreKey(MenuAudioAndSaveService.KeyReelsVolume, _hadReels, _savedReels);
            PlayerPrefs.Save();
        }

        private static void RestoreKey(string key, bool existed, float value)
        {
            if (existed)
                PlayerPrefs.SetFloat(key, value);
            else
                PlayerPrefs.DeleteKey(key);
        }

        [Test]
        public void FormatCareerBadge_NoSave_ReturnsPrompt()
        {
            var snapshot = new MenuSaveSnapshot(false, 1, 50f, 1, 0);
            Assert.AreEqual("NO ACTIVE SHIFT  •  START A NEW CAREER", snapshot.FormatCareerBadge());
        }

        [Test]
        public void FormatCareerBadge_PositiveBalance_FormatsDayEuroAndBest()
        {
            var snapshot = new MenuSaveSnapshot(true, 4, 128.5f, 7, 15);
            Assert.AreEqual("DAY 4  •  €128.50  •  BEST: DAY 7", snapshot.FormatCareerBadge());
        }

        [Test]
        public void FormatCareerBadge_NegativeBalance_FormatsMinusBeforeEuro()
        {
            var snapshot = new MenuSaveSnapshot(true, 2, -42.25f, 2, 3);
            Assert.AreEqual("DAY 2  •  -€42.25  •  BEST: DAY 2", snapshot.FormatCareerBadge());
        }

        [Test]
        public void SnapshotConstructor_ClampsInvalidDayAndBestDay()
        {
            var snapshot = new MenuSaveSnapshot(true, 0, 10f, -5, -3);
            Assert.AreEqual(1, snapshot.CurrentDay);
            Assert.AreEqual(1, snapshot.BestDayReached);
            Assert.AreEqual(0, snapshot.CareerDeliveries);
        }

        [Test]
        public void VolumeDefaults_WhenKeysMissing_ReturnExpectedDefaults()
        {
            PlayerPrefs.DeleteKey(MenuAudioAndSaveService.KeyMasterVolume);
            PlayerPrefs.DeleteKey(MenuAudioAndSaveService.KeyMusicVolume);
            PlayerPrefs.DeleteKey(MenuAudioAndSaveService.KeyReelsVolume);

            Assert.AreEqual(1f, MenuAudioAndSaveService.MasterVolume, 0.0001f);
            Assert.AreEqual(0.75f, MenuAudioAndSaveService.MusicVolume, 0.0001f);
            Assert.AreEqual(1f, MenuAudioAndSaveService.ReelsVolume, 0.0001f);
        }

        [Test]
        public void VolumeSetters_ClampOutOfRangeValues()
        {
            MenuAudioAndSaveService.MasterVolume = 2.5f;
            MenuAudioAndSaveService.MusicVolume = -0.4f;
            MenuAudioAndSaveService.ReelsVolume = 0.6f;

            Assert.AreEqual(1f, MenuAudioAndSaveService.MasterVolume, 0.0001f);
            Assert.AreEqual(0f, MenuAudioAndSaveService.MusicVolume, 0.0001f);
            Assert.AreEqual(0.6f, MenuAudioAndSaveService.ReelsVolume, 0.0001f);
        }
    }
}
