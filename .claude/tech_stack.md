# 技術スタック

## ComfyUILibs

別リポジトリ（サブモジュール）のため、技術スタックは `ComfyUILibs/.claude/tech_stack.md` を参照。

## ComfyUIToolsTemplate

- .NET 8 / WPF（`net8.0-windows7.0`）
- [Wpf.Ui](https://github.com/lepoco/wpfui)（WPF-UI）v4.3.0 — UI フレームワーク
- WPF-UI.DependencyInjection v4.3.0 — DI コンテナ連携（`AddNavigationViewPageProvider` 等）
- CommunityToolkit.Mvvm v8.4.2 — MVVM（`[ObservableProperty]`/`[RelayCommand]`）
- Microsoft.Extensions.Hosting v10.0.1 — DI・ライフサイクル管理（.NET Generic Host）
- Microsoft.Xaml.Behaviors.Wpf v1.1.142
- System.Text.Json v10.0.9

## アーキテクチャ

### ComfyUILibs の参照経路に注意

- 本リポジトリは `ComfyUILibs` を Git submodule として `ComfyUIToolsTemplate/ComfyUILibs/` 配下に持つ（`.gitmodules` 参照）。
- `ComfyUILibs` 自体の開発ルール・技術スタック・クラス図は本 CLAUDE.md ではなく `ComfyUILibs/CLAUDE.md` および `ComfyUILibs/.claude/` 配下（`comfyuilibs_common.md` / `directory_structure.md` / `implementation_status.md` / `tech_stack.md`）に従う。

### 責務の分離

| プロジェクト | 責務 |
|---|---|
| `ComfyUILibs`（submodule、別リポジトリ） | ComfyUI API 通信・ワークフロー制御・設定管理などのビジネスロジック全般。UI・プレゼンテーション層のコードは含まない |
| `ComfyUIToolsTemplate`（本プロジェクト） | GUI のみ。View・ViewModel・UI ヘルパーに限定し、ComfyUI API を直接呼び出さず `ComfyUILibs` の `Services/` を DI 経由で利用する |

**UI に依存しないビジネスロジック（ディレクトリ走査・データ変換・集計処理等）は、原則として `ComfyUILibs` 側に置くべきか、本プロジェクト固有の実装として置くべきかをプロジェクト着手時に検討すること。**

### 起動・DI 構成（`App.xaml.cs`）

- .NET Generic Host（`Host.CreateDefaultBuilder()`）で DI コンテナを構築し、`IHostedService` 実装の `ApplicationHostService` がメインウィンドウ表示を担当する。
- アプリ設定は `ComfyUILibs.Common.Setting<AppConfig>` を DI にシングルトン登録し、実行ディレクトリ直下の `ComfyUIToolsTemplate_setting.json` に永続化する（`Models/AppConfig.cs`）。
- WPF-UI が提供する `IThemeService` / `ITaskBarService` / `ISnackbarService` / `INavigationService` をシングルトン登録し、`MainWindow` が `INavigationWindow` を実装してナビゲーションホストとなる。
- 各ページ（`MainPage` / `DataPage` / `SettingsPage`）とその ViewModel はいずれもシングルトン登録。ページ側で状態を持たせる場合は `INavigationAware`（`OnNavigatedToAsync` / `OnNavigatedFromAsync`）で初期化・保存タイミングを制御する（`SettingsViewModel` が実装例）。

### ViewModel の実装パターン

- MVVM は `CommunityToolkit.Mvvm`（`ObservableObject` / `[ObservableProperty]` / `[RelayCommand]`）。
- `Setting<AppConfig>` はコンストラクター経由で各 ViewModel に注入し、`Config.Data` を直接読み書きする（`MainPageViewModel` / `SettingsViewModel` を参照）。
- 設定値の変更を即時反映したい場合は `partial void On<プロパティ名>Changed(...)` で購読し、`Config.Data` への書き戻しと副作用（テーマ適用など）を行う（`SettingsViewModel.OnSelectedThemeChanged` / `OnSelectedLanguageChanged` が実装例）。
- 多言語化は `ComfyUIRunWorkflow` 側の仕組み（`Helpers/LocalizationManager.cs` + `Resources/Strings.resx` / `Strings.en.resx`）をそのまま移植済み。
  - `LocalizationManager.Instance` はシングルトンで、`CurrentCulture`（`ja` / `en`）の変更時に `PropertyChanged("Item[]")` を発火する。
  - XAML からは `{Binding Source={x:Static helpers:LocalizationManager.Instance}, Path=[キー]}` のインデクサーバインディングで文言を取得する（`SettingsPage.xaml` が実装例）。
  - `ObservableCollection` で構築するナビゲーションメニュー項目（`MainWindowViewModel.MenuItems` 等）は文言バインディングができないため、`LocalizationManager.Instance.PropertyChanged` を購読して `BuildMenuItems()` で再構築する方式を取る（STA スレッドでのみ再構築するガード付き）。
  - 起動時は `ApplicationHostService.StartAsync` が `Config.Data.Language`（既定 `"ja"`）を `LocalizationManager.Instance.CurrentCulture` に適用する。OS ロケールに関わらず既定値に固定するための明示的な処理。
  - `SettingsViewModel.OnSelectedLanguageChanged` で言語切替時に `Config.Data.Language` への保存と `LocalizationManager.Instance.CurrentCulture` の即時反映（再起動不要）を行う。
  - `Resources/Translations.cs` はテンプレート由来の未使用スタブ（`ComfyUIRunWorkflow` 側にも同名の未使用ファイルが残っている）。

## テスト

- `ComfyUIToolsTemplateTests`（xUnit、`ComfyUIRunWorkflowTests` を参考に新設、`ComfyUIToolsTemplate.sln` に追加済み）が存在する。
- 現状のテストは `LocalizationManager` のカルチャ切替・キー解決・フォールバック挙動を検証する `Helpers/LocalizationManagerTests.cs` のみ。
- 実行環境では `dotnet test` が xunit.v3 のテストを検出できない場合がある（`ComfyUILibsTests` でも同様の事象が発生する既知の環境依存事象）。その場合はテストプロジェクトの `bin/**/net8.0-windows7.0/*.exe` を直接実行する（xunit.v3 の in-process ランナー）ことで代替確認できる。
