# スレッドとイベントの一覧

処理がどのスレッドで動くか、イベントをどこで発生させ・誰が受け取るか、共有するデータをどのロックで守るかをまとめる。処理の流れは `sequence_diagram.md`、状態の移り変わりは `state_diagram.md` を参照すること。

- 「UI スレッド」は WPF の Dispatcher のスレッド、「Discord.Net のスレッド」は Discord.Net が Gateway の受信を処理するスレッド、「スレッドプール」は `Task.Run` などで動くスレッドを指す。
- アプリ（`DiscordLLMChatBot`）とライブラリは、`ConfigureAwait(false)` を使っていない。ただし `McpHostLib` の `PluginHost` は使っている。そのため、UI スレッドから始めた非同期処理は、`await` の後も UI スレッドに戻る。
- イベントを追加・削除したとき、発生させるスレッドや受け取る側の処理を変えたとき、ロックを追加・変更したときは、本書も更新すること。

## 1. 処理が動くスレッド

| スレッド | そこで動く主な処理 |
|---|---|
| UI スレッド | 画面の操作と ViewModel のすべての処理。<br>設定の変更（設定画面・各画面での保存）。<br>`BotControlService.StartAsync` / `StopAsync`（ボット制御画面の起動・停止、`MainWindow.OnClosing`）。<br>`BotControlService.RunStartupAsync`（`ApplicationHostService.StartAsync` から）。<br>表示言語の切り替え（`LocalizationManager.CurrentCulture`）。<br>`/model` による使用モデルの変更（`UiThread.RunAsync` で UI スレッドに戻して行う） |
| Discord.Net のスレッド | `DiscordBotClient` の受信イベント（発言・スラッシュコマンド・オートコンプリート）、接続・切断・サーバーの一覧の変化のイベント |
| スレッドプール | 発言 1 件の処理（`ChatBotService.RunAfterAsync`）。<br>ツールの実行（`Task.Run(...).WaitAsync`）。<br>スラッシュコマンド・オートコンプリートの処理（`SlashCommandService.Start`）。<br>コマンドの登録し直し（`CommandRegistrationService.SyncLoopAsync`）。<br>プラグインごとの処理（`PluginRunner.RunAsync`）と、その停止（`PluginHost.StopCoreAsync` の `ConfigureAwait(false)` の後）。<br>プラグインのプロンプトの取得（`PluginService.FetchPresetsAsync`）。<br>回復しない切断での停止（`DiscordBotClient.StopWithErrorAsync`） |

- Discord.Net のスレッドをふさがないよう、受信イベントの処理はすぐにスレッドプールへ切り離す（`ChatBotService.Enqueue`・`SlashCommandService.Enqueue` / `EnqueueAutocomplete` の中で `Task.Run`）。
- `DiscordBotClient` は、受信イベント（`MessageReceived`・`SlashCommandReceived`・`AutocompleteReceived`）の受け取り側が投げた例外を握りつぶす。Discord の受信処理を止めないため。
- 回復しない切断では、`Disconnected` イベントの中でクライアントを停止するとデッドロックする。そのため、`Task.Run` で `StopWithErrorAsync` を切り離す。

### UI スレッドに戻す方法

| 方法 | 動き | 使う場所 |
|---|---|---|
| `UiThread.Run(action)` | UI スレッドならその場で実行し、そうでなければ `Dispatcher.BeginInvoke` で実行を頼んですぐ戻る（完了は待たない）。アプリがない（テスト）ときはその場で実行する | 各 ViewModel のイベントの受け取り（コンストラクターで受け取る `_dispatch` の既定値）、`SettingsViewModel.OnBotSettingPropertyChanged` |
| `UiThread.RunAsync(action)` | UI スレッドならその場で実行し、そうでなければ `Dispatcher.InvokeAsync` で実行して、完了を待てるタスクを返す | `ModelCommandHandler`（使用モデルの変更と保存。コンストラクターで受け取る関数の既定値） |

- ViewModel は、UI スレッドで実行する関数をコンストラクターで受け取る（`BotControlViewModel` / `LogViewModel` / `PresetsViewModel` / `ToolsAndCommandsViewModel` / `PluginsViewModel`）。テストでは、その場で実行する関数に差し替える。
- `MainWindowViewModel` は、メニューの項目を作るのに STA スレッドが必要なため、表示言語の変化を受けたときに STA スレッドの場合だけメニューを作り直す。

## 2. イベントの一覧

### 2.1 ライブラリのイベント

| イベント | 発生させる場所とスレッド | 受け取る側と処理 |
|---|---|---|
| `IDiscordBotClient.StateChanged` | `DiscordBotClient.SetState`。<br>起動の `Connecting`・ログインの失敗の `Error`・停止の `Stopping` / `Stopped` は、`StartAsync` / `StopAsync` を呼んだ流れ（UI スレッド）。<br>接続の `Running`・一時的な切断の `Connecting` は Discord.Net のスレッド。<br>回復しない切断の `Error` は `Task.Run` のスレッド | `BotControlService.OnDiscordStateChanged`。状態に応じてログを書き（待たない）、`Running` なら `RequestSync` を呼び、`Error` ならプラグインを停止する（待たない）。最後に `IBotControlService.StateChanged` として転送する |
| `IDiscordBotClient.MessageReceived` | `DiscordBotClient.OnMessageReceivedAsync`（Discord.Net のスレッド。応答対象の発言だけ） | `BotControlService.OnMessageReceived` → `ChatBotService.Enqueue`（すぐ戻る） |
| `IDiscordBotClient.SlashCommandReceived` | `DiscordBotClient.OnSlashCommandExecutedAsync`（Discord.Net のスレッド） | `BotControlService.OnSlashCommandReceived` → `SlashCommandService.Enqueue`（すぐ戻る） |
| `IDiscordBotClient.AutocompleteReceived` | `DiscordBotClient.OnAutocompleteExecutedAsync`（Discord.Net のスレッド） | `BotControlService.OnAutocompleteReceived` → `SlashCommandService.EnqueueAutocomplete`（すぐ戻る） |
| `IDiscordBotClient.GuildsChanged` | `DiscordBotClient.RaiseGuildsChanged`（Discord.Net のスレッド。サーバーの情報が届いた・使えなくなった・参加した・外れた・名前が変わったとき。稼働中だけ） | `BotControlService.OnGuildsChanged`。`RequestSync` を呼び、`IBotControlService.GuildsChanged` として転送する |
| `IPluginHost.StateChanged` | `PluginHost.Raise`。<br>`Started`・`StartFailed`・`Exited`・`Restarting`・`GaveUp` は `PluginRunner` のスレッド（スレッドプール）。<br>`Stopped` は `StopCoreAsync` の `ConfigureAwait(false)` の後のスレッド。<br>受け取る側が投げた例外は握りつぶす | `PluginService.OnHostStateChanged`。ログを書き（待たない）、`Started` ならツール・コマンドを作り直してプロンプトの取得を始める（待たない）。最後に `PluginsChanged` を発生させる |

### 2.2 アプリのイベント

| イベント | 発生させる場所とスレッド | 受け取る側と処理 |
|---|---|---|
| `IBotControlService.StateChanged` | `BotControlService.OnDiscordStateChanged` が転送する（`IDiscordBotClient.StateChanged` と同じスレッド） | `BotControlViewModel`：UI スレッドに戻して、状態・ボタン・エラーの表示を更新し、エラーならスナックバーで通知する。<br>`ToolsAndCommandsViewModel`：`Running`・`Stopped`・`Error` のときだけ、UI スレッドに戻して一覧を作り直す（`Reload`） |
| `IBotControlService.GuildsChanged` | `BotControlService.OnGuildsChanged` が転送する（Discord.Net のスレッド） | `ToolsAndCommandsViewModel`：UI スレッドに戻して `Reload` |
| `IBotLogService.EntryWritten` | `BotLogService.WriteAsync`。書き込みのロックを放した後、`WriteAsync` を呼んだ流れのスレッド（UI スレッド・スレッドプールなど、どこからでも） | `LogViewModel`：UI スレッドに戻して、表示中の日付のログなら一覧の先頭に加える |
| `IPermissionService.PermissionChanged` | `PermissionService.SetPermission` / `ResetPermission`（「ツールとコマンド」画面から呼ぶため UI スレッド） | `CommandRegistrationService`：コマンドの変更で、登録するコマンドの定義が変わっていれば `RequestSync` を呼ぶ |
| `IPluginService.PluginsChanged` | `PluginService.OnChanged`。受け取る側が投げた例外は握りつぶす。<br>`StartAsync`（`_entries` を差し替えた後）は、`StartAsync` を呼んだ流れのスレッド。<br>`ApplyChangesAsync`（停止中に一覧から除いた後）は、呼んだ流れ（UI スレッド）。<br>`OnHostStateChanged` は、`IPluginHost.StateChanged` と同じスレッド。<br>`FetchPresetsAsync`（プリセットを取得した後）は、スレッドプール | `ToolService`：`ToolsChanged` として転送する。<br>`SlashCommandService`：`CommandsChanged` として転送する。<br>`PresetService`：`PresetsChanged` として転送する。<br>`PluginsViewModel`：UI スレッドに戻して、状態の表示を更新する |
| `IToolService.ToolsChanged` | `ToolService` が `PluginsChanged` を転送する（同じスレッド） | `ToolsAndCommandsViewModel`：UI スレッドに戻して、一覧と編集欄を作り直す |
| `ISlashCommandService.CommandsChanged` | `SlashCommandService` が `PluginsChanged` を転送する（同じスレッド） | `CommandRegistrationService`：登録するコマンドの定義が変わっていれば `RequestSync` を呼ぶ。<br>`ToolsAndCommandsViewModel`：UI スレッドに戻して、一覧と編集欄を作り直す |
| `IPresetService.PresetsChanged` | `PresetService.OnChanged`。<br>「プリセット」画面からの変更は UI スレッド。<br>`/preset` による割り当ての変更はスレッドプール。<br>`PluginsChanged` の転送は、そのスレッド | `PresetsViewModel`：この画面からの変更中（`_isApplying`）は無視する。それ以外は、UI スレッドに戻して一覧と割り当ての表示を更新する（編集中の入力欄は変えない） |

### 2.3 設定と表示言語の変更の通知

| イベント | 発生させる場所とスレッド | 受け取る側と処理 |
|---|---|---|
| `BotSettingData.PropertyChanged` | ボット設定の項目を変えたとき（UI スレッド。`/model` も UI スレッドに戻して変える） | `BotControlService.OnBotSettingChanged`：`CommandGuildIds` なら `RequestSync` を呼び、`OllamaUrl` が正しい URL なら Ollama クライアントに反映する。<br>`SettingsViewModel.OnBotSettingPropertyChanged`：`Model` なら、UI スレッドで選択肢を作り直す（`/model` での変更を画面に反映する） |
| `LocalizationManager.PropertyChanged`（`Item[]`） | `CurrentCulture` を変えたとき（設定画面の言語の切り替え。UI スレッド） | `ApplicationHostService.OnLocalizationChanged`：`BotControlService.UpdateCulture` を呼ぶ。そこから、ライブラリ・プラグインへの言語の受け渡しと、`RequestSync` を行う。<br>`MainWindowViewModel`：STA スレッドならメニューを作り直す。<br>`BotControlViewModel` / `PluginsViewModel`：UI スレッドに戻して文言を作り直す。<br>XAML のバインド：文言を取り直す |

- 設定ファイルの再読み込みで `BotSettingData` が差し替わった場合に備え、購読し直す処理がある。`BotControlService` は `StartAsync` / `RunStartupAsync` の入り口で、`SettingsViewModel` は画面を表示するときに購読し直す。

### 2.4 イベントのつながり（プラグインの状態の変化）

プラグインの状態の変化は、次のように画面と Discord への登録まで伝わる。

```mermaid
flowchart LR
    PH["IPluginHost.StateChanged<br>（PluginRunner のスレッド）"] --> PS["PluginService.OnHostStateChanged"]
    PS --> PC["IPluginService.PluginsChanged"]
    FP["PluginService.FetchPresetsAsync<br>（スレッドプール）"] --> PC
    PC --> TS["IToolService.ToolsChanged"]
    PC --> SC["ISlashCommandService.CommandsChanged"]
    PC --> PR["IPresetService.PresetsChanged"]
    PC --> PVM["PluginsViewModel<br>（UI スレッドに戻す）"]
    TS --> TVM["ToolsAndCommandsViewModel<br>（UI スレッドに戻す）"]
    SC --> TVM
    SC --> CRS["CommandRegistrationService<br>定義が変わったら RequestSync"]
    PR --> PRVM["PresetsViewModel<br>（UI スレッドに戻す）"]
    CRS --> SYNC["SyncLoopAsync<br>（スレッドプール）"]
```

## 3. ロックと共有データ

| クラス | ロック | 守るもの |
|---|---|---|
| `Setting<T>` | `_saveLock`（`lock`） | 設定ファイルへの書き込み（UI スレッド以外からも保存されるため） |
| `BotLogService` | `_writeLock`（`SemaphoreSlim`） | ログファイルへの追記。日時もロックの中で取得し、行の順序と日時の順序をそろえる |
| `ConversationHistoryStore` | `_lock` | チャンネルごとの会話履歴と、履歴の版 |
| `ChatBotService` | `_lock` | チャンネルごとの最後のタスク（`_tails`）と、中断のトークン（`_cancellation`） |
| `SlashCommandService` | `_lock` | 実行中のタスク（`_running`）と、中断のトークン（`_cancellation`） |
| `CommandRegistrationService` | `_lock` | 登録のタスク（`_syncTask`）・`_isRunning`・`_isPending`・`_lastFingerprint` |
| `ModelCapabilityCache` | `_lock` | Ollama の URL とモデル名ごとの確認結果と、覚えた時刻 |
| `PermissionService` | `_lock` | 権限の設定の読み書きと保存 |
| `PresetService` | `_lock` | プリセットの設定の読み書きと保存 |
| `PluginService` | `_lifecycle`（`SemaphoreSlim`） | 起動・停止を 1 つずつ行う。`IPluginHost.StartAsync` を呼ぶまで持ち、最初の起動が終わるのを待つ間は持たない |
| `PluginService` | `_lock` | プラグインごとの項目（`_entries`。状態・ツール・コマンド・プリセット・世代） |
| `PluginService` | `_configLock` | プラグインの設定（`AppConfig.PluginSetting`）の読み書きと保存。`StartAsync` は、この中で作った設定の複製を使う |
| `DiscordBotClient` | `_lifecycleLock`（`SemaphoreSlim`） | 起動・停止・回復しない切断による停止を 1 つずつ行う |
| `DiscordBotClient` | `_stateLock` | 接続状態（`_state`） |
| `PluginHost` | `_lifecycleLock`（`SemaphoreSlim`） | 起動・停止を 1 つずつ行う |
| `PluginHost` | `_sessionLock` | 動かしているプラグインの一覧（`_session`）の参照 |
| `PluginHost.PluginRunner` | `_lock` | プラグイン 1 つの状態・接続・起動し直した回数。停止のトークンの確認と接続の保存も、この中で行う |

- 値を返すサービス（`PermissionService`・`PresetService`・`ConversationHistoryStore.GetHistory`）は、ロックの中で複製して返す。受け取った値を変えても、保存した設定は変わらない。
- `SemaphoreSlim` は待機の順序を保証しない。そのため、同じチャンネルの発言を順に処理するのには使わない。`ChatBotService` は、チャンネルごとに前のタスクを待つ「タスクの数珠つなぎ」で順序を保つ。

## 4. 中断（`CancellationToken`）

| 持ち主 | 取り消すとき | 止まるもの |
|---|---|---|
| `ChatBotService._cancellation` | `CancelAll`（ボットの停止） | 処理中・処理待ちの発言（返信も履歴への追加もしない）。取り消した後は、新しいトークンに差し替える |
| `SlashCommandService._cancellation` | `CancelAll`（ボットの停止） | 実行中のコマンド・オートコンプリート（Discord には何も送らない）。取り消した後は、新しいトークンに差し替える |
| ツールの実行ごとの `CancellationTokenSource` | 30 秒のタイムアウト、または上の発言のトークンの取り消し | ツールの実行。中断に応じないツールでも、`WaitAsync` で待つのをやめる |
| プラグインのコマンドの実行ごとの `CancellationTokenSource` | 30 秒のタイムアウト、またはコマンドのトークンの取り消し | `tools/call`。SDK が MCP の取り消しの通知を送る |
| オートコンプリートごとの `CancellationTokenSource` | 2 秒のタイムアウト、またはコマンドのトークンの取り消し | 候補の用意（候補なしで応答する） |
| `PluginHost.Session.Stop` | `StopCoreAsync`（停止、または起動し直す前の停止） | プラグインごとの処理（接続の途中・起動し直す前の待ち） |
| プロンプトの取得ごとの `CancellationTokenSource` | 30 秒のタイムアウト | `prompts/get` |

- ボットの停止（`BotControlService.StopAsync`）は、まず発言とコマンドのトークンを取り消し、両方の `WhenIdleAsync` で処理が終わるのを待つ。そのあとで Discord から切断し、最後にプラグインを停止する。
