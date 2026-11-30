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

                // ★追加1: 身体用マテリアル(BD01)の元テクスチャを書き出す処理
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
                }

                if (shaderName == "Miconisomi/ASE_Miconisomi_VerTex_Moza")
                {
                    material.shader = ReplacementShader;
                    hitsShd++;
                }

                // ★変更2: Body用シェーダーも対象に追加
                var validTarget = shaderName == "Miconisomi/Danmen" || 
                                  shaderName.StartsWith("Miconisomi/ASE_Miconisomi_VerTex") ||
                                  shaderName == "Miconisomi/ASE_Miconisomi_VerColor_Body";
                if (!validTarget) continue;

                // 従来の mainTexture 差し替え
                if (material.mainTexture != null)
                {
                    var mainTex = GetOrLoadReplacement(material.mainTexture.name);
                    if (mainTex != null && material.mainTexture != mainTex)
                    {
                        material.mainTexture = mainTex;
                        hitsTex++;
                    }
                }

                // ★追加3: Body用シェーダーの _ColorLayer (BD00_RGBA) 差し替え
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

        // replacementsフォルダから該当名のPNGを取得・キャッシュする共通処理
        private static Texture2D GetOrLoadReplacement(string texName)
        {
            if (_pathLookup == null || !_pathLookup.TryGetValue(texName, out var filePath))
                return null;

            _texLookup.TryGetValue(texName, out var replacement);
            if (!replacement)
            {
                replacement = new Texture2D(2, 2);
                replacement.LoadImage(File.ReadAllBytes(filePath));
                replacement.name = texName;
                _texLookup[texName] = replacement;
            }
            return replacement;
        }

        // メモリ上のテクスチャをPNGとして保存する処理
        private static void DumpTextureToPNG(Texture sourceTex, string fileName)
        {
            if (sourceTex == null || string.IsNullOrEmpty(fileName)) return;

            string dumpDir = Path.Combine(Paths.PluginPath, "TextureDump");
            if (!Directory.Exists(dumpDir)) Directory.CreateDirectory(dumpDir);

            string fullPath = Path.Combine(dumpDir, fileName + ".png");
            if (File.Exists(fullPath)) return; // すでに保存済みならスキップ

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

            byte bytes = readableTex.EncodeToPNG();
            File.WriteAllBytes(fullPath, bytes);
            Object.Destroy(readableTex);

            SummerHeatUncensorPlugin.Logger.Log(LogLevel.Info, $"[TextureDump] Saved: {fullPath}");
        }
    }
