using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Converts miHoYo / AssetStudio exported JSON material dumps into Unity Standard materials,
/// remaps them onto FBX models, and applies them to renderers in the open scene.
/// </summary>
public static class MiHoYoMaterialConverter
{
    private static readonly Regex ShaderNameRegex = new(
        @"""m_Shader""[\s\S]*?""Name""\s*:\s*""([^""]+)""",
        RegexOptions.Compiled);

    private static readonly Regex TextureSlotRegex = new(
        @"""(_\w+)""\s*:\s*\{\s*""m_Texture""\s*:\s*\{[^}]*""Name""\s*:\s*""([^""]*)""",
        RegexOptions.Compiled);

    [MenuItem("BlackSoul/Convert JSON Materials (Selected Folder or FBX)")]
    private static void ConvertSelected()
    {
        var target = GetSelectedModelRoot();
        if (string.IsNullOrEmpty(target))
        {
            EditorUtility.DisplayDialog("MiHoYo Material Converter",
                "请在 Project 窗口选中模型文件夹，或选中 .fbx 文件。", "OK");
            return;
        }

        ConvertModelRoot(target);
    }

    [MenuItem("BlackSoul/Convert JSON Materials (All Models)")]
    private static void ConvertAllModels()
    {
        var roots = FindAllModelRoots("Assets");
        if (roots.Count == 0)
        {
            EditorUtility.DisplayDialog("MiHoYo Material Converter",
                "未找到包含 Materials/*.json 的模型目录。\n\n请确保已导入完整资源包（FBX + 贴图 + Materials 文件夹），而不是只有 FBX。", "OK");
            return;
        }

        var converted = 0;
        foreach (var root in roots)
        {
            if (ConvertModelRoot(root, showDialog: false))
                converted++;
        }

        EditorUtility.DisplayDialog("MiHoYo Material Converter",
            $"扫描 {roots.Count} 个目录，成功转换 {converted} 个。", "OK");
    }

    [MenuItem("BlackSoul/Diagnose Selected Model")]
    private static void DiagnoseSelected()
    {
        var root = GetSelectedModelRoot();
        if (string.IsNullOrEmpty(root))
        {
            EditorUtility.DisplayDialog("诊断", "请选中模型文件夹或 FBX。", "OK");
            return;
        }

        var materialsDir = GetMaterialsDir(root);
        var jsonCount = CountJsonFiles(materialsDir);
        var textureCount = BuildTextureLookup(root).Count;
        var fbxPath = FindFbxInFolder(root);
        var matCount = Directory.Exists(ToAbsolutePath(materialsDir))
            ? Directory.GetFiles(ToAbsolutePath(materialsDir), "*.mat").Length
            : 0;

        var remapCount = 0;
        if (!string.IsNullOrEmpty(fbxPath))
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer != null)
                remapCount = importer.GetExternalObjectMap().Count(kvp => kvp.Key.type == typeof(Material));
        }

        var message =
            $"模型目录: {root}\n\n" +
            $"FBX: {(string.IsNullOrEmpty(fbxPath) ? "未找到" : fbxPath)}\n" +
            $"JSON 材质: {jsonCount}\n" +
            $"PNG 贴图: {textureCount}\n" +
            $"MAT 文件: {matCount}\n" +
            $"FBX 材质映射: {remapCount}\n\n";

        if (jsonCount == 0 || textureCount == 0)
        {
            message +=
                "问题: 缺少 JSON 或贴图文件。\n" +
                "请导入完整角色包（含 Materials 文件夹和所有 PNG），\n" +
                "不要只拖入 FBX 文件。";
        }
        else if (remapCount == 0)
        {
            message += "问题: FBX 未绑定材质，请运行转换工具。";
        }
        else if (matCount > 0 && textureCount > 0)
        {
            message += "资源齐全。若仍白模，请运行转换后重新拖入场景中的模型。";
        }

        Debug.Log($"[MiHoYoMaterialConverter]\n{message}");
        EditorUtility.DisplayDialog("模型诊断", message, "OK");
    }

    [MenuItem("Assets/Convert MiHoYo JSON Materials", true)]
    private static bool ValidateConvertContextMenu() => !string.IsNullOrEmpty(GetSelectedModelRoot());

    [MenuItem("Assets/Convert MiHoYo JSON Materials")]
    private static void ConvertContextMenu() => ConvertSelected();

    internal static bool ConvertModelRoot(string modelRoot, bool showDialog = true)
    {
        var materialsDir = GetMaterialsDir(modelRoot);
        if (!AssetDatabase.IsValidFolder(materialsDir))
        {
            if (showDialog)
            {
                EditorUtility.DisplayDialog("MiHoYo Material Converter",
                    $"未找到 Materials 文件夹:\n{materialsDir}\n\n请导入完整资源包。", "OK");
            }

            return false;
        }

        var jsonPaths = FindJsonFiles(materialsDir);
        if (jsonPaths.Count == 0)
        {
            if (showDialog)
            {
                EditorUtility.DisplayDialog("MiHoYo Material Converter",
                    $"Materials 文件夹中没有 JSON 文件:\n{materialsDir}", "OK");
            }

            return false;
        }

        var textureLookup = BuildTextureLookup(modelRoot);
        if (textureLookup.Count == 0)
        {
            var msg = "未找到任何 PNG 贴图。仅有 FBX 无法显示材质，请一并导入贴图文件。";
            Debug.LogError($"[MiHoYoMaterialConverter] {msg} 目录: {modelRoot}");
            if (showDialog)
                EditorUtility.DisplayDialog("MiHoYo Material Converter", msg, "OK");
            return false;
        }

        var standardShader = Shader.Find("Standard");
        if (standardShader == null)
        {
            Debug.LogError("[MiHoYoMaterialConverter] Standard shader not found.");
            return false;
        }

        var materialsByName = new Dictionary<string, Material>();
        var created = 0;
        var updated = 0;
        var texturesAssigned = 0;

        PrepareCombinedTextures(jsonPaths, textureLookup, materialsDir);
        AssetDatabase.Refresh();
        RefreshCombinedTextureLookup(materialsDir, textureLookup);

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var jsonAssetPath in jsonPaths)
            {
                var materialName = Path.GetFileNameWithoutExtension(jsonAssetPath);
                var matAssetPath = $"{materialsDir}/{materialName}.mat";

                var json = File.ReadAllText(ToAbsolutePath(jsonAssetPath));
                var material = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
                var isNew = material == null;

                if (isNew)
                {
                    material = new Material(standardShader) { name = materialName };
                    AssetDatabase.CreateAsset(material, matAssetPath);
                    created++;
                }
                else
                {
                    material.shader = standardShader;
                    updated++;
                }

                if (ApplyMaterialFromJson(material, json, textureLookup, materialsDir))
                    texturesAssigned++;

                EditorUtility.SetDirty(material);
                materialsByName[materialName] = material;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        var fbxPath = FindFbxInFolder(modelRoot);
        if (!string.IsNullOrEmpty(fbxPath))
            RemapFbxMaterials(fbxPath, materialsByName);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!string.IsNullOrEmpty(fbxPath))
            ApplyMaterialsToSceneRenderers(materialsByName);

        var summary =
            $"目录: {modelRoot}\n" +
            $"创建材质: {created}, 更新: {updated}\n" +
            $"绑定贴图: {texturesAssigned}/{materialsByName.Count}\n" +
            $"可用贴图: {textureLookup.Count}\n" +
            $"FBX 映射: {(string.IsNullOrEmpty(fbxPath) ? "无" : fbxPath)}";

        Debug.Log($"[MiHoYoMaterialConverter] {summary}");

        if (showDialog)
        {
            EditorUtility.DisplayDialog("MiHoYo Material Converter",
                texturesAssigned == 0
                    ? $"{summary}\n\n警告: 没有材质成功绑定贴图，请检查贴图文件名是否与 JSON 中一致。"
                    : $"{summary}\n\n完成。若场景中仍是白模，请删除旧模型并重新从 Project 拖入 FBX。",
                "OK");
        }

        return texturesAssigned > 0;
    }

    private static bool ApplyMaterialFromJson(
        Material material,
        string json,
        Dictionary<string, Texture2D> textureLookup,
        string materialsDir)
    {
        var shaderName = ExtractShaderName(json);
        var slots = ExtractTextureSlots(json);

        var mainTexName = GetTextureName(slots, "_MainTex");
        var lightTexName = GetTextureName(slots, "_LightTex");
        var eyeColorTexName = GetTextureName(slots, "_EyeColorMap");
        var alphaMaskTexName = GetTextureName(slots, "_OtherDataTex2");
        var normalTexName = FindTextureNameBySuffix(slots, "_N");
        var metallicTexName = FindTextureNameBySuffix(slots, "_M");

        if (string.IsNullOrEmpty(normalTexName) && !string.IsNullOrEmpty(lightTexName) && lightTexName.EndsWith("_N"))
            normalTexName = lightTexName;

        if (string.IsNullOrEmpty(normalTexName) && !string.IsNullOrEmpty(mainTexName))
            normalTexName = GuessCompanionTextureName(mainTexName, "_N");

        if (string.IsNullOrEmpty(metallicTexName))
            metallicTexName = GetTextureName(slots, "_OtherDataTex");

        if (string.IsNullOrEmpty(metallicTexName) && !string.IsNullOrEmpty(mainTexName))
            metallicTexName = GuessCompanionTextureName(mainTexName, "_M");

        if (string.IsNullOrEmpty(alphaMaskTexName) && NeedsSeparateAlphaMask(shaderName, material.name))
            alphaMaskTexName = GuessCompanionTextureName(mainTexName, "_A");

        ResetStandardProperties(material);

        var assigned = false;
        var renderMode = GetRenderMode(shaderName, material.name);
        Texture2D mainTex = null;

        if (renderMode == MaterialRenderMode.Cutout && !string.IsNullOrEmpty(mainTexName))
        {
            mainTex = GetCombinedDiffuseAlpha(mainTexName, alphaMaskTexName, textureLookup, materialsDir);
            if (mainTex != null)
            {
                material.SetTexture("_MainTex", mainTex);
                assigned = true;
            }
        }

        if (!assigned && TryGetTexture(textureLookup, mainTexName, out mainTex))
        {
            material.SetTexture("_MainTex", mainTex);
            assigned = true;
        }

        if (!assigned && TryGetTexture(textureLookup, eyeColorTexName, out var eyeTex))
        {
            material.SetTexture("_MainTex", eyeTex);
            assigned = true;
        }

        if (TryGetTexture(textureLookup, normalTexName, out var normalTex))
        {
            material.SetTexture("_BumpMap", normalTex);
            material.EnableKeyword("_NORMALMAP");
        }

        // miHoYo _M maps are not Standard metallic-smoothness; using them causes white/chrome look.
        material.SetTexture("_MetallicGlossMap", null);
        material.DisableKeyword("_METALLICGLOSSMAP");
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Glossiness", 0.2f);

        switch (renderMode)
        {
            case MaterialRenderMode.Shadow:
                material.SetColor("_Color", new Color(0f, 0f, 0f, 0.35f));
                SetMaterialTransparent(material, cutout: false);
                break;
            case MaterialRenderMode.Cutout:
                material.SetColor("_Color", Color.white);
                SetMaterialTransparent(material, cutout: true);
                material.SetFloat("_Cutoff", 0.1f);
                break;
            case MaterialRenderMode.Fade:
                material.SetColor("_Color", Color.white);
                SetMaterialTransparent(material, cutout: false);
                break;
            default:
                material.SetColor("_Color", Color.white);
                SetMaterialOpaque(material);
                break;
        }

        return assigned;
    }

    private enum MaterialRenderMode
    {
        Opaque,
        Cutout,
        Fade,
        Shadow
    }

    private static MaterialRenderMode GetRenderMode(string shaderName, string materialName)
    {
        if (!string.IsNullOrEmpty(shaderName) && shaderName.Contains("StencilShadowCaster"))
            return MaterialRenderMode.Shadow;

        if (!string.IsNullOrEmpty(shaderName) && shaderName.Contains("Transparent"))
            return MaterialRenderMode.Cutout;

        if (materialName.Contains("_T_UI") || materialName.Contains("_T_"))
            return MaterialRenderMode.Cutout;

        return MaterialRenderMode.Opaque;
    }

    private static bool NeedsSeparateAlphaMask(string shaderName, string materialName)
    {
        if (!string.IsNullOrEmpty(shaderName) && shaderName.Contains("Transparent"))
            return true;

        return materialName.Contains("_T_UI") || materialName.Contains("_T_");
    }

    private static void PrepareCombinedTextures(
        List<string> jsonPaths,
        Dictionary<string, Texture2D> textureLookup,
        string materialsDir)
    {
        foreach (var jsonAssetPath in jsonPaths)
        {
            var materialName = Path.GetFileNameWithoutExtension(jsonAssetPath);
            var json = File.ReadAllText(ToAbsolutePath(jsonAssetPath));
            var shaderName = ExtractShaderName(json);
            var slots = ExtractTextureSlots(json);
            var mainTexName = GetTextureName(slots, "_MainTex");
            var alphaMaskTexName = GetTextureName(slots, "_OtherDataTex2");

            if (string.IsNullOrEmpty(alphaMaskTexName) && NeedsSeparateAlphaMask(shaderName, materialName))
                alphaMaskTexName = GuessCompanionTextureName(mainTexName, "_A");

            if (GetRenderMode(shaderName, materialName) != MaterialRenderMode.Cutout)
                continue;

            if (string.IsNullOrEmpty(mainTexName) || string.IsNullOrEmpty(alphaMaskTexName))
                continue;

            BuildCombinedTextureAsset(mainTexName, alphaMaskTexName, textureLookup, materialsDir);
        }
    }

    private static void RefreshCombinedTextureLookup(string materialsDir, Dictionary<string, Texture2D> textureLookup)
    {
        var generatedDir = $"{materialsDir}/Generated";
        if (!AssetDatabase.IsValidFolder(generatedDir))
            return;

        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { generatedDir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
                continue;

            var key = Path.GetFileNameWithoutExtension(path);
            textureLookup[key] = texture;
        }
    }

    private static Texture2D GetCombinedDiffuseAlpha(
        string diffuseName,
        string alphaName,
        Dictionary<string, Texture2D> lookup,
        string materialsDir)
    {
        if (string.IsNullOrEmpty(diffuseName) || !lookup.TryGetValue(diffuseName, out _))
            return null;

        if (string.IsNullOrEmpty(alphaName) || !lookup.TryGetValue(alphaName, out _))
            return lookup[diffuseName];

        var combinedKey = $"{diffuseName}_DA";
        if (lookup.TryGetValue(combinedKey, out var cached) && cached != null)
            return cached;

        var combinedAssetPath = $"{materialsDir}/Generated/{combinedKey}.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(combinedAssetPath);
        if (existing != null)
        {
            lookup[combinedKey] = existing;
            return existing;
        }

        return BuildCombinedTextureAsset(diffuseName, alphaName, lookup, materialsDir);
    }

    private static Texture2D BuildCombinedTextureAsset(
        string diffuseName,
        string alphaName,
        Dictionary<string, Texture2D> lookup,
        string materialsDir)
    {
        if (!lookup.TryGetValue(diffuseName, out _))
            return null;

        if (!lookup.TryGetValue(alphaName, out _))
            return lookup[diffuseName];

        EnsureFolder($"{materialsDir}/Generated");
        var combinedKey = $"{diffuseName}_DA";
        var combinedAssetPath = $"{materialsDir}/Generated/{combinedKey}.png";

        if (File.Exists(ToAbsolutePath(combinedAssetPath)))
        {
            AssetDatabase.ImportAsset(combinedAssetPath);
            var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(combinedAssetPath);
            if (imported != null)
            {
                lookup[combinedKey] = imported;
                return imported;
            }
        }

        var diffusePath = AssetDatabase.GetAssetPath(lookup[diffuseName]);
        var alphaPath = AssetDatabase.GetAssetPath(lookup[alphaName]);
        var diffuse = LoadTextureFromDisk(diffusePath);
        var alpha = LoadTextureFromDisk(alphaPath);

        if (diffuse == null || alpha == null)
        {
            if (diffuse != null)
                Object.DestroyImmediate(diffuse);
            if (alpha != null)
                Object.DestroyImmediate(alpha);
            return lookup[diffuseName];
        }

        try
        {
            var width = diffuse.width;
            var height = diffuse.height;
            var combined = new Texture2D(width, height, TextureFormat.RGBA32, true);
            var diffusePixels = diffuse.GetPixels();

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var di = y * width + x;
                    var u = width <= 1 ? 0f : x / (float)(width - 1);
                    var v = height <= 1 ? 0f : y / (float)(height - 1);
                    var color = diffusePixels[di];
                    color.a = alpha.GetPixelBilinear(u, v).r;
                    combined.SetPixel(x, y, color);
                }
            }

            combined.Apply();
            File.WriteAllBytes(ToAbsolutePath(combinedAssetPath), combined.EncodeToPNG());
            Object.DestroyImmediate(combined);
        }
        finally
        {
            Object.DestroyImmediate(diffuse);
            Object.DestroyImmediate(alpha);
        }

        AssetDatabase.ImportAsset(combinedAssetPath);
        ConfigureCombinedTextureImport(combinedAssetPath);
        var result = AssetDatabase.LoadAssetAtPath<Texture2D>(combinedAssetPath);
        if (result != null)
            lookup[combinedKey] = result;

        return result ?? lookup[diffuseName];
    }

    private static Texture2D LoadTextureFromDisk(string assetPath)
    {
        var absolutePath = ToAbsolutePath(assetPath);
        if (!File.Exists(absolutePath))
            return null;

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!texture.LoadImage(File.ReadAllBytes(absolutePath)))
        {
            Object.DestroyImmediate(texture);
            return null;
        }

        return texture;
    }

    private static void ConfigureCombinedTextureImport(string assetPath)
    {
        if (AssetImporter.GetAtPath(assetPath) is not TextureImporter importer)
            return;

        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath))
            return;

        var parts = assetPath.Split('/');
        var current = parts[0];
        for (var i = 1; i < parts.Length; i++)
        {
            var next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static void ApplyMaterialsToSceneRenderers(Dictionary<string, Material> materialsByName)
    {
        var renderers = Object.FindObjectsOfType<Renderer>(true);
        var applied = 0;

        foreach (var renderer in renderers)
        {
            var shared = renderer.sharedMaterials;
            var changed = false;

            for (var i = 0; i < shared.Length; i++)
            {
                var current = shared[i];
                if (current == null)
                    continue;

                if (materialsByName.TryGetValue(current.name, out var replacement))
                {
                    shared[i] = replacement;
                    changed = true;
                    applied++;
                }
            }

            if (changed)
                renderer.sharedMaterials = shared;
        }

        if (applied > 0)
            Debug.Log($"[MiHoYoMaterialConverter] 已更新场景中 {applied} 个材质槽位。");
    }

    private static void ResetStandardProperties(Material material)
    {
        material.SetFloat("_Mode", 0f);
        material.SetInt("_SrcBlend", (int)BlendMode.One);
        material.SetInt("_DstBlend", (int)BlendMode.Zero);
        material.SetInt("_ZWrite", 1);
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.DisableKeyword("_EMISSION");
        material.DisableKeyword("_METALLICGLOSSMAP");
        material.SetTexture("_MetallicGlossMap", null);
        material.SetTexture("_EmissionMap", null);
        material.SetOverrideTag("RenderType", string.Empty);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        material.renderQueue = -1;
    }

    private static void SetMaterialOpaque(Material material)
    {
        material.SetFloat("_Mode", 0f);
        material.SetInt("_SrcBlend", (int)BlendMode.One);
        material.SetInt("_DstBlend", (int)BlendMode.Zero);
        material.SetInt("_ZWrite", 1);
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHABLEND_ON");
        material.SetOverrideTag("RenderType", string.Empty);
        material.renderQueue = -1;
    }

    private static void SetMaterialTransparent(Material material, bool cutout)
    {
        if (cutout)
        {
            material.SetFloat("_Mode", 1f);
            material.SetInt("_SrcBlend", (int)BlendMode.One);
            material.SetInt("_DstBlend", (int)BlendMode.Zero);
            material.SetInt("_ZWrite", 1);
            material.EnableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHABLEND_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = 2450;
            material.SetFloat("_Cutoff", 0.1f);
        }
        else
        {
            material.SetFloat("_Mode", 3f);
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 3000;
        }
    }

    private static string ExtractShaderName(string json)
    {
        var match = ShaderNameRegex.Match(json);
        return match.Success ? match.Groups[1].Value : null;
    }

    private static Dictionary<string, string> ExtractTextureSlots(string json)
    {
        var result = new Dictionary<string, string>();
        foreach (Match match in TextureSlotRegex.Matches(json))
        {
            var slot = match.Groups[1].Value;
            var name = match.Groups[2].Value;
            if (!string.IsNullOrEmpty(name))
                result[slot] = name;
        }

        return result;
    }

    private static string GetTextureName(IReadOnlyDictionary<string, string> slots, string slotName)
    {
        return slots.TryGetValue(slotName, out var name) ? name : null;
    }

    private static string FindTextureNameBySuffix(IReadOnlyDictionary<string, string> slots, string suffix)
    {
        foreach (var kvp in slots)
        {
            if (kvp.Value.EndsWith(suffix))
                return kvp.Value;
        }

        return null;
    }

    private static string GuessCompanionTextureName(string mainTexName, string suffix)
    {
        if (string.IsNullOrEmpty(mainTexName))
            return null;

        if (mainTexName.EndsWith("_D"))
            return mainTexName.Substring(0, mainTexName.Length - 2) + suffix;

        return mainTexName + suffix;
    }

    private static Dictionary<string, Texture2D> BuildTextureLookup(string modelRoot)
    {
        var lookup = new Dictionary<string, Texture2D>();
        var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { modelRoot });
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
                continue;

            lookup[Path.GetFileNameWithoutExtension(path)] = texture;
        }

        return lookup;
    }

    private static bool TryGetTexture(Dictionary<string, Texture2D> lookup, string textureName, out Texture2D texture)
    {
        texture = null;
        return !string.IsNullOrEmpty(textureName) && lookup.TryGetValue(textureName, out texture);
    }

    private static void RemapFbxMaterials(string fbxPath, Dictionary<string, Material> materialsByName)
    {
        var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[MiHoYoMaterialConverter] FBX importer not found: {fbxPath}");
            return;
        }

        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.materialLocation = ModelImporterMaterialLocation.External;

        foreach (var kvp in materialsByName)
        {
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kvp.Key);
            importer.AddRemap(id, kvp.Value);
        }

        importer.SaveAndReimport();
    }

    private static List<string> FindJsonFiles(string materialsAssetDir)
    {
        var absoluteDir = ToAbsolutePath(materialsAssetDir);
        if (!Directory.Exists(absoluteDir))
            return new List<string>();

        return Directory.GetFiles(absoluteDir, "*.json")
            .Select(ToAssetPath)
            .OrderBy(p => p)
            .ToList();
    }

    private static int CountJsonFiles(string materialsAssetDir) => FindJsonFiles(materialsAssetDir).Count;

    private static string FindFbxInFolder(string folderPath)
    {
        var guids = AssetDatabase.FindAssets("t:Model", new[] { folderPath });
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                return path;
        }

        return null;
    }

    private static List<string> FindAllModelRoots(string root)
    {
        var result = new List<string>();
        var stack = new Stack<string>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (CountJsonFiles(GetMaterialsDir(current)) > 0)
                result.Add(current);

            foreach (var subFolder in AssetDatabase.GetSubFolders(current))
                stack.Push(subFolder);
        }

        return result;
    }

    private static string GetMaterialsDir(string modelRoot) =>
        $"{modelRoot.TrimEnd('/')}/Materials";

    private static string GetSelectedModelRoot()
    {
        var obj = Selection.activeObject;
        if (obj == null)
            return null;

        var path = AssetDatabase.GetAssetPath(obj);
        if (string.IsNullOrEmpty(path))
            return null;

        if (AssetDatabase.IsValidFolder(path))
            return path;

        if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
            return Path.GetDirectoryName(path)?.Replace('\\', '/');

        var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent) && AssetDatabase.IsValidFolder(GetMaterialsDir(parent)))
            return parent;

        return parent;
    }

    private static string ToAbsolutePath(string assetPath) =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));

    private static string ToAssetPath(string absolutePath)
    {
        var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
        return absolutePath.Replace('\\', '/')
            .Replace(projectRoot + "/", "")
            .TrimStart('/');
    }
}

/// <summary>
/// Automatically converts materials when a model folder with JSON files is imported.
/// </summary>
public class MiHoYoModelImportPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        var rootsToConvert = new HashSet<string>();

        void ConsiderPath(string assetPath)
        {
            if (!assetPath.EndsWith(".json") || !assetPath.Contains("/Materials/"))
                return;

            var modelRoot = Path.GetDirectoryName(Path.GetDirectoryName(assetPath))?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(modelRoot))
                rootsToConvert.Add(modelRoot);
        }

        foreach (var path in importedAssets)
            ConsiderPath(path);
        foreach (var path in movedAssets)
            ConsiderPath(path);

        if (rootsToConvert.Count == 0)
            return;

        EditorApplication.delayCall += () =>
        {
            foreach (var root in rootsToConvert)
            {
                Debug.Log($"[MiHoYoMaterialConverter] 检测到新导入的模型资源，自动转换: {root}");
                MiHoYoMaterialConverter.ConvertModelRoot(root, showDialog: false);
            }
        };
    }
}
