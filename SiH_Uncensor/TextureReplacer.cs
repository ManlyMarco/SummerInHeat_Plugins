using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace SiH_Uncensor
{
    public static class TextureReplacer
    {
        private static string _imagesPath;
        private static Dictionary<string, string> _pathLookup;
        private static Dictionary<string, Texture2D> _texLookup;
        private static Shader _replacementShader;
        private static bool _loggedBD01Props = false;

        private static Shader ReplacementShader
        {
            get
            {
                if (!_replacementShader)
                {
                    _replacementShader = Shader.Find("Miconisomi/ASE_Miconisomi_VerTex");
                    if (_replacementShader == null) SummerHeatUncensorPlugin.Logger.Log(LogLevel.Error, "Failed to find replacement shader");
                }
                return _replacementShader;
            }
        }

        public static void ReloadReplacementImages(string pluginLocation)
        {
            _imagesPath = Path.GetDirectoryName(pluginLocation);
            if (string.IsNullOrEmpty(_imagesPath))
                _imagesPath = Paths.PluginPath;
            _imagesPath = Path.Combine(_imagesPath, "replacements");

            if (!Directory.Exists(_imagesPath))
                Directory.CreateDirectory(_imagesPath);

            var files = Directory.GetFiles(_imagesPath, "*.png", SearchOption.TopDirectoryOnly);
            _pathLookup = files.ToDictionary(Path.GetFileNameWithoutExtension, x => x);
            _texLookup = new Dictionary<string, Texture2D>();

            SummerHeatUncensorPlugin.Logger.Log(LogLevel.Info, $"[SiH_Uncensor] Looking for replacements in: {_imagesPath} (Found {files.Length} files)");
        }

        public static void ReplaceMaterialsAndTextures(Renderer[] renderers)
        {
            int hitsShd = 0, hitsTex = 0;

            foreach (var renderer in renderers)
                ReplaceMaterialsAndTextures(renderer, ref hitsShd, ref hitsTex);

            if (hitsShd > 0 || hitsTex > 0)
                SummerHeatUncensorPlugin.Logger.Log(LogLevel.Info, $"[SiH_Uncensor] Replaced {hitsShd} shaders and {hitsTex} textures in {renderers.Length} renderers");
        }

        private static void ReplaceMaterialsAndTextures(Renderer renderer, ref int hitsShd, ref int hitsTex)
        {
            if (!renderer) return;

            // ★ sharedMaterials ではなく、実際に描画に使われるインスタンス化済みの materials を取得する
            var materials = renderer.materials;
            if (materials == null) return;

            foreach (var material in materials)
            {
                if (!material) continue;
                var shaderName = material.shader.name;

                if (material.name.Contains("BD01"))
                {
                    var texPropNames = material.GetTexturePropertyNames();
                    foreach (var propName in texPropNames)
                    {
                        var tex = material.GetTexture(propName);
                        if (tex != null)
                        {
                            DumpTextureToPNG(tex, tex.name);
                        }
                    }

                    // ★ 初回のみ BD01 の全Float/Rangeプロパティ（艶・光沢パラメーター）をログ出力
                    if (!_loggedBD01Props)
                    {
                        _loggedBD01Props = true;
                        var shader = material.shader;
                        for (int i = 0; i < shader.GetPropertyCount(); i++)
                        {
                            var pType = shader.GetPropertyType(i);
                            if (pType == ShaderPropertyType.Float || pType == ShaderPropertyType.Range)
                            {
                                string pName = shader.GetPropertyName(i);
                                SummerHeatUncensorPlugin.Logger.Log(LogLevel.Info, $"[BD01 Prop] {pName} = {material.GetFloat(pName)}");
                            }
                        }
                    }
                }

                if (shaderName == "Miconisomi/ASE_Miconisomi_VerTex_Moza")
                {
                    material.shader = ReplacementShader;
                    hitsShd++;
                }

                var validTarget = shaderName == "Miconisomi/Danmen" || 
                                  shaderName.StartsWith("Miconisomi/ASE_Miconisomi_VerTex") ||
                                  shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Body";
                if (!validTarget) continue;

                // ★ 全テクスチャスロット（_MainTex, _ColorLayer 等）をまとめて自動差し替え
                foreach (var propName in material.GetTexturePropertyNames())
                {
                    var currentTex = material.GetTexture(propName);
                    if (currentTex != null)
                    {
                        var replacementTex = GetOrLoadReplacement(currentTex.name);
                        if (replacementTex != null && currentTex != replacementTex)
                        {
                            material.SetTexture(propName, replacementTex);
                            hitsTex++;
                            if (material.name.Contains("BD01"))
                                SummerHeatUncensorPlugin.Logger.Log(LogLevel.Info, $"[SiH_Uncensor] Replaced BD01 {propName} with {currentTex.name}!");
                        }
                    }
                }
            }
        }

        private static Texture2D GetOrLoadReplacement(string texName)
        {
            if (_pathLookup == null || !_pathLookup.TryGetValue(texName, out var filePath))
                return null;

            _texLookup.TryGetValue(texName, out var replacement);
            if (!replacement)
            {
                // ★ ミップマップ有効(true)・sRGB(false)で生成し、元のテクスチャと同じ扱いにする
                replacement = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
                replacement.LoadImage(File.ReadAllBytes(filePath));
                replacement.name = texName;
                replacement.Apply(true, false);
                _texLookup[texName] = replacement;
            }
            return replacement;
        }

        private static void DumpTextureToPNG(Texture sourceTex, string fileName)
        {
            if (sourceTex == null || string.IsNullOrEmpty(fileName)) return;

            string dumpDir = Path.Combine(Paths.PluginPath, "TextureDump");
            if (!Directory.Exists(dumpDir)) Directory.CreateDirectory(dumpDir);

            string fullPath = Path.Combine(dumpDir, fileName + ".png");
            if (File.Exists(fullPath)) return;

            RenderTexture rt = RenderTexture.GetTemporary(
                sourceTex.width,
                sourceTex.height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB
            );

            Graphics.Blit(sourceTex, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D readableTex = new Texture2D(sourceTex.width, sourceTex.height, TextureFormat.RGBA32, false);
            readableTex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            readableTex.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            byte[] bytes = readableTex.EncodeToPNG();
            File.WriteAllBytes(fullPath, bytes);
            Object.Destroy(readableTex);

            SummerHeatUncensorPlugin.Logger.Log(LogLevel.Info, $"[TextureDump] Saved: {fullPath}");
        }
    }
}
