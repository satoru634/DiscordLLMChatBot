# 実装状況

## 現在の状態

`ComfyUIToolsTemplate` テンプレートから作成し、計画していたフェーズ 0〜5（基盤整理、`DiscordBotLib`、`OllamaLib`、チャットボット本体、GUI、仕上げ）をすべて終えた状態。実際の Discord・Ollama での動作確認（`doc/manual_test_checklist.md` の全 58 項目）も完了している。続けて、仕様書 7 章の拡張機能（スラッシュコマンド・システムプロンプトのプリセット・LLM が使えるツール・MCP プラグイン）をフェーズ 6〜9 で実装し、フェーズ 10 で仕上げ（プラグイン開発者向けのドキュメントとサンプル、利用ガイド・チェックリストの見直し、実環境での動作確認）を行った。チェックリストの全 144 項目を確認し、計画していた拡張機能の作業もすべて終えている（下記「拡張機能のロードマップ」）。

- WPF-UI + DI（.NET Generic Host）+ MVVM（CommunityToolkit.Mvvm）+ 設定の永続化 + 多言語化（日本語／英語）の基盤はテンプレート由来で実装済み。
- 名前は `DiscordLLMChatBot` にリネーム済み（ソリューション・csproj・フォルダ・namespace・`app.manifest`・設定ファイル名 `DiscordLLMChatBot_setting.json`・ウィンドウタイトル）。
- テンプレートが依存していた `ComfyUILibs` submodule は削除済み。使っていた `Setting<T>` / `JsonLoader` / `ObservablePoint` / `ObservableSize` は本リポジトリへ移植済み。
- `DiscordBotLib` submodule に、Discord.Net を用いたボットクライアント・応答対象の判定・本文の加工・応答の分割送信を実装済み。例外メッセージは日本語・英語に対応している。`.sln` に追加し、アプリから参照している。詳細は `DiscordBotLib/.claude/implementation_status.md` を参照。
- `OllamaLib` submodule に、Ollama REST API クライアント（チャット応答・モデル一覧の取得、思考部分の除去、タイムアウト、エラーの分類）を実装済み。例外メッセージは日本語・英語に対応している。`.sln` に追加し、アプリから参照している。詳細は `OllamaLib/.claude/implementation_status.md` を参照。
- フェーズ 3 で、ログ（`BotLogService`）、会話履歴（`ConversationHistoryStore`）、トークンの暗号化（`TokenProtector`）、応答の流れの制御（`ChatBotService`）、ボットの起動・停止と起動時の処理（`BotControlService`）を実装し、すべて DI に登録した。
  - アプリの起動時に、古いログの削除と自動起動（設定で有効な場合）が行われる。アプリの終了時（メインウィンドウを閉じたとき）には、ボットを停止してから終了する。
  - 手動でのボットの起動・停止は、ボット制御画面から行う。
- フェーズ 4 のうち、`AppConfig` へのボット関連の設定項目（`BotSettingData`）の追加と、設定画面（トークン・自動起動・Ollama の URL・モデル一覧・システムプロンプト・履歴件数・ログの保持日数）、ボット制御画面（起動・停止、状態・エラー・不足している設定の表示）、ログ画面（日付の選択、新しい順の一覧、今日のログの自動追加、種別ごとのアイコンと色）を実装済み（フェーズ 4 完了）。
  - 設定画面でトークンとモデルを設定し、ボット制御画面から起動すれば、実際の Discord で応答する（実環境での動作確認済み）。
- テンプレート由来の `MainPage`（カウンター）はボット制御画面（`BotControlPage`）に、`DataPage`（ランダムカラー一覧）はログ画面（`LogPage`）に置き換え済み。サンプル用のモデル `DataColor` も削除した。

### テンプレートから引き継いだ実装済み機能

- **多言語化**: `Helpers/LocalizationManager.cs` + `Resources/Strings.resx`（日本語、既定）/ `Strings.en.resx`（英語）。起動時は `ApplicationHostService` が `Config.Data.Language` を適用し、設定画面で切り替えると再起動なしで即時反映される。翻訳キーは、画面ごとの接頭辞（`MainWindow_*` / `Settings_*` / `BotControl_*` / `LogPage_*` / `Presets_*` / `ToolsCommands_*` / `Plugins_*`）と、ボットが使う文言の接頭辞（`ChatBot_*` / `BotLog_*` / `BotRequirement_*` / `BotSetting_*` / `Command_*` / `Preset_*` / `Plugin_*`）で分けている。新しい画面・ViewModel を追加するたびに、日本語・英語の両方にキーを追加すること。
- **設定の永続化**: `Setting<AppConfig>` を DI にシングルトン登録し、実行ディレクトリ直下の JSON に保存する（ウィンドウ位置・サイズ・状態・テーマ・ペイン開閉・言語、ボット関連の設定）。
- **テスト**: `DiscordLLMChatBotTests`（xUnit v3）に `LocalizationManager` / `AppConfig` / 各 ViewModel / `Setting` / `JsonLoader` / `ObservablePoint` / `ObservableSize` / `BotLogEntry` / `BotLogService` / `ConversationHistoryStore` / `TokenProtector` / `ChatBotService` / `BotSettingData` / `ChatBotSettings` / `BotControlService` / `BotControlViewModel` / `LogViewModel` / `UiThread` / `FeaturePermission` / `PermissionContext` / `BuiltInPermissions` / `PermissionEvaluator` / `PermissionService` / `SlashCommandService` / `CommandRegistrationService` / `ResetCommandHandler` / `ModelCommandHandler` / `ToolsAndCommandsViewModel` / `SelectableItem` / `PromptPreset` / `PresetService` / `PresetCommandHandler` / `PresetsViewModel` / `ToolService` / `ModelCapabilityCache` / `CurrentTimeTool` / `ToolsCommandHandler` / `ModelListItem` / `PluginService` / `PluginChatTool` / `PluginCommandOptions` / `PluginCommandHandler` / `PluginListItem` / `PluginSettingItem` / `PluginsViewModel` のテスト（ツールのログは `ChatBotServiceToolTests`・`BotLogServiceTests`）と、各画面（`SettingsPage` / `BotControlPage` / `LogPage` / `PresetsPage` / `ToolsAndCommandsPage` / `PluginsPage`）の XAML を実際に読み込むテストがある。

## 実装ロードマップ

### フェーズ 0: 基盤整理

- [x] `Setting<T>`・`ObservablePoint`・`ObservableSize` を本リポジトリへ移植する（`Setting<T>` が依存する `JsonLoader` も含む）。対応するテストも移植し、`using ComfyUILibs.*` を移植先の名前空間に置き換えた。
- [x] `ComfyUILibs` submodule を削除する（`.gitmodules`・`.sln`・`.csproj` の参照を取り除いた）。
- [x] `ComfyUIToolsTemplate` を `DiscordLLMChatBot` にリネームする（`.sln` / `.csproj` / フォルダ名 / 各 `.cs`・`.xaml` の namespace / `app.manifest` の `assemblyIdentity` / `App.xaml.cs` の設定ファイル名 `DiscordLLMChatBot_setting.json` / テストプロジェクト名 `DiscordLLMChatBotTests`）。
- [x] ドキュメント（本ファイル・`tech_stack.md`・`directory_structure.md`・`CLAUDE.md`）を実態に合わせて更新する。

各項目の詳細は仕様書（`specification.md`）の該当章を参照すること。

### フェーズ 1: DiscordBotLib（別リポジトリ）

- [x] クラスライブラリ・テストプロジェクト・`CLAUDE.md` 一式を作成する。
- [x] Discord.Net を用いたボットクライアントを実装する（ログイン・接続・切断、接続状態の通知。仕様 3.2）。
- [x] メッセージ受信イベントを実装する（メンション・DM の応答対象判定、メンションの除去・置換、表示名の解決。仕様 2.1・2.2・2.4）。
- [x] メッセージ送信を実装する（返信／通常送信、2000 文字での分割、入力中表示、メンション通知の抑止。仕様 2.5）。
- [x] 本リポジトリの `.sln` に追加し、アプリから参照する。
- [x] 例外メッセージを日本語・英語に対応させる（アプリから `CultureInfo` を渡す。仕様 2.8）。

### フェーズ 2: OllamaLib（別リポジトリ、新規作成）

- [x] リポジトリを作成し、本リポジトリに submodule として追加する。
- [x] `POST /api/chat` によるチャット応答取得を実装する（タイムアウト・キャンセル対応、思考部分の除去。仕様 2.4・2.6・2.8）。`think` パラメーターの扱いは Ollama 0.35.1 の挙動を確認して決定し、仕様 2.6 に反映した。
- [x] `GET /api/tags` によるモデル一覧取得を実装する（仕様 3.6）。
- [x] 例外メッセージを日本語・英語に対応させる（仕様 2.8）。
- [x] 本リポジトリの `.sln` に追加し、アプリから参照する。

### フェーズ 3: チャットボット本体（本リポジトリ）

- [x] ログの記録・読み込み・古いログの削除を実装する（JSON Lines、日付ごとのファイル。仕様 4 章）。`BotLogService`（`IBotLogService`）として実装し、DI に登録した。
  - 起動時の古いログの削除と、削除した件数のシステムログへの記録は、`BotControlService.RunStartupAsync` で行う（「ボットの起動・停止と状態管理、自動起動」のタスクで実装済み）。保持日数の設定項目は `AppConfig.BotSetting.LogRetentionDays`（既定 30 日）。
- [x] 会話履歴をチャンネル単位で保持する仕組みを実装する（仕様 2.3）。`ConversationHistoryStore`（`IConversationHistoryStore`）として実装し、DI に登録した。発言と応答を組で追加する（`AddExchange`）ため、応答の生成に失敗した発言は呼び出し側が追加しなければ履歴に残らない。
- [x] 受信 → Ollama 問い合わせ → 返信の流れを制御するサービスを実装する（チャンネル単位の逐次処理、エラー時の返信。仕様 2.4〜2.8）。`ChatBotService`（`IChatBotService`）として実装した。Discord に返すエラーメッセージの文言（`ChatBot_Error*`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 設定値は `Func<ChatBotSettings>` で受け取る。`App.xaml.cs` で `ChatBotSettings.From(設定ファイルのボット設定, 表示言語)` を渡して DI に登録し、`BotControlService` が `IDiscordBotClient.MessageReceived` を `Enqueue` につないでいる。
- [x] ボットの起動・停止と状態管理、自動起動を実装する（仕様 3.2・3.3）。起動時と言語の切り替え時に、ライブラリへ表示言語（`CultureInfo`）を渡す（仕様 2.8）。`BotControlService`（`IBotControlService`）として実装し、`ApplicationHostService`（起動時の処理・言語の追従）と `MainWindow`（終了前の停止）に組み込んだ。
  - 状態は、アプリ独自の列挙型（当初予定していた `BotState`）を作らず、`DiscordBotLib` の `BotConnectionState` をそのまま使う（仕様 3.2 の 5 つの状態と 1 対 1 で対応するため）。
  - システムログの文言（`BotLog_*`）、不足している設定の名前（`BotRequirement_*`）、起動できないときのメッセージ（`BotControl_MissingSettings`）を `Strings.resx` / `Strings.en.resx` に追加した。
- [x] Discord トークンの DPAPI による暗号化・復号を実装する（仕様 3.5）。`TokenProtector`（`ITokenProtector`）として実装し、DI に登録した。暗号化したトークンは `AppConfig.BotSetting.EncryptedDiscordToken` に保存する。

### フェーズ 4: GUI（本リポジトリ）

- [x] `AppConfig` に設定項目を追加する（仕様 3.4）。ボット関連の設定を `BotSettingData`（`AppConfig.BotSetting`）としてまとめた。フェーズ 3 のタスク 4 で設定値が必要になるため、先に実装した。
- [x] 設定画面に編集 UI を追加する（トークンのマスク入力、モデル一覧の取得と選択。仕様 3.4・3.6）。入力方法の詳細（保存済みトークンを表示しない、URL が不正な間は保存しない、システムプロンプトの既定値を表示言語に合わせる、数値の丸めなど）を仕様 3.4 に追記したうえで実装した。
  - 画面の文言（`Settings_*`）と、英語の既定のシステムプロンプト（`BotSetting_DefaultSystemPrompt`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 画面の見た目（レイアウト）は、XAML の読み込みテストでは確認できないため、実環境での動作確認（`doc/manual_test_checklist.md` の 1 章）で確認した。
- [x] `MainPage` をボット制御画面に置き換える（仕様 3.2）。`BotControlPage` / `BotControlViewModel` として新設し、`MainPage` / `MainPageViewModel` とそのテストは削除した。エラーの原因の表示・起動失敗時の通知・処理中のボタンの無効化・画面表示ごとの不足設定の更新を仕様 3.2 に追記したうえで実装した。
  - 画面の文言（`BotControl_*`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 画面の見た目（レイアウト・状態の色分け）は、XAML の読み込みテストでは確認できないため、実環境での動作確認（`doc/manual_test_checklist.md` の 1 章）で確認した。
- [x] `DataPage` をログ画面に置き換える（仕様 4.4）。`LogPage` / `LogViewModel` として新設し、`DataPage` / `DataViewModel` / `DataColor` とそのテストは削除した。今日の日付を常に選択肢に含めること・再読み込み・1 件ごとの表示項目・メニュー名を仕様 4.4 に追記したうえで実装した。
  - 画面の文言（`LogPage_*`）を追加し、メニュー名の文言を `MainWindow_MenuData`（データ）から `MainWindow_MenuLog`（ログ）に置き換えた。
  - UI スレッドに戻して実行する処理を `Helpers/UiThread` に切り出し、ボット制御画面とログ画面で共用した。
  - 画面の見た目（レイアウト・種別の色分け）は、XAML の読み込みテストでは確認できないため、実環境での動作確認（`doc/manual_test_checklist.md` の 1 章）で確認した。
- [x] 追加した画面の文言と、Discord に送るエラーメッセージの文言を `Strings.resx` / `Strings.en.resx` に追加する（各画面・各タスクの実装とあわせて追加済み）。

### フェーズ 5: 仕上げ

- [x] 利用者向けドキュメント（`doc/`）を作成する（事前準備の手順、ログ保存についての注意。仕様 4.5・5 章）。`doc/user_guide.md`（利用ガイド: 事前準備・初期設定・使い方・設定項目・ログ・トラブルシューティング・ファイルの保存場所・制限事項）として作成した。
- [x] 実際の Discord・Ollama と接続して動作確認を行う。確認項目は `doc/manual_test_checklist.md` にまとめた（画面の見た目、設定、起動・停止、応答、会話履歴、エラー、停止・再接続、ログ）。全 58 項目を確認した。期待どおりでなかった 1 件（無効なトークンで起動すると「接続中」のまま止まる）は修正し、再確認済み（「既知の課題」の「解決済み」を参照）。

## 拡張機能のロードマップ（計画中）

仕様書 7 章の拡張機能（スラッシュコマンド・システムプロンプトのプリセット・LLM が使えるツール・MCP プラグイン）を、次のフェーズで段階的に実装する。フェーズ 6〜8 はプラグインの仕組みがなくても完結し、それぞれ単独で使える機能になる。各フェーズの着手時に、仕様書 7 章の該当部分を見直して確定させる。

### フェーズ 6: スラッシュコマンドと権限の基盤

- [x] `DiscordBotLib` に、スラッシュコマンドの登録（ギルドコマンド）・受信・遅延応答・オートコンプリートと、ボットが参加しているサーバー・チャンネル・ロールの一覧の取得を追加する（仕様 7.2・7.8）。受信メッセージにも、発言者のロール・管理者かどうか・スレッドの親チャンネルを追加した（仕様 7.5 の判定用）。
  - 実環境で、コマンドの登録・削除（`bot` のスコープで招待したボットでも登録できた）、オートコンプリート、受信、遅延応答から結果への差し替え、追加のメッセージ、サーバー・チャンネル・ロールの一覧を確認した。スレッドの親チャンネルと、コマンドを実行した人のロールの取得は、タスク 6-4 の後の動作確認で確認した。メッセージの発言者のロール（`IIncomingMessage.AuthorRoleIds`）は、タスク 8-3 の後の動作確認（ツールの使えるロールの確認）で確認した。
- [x] ツールとコマンドの権限（有効・無効、チャンネル、ロール、DM）の設定と判定を実装する（仕様 7.5）。保存の形式・既定値・判定の手順を仕様 7.5.1・7.5.2 に追記したうえで実装した。
  - 権限は `AppConfig.PermissionSetting`（`PermissionSettingData`）に、ツールとコマンドを別々に名前ごとに保存する。読み書きと判定は `PermissionService`（`IPermissionService`）で行い、DI に登録した。判定そのものは `PermissionEvaluator`、組み込みのツール・コマンドの名前と既定値は `BuiltInPermissions` にまとめた。
  - まだアプリの処理からは使っていない（コマンドの処理は次のタスク、ツールはフェーズ 8、設定画面はタスク 6-4 で組み込む）。
- [x] 組み込みコマンド `/reset`・`/model` を実装する（仕様 7.2.2）。あわせて、コマンドの受け付け（権限の確認・各コマンドへの振り分け）と、選んだサーバーへの登録を実装した。登録のタイミング・失敗時の扱い、各コマンドの応答の詳細を仕様 7.2.1・7.2.2 に追記したうえで実装した。
  - コマンドの受け付けは `SlashCommandService`（`ISlashCommandService`）、登録は `CommandRegistrationService`（`ICommandRegistrationService`）、各コマンドは `Services/Commands/` の `ResetCommandHandler` / `ModelCommandHandler`（`ISlashCommandHandler`）として実装し、DI に登録した。`BotControlService` が受信イベントと、登録し直しのきっかけ（稼働中になった・表示言語や登録先のサーバーが変わった）をつないでいる。
  - 登録先のサーバーは `BotSettingData.CommandGuildIds` に保存する（選ぶ画面はタスク 6-4）。
  - `/reset` で生成中の応答が履歴に残らないよう、会話履歴に版（`IConversationHistoryStore.GetVersion`）を設け、`ChatBotService` は生成を始めた時点の版で追加するようにした。
  - `/model` での変更が設定画面に反映されるよう、`SettingsViewModel` がボット設定の変更を購読するようにした。設定ファイルへの保存（`Setting<T>.Save`）は、複数のスレッドから呼ばれても書き込みが重ならないようにした。
  - 文言（`Command_*`、`BotLog_ModelChangedByCommand`、`BotLog_CommandsRegistered`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 利用ガイド・動作確認チェックリストへの追記と、実環境での確認（スレッドの親チャンネル・発言者のロールの取得を含む）は、登録先のサーバーを選ぶ画面ができるタスク 6-4 のあとに行う。
- [x] 「ツールとコマンド」画面を新設し、スラッシュコマンドの登録先サーバーの選択と、ツール・コマンドの権限の設定を行えるようにする（仕様 7.2.1・7.5.3）。登録先のサーバーの選択は、権限の設定と同じく Discord から取得したサーバーの一覧を使うため、設定画面ではなくこの画面に置く。画面の詳細を仕様 7.5.3 に追記したうえで実装した。
  - `ToolsAndCommandsPage` / `ToolsAndCommandsViewModel` として新設し、ナビゲーションメニューの「ログ」の下に置いた。チェックボックスの項目（`SelectableItem` / `SelectableGroup`）と一覧の項目（`FeatureListItem`）を `Models/SelectableItem.cs` に置いた。
  - サーバーの一覧を画面から取得できるよう `IBotControlService.GetGuilds` を、コマンドの一覧を取得できるよう `ISlashCommandService.CommandNames` を追加した。
  - チャンネル・ロールを 1 つ変えるたびに全サーバーへ登録し直さないよう、`CommandRegistrationService` は登録するコマンド（有効なコマンド）が変わったときだけ登録し直すようにした（仕様 7.2.1 に追記）。
  - 画面の文言（`ToolsCommands_*`、`MainWindow_MenuToolsCommands`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 利用ガイドに、スラッシュコマンドの使い方（5.5）と権限の設定（5.6）、トラブルシューティング・制限事項を追記した。動作確認チェックリストに「9. スラッシュコマンドと権限」を追加し、実環境で全項目を確認した。

### フェーズ 7: システムプロンプトのプリセット

- [x] プリセットの管理（追加・編集・複製・削除、既定のプリセット、チャンネルごとの割り当て）と、既存の「システムプロンプト」設定からの移行を実装する（仕様 7.3）。項目の制限・適用の順序（スレッドは親チャンネルの割り当てを引き継ぐ）・履歴を消去する条件・移行の手順を仕様 7.3.1〜7.3.3 に追記したうえで実装した。
  - プリセットは `PromptPreset`、設定は `AppConfig.PresetSetting`（`PresetSettingData`）に保存する。管理と割り当ては `PresetService`（`IPresetService`）で行い、DI に登録した。
  - 応答の処理は、発言の場所から決めたプリセットの本文をシステムプロンプトとして使う（`ChatBotService` の設定値の取得元を、発言を受け取る `Func<IIncomingMessage, ChatBotSettings>` に変えた）。
  - 以前の設定項目 `BotSettingData.SystemPrompt` は、移行用に読み込むだけにした（移行後は null にして書き出さない）。
  - プリセットの管理画面（タスク 7-3）ができるまでは、設定画面の「システムプロンプト（既定のプリセット）」で既定のプリセットの本文を編集する。
  - 文言（`Preset_*`）を `Strings.resx` / `Strings.en.resx` に追加した。
- [x] 組み込みコマンド `/preset` を実装する（仕様 7.2.2）。表示の内容・切り替えの応答・既定のプリセットを選んだ場合の扱い（割り当てを解除して既定に従う）・オートコンプリートを仕様 7.2.2 に追記したうえで、`Services/Commands/PresetCommandHandler` として実装し、DI に登録した（`/reset` の次に登録する）。
  - 文言（`Command_Preset_*`、`BotLog_PresetChangedByCommand`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - プリセットを追加する画面がタスク 7-3 でできるまでは「標準」しかないため、実環境での確認は 7-3 の後に行う。
- [x] 「プリセット」画面を新設し、プリセットの管理と割り当ての確認・解除を行えるようにする（仕様 7.3.4）。一覧と複数行の編集欄が必要なため、設定画面ではなく専用の画面にし、設定画面の「システムプロンプト」は廃止する。画面の詳細を仕様 7.3.4 に追記したうえで実装した。
  - `PresetsPage` / `PresetsViewModel` として新設し、ナビゲーションメニューの「ログ」と「ツールとコマンド」の間に置いた。一覧・割り当ての項目は `Models/PresetListItem.cs`（`PresetListItem` / `PresetAssignmentItem`）。
  - 削除の確認に、WPF-UI の `IContentDialogService`（`ContentDialogService`）を DI に登録し、`MainWindow` の `RootContentDialog` を表示先にした。ViewModel は確認の関数を受け取るだけにしている（テストでは差し替える）。
  - 設定画面から「システムプロンプト」と「既定に戻す」を取り除き（`SettingsViewModel` は `IPresetService` を使わなくなった）、文言（`Settings_SystemPrompt*`）も削除した。
  - 画面の文言（`Presets_*`、`Preset_NewName`、`MainWindow_MenuPresets`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 利用ガイドにプリセットの使い方（5.7）を追記し、動作確認チェックリストの「10. プリセット」に画面の確認項目を加えた。7-1・7-2 の分も含め、10 章の全項目を実環境で確認した。
  - 実環境での確認で、期待どおりでなかった点を修正した（仕様 7.2.2・7.3.2 に追記）。
    - Discord はコマンドを選ぶと `name` の候補を開き、Enter で先頭の候補を選ぶため、`/preset` を名前なしで実行できなかった。`name` が空欄のときは、候補の先頭に「（使用中のプリセットと一覧を表示）」（`/model` は「（使用中のモデルと一覧を表示）」）を置き、それを選んだ場合は名前を省略した場合と同じに扱うようにした（値は `Services/Commands/CommandChoices.ShowListValue`）。合わせて、オートコンプリートの候補を作る処理（`ISlashCommandHandler.GetAutocompleteChoicesAsync`）に表示言語を渡すようにした。
    - 「既定にする」の後も、チャンネル・DM が前のプリセットの口調で応答した。システムプロンプトは切り替わっていたが、前のプリセットでの会話が履歴に残っていて、モデルがその口調を引き継いでいた。既定のプリセットを変えたときは、自身に割り当てがあるチャンネル以外の会話履歴を消去するようにした（`IConversationHistoryStore.ClearAllExcept`）。

### フェーズ 8: LLM が使えるツール

- [x] `OllamaLib` に、ツール付きの問い合わせ（`tools` / `tool_calls`）とモデルの機能（`capabilities`）の取得を追加する（仕様 7.4・7.8）。Ollama 0.40.12 で確認した挙動（ツールに対応していないモデルに `tools` を渡すと HTTP 400）と、機能を確認できない場合の扱いを仕様 7.4.2 に追記したうえで実装した。
  - `IOllamaClient` に、ツール付きの `ChatAsync` のオーバーロードと `GetModelCapabilitiesAsync` を追加した。ツールの定義・呼び出しは `ToolDefinition` / `ToolCall`、ツールの実行結果は `ChatRole.Tool` のメッセージ（`ChatMessage.ToolResult`）で扱う。詳細は `OllamaLib/.claude/tech_stack.md` を参照。
  - アプリからはまだ使っていない（ツールを使った応答の流れはタスク 8-2 で組み込む）。テスト用の `FakeOllamaClient` だけ、新しいメソッドに対応させた。
  - 実際の Ollama 0.40.12 で、モデルの機能の取得と、ツールに対応していないモデルへのツール付きの問い合わせ（HTTP 400）を確認した。ツールに対応したモデル（`gemma4:12b`）で、`tool_calls` の受け取り（同じツールを 1 回の応答で複数回呼ぶ場合を含む）、実行結果の送り返しと最終的な本文の受け取りも確認した。
  - Ollama は `tool_calls` に呼び出しの ID（`id`）を付けて返すため、`ToolCall.Id` として受け取り、実行結果（`ChatMessage.ToolResult(ToolCall, string)`）に `tool_call_id` として付けて送り返す。同じツールを複数回呼ばれても、どの呼び出しの結果かを示せる。
- [x] ツールを使った応答の流れ（呼び出しの繰り返し、回数の上限、タイムアウト、結果の切り詰め、使用したツールの表示）を実装する（仕様 7.4.1）。ツールを渡す条件・回数の数え方・上限を超えた呼び出しと渡していないツールの扱い・結果の文言・使用したツールの表示の形を仕様 7.4.1 に、設定項目（ツールを呼べる回数・使用したツールの表示）を仕様 3.4 に追記したうえで実装した。
  - ツール 1 つは `Services/Tools/IChatTool`（名前・定義・実行）として実装し、DI に登録する。権限での絞り込みは `ToolService`（`IToolService`）、モデルがツールに対応しているかどうかの確認（5 分間覚える）は `ModelCapabilityCache`（`IModelCapabilityCache`）で行い、どちらも DI に登録した。
  - 応答の流れは `ChatBotService` に組み込んだ。設定値（`ChatBotSettings`）に、ツールを呼べる回数・使用したツールの表示・タイムアウト（30 秒）・結果の最大の長さ（8000 文字）を加えた。タイムアウトと最大の長さは固定値（設定項目にしない）。
  - 設定画面に「ツール」の項目（ツールを呼べる回数、使用したツールを応答に表示する）を加え、`BotSettingData.ToolCallLimit` / `ShowUsedTools` に保存する。
  - 文言（`ChatBot_UsedTools`・`ChatBot_ToolResult*`・`ChatBot_ErrorEmptyResponseAfterTools`・`Settings_Tool*`・`Settings_ShowUsedToolsLabel`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - まだ DI に登録したツールはない（組み込みツール `get_current_time` はタスク 8-3 で追加する）。そのため、アプリの応答は今のところ従来と変わらない。
  - 実際の Ollama 0.40.12（`gemma4:12b`）で、テスト用のツールを渡した `ChatBotService` を動かし、ツールの実行と結果を使った応答、同じツールの複数回の呼び出し、ツールの失敗、回数の上限（上限を超えた呼び出しは実行せず、最後はツールを渡さずに応答）、ツールが不要な発言、使用したツールの表示を確認した。
- [x] 組み込みツール `get_current_time` と、組み込みコマンド `/tools` を実装する（仕様 7.2.2・7.4.3）。あわせて、設定画面のモデルの選択肢にツールへの対応を表示した（仕様 7.4.2）。`/tools` の応答、`get_current_time` の説明と結果の形、モデルの選択肢での表示の詳細を仕様 7.2.2・7.4.2・7.4.3・3.6 に追記したうえで実装した。
  - `get_current_time` は `Services/Tools/CurrentTimeTool`（`TimeProvider` から現在時刻とタイムゾーンを取得）、`/tools` は `Services/Commands/ToolsCommandHandler` として実装し、DI に登録した（`/tools` は `/model` の次）。`/tools` は、発言のときと同じ `IToolService.GetAvailableTools` で絞り込み、使用中のモデルがツールに対応していなければその旨を添える。
  - 「ツールとコマンド」画面の一覧に、コマンドに続けてツールを加えた（`IToolService.ToolNames`）。ツールを選ぶと「DM で使えるか」が表示される。
  - 設定画面のモデルの選択肢を `Models/ModelListItem`（モデル名とツールへの対応）にし、一覧の取得後に `IModelCapabilityCache` で各モデルを確認して「ツール対応」を表示する。選んでいるモデルが対応していない場合は、選択欄の下に案内を表示する。
  - 文言（`Tool_CurrentTime_*`・`Command_Tools_*`・`Settings_ModelTools*`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 利用ガイドに、ツールを使った応答（5.8）と `/tools`・ツールの権限・モデルの表示・トラブルシューティング・制限事項を追記した。動作確認チェックリストに「12. ツール」を追加し、実環境で全項目を確認した（メッセージの発言者のロールの取得の確認を兼ねる）。
  - 実際の Ollama 0.40.12（`gemma4:12b`）で、実際の `CurrentTimeTool`・`PermissionService` を使った `ChatBotService` を動かし、日付・曜日（日本語・英語）・時刻（DM）の質問でツールを使って正しく答えること、ツールが不要な発言では使わないこと、無効にした場合・DM で使えないようにした場合はツールを渡さないことを確認した。`/tools` の一覧と、ツールに対応していない（確認できない）モデルの場合の案内、サーバーにあるモデルごとのツールへの対応の確認も確かめた。
- [x] ログに種別「ツール」を追加し、ログ画面で見分けられるようにする（仕様 7.7）。記録するとき（実際に実行したときだけ）・項目・本文の文言・引数の形と切り詰め・ログ画面での表示・保存形式を仕様 7.7 と 4.1 に追記したうえで実装した。
  - 種別 `BotLogKind.Tool` と、ツールの実行の情報 `Models/BotLogToolInfo`（ツール名・呼び出し元 `ToolCaller`・引数・成否・所要時間）を追加し、`BotLogEntry.Tool` として JSON の `tool` に保存する。`IBotLogService.WriteAsync` に `tool` の引数を加えた。以前のログ（`tool` のないもの）も読み込める。
  - `ChatBotService` がツールを実行するたびに、成功・失敗（エラー詳細付き）・タイムアウトを記録する。引数は `ChatBotService.FormatToolLogArguments` で 1 行の JSON にし、500 文字で切り詰める。上限を超えた・渡していないツールの呼び出しと、停止による中断は記録しない。呼び出し元「コマンド」は、プラグインのコマンド（フェーズ 9）で使う。
  - ログ画面では、レンチのアイコンで表示し（失敗は警告の色）、見出しに呼び出し元・所要時間、本文の下に引数を表示する。
  - スラッシュコマンドの実行を種別「受信」に記録する部分は、タスク 6-3 で実装済み。
  - 文言（`BotLog_Tool*`・`LogPage_KindTool`・`LogPage_ToolCaller*`・`LogPage_ToolArguments`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 利用ガイドのログの種別に「ツール」を加え、動作確認チェックリストの「12. ツール」に確認項目を 3 つ追加し、実環境で確認した。

### フェーズ 9: MCP プラグイン

- [x] MCP ホストライブラリのリポジトリを作成し、submodule として追加する（仕様 7.8）。名前は `McpHostLib` に決め、仕様 7.8 に反映した。
  - `McpHostLib` に、クラスライブラリ（net8.0）・テストプロジェクト（xUnit v3）・`CLAUDE.md`・`.claude/` のドキュメントと、例外 `McpHostException` を作成した。MCP の C# SDK は `ModelContextProtocol.Core` 2.3.1 を参照する（クライアントと標準入出力での通信だけを使うため）。
  - 本リポジトリの `.sln` に加え、アプリから参照した。SDK が System.Text.Json 10.0.13 以上を必要とするため、アプリとテストプロジェクトの System.Text.Json を 10.0.9 から 10.0.13 に上げた。
- [x] マニフェストの読み込み、プラグインのプロセスの起動・停止・再起動、MCP クライアント（ツール・プロンプトの取得と実行）を実装する（仕様 7.6）。マニフェストの形式・項目の制限・読み込みの手順（仕様 7.6.2）、起動・異常終了と再起動・ボットの起動と停止との関係（仕様 7.6.4）、ツールの結果とプロンプトの本文の作り方（仕様 7.6.5 を新設）を仕様書に追記したうえで、`McpHostLib` に実装した。
  - マニフェストの読み込みは `Services/PluginManifestLoader`、プラグインの起動・停止・再起動とツールの実行・プロンプトの取得は `Services/PluginHost`（`IPluginHost`）。状態の変化（起動・起動の失敗・異常終了・起動し直す・やめた・停止）は、表示言語の本文と詳細を付けて `StateChanged` で通知する（ログへの記録はアプリが行う）。詳細は `McpHostLib/.claude/tech_stack.md` を参照。
  - 結合テスト用に、テスト用の MCP サーバー（`McpHostLibTestServer`）を `McpHostLib` に加え、実際のプロセスを起動してテストしている。
  - アプリからはまだ使っていない（取り込みはタスク 9-3、「プラグイン」画面はタスク 9-4）。
  - SDK（`ModelContextProtocol.Core` 2.3.1）の挙動を確かめた。Windows ではコマンドを `cmd.exe /c` で実行し、プロセスの終了は終了コードと標準エラーの最後の 10 行とともに通知される。環境変数 `NoDefaultCurrentDirectoryInExePath` があると `cmd.exe` がプラグインのフォルダーのコマンドを見つけられなかったため、プラグインのフォルダーのコマンドはフルパスにして渡すようにした（仕様 7.6.4 に追記）。
  - SDK を使わずに Node.js で書いた最小の MCP サーバーを `plugins/` に置き、マニフェストの読み込みから、設定の環境変数・ツールの実行・異常終了からの再起動・停止までを確認した。
- [x] プラグインのツール・コマンド・プロンプトを、権限・スラッシュコマンド・プリセットに取り込む（仕様 7.2.3・7.3・7.5）。コマンドにする条件・名前の重なり・引数の変換・登録するコマンド・実行（仕様 7.2.3）、プラグインのプリセット（仕様 7.3.5 を新設）、一覧に出すプラグインのツール・コマンド（仕様 7.5.3）、有効にしたプラグインの保存・起動するプラグイン・設定値の受け渡し（仕様 7.6.3）、LLM に渡すツール・ボットの起動と停止との関係（仕様 7.6.4）、呼び出し元「コマンド」のログ（仕様 7.7）を仕様書に追記したうえで実装した。
  - プラグインの起動・停止・状態の変化のログと、ツール・コマンド・プリセットへの取り込みは `PluginService`（`IPluginService`）。プラグインのツールは `Services/Plugins/PluginChatTool`（`IChatTool`）、コマンドは `Services/Plugins/PluginCommandHandler`（`ISlashCommandHandler`）、ツールの引数の型からコマンドの引数への変換は `Services/Plugins/PluginCommandOptions`。いずれも DI に登録した（`IPluginHost` は McpHostLib の `PluginHost`）。
  - `ToolService`・`SlashCommandService`・`PresetService` は、組み込みのもの（利用者のもの）の後ろにプラグインのものを加える。変化は `IToolService.ToolsChanged`・`ISlashCommandService.CommandsChanged`・`IPresetService.PresetsChanged` で知らせ、コマンドの登録し直し（定義の JSON で変化を比べるようにした）と、「ツールとコマンド」画面・「プリセット」画面の作り直しにつないだ。
  - `BotControlService` は、Discord への接続と並行してプラグインを起動し（起動を待たない）、ボットの停止・回復しない切断・ログインの失敗で停止する。
  - 「プリセット」画面では、プラグインのプリセットに「プラグイン」の印を付け、選んだときは編集欄を読み取り専用にして「既定にする」「削除」「既定の文を入れる」を押せないようにした（複製はできる）。
  - 有効にしたプラグインと設定値は `AppConfig.PluginSetting`（`PluginSettingData`）に保存する。有効にする画面・設定値を入力する画面はタスク 9-4 で作るため、それまでは設定ファイルを直接書き換えないと有効にできない（利用ガイドへの追記もタスク 9-4 以降に行う）。
  - 文言（`Plugin_*`・`Command_Plugin_*`・`Preset_ErrorReadOnly`・`Presets_Plugin*`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 実際の `PluginHost` と、SDK を使わずに Node.js で書いたプラグイン（ツール 3 つ・プロンプト 2 つ・`number` と `secret` の設定・コマンド 5 つ）で確認した。設定値（既定値と、暗号化した `secret` の復号）の受け渡し、コマンドの名前の重なり・ツールがない・引数を変換できない場合のログ、選択肢付きの引数のコマンドの実行と `isError` の結果、ツールのログ（呼び出し元「コマンド」）、プリセットの取得とチャンネルへの割り当て（手元の Ollama 0.40.16・`gemma3:12b` で、プリセットの口調で応答した）、停止後も一覧に残ることを確かめた。
  - LLM がプラグインのツールを呼ぶ流れは、Ollama 0.40.16・`gemma4:12b` で確認した（LLM がツール `example_fortune__lucky_number` を引数付きで呼び、結果（設定値の数字と、復号した `secret` の合言葉）を使って応答し、使用したツールが表示された。ツールのログの呼び出し元は「LLM」）。ツールに対応していないモデル（`gemma3:12b`）では、ツールを渡さずに応答することも確認した。
- [x] 設定画面に「プラグイン」画面（有効化の確認、`settings` からの設定画面の自動生成、`secret` 型の暗号化保存）を新設する（仕様 7.6.2・7.6.3）。画面の詳細（注意の表示・一覧と状態・詳細・有効にするときの確認・無効にする・反映のしかた・型ごとの設定の入力欄）を仕様 7.6.3 に、画面の一覧を仕様 3.1 に追記したうえで実装した。
  - `PluginsPage` / `PluginsViewModel` として新設し、ナビゲーションメニューの「ツールとコマンド」の下に置いた。一覧の項目は `Models/PluginListItem.cs`（`PluginListItem`・`PluginLoadErrorItem`・`PluginEnableStatus`）、設定項目の入力欄は `PluginSettingItem`（型ごとの入力・数値の検証・`secret` の保存と削除・既定に戻す）。
  - 設定の読み書きは `IPluginService` に加えた（`Enable` / `Disable` / `SetValue` / `SetSecret` / `GetSecretState` / `GetConfig`、`LoadManifests`・`GetState`・`IsActive`）。`secret` は `ITokenProtector` で暗号化して保存し、画面には状態だけを返す。設定の読み書きと、起動の処理が読む設定の複製は、同じロックで保護する。
  - 変更の反映は `IPluginService.ApplyChangesAsync`。プラグインを起動している間はすべてのプラグインを起動し直し、停止している間は、有効でなくなったプラグインのツール・コマンド・プリセットを一覧から除く。
  - 有効にするときの確認は、プリセットの削除と同じく `IContentDialogService` のダイアログで行う（ViewModel は確認の関数を受け取る）。
  - 画面の文言（`Plugins_*`・`MainWindow_MenuPlugins`）を `Strings.resx` / `Strings.en.resx` に追加した。
  - 利用ガイドに、プラグインの使い方（5.9）と、トラブルシューティング・ファイルの保存場所・制限事項を追記した。動作確認チェックリストに「13. プラグイン」を追加し、実環境で全項目を確認した。
  - 画面の見た目（レイアウト）は、XAML の読み込みテストでは確認できないため、実環境での動作確認（チェックリストの 13 章）で確認した。

### フェーズ 10: 拡張機能の仕上げ

- [x] プラグイン開発者向けのドキュメントと、サンプルのプラグイン（Python 版・C# 版など）を作成する。用意するもの（作り方の説明とサンプルの置き場所）を仕様 7.6.1 に追記したうえで作成した。
  - プラグイン開発ガイド `doc/plugin_development.md`（仕組み・最小のプラグイン・マニフェスト・設定値の受け取り方・ツール・スラッシュコマンド・プロンプト・起動と停止・サンプル・動作の確かめ方・公開するときの注意・対応していない MCP の機能）を作成した。利用ガイドの 1 章・5.9 から案内している。
  - サンプルのプラグインを `samples/plugins/` に置いた。`example.dice`（サイコロ。Python・`mcp` 2.3.0 の `MCPServer`。プラグインのフォルダーの仮想環境で動かす）と、`example.notes`（メモ帳。C#・`ModelContextProtocol` 2.3.1。`dotnet publish` の出力フォルダーがプラグインのフォルダーになる）。どちらも、ツール（失敗を返すものを含む）・設定・スラッシュコマンド・引数のないプロンプトを持つ。
  - `example.notes` はソリューションに加え（ソリューションフォルダー `samples`）、テストプロジェクトから参照している。メモの保存（`NoteStore`）のユニットテストと、実際の `PluginHost` でサンプルを起動してツール・プロンプト・コマンドへの変換を確かめるテストを `DiscordLLMChatBotTests/Samples/` に置いた。`example.dice` は、Python と SDK が必要なため、テストではマニフェストの読み込みだけを確かめる。
  - 2 つのサンプルを実際の `PluginHost`・`PluginService` で起動し、設定値（既定値と変更した値）の受け渡し、コマンドの実行（失敗の結果を含む）、プリセットの取得を確かめた。Ollama 0.40.16・`gemma4:12b` で、LLM がサンプルのツール（サイコロを振る・メモの追加と一覧）を使って応答することも確かめた。
  - SDK について確かめたこと（開発ガイドに記載）: Python の SDK は、省略できる引数を `int | None` にすると JSON Schema が `anyOf` になり、スラッシュコマンドにできない（既定値で表す）。`ToolError` の本文には `Error executing tool <名前>: ` が付く。docstring の `Args:` は引数の説明にならない（`Annotated` と `Field` を使う）。C# の SDK は、`McpException` 以外の例外の本文を決まった英語の文言にする。`WithPrompts(typeof(...))` は、型を対象のオブジェクトとみなすオーバーロードになり、プロンプトが登録されない（`WithPrompts<T>()` を使う）。
  - 動作確認チェックリストに「14. サンプルのプラグイン」を追加し、実環境で全項目を確認した。
- [x] 利用ガイドと動作確認チェックリストに、拡張機能を追加する。拡張機能の使い方・確認項目は、フェーズ 6〜9 の各タスクで追記済みのため、全体を見直して、基本機能の説明・確認項目のうち拡張機能で変わった部分を直した。
  - 利用ガイド: 使い方（5 章）の冒頭に画面の一覧を加え、動作環境（プラグインに必要なもの）・初期設定（起動までの流れと、スラッシュコマンド・プラグインの案内）・スラッシュコマンド（プラグインのコマンド）・権限（一覧の並び・プラグインの既定値）・プリセット（プラグインのプリセット）・設定項目（ほかの画面で変更する設定）・ログの種別（プリセットの切り替え・プラグインの起動と失敗・呼び出し元）・ファイルの保存場所（設定ファイルの中身・プラグインの秘密の値）・制限事項（プラグインのコマンドの候補・タイムアウト）を補った。
  - 動作確認チェックリスト: 準備に拡張機能の確認用の項目（ツールに対応したモデル・プラグインに必要なもの）を加えた。画面の見た目（メニューの並び・設定画面の項目・英語表示とダークテーマの対象の画面）、設定（システムプロンプトの「既定に戻す」は「プリセット」画面の「既定の文を入れる」に移った）、スラッシュコマンド（組み込みのコマンドが 4 つになった）の項目を今の画面に合わせて直し、確認し直すために未確認に戻した（9 項目。確認はタスク 10-3 で行う）。
- [x] 実際の Discord・Ollama と接続して動作確認を行う。タスク 10-2 で未確認に戻した 9 項目（準備・画面の見た目・設定・スラッシュコマンドと権限）を実環境で確認し、動作確認チェックリストの全 144 項目が確認済みになった（Ollama 0.40.16・`gemma4:12b`）。期待どおりでなかった項目はなかった。

## 既知の課題

現在、既知の課題はない。

### 解決済み

- ボットを起動した直後のスラッシュコマンドの登録で、ログのサーバー名が空になっていた（「サーバー「」にスラッシュコマンドを登録しました」）。
  - 原因: `DiscordBotLib` は Gateway への接続が終わった時点（`Connected`）で稼働中にしていたが、Discord はサーバーの名前・チャンネル・ロールをその後に少し遅れて送ってくる。稼働中になった直後の登録では、まだ情報が届いていないサーバーを一覧から取得していた。
  - 修正: `DiscordBotLib` は、情報が届いていないサーバーを `GetGuilds` に含めず、サーバーの一覧が変わったとき（情報が届いた・参加した・外れた・名前が変わった）に `GuildsChanged` を発生させるようにした。アプリは `GuildsChanged` を受けてコマンドを登録し直し、「ツールとコマンド」画面の一覧も作り直す（仕様 7.2.1・7.5.3 に追記）。あわせて、稼働中に招待されたサーバーにも、すぐにコマンドが登録されるようになった。動作確認チェックリストの「11. サーバーの一覧の変化」の全項目を実環境で確認済み。

- 実環境での動作確認で、形式は正しいが無効なトークン（1 文字変えたもの）で起動すると、エラーにならず「接続中」のまま止まり、スナックバーも表示されないことが分かった。
  - 原因: Discord.Net は Gateway に接続する前に REST API を呼び、無効なトークンはそこで HTTP 401 になる（切断コード 4004 ではない）。`DiscordBotLib` は WebSocket の切断コードしか見ていなかったため、一時的な切断として扱い、Discord.Net が再接続を繰り返していた。またアプリ側は、起動の処理が例外を投げた場合しかスナックバーで通知していなかった。
  - 修正: `DiscordBotLib` に `FatalDisconnectDetector` を追加して HTTP 401 を回復しない切断（認証失敗）と判定するようにした。アプリ側は、エラー状態に変わったときにスナックバーで通知するようにした（仕様 3.2 に追記）。ダミーのトークンで、0.7 秒でエラー状態になり、再接続を繰り返さないことを確認済み。
- 設定ファイルの保存先が、仕様（実行ディレクトリ直下）と異なり、起動時の作業フォルダーになっていた（テンプレート由来の `Path.GetFullPath("DiscordLLMChatBot_setting.json")`）。保存先を `Common/AppPaths` に集約し、設定ファイル・ログとも実行ファイルのあるフォルダー（`AppContext.BaseDirectory`）基準に統一した。作業フォルダーを変えて起動しても、exe のあるフォルダーの設定ファイルが使われることを確認済み。
