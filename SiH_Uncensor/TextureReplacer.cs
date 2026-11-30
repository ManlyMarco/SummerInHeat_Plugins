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

            // ★ sharedMaterials を直接書き換えるとゲーム側のボディカラー・水着跡制御が壊れるため、
            //   renderer.materials（インスタンス側）のみを対象にする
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

                // ★ 顔（VerColor_Face）は触らず、身体（VerColor_Body）のみ対象にする（タローマン発光防止）
                var validTarget = shaderName == "Miconisomi/Danmen" || 
                                  shaderName.StartsWith("Miconisomi/ASE_Miconisomi_VerTex") ||
                                  shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Body";
                if (!validTarget) continue;

                // ★ 艶をさらに落としたマット寄り設定
                if (shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Body")
                {
                    if (material.HasProperty("_Spe1"))
                        material.SetFloat("_Spe1", 250f);
                    if (material.HasProperty("_RimAlpha"))
                        material.SetFloat("_RimAlpha", 0.04f);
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

                // ★ 元の _ColorLayer にテクスチャが割り当てられている場合のみ、同名ファイルで差し替える
                //   （無条件の強制上書きをやめて、ボディカラーと水着跡の動作を維持）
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
