# クラス概要

本リポジトリ（アプリ `DiscordLLMChatBot`）と、submodule のライブラリ（`DiscordBotLib`・`OllamaLib`・`McpHostLib`）、サンプルのプラグインに含まれるクラス・インターフェース・レコード・列挙型の処理概要をまとめる。クラス同士の関係は `class_diagram.md` を参照すること。

- 対象は製品コード（テストプロジェクトは除く。テスト用のフェイクは `directory_structure.md` の `Fakes/` を参照）。
- 「種別」は、class / interface / record / enum / static（静的クラス）を示す。`internal` のものは「(internal)」を付ける。
- クラスを追加・削除・役割を変更したときは、本書と `class_diagram.md` も更新すること。

## 目次

1. [DiscordLLMChatBot（アプリ）](#1-discordllmchatbotアプリ)
2. [DiscordBotLib](#2-discordbotlib)
3. [OllamaLib](#3-ollamalib)
4. [McpHostLib](#4-mcphostlib)
5. [サンプルのプラグイン](#5-サンプルのプラグイン)

---

## 1. DiscordLLMChatBot（アプリ）

### 1.1 起動・ホスト（ルート・`Services/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `App` | class | アプリのエントリポイント。.NET Generic Host で DI コンテナを構築し、設定・各サービス・画面をシングルトン登録する。起動・終了でホストを開始・停止する。 |
| `ApplicationHostService` | class | `IHostedService` の実装。起動時に表示言語を適用し、言語の切り替えをボットに伝えるよう購読してからメインウィンドウを表示し、`IBotControlService.RunStartupAsync`（古いログの削除・自動起動）を呼ぶ。 |

### 1.2 共通基盤（`Common/`・`Base/`・`Helpers/`・`Resources/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `AppPaths` | static | 設定ファイル・ログ・`plugins/` の保存先を、実行ファイルのあるフォルダー（`AppContext.BaseDirectory`）を基準に返す。起動時の作業フォルダーに左右されないようにする。 |
| `Setting<T>` | class | 設定データ `T` を JSON ファイルに読み書きする。`Save` はロックで 1 つずつ書き込むため、UI スレッド以外から呼んでもよい（ComfyUILibs から移植）。 |
| `JsonLoader` | class | JSON ファイル・文字列の読み書きのユーティリティ。日本語をエスケープせず、インデント付きで出力する（ComfyUILibs から移植）。 |
| `ObservablePoint` / `ObservableSize` | class | 変更通知付きの座標・サイズ。ウィンドウの位置・大きさを設定ファイルに保存するために使い、WPF の `Point` / `Size` と相互変換できる。 |
| `LocalizationManager` | class | 表示文言を `Strings.resx`（日本語）/ `Strings.en.resx`（英語）から解決するシングルトン。`CurrentCulture` を変えると `Item[]` の変更を通知し、XAML のインデクサーバインディングで全画面の文言が切り替わる。 |
| `UiThread` | static | UI スレッド以外（Discord.Net・ログの書き込みなど）から届いた変更を、`Dispatcher` で UI スレッドに戻して実行する。完了を待てる `RunAsync` もある。アプリがないテストではその場で実行する。 |
| `EnumToBooleanConverter` | class (internal) | テーマ（`ApplicationTheme`）の値とラジオボタンの `IsChecked` を相互変換する値コンバーター。 |
| `Strings` | static (internal) | `Strings.resx` を参照する `ResourceManager` を公開する。`LocalizationManager` から使う。 |
| `Translations` | class | テンプレート由来の未使用スタブ（参照されていない）。 |

### 1.3 設定・データのモデル（`Models/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `AppConfig` | class | 設定ファイル `DiscordLLMChatBot_setting.json` のルート。ウィンドウ・表示言語・ボット・権限・プリセット・プラグインの各設定グループを持つ。 |
| `WindowSettingData` | class | ウィンドウの位置・大きさ・状態・テーマ・ペインの開閉を保持する。 |
| `BotSettingData` | class | ボット関連の設定（暗号化したトークン・Ollama の URL・モデル・履歴件数・ログ保持日数・自動起動・ツールの回数と表示・コマンドの登録先サーバー）を保持する。値の範囲チェックは画面側で行う。 |
| `PermissionSettingData` | class | 利用者が変更したツール・コマンドの権限（名前 → `FeaturePermission`）を保持する。保存していないものは既定値を使う。 |
| `FeaturePermission` | class | ツール 1 つ・コマンド 1 つの権限（有効・無効、チャンネル、ロールの範囲、DM で使えるか）。JSON に保存するための可変のクラス。 |
| `FeatureKind` / `PermissionRoleScope` | enum | 権限の対象の種類（`Command` / `Tool`）と、使えるロールの範囲（`Everyone` / `AdministratorsOnly` / `SelectedRoles`）。 |
| `PermissionContext` | record | 権限の判定に使う「場所と使う人」（DM か、サーバー・チャンネル・親チャンネル、ロール、管理者か）。`From` で受信メッセージ・コマンド・オートコンプリートから作る。 |
| `PresetSettingData` | class | プリセットの一覧・既定のプリセットの ID・チャンネルへの割り当てを保持する。読み書きは `IPresetService` を通して行う。 |
| `PromptPreset` | class | システムプロンプトのプリセット 1 つ（ID・名前・説明・本文）。`PluginId` が設定されたものは、プラグイン由来の読み取り専用のプリセット。 |
| `ChannelPresetAssignment` | class | チャンネルへのプリセットの割り当て（プリセットの ID と、表示用の場所 `サーバー名#チャンネル名`）。 |
| `PresetTarget` | record | プリセットを決める対象の場所（DM か、チャンネル、スレッドの親チャンネル）。`From` で受信メッセージ・コマンドから作る。 |
| `PluginSettingData` | class | プラグインの設定（id → `PluginConfig`）を保持する。 |
| `PluginConfig` | class | プラグイン 1 つの設定。有効かどうか・確認したときの `version`・`command`・`args`・設定値（`secret` は暗号化した値）を持つ。 |
| `PluginSecretState` | enum | `secret` 型の設定値の状態（未設定・設定済み・復号できない）。 |
| `ChatBotSettings` | record | 発言 1 件の処理に使う設定値のスナップショット（モデル・システムプロンプト・履歴件数・言語・ツールの回数や表示・タイムアウトなど）。処理の開始時に 1 回だけ作り、処理中の設定変更の影響を受けないようにする。 |
| `MissingBotSettings` | enum (Flags) | ボットの起動に必要で未設定の項目（`Token` / `Model`）。 |
| `BotLogEntry` | record | ログ 1 件（日時・種別・場所・発言者・モデル・本文・エラー詳細・ツールの情報）。JSON Lines の 1 行として保存する。 |
| `BotLogKind` | enum | ログの種別（受信・応答・エラー・システム・ツール）。 |
| `BotLogToolInfo` / `ToolCaller` | record / enum | 種別「ツール」のログに付ける実行の情報（ツール名・呼び出し元・引数・成否・所要時間）と、呼び出し元（`Llm` / `Command`）。 |
| `LanguageOption` | record | 言語選択のコンボボックスの 1 項目（言語コードと、その言語自身での呼び名）。 |
| `ModelListItem` | class | 設定画面の使用モデルの選択肢 1 つ（モデル名と、ツールに対応しているか。確認中は null）。 |
| `SelectableItem` / `SelectableGroup` | class / record | 「ツールとコマンド」画面のチェックボックスの項目（サーバー・チャンネル・ロール。一覧にない ID は「不明」として表示）と、サーバーごとのまとまり。選択が変わるとコールバックを呼ぶ。 |
| `FeatureListItem` | class | 「ツールとコマンド」画面の一覧の 1 項目（種類・名前・有効かどうか）。 |
| `PresetListItem` / `PresetAssignmentItem` | class / record | 「プリセット」画面の一覧の 1 項目（名前・説明・既定か・割り当ての数・読み取り専用か）と、割り当ての一覧の 1 項目。 |
| `PluginListItem` / `PluginEnableStatus` | class / enum | 「プラグイン」画面の一覧の 1 項目（マニフェストの内容・有効化の状態・動作の状態）と、有効化の状態（無効・有効・確認が必要）。 |
| `PluginLoadErrorItem` | record | 「プラグイン」画面の、読み込めなかったフォルダーと理由。 |
| `PluginSettingItem` | class | 「プラグイン」画面の設定項目 1 つの入力欄。型（文字列・数値・真偽値・選択肢・`secret`）ごとの入力と数値の検証を行い、変更した時点で `IPluginService` に保存する。 |

### 1.4 ボットの制御・ログ・履歴（`Services/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `IBotControlService` / `BotControlService` | interface / class | ボットの起動・停止と状態の管理。Discord の受信イベントを応答の処理・コマンドの受け付けにつなぎ、状態の変化をログに記録する。稼働中になったときなどにコマンドの登録し直しを要求し、プラグインを Discord への接続と並行して起動・停止する。 |
| `IChatBotService` / `ChatBotService` | interface / class | 受信 → Ollama への問い合わせ → 返信、の流れを制御する。チャンネルごとにタスクを数珠つなぎにして同じチャンネルの発言を順に処理し、ツールを使った応答の繰り返し（回数の上限・タイムアウト・結果の切り詰め）とエラー時の返信も行う。 |
| `IConversationHistoryStore` / `ConversationHistoryStore` | interface / class | チャンネル単位の会話履歴をメモリ上に保持する。発言と応答を組で追加し、履歴の版（消去のたびに変わる）で `/reset` 中に生成した応答を追加しないようにする。 |
| `IBotLogService` / `BotLogService` | interface / class | ログを日付ごとの JSON Lines ファイルに 1 件ずつ追記し、読み込み・日付の一覧・保持期間を過ぎたログの削除を行う。書き込むたびに `EntryWritten` を発生させる。 |
| `ITokenProtector` / `TokenProtector` | interface / class | Discord トークンやプラグインの `secret` を DPAPI（現在のユーザー）とアプリ固有のエントロピーで暗号化し、Base64 で返す。復号は例外を投げず、失敗したら false を返す。 |

### 1.5 権限・プリセット（`Services/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `IPermissionService` / `PermissionService` | interface / class | ツール・コマンドの権限を設定ファイルに読み書きし、判定する。読み書きはロックで保護して値を複製で受け渡し、変更すると `PermissionChanged` を発生させる。 |
| `PermissionChangedEventArgs` | record | 権限の変更（種類と名前）を表すイベント引数。 |
| `PermissionEvaluator` | static | 仕様 7.5.2 の手順（有効・DM・チャンネル・ロール）で、ツール・コマンドを使えるかどうかを判定する。スレッドは親チャンネルで判定する。 |
| `BuiltInPermissions` | static | 組み込みのツール・コマンドの名前と、権限の既定値を定める。それ以外（プラグインのものなど）の既定値は「無効」。 |
| `IPresetService` / `PresetService` | interface / class | システムプロンプトのプリセットの管理（追加・編集・複製・削除・既定の選択）と、チャンネルへの割り当て・使うプリセットの決定を行う。以前の設定からの移行と、プラグインのプリセットの追加、使うプリセットが変わったときの会話履歴の消去も担う。 |

### 1.6 スラッシュコマンド（`Services/`・`Services/Commands/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `ISlashCommandService` / `SlashCommandService` | interface / class | スラッシュコマンド・オートコンプリートを受け付け、受信のログ → 権限の確認 → 各コマンドの処理、の順に行う。組み込みとプラグインのコマンドをまとめ、想定外のエラーには共通のメッセージで応答する。 |
| `ICommandRegistrationService` / `CommandRegistrationService` | interface / class | 選んだサーバーに有効なコマンドを登録し、選ばれていないサーバーからは削除する。登録中に要求が重なった場合は、終わってから 1 回だけ登録し直す。登録するコマンドが変わったときは自分で登録し直しを要求する。 |
| `ISlashCommandHandler` | interface | スラッシュコマンド 1 つの定義（表示言語ごと）・実行・オートコンプリートの候補。権限の確認やログは `SlashCommandService` が行う。 |
| `ResetCommandHandler` | class | `/reset`。実行したチャンネル（スレッド）の会話履歴を消去する。 |
| `PresetCommandHandler` | class | `/preset`。チャンネルのプリセットと選べるプリセットの一覧を表示し、指定されたプリセットに切り替える（既定のものなら割り当てを解除する）。候補はプリセット名。 |
| `ModelCommandHandler` | class | `/model`。使用モデルと Ollama のモデル一覧を表示し、指定されたモデルに設定を変更する（UI スレッドで変更し、全員に知らせる）。候補はモデル名。 |
| `ToolsCommandHandler` | class | `/tools`。実行した人がそのチャンネルで使えるツールの一覧を表示し、使用中のモデルがツールに対応していなければその旨を添える。 |
| `CommandChoices` | static | `/preset`・`/model` の候補の先頭に置く「一覧を表示する」選択肢の値と、それを「省略」として扱う引数の取り出し。 |

### 1.7 ツール（`Services/`・`Services/Tools/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `IChatTool` | interface | LLM が使えるツール 1 つ（名前・表示言語ごとの定義・実行）。組み込みのツールはこれを実装して DI に登録する。 |
| `CurrentTimeTool` | class | 組み込みツール `get_current_time`。`TimeProvider` から取得した現在の日時（ISO 8601 と表示言語の形）とタイムゾーンを 2 行で返す。 |
| `IToolService` / `ToolService` | interface / class | 組み込みのツールとプラグインのツールをまとめ、権限で絞り込んで返す。ツールの一覧が変わると `ToolsChanged` を発生させる。 |
| `IModelCapabilityCache` / `ModelCapabilityCache` | interface / class | モデルがツールに対応しているかどうかを Ollama に確認し、Ollama の URL とモデル名ごとに 5 分間覚える。確認に失敗した場合は覚えずに false を返す。 |

### 1.8 プラグインの取り込み（`Services/`・`Services/Plugins/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `IPluginService` / `PluginService` | interface / class | 有効で確認済みのプラグインを `IPluginHost` で起動・停止し、状態の変化をログに記録する。起動したプラグインのツール・コマンド・プロンプトを、本体のツール・コマンド・プリセットにして公開する。「プラグイン」画面からの設定の読み書き（有効化・設定値・`secret`）と変更の反映も行う。 |
| `PluginService.Entry` | class (private) | 起動を指示したプラグイン 1 つの状態と、取り込んだツール・コマンド・プリセット。 |
| `PluginChatTool` | class | プラグインのツール 1 つを `IChatTool` として扱う。LLM に渡す名前は `<id>__<ツール名>`（`.`・`-` は `_`）。 |
| `PluginToolFailedException` | class | プラグインのツールが失敗（MCP の `isError`）を返したことを表す例外。メッセージはツールの本文。 |
| `PluginCommandHandler` | class | プラグインのコマンド 1 つ。遅延応答を返してから、指定された引数でツールを直接実行し、結果（8000 文字まで）に差し替える。種別「ツール」のログ（呼び出し元「コマンド」）を記録する。 |
| `PluginCommandOptions` | static | ツールの引数の型（JSON Schema）からスラッシュコマンドの引数を作り（変換できない場合はコマンドにしない）、受け取ったコマンドの引数をツールの引数の JSON に戻す。 |

### 1.9 画面（`ViewModels/`・`Views/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `MainWindow` | class | メインウィンドウ（`INavigationWindow`）。ナビゲーション・スナックバー・ダイアログの表示先になり、閉じるときにボットを停止してから閉じる。 |
| `MainWindowViewModel` | class | ナビゲーションメニューの項目の定義（言語の切り替えで作り直す）と、ウィンドウを閉じるときの状態の保存。 |
| `BotControlPage` / `BotControlViewModel` | class | ボット制御画面（ホーム）。起動・停止ボタン、状態・ユーザー名・エラーの原因・不足している設定の表示、起動できなかったときのスナックバーでの通知。 |
| `LogPage` / `LogViewModel` | class | ログ画面。日付の選択、選んだ日付のログの一覧（新しい順）、今日のログの自動追加。 |
| `PresetsPage` / `PresetsViewModel` | class | 「プリセット」画面。プリセットの一覧・追加・複製・削除（確認あり）・既定の選択、名前・説明・本文の編集と検証、チャンネルへの割り当ての確認・解除。 |
| `ToolsAndCommandsPage` / `ToolsAndCommandsViewModel` | class | 「ツールとコマンド」画面。スラッシュコマンドの登録先サーバーの選択と、ツール・コマンドごとの権限（有効・チャンネル・ロール・DM）の設定。 |
| `PluginsPage` / `PluginsViewModel` | class | 「プラグイン」画面。プラグインの一覧と状態、有効化（内容の確認）・無効化、設定値の入力、起動し直し、フォルダーを開く。 |
| `SettingsPage` / `SettingsViewModel` | class | 設定画面。テーマ・言語、トークンの保存と削除、Ollama の URL（検証）、モデル一覧の取得とツールへの対応の表示、履歴件数・ログ保持日数・自動起動・ツールの設定。 |
| `InvertBooleanConverter` / `InvertBooleanToVisibilityConverter` | class (private) | 各画面のコードビハインド内の値コンバーター（真偽値の反転、反転した表示・非表示）。 |

---

## 2. DiscordBotLib

Discord.Net を使った Discord との接続・送受信を担当する。LLM のことは知らない。

### 2.1 公開 API（`Services/`・`Models/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `IDiscordBotClient` | interface | ボットクライアント。起動・停止・状態、発言・スラッシュコマンド・オートコンプリートの受信イベント、サーバー一覧の取得、ギルドコマンドの登録を提供する。アプリはこれを通して使い、テストではフェイクに差し替える。 |
| `DiscordBotClient` | class | `DiscordSocketClient` を使った `IDiscordBotClient` の実装。起動ごとにクライアントを作り直し、受信した発言を判定・加工して `IIncomingMessage` にして通知する。回復しない切断を見分けてエラー状態にし、情報の届いたサーバーの変化を `GuildsChanged` で通知する。 |
| `IIncomingMessage` | interface | 応答の対象と判定された受信メッセージ。加工済みの本文・場所・発言者（表示名・ロール・管理者か）・スレッドの親チャンネルと、返信の送信（分割・入力中の表示）を提供する。 |
| `ISlashCommandContext` | interface | 受信したスラッシュコマンド（名前・引数・場所・実行した人）と、応答の手段（遅延応答・応答・追加のメッセージ。エフェメラルの指定）。 |
| `IAutocompleteContext` / `AutocompleteChoice` | interface / record | オートコンプリートの問い合わせ（入力中の引数と値・場所・人）と、候補での応答。候補 1 つ（表示名と値）。 |
| `SlashCommandDefinition` / `SlashCommandOptionDefinition` / `SlashCommandChoice` / `SlashCommandOptionType` | record / enum | 登録するスラッシュコマンドの定義（名前・説明・引数）、引数の定義（型・必須・選択肢・オートコンプリート）、選択肢、引数の型。 |
| `GuildInfo` / `GuildChannelInfo` / `GuildRoleInfo` / `GuildChannelKind` | record / enum | ボットが参加しているサーバーと、そのチャンネル・ロールの情報。登録先の選択や権限の設定画面に使う。 |
| `BotConnectionState` | enum | 接続状態（停止中・接続中・稼働中・停止処理中・エラー）。アプリも状態としてそのまま使う。 |
| `BotConnectionStateChangedEventArgs` | class | 接続状態の変化（前後の状態と、エラーの原因の例外）。 |
| `IncomingMessageEventArgs` / `SlashCommandEventArgs` / `AutocompleteEventArgs` | class | 発言・スラッシュコマンド・オートコンプリートの受信イベントの引数。 |
| `DiscordBotException` | class | ライブラリが外部に公開する例外。Discord.Net 由来の例外は内部例外に入れる。メッセージは表示言語（日本語・英語）に合わせる。 |

### 2.2 内部の実装（`Services/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `SocketIncomingMessage` | class (internal) | Discord.Net の受信メッセージを包んだ `IIncomingMessage` の実装。返信（最初の 1 通だけ返信の形）・分割送信・通知の抑止・入力中の表示を行う。 |
| `SocketSlashCommandContext` | class (internal) | `SocketSlashCommand` を包んだ `ISlashCommandContext` の実装。応答済みかどうかに応じて応答・遅延応答の差し替え・追加のメッセージを使い分ける。 |
| `SocketAutocompleteContext` | class (internal) | `SocketAutocompleteInteraction` を包んだ `IAutocompleteContext` の実装。候補を Discord の制限に収めてから応答する。 |
| `InteractionScope` | record (internal) | 発言・コマンドの場所（サーバー・チャンネル・親チャンネル）と、行った人のロール・管理者かどうか。権限の判定用に各コンテキストへ渡す。 |
| `SlashCommandPropertiesFactory` | static (internal) | ライブラリのコマンド定義を、検証したうえで Discord.Net の登録用の型に変換する。 |

### 2.3 ヘルパー（`Helpers/`）

| クラス | 種別 | 概要 |
|---|---|---|
| `MessageFilter` | static | 受信メッセージに応答するかどうか（ボット自身・他のボット・メンションなし・空の本文を除く）を判定する。 |
| `MentionFormatter` | static | 本文からボットへのメンションを取り除き、他のユーザーへのメンションを `@表示名` に置き換える。 |
| `DisplayNameResolver` | static | 表示名（サーバーのニックネーム → グローバル表示名 → ユーザー名）を決める。 |
| `MessageLocation` | static | ログ用の場所（`サーバー名#チャンネル名` または `DM`）を組み立てる。 |
| `MessageSplitter` | static | 長い本文を 2000 文字以内に、改行を優先して分割する。 |
| `SlashCommandValidator` | static | スラッシュコマンドの定義が Discord の制限（名前・説明の長さ、引数の数、選択肢など）を満たすか検証し、分かりやすいメッセージで誤りを伝える。 |
| `AutocompleteChoiceLimiter` | static | オートコンプリートの候補を、最大 25 件・表示名と値は 1〜100 文字に収める。 |
| `FatalDisconnectDetector` | static | 切断の原因の例外から、再接続しても回復しない切断（無効なトークンによる HTTP 401 など）かどうかを判定する。 |
| `GatewayCloseCodes` | static | Gateway の切断コードのうち、回復しないもの（認証失敗・Intent の不足など）を判定する。 |
| `LibStrings` | static (internal) | ライブラリのメッセージ文言を、指定された言語（日本語・英語、それ以外は日本語）のリソースから取得する。 |

---

## 3. OllamaLib

Ollama の REST API を呼ぶクライアント。Discord のことは知らない。

| クラス | 種別 | 概要 |
|---|---|---|
| `IOllamaClient` | interface | Ollama のクライアント。チャット（ツール付きのオーバーロードあり）・モデル一覧・モデルの機能の取得と、接続先・タイムアウト・言語の設定を提供する。アプリはこれを通して使う。 |
| `OllamaClient` | class | `HttpClient` を使った実装。`/api/chat`（`stream: false`、`think` は送らない）・`/api/tags`・`/api/show` を呼び、思考部分を取り除いた応答を返す。HTTP のエラー・接続の失敗・タイムアウトを `OllamaException` に分類する。URL の検証（`TryCreateBaseAddress`）も持つ。 |
| `ChatMessage` / `ChatRole` | record / enum | チャットの 1 メッセージ（役割・本文、ツールの呼び出しとその結果の ID）と、役割（system・user・assistant・tool）。`ToolResult` などのファクトリメソッドで作る。 |
| `ChatResult` | record | チャットの応答（思考部分を除いた本文・モデル名・ツールの呼び出し）。 |
| `ToolDefinition` | record | モデルに渡すツールの定義（名前・説明・引数の JSON Schema）。 |
| `ToolCall` | record | モデルが要求したツールの呼び出し（ID・名前・引数）。 |
| `OllamaModelInfo` | record | ローカルにあるモデルの情報（名前・サイズ・更新日時）。 |
| `OllamaModelCapabilities` | record | モデルの機能の一覧（`tools` など）。`SupportsTools` でツールに対応しているかを返す。 |
| `OllamaException` / `OllamaErrorKind` | class / enum | ライブラリが外部に公開する例外と、その原因の種類（接続失敗・タイムアウト・モデルなし・サーバーのエラー・不正な応答・空の応答）。アプリは種類で返信の文言を選ぶ。 |
| `ThinkTagRemover` | static | 応答本文から `<think>…</think>`（閉じタグだけ・開きタグだけの場合も含む）を取り除く。 |
| `ToolJson` | static | ツールの定義・呼び出しで扱う JSON の値をそろえる。引数の型が未設定・null なら引数のないオブジェクトの型にし、呼び出しの引数は（JSON の文字列で届いた場合も）オブジェクトにそろえる。 |
| `ChatRequestDto` / `ChatResponseDto` / `MessageDto` / `ToolDto` / `ToolFunctionDto` / `ToolCallDto` / `ToolCallFunctionDto` / `TagsResponseDto` / `ModelDto` / `ShowRequestDto` / `ShowResponseDto` / `ErrorResponseDto`（`OllamaApiModels.cs`） | class (internal) | Ollama の API の要求・応答の JSON に対応する DTO（チャット・メッセージ・ツールの定義と呼び出し・モデル一覧・モデルの情報・エラー）。`OllamaClient` が公開用のモデルとの変換に使う。 |
| `LibStrings` | static (internal) | ライブラリのメッセージ文言を、指定された言語のリソースから取得する。 |

---

## 4. McpHostLib

MCP 方式のプラグインの読み込み・プロセス管理・MCP クライアントを担当する。Discord・Ollama のことは知らない。

### 4.1 公開 API

| クラス | 種別 | 概要 |
|---|---|---|
| `PluginManifestLoader` | static | `plugins/` の直下のフォルダーを名前順に読み、`plugin.json` を検証して `PluginManifest` にする。読めないもの・重なる id は理由付きで読み込めないプラグインとする。 |
| `IPluginHost` | interface | プラグインの起動・停止・状態の取得・状態の変化の通知と、ツールの実行・プロンプトの取得を提供する。 |
| `PluginHost` | class | `IPluginHost` の実装。プラグインごとに「起動 → 終了の監視 → 待ってから起動し直す（3 回まで）」を繰り返す処理を動かし、状態の変化を表示言語の本文と詳細付きで通知する。 |
| `PluginManifest` | record | マニフェストの内容（id・名前・バージョン・作成者・説明・コマンドと引数・設定項目・スラッシュコマンド・フォルダー）。 |
| `PluginSettingDefinition` / `PluginSettingType` | record / enum | 設定項目の定義（キー・表示名・型・既定値・説明・選択肢）と、型（string・secret・number・boolean・choice）。 |
| `PluginSlashCommandDefinition` | record | スラッシュコマンドとしても登録するツールと、そのコマンド名・説明。 |
| `PluginDiscoveryResult` / `PluginLoadError` | record | `plugins/` の読み込みの結果（読み込めたマニフェストと、読み込めなかったフォルダーと理由）。 |
| `PluginStartInfo` | record | 起動するプラグインと、プロセスに加える環境変数（設定値）。 |
| `PluginHostOptions` | class | 動作の設定（起動のタイムアウト 30 秒・起動し直すまでの待ち 2 秒・最大 3 回など）。 |
| `PluginState` / `PluginEventKind` | enum | プラグインの状態（起動中・動作中・起動し直す前に待っている・使えない・停止）と、状態の変化の種類（起動した・失敗・異常終了・起動し直す・やめた・停止）。 |
| `PluginStatus` | record | プラグインの現在の状態と、公開しているツール・プロンプトの一覧。 |
| `PluginStateChangedEventArgs` | class | 状態の変化の通知（id・名前・種類・状態・本文・詳細）。アプリがログに記録する。 |
| `PluginTool` / `PluginPrompt` / `PluginToolResult` | record | プラグインのツール（名前・説明・`inputSchema`）・プロンプト（名前・説明・引数があるか）と、ツールの実行結果（本文・失敗か）。 |
| `McpHostException` / `McpHostErrorKind` | class / enum | ライブラリが外部に公開する例外と、その原因の種類（起動の失敗・動いていない・要求の失敗）。 |

### 4.2 内部の実装

| クラス | 種別 | 概要 |
|---|---|---|
| `PluginHost.Session` | class (private) | 1 回の `StartAsync` で動かすプラグインの一覧と、それらを止めるトークン。 |
| `PluginHost.PluginRunner` | class (private) | プラグイン 1 つの、起動 → 終了の監視 → 起動し直し、を繰り返す処理。 |
| `IPluginConnection` / `IPluginConnectionFactory` | interface (internal) | 起動済みのプラグインとの接続（ツール・プロンプトの一覧、終了の通知、ツールの実行、プロンプトの取得）と、その作成。テストで差し替えるための抽象。 |
| `McpPluginConnectionFactory` / `McpPluginConnection` | class (internal) | MCP の SDK（`McpClient` と標準入出力）でプロセスを起動し、初期化と一覧の取得をしてから接続を返す。破棄するとプロセスを終了する。 |
| `StandardErrorBuffer` | class (internal) | プラグインの標準エラーの最後の数行を覚えておく（失敗の詳細に使う）。 |
| `PluginFailureInfo` / `PluginStartException` | record / class (internal) | 起動の失敗・終了の情報（理由・終了コード・標準エラーの最後の行）と、起動できなかったことを伝える内部の例外。 |
| `CommandResolver` | static (internal) | 起動する前にコマンドを探す（プラグインのフォルダーと PATH、PATHEXT の補完）。プラグインのフォルダーで見つかったものはフルパスにする。 |
| `McpResultFormatter` | static (internal) | MCP のツールの結果（テキスト・リソース・画像など）とプロンプトのメッセージを文字列にする。 |
| `ManifestException` | class (internal) | マニフェストの検証の失敗を伝える内部の例外。 |
| `LibStrings` | static (internal) | ライブラリのメッセージ文言を、指定された言語のリソースから取得する。 |
| （`McpHostLibTestServer`） | コンソールアプリ | 結合テスト用の MCP サーバー（トップレベルのステートメント）。echo・add・失敗・異常終了などのツールと、プロンプトを公開する。 |

---

## 5. サンプルのプラグイン

### 5.1 `example.notes`（C#、`samples/plugins/example.notes/`）

| クラス | 種別 | 概要 |
|---|---|---|
| （`Program.cs`） | トップレベル | MCP サーバー（`ModelContextProtocol`）をホストし、標準入出力で通信する。ログは標準エラーに出す。 |
| `NoteTools` | class | メモのツール `add_note`・`list_notes`・`delete_note`（`[McpServerTool]`）。マニフェストの指定でスラッシュコマンドにもなる。 |
| `NotePrompts` | class | メモのプロンプト `secretary`（`[McpServerPrompt]`）。引数がないため、本体の読み取り専用のプリセットになる。 |
| `NoteStore` | class | メモを JSON ファイルに保存する。ツールが同時に呼ばれてもよいよう、読み書きをロックで 1 つずつ行う。 |
| `Note` / `NoteOptions` / `NoteException` | record / record / class | メモ 1 件（ID・本文・作成日時）、設定から作る表示のオプション、利用者に伝える失敗（ツールの失敗として返す）。 |
| `NoteStore.NoteFile` | class (private) | メモを保存する JSON ファイルの中身（メモの一覧）。 |

### 5.2 `example.dice`（Python、`samples/plugins/example.dice/`）

クラスはなく、`server.py` の関数（`@mcp.tool()` の `roll_dice`・`flip_coin`、`@mcp.prompt()` の `game_master`）がツール・プロンプトになる。
