using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace SiH_Uncensor
{
    public static class TextureReplacer
    {
        private static string _imagesPath;
        private static Dictionary<string, string> _pathLookup;
        private static Dictionary<string, Texture2D> _texLookup;
        private static Shader _replacementShader;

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

            var files = Directory.GetFiles(_imagesPath, "*.png", SearchOption.TopDirectoryOnly);
            _pathLookup = files.ToDictionary(Path.GetFileNameWithoutExtension, x => x);
            _texLookup = new Dictionary<string, Texture2D>();

            SummerHeatUncensorPlugin.Logger.Log(LogLevel.Debug, $"Found {files.Length} replacement images:\n{string.Join("\n", files)}");
        }

        public static void ReplaceMaterialsAndTextures(Renderer[] renderers)
        {
            int hitsShd = 0, hitsTex = 0;

            foreach (var renderer in renderers)
                ReplaceMaterialsAndTextures(renderer, ref hitsShd, ref hitsTex);

            SummerHeatUncensorPlugin.Logger.Log(LogLevel.Debug, $"Replaced {hitsShd} shaders and {hitsTex} textures in {renderers.Length} renderers");
        }

        private static void ReplaceMaterialsAndTextures(Renderer renderer, ref int hitsShd, ref int hitsTex)
        {
            if (!renderer) return;

            var materials = renderer.sharedMaterials;
            if (materials == null) return;

            foreach (var material in materials)
            {
                if (!material) continue;
                var shaderName = material.shader.name;

                // 調査用ログ出力（全テクスチャスロットとテクスチャ名をログに書き出す）
                var texPropNames = material.GetTexturePropertyNames();
                foreach (var propName in texPropNames)
                {
                    var tex = material.GetTexture(propName);
                    if (tex != null)
                    {
                        SummerHeatUncensorPlugin.Logger.Log(LogLevel.Info, 
                            $"[MatDump] Obj={renderer.name} | Mat={material.name} | Shader={shaderName} | Slot={propName} | TexName={tex.name} ({tex.width}x{tex.height})");
                    }
                }

                if (shaderName == "Miconisomi/ASE_Miconisomi_VerTex_Moza")
                {
                    material.shader = ReplacementShader;
                    hitsShd++;
                }

                var validTarget = shaderName == "Miconisomi/Danmen" || 
                                  shaderName.StartsWith("Miconisomi/ASE_Miconisomi_VerTex");
                if (!validTarget) continue;

                var mainTexture = material.mainTexture;
                if (!mainTexture) continue;
                var mainTextureName = mainTexture.name;
                if (_pathLookup.TryGetValue(mainTextureName, out var bytes))
                {
                    _texLookup.TryGetValue(mainTextureName, out var replacement);
                    if (!replacement)
                    {
                        replacement = new Texture2D(2, 2);
                        replacement.LoadImage(File.ReadAllBytes(bytes));
                        _texLookup[mainTextureName] = replacement;
                    }

                    if (material.mainTexture != replacement)
                    {
                        material.mainTexture = replacement;
                        hitsTex++;
                    }
                }
            }
        }
    }
}
