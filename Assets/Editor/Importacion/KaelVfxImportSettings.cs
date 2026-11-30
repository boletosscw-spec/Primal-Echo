using UnityEditor;
using UnityEngine;

// Importa las hojas de efectos de Kael y del Centinela Rex como pixel art nítido (sin compresión ni suavizado).
public sealed class KaelVfxImportSettings : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.StartsWith("Assets/Resources/Kael/Efectos/")
            && !path.StartsWith("Assets/Resources/Jefes/Centinela_Rex/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
    }
}
