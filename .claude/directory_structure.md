# ディレクトリ構成

## 現在の構成

```
DiscordLLMChatBot/                         <- ソリューションルート（リポジトリ名）
  DiscordLLMChatBot.sln
  README.md                                 <- リポジトリの説明（日本語。概要・動作環境・簡単な実行方法・ドキュメントの案内）
  README.en.md                              <- README.md の英語版
  LICENSE                                   <- MIT License
  DiscordBotLib/                            <- Git submodule（Discord 関連ライブラリ。構成は DiscordBotLib/.claude/directory_structure.md を参照）
    DiscordBotLib/                          <- クラスライブラリ（net8.0、Discord.Net）。DiscordLLMChatBot.csproj から参照
    DiscordBotLibTests/                     <- xUnit v3 テストプロジェクト
  OllamaLib/                                <- Git submodule（Ollama 関連ライブラリ。構成は OllamaLib/.claude/directory_structure.md を参照）
    OllamaLib/                              <- クラスライブラリ（net8.0、外部パッケージなし）。DiscordLLMChatBot.csproj から参照
    OllamaLibTests/                         <- xUnit v3 テストプロジェクト
  McpHostLib/                               <- Git submodule（MCP プラグインのホストライブラリ。構成は McpHostLib/.claude/directory_structure.md を参照）
    McpHostLib/                             <- クラスライブラリ（net8.0、ModelContextProtocol.Core）。DiscordLLMChatBot.csproj から参照
    McpHostLibTests/                        <- xUnit v3 テストプロジェクト
    McpHostLibTestServer/                   <- 結合テスト用の MCP サーバー（コンソールアプリ）
  DiscordLLMChatBot/                       <- メイン WPF プロジェクト
    App.xaml / App.xaml.cs                  <- DI・ホスト設定（設定ファイル: DiscordLLMChatBot_setting.json）
    AssemblyInfo.cs
    app.manifest
    wpfui-icon.ico
    Assets/
      wpfui-icon-256.png / wpfui-icon-1024.png
    Base/
      ObservablePoint.cs / ObservableSize.cs  <- 変更通知付きの座標・サイズ（ウィンドウ位置・サイズの保存用。ComfyUILibs から移植）
    Common/
      AppPaths.cs                           <- 設定ファイル・ログの保存先（実行ファイルのあるフォルダー基準）
      Setting.cs                            <- 設定データの JSON 永続化（ComfyUILibs から移植）
      JsonLoader.cs                         <- JSON の読み書きユーティリティ（ComfyUILibs から移植）
    Models/
      AppConfig.cs                          <- アプリ設定ルート（WindowSettingData・BotSettingData を内包、Language フィールドあり）。
                                                BotSettingData はボット関連の設定（トークン・Ollama URL・モデル等。仕様 3.4）
      BotLogEntry.cs                        <- ログ 1 件（仕様 4.1）
      BotLogKind.cs                         <- ログの種別（受信／応答／エラー／システム／ツール）
      BotLogToolInfo.cs                     <- 種別「ツール」のログに付ける、ツールの実行の情報と呼び出し元（ToolCaller。仕様 7.7）
      ChatBotSettings.cs                    <- 発言 1 件の処理に使う設定値のスナップショット（仕様 2.7）
      FeaturePermission.cs                  <- ツール・コマンドの権限 1 件と、権限の設定（PermissionSettingData）、FeatureKind・PermissionRoleScope（仕様 7.5）
      LanguageOption.cs                     <- 言語選択コンボボックスの 1 項目（Key/Label レコード）
      MissingBotSettings.cs                 <- ボットの起動に必要で未設定の項目（トークン・モデル）
      ModelListItem.cs                      <- 設定画面の使用モデルの選択肢 1 つ（モデル名とツールへの対応。仕様 3.6・7.4.2）
      PermissionContext.cs                  <- 権限の判定に使う、場所と使う人の情報（仕様 7.5.2）
      PluginSettingData.cs                  <- プラグインの設定（有効にしたプラグイン・確認したときの内容・設定値）と secret の状態（PluginSecretState。仕様 7.6.3）
      PluginListItem.cs                     <- 「プラグイン」画面の一覧の項目・読み込めなかったフォルダー・設定項目の入力欄（PluginSettingItem。仕様 7.6.3）
      PresetListItem.cs                     <- 「プリセット」画面の一覧の項目・割り当ての項目（仕様 7.3.4）
      PromptPreset.cs                       <- システムプロンプトのプリセット・チャンネルへの割り当て・プリセットの設定（PresetSettingData）・PresetTarget（仕様 7.3）
      SelectableItem.cs                     <- 「ツールとコマンド」画面のチェックボックスの項目・サーバーごとのまとまり・一覧の項目（仕様 7.5.3）
    Helpers/
      EnumToBooleanConverter.cs             <- テーマ切り替え用の列挙型コンバーター
      LocalizationManager.cs                <- 表示文言を解決するシングルトン（Strings.resx/.en.resx を CurrentCulture で参照）
      UiThread.cs                           <- UI スレッド以外から届いた変更を UI スレッドで反映するヘルパー
    Resources/
      Strings.resx                          <- 既定（日本語）の表示文言リソース
      Strings.en.resx                       <- 英語の表示文言リソース
      Strings.cs                            <- 上記 .resx を参照する ResourceManager の公開ラッパー
      Translations.cs                       <- テンプレート由来の未使用スタブ
    Services/
      ApplicationHostService.cs             <- 起動時のウィンドウ表示・表示言語の適用・ボットの起動時処理の呼び出し
      IBotLogService.cs / BotLogService.cs  <- ログの記録・読み込み・古いログの削除（JSON Lines、仕様 4 章）
      IConversationHistoryStore.cs / ConversationHistoryStore.cs  <- チャンネル単位の会話履歴（メモリ上、仕様 2.3）
      ITokenProtector.cs / TokenProtector.cs  <- Discord トークンの DPAPI 暗号化・復号（仕様 3.5）
      IPresetService.cs / PresetService.cs  <- プリセットの管理・チャンネルへの割り当て・以前の設定からの移行（仕様 7.3）
      IPermissionService.cs / PermissionService.cs  <- ツールとコマンドの権限の読み書きと判定（仕様 7.5）
      IPluginService.cs / PluginService.cs  <- プラグインの起動・停止・状態の変化のログと、ツール・コマンド・プリセットへの取り込み（仕様 7.2.3・7.3.5・7.6）
      Plugins/
        PluginChatTool.cs                   <- プラグインのツールを LLM のツールとして扱う（名前は <id>__<ツール名>。仕様 7.6.4）、失敗を表す例外
        PluginCommandHandler.cs             <- プラグインのコマンド（ツールを直接実行して結果を返す。仕様 7.2.3）
        PluginCommandOptions.cs             <- ツールの引数の型（JSON Schema）とコマンドの引数との変換（仕様 7.2.3）
      ISlashCommandService.cs / SlashCommandService.cs  <- スラッシュコマンド・オートコンプリートの受け付け（権限の確認・振り分け。仕様 7.2）
      ICommandRegistrationService.cs / CommandRegistrationService.cs  <- 選んだサーバーへのコマンドの登録（仕様 7.2.1）
      Commands/
        ISlashCommandHandler.cs             <- スラッシュコマンド 1 つの定義と処理
        CommandChoices.cs                   <- 候補の「一覧を表示する」選択肢の値と、引数の名前の取り出し（仕様 7.2.2）
        ResetCommandHandler.cs              <- /reset（会話履歴の消去。仕様 7.2.2）
        PresetCommandHandler.cs             <- /preset（チャンネルのプリセットの表示・切り替え。仕様 7.2.2）
        ModelCommandHandler.cs              <- /model（使用モデルの表示・変更。仕様 7.2.2）
        ToolsCommandHandler.cs              <- /tools（使えるツールの一覧の表示。仕様 7.2.2）
      PermissionEvaluator.cs                <- 権限の判定の手順（仕様 7.5.2）
      BuiltInPermissions.cs                 <- 組み込みのツール・コマンドの名前と権限の既定値（仕様 7.5.1）
      IChatBotService.cs / ChatBotService.cs  <- 受信 → Ollama 問い合わせ → 返信の流れの制御（仕様 2.4〜2.8）。ツールを使った応答の流れ（仕様 7.4.1）
      IToolService.cs / ToolService.cs      <- LLM が使えるツールの一覧と、権限による絞り込み（仕様 7.4・7.5）
      IModelCapabilityCache.cs / ModelCapabilityCache.cs  <- モデルがツールに対応しているかどうかの確認と、結果の一時的な記憶（仕様 7.4.2）
      Tools/
        IChatTool.cs                        <- LLM が使えるツール 1 つの定義と実行（仕様 7.4）
        CurrentTimeTool.cs                  <- get_current_time（現在の日時とタイムゾーン。仕様 7.4.3）
      IBotControlService.cs / BotControlService.cs  <- ボットの起動・停止と状態管理、起動時の処理（仕様 3.2・3.3・4.3）
    ViewModels/Pages/
      BotControlViewModel.cs                <- ボット制御画面の VM（起動・停止、状態・エラー・不足している設定の表示。仕様 3.2）
      LogViewModel.cs                       <- ログ画面の VM（日付の選択、新しい順の一覧、今日のログの自動追加。仕様 4.4）
      PluginsViewModel.cs                   <- 「プラグイン」画面の VM（一覧・有効化の確認・無効化・設定値の入力・起動し直し。仕様 7.6.3）
      PresetsViewModel.cs                   <- 「プリセット」画面の VM（プリセットの管理、割り当ての確認・解除。仕様 7.3.4）
      SettingsViewModel.cs                  <- 設定 VM（テーマ・言語の切り替えと、ボット関連の設定。仕様 3.4・3.6。システムプロンプトは「プリセット」画面）
      ToolsAndCommandsViewModel.cs          <- 「ツールとコマンド」画面の VM（登録先のサーバーの選択、権限の設定。仕様 7.5.3）
    ViewModels/Windows/
      MainWindowViewModel.cs                <- ナビゲーション定義・ウィンドウ状態の保存
    Views/Pages/
      BotControlPage.xaml(.cs)              <- ボット制御画面（ホーム。アプリ起動時に最初に表示する）
      LogPage.xaml(.cs)                     <- ログ画面
      PluginsPage.xaml(.cs)                 <- 「プラグイン」画面
      PresetsPage.xaml(.cs)                 <- 「プリセット」画面
      SettingsPage.xaml(.cs)                <- 設定画面（テーマ・言語、トークン・自動起動・Ollama（モデルのツールへの対応の表示を含む）・会話履歴の件数・ツール・ログの設定）
      ToolsAndCommandsPage.xaml(.cs)        <- 「ツールとコマンド」画面（スラッシュコマンドの登録先、ツール・コマンドの権限）
    Views/Windows/
      MainWindow.xaml(.cs)                  <- ナビゲーションホスト。閉じる前にボットを停止する（OnClosing）
    Usings.cs
  doc/                                      <- 利用者向けドキュメント
    user_guide.md                           <- 利用ガイド（事前準備・初期設定・使い方・設定・ログ・トラブルシューティング）
    user_guide.en.md                        <- 利用ガイドの英語版（画面の名前・文言は英語表示に合わせる）
    manual_test_checklist.md                <- 実際の Discord・Ollama での動作確認チェックリスト
    plugin_development.md                   <- プラグイン開発ガイド（マニフェスト・設定値・ツール・コマンド・プロンプト・起動と停止）
    plugin_development.en.md                <- プラグイン開発ガイドの英語版（画面の名前・文言は英語表示に合わせる）
  samples/plugins/                          <- サンプルのプラグイン（README.md に入れ方）
    example.dice/                           <- サイコロ（Python。plugin.json・server.py・requirements.txt。そのまま plugins にコピーし、仮想環境 .venv を作る）
    example.notes/                          <- メモ帳（C#。ExampleNotes.csproj・Program.cs・NoteTools.cs・NoteStore.cs・plugin.json。dotnet publish の出力をプラグインにする。ソリューションに含む）
  DiscordLLMChatBotTests/                   <- xUnit テストプロジェクト
    LocalizationCollection.cs               <- 表示言語を変更するテストを並行実行しないためのコレクション定義
    ProcessStateCollection.cs               <- 作業フォルダーなどプロセス全体の状態を変更するテストを並行実行しないためのコレクション定義
    Base/
      ObservablePointTests.cs / ObservableSizeTests.cs
    Common/
      AppPathsTests.cs / SettingTests.cs / JsonLoaderTests.cs
    Fakes/
      FakeAutocompleteContext.cs            <- 返した候補を記録するオートコンプリートの問い合わせ
      FakeBotControlService.cs              <- 状態・不足している設定を自由に変えられるボット制御サービス
      FakeBotLogService.cs                  <- メモリ上に記録するログサービス
      FakeChatBotService.cs                 <- 受け付けた発言・中断の呼び出しを記録する応答制御サービス
      FakeChatTool.cs                       <- 実行の呼び出しを記録し、指定した結果を返すツール
      FakeToolService.cs                    <- 指定したツールをそのまま返すツールの一覧（FakeModelCapabilityCache: ツールへの対応を自由に返すモデルの機能の確認）
      FakeCommandRegistrationService.cs     <- 登録し直しの要求回数を数えるコマンドの登録
      FakeDiscordBotClient.cs               <- 起動・停止・コマンドの登録を記録し、状態の変化や受信（発言・スラッシュコマンド・オートコンプリート）を発生させられる Discord クライアント
      FakeIncomingMessage.cs                <- 送信内容・入力中表示を記録する受信メッセージ
      FakeOllamaClient.cs                   <- リクエストを記録し、指定した応答を返す Ollama クライアント
      FakePluginHost.cs                     <- 起動・停止・ツールの実行を記録し、状態の変化を発生させられるプラグインの管理（McpHostLib の IPluginHost）
      FakePluginService.cs                  <- 返すツール・コマンド・プリセットを自由に変えられるプラグイン
      FakeSlashCommandContext.cs            <- 遅延応答・応答・追加のメッセージを記録するスラッシュコマンド
      FakeSlashCommandHandler.cs            <- 実行・オートコンプリートの処理を差し替えられるコマンドの処理
      FakeSlashCommandService.cs            <- 受け付けたコマンド・中断の呼び出しを記録するコマンドの受け付け
      FakeSnackbarService.cs
      FakeTimeProvider.cs                   <- 現在時刻・タイムゾーンを固定できる TimeProvider
      FakeTokenProtector.cs                 <- DPAPI を使わない簡易なトークン暗号化
    Helpers/
      LocalizationManagerTests.cs / UiThreadTests.cs
    Models/
      AppConfigTests.cs / BotLogEntryTests.cs / BotSettingDataTests.cs / ChatBotSettingsTests.cs
      FeaturePermissionTests.cs / PermissionContextTests.cs / SelectableItemTests.cs / PromptPresetTests.cs / ModelListItemTests.cs
      PluginListItemTests.cs                <- 「プラグイン」画面の一覧の項目・設定項目の入力欄のテスト
    Services/
      BotControlServiceTests.cs / BotLogServiceTests.cs / ChatBotServiceTests.cs
      ChatBotServiceToolTests.cs            <- ツールを使った応答の流れ（仕様 7.4.1）のテスト
      ToolServiceTests.cs / ModelCapabilityCacheTests.cs
      ConversationHistoryStoreTests.cs / TokenProtectorTests.cs
      BuiltInPermissionsTests.cs / PermissionEvaluatorTests.cs / PermissionServiceTests.cs
      SlashCommandServiceTests.cs / CommandRegistrationServiceTests.cs / PresetServiceTests.cs
      PluginServiceTests.cs                 <- プラグインの起動するもの・設定値・コマンドの重なり・状態の変化・プリセットの取得のテスト
      Plugins/
        PluginChatToolTests.cs / PluginCommandHandlerTests.cs / PluginCommandOptionsTests.cs
      Commands/
        ResetCommandHandlerTests.cs / PresetCommandHandlerTests.cs / ModelCommandHandlerTests.cs / ToolsCommandHandlerTests.cs / CommandChoicesTests.cs
      Tools/
        CurrentTimeToolTests.cs
    ViewModels/Pages/
      BotControlViewModelTests.cs / LogViewModelTests.cs / SettingsViewModelTests.cs
      SettingsViewModelBotSettingsTests.cs  <- 設定画面のボット関連の設定のテスト
      ToolsAndCommandsViewModelTests.cs / PresetsViewModelTests.cs / PluginsViewModelTests.cs
    Views/Pages/
      BotControlPageTests.cs / LogPageTests.cs / SettingsPageTests.cs / ToolsAndCommandsPageTests.cs / PresetsPageTests.cs / PluginsPageTests.cs  <- 各画面の XAML を STA スレッドで読み込むテスト
    ViewModels/Windows/
      MainWindowViewModelTests.cs
    Samples/
      SamplePluginTests.cs                  <- サンプルのプラグインのマニフェストの読み込みと、example.notes を実際に起動するテスト
      ExampleNotes/
        NoteStoreTests.cs                   <- example.notes のメモの保存のテスト
```

## 目標とする構成（フェーズ 0〜4 完了後の想定）

クラス名・ファイル名は想定であり、実装時に確定させる。確定したら本ファイルを更新すること。

```
DiscordLLMChatBot/                         <- ソリューションルート
  DiscordLLMChatBot.sln
  DiscordBotLib/                            <- Git submodule（Discord 関連のみ。構成は DiscordBotLib 側のドキュメントを参照）
  OllamaLib/                                <- Git submodule（Ollama 関連のみ。構成は OllamaLib 側のドキュメントを参照）
  DiscordLLMChatBot/                       <- メイン WPF プロジェクト
    App.xaml / App.xaml.cs                  <- DI・ホスト設定（ボット関連サービスの登録を追加）
    Base/
      ObservablePoint.cs / ObservableSize.cs  <- ComfyUILibs から移植
    Common/
      AppPaths.cs                           <- 設定ファイル・ログの保存先
      Setting.cs / JsonLoader.cs            <- 設定の JSON 永続化（ComfyUILibs から移植）
    Models/
      AppConfig.cs                          <- Discord トークン・Ollama URL・モデル・システムプロンプト等を追加（仕様 3.4）
      LanguageOption.cs
      BotLogEntry.cs / BotLogKind.cs        <- ログ 1 件・ログの種別（仕様 4.1）
      ChatBotSettings.cs / MissingBotSettings.cs
      （ボットの状態は DiscordBotLib の BotConnectionState をそのまま使う）
    Helpers/
      EnumToBooleanConverter.cs
      LocalizationManager.cs
    Resources/
      Strings.resx / Strings.en.resx / Strings.cs
    Services/
      ApplicationHostService.cs
      IChatBotService.cs / ChatBotService.cs  <- 受信 → Ollama 問い合わせ → 返信 の制御（チャンネル単位の逐次処理）
      IConversationHistoryStore.cs / ConversationHistoryStore.cs  <- チャンネル（DM）単位の会話履歴
      IBotLogService.cs / BotLogService.cs  <- ログの記録・読み込み・古いログの削除（JSON Lines）
      ITokenProtector.cs / TokenProtector.cs  <- Discord トークンの DPAPI 暗号化・復号
      IBotControlService.cs / BotControlService.cs  <- ボットの起動・停止と状態管理、起動時の処理
    ViewModels/Pages/
      BotControlViewModel.cs                <- ボットの起動・停止、接続状態（MainPageViewModel を置き換え。実装済み）
      LogViewModel.cs                       <- ログ一覧（DataViewModel を置き換え。実装済み）
      SettingsViewModel.cs                  <- ボット関連の設定項目を追加
    ViewModels/Windows/
      MainWindowViewModel.cs
    Views/Pages/
      BotControlPage.xaml(.cs)
      LogPage.xaml(.cs)
      SettingsPage.xaml(.cs)
    Views/Windows/
      MainWindow.xaml(.cs)
  DiscordLLMChatBotTests/                   <- xUnit テストプロジェクト（本体と同じ名前空間構成でテストを配置）
    Fakes/                                  <- Discord / Ollama クライアント等のフェイク
    Base/ Common/ Models/ Helpers/ Services/ ViewModels/
  doc/                                      <- 利用者向けドキュメント（利用ガイド・動作確認チェックリスト。作成済み）
```

実行時には、実行ディレクトリ（`bin/**/`）に次のファイルが作られる（いずれも Git 管理外）。

```
DiscordLLMChatBot_setting.json              <- 設定ファイル（トークンは DPAPI で暗号化して保存）
logs/
  yyyy-MM-dd.jsonl                          <- 日付ごとのログ（JSON Lines。保持日数を過ぎると起動時に削除）
```
