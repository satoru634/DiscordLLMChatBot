# サンプルのプラグイン

DiscordLLMChatBot の MCP プラグインのサンプルです。プラグインの作り方は、[プラグイン開発ガイド](../../doc/plugin_development.md) を参照してください。

| フォルダー | 名前 | 言語・SDK | 追加するもの |
|---|---|---|---|
| [`example.dice`](example.dice/) | サイコロ | Python 3.10 以降（`mcp` 2.x） | ツール `roll_dice`・`flip_coin`、コマンド `/dice`・`/coin`、プリセット「サイコロ: game_master」 |
| [`example.notes`](example.notes/) | メモ帳 | C#・.NET 8（`ModelContextProtocol` 2.3.1） | ツール `add_note`・`list_notes`・`delete_note`、コマンド `/note-add`・`/note-list`・`/note-delete`、プリセット「メモ帳: secretary」 |

## 入れ方

### サイコロ（Python 版）

```powershell
# example.dice フォルダーを、アプリの plugins フォルダーにコピーしてから
cd <アプリのフォルダー>\plugins\example.dice
python -m venv .venv
.venv\Scripts\python.exe -m pip install -r requirements.txt
```

### メモ帳（C# 版）

```powershell
# リポジトリのフォルダーで
dotnet publish samples\plugins\example.notes -c Release -o <アプリのフォルダー>\plugins\example.notes
```

どちらも、アプリの「プラグイン」画面で「再読み込み」→「有効にする」を押し、ボットを起動してから、「ツールとコマンド」画面でツール・コマンドを有効にすると使えます（詳しくは [利用ガイド](../../doc/user_guide.md) の「5.9 プラグインを使う」）。
