# 実装状況

## テンプレートの現在の状態

WPF-UI テンプレートから生成した直後の状態に、DI（.NET Generic Host）・設定永続化・多言語化の基盤を追加済み。`MainPage`/`DataPage` はテンプレート由来のサンプル実装（カウンターボタン、ランダムカラー一覧など）のままで、具体的な機能はまだ何も実装されていない。新規プロジェクトはここから業務固有の画面・ロジックを実装していく。

`ComfyUILibs`（別リポジトリ、Git submodule）は ComfyUI との通信・ワークフロー制御に関する共通ロジック（`ComfyUIClient` 等）を提供する。プロジェクト固有のロジック（特定ワークフローの実行ランナー等）を追加する場合も、UI に依存しない部分は `ComfyUILibs` 側に置く。詳細は `ComfyUILibs/.claude/implementation_status.md` を参照。

### 多言語化（実装済み）

`LocalizationManager` + `Strings.resx`/`Strings.en.resx` の仕組みにより、日本語（既定）／英語の切り替えに対応済み。

- `Helpers/LocalizationManager.cs`、`Resources/Strings.resx`・`Strings.en.resx`・`Strings.cs` を用意済み。
- `Services/ApplicationHostService.cs` で起動時に `Config.Data.Language` から表示言語を適用。
- `ViewModels/Pages/SettingsViewModel.cs` の言語切替（`OnSelectedLanguageChanged`）で再起動不要に即時反映。
- `ViewModels/Windows/MainWindowViewModel.cs` のナビゲーションメニュー項目（`MenuItems`/`FooterMenuItems`/`TrayMenuItems`）は `BuildMenuItems()` で `LocalizationManager` から構築し、言語切替時に再構築する。
- `Views/Pages/SettingsPage.xaml` のラベルは `LocalizationManager` へのインデクサーバインディングで表示する。
- 現時点で翻訳キーを用意しているのは `MainWindow_*`（ホーム／データ／設定メニュー、トレイメニュー）と `Settings_*`（設定ページの見出し・ラベル）のみ。新規画面・ViewModel を追加するたびに `Strings.resx`/`Strings.en.resx` へキーを追加していくこと。
- `ComfyUIToolsTemplateTests`（xUnit）プロジェクトに `Helpers/LocalizationManagerTests.cs` があり、カルチャ切替・キー解決・フォールバックを検証済み。

## 新規プロジェクトを始める際の手順

1. GitHub の `Use this template` からリポジトリを複製する。
2. ソリューション名・csproj・フォルダ名・namespace・設定ファイル名（`ComfyUIToolsTemplate_setting.json` 等）に含まれる `ComfyUIToolsTemplate` を新プロジェクト名に置き換える（`.sln` / `.csproj` / 各 `.cs` の namespace / `app.manifest` の `assemblyIdentity` / `App.xaml.cs` の設定ファイルパス）。
3. `CLAUDE.md` および `.claude/` 配下のドキュメント（本ファイル含む）を、新規プロジェクトの概要・実装ロードマップに書き換える。
4. `Models/AppConfig.cs` にプロジェクト固有の設定項目を追加する。
5. `MainPage`/`DataPage` をプロジェクト固有の画面に置き換える。
