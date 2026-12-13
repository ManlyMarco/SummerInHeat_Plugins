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
        /// Blends vanilla body specular/rim properties with a custom low-gloss curve based on GlossReductionStrength (0-100%).
        /// Does nothing when set to 0% (default).
        /// 設定値 GlossReductionStrength（0〜100%）に応じて、バニラの光沢・リムライトとカスタム低光沢カーブをブレンドする。
        /// デフォルト（0%）のときは何も変更しない。
        /// </summary>
        public static void ApplyBodyGloss(Material material, float slider01)
        {
            int strengthPercent = SummerHeatUncensorPlugin.GlossReductionStrength != null
                ? SummerHeatUncensorPlugin.GlossReductionStrength.Value
                : 0;

            // Keep vanilla behavior when strength is 0%.
            // 強度が 0% のときはバニラ挙動のまま何もしない。
            if (strengthPercent <= 0) return;

            if (!material || material.shader == null) return;
            if (material.shader.name != "Miconisomi/ASE_Miconisomi_VerColor_Body") return;

            float strength = Mathf.Clamp01(strengthPercent / 100f);
            float t = Mathf.Clamp(slider01, 0f, 2f);
            float curve = Mathf.Pow(t, 1.6f);

            float targetSpe1 = Mathf.Lerp(1500f, 120f, curve);
            float targetSpe2 = Mathf.Lerp(65f, 3.5f, curve);
            float targetRimAlpha = Mathf.Lerp(0.08f, 0.95f, curve);

            if (material.HasProperty("_Spe1"))
            {
                float orig = material.GetFloat("_Spe1");
                material.SetFloat("_Spe1", Mathf.Lerp(orig, targetSpe1, strength));
            }
            if (material.HasProperty("_Spe2"))
            {
                float orig = material.GetFloat("_Spe2");
                material.SetFloat("_Spe2", Mathf.Lerp(orig, targetSpe2, strength));
            }
            if (material.HasProperty("_RimAlpha"))
            {
                float orig = material.GetFloat("_RimAlpha");
                material.SetFloat("_RimAlpha", Mathf.Lerp(orig, targetRimAlpha, strength));
            }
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

            // Use sharedMaterials so game-side body color and suntan lists stay synchronized.
            // ゲーム側のボディカラーや日焼けリストとの同期を維持するため sharedMaterials を使用する。
            var materials = renderer.sharedMaterials;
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

                // Target Danmen, VerTex, VerColor_Body (used for _ColorLayer skin overlays), tongue (FC_Tongue / FC_fcparts), and lip (FC_lip_RGB).
                // Danmen、VerTex に加え、肌の _ColorLayer オーバーレイ用として VerColor_Body、舌パーツ（FC_Tongue / FC_fcparts）、口紅パーツ（FC_lip_RGB）を対象に含める。
                var validTarget = shaderName == "Miconisomi/Danmen" || 
                                  shaderName.StartsWith("Miconisomi/ASE_Miconisomi_VerTex") ||
                                  shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Body" ||
                                  (material.mainTexture != null && (
                                      (material.mainTexture.name == "FC_fcparts" && material.name.StartsWith("FC_Tongue")) ||
                                      material.mainTexture.name == "FC_lip_RGB"));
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

                // Support replacing _ColorLayer (e.g., BD00_RGBA) on body materials.
                // ボディマテリアルの _ColorLayer（BD00_RGBA 等）の差し替えに対応する。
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
                // Disable mipmaps (false) so fine details like veins remain sharp without blurring.
                // 血管などの細かいディテールがボケ潰れしないようミップマップを無効（false）にする。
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
