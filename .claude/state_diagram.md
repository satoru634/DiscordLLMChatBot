# 状態遷移図

状態を持つ主な仕組みについて、状態の移り変わりを Mermaid の状態遷移図で示す。処理の流れ（呼び出しの順序）は `sequence_diagram.md`、クラスの関係は `class_diagram.md` を参照すること。

- 遷移の矢印には、きっかけ（呼び出し・イベント）を書いている。状態の値の名前は、実装の列挙型の値に合わせている。
- 状態や遷移の条件を変えたときは、本書も更新すること。

## 目次

1. ボットの接続状態（`BotConnectionState`）
2. プラグインの動作の状態（`PluginState`）
3. プラグインを有効にしているか（`PluginEnableStatus`）
4. 秘密の値の状態（Discord トークン・`secret` 型の設定値）
5. スラッシュコマンドの登録し直し（`CommandRegistrationService`）

## 1. ボットの接続状態（`BotConnectionState`）

`DiscordBotLib` の `DiscordBotClient` が持つ状態。アプリは独自の状態を持たず、これをそのまま使う（`BotControlService.State`）。状態を変えるのは `DiscordBotClient.SetState` だけで、同じ状態への変化では `StateChanged` を発生させない。

```mermaid
stateDiagram-v2
    [*] --> Stopped
    Stopped --> Connecting : StartAsync
    Error --> Connecting : StartAsync
    Connecting --> Running : Connected イベント（READY または RESUMED）
    Running --> Connecting : Disconnected イベント（一時的な切断）
    Connecting --> Error : ログインの失敗（トークンの形式不正・LoginAsync や StartAsync の例外）
    Connecting --> Error : 回復しない切断（Task.Run で StopWithErrorAsync）
    Running --> Error : 回復しない切断（Task.Run で StopWithErrorAsync）
    Connecting --> Stopping : StopAsync
    Running --> Stopping : StopAsync
    Stopping --> Stopped : クライアントの破棄が終わった

    note right of Connecting
        一時的な切断のあいだは
        Discord.Net の自動再接続に任せ
        Connecting のままにする
    end note
    note right of Error
        原因の例外は LastError と
        StateChanged の Error に入る
    end note
```

- 起動・停止・回復しない切断による停止（`StartAsync` / `StopAsync` / `StopWithErrorAsync`）は、`_lifecycleLock`（`SemaphoreSlim`）で 1 つずつ行う。
  - `StartAsync` は、`Stopped`・`Error` 以外では `InvalidOperationException` を投げる。
  - `StopAsync` と `StopWithErrorAsync` は、`Stopped`・`Error` では何もしない。そのため、停止の途中に回復しない切断が届いた場合は `Stopped` のままになる。
- 停止を始めた後（`_isStopping`）に届く `Connected`・`Disconnected` は無視する。
- 回復しない切断かどうかは `FatalDisconnectDetector.GetFatalReason` で決める。REST の HTTP 401（無効なトークン）と、`GatewayCloseCodes` の切断コード（4004・4014 など）が回復しない切断にあたる。
- `StateChanged` は Discord.Net のスレッドから発生する。ただし回復しない切断では、`Task.Run` で切り離したスレッドから発生する。

### 状態が変わったときのアプリの処理

`BotControlService.OnDiscordStateChanged` と `BotControlViewModel` が行う。

| 変化 | ログ（`BotControlService`） | ほかの処理 | 画面（`BotControlViewModel`） |
|---|---|---|---|
| → `Running` | システム「接続しました」 | `ICommandRegistrationService.RequestSync` | ボットのユーザー名を表示する |
| `Running` → `Connecting` | システム「再接続しています」（切断の原因はエラー詳細） | なし | 「接続中」の表示 |
| `Stopped`・`Error` → `Connecting` | なし（起動のログは `StartAsync` が書く） | なし | エラーの原因の表示を消す |
| → `Error` | エラー（例外のメッセージと詳細） | `IPluginService.StopAsync`（待たない） | 原因を表示し、スナックバーで通知する（`Running` からなら「エラーが発生しました」、それ以外は「ボットを起動できませんでした」。二重には通知しない） |
| `Stopping` → `Stopped` | システム「停止しました」 | なし（プラグインの停止は `BotControlService.StopAsync` が行う） | なし |

### 起動・停止ボタン

`BotControlViewModel.CanStart` / `CanStop` で決める（仕様 3.2 の表）。起動・停止の処理中（`IsBusy`）は、どちらも押せない。

| 状態 | 起動 | 停止 |
|---|---|---|
| `Stopped`・`Error` | トークンとモデルが設定されていれば押せる | 押せない |
| `Connecting`・`Running` | 押せない | 押せる |
| `Stopping` | 押せない | 押せない |

## 2. プラグインの動作の状態（`PluginState`）

`McpHostLib` の `PluginHost` が、プラグインごとの処理（内部クラス `PluginRunner`）で持つ状態。`IPluginHost.StartAsync` を呼ぶたびに、新しい `PluginRunner` を `Starting` から始める（起動し直した回数も 0 から数え直す）。

```mermaid
stateDiagram-v2
    [*] --> Starting : IPluginHost.StartAsync（PluginRunner を作る）
    Starting --> Running : 起動できた（Started）
    Starting --> WaitingToRestart : 起動に失敗した（StartFailed）
    Running --> WaitingToRestart : 異常終了した（Exited）
    Starting --> Failed : 起動に失敗し、上限に達していた（StartFailed の後 GaveUp）
    Running --> Failed : 異常終了し、上限に達していた（Exited の後 GaveUp）
    WaitingToRestart --> Starting : 2 秒待った（Restarting の後）
    Starting --> Stopped : StopAsync
    Running --> Stopped : StopAsync（Stopped）
    WaitingToRestart --> Stopped : StopAsync
    Failed --> Stopped : StopAsync
    Stopped --> [*]

    note right of WaitingToRestart
        入るときに起動し直した回数を 1 増やし
        Restarting を通知する
    end note
    note right of Failed
        ボットを停止するまで使えない
        ツール・コマンドは登録しない
    end note
```

- 起動し直すのは、`StartAsync` 1 回あたり 3 回まで（`PluginHostOptions.MaxRestarts`。最初の起動は数えない）。待つ時間は 2 秒（`RestartDelay`）、起動の時間の上限は 30 秒（`StartTimeout`）。
- 失敗・異常終了の通知（`StartFailed` / `Exited`）に付く状態は、まだ起動し直せるなら `WaitingToRestart`、上限に達していれば `Failed` になる（`NotifyFailure`）。続く `WaitToRestartAsync` で、`Restarting`（回数を 1 増やす）か `GaveUp` を通知する。
- 停止（`StopCoreAsync`）は、止めるためのトークンを取り消してから、すべての `PluginRunner` の接続を取り出す（`TakeConnection`。状態は `Stopped`）。`Stopped` を通知するのは、取り出せる接続があった（`Running` だった）プラグインだけ。
  - 起動し直す前に待っている間に停止した場合は、`Task.Delay` が中断されて、起動し直さない。
  - 接続している途中に停止した場合は、遅れて接続できても `Running` にせず、その場で接続を閉じる（トークンの確認と接続の保存は、同じロックの中で行う）。
- `StateChanged` は、プラグインを動かしているスレッド（スレッドプール）から発生する。状態の変化のログは、アプリの `PluginService.OnHostStateChanged` が記録する（`Started`・`Restarting`・`Stopped` はシステム、`StartFailed`・`Exited`・`GaveUp` はエラー）。

### アプリでの状態の使い方（`PluginService`）

| 取得のしかた | 対象 | 使い道 |
|---|---|---|
| `GetKnownTools` / `GetKnownCommands` | このアプリを起動してから一度でも `Running` になったプラグイン | 「ツールとコマンド」画面の一覧、コマンドの振り分け |
| `GetRunningTools` | いま `Running` のプラグイン | LLM に渡すツール |
| `GetActiveCommands` | 一度でも `Running` になり、いま `Failed` でないプラグイン | Discord に登録するコマンド（`Stopped` でも登録する） |
| `GetPresets` | 一度でも `Running` になり、プロンプトの本文を取得できたプラグイン | プリセットの選択肢（`Stopped` でも選べる） |
| `GetState` | 起動を指示したプラグイン | 「プラグイン」画面の動作の状態の表示 |

## 3. プラグインを有効にしているか（`PluginEnableStatus`）

「プラグイン」画面の一覧に表示する状態。設定ファイルの値（`PluginConfig`）と、いまのマニフェストから、`PluginListItem.GetStatus` がその都度決める（状態そのものは保存しない）。

```mermaid
stateDiagram-v2
    [*] --> Disabled : 設定がない
    Disabled --> Enabled : 「有効にする」で確認（Enable）
    Enabled --> NeedsApproval : マニフェストの version・command・args が変わった
    NeedsApproval --> Enabled : 「確認して有効にする」で確認（Enable）
    NeedsApproval --> Enabled : マニフェストが確認したときの内容に戻った
    Enabled --> Disabled : 「無効にする」（Disable）
    NeedsApproval --> Disabled : 「無効にする」（Disable）
```

- `Enable` は、`IsEnabled` を true にし、いまのマニフェストの `version`・`command`・`args` を確認した内容として保存する（`ApprovedVersion`・`ApprovedCommand`・`ApprovedArgs`）。`Disable` は `IsEnabled` を false にするだけで、確認した内容と設定値は残す。
- `Enabled` かどうかは `PluginService.IsApproved` で比べる。起動するのは `Enabled` のプラグインだけで、`NeedsApproval` のものは起動せずにシステムログに記録する。
- 有効・無効を変えたときは `IPluginService.ApplyChangesAsync` で反映する。プラグインを起動している間はすべてのプラグインを起動し直し、停止している間は、有効でなくなったプラグインのツール・コマンド・プリセットを一覧から除く。

## 4. 秘密の値の状態（Discord トークン・`secret` 型の設定値）

Discord トークン（設定画面）と、プラグインの `secret` 型の設定値（「プラグイン」画面）は、同じ 3 つの状態で表示する。どちらも `ITokenProtector`（DPAPI）で暗号化した値だけを保存し、復号した値は画面に戻さない。プラグインの値の状態は `PluginSecretState`。Discord トークンの状態は、`SettingsViewModel` の `IsTokenSet` / `IsTokenNotSet` / `IsTokenUndecryptable` で表す。

```mermaid
stateDiagram-v2
    [*] --> NotSet : 保存した値がない
    NotSet --> Set : 「保存」（暗号化して保存）
    Set --> NotSet : 「削除」
    Set --> Set : 「保存」（新しい値で上書き）
    Set --> Undecryptable : 設定ファイルを別の Windows ユーザーや別の PC で使った
    Undecryptable --> Set : 「保存」（設定し直す）
    Undecryptable --> NotSet : 「削除」
```

- `Undecryptable` は、値は保存されているが `TryUnprotect` が false を返す状態。保存した値を変えなくても、設定ファイルをコピーした先で起こる。
- `Undecryptable` のときの扱い:
  - Discord トークン: 未設定として扱う。起動に必要な設定が足りないものとし（`GetMissingSettings`）、起動しようとしたとき（自動起動を含む）にシステムログに記録する。
  - `secret` 型の設定値: プラグインに環境変数として渡さず、システムログに記録する（平文は記録しない）。
- 入力の前後の空白は取り除く。入力欄が空（空白だけを含む）の間は「保存」を押せない。

## 5. スラッシュコマンドの登録し直し（`CommandRegistrationService`）

登録し直しの要求（`RequestSync`）をまとめるための状態。`_isRunning`・`_isPending` の 2 つのフラグで表し、`_lock` で保護する。

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Syncing : RequestSync（稼働中のとき。Task.Run で SyncLoopAsync）
    Syncing --> SyncingPending : RequestSync（登録の実行中）
    SyncingPending --> SyncingPending : RequestSync（何回届いても 1 回にまとめる）
    SyncingPending --> Syncing : 1 回の登録が終わった（もう 1 回登録する）
    Syncing --> Idle : 1 回の登録が終わった

    state "Idle（_isRunning = false）" as Idle
    state "Syncing（_isRunning = true・_isPending = false）" as Syncing
    state "SyncingPending（_isRunning = true・_isPending = true）" as SyncingPending
```

- `RequestSync` は、ボットが `Running` でなければ何もしない（状態も変えない）。
- 1 回の登録（`SyncOnceAsync`）は、登録するコマンドの定義を取得し、その指紋（定義の JSON。`GetFingerprint`）を `_lastFingerprint` に記録してから、ボットが参加しているサーバーごとに登録・削除する。途中でボットが `Running` でなくなったら、そこでやめる（稼働中に戻ったときに、改めて要求される）。
- 1 回の登録が例外で終わっても、エラーログに記録して、状態は同じように移る。
- コマンドの有効・無効の変更（`PermissionChanged`）と、コマンドの構成の変更（`CommandsChanged`）では、定義の指紋が `_lastFingerprint` と違う場合だけ `RequestSync` を呼ぶ（`HaveCommandsChanged`）。
- `WhenIdleAsync` は、最後に始めた `SyncLoopAsync` のタスクを返す。
