using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Base.Platform;
using Base.Services.Saves;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Zonk.Configs;
using Zonk.Progress;

namespace Zonk.Tests
{
    /// <summary>
    /// Сторож обновлений: сохранение каждого выпуска (Tests/Saves/save_&lt;версия&gt;.json, снимает SaveFixtureExporter)
    /// читается текущим кодом без потерь, а все ID контента выпуска (content_ids_&lt;версия&gt;.txt) на месте.
    /// Упал — значит обновление сотрёт игрокам прогресс: вернуть поле или ID, или написать ISaveMigration
    /// (тогда раздел сверяется только по разделам без миграции). Старые снимки не удалять.
    /// </summary>
    public sealed class SaveCompatibilityTests
    {
        private const string Folder = "Assets/ZonkContent/Scripts/Tests/Saves";

        /// <summary>Все разделы сохранения и их классы. Новый раздел — строка сюда.</summary>
        private static readonly (string Key, Type Type)[] Sections =
        {
            (SaveKeys.Wallet, typeof(WalletSave)),
            (SaveKeys.Inventory, typeof(InventorySave)),
            (SaveKeys.Loadout, typeof(LoadoutSave)),
            (SaveKeys.Campaign, typeof(CampaignSave)),
            (SaveKeys.Settings, typeof(SettingsSave)),
            (SaveKeys.HotSeat, typeof(HotSeatSave)),
            (SaveKeys.Quests, typeof(QuestSave)),
            (SaveKeys.Mastery, typeof(MasterySave)),
            (SaveKeys.AdBonus, typeof(AdBonusSave)),
            (SaveKeys.Stats, typeof(StatsSave)),
            (SaveKeys.Tutorial, typeof(TutorialSave)),
            (SaveKeys.Analytics, typeof(AnalyticsSave)),
            (SaveKeys.EndlessRun, typeof(EndlessRunSave)),
            (SaveKeys.Tower, typeof(TowerSave)),
            (SaveKeys.PlayerLevel, typeof(PlayerLevelSave)),
            (SaveKeys.Records, typeof(RecordsSave)),
            (SaveKeys.Chest, typeof(ChestSave)),
            (SaveKeys.Season, typeof(SeasonSave)),
            (SaveKeys.Achievements, typeof(AchievementsSave)),
            (SaveKeys.Talents, typeof(TalentsSave)),
        };

        private static IEnumerable<string> SaveFixtures()
        {
            return Directory.Exists(Folder) ? Directory.GetFiles(Folder, "save_*.json") : Enumerable.Empty<string>();
        }

        private static IEnumerable<string> IdFixtures()
        {
            return Directory.Exists(Folder) ? Directory.GetFiles(Folder, "content_ids_*.txt") : Enumerable.Empty<string>();
        }

        [Test]
        public void EverySaveKeyIsListed()
        {
            var listed = new HashSet<string>(Sections.Select(s => s.Key));
            var keys = typeof(SaveKeys).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue());
            foreach (var key in keys)
                Assert.IsTrue(listed.Contains(key), $"Раздел '{key}' не внесён в SaveCompatibilityTests.Sections");
        }

        [Test]
        public void ReleaseFixturesExist()
        {
            Assert.IsNotEmpty(SaveFixtures(), "Нет снимка сохранения выпуска: Zonk/Saves/Export Release Fixture");
            Assert.IsNotEmpty(IdFixtures(), "Нет списка ID выпуска: Zonk/Saves/Export Release Fixture");
        }

        [Test]
        public void ReleasedContentIdsStillExist()
        {
            var guid = AssetDatabase.FindAssets("t:" + nameof(ContentDatabase)).FirstOrDefault();
            Assert.IsNotNull(guid, "ContentDatabase не найден");
            var database = AssetDatabase.LoadAssetAtPath<ContentDatabase>(AssetDatabase.GUIDToAssetPath(guid));
            var ids = new HashSet<string>(database.Items.Where(i => i != null).Select(i => i.Id));

            foreach (var file in IdFixtures())
            {
                var missing = File.ReadAllLines(file).Where(l => l.Length > 0 && !ids.Contains(l)).ToList();
                Assert.IsEmpty(missing, $"{Path.GetFileName(file)}: ID выпуска пропали (у игроков пропадут вещи): {string.Join(", ", missing)}");
            }
        }

        [UnityTest]
        public IEnumerator ReleasedSavesLoadWithoutLoss() => UniTask.ToCoroutine(async () =>
        {
            foreach (var file in SaveFixtures())
            {
                var json = File.ReadAllText(file);
                var store = new SaveStore(new FixedCloud(json), Migrations());
                await store.LoadAsync(CancellationToken.None);

                var envelope = JsonUtility.FromJson<Envelope>(json);
                Assert.IsNotNull(envelope?.sections, $"{Path.GetFileName(file)}: не конверт сохранения");

                foreach (var (key, type) in Sections)
                {
                    var old = envelope.sections.FirstOrDefault(s => s.key == key);
                    if (old == null || string.IsNullOrEmpty(old.json))
                        continue;

                    var section = typeof(SaveStore).GetMethod(nameof(SaveStore.Get)).MakeGenericMethod(type).Invoke(store, new object[] { key });
                    var now = Flatten(JsonUtility.ToJson(section));

                    // Раздел с миграцией сверяет сама миграция (её тест); без миграции каждое старое поле обязано остаться.
                    if (Math.Max(old.version, 1) < store.GetVersion(key))
                        continue;

                    foreach (var pair in Flatten(old.json))
                    {
                        Assert.IsTrue(now.TryGetValue(pair.Key, out var value),
                            $"{Path.GetFileName(file)}: в разделе '{key}' пропало поле '{pair.Key}' — переименовано или удалено без ISaveMigration");
                        Assert.AreEqual(pair.Value, value,
                            $"{Path.GetFileName(file)}: в разделе '{key}' поле '{pair.Key}' прочиталось иначе");
                    }
                }
            }
        });

        private static List<ISaveMigration> Migrations()
        {
            // Те же миграции, что биндит ZonkInstaller: все классы игры с ISaveMigration и пустым конструктором.
            return typeof(SaveKeys).Assembly.GetTypes()
                .Where(t => typeof(ISaveMigration).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
                .Select(t => (ISaveMigration)Activator.CreateInstance(t))
                .ToList();
        }

        // ---------- JSON: плоский список «путь → значение» ----------

        private static Dictionary<string, string> Flatten(string json)
        {
            var result = new Dictionary<string, string>();
            var i = 0;
            ReadValue(json, ref i, string.Empty, result);
            return result;
        }

        private static void ReadValue(string s, ref int i, string path, Dictionary<string, string> output)
        {
            SkipSpaces(s, ref i);
            var c = s[i];
            if (c == '{')
            {
                i++;
                SkipSpaces(s, ref i);
                if (s[i] == '}')
                {
                    i++;
                    return;
                }

                while (true)
                {
                    SkipSpaces(s, ref i);
                    var name = ReadString(s, ref i);
                    SkipSpaces(s, ref i);
                    i++; // ':'
                    ReadValue(s, ref i, path.Length == 0 ? name : path + "." + name, output);
                    SkipSpaces(s, ref i);
                    if (s[i++] == '}')
                        return;
                }
            }

            if (c == '[')
            {
                i++;
                SkipSpaces(s, ref i);
                var index = 0;
                if (s[i] == ']')
                {
                    i++;
                    return;
                }

                while (true)
                {
                    ReadValue(s, ref i, path + "[" + index++ + "]", output);
                    SkipSpaces(s, ref i);
                    if (s[i++] == ']')
                        return;
                }
            }

            if (c == '"')
            {
                output[path] = ReadString(s, ref i);
                return;
            }

            var start = i;
            while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ']' && !char.IsWhiteSpace(s[i]))
                i++;
            output[path] = s.Substring(start, i - start);
        }

        private static string ReadString(string s, ref int i)
        {
            var builder = new StringBuilder();
            i++; // открывающая кавычка
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    builder.Append(s[i]);
                    i++;
                }

                builder.Append(s[i]);
                i++;
            }

            i++;
            return builder.ToString();
        }

        private static void SkipSpaces(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i]))
                i++;
        }

        [Serializable]
        private sealed class Envelope
        {
            public List<Section> sections;
        }

        [Serializable]
        private sealed class Section
        {
            public string key;
            public int version;
            public string json;
        }

        private sealed class FixedCloud : ICloudSaveService
        {
            private readonly string _json;

            public FixedCloud(string json)
            {
                _json = json;
            }

            public bool IsAvailable => true;

            public UniTask SaveAsync(string json, CancellationToken cancellationToken = default) => UniTask.CompletedTask;

            public UniTask<string> LoadAsync(CancellationToken cancellationToken = default) => UniTask.FromResult(_json);
        }
    }
}
