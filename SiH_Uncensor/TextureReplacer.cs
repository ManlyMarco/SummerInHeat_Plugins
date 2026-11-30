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

            var targetLists = new List<Material[]>();
            if (renderer.sharedMaterials != null) targetLists.Add(renderer.sharedMaterials);
            if (renderer.materials != null) targetLists.Add(renderer.materials);

            foreach (var materials in targetLists)
            {
                foreach (var material in materials)
                {
                    if (!material) continue;
                    var shaderName = material.shader.name;

                    if (shaderName == "Miconisomi/ASE_Miconisomi_VerTex_Moza")
                    {
                        material.shader = ReplacementShader;
                        hitsShd++;
                        shaderName = material.shader.name;
                    }

                    // ★ VerColor_Body に加えて VerColor_Face も対象に含める（BD00_RGBA を共有しているため）
                    bool isBodyOrFaceColor = shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Body" ||
                                             shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Face";

                    var validTarget = shaderName == "Miconisomi/Danmen" || 
                                      shaderName.StartsWith("Miconisomi/ASE_Miconisomi_VerTex") ||
                                      isBodyOrFaceColor;
                    if (!validTarget) continue;

                    // ★ Body と Face の両方に同じ艶設定を適用して、境界の艶段差をなくす
                    if (isBodyOrFaceColor)
                    {
                        if (material.HasProperty("_Spe1"))
                            material.SetFloat("_Spe1", 80f);
                        if (material.HasProperty("_RimAlpha"))
                            material.SetFloat("_RimAlpha", 0.25f);
                    }

                    if (material.mainTexture != null)
                    {
                        var mainTex = GetOrLoadReplacement(material.mainTexture.name);
                        if (mainTex != null && material.mainTexture != mainTex)
                        {
                            material.mainTexture = mainTex;
                            hitsTex++;
                        }
                    }

                    if (material.HasProperty("_ColorLayer"))
                    {
                        var colorLayer = material.GetTexture("_ColorLayer");
                        if (colorLayer != null)
                        {
                            var customColorLayer = GetOrLoadReplacement(colorLayer.name);
                            if (customColorLayer != null && colorLayer != customColorLayer)
                            {
                                material.SetTexture("_ColorLayer", customColorLayer);
                                hitsTex++;
                            }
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
                // ★ ミップマップを無効(false)にして、細かい血管や粒子感がボケ潰れするのを防ぐ
                replacement = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                replacement.LoadImage(File.ReadAllBytes(filePath));
                replacement.name = texName;
                replacement.Apply(false, false);
                _texLookup[texName] = replacement;
            }
            return replacement;
        }
    }
}
