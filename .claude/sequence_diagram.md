# シーケンス図

主な処理の流れを、Mermaid のシーケンス図で示す。クラスの関係は `class_diagram.md`、各クラスの処理概要は `class_overview.md`、状態の移り変わりは `state_diagram.md` を参照すること。

- 処理の多くはイベントと非同期で動くため、どのスレッドで動くか・どこで処理を切り離すか・何を待たないかを図に書き込んでいる。
- 矢印の意味:

| 記法 | 意味 |
|---|---|
| `A->>B` | 呼び出し（完了を待つ） |
| `A-->>B` | 戻り値・応答 |
| `A-)B` | 完了を待たない呼び出し（`Task.Run` での切り離し、`_ =` で捨てるタスクなど） |

- メソッド名は実装に合わせている。ログの記録（`WriteAsync`）は、失敗しても処理を止めない（例外を握りつぶす）ため、図では失敗の場合を省いている。
- 処理の流れ（呼び出しの順序・待つかどうか・スレッドの切り離し）を変えたときは、本書も更新すること。

## 目次

1. 発言から返信まで
   - 1.1 受信から処理の開始まで
   - 1.2 発言 1 件の処理
   - 1.3 応答の生成（ツールを使った応答の流れ）
2. スラッシュコマンド
   - 2.1 受け付けと振り分け
   - 2.2 `/model`（実行した人だけに見える遅延応答と、全員への告知）
   - 2.3 プラグインのコマンド（全員に見える遅延応答）
   - 2.4 オートコンプリート
3. ボットの起動・停止とプラグイン
   - 3.1 ボットの起動
   - 3.2 プラグインの並行起動
   - 3.3 プラグイン 1 つの起動し直し
   - 3.4 プラグインの状態の変化の取り込み
   - 3.5 ボットの停止
   - 3.6 切断（一時的な切断と、回復しない切断）
4. スラッシュコマンドの登録し直し

## 1. 発言から返信まで

### 1.1 受信から処理の開始まで

Discord.Net の受信スレッドをふさがないよう、`ChatBotService.Enqueue` はスレッドプールに処理を移してすぐに戻る。同じチャンネルの発言は、前の発言の処理タスクを待ってから始める（タスクの数珠つなぎ）ため、受け取った順に 1 件ずつ処理される。別のチャンネルの発言は並行して処理される（仕様 2.7）。

```mermaid
sequenceDiagram
    autonumber
    actor User as Discord ユーザー
    participant DC as DiscordBotClient
    participant BCS as BotControlService
    participant CBS as ChatBotService
    participant Q as 処理タスク（チャンネルごと）

    User->>DC: メンション付きの発言、または DM
    Note over DC: Discord.Net の受信スレッド
    DC->>DC: MentionFormatter.Format（ボットへのメンションの除去・ほかの人の表示名への置換）
    DC->>DC: MessageFilter.ShouldRespond（応答対象か）
    alt 応答対象でない（ボットの発言、メンションなし、本文が空）
        Note over DC: 無視する
    else 応答対象
        DC->>BCS: MessageReceived（SocketIncomingMessage）
        BCS->>CBS: Enqueue(message)
        CBS->>CBS: ロックの中で、同じチャンネルの最後の処理タスク（_tails）を取り出す
        CBS-)Q: Task.Run(RunAfterAsync(前のタスク, message, token))
        CBS-->>DC: すぐに戻る
        Q->>Q: 前のタスクの完了を待つ（失敗していても続ける）
        Q->>Q: ProcessAsync（1.2）
    end
```

### 1.2 発言 1 件の処理

設定値は、処理を始める時点で 1 回だけ取得する（処理中に設定が変わっても影響を受けない。仕様 2.7）。履歴への追加は、返信まで成功したときだけ行う（仕様 2.3）。

```mermaid
sequenceDiagram
    autonumber
    participant CBS as ChatBotService
    participant SP as 設定の取得関数（App.xaml.cs）
    participant PS as PresetService
    participant Hist as ConversationHistoryStore
    participant Log as BotLogService
    participant Msg as IIncomingMessage
    participant Gen as GenerateAsync（1.3）

    CBS->>SP: _settingsProvider(message)
    SP->>PS: Resolve(PresetTarget.From(message))
    PS-->>SP: プリセット（DM は既定、それ以外はチャンネル → 親チャンネル → 既定の順）
    SP-->>CBS: ChatBotSettings（モデル・システムプロンプト・履歴件数・言語・ツールの設定）
    CBS->>Log: WriteAsync(Received, 本文, 場所, 発言者)
    CBS->>Hist: GetVersion(channelId)（版を控える）
    CBS->>Hist: GetHistory(channelId, 件数)
    Note over CBS: system（空なら送らない）→ 履歴 → 「表示名: 本文」の順に組み立てる
    CBS->>Msg: EnterTypingState()（「入力中…」を出し続ける）
    CBS->>Gen: GenerateAsync(message, settings, messages, token)
    Gen-->>CBS: 最後の応答と、使用したツールの名前
    CBS->>Msg: 「入力中…」を終える（Dispose）
    alt 成功
        CBS->>Msg: SendResponseAsync(本文 ＋ 使用したツールの表示)
        Note over Msg: 2000 文字ごとに分割し、最初の 1 通だけを返信にする。メンションの通知は抑止する
        CBS->>Hist: AddExchange(発言, 応答, 件数, 控えた版)
        Note over Hist: 生成中に /reset やプリセットの切り替えで版が変わっていれば、追加しない
        CBS->>Log: WriteAsync(Response, 本文, model)
    else ボットの停止による中断（OperationCanceledException）
        Note over CBS: Discord には何も送らず、ログにも記録しない
    else その他の例外（Ollama のエラー、空の応答など）
        CBS->>Log: WriteAsync(Error, メッセージ, errorDetail)
        CBS->>Msg: SendResponseAsync(GetErrorReply(例外, 言語))
        Note over CBS: エラーメッセージの送信にも失敗したら、エラーログに記録するだけにする
    end
```

### 1.3 応答の生成（ツールを使った応答の流れ）

使えるツールがあり、モデルがツールに対応しているときだけ、ツールを渡す（仕様 7.4.1・7.4.2）。実行できるのは、この発言で LLM に渡したツールだけ。

```mermaid
sequenceDiagram
    autonumber
    participant CBS as ChatBotService
    participant TS as ToolService
    participant Perm as PermissionService
    participant Cap as ModelCapabilityCache
    participant Ollama as OllamaClient
    participant Tool as IChatTool
    participant Log as BotLogService

    CBS->>TS: GetAvailableTools(PermissionContext.From(message))
    TS->>Perm: IsAllowed(Tool, 名前, context)（ツールごと）
    TS-->>CBS: 使えるツール（組み込み → 動いているプラグインのもの）
    opt 使えるツールがある
        CBS->>Cap: SupportsToolsAsync(model)
        Cap->>Ollama: GetModelCapabilitiesAsync(model)
        Note over Cap: Ollama の URL とモデル名ごとに 5 分間覚える。確認に失敗したら false（覚えない）
        Cap-->>CBS: ツールに対応しているか
    end
    alt ツールを渡さない（使えるツールがない、またはモデルが対応していない）
        CBS->>Ollama: ChatAsync(model, messages)
        Ollama-->>CBS: ChatResult（最後の応答）
    else ツールを渡す
        loop ツールの呼び出しを含まない応答が返るまで
            CBS->>Ollama: ChatAsync(model, messages, tools)
            Ollama-->>CBS: ChatResult
            break tool_calls がない
                Note over CBS: この応答を最後の応答にする
            end
            CBS->>CBS: messages に呼び出し（FromToolCallResult）を加える（一緒に返った本文は送らない）
            loop tool_calls の呼び出しごと
                alt 実行した回数が上限（既定 5 回）に達している
                    CBS->>CBS: 結果は「回数の上限に達した」
                else 渡していないツール（存在しない・権限がない）
                    CBS->>CBS: 結果は「そのツールは使えない」（回数には数える）
                else 実行する
                    CBS->>Tool: Task.Run(ExecuteAsync(引数, 言語, token)).WaitAsync（30 秒で打ち切り）
                    Note over Tool: PluginChatTool は IPluginHost.CallToolAsync（MCP の tools/call）を呼ぶ。isError は PluginToolFailedException になる
                    Tool-->>CBS: 結果、または失敗・タイムアウト
                    CBS->>CBS: TruncateToolResult（8000 文字）。失敗・タイムアウトはその旨を結果にする
                    CBS->>Log: WriteAsync(Tool, 本文, tool（caller = Llm・引数・成否・所要時間）)
                end
                CBS->>CBS: messages に結果（ToolResult）を加える
            end
            opt 実行した回数が上限に達した
                CBS->>Ollama: ChatAsync(model, messages)（ツールを渡さずに最後の問い合わせ）
                Ollama-->>CBS: 最後の応答（本文が空ならエラーにする）
                Note over CBS: ループを抜ける
            end
        end
    end
```

## 2. スラッシュコマンド

### 2.1 受け付けと振り分け

権限の確認・受信のログ・想定外のエラーの応答は `SlashCommandService` が行う。ハンドラーはコマンド固有の処理と応答だけを行う。

```mermaid
sequenceDiagram
    autonumber
    actor User as Discord ユーザー
    participant DC as DiscordBotClient
    participant BCS as BotControlService
    participant SCS as SlashCommandService
    participant Log as BotLogService
    participant Perm as PermissionService
    participant H as ISlashCommandHandler
    participant Ctx as ISlashCommandContext

    User->>DC: /コマンド（サーバーの中で実行）
    Note over DC: Discord.Net の受信スレッド。DM からのものは無視する
    DC->>BCS: SlashCommandReceived（SocketSlashCommandContext）
    BCS->>SCS: Enqueue(command)
    SCS-)SCS: Task.Run（実行中の処理として _running に控える）
    SCS-->>DC: すぐに戻る（Discord は 3 秒以内の応答を求める）
    SCS->>Log: WriteAsync(Received, "/model name:xxx" の形, 場所, 実行した人)
    SCS->>SCS: FindHandler(コマンド名)（組み込み → 一度でも起動したプラグインのもの）
    SCS->>Perm: IsAllowed(Command, コマンド名, PermissionContext.From(command))
    alt ハンドラーがない・無効・権限がない
        SCS->>Ctx: RespondAsync("このコマンドを使う権限がありません。", ephemeral)
    else 実行する
        SCS->>H: ExecuteAsync(command, 言語, token)
        alt 正常に終わった
            Note over H: 応答はハンドラーが返す（2.2・2.3）
        else ボットの停止による中断
            Note over SCS: Discord には何も送らない
        else 想定外の例外
            SCS->>Log: WriteAsync(Error, メッセージ, errorDetail)
            SCS->>Ctx: RespondAsync("コマンドの実行に失敗しました。", ephemeral)
        end
    end
```

### 2.2 `/model`（実行した人だけに見える遅延応答と、全員への告知）

モデル一覧の取得に時間がかかることがあるため、先に遅延応答を返す（仕様 7.2.4）。設定の変更は UI スレッドで行う（設定画面が変更の通知を UI スレッドで受け取れるようにするため）。

```mermaid
sequenceDiagram
    autonumber
    participant H as ModelCommandHandler
    participant Ctx as ISlashCommandContext
    participant Ollama as OllamaClient
    participant UI as UI スレッド（UiThread.RunAsync）
    participant Log as BotLogService

    H->>H: CommandChoices.GetName(options, "name")（「一覧を表示」の選択肢は省略として扱う）
    H->>Ctx: DeferAsync(ephemeral: true)（実行した人だけに「考え中…」）
    H->>Ollama: GetModelsAsync()
    opt 一覧を取得できなかった
        H->>Log: WriteAsync(Error, メッセージ, errorDetail)
    end
    alt name を省略した
        H->>Ctx: RespondAsync(使用中のモデルと一覧, ephemeral)
        Note over Ctx: 遅延応答の「考え中…」を結果に差し替える
    else 一覧を取得できない・一覧にない・すでに使用中
        H->>Ctx: RespondAsync(理由, ephemeral)
    else 変更する
        H->>UI: BotSetting.Model = name、Setting.Save()
        Note over UI: SettingsViewModel がモデルの変更を購読していて、設定画面の表示も変わる。次に処理を始める発言から反映される
        H->>Log: WriteAsync(System, 変更したモデルと変更した人)
        H->>Ctx: RespondAsync("使用モデルを「X」に変更しました。", ephemeral)
        H->>Ctx: FollowupAsync(チャンネルの全員への告知, ephemeral: false)
    end
```

### 2.3 プラグインのコマンド（全員に見える遅延応答）

LLM を介さずに、指定された引数でプラグインのツールを直接実行する（仕様 7.2.3）。

```mermaid
sequenceDiagram
    autonumber
    participant H as PluginCommandHandler
    participant Ctx as ISlashCommandContext
    participant Host as PluginHost
    participant P as プラグインのプロセス
    participant Log as BotLogService

    H->>Ctx: DeferAsync(ephemeral: false)（チャンネルの全員に「考え中…」）
    H->>H: PluginCommandOptions.BuildArguments(options)（省略された引数は渡さない）
    H->>Host: CallToolAsync(pluginId, toolName, 引数).WaitAsync（30 秒で打ち切り）
    Host->>Host: GetRunningConnection（動いていなければ McpHostException（NotRunning））
    Host->>P: tools/call（MCP）
    P-->>Host: 結果（content・isError）
    Host-->>H: PluginToolResult（本文・失敗か）
    alt 成功
        H->>H: TruncateToolResult（8000 文字）。本文が空なら「（結果は空でした）」
    else ツールが失敗を返した（isError）
        H->>H: 「実行に失敗しました: 本文」
    else タイムアウト
        H->>H: 「実行がタイムアウトしました（30 秒）。」
    else その他の失敗（プラグインが動いていない、プロトコルのエラーなど）
        H->>H: 「コマンドの実行に失敗しました。」（詳細はログにだけ記録する）
    end
    H->>Log: WriteAsync(Tool, 本文, tool（caller = Command・引数・成否・所要時間）)
    H->>Ctx: RespondAsync(結果, ephemeral: false)
    Note over Ctx: 「考え中…」を結果に差し替え、2000 文字を超える分は追加のメッセージで送る
```

### 2.4 オートコンプリート

入力のたびに届くため、失敗してもログには記録しない。

```mermaid
sequenceDiagram
    autonumber
    actor User as Discord ユーザー
    participant DC as DiscordBotClient
    participant BCS as BotControlService
    participant SCS as SlashCommandService
    participant Perm as PermissionService
    participant H as ISlashCommandHandler
    participant Ctx as IAutocompleteContext

    User->>DC: 引数の入力（/preset・/model の name）
    DC->>BCS: AutocompleteReceived（SocketAutocompleteContext）
    BCS->>SCS: EnqueueAutocomplete(request)
    SCS-)SCS: Task.Run
    SCS->>SCS: FindHandler(コマンド名)
    SCS->>Perm: IsAllowed(Command, コマンド名, PermissionContext.From(request))
    opt ハンドラーがあり、権限がある
        SCS->>H: GetAutocompleteChoicesAsync(request, 言語, token)（2 秒で打ち切り）
        H-->>SCS: 候補（空欄のときは、先頭に「一覧を表示する」選択肢）
    end
    SCS->>Ctx: RespondAsync(候補)（権限がない・失敗・時間切れは候補なし）
    Note over Ctx: AutocompleteChoiceLimiter で 25 件・100 文字に収める
```

## 3. ボットの起動・停止とプラグイン

### 3.1 ボットの起動

プラグインは Discord への接続と並行して起動し、その完了は待たない（仕様 7.6.4）。`IDiscordBotClient.StartAsync` はログインと接続の開始までで戻り、稼働中になるのは少し後（`Connected` のとき）。

```mermaid
sequenceDiagram
    autonumber
    actor Op as 利用者（GUI）
    participant VM as BotControlViewModel
    participant BCS as BotControlService
    participant TP as TokenProtector
    participant Ollama as OllamaClient
    participant PS as PluginService
    participant DC as DiscordBotClient
    participant CRS as CommandRegistrationService
    participant Log as BotLogService

    Op->>VM: 起動ボタン（自動起動のときは RunStartupAsync から）
    VM->>VM: IsBusy = true（起動・停止のボタンを両方とも無効にする）
    VM->>BCS: StartAsync()
    BCS->>TP: TryUnprotect(暗号化したトークン)
    alt トークン・モデルが未設定（復号できない場合を含む）
        BCS-->>VM: InvalidOperationException
        VM->>VM: スナックバーで通知
    else 起動する
        BCS->>BCS: UpdateCulture(言語)（DiscordBotClient・OllamaClient・PluginService に渡し、RequestSync）
        BCS->>BCS: OllamaClient.TryCreateBaseAddress(URL)
        Note over BCS: URL が正しくなければ、エラーログに記録して InvalidOperationException
        BCS->>Ollama: BaseAddress = URL
        BCS->>Log: WriteAsync(System, 起動します)
        BCS-)PS: StartAsync()（3.2）
        BCS->>DC: StartAsync(token)
        DC->>DC: SetState(Connecting)（StateChanged）
        DC->>DC: TokenUtils.ValidateToken → LoginAsync → StartAsync（Discord.Net）
        alt ログインに失敗した
            DC->>DC: クライアントを破棄して SetState(Error)（StateChanged）
            DC-->>BCS: DiscordBotException
            BCS->>PS: StopAsync()（起動し始めたプラグインも停止する）
            BCS-->>VM: 例外
            Note over VM: Error への変化で通知済みなら、二重に通知しない
        else 接続を始めた
            DC-->>BCS: 戻る
            BCS-->>VM: 戻る
        end
    end
    VM->>VM: IsBusy = false

    Note over DC: 少し後、Gateway に接続できたとき（Discord.Net のスレッド）
    DC->>DC: Connected → SetState(Running)
    DC->>BCS: StateChanged(Running)
    BCS-)Log: WriteAsync(System, 接続しました)
    BCS->>CRS: RequestSync()（4 章）
    BCS->>VM: StateChanged（UI スレッドに戻して、状態とボタンを更新する）
    loop サーバーの情報が届くたび（GuildAvailable。参加・離脱・名前の変更も同じ）
        DC->>BCS: GuildsChanged
        BCS->>CRS: RequestSync()
        BCS->>BCS: GuildsChanged を画面（「ツールとコマンド」）に転送
    end
```

### 3.2 プラグインの並行起動

`PluginService` は、`PluginHost.StartAsync` を呼ぶところまでを自身のセマフォの中で行い、最初の起動が終わるのを待つのはその外で行う（待っている間も停止できるようにするため）。

```mermaid
sequenceDiagram
    autonumber
    participant BCS as BotControlService
    participant PS as PluginService
    participant Loader as PluginManifestLoader
    participant Host as PluginHost
    participant R as PluginRunner（プラグインごと）
    participant F as McpPluginConnectionFactory
    participant P as プラグインのプロセス

    BCS-)PS: StartAsync()
    PS->>PS: _lifecycle（SemaphoreSlim）を取る
    PS->>PS: SnapshotConfigs()（画面からの変更と同時に読まないよう、設定を複製する）
    PS->>Loader: LoadAll(plugins フォルダー, 言語)
    Loader-->>PS: 読み込めたマニフェストと、読み込めなかったフォルダー
    loop マニフェストごと（フォルダー名の順）
        Note over PS: 有効で、確認したときと version・command・args が同じもの（IsApproved）だけを起動する。違うものはシステムログに記録する
        PS->>PS: コマンド名の重なりを確かめる（組み込み → 先に読み込んだプラグインを優先）
        PS->>PS: BuildEnvironmentAsync（設定値を環境変数にする。secret は復号し、できなければ渡さずに記録）
    end
    PS->>PS: _entries を差し替える（前に起動したプラグインは、前回のツール・コマンド・プリセットを引き継ぐ）
    PS->>PS: PluginsChanged
    PS->>Host: StartAsync(起動するプラグインと環境変数)
    Host->>Host: _lifecycleLock を取り、StopCoreAsync()（動いているものを先に停止する）
    loop プラグインごと
        Host-)R: Start(停止のトークン)（Task.Run で RunAsync）
    end
    Host->>Host: _lifecycleLock を放す
    Host-->>PS: すべての最初の起動を待つタスク
    PS->>PS: _lifecycle を放す（この後に届いた停止は、この起動の後に行われる）
    par プラグインごとに並行
        R->>F: ConnectAsync（30 秒まで）
        F->>F: CommandResolver.Resolve（プラグインのフォルダー・PATH・PATHEXT でコマンドを探す）
        F->>P: プロセスを起動（cmd.exe /c 経由。作業フォルダーはプラグインのフォルダー）
        F->>P: initialize → tools/list・prompts/list（公開しているものだけ）
        P-->>F: ツール・プロンプトの一覧
        F-->>R: 接続
        R->>Host: Raise(Started, Running)（3.4 へ）
    end
    Host-->>PS: 最初の起動が終わった（起動した、または起動し直すか・やめるかを通知した）
```

### 3.3 プラグイン 1 つの起動し直し

起動に失敗した場合と、停止の指示なしに終了した場合は、2 秒待ってから起動し直す。回数はボットの起動 1 回あたり 3 回まで（最初の起動は数えない）。

```mermaid
sequenceDiagram
    autonumber
    participant R as PluginRunner
    participant F as McpPluginConnectionFactory
    participant Host as PluginHost

    loop 停止の指示があるまで
        R->>F: ConnectAsync
        alt 起動に失敗した（コマンドがない、すぐ終了した、時間切れなど）
            R->>Host: Raise(StartFailed)（理由・終了コード・標準エラーの最後の 10 行）
        else 起動した
            R->>R: 接続と状態を保存（停止のトークンの確認と同じロックの中）
            R->>Host: Raise(Started, Running)
            R->>R: 接続の終了（Completion）か、停止の指示を待つ
            alt 停止の指示
                Note over R: 接続は StopCoreAsync が閉じる。ループを終える
            else 停止の指示なしに終了した（異常終了）
                R->>R: 接続を閉じる
                R->>Host: Raise(Exited)（終了コード・標準エラーの最後の 10 行）
            end
        end
        alt 起動し直した回数が上限（3 回）に達した
            R->>Host: Raise(GaveUp, Failed)
            Note over R: ボットを停止するまで使えない。ループを終える
        else 起動し直す
            R->>Host: Raise(Restarting, WaitingToRestart)
            R->>R: Task.Delay(2 秒)（待っている間に停止されたら、起動し直さない）
        end
    end
```

### 3.4 プラグインの状態の変化の取り込み

`StateChanged` は、プラグインを動かしているスレッドから届く。`PluginService` は、ログへの記録と、ツール・コマンド・プリセットの作り直しを行い、変化を `PluginsChanged` で知らせる。

```mermaid
sequenceDiagram
    autonumber
    participant Host as PluginHost
    participant PS as PluginService
    participant Log as BotLogService
    participant Sub as ToolService・SlashCommandService・PresetService
    participant CRS as CommandRegistrationService
    participant VM as 画面の ViewModel

    Host->>PS: StateChanged(e)
    PS-)Log: WriteAsync（起動の失敗・異常終了・やめたはエラー、それ以外はシステム）
    PS->>PS: そのプラグインの状態（State）を更新
    opt 起動した（Started）
        PS->>Host: GetPlugins()（ツール・プロンプトの一覧）
        PS->>PS: Tools を PluginChatTool で作り直す（名前は id__ツール名）
        PS->>PS: BuildCommands（PluginCommandOptions.TryConvert で引数を変換。できないものはシステムログに記録）
        PS->>PS: Generation を進める
    end
    PS->>Sub: PluginsChanged
    Sub->>VM: ToolsChanged・CommandsChanged・PresetsChanged（UI スレッドに戻して一覧を作り直す）
    Sub->>CRS: CommandsChanged（SlashCommandService から）
    CRS->>CRS: HaveCommandsChanged（登録するコマンドの定義の JSON を、最後に登録したものと比べる）
    opt 変わった
        CRS->>CRS: RequestSync()（4 章）
    end
    opt 起動して、引数のないプロンプトがある
        PS-)PS: FetchPresetsAsync（バックグラウンド）
        loop プロンプトごと
            PS->>Host: GetPromptTextAsync(id, プロンプト名)（30 秒まで。MCP の prompts/get）
        end
        Note over PS: 取得している間に起動し直していた（Generation が違う）場合は、結果を捨てる
        PS->>Sub: PluginsChanged（プリセットが変わった）
    end
```

### 3.5 ボットの停止

応答の生成中の処理と実行中のコマンドを中断し、終わるのを待ってから Discord を切断する。プラグインは最後に停止する（仕様 3.2・7.6.4）。

```mermaid
sequenceDiagram
    autonumber
    actor Op as 利用者（GUI）
    participant VM as BotControlViewModel・MainWindow
    participant BCS as BotControlService
    participant CBS as ChatBotService
    participant SCS as SlashCommandService
    participant DC as DiscordBotClient
    participant PS as PluginService
    participant Host as PluginHost
    participant Log as BotLogService

    Op->>VM: 停止ボタン、またはウィンドウを閉じる
    Note over VM: MainWindow.OnClosing は、ボットが動いていれば閉じるのを取りやめ、停止を待ってから閉じ直す
    VM->>BCS: StopAsync()
    BCS->>CBS: CancelAll()（処理中・処理待ちの発言を中断。返信も履歴への追加もしない）
    BCS->>SCS: CancelAll()（実行中のコマンドを中断）
    BCS->>CBS: WhenIdleAsync()
    BCS->>SCS: WhenIdleAsync()
    BCS->>DC: StopAsync()
    DC->>DC: SetState(Stopping) → 切断・ログアウト・破棄 → SetState(Stopped)
    DC->>BCS: StateChanged(Stopped)
    BCS-)Log: WriteAsync(System, 停止しました)
    BCS->>PS: StopAsync()
    PS->>PS: _lifecycle を取る（起動の指示の途中なら、それが終わるのを待つ）
    PS->>Host: StopAsync()
    Host->>Host: 停止のトークンを取り消す（起動し直す前に待っているものも止まる）
    Host->>Host: 各プラグインの接続を取り出して閉じる（SDK がプロセスを終了させる。最大 5 秒）
    Host->>Host: 各 PluginRunner の終了を待つ
    Host->>PS: StateChanged(Stopped)（動いていたプラグインごと。3.4）
    PS->>PS: _lifecycle を放す
    Note over PS: ツール・コマンド・プリセットは、アプリを終了するまで覚えておく
```

### 3.6 切断（一時的な切断と、回復しない切断）

一時的な切断は Discord.Net の自動再接続に任せる。無効なトークン（REST の HTTP 401）や、再接続しても回復しない切断コードは、エラー状態にして止める（仕様 3.2）。

```mermaid
sequenceDiagram
    autonumber
    participant DN as Discord.Net
    participant DC as DiscordBotClient
    participant BCS as BotControlService
    participant PS as PluginService
    participant CRS as CommandRegistrationService
    participant VM as BotControlViewModel
    participant Log as BotLogService

    DN->>DC: Disconnected(例外)
    DC->>DC: FatalDisconnectDetector.GetFatalReason(例外)
    alt 一時的な切断
        DC->>DC: SetState(Connecting)
        DC->>BCS: StateChanged(Connecting)
        BCS-)Log: WriteAsync(System, 再接続しています)（稼働中からの場合）
        Note over DN: 自動で再接続する
        DN->>DC: Connected
        DC->>DC: SetState(Running)
        DC->>BCS: StateChanged(Running)
        BCS->>CRS: RequestSync()
    else 回復しない切断
        DC-)DC: Task.Run(StopWithErrorAsync)（切断のイベントの中で止めるとデッドロックするため）
        DC->>DC: クライアントを破棄して SetState(Error)
        DC->>BCS: StateChanged(Error)
        BCS-)Log: WriteAsync(Error, 理由, errorDetail)
        BCS-)PS: StopAsync()
        BCS->>VM: StateChanged（UI スレッドに戻す）
        VM->>VM: 原因を表示し、スナックバーで通知する
    end
```

## 4. スラッシュコマンドの登録し直し

登録し直しは、稼働中のときだけ行う。登録の実行中に要求された場合は、終わってから 1 回だけ登録し直す（仕様 7.2.1）。

```mermaid
sequenceDiagram
    autonumber
    participant Src as きっかけ
    participant CRS as CommandRegistrationService
    participant SCS as SlashCommandService
    participant DC as DiscordBotClient
    participant Log as BotLogService

    Note over Src: BotControlService から: 稼働中になった・サーバーの一覧が変わった・表示言語の切り替え・登録先のサーバーの変更
    Note over Src: CommandRegistrationService 自身の購読: コマンドの有効・無効の変更（PermissionChanged）・プラグインのコマンドの変化（CommandsChanged）。どちらも、登録するコマンドの定義が変わったときだけ
    Src->>CRS: RequestSync()
    alt 稼働中でない
        Note over CRS: 何もしない（稼働中になったときに登録する）
    else 登録の実行中
        CRS->>CRS: _isPending = true
    else 登録を始める
        CRS-)CRS: Task.Run(SyncLoopAsync)
        loop 実行中に要求されなくなるまで（_isPending）
            CRS->>SCS: GetCommandDefinitions(言語)（有効なもの。使えなくなったプラグインのものは除く）
            CRS->>CRS: _lastFingerprint を記録する
            loop ボットが参加しているサーバー（GetGuilds。情報が届いたものだけ）
                alt 稼働中でなくなった
                    Note over CRS: やめる（稼働中に戻ったときに、改めて登録する）
                else 登録先に選ばれたサーバー
                    CRS->>DC: RegisterGuildCommandsAsync(guildId, 定義)
                    CRS->>Log: WriteAsync(System, サーバー名とコマンドの数)
                else 選ばれていないサーバー
                    CRS->>DC: RegisterGuildCommandsAsync(guildId, 空の一覧)（本ボットのコマンドを削除）
                end
                Note over DC: SlashCommandValidator で検証してから BulkOverwriteApplicationCommandAsync で置き換える。失敗はエラーログに記録して、次のサーバーへ進む
            end
        end
    end
```
