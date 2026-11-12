using System;
using System.Collections.Generic;
using UnityEngine;
using Zonk.Core.Ai;
using Zonk.Core.Modifiers;
using Zonk.Presentation;

namespace Zonk.Configs
{
    /// <summary>Что именно даёт предмет косметики.</summary>
    [Serializable]
    public abstract class CosmeticPayload
    {
    }

    /// <summary>
    /// Своя модель: префаб ставится в якорь вместо текущего. Префаб грузится по требованию (Addressables, поле Asset):
    /// в памяти только то, что стоит на столе. Prefab — старая прямая ссылка: такой префаб грузится вместе со всем
    /// контентом при запуске; генератор переносит её в Asset сам.
    /// </summary>
    [Serializable]
    public sealed class PrefabPayload : CosmeticPayload
    {
        [Tooltip("Префаб, загружается по требованию (Addressables)")]
        public UnityEngine.AddressableAssets.AssetReferenceGameObject Asset;

        [Tooltip("Старый способ: прямая ссылка, грузится при запуске со всем контентом. Генератор переносит её в Asset")]
        public GameObject Prefab;

        /// <summary>Есть ссылка Addressables.</summary>
        public bool HasAsset => Asset != null && Asset.RuntimeKeyIsValid();

        /// <summary>Есть что показать: ссылка Addressables или прямая ссылка.</summary>
        public bool HasModel => HasAsset || Prefab != null;

        [Tooltip("Освещение и атмосфера сцены с этим предметом (для локаций; у слота должно быть DrivesLighting). Пусто — GameConfig.DefaultLighting")]
        public LightingProfileConfig Lighting;

        [Tooltip("Фоновая музыка локации (Addressables: грузится с локацией, в памяти один трек). Пусто — тишина")]
        public UnityEngine.AddressableAssets.AssetReferenceT<AudioClip> Music;

        [Tooltip("Громкость трека: выравнивает треки разных паков между собой (общая громкость — SoundConfig.MusicVolume)")]
        [Range(0f, 1f)] public float MusicVolume = 1f;

        /// <summary>Есть ссылка на трек.</summary>
        public bool HasMusic => Music != null && Music.RuntimeKeyIsValid();

        [Tooltip("Фон окружения локации: тихая петля (очаг, волны, птицы), грузится с локацией. Пусто — без фона")]
        public UnityEngine.AddressableAssets.AssetReferenceT<AudioClip> Ambience;

        [Tooltip("Громкость фона этой локации (общая — SoundConfig.AmbienceVolume)")]
        [Range(0f, 1f)] public float AmbienceVolume = 1f;

        /// <summary>Есть ссылка на фон окружения.</summary>
        public bool HasAmbience => Ambience != null && Ambience.RuntimeKeyIsValid();
    }

    /// <summary>Только материал (текстура, цвет) на базовой модели слота.</summary>
    [Serializable]
    public sealed class MaterialPayload : CosmeticPayload
    {
        public Material Material;
    }

    /// <summary>Меш и материал. Для костей: меш пустой = базовая модель кости.</summary>
    [Serializable]
    public sealed class MeshMaterialPayload : CosmeticPayload
    {
        public Mesh Mesh;
        public Material Material;
    }

    /// <summary>Стиль броска: как рука трясёт стакан и высыпает кости. Только внешний вид, на грани не влияет.</summary>
    [Serializable]
    public sealed class RollStylePayload : CosmeticPayload
    {
        public RollStyleConfig Style;
    }

    /// <summary>Картинка интерфейса: аватар игрока, рамка вокруг аватара. В сцене стола ничего не меняет.</summary>
    [Serializable]
    public sealed class SpritePayload : CosmeticPayload
    {
        public Sprite Sprite;
    }

    /// <summary>«Ничего»: якорь слота пуст (без часов, без перчатки). Обычно — предмет слота по умолчанию.</summary>
    [Serializable]
    public sealed class EmptyPayload : CosmeticPayload
    {
    }
}
