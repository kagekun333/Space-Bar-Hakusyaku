# Sign Tools README
## SignSourceFinderWindow / ClubRebrandToolWindow

Unity 6.3 LTS (6000.3.x) 対応
作成日: 2025-01

---

## 概要

| ファイル | メニュー | 目的 |
|---|---|---|
| `Assets/Editor/SignSourceFinderWindow.cs` | `ABI/Sign/Sign Source Finder` | シーン内の看板・発光文字・デカール表示源を一覧化 |
| `Assets/Editor/ClubRebrandToolWindow.cs` | `ABI/Sign/Club Rebrand Tool` | Material / Texture を安全に差し替え |

---

## Tool 1: Sign Source Finder

### 開き方

Unity メニュー → `ABI` → `Sign` → `Sign Source Finder`

### ボタン説明

| ボタン | 動作 |
|---|---|
| `▶ Scan Active Scene` | 全オブジェクトをスキャン。MeshRenderer / TextMesh / TMP / RawImage / Image / VideoPlayer / Animator / DecalProjector を対象とし、キーワード一致を要注目(●)として色分け表示する |
| `🔍 Find MI_DecalClubPink` | `MI_DecalClubPink` を使用しているオブジェクトのみ即検索する (高速) |
| `📄 Export CSV` | スキャン結果を `Assets/_Reports/SignSourceFinder/SignSourceFinder_YYYYMMDD_HHmmss.csv` へ出力 |
| `Only Suspected Sign Sources` トグル | キーワード一致エントリのみを表示するフィルタ |

### 検出キーワード

`space / night / club / hakusyaku / logo / decal / neon / sign / screen / video / glow / emission / billboard / banner / adver`

加えて `MI_DecalClubPink` を使用しているすべてのオブジェクトは自動的に要注目になります。

### 各エントリの表示情報

- オブジェクト名 / Hierarchy パス
- コンポーネント種別 (MeshRenderer / TextMesh / VideoPlayer など)
- マテリアル名 / シェーダー名
- テクスチャ名 (プロパティ名付き: `[_BaseMap] T_ClubLogo` のような形式)
- Active/Inactive 状態
- PrefabInstance か Scene Object か
- Ping ボタン (Project / Hierarchy でハイライト)
- Select ボタン (Hierarchy で選択)

### CSV 出力先

```
Assets/_Reports/SignSourceFinder/
```

### 注意事項

- TextMeshPro が未インストールでも落ちません (reflection で安全にスキップ)
- URP の DecalProjector が未導入でも同様にスキップします
- `Projector` コンポーネントは Unity 6 では廃止されているため対象外です
- Animator はオブジェクト名・Controller 名がキーワード一致する場合のみ警告エントリを追加します
  (全 Animator を列挙すると過検出になるためフィルタしています)
- Timeline 経由での間接的なマテリアル切り替えは完全には検出できません。
  疑わしい PlayableDirector を持つオブジェクトは Animator スキャンで間接的に発見できる場合があります

---

## Tool 2: Club Rebrand Tool

### 開き方

Unity メニュー → `ABI` → `Sign` → `Club Rebrand Tool`

### 推奨ワークフロー

```
1. Sign Source Finder でスキャンして対象を特定する
2. Club Rebrand Tool を開く
3. 置換テクスチャを Project ウィンドウからドラッグ＆ドロップ
4. 「対象スキャン」で結果を確認
5. 「Dry Run (確認)」で Console に変更内容を出力・確認
6. 「Apply Replace」で実際に差し替え
```

### 設定項目

| 設定 | デフォルト | 説明 |
|---|---|---|
| 検索マテリアル名 | `MI_DecalClubPink` | 名前にこの文字列を含むマテリアルを対象にする |
| テクスチャ名フィルタ | (空) | マテリアルが持つテクスチャ名でさらに絞り込む (任意) |
| 置換テクスチャ | (要指定) | 新しく設定するテクスチャ |
| マテリアルを複製してから差し替え | **ON (推奨)** | 元マテリアルをコピーして新ファイルを作成する。元ファイルは変更されない |
| 複製マテリアル名 | `MI_SpaceBarHakusyaku` | 複製ファイルの名前 |
| 複製先ディレクトリ | `Assets/SpaceBarHakusyaku/Materials` | 複製先フォルダ (自動作成) |
| `_BaseMap / _MainTex` 差し替え | ON | URP の BaseColor テクスチャを差し替える |
| `_EmissionMap` 差し替え | ON | 発光テクスチャを差し替える |
| Emission Color を調整する | OFF | ON にすると EmissionColor を HDR カラーピッカーで上書きできる |
| 選択オブジェクトのみに適用 | OFF | ON にするとリストのチェックボックスで個別選択できる |

### 安全策

| 機能 | 説明 |
|---|---|
| **マテリアル複製** | `AssetDatabase.CopyAsset` でファイルコピーを作成。元 `.mat` は一切変更しない |
| **Undo 対応** | Renderer のマテリアル差し替え・マテリアルのテクスチャ変更は Undo でロールバック可能 |
| **確認ダイアログ** | Apply 実行前に内容を確認するダイアログを表示 |
| **Dry Run** | 変更内容を Console に出力するだけで実際の変更は行わない |
| **バックアップ JSON** | 変更内容(差し替え前後のマテリアル名・テクスチャ名・パス)を JSON に保存 |
| **プレイモード無効** | プレイ中は UI 全体が無効になり操作不能 |

### バックアップ出力先

```
Assets/_Reports/ClubRebrandTool/RebrandBackup_YYYYMMDD_HHmmss.json
```

JSON の内容例:
```json
{
  "exportDateTime": "2025-01-15 14:30:00",
  "sceneName": "ABI_Event_Main",
  "sourceMaterial": "MI_DecalClubPink",
  "replacementTexture": "T_SpaceBarHakusyaku_Logo",
  "entries": [
    {
      "timestamp": "2025-01-15 14:30:00",
      "objectName": "Plane (2)",
      "hierarchyPath": "ClubEnvironment/Signs/Plane (2)",
      "materialSlot": 0,
      "originalMaterialName": "MI_DecalClubPink",
      "newMaterialName": "MI_SpaceBarHakusyaku",
      "originalBaseTextureName": "T_ClubLogo_BaseMap",
      "newTextureName": "T_SpaceBarHakusyaku_Logo"
    }
  ]
}
```

### Prefab インスタンスについて

Prefab の子オブジェクトが対象になった場合、変更はシーン上の **Override** として入ります。
Prefab 本体 (`.prefab` ファイル) は変更されません。
Prefab 本体まで変更したい場合は、Hierarchy 上で Prefab を開いて編集するか、
`PrefabUtility.ApplyPropertyOverride` を使った追加対応が必要です (本ツールの対象外)。

---

## ファイル構成

```
Assets/
├── Editor/
│   ├── SignSourceFinderWindow.cs     ← Tool 1
│   ├── ClubRebrandToolWindow.cs      ← Tool 2
│   └── SIGN_TOOLS_README.md          ← このファイル
│
├── _Reports/
│   ├── SignSourceFinder/
│   │   └── SignSourceFinder_YYYYMMDD_HHmmss.csv
│   └── ClubRebrandTool/
│       └── RebrandBackup_YYYYMMDD_HHmmss.json
│
└── SpaceBarHakusyaku/
    └── Materials/
        └── MI_SpaceBarHakusyaku.mat  ← Apply 時に自動作成
```

---

## 既存ツールとの衝突

既存の `ABI` 系ツール (`ABIBuildTools`, `ABIWallTextDiagnostics` 等) との衝突を避けるため:

- クラス名: `SignSourceFinderWindow` / `ClubRebrandToolWindow` (既存と異なる)
- メニュー: `ABI/Sign/` サブメニュー配下 (既存の `ABI/Event/` と分離)
- namespace: 既存に合わせてグローバルスコープ (asmdef なし)

---

## 既知の制限・不明点

- **Timeline 経由の切り替え**: `PlayableDirector` が `MaterialSwitchClip` のようなカスタム Track を使って Material を切り替えている場合、本ツールでは検出できません。疑わしい場合は Timeline ウィンドウで手動確認してください。
- **Shader Graph / VFX Graph**: プロパティ名が通常と異なる場合、テクスチャの置換が意図通りに動作しない可能性があります。Dry Run で確認してください。
- **Material Property Block**: `MaterialPropertyBlock` を使って Runtime に Texture を上書きしているオブジェクトは、Material を差し替えても表示が変わらない場合があります。
- **VideoPlayer の URL モード**: ネットワーク URL を使っている VideoPlayer は `clip` プロパティが null になるため、"(no clip / URL mode)" と表示されます。
