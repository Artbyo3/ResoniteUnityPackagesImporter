---
title: インストールと更新
---

# インストールと更新

この手順は **v0.0.8**（2026年12月2日公開）を対象としています。Mod とその依存ライブラリを導入した後、Resonite を完全に再起動してください。

## 前提要件

- **Resonite**: Windows 上で動作する Resonite 2026.11.30 以降（.NET 11）。
- **[ResoniteModLoader (RML)](https://github.com/resonite-modding-group/ResoniteModLoader)**: バージョン 5.0.4 以降（Harmony 3）が Resonite 環境にインストール・設定済みであること。

## Mod のインストール

[v0.0.8 をダウンロード](https://github.com/Artbyo3/ResoniteUnityPackagesImporter/releases/download/v0.0.8/UnityPackageImporter-v0.0.8.zip){ .md-button .md-button--primary }
[リリースノートと個別の DLL](https://github.com/Artbyo3/ResoniteUnityPackagesImporter/releases/tag/v0.0.8){ .md-button }

このバージョン指定の ZIP には、Mod 本体、依存ライブラリの YamlDotNet、およびライセンス表示が含まれています。このダウンロード版は本ドキュメントの互換性情報と一致しています。

1. Resonite を完全に終了し、現在の Mod ファイルをバックアップします。
2. `UnityPackageImporter-v0.0.8.zip` をダウンロードして展開します。
3. 展開した `rml_mods` フォルダと `rml_libs` フォルダを Resonite のインストール先へコピーします：
    - `rml_mods/UnityPackageImporter.dll` が Mod 本体です。
    - `rml_libs/YamlDotNet.dll` が依存ライブラリです。更新時は同梱のコピーに置き換えてください。
4. ResoniteModLoader を有効にして Resonite を起動します。
5. 同梱されているライセンスおよびサードパーティ表示を保持してください。リネームされた重複インポーター DLL がある場合は削除し、新旧の Mod 本体を同時に読み込まないでください。
6. Mod ログを確認し、`UnityPackageImporter` が起動時エラーなしで読み込まれていることを確認します。

任意でダウンロードファイルを検証する場合は、展開した DLL を同じリリースの `SHA256SUMS.txt` と比較してください。チェックサムの一致はファイル自体の整合性を確認するものであり、インポートの互換性を保証するものではありません。

## アップデート

名前を変えた別コピーを残すのではなく、既存のビルドを置き換えてください。アップデート前には設定をバックアップし、対象リリースのリリースノートを確認してください。

1. Resonite を完全に終了します。
2. `rml_mods` 内の `UnityPackageImporter.dll` を新しいバージョンに置き換えます。
3. リリースに新しい依存ライブラリが含まれている場合は、`rml_libs` 内の対応するファイルも更新します。
4. Resonite を再起動します。

## ロールバックとアンインストール

- **ロールバック**: 以前のバージョンに戻す場合は、Resonite を終了した状態で、同じ過去リリースのインポーターと依存ライブラリ（またはバックアップ）を復元してください。
- **アンインストール**: `rml_mods` から `UnityPackageImporter.dll` を削除します。他の Mod で `YamlDotNet.dll` を必要としていない場合は、任意で `rml_libs` から削除できます。

## 設定

デフォルト設定はステーションワークフロー向けに調整されています。ResoniteModLoader から以下の任意設定を変更できます：

| 設定項目 | デフォルト値 | 説明 |
| --- | --- | --- |
| `importPrefab` | `true` | ドロップされた `.unitypackage` ファイルを検出し、ステーション上で対応 Prefab やシーンをステージング・再構築します。 |
| `dumpPackageContents` | `false` | `importPrefab` と併用して有効にすると、Prefab だけでなくパッケージ内のすべてのファイルをワールドに抽出・インポートします。 |
| `importAsRawFiles` | `false` | 有効にすると、インポーターステーションで処理せず、Resonite のネイティブファイルインポーターで直接インポートします。 |
