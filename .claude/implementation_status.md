# 実装状況

## 現在の状態

`ComfyUIToolsTemplate` テンプレートから作成した直後の状態で、チャットボットとしての機能はまだ何も実装されていない。

- WPF-UI + DI（.NET Generic Host）+ MVVM（CommunityToolkit.Mvvm）+ 設定の永続化 + 多言語化（日本語／英語）の基盤はテンプレート由来で実装済み。
- 名前はまだ `ComfyUIToolsTemplate` のまま（ソリューション・csproj・フォルダ・namespace・設定ファイル名）。
- `ComfyUILibs` submodule が残っており（未初期化）、以下が依存している。本プロジェクトでは不要なため削除する。
  - `ComfyUILibs.Common.Setting<T>`（設定の JSON 永続化）: `App.xaml.cs`・`ApplicationHostService`・各 ViewModel・テスト
  - `ComfyUILibs.Base.ObservablePoint` / `ObservableSize`: `Models/AppConfig.cs`・`AppConfigTests`
- `DiscordBotLib` submodule は追加済みだが、Initial commit（`LICENSE` / `.gitignore`）のみで中身は空。
- `OllamaLib` リポジトリは未作成。
- `MainPage` / `DataPage` はテンプレート由来のサンプル（カウンター、ランダムカラー一覧）のまま。

### テンプレートから引き継いだ実装済み機能

- **多言語化**: `Helpers/LocalizationManager.cs` + `Resources/Strings.resx`（日本語、既定）/ `Strings.en.resx`（英語）。起動時は `ApplicationHostService` が `Config.Data.Language` を適用し、設定画面で切り替えると再起動なしで即時反映される。翻訳キーは現在 `MainWindow_*` / `Settings_*` のみ。新しい画面・ViewModel を追加するたびにキーを追加すること。
- **設定の永続化**: `Setting<AppConfig>` を DI にシングルトン登録し、実行ディレクトリ直下の JSON に保存する（ウィンドウ位置・サイズ・状態・テーマ・ペイン開閉・言語）。
- **テスト**: `ComfyUIToolsTemplateTests`（xUnit v3）に `LocalizationManager` / `AppConfig` / 各 ViewModel のテストがある。

## 実装ロードマップ

### フェーズ 0: 基盤整理

- [ ] `Setting<T>`・`ObservablePoint`・`ObservableSize` を本リポジトリへ移植する（参考: `E:\CS_project\ComfyUITools\ComfyUIRunWorkflow\ComfyUILibs\ComfyUILibs\Common\Setting.cs`・`Base\`）。対応するテストも移植する。
- [ ] `ComfyUILibs` submodule を削除する（`.gitmodules`・`.sln`・`.csproj` の参照、`using ComfyUILibs.*` を取り除く）。
- [ ] `ComfyUIToolsTemplate` を `DiscordLLMChatBot` にリネームする（`.sln` / `.csproj` / フォルダ名 / 各 `.cs`・`.xaml` の namespace / `app.manifest` の `assemblyIdentity` / `App.xaml.cs` の設定ファイル名 `DiscordLLMChatBot_setting.json` / テストプロジェクト名 `DiscordLLMChatBotTests`）。
- [ ] ドキュメント（本ファイル・`tech_stack.md`・`directory_structure.md`・`CLAUDE.md`）を実態に合わせて更新する。

### フェーズ 1: DiscordBotLib（別リポジトリ）

- [ ] クラスライブラリ・テストプロジェクト・`CLAUDE.md` 一式を作成する。
- [ ] Discord.Net を用いたボットクライアント（ログイン・接続・切断、接続状態の通知）を実装する。
- [ ] メッセージ受信イベント（ボットへのメンション・DM などの応答対象判定）を実装する。
- [ ] メッセージ送信（2000 文字を超える応答の分割送信、応答生成中の入力中表示）を実装する。
- [ ] 本リポジトリの `.sln` に追加し、アプリから参照する。

### フェーズ 2: OllamaLib（別リポジトリ、新規作成）

- [ ] リポジトリを作成し、本リポジトリに submodule として追加する。
- [ ] `POST /api/chat` によるチャット応答取得（会話履歴・システムプロンプト対応）を実装する。
- [ ] `GET /api/tags`（モデル一覧）と `GET /api/version`（接続確認）を実装する。
- [ ] 本リポジトリの `.sln` に追加し、アプリから参照する。

### フェーズ 3: チャットボット本体（本リポジトリ）

- [ ] 受信メッセージ → Ollama 問い合わせ → Discord 返信 の流れを制御するサービスを実装する。
- [ ] 会話履歴をチャンネル（または DM）単位で保持する（保持件数の上限、リセット手段を用意する）。
- [ ] 例外発生時（Ollama 未起動・タイムアウト等）に、Discord 側へエラーメッセージを返しつつログへ記録する。

### フェーズ 4: GUI（本リポジトリ）

- [ ] `AppConfig` に設定項目を追加する（Discord ボットトークン、Ollama URL、モデル名、システムプロンプト、会話履歴の保持件数など）。
- [ ] 設定画面に上記の編集 UI を追加する（モデルは `GET /api/tags` から選択、トークンはマスク表示、Ollama 接続確認ボタン）。
- [ ] `MainPage` をボット制御画面（起動・停止、接続状態表示）に置き換える。
- [ ] `DataPage` をログ画面（受信・応答・エラーのログ一覧）に置き換える。
- [ ] 追加した画面の文言を `Strings.resx` / `Strings.en.resx` に追加する。

## 仕様上の未決事項

以下は実装着手時にユーザーに確認すること。

- ボットの応答トリガー（メンションのみ／DM のみ／特定チャンネルの全メッセージ など）
- ストリーミング応答を Discord 側でどう見せるか（メッセージの逐次編集 or 完了後に一括送信）
- スラッシュコマンド（会話履歴のリセット、モデル切り替え等）を用意するかどうか
- 会話履歴をアプリ終了後も永続化するかどうか
