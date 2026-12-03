# lilToon

lilToon プロパティの対応サブセットは Resonite ネイティブマテリアル（`XiexeToonMaterial`）へ変換されます。**これは近似であり、Unity シェーダーの完全な再現ではありません。**

## 変換される内容

- **ベースアルベドとベイク合成:** `_MainTex` + `_Color`、HSVG 色調調整（`_MainTexHSVG`）、グラデーションマッピング（`_MainGradationTex`）、第 2・第 3 メインテクスチャオーバーレイ（`_UseMain2ndTex`、`_UseMain3rdTex` のブレンドモード、アルファモード、デカール範囲、静的回転、ブレンドマスク）、および `_AlphaMask` モードがメインの RGBA テクスチャへベイクされます。
- **ノーマル:** 単一ノーマルマップおよびデュアルノーマルマップ（`_UseBumpMap` + `_UseBump2ndMap`、`_Bump2ndScaleMask` を含む）が Reoriented Normal Mapping（RNM）で合成されます。
- **静的マルチレイヤー Emission:** 第 1・第 2 の静的 Emission レイヤー（`_UseEmission` + `_UseEmission2nd`）が、RGB+アルファのブレンドマスク、メインテクスチャ Transform、蛍光スケーリング、HDR カラー正規化とともに合成されます。
- **ライティング、反射、リム:** 3 段階シャドウランプ（平均化された `_ShadowColorTex` / `_Shadow2ndColorTex` / `_Shadow3rdColorTex` の色味を含む）、アウトライン（平均化された `_OutlineTex` の色味を含む）、リムライト（`_UseRim`）およびバックライト近似（`_UseBacklight`）、メタリック／スムースネス／スペキュラ反射（`_UseReflection` とパック済み `_MetallicGlossMap` または個別の `_MetallicMap` / `_SmoothnessTex`）、マスクなしの Additive / Screen MatCap。

## このパスで処理されない内容

- アニメーションする UV スクロール／回転、点滅、音声連動エフェクト（`_UseAudioLink`）、ラメ（Glitter）、パララックス、非加算の Emission ブレンド、および陰影付きベースカラーと合成される Emission。
- UV0 以外の別 UV チャンネルに依存するクロス UV の第 2／第 3 レイヤーや第 2 ノーマルマップ。
- マスク付き MatCap レイヤーおよび第 2 MatCap レイヤー（サーフェス全体が白飛びするのを防ぐため警告付きでスキップされます）。

非対応または近似された機能は、アイテムの統合インポートステータス、ステーションのタブレット、およびワールド内レシートに表示されます。視覚的な制限だけではアバター作成はブロックされません。構造上の準備状況は別途チェックされます。
