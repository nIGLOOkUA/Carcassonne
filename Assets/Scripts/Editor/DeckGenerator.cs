using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Carcassonne.Editor {
    // Відтворює асети з каталогу проєкту й під'єднує їх до наявних спрайтів.
    public static class CarcassonneDeckGenerator {
        private const string CatalogPath = "Assets/Scripts/Editor/CarcassonneDeckCatalog.json";
        private const string OutputFolder = "Assets/Data/Tiles";
        private const int BaseTileCount = 72;
        private const int RiverTileCount = 12;

        [Serializable]
        private sealed class Catalog {
            public TileEntry[] Tiles = Array.Empty<TileEntry>();
        }

        // Назви полів збігаються з TileData, щоб JsonUtility читав ті самі описи.
        [Serializable]
        private sealed class TileEntry {
            public string Name = "";
            public string Guid = "";
            public TileSet _set;
            public int _count;
            public EdgeType _north;
            public EdgeType _east;
            public EdgeType _south;
            public EdgeType _west;
            public FeatureSegment[] _segments = Array.Empty<FeatureSegment>();
        }

        [MenuItem("Carcassonne/Згенерувати колоду")]
        public static void Generate() {
            var source = AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath);
            if (source == null) throw new InvalidOperationException($"Каталог плиток відсутній: {CatalogPath}.");

            var catalog = JsonUtility.FromJson<Catalog>(source.text);
            var changes = new List<(string Path, string Guid, TileData Existing, TileData Data)>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                // Спочатку перевіряємо весь каталог, спрайти й шляхи майбутніх асетів.
                foreach (var entry in catalog.Tiles) {
                    if (string.IsNullOrWhiteSpace(entry.Name) || !names.Add(entry.Name) ||
                        entry.Name.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_' && ch != '-'))
                        throw new InvalidOperationException($"Некоректне або повторене ім’я плитки: {entry.Name}.");
                    if (entry._count < 1 || entry._segments.Length == 0 ||
                        (entry._set != TileSet.Base && entry._set != TileSet.River))
                        throw new InvalidOperationException($"Неповний опис плитки {entry.Name}.");
                    if (!Guid.TryParseExact(entry.Guid, "N", out _) || !guids.Add(entry.Guid))
                        throw new InvalidOperationException($"Некоректний або повторений GUID плитки {entry.Name}.");

                    string folder = entry._set == TileSet.River || entry.Name.StartsWith("starting_", StringComparison.Ordinal)
                        ? "Starting" : "Playing";
                    string spritePath = $"Assets/Tiles/{folder}/{entry.Name}.png";
                    var sprites = AssetDatabase.LoadAllAssetsAtPath(spritePath).OfType<Sprite>().ToArray();
                    if (sprites.Length != 1)
                        throw new InvalidOperationException($"Очікується один Sprite у файлі {spritePath}.");

                    string path = $"{OutputFolder}/{entry.Name}.asset";
                    var existing = AssetDatabase.LoadMainAssetAtPath(path);
                    if (existing != null && existing is not TileData)
                        throw new InvalidOperationException($"Шлях зайнятий іншим типом асета: {path}.");
                    string guidOwner = AssetDatabase.GUIDToAssetPath(entry.Guid);
                    if (existing == null && !string.IsNullOrEmpty(guidOwner) && guidOwner != path)
                        throw new InvalidOperationException($"GUID плитки {entry.Name} використовується в {guidOwner}.");

                    var data = ScriptableObject.CreateInstance<TileData>();
                    changes.Add((path, entry.Guid, existing as TileData, data));
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(entry), data);
                    data.name = entry.Name;
                    using var serialized = new SerializedObject(data);
                    serialized.FindProperty("_sprite").objectReferenceValue = sprites[0];
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                int baseCount = changes.Where(change => change.Data.Set == TileSet.Base).Sum(change => change.Data.Count);
                int riverCount = changes.Where(change => change.Data.Set == TileSet.River).Sum(change => change.Data.Count);
                if (baseCount != BaseTileCount || riverCount != RiverTileCount)
                    throw new InvalidOperationException($"Неправильний розмір колоди. База: {baseCount}/{BaseTileCount}, річка: {riverCount}/{RiverTileCount}.");
                int gardens = changes.Where(change => change.Data.Segments.Any(segment => segment.Type == FeatureType.Garden))
                    .Sum(change => change.Data.Count);

                if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
                if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Data", "Tiles");
                var recreated = new List<(string Path, string Guid)>();
                foreach (var (path, guid, existing, data) in changes) {
                    if (existing == null) {
                        AssetDatabase.CreateAsset(data, path);
                        recreated.Add((path, guid));
                    }
                    else if (EditorJsonUtility.ToJson(existing) != EditorJsonUtility.ToJson(data)) {
                        // Оновлення на місці зберігає GUID і посилання в сцені.
                        EditorUtility.CopySerialized(data, existing);
                        EditorUtility.SetDirty(existing);
                    }
                }

                AssetDatabase.SaveAssets();
                RestoreGuids(recreated);
                Debug.Log($"Колода готова: {baseCount} базових плиток і {riverCount} плиток річки. Із них {gardens} із садами.");
            } finally {
                foreach (var (_, _, _, data) in changes) {
                    if (data != null && !EditorUtility.IsPersistent(data)) UnityEngine.Object.DestroyImmediate(data);
                }
            }
        }

        // Після видалення асета разом із .meta повертаємо GUID, на який посилаються сцени.
        private static void RestoreGuids(List<(string Path, string Guid)> recreated) {
            if (recreated.Count == 0) return;

            foreach (var (path, guid) in recreated) {
                string currentGuid = AssetDatabase.AssetPathToGUID(path);
                if (currentGuid == guid) continue;

                string metaPath = path + ".meta";
                string metadata = File.ReadAllText(metaPath);
                File.WriteAllText(metaPath, metadata.Replace($"guid: {currentGuid}", $"guid: {guid}"));
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var (path, guid) in recreated) {
                if (AssetDatabase.AssetPathToGUID(path) != guid)
                    throw new InvalidOperationException($"Не вдалося відновити GUID асета {path}.");
            }
        }
    }
}
