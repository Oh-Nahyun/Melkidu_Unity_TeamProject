using System;
using UnityEditor;
using UnityEngine;

// Assets/Resources/Cursor 폴더에 넣은 그림을 커서용 설정으로 들여온다 (MenuCursor가 쓴다).
// Texture Type을 Cursor로 두어야 Cursor.SetCursor가 하드웨어 커서로 그린다.
public class CursorTextureImporter : AssetPostprocessor
{
    private const string CursorFolder = "Assets/Resources/Cursor/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(CursorFolder, StringComparison.Ordinal))
            return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Cursor;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
    }
}
