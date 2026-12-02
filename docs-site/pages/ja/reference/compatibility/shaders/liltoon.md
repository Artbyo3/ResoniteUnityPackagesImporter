# lilToon

**ステータス: 一部対応 (Partial)**。インポーターは lilToon のマテリアルプロパティの対応サブセットを Resonite ネイティブの `XiexeToonMaterial` へと変換します。変換結果は視覚的な近似であり、Unity シェーダーを完全に再現するものではありません。

## 変換される内容

- **ベーステクスチャとベイク合成:** `_MainTex` と `_Color` に加え、HSVG 色調補正（`_MainTexHSVG`）、グラデーションマップ（`_MainGradationTex`）、第2・第3メインテクスチャオーバーレイ（`_UseMain2ndTex`, `_UseMain3rdTex` の各種ブレンド／アルファ／デカール／回転／マスク）、およびアルファマスク（`_AlphaMask`）を単一の RGBA テクスチャへベイクします。
- **ノーマルマップ合成:** 第1・第2ノーマルマップ（`_UseBumpMap` + `_UseBump2ndMap`、`_Bump2ndScaleMask` を含む）を Reoriented Normal Mapping (RNM) で合成します。
- **静的マルチレイヤー Emission:** 第1・第2 Emission レイヤー（`_UseEmission` + `_UseEmission2nd`）をブレンドマスク・メインテクスチャ Transform・蛍光減衰・HDR カラー正規化を含めて単一 Emission マップへ統合します。
- **ライティング・反射・リム:** 3段階シャドウランプ（`_ShadowColorTex` 等の平均色反映を含む）、アウトライン（`_OutlineTex` 平均色反映を含む）、リムライト（`_UseRim`）／バックライト近似（`_UseBacklight`）、メタリック・スムースネス・スペキュラ反射（`_UseReflection`）、およびマスク無し Additive / Screen MatCap をマッピングします。

## 非対応・近似となる機能

- アニメーション座標・点滅・AudioLink・ラメ（Glitter）・パララックス・加算以外の Emission ブレンド・ベースカラー依存の Emission。
- UV0 以外を使用する第2・第3レイヤーや第2ノーマルマップ。
- マスク付き MatCap および第2 MatCap レイヤー（全体の白飛びを防ぐため警告を出してスキップします）。

制限事項や近似機能はアイテムの統合インポートステータスに記録され、ステーションのタブレット UI やゲーム内インポートレシートで確認できます。視覚的な制限のみでアバター生成がブロックされることはありません。
