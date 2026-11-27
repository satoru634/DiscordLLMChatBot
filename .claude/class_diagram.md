# クラス関係図

本リポジトリ（アプリ `DiscordLLMChatBot`）と submodule のライブラリのクラスの関係を、Mermaid で示す。各クラスの処理概要は `class_overview.md`、処理の流れ（呼び出しの順序）は `sequence_diagram.md` を参照すること。

- 図は領域ごとに分けている。1 つの図にすべてのクラスを載せると読めなくなるため、各図には、その領域の理解に必要なクラスと主なメンバーだけを載せる（メンバーは抜粋）。
- 矢印の意味（classDiagram）:

| 記法 | 意味 |
|---|---|
| `A <\|.. B` | B が A（インターフェース）を実装する |
| `A <\|-- B` | B が A を継承する |
| `A *-- B` | A が B を持つ（設定ファイルの入れ子・所有） |
| `A --> B` | A が B を参照する（コンストラクターで受け取る、フィールドで持つ） |
| `A ..> B` | A が B を使う・作る（引数・戻り値・一時的な利用） |

- DI に登録しているサービスは、インターフェース `IXxx` と実装 `Xxx` が 1 対 1 で対応する。全体図（2 章）ではインターフェースだけを示す。
- クラスを追加・削除したり、依存関係を変えたりしたときは、本書も更新すること。

## 目次

1. [プロジェクトの参照関係](#1-プロジェクトの参照関係)
2. [アプリのサービスの依存関係（全体）](#2-アプリのサービスの依存関係全体)
3. [起動とボットの制御](#3-起動とボットの制御)
4. [発言への応答とツール](#4-発言への応答とツール)
5. [スラッシュコマンド](#5-スラッシュコマンド)
6. [権限とプリセット](#6-権限とプリセット)
7. [プラグインの取り込み](#7-プラグインの取り込み)
8. [設定ファイルのモデル](#8-設定ファイルのモデル)
9. [画面（View・ViewModel）](#9-画面viewviewmodel)
10. [DiscordBotLib](#10-discordbotlib)
11. [OllamaLib](#11-ollamalib)
12. [McpHostLib](#12-mcphostlib)
13. [サンプルのプラグイン（example.notes）](#13-サンプルのプラグインexamplenotes)

---

## 1. プロジェクトの参照関係

3 つのライブラリは互いに参照せず、アプリがそれらをつなぐ。

```mermaid
flowchart LR
    subgraph repo["DiscordLLMChatBot リポジトリ"]
        App["DiscordLLMChatBot<br/>（WPF アプリ）"]
        Tests["DiscordLLMChatBotTests"]
        Notes["samples/plugins/example.notes<br/>（C# のサンプルプラグイン）"]
    end
    subgraph subs["submodule"]
        DBL["DiscordBotLib"]
        OL["OllamaLib"]
        MHL["McpHostLib"]
    end
    WPF["Wpf.Ui / CommunityToolkit.Mvvm /<br/>Microsoft.Extensions.Hosting"]
    DNet["Discord.Net"]
    MCP["ModelContextProtocol.Core"]
    Discord[("Discord")]
    Ollama[("Ollama")]
    Plugins[["プラグインのプロセス<br/>（plugins/ 配下）"]]

    App --> DBL
    App --> OL
    App --> MHL
    App --> WPF
    DBL --> DNet
    DNet -->|Gateway / REST| Discord
    OL -->|HttpClient| Ollama
    MHL --> MCP
    MCP -->|標準入出力の JSON-RPC| Plugins
    Tests --> App
    Tests --> Notes
```

---

## 2. アプリのサービスの依存関係（全体）

DI に登録しているサービスの、コンストラクターでの依存関係（`App.xaml.cs`）。矢印は「依存する側 → 依存される側」。各インターフェースの実装は同じ名前のクラス（`IChatBotService` → `ChatBotService` など）。

```mermaid
flowchart TB
    subgraph ui["画面"]
        VMs["各 ViewModel<br/>（9 章）"]
        MW["MainWindow"]
    end
    AHS["ApplicationHostService"]

    subgraph app["アプリのサービス"]
        BCS["IBotControlService"]
        CBS["IChatBotService"]
        SCS["ISlashCommandService"]
        CRS["ICommandRegistrationService"]
        Handlers["ISlashCommandHandler<br/>（/reset・/preset・/model・/tools）"]
        TS["IToolService"]
        Tools["IChatTool<br/>（get_current_time）"]
        MCC["IModelCapabilityCache"]
        PS["IPresetService"]
        PerS["IPermissionService"]
        PlS["IPluginService"]
        CHS["IConversationHistoryStore"]
        Log["IBotLogService"]
        TP["ITokenProtector"]
        Cfg["Setting&lt;AppConfig&gt;"]
    end

    subgraph libs["ライブラリ"]
        DBC["IDiscordBotClient<br/>（DiscordBotLib）"]
        OC["IOllamaClient<br/>（OllamaLib）"]
        PH["IPluginHost<br/>（McpHostLib）"]
    end

    AHS --> BCS
    MW --> BCS

    BCS --> DBC
    BCS --> OC
    BCS --> CBS
    BCS --> SCS
    BCS --> CRS
    BCS --> PlS
    BCS --> TP

    CBS --> OC
    CBS --> CHS
    CBS --> TS
    CBS --> MCC
    CBS -.->|設定値の関数で<br/>使うプリセットを決める| PS

    SCS --> Handlers
    SCS --> PerS
    SCS --> PlS
    CRS --> DBC
    CRS --> SCS
    CRS --> PerS

    Handlers --> CHS
    Handlers --> PS
    Handlers --> OC
    Handlers --> TS
    Handlers --> MCC

    TS --> Tools
    TS --> PerS
    TS --> PlS
    MCC --> OC

    PS --> CHS
    PS --> PlS
    PlS --> PH
    PlS --> TP

    VMs --> BCS
    VMs --> PS
    VMs --> PerS
    VMs --> PlS
    VMs --> SCS
    VMs --> TS
    VMs --> MCC
    VMs --> OC
    VMs --> TP
```

- `IBotLogService` と `Setting<AppConfig>` は多くのサービスから使うため、矢印を省いている（`IBotLogService`: `BotControlService`・`ChatBotService`・`SlashCommandService`・`CommandRegistrationService`・`PluginService`・`/preset`・`/model`・ログ画面。`Setting<AppConfig>`: `BotControlService`・`CommandRegistrationService`・`PermissionService`・`PresetService`・`PluginService`・`/model`・設定画面など）。
- `IPluginService` は、ツール・コマンド・プリセットの一覧にプラグインのものを加えるために、`IToolService`・`ISlashCommandService`・`IPresetService` から参照される。循環しないよう、`IPluginService` 自身はそれらを参照しない（組み込みコマンドの名前は `BuiltInPermissions.CommandNames` から受け取る）。

---

## 3. 起動とボットの制御

```mermaid
classDiagram
    direction LR

    class App {
        -IHost _host
        +Services IServiceProvider$
    }
    class ApplicationHostService {
        +StartAsync(token) Task
        +StopAsync(token) Task
    }
    class MainWindow {
        #OnClosing(e) void
    }
    class IBotControlService {
        <<interface>>
        +State BotConnectionState
        +BotUserName string?
        +StateChanged event
        +GuildsChanged event
        +GetMissingSettings() MissingBotSettings
        +StartAsync() Task
        +StopAsync() Task
        +UpdateCulture(culture) void
        +RunStartupAsync() Task
        +GetGuilds() IReadOnlyList~GuildInfo~
    }
    class BotControlService
    class IDiscordBotClient {
        <<interface>>
    }
    class IOllamaClient {
        <<interface>>
    }
    class IChatBotService {
        <<interface>>
        +Enqueue(message) void
        +CancelAll() void
        +WhenIdleAsync() Task
    }
    class ISlashCommandService {
        <<interface>>
        +Enqueue(command) void
        +EnqueueAutocomplete(request) void
        +CancelAll() void
        +WhenIdleAsync() Task
    }
    class ICommandRegistrationService {
        <<interface>>
        +RequestSync() void
        +WhenIdleAsync() Task
    }
    class IPluginService {
        <<interface>>
        +StartAsync() Task
        +StopAsync() Task
        +UpdateCulture(culture) void
    }
    class ITokenProtector {
        <<interface>>
        +Protect(token) string
        +TryUnprotect(protectedToken, out token) bool
    }
    class IBotLogService {
        <<interface>>
    }
    class MissingBotSettings {
        <<enumeration>>
        None
        Token
        Model
    }
    class BotConnectionState {
        <<enumeration>>
        Stopped
        Connecting
        Running
        Stopping
        Error
    }

    App ..> ApplicationHostService : ホストに登録
    ApplicationHostService --> IBotControlService : 起動時の処理・言語の追従
    ApplicationHostService ..> MainWindow : 表示
    MainWindow --> IBotControlService : 閉じる前に停止
    IBotControlService <|.. BotControlService
    BotControlService --> IDiscordBotClient : 起動・停止、受信イベント
    BotControlService --> IOllamaClient : URL の反映
    BotControlService --> IChatBotService : 発言を渡す
    BotControlService --> ISlashCommandService : コマンドを渡す
    BotControlService --> ICommandRegistrationService : 登録し直しの要求
    BotControlService --> IPluginService : 接続と並行して起動
    BotControlService --> ITokenProtector : トークンの復号
    BotControlService --> IBotLogService : 状態の変化を記録
    BotControlService ..> MissingBotSettings
    IBotControlService ..> BotConnectionState
```

---

## 4. 発言への応答とツール

発言は `IDiscordBotClient.MessageReceived` → `BotControlService` → `IChatBotService.Enqueue` の順に届く。`ChatBotService` は、処理を始めるときに設定値の関数（`App.xaml.cs` で `IPresetService.Resolve` を使って組み立てる）から `ChatBotSettings` を取得する。

```mermaid
classDiagram
    direction TB

    class IChatBotService {
        <<interface>>
        +Enqueue(message) void
        +CancelAll() void
        +WhenIdleAsync() Task
    }
    class ChatBotService {
        -Dictionary _tails
        +FormatUsedTools(names, culture) string$
        +TruncateToolResult(text, max, culture) string$
        +FormatToolLogArguments(arguments) string$
    }
    class ChatBotSettings {
        <<record>>
        +Model string
        +SystemPrompt string
        +HistoryMaxCount int
        +Culture CultureInfo
        +ToolCallLimit int
        +ShowUsedTools bool
        +ToolTimeout TimeSpan
        +ToolResultMaxLength int
        +From(bot, prompt, culture) ChatBotSettings$
    }
    class IIncomingMessage {
        <<interface>>
        +ChannelId ulong
        +Content string
        +AuthorDisplayName string
        +SendResponseAsync(text, token) Task
    }
    class IOllamaClient {
        <<interface>>
        +ChatAsync(model, messages, tools, token) Task~ChatResult~
        +GetModelCapabilitiesAsync(model, token) Task~OllamaModelCapabilities~
    }
    class IConversationHistoryStore {
        <<interface>>
        +GetHistory(channelId, maxCount) IReadOnlyList~ChatMessage~
        +GetVersion(channelId) long
        +AddExchange(channelId, user, assistant, maxCount, expectedVersion) bool
        +Clear(channelId) void
    }
    class ConversationHistoryStore
    class IBotLogService {
        <<interface>>
        +WriteAsync(...) Task
        +EntryWritten event
    }
    class IToolService {
        <<interface>>
        +ToolNames IReadOnlyList~string~
        +ToolsChanged event
        +GetAvailableTools(context) IReadOnlyList~IChatTool~
    }
    class ToolService
    class IModelCapabilityCache {
        <<interface>>
        +SupportsToolsAsync(model, token) Task~bool~
    }
    class ModelCapabilityCache {
        +CacheDuration TimeSpan$
    }
    class IChatTool {
        <<interface>>
        +Name string
        +GetDefinition(culture) ToolDefinition
        +ExecuteAsync(arguments, culture, token) Task~string~
    }
    class CurrentTimeTool
    class PluginChatTool {
        +GetToolName(pluginId, toolName) string$
    }
    class IPermissionService {
        <<interface>>
        +IsAllowed(kind, name, context) bool
    }
    class IPluginService {
        <<interface>>
        +GetRunningTools() IReadOnlyList~IChatTool~
    }
    class PermissionContext {
        <<record>>
        +From(message) PermissionContext$
    }
    class IPresetService {
        <<interface>>
        +Resolve(target) PromptPreset
    }

    IChatBotService <|.. ChatBotService
    ChatBotService ..> IIncomingMessage : 受け取って返信する
    ChatBotService ..> ChatBotSettings : 処理の開始時に取得
    ChatBotSettings ..> IPresetService : 本文は Resolve の結果
    ChatBotService --> IOllamaClient : 問い合わせ
    ChatBotService --> IConversationHistoryStore : 履歴の取得と追加
    ChatBotService --> IBotLogService : 受信・応答・エラー・ツールのログ
    ChatBotService --> IToolService : 使えるツール
    ChatBotService --> IModelCapabilityCache : ツールに対応しているか
    ChatBotService ..> PermissionContext : 発言から作る
    ChatBotService ..> IChatTool : 実行する
    IConversationHistoryStore <|.. ConversationHistoryStore
    IToolService <|.. ToolService
    ToolService --> IChatTool : 組み込みのツール（DI）
    ToolService --> IPluginService : プラグインのツール
    ToolService --> IPermissionService : 権限で絞り込む
    IModelCapabilityCache <|.. ModelCapabilityCache
    ModelCapabilityCache --> IOllamaClient
    IChatTool <|.. CurrentTimeTool
    IChatTool <|.. PluginChatTool
```

---

## 5. スラッシュコマンド

```mermaid
classDiagram
    direction TB

    class ISlashCommandService {
        <<interface>>
        +CommandNames IReadOnlyList~string~
        +CommandsChanged event
        +GetCommandDefinitions(culture) IReadOnlyList~SlashCommandDefinition~
        +Enqueue(command) void
        +EnqueueAutocomplete(request) void
        +CancelAll() void
        +WhenIdleAsync() Task
    }
    class SlashCommandService {
        +DefaultAutocompleteTimeout TimeSpan$
    }
    class ICommandRegistrationService {
        <<interface>>
        +RequestSync() void
        +WhenIdleAsync() Task
    }
    class CommandRegistrationService {
        +GetFingerprint(definitions) string$
    }
    class ISlashCommandHandler {
        <<interface>>
        +Name string
        +GetDefinition(culture) SlashCommandDefinition
        +ExecuteAsync(context, culture, token) Task
        +GetAutocompleteChoicesAsync(context, culture, token) Task
    }
    class ResetCommandHandler
    class PresetCommandHandler
    class ModelCommandHandler
    class ToolsCommandHandler
    class PluginCommandHandler
    class CommandChoices {
        <<static>>
        +ShowListValue string$
        +GetName(options, optionName) string?$
    }
    class IDiscordBotClient {
        <<interface>>
        +RegisterGuildCommandsAsync(guildId, commands, token) Task
        +GetGuilds() IReadOnlyList~GuildInfo~
    }
    class ISlashCommandContext {
        <<interface>>
        +DeferAsync(ephemeral, token) Task
        +RespondAsync(text, ephemeral, token) Task
        +FollowupAsync(text, ephemeral, token) Task
    }
    class IAutocompleteContext {
        <<interface>>
        +RespondAsync(choices, token) Task
    }
    class IPermissionService {
        <<interface>>
    }
    class IPluginService {
        <<interface>>
        +GetKnownCommands() IReadOnlyList~ISlashCommandHandler~
        +GetActiveCommands() IReadOnlyList~ISlashCommandHandler~
    }
    class IConversationHistoryStore {
        <<interface>>
    }
    class IPresetService {
        <<interface>>
    }
    class IOllamaClient {
        <<interface>>
    }
    class IToolService {
        <<interface>>
    }
    class IModelCapabilityCache {
        <<interface>>
    }
    class IPluginHost {
        <<interface>>
    }

    ISlashCommandService <|.. SlashCommandService
    SlashCommandService --> ISlashCommandHandler : 組み込みのコマンド（DI の順）
    SlashCommandService --> IPluginService : プラグインのコマンド
    SlashCommandService --> IPermissionService : 権限の確認
    SlashCommandService ..> ISlashCommandContext : 受け付ける
    SlashCommandService ..> IAutocompleteContext : 受け付ける
    ICommandRegistrationService <|.. CommandRegistrationService
    CommandRegistrationService --> ISlashCommandService : 登録する定義
    CommandRegistrationService --> IDiscordBotClient : サーバーごとに登録
    CommandRegistrationService --> IPermissionService : 有効・無効の変更を購読

    ISlashCommandHandler <|.. ResetCommandHandler
    ISlashCommandHandler <|.. PresetCommandHandler
    ISlashCommandHandler <|.. ModelCommandHandler
    ISlashCommandHandler <|.. ToolsCommandHandler
    ISlashCommandHandler <|.. PluginCommandHandler
    ResetCommandHandler --> IConversationHistoryStore
    PresetCommandHandler --> IPresetService
    PresetCommandHandler ..> CommandChoices
    ModelCommandHandler --> IOllamaClient
    ModelCommandHandler ..> CommandChoices
    ToolsCommandHandler --> IToolService
    ToolsCommandHandler --> IModelCapabilityCache
    PluginCommandHandler --> IPluginHost : ツールを直接実行
    IPluginService ..> PluginCommandHandler : 作る
```

---

## 6. 権限とプリセット

```mermaid
classDiagram
    direction TB

    class IPermissionService {
        <<interface>>
        +GetPermission(kind, name) FeaturePermission
        +HasCustomPermission(kind, name) bool
        +SetPermission(kind, name, permission) void
        +ResetPermission(kind, name) void
        +IsAllowed(kind, name, context) bool
        +PermissionChanged event
    }
    class PermissionService
    class PermissionEvaluator {
        <<static>>
        +IsAllowed(permission, kind, context) bool$
    }
    class BuiltInPermissions {
        <<static>>
        +CommandNames IReadOnlyList~string~$
        +GetDefault(kind, name) FeaturePermission$
    }
    class PermissionSettingData {
        +Commands Dictionary
        +Tools Dictionary
    }
    class FeaturePermission {
        +IsEnabled bool
        +AllChannels bool
        +ChannelIds List~ulong~
        +RoleScope PermissionRoleScope
        +RoleIds List~ulong~
        +AllowInDirectMessage bool
    }
    class PermissionContext {
        <<record>>
        +GuildId ulong?
        +ChannelId ulong
        +ParentChannelId ulong?
        +IsDirectMessage bool
        +EffectiveChannelId ulong
        +RoleIds IReadOnlyList~ulong~
        +IsAdministrator bool
    }
    class FeatureKind {
        <<enumeration>>
        Command
        Tool
    }
    class PermissionRoleScope {
        <<enumeration>>
        Everyone
        AdministratorsOnly
        SelectedRoles
    }

    class IPresetService {
        <<interface>>
        +GetPresets() IReadOnlyList~PromptPreset~
        +GetDefaultPreset() PromptPreset
        +Resolve(target) PromptPreset
        +ValidateName(name, excludeId) string?
        +Add(name, description, prompt) PromptPreset
        +Update(id, name, description, prompt) PromptPreset
        +Duplicate(id) PromptPreset
        +Delete(id) void
        +SetDefault(id) void
        +Assign(target, presetId, location) bool
        +Unassign(target) bool
        +PresetsChanged event
    }
    class PresetService
    class PresetSettingData {
        +Presets IReadOnlyList~PromptPreset~
        +DefaultPresetId string
        +ChannelPresets Dictionary
    }
    class PromptPreset {
        +Id string
        +Name string
        +Description string
        +Prompt string
        +PluginId string?
    }
    class ChannelPresetAssignment {
        +PresetId string
        +Location string
    }
    class PresetTarget {
        <<record>>
        +IsDirectMessage bool
        +ChannelId ulong
        +ParentChannelId ulong?
    }
    class IConversationHistoryStore {
        <<interface>>
        +Clear(channelId) void
        +ClearAllExcept(keepChannelIds) void
    }
    class IPluginService {
        <<interface>>
        +GetPresets() IReadOnlyList~PromptPreset~
    }

    IPermissionService <|.. PermissionService
    PermissionService --> PermissionSettingData : 読み書き（ロックで保護）
    PermissionService ..> PermissionEvaluator : 判定
    PermissionService ..> BuiltInPermissions : 保存していないものの既定値
    PermissionSettingData *-- FeaturePermission
    PermissionEvaluator ..> PermissionContext
    FeaturePermission ..> PermissionRoleScope
    IPermissionService ..> FeatureKind

    IPresetService <|.. PresetService
    PresetService --> PresetSettingData : 読み書き（ロックで保護）
    PresetService --> IConversationHistoryStore : 使うプリセットが変わったら消去
    PresetService --> IPluginService : プラグインのプリセット
    PresetService ..> PresetTarget : 使うプリセットを決める
    PresetSettingData *-- PromptPreset
    PresetSettingData *-- ChannelPresetAssignment
```

---

## 7. プラグインの取り込み

`PluginService` は McpHostLib の `IPluginHost` にプロセスの管理を任せ、起動したプラグインのツール・コマンド・プロンプトを、アプリのツール（`IChatTool`）・コマンド（`ISlashCommandHandler`）・プリセット（`PromptPreset`）に変換して公開する。

```mermaid
classDiagram
    direction TB

    class IPluginService {
        <<interface>>
        +PluginsChanged event
        +IsActive bool
        +GetKnownTools() IReadOnlyList~IChatTool~
        +GetRunningTools() IReadOnlyList~IChatTool~
        +GetKnownCommands() IReadOnlyList~ISlashCommandHandler~
        +GetActiveCommands() IReadOnlyList~ISlashCommandHandler~
        +GetPresets() IReadOnlyList~PromptPreset~
        +StartAsync() Task
        +StopAsync() Task
        +LoadManifests() PluginDiscoveryResult
        +GetState(pluginId) PluginState?
        +GetConfig(pluginId) PluginConfig?
        +Enable(manifest) void
        +Disable(pluginId) void
        +SetValue(pluginId, key, value) void
        +SetSecret(pluginId, key, plainText) void
        +GetSecretState(pluginId, key) PluginSecretState
        +ApplyChangesAsync() Task
    }
    class PluginService {
        +IsApproved(manifest, config) bool$
    }
    class Entry {
        +Manifest PluginManifest
        +State PluginState
        +Tools IReadOnlyList~PluginChatTool~
        +Commands IReadOnlyList~PluginCommandHandler~
        +Presets IReadOnlyList~PromptPreset~
    }
    class PluginChatTool {
        +PluginId string
        +GetToolName(pluginId, toolName) string$
    }
    class PluginToolFailedException
    class PluginCommandHandler
    class PluginCommandOptions {
        <<static>>
        +TryConvert(inputSchema, out options) bool$
        +BuildArguments(values) JsonElement$
    }
    class IChatTool {
        <<interface>>
    }
    class ISlashCommandHandler {
        <<interface>>
    }
    class PromptPreset
    class PluginSettingData {
        +Plugins Dictionary
    }
    class PluginConfig {
        +IsEnabled bool
        +ApprovedVersion string
        +ApprovedCommand string
        +ApprovedArgs List~string~
        +Values Dictionary
    }
    class ITokenProtector {
        <<interface>>
    }
    class IBotLogService {
        <<interface>>
    }
    class IPluginHost {
        <<interface>>
        +StateChanged event
        +GetPlugins() IReadOnlyList~PluginStatus~
        +StartAsync(plugins, token) Task
        +StopAsync() Task
        +CallToolAsync(pluginId, toolName, arguments, token) Task~PluginToolResult~
        +GetPromptTextAsync(pluginId, promptName, token) Task~string~
    }
    class PluginManifestLoader {
        <<static>>
        +LoadAll(directory, culture) PluginDiscoveryResult$
    }
    class PluginStartInfo {
        <<record>>
    }

    IPluginService <|.. PluginService
    PluginService *-- Entry : プラグインごと
    PluginService --> IPluginHost : 起動・停止・状態の変化
    PluginService ..> PluginManifestLoader : plugins/ を読む（関数で受け取る）
    PluginService ..> PluginStartInfo : 有効で確認済みのものを渡す
    PluginService --> PluginSettingData : 有効化・設定値（ロックで保護）
    PluginService --> ITokenProtector : secret の暗号化・復号
    PluginService --> IBotLogService : 状態の変化を記録
    PluginSettingData *-- PluginConfig
    Entry *-- PluginChatTool
    Entry *-- PluginCommandHandler
    Entry *-- PromptPreset
    PluginService ..> PluginCommandOptions : コマンドにできるか
    IChatTool <|.. PluginChatTool
    ISlashCommandHandler <|.. PluginCommandHandler
    PluginChatTool --> IPluginHost : CallToolAsync
    PluginChatTool ..> PluginToolFailedException : isError のとき
    PluginCommandHandler --> IPluginHost : CallToolAsync
    PluginCommandHandler ..> PluginCommandOptions : 引数の JSON を作る
    PluginCommandHandler --> IBotLogService : ツールのログ（呼び出し元はコマンド）
```

---

## 8. 設定ファイルのモデル

`Setting<AppConfig>` が `DiscordLLMChatBot_setting.json` に保存する内容の構成。

```mermaid
classDiagram
    direction LR

    class Setting~T~ {
        +Data T
        +Load() void
        +Save() void
    }
    class JsonLoader
    class AppPaths {
        <<static>>
        +SettingFilePath string$
        +LogDirectory string$
        +PluginDirectory string$
    }
    class AppConfig {
        +WindowSetting WindowSettingData
        +Language string
        +BotSetting BotSettingData
        +PermissionSetting PermissionSettingData
        +PresetSetting PresetSettingData
        +PluginSetting PluginSettingData
    }
    class WindowSettingData {
        +WindowPos ObservablePoint
        +WindowSize ObservableSize
        +State WindowState
        +Theme ApplicationTheme
        +IsPaneOpen bool
    }
    class ObservablePoint
    class ObservableSize
    class BotSettingData {
        +EncryptedDiscordToken string
        +OllamaUrl string
        +Model string
        +SystemPrompt string?
        +HistoryMaxCount int
        +LogRetentionDays int
        +AutoStart bool
        +ToolCallLimit int
        +ShowUsedTools bool
        +CommandGuildIds List~ulong~
    }
    class PermissionSettingData
    class FeaturePermission
    class PresetSettingData
    class PromptPreset
    class ChannelPresetAssignment
    class PluginSettingData
    class PluginConfig

    Setting~T~ ..> JsonLoader : 読み書き
    Setting~T~ ..> AppPaths : 保存先（App が渡す）
    Setting~T~ --> AppConfig : T = AppConfig
    AppConfig *-- WindowSettingData
    AppConfig *-- BotSettingData
    AppConfig *-- PermissionSettingData
    AppConfig *-- PresetSettingData
    AppConfig *-- PluginSettingData
    WindowSettingData *-- ObservablePoint
    WindowSettingData *-- ObservableSize
    PermissionSettingData *-- "*" FeaturePermission : コマンド・ツールの名前ごと
    PresetSettingData *-- "*" PromptPreset
    PresetSettingData *-- "*" ChannelPresetAssignment : チャンネル ID ごと
    PluginSettingData *-- "*" PluginConfig : プラグインの id ごと
```

- `BotSettingData.SystemPrompt` は、以前の設定ファイルからプリセットへ移行するために読み込むだけの項目（移行後は null）。
- 各設定グループを読み書きするサービス: `BotSettingData` は設定画面・`BotControlService`・`/model`、`PermissionSettingData` は `PermissionService`、`PresetSettingData` は `PresetService`、`PluginSettingData` は `PluginService`。

---

## 9. 画面（View・ViewModel）

各ページ（View）はコンストラクターで対応する ViewModel を受け取り、`DataContext` にする。ViewModel はサービスをインターフェースで受け取る（テストではフェイクに差し替える）。

```mermaid
classDiagram
    direction LR

    class MainWindow
    class MainWindowViewModel {
        +MenuItems ObservableCollection
        +FooterMenuItems ObservableCollection
    }
    class BotControlPage
    class BotControlViewModel {
        +StartCommand
        +StopCommand
    }
    class LogPage
    class LogViewModel {
        +AvailableDates ObservableCollection~DateOnly~
        +Entries ObservableCollection~BotLogEntry~
    }
    class PresetsPage
    class PresetsViewModel {
        +Presets ObservableCollection~PresetListItem~
        +Assignments ObservableCollection~PresetAssignmentItem~
    }
    class ToolsAndCommandsPage
    class ToolsAndCommandsViewModel {
        +CommandGuilds ObservableCollection~SelectableItem~
        +Features ObservableCollection~FeatureListItem~
        +ChannelGroups ObservableCollection~SelectableGroup~
        +RoleGroups ObservableCollection~SelectableGroup~
    }
    class PluginsPage
    class PluginsViewModel {
        +Plugins ObservableCollection~PluginListItem~
        +LoadErrors ObservableCollection~PluginLoadErrorItem~
        +Settings ObservableCollection~PluginSettingItem~
    }
    class SettingsPage
    class SettingsViewModel {
        +ModelList ObservableCollection~ModelListItem~
        +LanguageList List~LanguageOption~
    }

    class IBotControlService {
        <<interface>>
    }
    class IBotLogService {
        <<interface>>
    }
    class IPresetService {
        <<interface>>
    }
    class ISlashCommandService {
        <<interface>>
    }
    class IToolService {
        <<interface>>
    }
    class IPermissionService {
        <<interface>>
    }
    class IPluginService {
        <<interface>>
    }
    class ITokenProtector {
        <<interface>>
    }
    class IOllamaClient {
        <<interface>>
    }
    class IModelCapabilityCache {
        <<interface>>
    }
    class LocalizationManager {
        +Instance LocalizationManager$
        +CurrentCulture CultureInfo
        +this[key] string
    }
    class UiThread {
        <<static>>
        +Run(action) void$
        +RunAsync(action) Task$
    }

    MainWindow --> MainWindowViewModel
    MainWindow --> IBotControlService : 閉じる前に停止
    BotControlPage --> BotControlViewModel
    LogPage --> LogViewModel
    PresetsPage --> PresetsViewModel
    ToolsAndCommandsPage --> ToolsAndCommandsViewModel
    PluginsPage --> PluginsViewModel
    SettingsPage --> SettingsViewModel

    BotControlViewModel --> IBotControlService
    LogViewModel --> IBotLogService
    PresetsViewModel --> IPresetService
    ToolsAndCommandsViewModel --> IBotControlService : サーバーの一覧
    ToolsAndCommandsViewModel --> ISlashCommandService : コマンドの一覧
    ToolsAndCommandsViewModel --> IToolService : ツールの一覧
    ToolsAndCommandsViewModel --> IPermissionService : 権限の読み書き
    PluginsViewModel --> IPluginService
    SettingsViewModel --> ITokenProtector
    SettingsViewModel --> IOllamaClient : モデル一覧
    SettingsViewModel --> IModelCapabilityCache : ツールへの対応

    MainWindowViewModel ..> LocalizationManager : メニューの作り直し
    SettingsViewModel ..> LocalizationManager : 言語の切り替え
    BotControlViewModel ..> UiThread : 状態の変化を UI スレッドで反映
```

- 確認のダイアログ（`PresetsViewModel` の削除、`PluginsViewModel` の有効化）は、`App.xaml.cs` で `IContentDialogService` を使う関数を作って渡す。スナックバーは `ISnackbarService`（WPF-UI）を受け取る。
- `LogViewModel`・`PresetsViewModel`・`ToolsAndCommandsViewModel`・`PluginsViewModel` も、UI スレッドで実行する関数（既定は `UiThread.Run`）をコンストラクターで受け取る（図では `BotControlViewModel` だけを示す）。
- 画面で使う一覧の項目（`PresetListItem`・`SelectableItem`・`FeatureListItem`・`PluginListItem`・`PluginSettingItem`・`ModelListItem` など）は、`Models/` にある（`class_overview.md` の 1.3）。

---

## 10. DiscordBotLib

10〜12 章は、ライブラリの全体を 1 つの図にまとめたもの。主なメンバー・内部のクラス・外部のライブラリの型まで載せた詳しい図は、各 submodule の `.claude/class_diagram.md`（`DiscordBotLib/.claude/class_diagram.md` など）にある。

```mermaid
classDiagram
    direction TB

    class IDiscordBotClient {
        <<interface>>
        +State BotConnectionState
        +BotUserName string?
        +Culture CultureInfo
        +StateChanged event
        +MessageReceived event
        +SlashCommandReceived event
        +AutocompleteReceived event
        +GuildsChanged event
        +StartAsync(token, cancellationToken) Task
        +StopAsync() Task
        +GetGuilds() IReadOnlyList~GuildInfo~
        +RegisterGuildCommandsAsync(guildId, commands, token) Task
    }
    class DiscordBotClient {
        -DiscordSocketClient? _client
    }
    class IIncomingMessage {
        <<interface>>
        +ChannelId ulong
        +IsDirectMessage bool
        +ParentChannelId ulong?
        +Location string
        +AuthorDisplayName string
        +AuthorRoleIds IReadOnlyList~ulong~
        +IsAuthorAdministrator bool
        +Content string
        +SendResponseAsync(text, token) Task
    }
    class ISlashCommandContext {
        <<interface>>
        +CommandName string
        +Options IReadOnlyDictionary
        +HasResponded bool
        +DeferAsync(ephemeral, token) Task
        +RespondAsync(text, ephemeral, token) Task
        +FollowupAsync(text, ephemeral, token) Task
    }
    class IAutocompleteContext {
        <<interface>>
        +CommandName string
        +OptionName string
        +CurrentValue string
        +RespondAsync(choices, token) Task
    }
    class SocketIncomingMessage {
        <<internal>>
    }
    class SocketSlashCommandContext {
        <<internal>>
    }
    class SocketAutocompleteContext {
        <<internal>>
    }
    class InteractionScope {
        <<internal>>
    }
    class SlashCommandPropertiesFactory {
        <<internal>>
    }
    class SlashCommandDefinition {
        <<record>>
        +Name string
        +Description string
        +Options IReadOnlyList~SlashCommandOptionDefinition~
    }
    class SlashCommandOptionDefinition {
        <<record>>
        +Name string
        +Type SlashCommandOptionType
        +IsRequired bool
        +Choices IReadOnlyList~SlashCommandChoice~
        +IsAutocomplete bool
    }
    class SlashCommandChoice {
        <<record>>
    }
    class GuildInfo {
        <<record>>
        +Id ulong
        +Name string
    }
    class GuildChannelInfo {
        <<record>>
    }
    class GuildRoleInfo {
        <<record>>
    }
    class BotConnectionStateChangedEventArgs {
        +OldState BotConnectionState
        +NewState BotConnectionState
        +Error Exception?
    }
    class DiscordBotException
    class MessageFilter {
        <<static>>
    }
    class MentionFormatter {
        <<static>>
    }
    class DisplayNameResolver {
        <<static>>
    }
    class MessageLocation {
        <<static>>
    }
    class MessageSplitter {
        <<static>>
    }
    class SlashCommandValidator {
        <<static>>
    }
    class AutocompleteChoiceLimiter {
        <<static>>
    }
    class FatalDisconnectDetector {
        <<static>>
    }
    class GatewayCloseCodes {
        <<static>>
    }

    IDiscordBotClient <|.. DiscordBotClient
    IIncomingMessage <|.. SocketIncomingMessage
    ISlashCommandContext <|.. SocketSlashCommandContext
    IAutocompleteContext <|.. SocketAutocompleteContext
    DiscordBotClient ..> SocketIncomingMessage : 作る
    DiscordBotClient ..> SocketSlashCommandContext : 作る
    DiscordBotClient ..> SocketAutocompleteContext : 作る
    DiscordBotClient ..> InteractionScope : 場所と権限の情報
    DiscordBotClient ..> MessageFilter : 応答するか
    DiscordBotClient ..> MentionFormatter : 本文の加工
    DiscordBotClient ..> DisplayNameResolver : 表示名
    DiscordBotClient ..> FatalDisconnectDetector : 回復しない切断か
    DiscordBotClient ..> SlashCommandPropertiesFactory : 登録用の型に変換
    DiscordBotClient ..> GuildInfo : GetGuilds
    DiscordBotClient ..> BotConnectionStateChangedEventArgs
    DiscordBotClient ..> DiscordBotException : 送出
    FatalDisconnectDetector ..> GatewayCloseCodes
    DiscordBotClient ..> SlashCommandValidator : 登録の前に検証
    SlashCommandPropertiesFactory ..> SlashCommandDefinition
    SocketIncomingMessage ..> MessageSplitter : 2000 文字で分割
    SocketIncomingMessage ..> MessageLocation
    SocketSlashCommandContext ..> MessageSplitter
    SocketSlashCommandContext ..> MessageLocation
    SocketAutocompleteContext ..> AutocompleteChoiceLimiter : 候補を制限に収める
    SocketIncomingMessage ..> InteractionScope : コンストラクター
    SocketSlashCommandContext ..> InteractionScope : コンストラクター
    SocketAutocompleteContext ..> InteractionScope : コンストラクター
    SlashCommandDefinition *-- SlashCommandOptionDefinition
    SlashCommandOptionDefinition *-- SlashCommandChoice
    GuildInfo *-- GuildChannelInfo
    GuildInfo *-- GuildRoleInfo
```

- イベント引数 `IncomingMessageEventArgs`・`SlashCommandEventArgs`・`AutocompleteEventArgs` は、それぞれ `IIncomingMessage`・`ISlashCommandContext`・`IAutocompleteContext` を 1 つ持つだけのため、図では省いている。
- `Socket*` の 3 つのクラスは、`InteractionScope` をコンストラクターで受け取って自身のプロパティに写す（`InteractionScope` 自体は持たない）。

---

## 11. OllamaLib

```mermaid
classDiagram
    direction LR

    class IOllamaClient {
        <<interface>>
        +BaseAddress Uri
        +Timeout TimeSpan
        +Culture CultureInfo
        +ChatAsync(model, messages, token) Task~ChatResult~
        +ChatAsync(model, messages, tools, token) Task~ChatResult~
        +GetModelsAsync(token) Task~IReadOnlyList~
        +GetModelCapabilitiesAsync(model, token) Task~OllamaModelCapabilities~
    }
    class OllamaClient {
        -HttpClient _httpClient
        +TryCreateBaseAddress(text, out baseAddress) bool$
    }
    class ChatMessage {
        <<record>>
        +Role ChatRole
        +Content string
        +ToolCalls IReadOnlyList~ToolCall~?
        +ToolName string?
        +ToolCallId string?
        +FromToolCallResult(result) ChatMessage$
        +ToolResult(call, content) ChatMessage$
    }
    class ChatRole {
        <<enumeration>>
        System
        User
        Assistant
        Tool
    }
    class ChatResult {
        <<record>>
        +Content string
        +Model string
        +ToolCalls IReadOnlyList~ToolCall~
        +HasToolCalls bool
    }
    class ToolDefinition {
        <<record>>
        +Name string
        +Description string
        +Parameters JsonElement
    }
    class ToolCall {
        <<record>>
        +Id string?
        +Name string
        +Arguments JsonElement
    }
    class OllamaModelInfo {
        <<record>>
        +Name string
        +Size long
        +ModifiedAt DateTimeOffset?
    }
    class OllamaModelCapabilities {
        <<record>>
        +Model string
        +Capabilities IReadOnlyList~string~
        +SupportsTools bool
    }
    class OllamaException {
        +Kind OllamaErrorKind
        +StatusCode int?
    }
    class OllamaErrorKind {
        <<enumeration>>
        ConnectionFailed
        Timeout
        ModelNotFound
        ServerError
        InvalidResponse
        EmptyResponse
    }
    class ThinkTagRemover {
        <<static>>
        +Remove(content) string$
    }
    class ToolJson {
        <<static>>
        +NormalizeParameters(parameters) JsonElement$
        +NormalizeArguments(arguments) JsonElement$
    }
    class ApiDtos["ChatRequestDto ほか（OllamaApiModels.cs）"] {
        <<internal>>
    }

    IOllamaClient <|.. OllamaClient
    OllamaClient ..> ChatMessage : 送る
    OllamaClient ..> ToolDefinition : 送る
    OllamaClient ..> ChatResult : 返す
    OllamaClient ..> OllamaModelInfo : 返す
    OllamaClient ..> OllamaModelCapabilities : 返す
    OllamaClient ..> OllamaException : 送出
    OllamaClient ..> ThinkTagRemover : 思考部分の除去
    OllamaClient ..> ToolJson
    OllamaClient ..> ApiDtos : JSON との変換
    ChatMessage --> ChatRole
    ChatMessage o-- ToolCall
    ChatResult o-- ToolCall
    OllamaException --> OllamaErrorKind
```

---

## 12. McpHostLib

```mermaid
classDiagram
    direction TB

    class PluginManifestLoader {
        <<static>>
        +LoadAll(directory, culture) PluginDiscoveryResult$
    }
    class PluginDiscoveryResult {
        <<record>>
        +Manifests IReadOnlyList~PluginManifest~
        +Errors IReadOnlyList~PluginLoadError~
    }
    class PluginLoadError {
        <<record>>
        +Directory string
        +Message string
    }
    class PluginManifest {
        <<record>>
        +Id string
        +Name string
        +Version string
        +Author string
        +Command string
        +Args IReadOnlyList~string~
        +Directory string
    }
    class PluginSettingDefinition {
        <<record>>
        +Key string
        +Type PluginSettingType
        +DefaultValue string?
    }
    class PluginSlashCommandDefinition {
        <<record>>
        +Tool string
        +Name string
        +Description string
    }
    class ManifestException {
        <<internal>>
    }
    class IPluginHost {
        <<interface>>
        +Culture CultureInfo?
        +StateChanged event
        +GetPlugins() IReadOnlyList~PluginStatus~
        +StartAsync(plugins, token) Task
        +StopAsync() Task
        +CallToolAsync(pluginId, toolName, arguments, token) Task~PluginToolResult~
        +GetPromptTextAsync(pluginId, promptName, token) Task~string~
    }
    class PluginHost
    class Session {
        <<private>>
    }
    class PluginRunner {
        <<private>>
    }
    class PluginHostOptions {
        +StartTimeout TimeSpan
        +RestartDelay TimeSpan
        +MaxRestarts int
    }
    class PluginStartInfo {
        <<record>>
        +Manifest PluginManifest
        +EnvironmentVariables IReadOnlyDictionary?
    }
    class PluginStatus {
        <<record>>
        +Id string
        +State PluginState
        +Tools IReadOnlyList~PluginTool~
        +Prompts IReadOnlyList~PluginPrompt~
        +RestartCount int
    }
    class PluginStateChangedEventArgs {
        +PluginId string
        +Kind PluginEventKind
        +State PluginState
        +Message string
        +Detail string?
    }
    class PluginTool {
        <<record>>
    }
    class PluginPrompt {
        <<record>>
    }
    class PluginToolResult {
        <<record>>
        +Text string
        +IsError bool
    }
    class IPluginConnectionFactory {
        <<interface>>
        +ConnectAsync(startInfo, options, culture, token) Task~IPluginConnection~
    }
    class IPluginConnection {
        <<interface>>
        +Tools IReadOnlyList~PluginTool~
        +Prompts IReadOnlyList~PluginPrompt~
        +Completion Task~PluginFailureInfo~
        +CallToolAsync(toolName, arguments, culture, token) Task~PluginToolResult~
        +GetPromptTextAsync(promptName, token) Task~string~
    }
    class McpPluginConnectionFactory {
        <<internal>>
    }
    class McpPluginConnection {
        <<internal>>
        -McpClient _client
    }
    class StandardErrorBuffer {
        <<internal>>
    }
    class CommandResolver {
        <<static>>
    }
    class McpResultFormatter {
        <<static>>
    }
    class PluginFailureInfo {
        <<record>>
    }
    class PluginStartException {
        <<internal>>
    }
    class McpHostException {
        +Kind McpHostErrorKind
    }

    PluginManifestLoader ..> PluginDiscoveryResult : 返す
    PluginManifestLoader ..> ManifestException : 検証の失敗
    PluginDiscoveryResult *-- PluginManifest
    PluginDiscoveryResult *-- PluginLoadError
    PluginManifest *-- PluginSettingDefinition
    PluginManifest *-- PluginSlashCommandDefinition

    IPluginHost <|.. PluginHost
    PluginHost --> PluginHostOptions
    PluginHost *-- Session : StartAsync ごと
    Session *-- PluginRunner : プラグインごと
    PluginHost --> IPluginConnectionFactory
    PluginHost ..> PluginStartInfo : 受け取る
    PluginHost ..> PluginStatus : GetPlugins
    PluginHost ..> PluginStateChangedEventArgs : 通知
    PluginHost ..> McpHostException : 送出
    PluginRunner --> IPluginConnection : 起動 → 監視 → 起動し直し
    PluginStartInfo --> PluginManifest
    IPluginConnectionFactory <|.. McpPluginConnectionFactory
    IPluginConnection <|.. McpPluginConnection
    McpPluginConnectionFactory ..> McpPluginConnection : 作る
    McpPluginConnectionFactory ..> CommandResolver : コマンドを探す
    McpPluginConnectionFactory ..> PluginStartException : 起動の失敗
    McpPluginConnection --> StandardErrorBuffer
    McpPluginConnection ..> McpResultFormatter : 結果を文字列に
    McpPluginConnection ..> PluginToolResult
    PluginStartException --> PluginFailureInfo
    PluginStatus *-- PluginTool
    PluginStatus *-- PluginPrompt
```

- `IPluginConnectionFactory` は、`PluginHost` の再起動などの処理を、実際のプロセスを起動せずにテストするための抽象（`internal` のコンストラクターで差し替える）。

---

## 13. サンプルのプラグイン（example.notes）

```mermaid
classDiagram
    direction LR

    class Program {
        <<top-level>>
    }
    class NoteTools {
        +AddNote(text) CallToolResult
        +ListNotes() CallToolResult
        +DeleteNote(id) CallToolResult
    }
    class NotePrompts {
        +Secretary() string$
    }
    class NoteStore {
        +Add(text) Note
        +GetAll() IReadOnlyList~Note~
        +Delete(id) Note
    }
    class Note {
        <<record>>
        +Id int
        +Text string
        +CreatedAt DateTimeOffset
    }
    class NoteOptions {
        <<record>>
        +ShowCreatedAt bool
    }
    class NoteException

    Program ..> NoteTools : WithTools
    Program ..> NotePrompts : WithPrompts
    Program ..> NoteStore : DI に登録（設定の環境変数から）
    Program ..> NoteOptions : DI に登録
    NoteTools --> NoteStore
    NoteTools --> NoteOptions
    NoteStore ..> Note
    NoteStore ..> NoteException : 利用者に伝える失敗
```

`example.dice`（Python）はクラスを持たないため、図はない（`class_overview.md` の 5.2）。
