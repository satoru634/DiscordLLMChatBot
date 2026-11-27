# 設定ファイルとログの JSON の例

アプリが書き出す設定ファイル（`DiscordLLMChatBot_setting.json`）とログ（`logs/yyyy-MM-dd.jsonl`）の形を、例で示す。仕様は `specification.md`（設定は 3.4・3.5・7.3・7.5・7.6.3、ログは 4 章・7.7）を参照すること。

- 例は、実際の保存処理（設定は `JsonLoader.WriteJson`、ログは `BotLogService.WriteAsync`）で出力したものをもとにしている。
- 例の ID（サーバー・チャンネル・ロール・プリセット）と名前は架空のもの。暗号化した値は、先頭だけを残して省略している（`...(省略)`）。
- 設定・ログの項目を追加・変更したときは、本書も更新すること。

## 1. 設定ファイル（`DiscordLLMChatBot_setting.json`）

### 1.1 形式

| 項目 | 内容 |
|---|---|
| 置き場所 | 実行ファイルのあるフォルダーの直下（`AppPaths`。起動時の作業フォルダーにはよらない）。Git の管理外 |
| 文字コード | UTF-8（BOM あり。`StreamWriter` に `Encoding.UTF8` を渡しているため） |
| 書き方 | インデント付き（`WriteIndented`）。プロパティ名はクラスのプロパティ名のまま（PascalCase） |
| 列挙型 | 数値で保存する（`JsonStringEnumConverter` を使っていない）。値の対応は 1.4 を参照 |
| 文字のエスケープ | 日本語などはそのまま書く（`JavaScriptEncoder.Create(UnicodeRanges.All)`）。ただし `+`・`"`・`<`・`>`・`&`・`'` などは `\u002B` のようにエスケープされる（Base64 の `+` も含む） |
| 書き込むとき | 設定を変えるたびに、全体を書き直す（`Setting<T>.Save`。`_saveLock` で 1 つずつ） |
| ファイルがないとき | 読み込むときに、既定値で作る（`Setting<T>.Load`） |
| 項目がないとき | フィールドの初期値（既定値）になる。そのため、以前の版の設定ファイルも読み込める |
| 知らない項目 | 読み込むときに無視され、次に保存したときに消える |

### 1.2 既定値だけの例

ファイルがないときに作られる内容。

```json
{
  "WindowSetting": {
    "WindowPos": {
      "X": 100,
      "Y": 100
    },
    "WindowSize": {
      "Width": 1000,
      "Height": 800
    },
    "State": 0,
    "Theme": 2,
    "IsPaneOpen": false
  },
  "Language": "ja",
  "BotSetting": {
    "EncryptedDiscordToken": "",
    "OllamaUrl": "http://localhost:11434",
    "Model": "",
    "HistoryMaxCount": 20,
    "LogRetentionDays": 30,
    "AutoStart": false,
    "ToolCallLimit": 5,
    "ShowUsedTools": true,
    "CommandGuildIds": []
  },
  "PermissionSetting": {
    "Commands": {},
    "Tools": {}
  },
  "PresetSetting": {
    "Presets": [],
    "DefaultPresetId": "",
    "ChannelPresets": {}
  },
  "PluginSetting": {
    "Plugins": {}
  }
}
```

- 初めてプリセットを使うとき（画面の表示・発言の処理など）に、`PresetService` が既定のプリセット「標準」（英語では「Standard」）を作り、`Presets` と `DefaultPresetId` に書き込む（仕様 7.3.3）。

### 1.3 使い込んだ状態の例

トークン・モデル・自動起動を設定している。ほかに、次の設定がある。

- コマンドの登録先のサーバーを 1 つ選んでいる。
- `/model` を特定のロールだけに、プラグインのツールを特定のチャンネルだけにしている。
- プリセットを 2 つ作り、チャンネルに割り当てている（1 つはプラグインのプリセット）。
- プラグインを 2 つ設定している（1 つは無効）。

```json
{
  "WindowSetting": {
    "WindowPos": {
      "X": 120,
      "Y": 80
    },
    "WindowSize": {
      "Width": 1200,
      "Height": 860
    },
    "State": 0,
    "Theme": 1,
    "IsPaneOpen": true
  },
  "Language": "ja",
  "BotSetting": {
    "EncryptedDiscordToken": "AQAAANCMnd8BFdERjHoAwE/Cl\u002BsBAAAA...(省略)",
    "OllamaUrl": "http://localhost:11434",
    "Model": "gemma4:12b",
    "HistoryMaxCount": 20,
    "LogRetentionDays": 30,
    "AutoStart": true,
    "ToolCallLimit": 5,
    "ShowUsedTools": true,
    "CommandGuildIds": [
      111111111111111111
    ]
  },
  "PermissionSetting": {
    "Commands": {
      "model": {
        "IsEnabled": true,
        "AllChannels": true,
        "ChannelIds": [],
        "RoleScope": 2,
        "RoleIds": [
          333333333333333333
        ],
        "AllowInDirectMessage": false
      }
    },
    "Tools": {
      "example_dice__roll_dice": {
        "IsEnabled": true,
        "AllChannels": false,
        "ChannelIds": [
          222222222222222222
        ],
        "RoleScope": 0,
        "RoleIds": [],
        "AllowInDirectMessage": false
      }
    }
  },
  "PresetSetting": {
    "Presets": [
      {
        "Id": "3f2b8c1e9a7d4e6f8b0c2d4e6f8a0b1c",
        "Name": "標準",
        "Description": "",
        "Prompt": "あなたは Discord サーバーで会話する親切なアシスタントです。簡潔に、分かりやすく答えてください。"
      },
      {
        "Id": "9c1d7e3a5b2f4c8d9e0a1b2c3d4e5f60",
        "Name": "猫",
        "Description": "語尾に「にゃ」を付ける",
        "Prompt": "あなたは猫です。語尾に「にゃ」を付けて答えてください。"
      }
    ],
    "DefaultPresetId": "3f2b8c1e9a7d4e6f8b0c2d4e6f8a0b1c",
    "ChannelPresets": {
      "222222222222222222": {
        "PresetId": "9c1d7e3a5b2f4c8d9e0a1b2c3d4e5f60",
        "Location": "テストサーバー#雑談"
      },
      "444444444444444444": {
        "PresetId": "plugin:example.dice:game_master",
        "Location": "テストサーバー#ゲーム"
      }
    }
  },
  "PluginSetting": {
    "Plugins": {
      "example.dice": {
        "IsEnabled": true,
        "ApprovedVersion": "1.0.0",
        "ApprovedCommand": ".venv\\Scripts\\python.exe",
        "ApprovedArgs": [
          "server.py"
        ],
        "Values": {
          "MAX_DICE": "20",
          "SHOW_EACH": "false"
        }
      },
      "example.weather": {
        "IsEnabled": false,
        "ApprovedVersion": "0.3.0",
        "ApprovedCommand": "node",
        "ApprovedArgs": [
          "index.js"
        ],
        "Values": {
          "CITY": "Tokyo",
          "API_KEY": "AQAAANCMnd8BFdERjHoAwE/Cl\u002BsBAAAA...(省略)"
        }
      }
    }
  }
}
```

### 1.4 項目

#### `WindowSetting`（`WindowSettingData`）

| 項目 | 内容 |
|---|---|
| `WindowPos` / `WindowSize` | ウィンドウの位置（`X`・`Y`）と大きさ（`Width`・`Height`） |
| `State` | ウィンドウの状態（WPF の `WindowState`）。`0` = Normal、`1` = Minimized、`2` = Maximized |
| `Theme` | テーマ（WPF-UI の `ApplicationTheme`）。`0` = Unknown、`1` = Dark、`2` = Light、`3` = HighContrast。設定画面で選べるのは Light と Dark |
| `IsPaneOpen` | ナビゲーションのペインを開いているか |

#### `Language`

表示言語。`"ja"`（既定）または `"en"`。

#### `BotSetting`（`BotSettingData`。仕様 3.4）

| 項目 | 既定値 | 内容 |
|---|---|---|
| `EncryptedDiscordToken` | `""` | DPAPI（`CurrentUser`、アプリ固有の追加エントロピー）で暗号化したトークンの Base64。空は未設定。平文は保存しない（仕様 3.5） |
| `OllamaUrl` | `"http://localhost:11434"` | Ollama の URL。正しくない値は画面で保存しない |
| `Model` | `""` | 使用モデル。`/model` でも変わる |
| `SystemPrompt` | （書き出さない） | 以前の設定項目。読み込んだときにプリセット「標準」に移し、null にする（null の間は書き出さない） |
| `HistoryMaxCount` | `20` | 会話履歴の保持件数（1〜100） |
| `LogRetentionDays` | `30` | ログの保持日数（1〜365） |
| `AutoStart` | `false` | アプリの起動時にボットを起動するか |
| `ToolCallLimit` | `5` | 1 回の応答でツールを呼べる回数（1〜20） |
| `ShowUsedTools` | `true` | 使用したツールを応答の末尾に表示するか |
| `CommandGuildIds` | `[]` | スラッシュコマンドを登録するサーバーの ID。変えるときは、新しいリストに差し替える（変更の通知のため） |

#### `PermissionSetting`（`PermissionSettingData`。仕様 7.5.1）

- `Commands`（キーはコマンド名。`/` は付けない）と `Tools`（キーは LLM に渡すツール名）に、利用者が変えた権限だけを保存する。ないものは既定値（`BuiltInPermissions.GetDefault`）を使う。「既定に戻す」で項目ごと消える。

| 項目 | 内容 |
|---|---|
| `IsEnabled` | 有効か |
| `AllChannels` / `ChannelIds` | すべてのチャンネルで使えるか。false のときは `ChannelIds` のチャンネルだけ（スレッドは親チャンネルで判定する） |
| `RoleScope` / `RoleIds` | ロールの範囲（`PermissionRoleScope`）。`0` = Everyone、`1` = AdministratorsOnly、`2` = SelectedRoles。`2` のときは `RoleIds` のいずれかを持つ人だけ |
| `AllowInDirectMessage` | DM で使えるか（ツールの判定だけで使う。コマンドは DM では使えないため、この値は見ない） |

#### `PresetSetting`（`PresetSettingData`。仕様 7.3）

| 項目 | 内容 |
|---|---|
| `Presets` | 利用者のプリセット（作成した順）。`Id` は `Guid` の 32 文字の 16 進数（`"N"` 形式）。プラグインのプリセットは保存しない |
| `DefaultPresetId` | 既定のプリセットの `Id`。見つからなければ、一覧の最初のプリセットを既定にする |
| `ChannelPresets` | チャンネル（スレッド）の ID → 割り当て。`PresetId` は利用者のプリセットの `Id`、またはプラグインのプリセットの `plugin:<プラグインの id>:<プロンプト名>`。`Location` は割り当てたときの表示用の場所。DM の割り当ては作らない |

#### `PluginSetting`（`PluginSettingData`。仕様 7.6.3）

- `Plugins` のキーはプラグインの `id`。一度でも有効にしたか、設定値を入れたプラグインの項目がある。

| 項目 | 内容 |
|---|---|
| `IsEnabled` | 有効か。無効にしても、確認した内容と設定値は残す |
| `ApprovedVersion` / `ApprovedCommand` / `ApprovedArgs` | 有効にしたときに確認したマニフェストの `version`・`command`・`args`。いまのマニフェストと違えば「確認が必要」になり、起動しない |
| `Values` | 設定値（キーは `settings` の `key`）。すべて文字列で、`number` は `.` を小数点にした数値、`boolean` は `"true"` / `"false"`、`secret` は DPAPI で暗号化した Base64。保存していない項目はマニフェストの既定値を使う |

## 2. ログ（`logs/yyyy-MM-dd.jsonl`）

### 2.1 形式

| 項目 | 内容 |
|---|---|
| 置き場所 | 実行ファイルのあるフォルダーの直下の `logs/`。ファイル名はローカル時刻の日付（`2026-11-27.jsonl`） |
| 文字コード | UTF-8（BOM なし） |
| 書き方 | JSON Lines（1 行に 1 件。インデントなし、行末は `\n`）。プロパティ名は camelCase |
| 列挙型 | 文字列で保存する（`JsonStringEnumConverter`）。`kind` は `Received` / `Response` / `Error` / `System` / `Tool`、`tool.caller` は `Llm` / `Command` |
| null の項目 | 書き出さない（`WhenWritingNull`） |
| 文字のエスケープ | 設定ファイルと同じ。日本語はそのまま、`"`・`<`・`>`・`&`・`+` などは `\u0022` のようにエスケープされる。改行は `\n` |
| 書き込むとき | 1 件ごとに末尾へ追記する（`_writeLock` で 1 件ずつ）。日時はロックの中で取得する |
| 読み込むとき | JSON として解釈できない行は読み飛ばす。ファイル名が `yyyy-MM-dd.jsonl` でないファイルは対象にしない |

### 2.2 項目（`BotLogEntry`）

| 項目 | 必ずある | 内容 |
|---|---|---|
| `timestamp` | ○ | ローカル時刻（UTC からのずれ付き。ISO 8601） |
| `kind` | ○ | 種別 |
| `message` | ○ | 本文（発言・応答の本文、システムやエラーのメッセージ。記録した時点の表示言語） |
| `location` | | 場所（`サーバー名#チャンネル名`、または `DM`）。受信・応答・ツールと、場所のあるエラー |
| `author` | | 発言した人・コマンドを実行した人の表示名。受信・ツール |
| `model` | | 使用したモデル名。応答 |
| `errorDetail` | | エラーの詳細。例外は `型の完全名: メッセージ`（内部例外は ` ---> ` に続けて同じ形）。プラグインの失敗・異常終了は、理由・終了コード・標準エラーの最後の出力を改行でつないだもの |
| `tool` | | ツールの実行の情報（`BotLogToolInfo`）。種別「ツール」だけ |

`tool` の項目は次のとおり（仕様 7.7）。

| 項目 | 内容 |
|---|---|
| `name` | ツール名（LLM に渡した名前。プラグインのものは `<id>__<ツール名>`） |
| `caller` | 呼び出し元（`Llm`：LLM から、`Command`：プラグインのコマンドから） |
| `arguments` | 引数の JSON を 1 行にした文字列（500 文字を超えると切り詰めて `…` を付ける。引数がなければ `{}`）。文字列として入るため、中の `"` は `\u0022` になる |
| `succeeded` | 成功したか（タイムアウトは失敗） |
| `durationMs` | 実行を始めてから結果を受け取るまでの時間（ミリ秒） |

### 2.3 例

ボットを起動し、いくつかの処理をして停止するまでの 1 日分のファイルの例。

1. 起動・接続・コマンドの登録・プラグインの起動
2. ツールを使った応答（チャンネル）
3. プラグインのコマンドの失敗
4. Ollama に接続できなかった発言（DM）
5. プラグインの異常終了と起動し直し
6. 停止

```jsonl
{"timestamp":"2026-11-27T10:15:00+09:00","kind":"System","message":"ボットを起動しています。"}
{"timestamp":"2026-11-27T10:15:02+09:00","kind":"System","message":"Discord に接続しました（MyChatBot）。"}
{"timestamp":"2026-11-27T10:15:03+09:00","kind":"System","message":"サーバー「テストサーバー」にスラッシュコマンドを登録しました（5 個）。"}
{"timestamp":"2026-11-27T10:15:03+09:00","kind":"System","message":"プラグイン「サイコロ」を起動しました（ツール 2 個・プロンプト 1 個）。"}
{"timestamp":"2026-11-27T10:15:10+09:00","kind":"Received","message":"今日は何曜日？","location":"テストサーバー#雑談","author":"たろう"}
{"timestamp":"2026-11-27T10:15:12+09:00","kind":"Tool","message":"ツール「get_current_time」を実行しました。","location":"テストサーバー#雑談","author":"たろう","tool":{"name":"get_current_time","caller":"Llm","arguments":"{}","succeeded":true,"durationMs":3}}
{"timestamp":"2026-11-27T10:15:14+09:00","kind":"Response","message":"今日は 2026年11月27日、金曜日ですにゃ。","location":"テストサーバー#雑談","model":"gemma4:12b"}
{"timestamp":"2026-11-27T10:15:20+09:00","kind":"Received","message":"/dice count:30","location":"テストサーバー#ゲーム","author":"はなこ"}
{"timestamp":"2026-11-27T10:15:21+09:00","kind":"Tool","message":"ツール「example_dice__roll_dice」の実行に失敗しました。","location":"テストサーバー#ゲーム","author":"はなこ","errorDetail":"DiscordLLMChatBot.Services.Plugins.PluginToolFailedException: Error executing tool roll_dice: サイコロの数は 1〜20 個にしてください。","tool":{"name":"example_dice__roll_dice","caller":"Command","arguments":"{\u0022count\u0022:30}","succeeded":false,"durationMs":41}}
{"timestamp":"2026-11-27T10:15:30+09:00","kind":"Received","message":"こんにちは","location":"DM","author":"じろう"}
{"timestamp":"2026-11-27T10:15:31+09:00","kind":"Error","message":"Ollama（http://localhost:11434/）に接続できませんでした。Ollama が起動しているか、URL が正しいか確認してください。","location":"DM","errorDetail":"OllamaLib.OllamaException: Ollama（http://localhost:11434/）に接続できませんでした。Ollama が起動しているか、URL が正しいか確認してください。 ---\u003E System.Net.Http.HttpRequestException: 対象のコンピューターによって拒否されたため、接続できませんでした。 (localhost:11434)"}
{"timestamp":"2026-11-27T10:15:40+09:00","kind":"Error","message":"プラグイン「サイコロ」が終了しました。","errorDetail":"プラグインのプロセスが終了しました。\n終了コード: 1\n標準エラーの最後の出力:\nTraceback (most recent call last):\nRuntimeError: boom"}
{"timestamp":"2026-11-27T10:15:40+09:00","kind":"System","message":"プラグイン「サイコロ」を起動し直します（1/3 回目）。"}
{"timestamp":"2026-11-27T10:15:50+09:00","kind":"System","message":"ボットを停止しました。"}
```

- 受信（`Received`）の本文は、加工した後の本文（ボットへのメンションを除き、ほかのユーザーへのメンションを `@表示名` にしたもの）。Ollama に送るときの `表示名: ` は付かない。
- スラッシュコマンドの受信の本文は、`/コマンド名 引数名:値 …` の形（`SlashCommandService.FormatCommandText`）。
- 応答（`Response`）の本文には、最後の応答の本文だけが入る。思考部分と、使用したツールの表示（`-# 使用したツール: …`）は入らない。
- 上限に達したため実行しなかったツールの呼び出し・渡していないツールの呼び出し・停止による中断は、ツールのログに記録しない。
- エラーのとき、Discord に返したエラーメッセージ（「Ollama に接続できませんでした。」など）は記録しない。記録するのは、例外のメッセージと詳細。
