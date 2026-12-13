# SummerInHeat_Plugins
Various plugins for the game Summer in Heat (夏のサカり) by Miconisomi.

## Installation
0. Install the latest versions of BepInEx x64 v5, BepInEx.ConfigurationManager and XUnity.AutoTranslator.
1. Download the plugin you want to use from releases.
2. Extract the contents of the zip file into the `GameData` folder of your game.
3. Open the game and go to settings, you should now see a new "Plugin settings" tab as well as a new "None" setting in the "Mosaic type" dropdown.

## Plugin descriptions
### Tweaks
This plugin helps fully translate the game and adds some improvements:

- Adds a hotkey to open the debug menu (needs to be configured in plugin settings)
- Adds a "Plugin settings" tab to the settings menu
- Opening online manual will check if a local manual is available and open it instead (based on language)
- Fixes uncaught exceptions not being logged

### Uncensor
This plugin uncensors the game by removing mosaic effects and replacing textures.

To enable the uncensor after installing it you have to go to the settings menu and in the "Mosaic type" dropdown select the newly added option "OFF".

You can find the uncensored textures inside `SiH_Uncensor\replacements` if you'd like to improve them or make your own.
Seems like only `sectional.png` is used out of the two internal textures.
The textures can be increased in size, but they must be the same aspect ratio as the original textures and the size must be in a power of 2 (e.g. 512x512, 1024x1024, 2048x2048, etc).

Custom Textures & Body Gloss Adjustment (Added by [あなたの名前]) / カスタムテクスチャと肌の光沢調整

Place custom .png files into BepInEx\plugins\SiH_Uncensor\replacements\ to replace textures in-game (if no files are placed, the default textures are used).
BepInEx\plugins\SiH_Uncensor\replacements\ に .png ファイルを配置することで、ゲーム内のテクスチャを差し替えられます（ファイルがない場合は元のテクスチャのまま正常に動作します）。

Target Filename	Resolution	Target Part	Notes / 備考
BD00_RGBA.png
	2048x2048	Body (体)	Use a bright white base (RGB ~245–255) for proper skin color/suntan support.
肌色や日焼け設定を正しく反映させるため、明るい白ベース（RGB ~245–255）を使用してください。
FC_fcparts.png
	512x512	Tongue (舌)	Applies to Tongue A and Tongue B. / 舌A・舌Bの両方に適用されます。
FC_lip_RGB.png
	512x512	Lip (口紅)	Works with the in-game lip color palette. / ゲーム内のリップカラーと連動します。

• Body Gloss Reduction / 肌のてかり（艶）抑え機能:
	• Configurable via Body gloss reduction strength (0 = OFF / default, 100 = max reduction) in the plugin settings, working alongside the in-game Body Gloss slider.
	• プラグイン設定の Body gloss reduction strength（0＝無効・初期値、100＝最大効果）で、ゲーム内の「肌の光沢スライダー」と連動して艶を抑えます。

• Additional Realistic Textures / リアル版テクスチャの配布場所:
• Realistic versions of PenisPussy.png, sectional.png, and related UV textures can be found on http://uppervolta-3d.net/ under "3D(エロ)ゲームうぷろだ" > 
	"その他の3D(エロ)ゲーム関連うぷろだ" by searching for [夏サカ] (direct file links are prohibited by the uploader).
		• My uploaded realistic texture pack: up3d-games0065.zip (28.43 MB / textures only)
	　　　I have also posted a Mega link in the "SIH Mods" section under "Other H Games" on the Koikatsu! Discord server.

• PenisPussy.png や sectional.png のリアルバージョン等のUVテクスチャは、http://uppervolta-3d.net/ の 「3D(エロ)ゲームうぷろだ」内にある「その他の3D(エロ)ゲーム関連うぷろだ
	にて [夏サカ] で検索して探してください（※アップローダーの規約で直リンクが禁止されているためトップページを記載しています）。
		• 私がアップロードしたリアル版テクスチャ: up3d-games0065.zip（28.43 MB / テクスチャのみ）
　　　　　discordのkoikatsu!サーバーのOther H Games内、summer-in-heatのSIH Modsにもmegaのリンク先を張っています。
