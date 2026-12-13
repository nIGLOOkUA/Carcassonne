using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Carcassonne.Editor {
    // Відтворює асети з каталогу проєкту й під'єднує їх до наявних спрайтів.
    public static class CarcassonneDeckGenerator {
        private const string CatalogPath = "Assets/Scripts/Editor/DeckCatalog.json";
        private const string OutputFolder = "Assets/Resources/Tiles";
        private const int BaseTileCount = 72;
        private const int RiverTileCount = 12;

        [Serializable]
        private class Catalog {
            public TileEntry[] Tiles = new TileEntry[0];
        }

        // Назви полів збігаються з TileData, щоб JsonUtility читав ті самі описи.
        [Serializable]
        private class TileEntry {
            public string Name = "";
            public string Guid = "";
            public TileSet _set;
            public int _count;
            public EdgeType _north;
            public EdgeType _east;
            public EdgeType _south;
            public EdgeType _west;
            public FeatureSegment[] _segments = new FeatureSegment[0];
        }

        [MenuItem("Carcassonne/Згенерувати колоду")]
        public static void Generate() {
            TextAsset source = AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath);
            if (source == null) throw new InvalidOperationException($"Каталог плиток відсутній: {CatalogPath}.");
            Catalog catalog = JsonUtility.FromJson<Catalog>(source.text);
            var changes = new List<(string Path, string Guid, TileData Existing, TileData Data)>();
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                // Спочатку перевіряємо весь каталог, спрайти й шляхи майбутніх асетів
                foreach (TileEntry entry in catalog.Tiles) {
                    if (string.IsNullOrWhiteSpace(entry.Name) || names.Contains(entry.Name) ||
                        entry.Name.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_' && ch != '-'))
                        throw new InvalidOperationException($"Некоректне або повторене ім’я плитки: {entry.Name}.");
                    names.Add(entry.Name);

                    if (entry._count < 1 || entry._segments.Length == 0 || (entry._set != TileSet.Base && entry._set != TileSet.River))
                        throw new InvalidOperationException($"Неповний опис плитки {entry.Name}.");
                    Guid parsedGuid;
                    if (!Guid.TryParseExact(entry.Guid, "N", out parsedGuid) || guids.Contains(entry.Guid))
                        throw new InvalidOperationException($"Некоректний або повторений GUID плитки {entry.Name}.");
                    guids.Add(entry.Guid);

                    string folder = "Playing";
                    if (entry._set == TileSet.River || entry.Name.StartsWith("starting_", StringComparison.Ordinal)) folder = "Starting";
                    string spritePath = $"Assets/Sprites/Tiles/{folder}/{entry.Name}.png";
                    Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(spritePath).OfType<Sprite>().ToArray();
                    if (sprites.Length != 1) throw new InvalidOperationException($"Очікується один Sprite у файлі {spritePath}.");
                    string path = $"{OutputFolder}/{entry.Name}.asset";
                    UnityEngine.Object existing = AssetDatabase.LoadMainAssetAtPath(path);
                    if (existing != null && !(existing is TileData)) throw new InvalidOperationException($"Шлях зайнятий іншим типом асета: {path}.");
                    string guidOwner = AssetDatabase.GUIDToAssetPath(entry.Guid);
                    if (existing == null && !string.IsNullOrEmpty(guidOwner) && guidOwner != path)
                        throw new InvalidOperationException($"GUID плитки {entry.Name} використовується в {guidOwner}.");
                    TileData data = ScriptableObject.CreateInstance<TileData>();
                    changes.Add((path, entry.Guid, existing as TileData, data));
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(entry), data);
                    data.name = entry.Name;
                    using (SerializedObject serialized = new SerializedObject(data)) {
                        serialized.FindProperty("_sprite").objectReferenceValue = sprites[0];
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                int baseCount = changes.Where(change => change.Data.Set == TileSet.Base).Sum(change => change.Data.Count);
                int riverCount = changes.Where(change => change.Data.Set == TileSet.River).Sum(change => change.Data.Count);
                if (baseCount != BaseTileCount || riverCount != RiverTileCount)
                    throw new InvalidOperationException($"Неправильний розмір колоди. База: {baseCount}/{BaseTileCount}, річка: {riverCount}/{RiverTileCount}.");
                int gardens = changes.Where(change => change.Data.Segments.Any(segment => segment.Type == FeatureType.Garden))
                    .Sum(change => change.Data.Count);
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Resources", "Tiles");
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
                Debug.Log($"Колода готова: {baseCount} базових плиток і {riverCount} плиток річки.");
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
                if (AssetDatabase.AssetPathToGUID(path) != guid) throw new InvalidOperationException($"Не вдалося відновити GUID асета {path}.");
            }
        }
    }
}
