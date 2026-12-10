using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Carcassonne.Editor
{
    // Створює або оновлює описи плиток за спрайтами проєкту.
    public static class TileDataImporter
    {
        private const string PlayingFolder = "Assets/Tiles/Playing";
        private const string StartingFolder = "Assets/Tiles/Starting";
        private const string OutputFolder = "Assets/Data/Tiles";

        [MenuItem("Carcassonne/Import Tiles")]
        public static void ImportTiles()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data"))
                AssetDatabase.CreateFolder("Assets", "Data");

            if (!AssetDatabase.IsValidFolder(OutputFolder))
                AssetDatabase.CreateFolder("Assets/Data", "Tiles");

            var guids = AssetDatabase.FindAssets(string.Empty, new[] { PlayingFolder, StartingFolder });
            int imported = 0;

            foreach (var guid in guids)
            {
                string sourcePath = AssetDatabase.GUIDToAssetPath(guid);
                if (sourcePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && ImportTile(sourcePath))
                    imported++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Імпортовано описів плиток: {imported}.");
        }

        private static bool ImportTile(string sourcePath)
        {
            string name = Path.GetFileNameWithoutExtension(sourcePath);
            if (!TryReadEdges(name, out var edges))
            {
                Debug.LogWarning($"Очікується суфікс з чотирма гранями плитки: {sourcePath}.");
                return false;
            }

            var sprites = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<Sprite>().ToArray();
            if (sprites.Length != 1)
            {
                Debug.LogWarning($"Очікується один Sprite у файлі {sourcePath}.");
                return false;
            }

            string assetPath = $"{OutputFolder}/{name}.asset";
            var existing = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (existing != null && !(existing is TileData))
            {
                Debug.LogWarning($"Шлях зайнятий іншим типом асета: {assetPath}.");
                return false;
            }

            var tile = existing as TileData;
            bool isNew = tile == null;
            if (isNew)
                tile = ScriptableObject.CreateInstance<TileData>();

            // Під час повторного імпорту зберігаємо кількість, набір та внутрішні сегменти.
            using var serialized = new SerializedObject(tile);
            serialized.FindProperty("_sprite").objectReferenceValue = sprites[0];
            serialized.FindProperty("_north").intValue = (int)edges[(int)TileSide.North];
            serialized.FindProperty("_east").intValue = (int)edges[(int)TileSide.East];
            serialized.FindProperty("_south").intValue = (int)edges[(int)TileSide.South];
            serialized.FindProperty("_west").intValue = (int)edges[(int)TileSide.West];

            if (isNew)
            {
                bool isRiver = Array.IndexOf(edges, EdgeType.River) >= 0;
                serialized.FindProperty("_set").intValue = (int)(isRiver ? TileSet.River : TileSet.Base);

                // Відомо, що стартові й річкові плитки мають по одній копії.
                if (sourcePath.StartsWith(StartingFolder + "/", StringComparison.Ordinal))
                    serialized.FindProperty("_count").intValue = 1;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (isNew)
                AssetDatabase.CreateAsset(tile, assetPath);

            return true;
        }

        // Із назви читаємо лише чотири типи граней у порядку від півночі до заходу.
        private static bool TryReadEdges(string name, out EdgeType[] edges)
        {
            edges = new EdgeType[4];
            int separator = name.LastIndexOf('_');
            if (separator < 0)
                return false;

            string[] codes = name.Substring(separator + 1).Split('-');
            if (codes.Length != edges.Length)
                return false;

            for (int i = 0; i < codes.Length; i++)
            {
                switch (codes[i])
                {
                    case "f": edges[i] = EdgeType.Field; break;
                    case "p": edges[i] = EdgeType.Path; break;
                    case "c": edges[i] = EdgeType.City; break;
                    case "r": edges[i] = EdgeType.River; break;
                    default: return false;
                }
            }

            return true;
        }
    }
}