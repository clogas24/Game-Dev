using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// Settings (from the main menu and the pause menu): Master / Music / SFX volume, mouse sensitivity,
    /// invert Y, fullscreen. Every change is applied and saved at once through <see cref="GameSettings"/>.
    /// </summary>
    public class SettingsPanel : UIPanel
    {
        [SerializeField] private Slider master;
        [SerializeField] private Slider music;
        [SerializeField] private Slider sfx;
        [SerializeField] private Slider sensitivity;
        [SerializeField] private Toggle invertY;
        [SerializeField] private Toggle fullscreen;
        [SerializeField] private Button back;

        [SerializeField] private TMP_Text masterValue;
        [SerializeField] private TMP_Text musicValue;
        [SerializeField] private TMP_Text sfxValue;
        [SerializeField] private TMP_Text sensitivityValue;

        /// <summary>Back was pressed (button, Esc or gamepad B).</summary>
        public event Action Closed;

        protected override void Awake()
        {
            base.Awake();
            if (master != null) master.onValueChanged.AddListener(v => { GameSettings.SetMaster(v); Refresh(); });
            if (music != null) music.onValueChanged.AddListener(v => { GameSettings.SetMusic(v); Refresh(); });
            if (sfx != null) sfx.onValueChanged.AddListener(v => { GameSettings.SetSfx(v); Refresh(); });
            if (sensitivity != null)
            {
                sensitivity.minValue = GameSettings.MinSensitivity;
                sensitivity.maxValue = GameSettings.MaxSensitivity;
                sensitivity.onValueChanged.AddListener(v => { GameSettings.SetLookSensitivity(v); Refresh(); });
            }
            if (invertY != null) invertY.onValueChanged.AddListener(GameSettings.SetInvertY);
            if (fullscreen != null) fullscreen.onValueChanged.AddListener(GameSettings.SetFullscreen);
            Bind(back, Close);
        }

        public override void Show()
        {
            GameSettings.EnsureLoaded();
            if (master != null) master.SetValueWithoutNotify(GameSettings.MasterVolume);
            if (music != null) music.SetValueWithoutNotify(GameSettings.MusicVolume);
            if (sfx != null) sfx.SetValueWithoutNotify(GameSettings.SfxVolume);
            if (sensitivity != null) sensitivity.SetValueWithoutNotify(GameSettings.LookSensitivity);
            if (invertY != null) invertY.SetIsOnWithoutNotify(GameSettings.InvertY);
            if (fullscreen != null) fullscreen.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            Refresh();
            base.Show();
        }

        public void Close()
        {
            if (!IsOpen) return;
            Hide();
            Closed?.Invoke();
        }

        private void Refresh()
        {
            if (masterValue != null) masterValue.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
            if (musicValue != null) musicValue.text = $"{Mathf.RoundToInt(GameSettings.MusicVolume * 100f)}%";
            if (sfxValue != null) sfxValue.text = $"{Mathf.RoundToInt(GameSettings.SfxVolume * 100f)}%";
            if (sensitivityValue != null) sensitivityValue.text = $"{GameSettings.LookSensitivity:0.00}x";
        }
    }
}
