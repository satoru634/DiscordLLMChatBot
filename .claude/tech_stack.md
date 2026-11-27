# 技術スタック

## DiscordLLMChatBot（本リポジトリのメインプロジェクト）

- .NET 8 / WPF（`net8.0-windows7.0`）
- [Wpf.Ui](https://github.com/lepoco/wpfui)（WPF-UI）v4.3.0 — UI フレームワーク
- WPF-UI.DependencyInjection v4.3.0 — DI コンテナ連携（`AddNavigationViewPageProvider` 等）
- CommunityToolkit.Mvvm v8.4.2 — MVVM（`[ObservableProperty]` / `[RelayCommand]`）
- Microsoft.Extensions.Hosting v10.0.1 — DI・ライフサイクル管理（.NET Generic Host）
- Microsoft.Xaml.Behaviors.Wpf v1.1.142
- System.Text.Json v10.0.13（`McpHostLib` が使う MCP の SDK が 10.0.13 以上を必要とするため、10.0.9 から上げた）
- System.Security.Cryptography.ProtectedData v10.0.12 — Discord トークンの DPAPI 暗号化

## DiscordBotLib（submodule、別リポジトリ）

- .NET 8（`net8.0`）
- [Discord.Net](https://github.com/discord-net/Discord.Net) v3.20.1 — Discord Gateway / REST API クライアント
- 公開 API・接続状態の遷移・スレッドに関する注意などの詳細は `DiscordBotLib/.claude/tech_stack.md` を参照する。
- アプリ側は `IDiscordBotClient`（起動・停止・状態・受信イベント・スラッシュコマンドの登録と受信・サーバー一覧）と `IIncomingMessage`（受信メッセージ・入力中表示・応答送信・発言者のロール）、`ISlashCommandContext` / `IAutocompleteContext`（スラッシュコマンド・オートコンプリートの応答）を通して利用する。
- 例外メッセージは日本語・英語に対応している。アプリは `IDiscordBotClient.Culture` に `LocalizationManager.Instance.CurrentCulture` を設定し、言語を切り替えたときも設定し直す（仕様 2.8）。

## OllamaLib（submodule、別リポジトリ）

- .NET 8（`net8.0`）
- `HttpClient` + System.Text.Json（外部パッケージなし）。動作確認した Ollama のバージョンは 0.35.1・0.40.12
- 公開 API・エラーの分類・URL の扱いなどの詳細は `OllamaLib/.claude/tech_stack.md` を参照する。
- アプリ側は `IOllamaClient`（`ChatAsync`（ツール付きのオーバーロードあり） / `GetModelsAsync` / `GetModelCapabilitiesAsync`、`BaseAddress` / `Timeout` / `Culture`）を通して利用する。ツールに対応していないモデルにツールを渡すと HTTP 400 になるため、ツールを渡す前に `GetModelCapabilitiesAsync` の `SupportsTools` で確認する（仕様 7.4.2）。ツールの実行結果は `ChatMessage.ToolResult(ToolCall, string)` で作る（呼び出しの ID を引き継ぐ）。Discord に返すエラーメッセージは `OllamaException.Kind`（`OllamaErrorKind`）で選ぶ（仕様 2.8）。
- 設定画面で入力された Ollama の URL は `OllamaClient.TryCreateBaseAddress` で検証する。

## McpHostLib（submodule、別リポジトリ）

- .NET 8（`net8.0`）
- MCP の C# SDK（NuGet の `ModelContextProtocol.Core` 2.3.1）— クライアントと標準入出力での通信だけを使うため、ホスティング向けの `ModelContextProtocol` ではなく `ModelContextProtocol.Core` を参照する。
- MCP 方式のプラグイン（仕様 7.6）の管理と MCP クライアントを担当する。Discord・Ollama には依存しない。
- 公開 API・設計の詳細は `McpHostLib/.claude/tech_stack.md` を参照する。
- アプリ側は `PluginManifestLoader.LoadAll`（`plugins/` の読み込み）と `IPluginHost`（起動・停止・状態の変化の通知 `StateChanged`・`CallToolAsync`・`GetPromptTextAsync`。`Culture` に表示言語を設定する）を通して利用する。利用するのは `Services/PluginService` と、そこから作るプラグインのツール・コマンド（`Services/Plugins/`）だけ（下記「MCP プラグインの取り込み」）。

## テスト

- xUnit v3（`xunit.v3` 3.2.2）+ Microsoft.NET.Test.Sdk + coverlet.collector
- テストプロジェクト: `DiscordLLMChatBotTests`
- 環境によっては `dotnet test` が xunit.v3 のテストを検出できない場合がある。その場合はテストプロジェクトの `bin/**/net8.0-windows7.0/*.exe` を直接実行して確認する。
- Discord / Ollama と通信する部分は、インターフェース経由でフェイクに差し替えてテストする（実サーバーには接続しない）。フェイクはテストプロジェクトの `Fakes/` に置く（既存例: `FakeSnackbarService`）。
- `LocalizationManager`（プロセス全体で共有するシングルトン）の表示言語を変更するテストクラスには `[Collection(LocalizationCollection.Name)]` を付ける。このコレクションは他のテストと並行して実行しないため、表示言語の変更が他のテストに影響しない。
- 画面（Page）の XAML は、STA スレッドで Page を生成して読み込むテストで、XAML の誤りと主なバインドを確認する（`Views/Pages/SettingsPageTests.cs`）。STA スレッドの処理の最後に `Dispatcher.InvokeShutdown()` を呼ぶこと（呼ばないとテストランナーの終了が 10 秒待たされる）。
  - テスト中は `Application.ResourceAssembly` がテストランナー自身になるため、XAML で画像などを `pack://application:,,,/Assets/...` と指定すると見つからない。アセンブリ名を明示した `pack://application:,,,/DiscordLLMChatBot;component/Assets/...` の形で指定する。
- サンプルのプラグイン（C# 版 `ExampleNotes`）は、テストプロジェクトから参照していて、出力フォルダーに `ExampleNotes.exe` がコピーされる。`Samples/SamplePluginTests` は、マニフェストのフォルダーと実行ファイルを差し替えて、実際の `PluginHost` で起動する。リポジトリの `samples/plugins` は、テストの出力フォルダーから `DiscordLLMChatBot.sln` のあるフォルダーを探して見つける。

## アーキテクチャ

### 責務の分離

| プロジェクト | 責務 | 参照関係 |
|---|---|---|
| `DiscordBotLib` | Discord 関連のみ。接続・切断・状態通知、応答対象の判定、本文の加工（メンションの除去・置換）、表示名の解決、送信（返信・分割送信・入力中表示）。LLM のことは知らない | Discord.Net |
| `OllamaLib` | Ollama 関連のみ。チャット API（タイムアウト・キャンセル、思考部分の除去）、モデル一覧。Discord のことは知らない | なし（BCL のみ） |
| `McpHostLib` | MCP 方式のプラグインのみ。マニフェストの読み込み、プラグインのプロセスの起動・停止・再起動、MCP クライアント（ツール・プロンプトの取得と実行）。Discord・Ollama のことは知らない | ModelContextProtocol.Core |
| `DiscordLLMChatBot` | GUI と、各ライブラリをつなぐチャットボット制御（チャンネル単位の逐次処理、会話履歴の管理、エラー時の返信）、ボットの起動・停止の管理、ログの記録（JSON Lines）、トークンの暗号化 | `DiscordBotLib`・`OllamaLib`・`McpHostLib` |

- 3 つのライブラリは互いに依存させない。どれも UI（WPF）に依存しない。
- UI に依存しないがボット固有のロジック（会話履歴管理、応答フローの制御など）は本リポジトリの `Services/` に置く。汎用性があり他のボットでも使えるものは各ライブラリ側に置くかどうかを検討する。

### 起動・DI 構成（`App.xaml.cs`）

- .NET Generic Host（`Host.CreateDefaultBuilder()`）で DI コンテナを構築し、`IHostedService` 実装の `ApplicationHostService` がメインウィンドウの表示を担当する。
- アプリ設定は `Setting<AppConfig>` を DI にシングルトン登録し、実行ファイルのあるフォルダー直下の `DiscordLLMChatBot_setting.json` に永続化する（`Models/AppConfig.cs`）。設定ファイル・ログの保存先は `Common/AppPaths` に集約していて、いずれも `AppContext.BaseDirectory` 基準のため、起動時の作業フォルダーには左右されない（相対パスや `Path.GetFullPath` で保存先を決めないこと）。`Setting<T>`（`Common/Setting.cs`）と、それが使う `JsonLoader`（`Common/JsonLoader.cs`）は `ComfyUILibs` から移植したもの。`Save` はロックで 1 つずつ書き込むため、UI スレッド以外から呼んでも書き込みが重ならない。
- `AppConfig` は、ウィンドウ状態のグループ `WindowSetting`（`WindowSettingData`）、表示言語 `Language`、ボット関連の設定グループ `BotSetting`（`BotSettingData`、仕様 3.4）、ツールとコマンドの権限 `PermissionSetting`（`PermissionSettingData`、仕様 7.5）、システムプロンプトのプリセット `PresetSetting`（`PresetSettingData`、仕様 7.3）、プラグインの設定 `PluginSetting`（`PluginSettingData`。有効にしたプラグイン・確認したときの `version`・`command`・`args`・設定値。仕様 7.6.3）を持つ。`BotSettingData` の項目は、暗号化した Discord トークン（`EncryptedDiscordToken`）、Ollama の URL（`OllamaUrl`）、使用モデル（`Model`）、以前の設定項目のシステムプロンプト（`SystemPrompt`。プリセットへの移行用に読み込むだけで、移行後は null にして書き出さない）、会話履歴の保持件数（`HistoryMaxCount`）、ログの保持日数（`LogRetentionDays`）、自動起動（`AutoStart`）、1 回の応答でツールを呼べる回数（`ToolCallLimit`）、使用したツールを応答に表示するか（`ShowUsedTools`）、スラッシュコマンドの登録先のサーバーの ID（`CommandGuildIds`。変更時は新しいリストに差し替えて変更を通知する）。
- 既定値はフィールドの初期値で設定しているため、以前の設定ファイルに項目がない場合も既定値で読み込まれる。値の範囲チェックは設定画面で行い、`BotSettingData` 自体は値を保持するだけにしている。
- WPF-UI が提供する `IThemeService` / `ITaskBarService` / `ISnackbarService` / `IContentDialogService` / `INavigationService` をシングルトン登録し（`IContentDialogService` の表示先は `MainWindow` の `RootContentDialog`）、`MainWindow` が `INavigationWindow` を実装してナビゲーションホストとなる。
- 各ページとその ViewModel はシングルトン登録する。ページ側で状態を持たせる場合は `INavigationAware`（`OnNavigatedToAsync` / `OnNavigatedFromAsync`）で初期化・保存のタイミングを制御する（`SettingsViewModel` が実装例）。
- ボット関連のサービス（`IBotLogService` / `IConversationHistoryStore` / `ITokenProtector` / `IPresetService` / `IPermissionService` / `IDiscordBotClient` / `IOllamaClient` / `IChatTool`（ツールごと） / `IToolService` / `IModelCapabilityCache` / `IChatBotService` / `ISlashCommandHandler`（組み込みコマンドごと） / `ISlashCommandService` / `ICommandRegistrationService` / `IBotControlService` / `IPluginHost`（McpHostLib の `PluginHost`） / `IPluginService`）も DI にシングルトン登録している。`IPluginService` は、`IPresetService`・`IToolService`・`ISlashCommandService`・`IBotControlService` に渡す（組み込みコマンドの名前は、循環しないよう `BuiltInPermissions.CommandNames` から渡す）。`IChatBotService` には、発言の処理を始めるたびに `ChatBotSettings.From(setting.Data.BotSetting, IPresetService.Resolve(PresetTarget.From(発言)).Prompt, LocalizationManager.Instance.CurrentCulture)` で設定値を組み立てる関数と、`IToolService`・`IModelCapabilityCache` を渡す。
- 起動時は `ApplicationHostService.StartAsync` が、表示言語の適用 → 言語切り替えの購読（`IBotControlService.UpdateCulture` を呼ぶ）→ メインウィンドウの表示 → `IBotControlService.RunStartupAsync`（古いログの削除・自動起動）の順に行う。
- 終了時のボットの停止は `MainWindow.OnClosing` で行う。ボットが動いていれば閉じるのをいったん取りやめ、`StopAsync` の完了を待ってから閉じ直す。`App.OnExit` は `async void` で非同期処理の完了を待たないため、そこでは確実に停止できない（`ApplicationHostService.StopAsync` でも念のため停止を呼ぶ）。

### ログ（`Services/BotLogService`、仕様 4 章）

- `IBotLogService` を DI にシングルトン登録している（保存先は `AppContext.BaseDirectory` 直下の `logs/`）。
- `WriteAsync` は `SemaphoreSlim` で 1 件ずつ直列に追記する。日時はロックの中で取得するため、ファイル内の行の順序と日時の順序が一致する。書き込みに失敗すると `IOException` を送出するので、呼び出し側でボットの処理を止めないよう捕捉すること。
- JSON は 1 行に収め（インデントなし）、日本語をエスケープせず、null の項目は出力しない。プロパティ名は camelCase、種別（`BotLogKind`）は文字列で保存する。ファイルは BOM なしの UTF-8。
- 日時・日付は `TimeProvider` から取得する（既定は `TimeProvider.System`）。テストでは `Fakes/FakeTimeProvider` で現在時刻とタイムゾーンを固定する。
- `EntryWritten` イベントは書き込んだスレッドから発生する。ログ画面で使う場合は UI スレッドに戻すこと。
- エラーのログには、`BotLogService.FormatException` で整形した例外の種類とメッセージ（内部例外を含む）を `errorDetail` として記録する。
- 種別「ツール」（`BotLogKind.Tool`）のログには、`BotLogToolInfo`（ツール名・呼び出し元 `ToolCaller`・引数・成否・所要時間）を `tool` として付ける（仕様 7.7）。`ChatBotService` が、ツールを実行するたびに記録する（失敗したときは `errorDetail` も付ける）。ログ画面は、`Tool` の有無・`Tool.Caller`・`Tool.Succeeded` を `DataTrigger` で見て、呼び出し元・引数の表示と、失敗したときのアイコンの色を切り替える。

### 会話履歴（`Services/ConversationHistoryStore`、仕様 2.3）

- `IConversationHistoryStore` を DI にシングルトン登録している。履歴はメモリ上にのみ保持する（アプリ終了で消え、ボットの停止では消えない）。
- キーはチャンネル ID（DM は DM チャンネルの ID。`IIncomingMessage.ChannelId`）。値は OllamaLib の `ChatMessage` のリスト。
- 追加は発言と応答の組（`AddExchange`）で行う。応答の生成・送信に成功したときだけ呼ぶことで、失敗した発言を履歴に残さない。
- 保持件数（1〜100、既定 20）は呼び出しごとに引数で渡す。`AddExchange` では超えた分を古いものから捨て、`GetHistory` では直近の件数分だけを返すため、設定を変更すると次の応答から反映される（仕様 2.7）。
- 全体を 1 つのロックで保護しており、複数のチャンネルから同時に呼んでもよい。`GetHistory` はコピーを返す。
- 履歴の版（`GetVersion`）は、チャンネルの履歴を消去する（`Clear` / `ClearAll`）たびに変わる。`ChatBotService` は応答の生成を始める前に版を控え、`AddExchange` に渡す。生成中に `/reset` で消去されていれば追加しない（仕様 7.2.2）。

### Discord トークンの暗号化（`Services/TokenProtector`、仕様 3.5）

- `ITokenProtector` を DI にシングルトン登録している。DPAPI（`ProtectedData`、`DataProtectionScope.CurrentUser`）で暗号化し、Base64 文字列にして設定ファイルに保存する想定。
- 同じユーザーの別アプリが DPAPI で暗号化したデータと区別するため、アプリ固有の追加エントロピーを使う。
- 空のトークンは「未設定」として、暗号化せず空文字列のまま扱う。
- 復号（`TryUnprotect`）は例外を投げず、失敗したら false を返す（未設定、Base64 として不正、別ユーザー・別 PC で暗号化された、データが壊れている）。呼び出し側は、暗号化したトークンが空でないのに false が返った場合を「復号できない」としてログに記録し、トークンを未設定として扱う。
- 平文のトークンをログ・例外メッセージ・画面に出さないこと。

### ツールとコマンドの権限（`Services/PermissionService`、仕様 7.5）

- 権限 1 件は `FeaturePermission`（有効・無効、すべてのチャンネルか・チャンネル ID の一覧、ロールの範囲 `PermissionRoleScope`・ロール ID の一覧、DM で使えるか）。JSON に保存するため、値を保持するだけの可変のクラスにしている。チャンネル・ロールは ID だけを保存する（Discord 全体で一意のため）。
- `PermissionSettingData` の `Commands` / `Tools`（名前 → `FeaturePermission`）に、利用者が変更したものだけを保存する。保存していないものは `BuiltInPermissions.GetDefault` の既定値（組み込みは仕様 7.5.1 の表、それ以外は無効）を使う。
- 判定（`PermissionEvaluator.IsAllowed`）は仕様 7.5.2 の手順どおり。場所と使う人の情報は `PermissionContext`（`From` で `IIncomingMessage` / `ISlashCommandContext` / `IAutocompleteContext` から作る）で渡す。スレッドは `EffectiveChannelId`（親チャンネル）で判定する。
- `IPermissionService` を DI にシングルトン登録している。応答の処理（スレッドプール）と設定画面（UI スレッド）から同時に呼べるよう、設定の一覧の読み書きと設定ファイルへの保存を 1 つのロックで保護し、受け渡す値は複製する（受け取った値を変えても設定は変わらない。変えるには `SetPermission` を呼ぶ）。
- `SetPermission` / `ResetPermission` はその場で設定ファイルに保存し、`PermissionChanged` を発生させる（コマンドの登録し直しなどに使う想定）。
- 設定ファイルで一覧や項目が null になっていても、既定値で判定する。

### スラッシュコマンド（`Services/SlashCommandService`・`Services/CommandRegistrationService`・`Services/Commands/`、仕様 7.2）

- コマンド 1 つは `ISlashCommandHandler`（名前・登録する定義・実行・オートコンプリートの候補）として実装し、`Services/Commands/` に置く（`ResetCommandHandler` / `PresetCommandHandler` / `ModelCommandHandler` / `ToolsCommandHandler`）。DI に `ISlashCommandHandler` として登録した順が、登録の順になる。新しいコマンドを追加するときは、ハンドラーを作って DI に登録し、権限の既定値を `BuiltInPermissions` に加える。
- `SlashCommandService` は、受け付けたコマンドをスレッドプールで、受信のログ（本文は `/model name:xxx` の形）→ 権限の確認（`IPermissionService`、`PermissionContext.From`）→ ハンドラーの実行、の順に処理する。権限がない・無効・不明なコマンドには「権限がありません」、ハンドラーの想定外の例外には「コマンドの実行に失敗しました。」を、実行した人だけに見えるメッセージで返す。ハンドラーは権限の確認・受信のログ・想定外のエラーの応答を扱わなくてよい。
- `/preset`・`/model` の `name` が空欄のときは、候補の先頭に「一覧を表示する」選択肢（値は `CommandChoices.ShowListValue`。プリセット名・モデル名と重ならない 51 文字以上の文字列）を置き、`CommandChoices.GetName` でこの値を「省略」として扱う。Discord はコマンドを選ぶと候補を開き、Enter で先頭の候補を選ぶため、省略して実行するにはこの選択肢が必要（実環境で確認）。オートコンプリートのハンドラーには、候補の表示名の言語（GUI の表示言語）を渡す。
- オートコンプリートは、権限がある場合だけハンドラーに候補を問い合わせ、2 秒（`DefaultAutocompleteTimeout`）以内に用意できなければ候補なしで応答する。入力のたびに届くため、失敗してもログには記録しない。
- `CancelAll` / `WhenIdleAsync` で、実行中のコマンドを中断して終わるのを待てる。`BotControlService.StopAsync` が、応答の処理とあわせて呼ぶ。
- すぐに終わらない処理（Ollama への問い合わせなど）の前には、ハンドラーが遅延応答（`DeferAsync`）を返す。`/model` は、遅延応答を実行した人だけに見える形で返し、変更したことは `FollowupAsync` で全員に知らせる。
- `/preset` は、プリセットの読み書きが手元で終わるため遅延応答を返さない。切り替えは `IPresetService.Assign` / `Unassign` で行い（会話履歴の消去もそこで行われる）、既定のプリセットを選んだ場合は割り当てを解除する（スレッドで親チャンネルに割り当てがある場合は、既定のプリセットを割り当てる）。
- `/model` の設定の変更は、コンストラクターで受け取る関数（既定は `UiThread.RunAsync`）で UI スレッドに戻して行う。設定画面（`SettingsViewModel`）はボット設定の `Model` の変更を購読していて、画面を開いたままでも表示が追従する。
- `CommandRegistrationService.RequestSync` は、稼働中であれば、ボットが参加しているすべてのサーバーについて、選ばれたサーバーには有効なコマンド（`ISlashCommandService.GetCommandDefinitions`）を、選ばれていないサーバーには空の一覧を登録する（`IDiscordBotClient.RegisterGuildCommandsAsync`）。登録の実行中に要求された場合は、終わってから 1 回だけ登録し直す。サーバーごとの失敗はエラーログに記録して、ほかのサーバーを続ける。
- 登録し直しのきっかけ: コマンドの有効・無効の変更（`IPermissionService.PermissionChanged` を `CommandRegistrationService` 自身が購読し、登録するコマンドの名前が最後に登録したときから変わった場合だけ要求する。チャンネル・ロールの変更では登録し直さない）、稼働中になったとき・表示言語の切り替え（`UpdateCulture`）・登録先のサーバーの変更（`BotSettingData.CommandGuildIds`）（いずれも `BotControlService` が要求する）。

### システムプロンプトのプリセット（`Services/PresetService`、仕様 7.3）

- プリセット 1 つは `PromptPreset`（ID・名前・説明・本文）。設定は `PresetSettingData`（プリセットの一覧・既定のプリセットの ID・チャンネル ID → `ChannelPresetAssignment`（プリセットの ID と表示用の場所））として設定ファイルに保存する。既定のプリセット・割り当ては ID で記録するため、名前を変えても保たれる。
- `IPresetService` を DI にシングルトン登録している。設定の読み書きと保存は 1 つのロックで保護し、返す値は複製する（変えても設定は変わらない）。変更はその場で保存し、`PresetsChanged` を発生させる。
- 呼び出しのたびに、足りない項目の補完・以前の設定からの移行（プリセットがなければ、`BotSettingData.SystemPrompt` か表示言語の既定の文から、既定のプリセット「標準」/「Standard」を作る）・既定のプリセットの補正を行い、補ったときは保存する（仕様 7.3.3）。
- 使うプリセット（`Resolve(PresetTarget)`）は、DM なら既定 → チャンネル（スレッド）の割り当て → 親チャンネルの割り当て → 既定、の順に決める。割り当て先のプリセットがない割り当ては無視する（仕様 7.3.2）。
- 割り当て・解除・削除で、そのチャンネルで使うプリセットが変わった場合は、そのチャンネルの会話履歴を消去する（`IConversationHistoryStore.Clear`）。既定を変えた場合は、自身に有効な割り当てがあるチャンネル以外の会話履歴を消去する（`IConversationHistoryStore.ClearAllExcept`。前のプリセットでの会話が残っていると、モデルがその口調を引き継ぐため）。本文の編集では消去しない。
- 名前・説明の検証（`ValidateName` / `ValidateDescription`）は、問題があれば理由を GUI の表示言語で返す。`Add` / `Update` は同じ検証に通らなければ `ArgumentException` を投げる。名前の重なりは大文字・小文字を区別しない。
- 本文の編集は「プリセット」画面で行う（設定画面の「システムプロンプト」は廃止した）。

### 応答の流れの制御（`Services/ChatBotService`、仕様 2.4〜2.8）

- `Enqueue(IIncomingMessage)` で発言を受け付け、すぐに戻る。処理は `Task.Run` でスレッドプールに移すため、Discord の受信イベントから直接呼んでよい。
- チャンネルごとに「最後に追加した処理のタスク」を持ち、次の発言の処理はそれを待ってから始める（タスクの数珠つなぎ）。これにより、同じチャンネルの発言は受け取った順に 1 件ずつ、別のチャンネルの発言は並行して処理される（仕様 2.7）。`SemaphoreSlim` は待機の順序を保証しないため使わない。
- 設定値（モデル・システムプロンプト・履歴件数・言語）は `Func<IIncomingMessage, ChatBotSettings>` から、発言の処理を始める時点で 1 回だけ取得する（処理中に設定が変わっても影響を受けない。仕様 2.7）。システムプロンプトは、発言の場所で決まるプリセットの本文（仕様 7.3.2）。
- 1 件の処理: 受信ログ → 問い合わせ内容の組み立て（システムプロンプト、履歴、`表示名: 本文`）→ 入力中表示をしながら `IOllamaClient.ChatAsync` → `IIncomingMessage.SendResponseAsync` → 履歴への追加 → 応答ログ。履歴への追加は返信まで成功したときだけ行う。
- エラー時は、例外のメッセージと `BotLogService.FormatException` の結果をエラーログに記録し、`GetErrorReply` で決めたメッセージ（`OllamaErrorKind` が `ConnectionFailed` / `Timeout` ならそれぞれ専用の文言、それ以外は「応答の生成に失敗しました。」）を GUI の表示言語で返信する。返信にも失敗した場合はログに記録するだけにする（仕様 2.8）。
- `CancelAll` は、処理中・処理待ちの発言をすべて中断する（返信も履歴への追加もしない。仕様 3.2）。`WhenIdleAsync` で、中断した処理が終わるのを待てる。ボットの停止時は `CancelAll` → `WhenIdleAsync` → Discord からの切断、の順に呼ぶ想定。
- ログの書き込みに失敗しても、応答の処理は止めない（例外を握りつぶす）。

### ツールを使った応答の流れ（`Services/ChatBotService`・`Services/ToolService`・`Services/ModelCapabilityCache`、仕様 7.4）

- ツール 1 つは `Services/Tools/IChatTool`（名前・`GetDefinition(culture)`・`ExecuteAsync(引数, culture, token)`）。DI に `IChatTool` として登録すると、`ToolService` が登録した順に扱う（名前が重なるものは先に登録したものだけ）。新しい組み込みツールを追加するときは、`IChatTool` を実装して DI に登録し、権限の既定値を `BuiltInPermissions` に加える。
- `IToolService.GetAvailableTools(PermissionContext)` は、権限（`IPermissionService.IsAllowed`）を満たすツールだけを返す。`ChatBotService` は発言ごとに `PermissionContext.From(発言)` で問い合わせる。
- `IModelCapabilityCache.SupportsToolsAsync` は、`IOllamaClient.GetModelCapabilitiesAsync` の結果を、Ollama の URL とモデル名ごとに 5 分間（`ModelCapabilityCache.CacheDuration`）覚える。確認に失敗した場合は false を返し、覚えない（次の発言で確認し直す）。停止による中断だけは例外のまま投げる。
- `ChatBotService` は、使えるツールがあるときだけモデルの機能を確認し、対応していればツール付きの `ChatAsync` を呼ぶ。ツールの呼び出しがある間は、呼び出し（`ChatMessage.FromToolCallResult`）と結果（`ChatMessage.ToolResult(ToolCall, string)`）を問い合わせに加えて繰り返す。
  - 実行できるのは、その発言で LLM に渡したツールだけ（名前は大文字・小文字を区別する）。渡していないツールの呼び出しには「使えない」旨を返す。
  - 呼び出し 1 つを 1 回と数え、上限（`ChatBotSettings.ToolCallLimit`、1〜20 に丸める）を超える呼び出しには「上限に達した」旨を返す。上限に達したら、経過を付けたまま、ツールを渡さない `ChatAsync` で最後の問い合わせを行う。その応答の本文が空ならエラーにする。
  - ツールは `Task.Run` で実行し、`WaitAsync` でも待つため、中断に応じないツールでもタイムアウト（`ToolTimeout`、30 秒）で打ち切れる。失敗・タイムアウトは、その旨を結果として LLM に返す。結果は `TruncateToolResult` で最大の長さ（`ToolResultMaxLength`、8000 文字）に切り詰める（サロゲートペアの途中では切らない）。
  - 使用したツール（実行したもの。失敗・タイムアウトを含む）は、重複を除いて最初に使った順に、`FormatUsedTools` で返信の末尾に付ける（`ShowUsedTools` が false なら付けない）。会話履歴・応答ログには、最後の応答の本文だけを入れる。
  - LLM に返す結果の文言（`ChatBot_ToolResult*`）は、発言の設定値の言語（GUI の表示言語）にする。
  - ツールを実行するたびに、種別「ツール」のログを記録する（所要時間は `Stopwatch` で測る。引数は `FormatToolLogArguments` で 1 行の JSON にして 500 文字で切り詰める）。上限を超えた・渡していないツールの呼び出しと、停止による中断は記録しない。
- 組み込みツール `get_current_time` は `Services/Tools/CurrentTimeTool`。現在時刻とタイムゾーンは `TimeProvider`（既定は `TimeProvider.System`）から取得するため、テストでは `FakeTimeProvider` で固定できる。結果は ISO 8601・表示言語の形の日時と、タイムゾーンの ID・UTC からのずれの 2 行（仕様 7.4.3）。
- `/tools`（`ToolsCommandHandler`）は、`PermissionContext.From(コマンド)` で `IToolService.GetAvailableTools` を呼ぶ（発言のときと同じ絞り込み）。使えるツールがあれば遅延応答を返してから、使用中のモデル（`BotSettingData.Model`）を `IModelCapabilityCache` で確認し、対応していなければその旨を添える。
- `IModelCapabilityCache` は、応答の流れ・`/tools`・設定画面のモデルの選択肢で共有する（どこかで確認した結果を 5 分間使い回す）。

### MCP プラグインの取り込み（`Services/PluginService`・`Services/Plugins/`、仕様 7.2.3・7.3.5・7.6）

- `PluginService`（`IPluginService`）は、`StartAsync` で `plugins/` を読み込み（`PluginManifestLoader.LoadAll`）、`AppConfig.PluginSetting` で有効にしたもののうち、確認したときと `version`・`command`・`args` が同じもの（`PluginService.IsApproved`）だけを `IPluginHost.StartAsync` に渡す。設定値は環境変数にし（保存していなければ既定値）、`secret` 型は `ITokenProtector` で復号する（復号できなければ渡さずにログに記録する。平文は記録しない）。
  - コマンドの名前の重なりは、このときにマニフェストで確かめる（組み込みコマンドの名前 → 先に読み込んだプラグインの順に優先）。
  - 起動・停止は `SemaphoreSlim` で 1 つずつ行う。`IPluginHost.StartAsync` の呼び出しはその中で行い、最初の起動が終わるのを待つのはその外で行う（`PluginHost` は呼び出した時点で自身のロックを取るため、後から届いた停止は必ず起動の後に行われる。最初の起動を待つ間も停止できる）。
- `IPluginHost.StateChanged` を受けて、状態の変化をログに記録する（起動した・起動し直す・停止したはシステム、起動に失敗した・異常終了した・やめたはエラー。詳細はエラー詳細）。起動したときは `IPluginHost.GetPlugins` のツール・プロンプトから、ツール（`PluginChatTool`）・コマンド（`PluginCommandHandler`）を作り直し、引数を持たないプロンプトの本文をバックグラウンドで取得してプリセットにする（1 つあたり 30 秒まで。取得している間に起動し直した場合は、古い結果を捨てる）。
- プラグインごとの状態・ツール・コマンド・プリセットは、ボットを停止しても覚えておく（このアプリを終了するまで。次の `StartAsync` で、有効でなくなったプラグインのものは捨てる）。
  - `GetKnownTools` / `GetKnownCommands`: 一度でも起動したプラグインのもの（一覧の表示・コマンドの振り分け）。`GetRunningTools`: 起動済み（`Running`）のプラグインのもの（LLM に渡す）。`GetActiveCommands`: 起動し直すのをやめた（`Failed`）プラグインを除いたもの（Discord に登録する）。`GetPresets`: 取得したプリセット（停止後も選べる）。
  - 変化は `PluginsChanged` で知らせる（プラグインを動かしているスレッドから発生する）。`ToolService`・`SlashCommandService`・`PresetService` が、それぞれの変更の通知として転送する。
- `PluginChatTool`: LLM に渡す名前は `PluginChatTool.GetToolName`（id の `.`・`-` を `_` にして `__` でツール名とつなぐ）。説明・引数の型はプラグインのものをそのまま使う。`isError` の結果は `PluginToolFailedException`（メッセージはツールの本文）にして投げ、`ChatBotService` が失敗として LLM に返す。
- `PluginCommandHandler`: 遅延応答（全員に見える）→ `PluginCommandOptions.BuildArguments` で引数の JSON を作って実行 → 結果（8000 文字に切り詰める）に差し替え、の順に行い、種別「ツール」のログ（呼び出し元 `Command`）を記録する。タイムアウト（30 秒）は、中断に応じないプラグインでも `WaitAsync` で打ち切る。
- `PluginCommandOptions.TryConvert`: ツールの `inputSchema` から、コマンドの引数（文字列・整数・数値・真偽値、列挙は選択肢。必須を先に）を作る。変換できない型・名前・数のものは false を返す（コマンドにしない）。
- `PresetService` は、利用者のプリセットの後ろにプラグインのプリセットを加える（名前が 100 文字を超えるもの・名前や ID が重なるものは除く）。プラグインのプリセットは `PromptPreset.PluginId` が設定された読み取り専用のもので（設定ファイルには保存しない）、変更・削除・既定にすることは `InvalidOperationException` になる。割り当ては ID（`plugin:<id>:<プロンプト名>`）で保存し、選べない間は無視する。
- `CommandRegistrationService` は、`ISlashCommandService.CommandsChanged` を受けて、登録するコマンドの定義（JSON にしたもの。`GetFingerprint`）が最後に登録したときから変わっていれば登録し直す。
- 「プラグイン」画面からの設定の読み書き（`Enable` / `Disable` / `SetValue` / `SetSecret` / `GetSecretState` / `GetConfig`）も `PluginService` が行う。設定（`AppConfig.PluginSetting`）の読み書きと保存は 1 つのロック（`_configLock`）で保護し、`StartAsync` はその中で作った設定の複製を使う（画面からの変更と同時に読まないため）。`secret` は `ITokenProtector.Protect` で暗号化して保存し、画面には状態（`PluginSecretState`）だけを返す。
- `ApplyChangesAsync` は、プラグインを起動している間（`IsActive`。`StartAsync` の後、`StopAsync` の前）は `StartAsync` を呼んですべてのプラグインを起動し直し、停止している間は、有効でなくなったプラグインの項目を除いて `PluginsChanged` を発生させる。

### ボットの起動・停止と状態管理（`Services/BotControlService`、仕様 3.2・3.3）

- 状態は `IDiscordBotClient.State`（`BotConnectionState`）をそのまま公開し、`StateChanged` も転送する。
- `GetMissingSettings` で、起動に必要な設定（トークン・モデル）のうち未設定のものを返す。保存されているトークンを復号できない場合も、トークンが未設定として扱う（仕様 3.5）。起動ボタンの有効・無効と、不足している設定の表示に使う。
- `StartAsync` は、不足している設定の確認とトークンの復号（復号できなければシステムログに記録）→ 表示言語の反映 → Ollama の URL の検証と反映 → `IDiscordBotClient.StartAsync` の順に行う。ログインの失敗は、状態が `Error` になったときにエラーログに記録する（二重に記録しないよう、`StartAsync` 自体は記録せずに例外を投げる）。
- `StopAsync` は、`IChatBotService.CancelAll` と `ISlashCommandService.CancelAll` → 両方の `WhenIdleAsync` → `IDiscordBotClient.StopAsync` → `IPluginService.StopAsync` の順に行う（応答の生成中の処理・実行中のコマンドを中断してから切断し、最後にプラグインを停止する）。
- 起動では、Discord に接続する直前に `IPluginService.StartAsync` を呼び、その完了は待たない（仕様 7.6.4）。ログインに失敗した場合（`IDiscordBotClient.StartAsync` が例外を投げた場合）と、回復しない切断でエラー状態になった場合は、プラグインを停止する。表示言語の切り替え（`UpdateCulture`）は、プラグインにも渡す。
- Discord の受信イベントのうち、発言は `IChatBotService.Enqueue` に、スラッシュコマンド・オートコンプリートは `ISlashCommandService` に渡す。稼働中になったとき（再接続を含む）・サーバーの一覧が変わったとき（`IDiscordBotClient.GuildsChanged`。接続直後にサーバーの情報が届いたときなど）・`UpdateCulture`・`BotSettingData.CommandGuildIds` の変更時に、`ICommandRegistrationService.RequestSync` を呼ぶ。`GuildsChanged` は `IBotControlService.GuildsChanged` として画面にも転送する。
- `RunStartupAsync` は、保持期間を過ぎたログの削除（削除した件数をシステムログに記録）と、自動起動が有効な場合の起動を行う。必要な設定がなければ起動せず、その旨をシステムログに記録する。例外は外に出さない。
- 状態の変化（接続・再接続・回復しない切断・停止）は、その時点の表示言語でシステムログ（回復しない切断はエラーログ）に記録する（仕様 4.1）。
- Ollama の URL は、起動時に加えて、設定（`BotSettingData.OllamaUrl`）が変更されたときにも反映する（正しい URL の場合のみ）。設定ファイルの再読み込みで `BotSettingData` が差し替わった場合に備え、`StartAsync` / `RunStartupAsync` の入り口で購読し直す。

### 設定画面（`ViewModels/Pages/SettingsViewModel`、仕様 3.4・3.6）

- ボット関連の設定値は、ViewModel のプロパティの変更時（`partial void On<プロパティ名>Changed`）に `Config.Data.BotSetting` へ書き戻し、その場で `Config.Save()` する。設定ファイルの値を画面に読み込んでいる間（`_isLoading`）は保存しない。
- トークンは、保存済みの値を画面に戻さない。入力欄（`TokenInput`、WPF-UI の `PasswordBox` の `Password` にバインド）に入力し、`SaveTokenCommand` で `ITokenProtector.Protect` してから保存する。状態は `IsTokenSet` / `IsTokenNotSet` / `IsTokenUndecryptable` で表示する。
- Ollama の URL は、`OllamaClient.TryCreateBaseAddress` で検証できた値だけを保存する（`IsOllamaUrlInvalid` でエラーを表示）。保存すると `BotControlService` が Ollama クライアントに反映する。
- モデル一覧は、画面を表示するたびに `RefreshModelsCommand` で取得する（取得の完了は待たずに画面を表示する）。取得中は `IsLoadingModels` で「更新」ボタンを無効にする。選択肢を作り直す間（`_isUpdatingModelList`）はコンボボックスの選択の変化を保存しないため、一時的に選択が外れても設定済みのモデルは消えない。
- 選択肢は `ModelListItem`（モデル名・ツールへの対応 `SupportsTools`）。コンボボックスは `SelectedValuePath="Name"` で `SelectedModel`（モデル名）にバインドする。一覧を表示したあと、Ollama の一覧にあるモデルを `IModelCapabilityCache` でまとめて確認し、終わるまで「更新」は押せない（仕様 7.4.2）。選択肢を作り直すときは、確認済みの結果を引き継ぐ。`IsSelectedModelToolUnsupported` で、選んでいるモデルが対応していない旨の案内を表示する。`IModelCapabilityCache` を渡さない場合（テストなど）は確認しない。
- 履歴件数・ログの保持日数は WPF-UI の `NumberBox`（値は `double`）にバインドし、保存時に `ClampToInt` で範囲内の整数に丸める。

### ボット制御画面（`ViewModels/Pages/BotControlViewModel`、仕様 3.2）

- `IBotControlService` の状態（`State`）・ユーザー名・不足している設定（`GetMissingSettings`）を表示する。画面を表示するたび（`OnNavigatedToAsync`）に読み直すため、設定画面で設定してから戻ると起動ボタンが有効になる。
- 状態の変化（`StateChanged`）は Discord.Net のスレッドから届くため、コンストラクターで受け取る関数（既定は `Application.Current.Dispatcher.BeginInvoke`）で UI スレッドに戻してから反映する。テストでは、その場で実行する関数を渡す。
- 起動・停止ボタンの有効・無効は、仕様 3.2 の表のとおり状態と不足している設定で決め、処理中（`IsBusy`）は両方とも無効にする。
- 起動できなかった理由はスナックバーで通知する。必要な設定がない・URL が正しくない（`InvalidOperationException`）は起動の処理の中で通知する。ログインの失敗は、無効なトークンのように起動の処理が終わったあとに非同期に判明することがあるため、エラー状態に変わったとき（`StateChanged`）に通知する（稼働中の回復しない切断も同じ。見出しは稼働中からなら「エラーが発生しました」、それ以外は「ボットを起動できませんでした」）。起動の処理の中で `DiscordBotException` を受け取った場合は、状態の変化ですでに通知していれば通知しない（二重通知の防止）。
- エラー状態の原因（`StateChanged` の `Error` のメッセージ）を `ErrorMessage` に保持して表示し、次に起動を始めたら（停止中・エラーから接続中に変わったら）消す。
- 状態・不足している設定の文言は、表示言語の切り替え（`LocalizationManager.PropertyChanged`）に合わせて作り直す。

### ログ画面（`ViewModels/Pages/LogViewModel`、仕様 4.4）

- 日付の選択肢は `IBotLogService.GetAvailableDates` に今日を加えたもの（新しい順）。画面を表示するたび・「再読み込み」のたびに作り直し、選択中の日付が選択肢から消えたら今日を選ぶ。今日の日付は `TimeProvider` から取得する（テストでは `FakeTimeProvider`）。
- 一覧（`Entries`）は `IBotLogService.ReadAsync` の結果を逆順（新しい順）に並べる。`BotLogEntry` をそのまま表示し、種別ごとのアイコン・色・文言は XAML の `DataTrigger` で切り替える（文言は `LocalizationManager` へのバインドなので、表示言語の切り替えにもそのまま追従する）。
- `IBotLogService.EntryWritten` は書き込んだスレッドから届くため、UI スレッドに戻してから、表示中の日付のログであれば一覧の先頭に追加する。選択肢にない日付（日付が変わった直後など）のログなら、その日付を選択肢に加える。
- 読み込み中に新しいログが届いた場合は、取りこぼしや重複を防ぐため、読み込み後にもう一度読み直す。また読み込みごとに通し番号を振り、日付を切り替えたときは最新の読み込みだけが一覧と読み込み中の表示を更新する。
- ログの一覧は `ListBox`（仮想化あり）で表示する。WPF-UI の `NavigationViewContentPresenter` は、ページへの移動時に外側のスクロール（`IsDynamicScrollViewerEnabled`）をページの `ScrollViewer.CanContentScroll` と同じ値にする（Wpf.Ui 4.3.0 の IL で確認）。ログ画面は `CanContentScroll="False"` を明示して外側のスクロールを無効にし、`ListBox` 自身にスクロールさせて仮想化を効かせている。

### 「ツールとコマンド」画面（`ViewModels/Pages/ToolsAndCommandsViewModel`、仕様 7.5.3）

- サーバー・チャンネル・ロールの一覧は `IBotControlService.GetGuilds`（稼働中でなければ空）、コマンドの一覧は `ISlashCommandService.CommandNames`、ツールの一覧は `IToolService.ToolNames`（一覧ではコマンドの後に並べる）、権限は `IPermissionService` から取得する。画面を表示したとき・「再読み込み」・ボットの状態が稼働中・停止・エラーに変わったとき・サーバーの一覧が変わったとき（`StateChanged` / `GuildsChanged` を UI スレッドに戻して）に作り直す。
- チェックボックスの項目は `SelectableItem`（選択が変わるとコンストラクターで受け取った関数を呼ぶ）。保存済みで一覧にない ID は、「不明（ID: 数字）」の項目として選択済みで加え、外せば保存した設定からも消える。
- 登録先のサーバーは、選択が変わるたびに `BotSettingData.CommandGuildIds` を新しいリストに差し替えて保存する（`BotControlService` が変更を受けて登録し直しを要求する）。
- 権限は、編集欄の値（有効・チャンネル・ロール・DM）が変わるたびに `FeaturePermission` を組み立てて `SetPermission` する。読み込み中（`_isLoading`）は保存しない。チャンネル・ロールの ID は、編集欄に表示している選択済みの項目（「不明」を含む）から集める。
- ラジオボタンは、`IsAllChannels` / `RoleScope` を元にした bool のプロパティにバインドし、true にされたときだけ反映する（外れたほうから届く false は無視する）。
- 「DM で使えるか」はツールのときだけ表示する。
- 画面全体はスクロールさせず、ツールとコマンドの一覧（`ui:ListView`）だけをスクロールさせる。ログ画面と同じく `CanContentScroll="False"` で外側のスクロールを無効にし、ページを行定義付きの `Grid` にして、権限の部分を残りの高さ（`*`）の行に置く。一覧のカードは `VerticalAlignment="Top"` のため、項目が少なければ内容の高さに縮み、行に収まらなければ一覧の中でスクロールする。

### 「プリセット」画面（`ViewModels/Pages/PresetsViewModel`、仕様 7.3.4）

- 一覧（`PresetListItem`）・割り当て（`PresetAssignmentItem`）・編集欄（`EditName` / `EditDescription` / `EditPrompt`）を持つ。画面を表示するたびに作り直し、選んでいたプリセットがなければ既定のプリセットを選ぶ。
- 編集欄は変更のたびに `IPresetService.Update` で保存する。名前・説明が `ValidateName` / `ValidateDescription` を通らない間は、エラー（`NameError` / `DescriptionError`）を表示し、その項目は保存済みの値を渡す（本文は常に保存する）。読み込み中（`_isLoading`）は保存しない。
- 削除は、コンストラクターで受け取る確認の関数（タイトル・本文 → 「削除」なら true）で確かめてから行う。DI では `IContentDialogService.ShowSimpleDialogAsync` を使う関数を渡し、テストでは記録して結果を返す関数を渡す。
- `IPresetService.PresetsChanged` は、この画面からの変更中（`_isApplying`）は無視し、それ以外（`/preset` での割り当てなど、ほかのスレッドから）は UI スレッドに戻して反映する。プリセットの増減があれば一覧を作り直し、なければ表示（名前・既定・割り当ての数・割り当ての一覧）だけを更新して、編集中の入力欄は変えない。

### サンプルのプラグイン（`samples/plugins/`、仕様 7.6.1）

- `example.dice`（Python）: MCP の Python SDK `mcp` 2.x（`from mcp.server import MCPServer`。1.x の `FastMCP` は 2.x で `MCPServer` に改名された）。マニフェストの `command` はプラグインのフォルダーの仮想環境の Python（`.venv\Scripts\python.exe`）で、`requirements.txt` は `mcp>=2.3,<3`。
- `example.notes`（C#）: `ModelContextProtocol` 2.3.1（サーバーの DI・ホスティングを含む。McpHostLib が使う `ModelContextProtocol.Core` と同じ版）と `Microsoft.Extensions.Hosting` 10.0.1。`Host.CreateApplicationBuilder` の既定のログは標準出力に出るため、`LogToStandardErrorThreshold` で標準エラーに出す。`plugin.json` は出力フォルダーにコピーする。
- サンプルの書き方の注意（SDK の挙動）は、プラグイン開発ガイド（`doc/plugin_development.md`）にまとめている。

### 「プラグイン」画面（`ViewModels/Pages/PluginsViewModel`、仕様 7.6.3）

- 一覧（`PluginListItem`）・読み込めなかったフォルダー（`PluginLoadErrorItem`）・選んだプラグインの設定項目（`PluginSettingItem`）を持つ。画面を表示するたび・「再読み込み」のたびに `IPluginService.LoadManifests` で読み直し、選んでいたプラグインを選んだままにする。
- 状態（無効・有効・確認が必要）は `PluginListItem.GetStatus`（`IPluginService.GetConfig` と `PluginService.IsApproved`）、動作の状態は `IPluginService.GetState` から作る。`IPluginService.PluginsChanged`（プラグインを動かしているスレッドから届く）を UI スレッドに戻して更新する。
- 「有効にする」は、コンストラクターで受け取る確認の関数（DI では `IContentDialogService.ShowSimpleDialogAsync`）で確かめてから `Enable` し、`ApplyChangesAsync` で反映する。反映の間（`IsBusy`）は、有効・無効・起動し直しを押せない。「プラグインを起動し直す」は `IPluginService.IsActive` のときだけ押せる。
- 設定項目（`PluginSettingItem`）は、型ごとの入力欄（`IsText` / `IsBoolean` / `IsChoice` / `IsSecret` で表示を切り替える）を持ち、変更した時点で `IPluginService.SetValue` / `SetSecret` で保存する。読み込み中（`_isLoading`）は保存しない。`number` は `double.TryParse`（`InvariantCulture`）で確かめ、正しくない間はエラーを表示して保存しない。`secret` は保存済みの値を読み込まない（状態だけを表示する）。
- 「フォルダーを開く」は、コンストラクターで受け取る関数（既定は、フォルダーを作ってから `explorer.exe` で開く）で行う。
- 画面全体はスクロールさせず、プラグインの詳細と設定（右側の `ScrollViewer`）だけをスクロールさせる。「ツールとコマンド」画面と同じく `CanContentScroll="False"` で外側のスクロールを無効にし、ページを行定義付きの `Grid` にして、残りの高さ（`*`）の行に `DockPanel` を置く。`DockPanel` の中身は、プラグインがない場合の案内（上）・読み込めないプラグイン・一覧と詳細（最後の子なので、残りの高さいっぱいに広がる）の順。左の一覧のカードは `VerticalAlignment="Top"` で、収まらなければ `ListBox` の中でスクロールする。
  - 読み込めないプラグインの欄は、スタイルの `DataTrigger`（`HasSelectedPlugin`）で置き場所を切り替える。一覧と詳細があるときは下（`Dock="Bottom"`、`MaxHeight` 240）に置き、多い分は欄の中の `ScrollViewer` でスクロールする（詳細の高さをつぶさないため）。読み込めたプラグインがないときは上（`Dock="Top"`、高さの制限なし）に置き、操作のボタンのすぐ下に表示する（下に置くと、空いた行の分だけ離れてしまうため）。

### スレッドに関する注意

- イベントごとの発生元のスレッドと受け取る側、ロックの一覧は `threads_and_events.md` にまとめている。
- Discord.Net のイベントやログの書き込み通知は UI スレッド以外で発火する。ViewModel のプロパティやログ一覧（`ObservableCollection`）を更新するときは、`Helpers/UiThread.Run`（`Application.Current.Dispatcher` 経由。アプリがないテストではその場で実行）で UI スレッドに戻すこと。ViewModel は、テストで同期実行に差し替えられるよう、UI スレッドで実行する関数をコンストラクターで受け取る（`BotControlViewModel` / `LogViewModel` / `PresetsViewModel` / `ToolsAndCommandsViewModel` / `PluginsViewModel`）。UI スレッド以外から設定を変更する場合（`/model`）は、完了を待てる `UiThread.RunAsync` を使う。
- Ollama の応答待ちで Discord.Net の Gateway スレッドをブロックしないよう、メッセージ受信ハンドラーから重い処理を切り離す。`ChatBotService.Enqueue` は内部で `Task.Run` に切り離すので、受信ハンドラーからそのまま呼んでよい。

### ViewModel の実装パターン

- MVVM には `CommunityToolkit.Mvvm`（`ObservableObject` / `[ObservableProperty]` / `[RelayCommand]`）を使う。
- `Setting<AppConfig>` はコンストラクター経由で各 ViewModel に注入し、`Config.Data` を直接読み書きする（`SettingsViewModel` を参照）。
- 設定値の変更を即時反映したい場合は `partial void On<プロパティ名>Changed(...)` で購読し、`Config.Data` への書き戻しと副作用（テーマ適用など）を行う（`SettingsViewModel.OnSelectedThemeChanged` / `OnSelectedLanguageChanged` が実装例）。

### 多言語化

- `LocalizationManager.Instance` はシングルトンで、`CurrentCulture`（`ja` / `en`）が変わると `PropertyChanged("Item[]")` を発火する。
- XAML からは `{Binding Source={x:Static helpers:LocalizationManager.Instance}, Path=[キー]}` のインデクサーバインディングで文言を取得する（`SettingsPage.xaml` が実装例）。
- `ObservableCollection` で構築するナビゲーションメニュー項目（`MainWindowViewModel.MenuItems` 等）は文言をバインディングできない。そのため `LocalizationManager.Instance.PropertyChanged` を購読し、`BuildMenuItems()` で再構築する方式を取る（STA スレッドでのみ再構築するガード付き）。
- 起動時は `ApplicationHostService.StartAsync` が `Config.Data.Language`（既定 `"ja"`）を `LocalizationManager.Instance.CurrentCulture` に適用する。
- 多言語化の対象は GUI の文言、Discord に送るエラーメッセージ（`Strings.resx` / `Strings.en.resx` で管理）、ライブラリが返す例外メッセージ（各ライブラリのリソースで管理し、アプリから `CultureInfo` を渡す）。いずれも GUI の表示言語に合わせる（仕様 2.8）。
- `Resources/Translations.cs` はテンプレート由来の未使用スタブ。
