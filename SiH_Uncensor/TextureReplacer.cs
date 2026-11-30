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

        /// <summary>
        /// スライダー値(0.0〜1.0)に応じて、0=極低光沢マット 〜 1=200相当の艶々(オイル光沢) まで連続変化させる
        /// </summary>
        public static void ApplyBodyGloss(Material material, float slider01)
        {
            if (!material || material.shader == null) return;
            if (material.shader.name != "Miconisomi/ASE_Miconisomi_VerColor_Body") return;

            // 念のため 0〜2.0 まで許容（他MODでスライダー上限を200に拡張している場合にも対応）
            float t = Mathf.Clamp(slider01, 0f, 2f);
            // 前半(0〜0.5)はセミマット域を細かく調整でき、後半(0.5〜1.0)で200相当の艶々まで一気に伸びるカーブ
            float curve = Mathf.Pow(t, 1.6f);

            float spe1 = Mathf.Lerp(1500f, 120f, curve);
            float spe2 = Mathf.Lerp(65f, 3.5f, curve);
            float rimAlpha = Mathf.Lerp(0.08f, 0.95f, curve);

            if (material.HasProperty("_Spe1"))
                material.SetFloat("_Spe1", spe1);
            if (material.HasProperty("_Spe2"))
                material.SetFloat("_Spe2", spe2);
            if (material.HasProperty("_RimAlpha"))
                material.SetFloat("_RimAlpha", rimAlpha);
        }

        public static void ReplaceMaterialsAndTextures(IEnumerable<Renderer> renderers, float glossSlider = 0f)
        {
            int hitsShd = 0, hitsTex = 0, count = 0;

            foreach (var renderer in renderers)
            {
                count++;
                ReplaceMaterialsAndTextures(renderer, glossSlider, ref hitsShd, ref hitsTex);
            }

            if (hitsShd > 0 || hitsTex > 0)
                SummerHeatUncensorPlugin.Logger.Log(LogLevel.Info, $"[SiH_Uncensor] Replaced {hitsShd} shaders and {hitsTex} textures in {count} renderers");
        }

        private static void ReplaceMaterialsAndTextures(Renderer renderer, float glossSlider, ref int hitsShd, ref int hitsTex)
        {
            if (!renderer) return;

            var materials = renderer.materials;
            if (materials == null) return;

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

                var validTarget = shaderName == "Miconisomi/Danmen" || 
                                  shaderName.StartsWith("Miconisomi/ASE_Miconisomi_VerTex") ||
                                  shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Body";
                if (!validTarget) continue;

                if (shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Body")
                {
                    ApplyBodyGloss(material, glossSlider);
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

        private static Texture2D GetOrLoadReplacement(string texName)
        {
            if (_pathLookup == null || !_pathLookup.TryGetValue(texName, out var filePath))
                return null;

            _texLookup.TryGetValue(texName, out var replacement);
            if (!replacement)
            {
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
