# Modular Avatar

**衣装構造、独立した衣装トグル、継続的なブレンドシェイプ同期が引き継がれます。複雑なコントローラーとセッションをまたぐ状態保持は引き継がれません。** パッケージ内にコンポーネントが存在していても、Unity のビルド処理全体が Resonite 上で実行されるわけではありません。

Merge Armature と Bone Proxy は対応する構造操作を変換します。独立した二値の衣装コントロール（`ModularAvatarMenuItem` の SubMenu と Toggle、`ModularAvatarMenuInstaller`、`ModularAvatarMenuGroup`、型定義付き `ModularAvatarParameters`）はネイティブの Resonite コントロールへコンパイルされます。リアクティブな表示切り替え（`ModularAvatarObjectToggle`）、ブレンドシェイプ（`ModularAvatarShapeChanger` の Set モード）、マテリアルスロット（`m_inverted` 対応の `ModularAvatarMaterialSetter`）は、オフにしたときにオーサリングされた基準状態を復元します。ライブの継続的なブレンドシェイプミラーリングは、`ModularAvatarBlendshapeSync` を通じてネイティブの `ValueCopy<float>` によって駆動されます。任意の多層 Animator コントローラー、パペット操作、破壊的カット、およびセッション間の状態保存は未コンパイルのままです。

下記のサポートマップは、各コンポーネントの実際の対応範囲と残っているギャップをまとめています。このガイドを離れることなく、行を開いて理由と実装の根拠を確認できます。
