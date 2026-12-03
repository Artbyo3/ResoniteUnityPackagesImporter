# Standard および PBS マテリアル

**ステータス: 対応。** Unity の標準物理ベースシェーディング（PBS）メタリックワークフローで作成されたマテリアルは、Resonite ネイティブの `PBS_Metallic` マテリアルに直接変換されます。

## 対応プロパティマッピング

| Unity プロパティ | Resonite プロパティ | 説明 |
| --- | --- | --- |
| `_MainTex`, `_BaseMap`, `_MainTexture`, `_1st_ShadeMap` | `AlbedoTexture` | メインのディフューズ／ベースカラーマップ |
| テクスチャのスケールとオフセット | `TextureScale`, `TextureOffset` | UV0 上のテクスチャ座標変換 |
| `_Color` | `AlbedoColor` | ベースカラーの色調係数 |
| `_BumpMap` | `NormalMap` | ノーマル／バンプマップ（ノーマルマップフラグ付きでインポート） |
| `_BumpScale` | `NormalScale` | ノーマルマップの強さ |
| `_MetallicGlossMap` | `MetallicMap` | メタリック／スムースネスのパック済みテクスチャマップ |
| `_Metallic` | `Metallic` | メタリック値 |
| `_Smoothness` | `Smoothness` | 表面のスムースネス値 |
| `_EmissionMap` | `EmissiveMap` | 静的な発光（エミッション）テクスチャマップ |
| `_EmissionColor` | `EmissiveColor` | 発光色の色調係数 |
| `_OcclusionMap` | `OcclusionMap` | アンビエントオクルージョンマップ |

## 挙動と補足

- **マテリアル割り当て**: インポートされたメッシュレンダラーの対応するサブメッシュスロットに割り当てられます。
- **コンパニオンパッケージによる復元**: テクスチャ入力が別パッケージに分離されて欠落している場合、コンパニオンパッケージによる復元に参加します。
- **プリセット切り替え**: ステーションのタブレットプレビューから、Automatic 変換、明示的な Xiexe Toon、または PBS Metallic を切り替えられます。
