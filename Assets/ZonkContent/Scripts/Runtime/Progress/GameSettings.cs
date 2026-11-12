using System;
using Base.Services.Saves;

namespace Zonk.Progress
{
    /// <summary>Настройки игрока: звук, музыка, скорость анимаций, выбранный язык.</summary>
    public interface IGameSettings
    {
        bool Sound { get; set; }
        bool Music { get; set; }

        /// <summary>Громкость звуков 0…1 (ползунок). 0 — звуки выключены (Sound = false).</summary>
        float SoundVolume { get; set; }

        /// <summary>Громкость музыки 0…1 (ползунок). 0 — музыка выключена (Music = false).</summary>
        float MusicVolume { get; set; }

        /// <summary>Где проходят партии кампании: боссы у себя, все у нас или все у них.</summary>
        CampaignVenue CampaignVenue { get; set; }

        /// <summary>Множитель скорости анимаций: 1 или 2.</summary>
        int Speed { get; set; }

        /// <summary>Вибрация телефона. Где её нет (браузер), настройка не показывается.</summary>
        bool Vibration { get; set; }

        /// <summary>Подсказка лучшего хода (если взят талант BestMoveHint).</summary>
        bool BestMoveHint { get; set; }

        /// <summary>Язык, выбранный игроком. Пусто — язык площадки (определяется при запуске).</summary>
        string Language { get; set; }

        event Action Changed;
    }

    public sealed class GameSettings : IGameSettings
    {
        private readonly ISaveStore _saves;

        public GameSettings(ISaveStore saves)
        {
            _saves = saves;
        }

        public event Action Changed;

        private SettingsSave Data => _saves.Get<SettingsSave>(SaveKeys.Settings);

        public bool Sound
        {
            get => Data.Sound;
            set
            {
                Data.Sound = value;
                if (value && Data.SoundVolume <= Silent)
                    Data.SoundVolume = 1f;
                Saved();
            }
        }

        public bool Music
        {
            get => Data.Music;
            set
            {
                Data.Music = value;
                if (value && Data.MusicVolume <= Silent)
                    Data.MusicVolume = 1f;
                Saved();
            }
        }

        public float SoundVolume
        {
            get => Data.Sound ? Clamp(Data.SoundVolume) : 0f;
            set
            {
                Data.SoundVolume = Clamp(value);
                Data.Sound = Data.SoundVolume > Silent;
                Saved();
            }
        }

        public float MusicVolume
        {
            get => Data.Music ? Clamp(Data.MusicVolume) : 0f;
            set
            {
                Data.MusicVolume = Clamp(value);
                Data.Music = Data.MusicVolume > Silent;
                Saved();
            }
        }

        /// <summary>Ниже — тишина (ползунок у самого края).</summary>
        private const float Silent = 0.001f;

        private static float Clamp(float value) => value < 0f ? 0f : value > 1f ? 1f : value;

        public CampaignVenue CampaignVenue
        {
            get => Data.CampaignVenue >= 0 && Data.CampaignVenue < CampaignVenues.Count
                ? (CampaignVenue)Data.CampaignVenue
                : CampaignVenue.BossesAtHome;
            set
            {
                Data.CampaignVenue = (int)value;
                Saved();
            }
        }

        public int Speed
        {
            get => Data.Speed < 1 ? 1 : Data.Speed;
            set
            {
                Data.Speed = value < 1 ? 1 : value > 3 ? 3 : value;
                Saved();
            }
        }

        public bool Vibration
        {
            get => Data.Vibration;
            set
            {
                Data.Vibration = value;
                Saved();
            }
        }

        public bool BestMoveHint
        {
            get => Data.BestMoveHint;
            set
            {
                Data.BestMoveHint = value;
                Saved();
            }
        }

        public string Language
        {
            get => Data.Language;
            set
            {
                Data.Language = value;
                Saved();
            }
        }

        private void Saved()
        {
            _saves.RequestSave();
            Changed?.Invoke();
        }
    }
}
