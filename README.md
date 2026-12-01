# DiscordLLMChatBot

日本語 | [English](README.en.md)

ローカルで動かす LLM（[Ollama](https://ollama.com/)）を使って、Discord 上で会話するチャットボットです。Windows のデスクトップアプリ（WPF）がボットをホストし、アプリの画面から設定・起動・停止・ログの確認を行います。

```
Discord ユーザー ⇄ Discord ⇄ DiscordLLMChatBot（Windows アプリ） ⇄ Ollama
```

## 主な機能

- **会話**: サーバーのチャンネルでボットをメンションするか、ボットに DM を送ると、LLM の応答が返ります。会話の流れはチャンネル・DM ごとに覚えています。
- **スラッシュコマンド**: `/reset`（会話履歴の消去）・`/preset`（プリセットの切り替え）・`/model`（使用モデルの変更）・`/tools`（使えるツールの一覧）。
- **プリセット**: システムプロンプト（ボットの役割や口調）を名前を付けて管理し、チャンネルごとに切り替えられます。
- **ツール**: ツールに対応したモデルでは、ボットが必要に応じてツール（現在の日時の取得など）を使って応答します。使える人・チャンネルは権限で制限できます。
- **MCP プラグイン**: [MCP（Model Context Protocol）](https://modelcontextprotocol.io/) 方式のプラグインで、ツール・スラッシュコマンド・プリセットを追加できます。
- **GUI**: ボットの起動・停止、各種設定、ログの閲覧（日本語／英語、ライト／ダークテーマ）。Discord のトークンは DPAPI で暗号化して保存します。

## 動作環境

- Windows 10 / 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（ソースからビルドするため）
- [Ollama](https://ollama.com/)（同じ PC、または同じネットワーク内の PC で動いていること）
- Discord のボット（[Discord Developer Portal](https://discord.com/developers/applications) で作成し、**Message Content Intent** を有効にしたもの）

## 実行方法

### 1. ビルドして起動する

```powershell
# submodule（DiscordBotLib・OllamaLib・McpHostLib）も含めて取得する
git clone --recurse-submodules https://github.com/satoru634/DiscordLLMChatBot.git
cd DiscordLLMChatBot

# ビルドして起動する
dotnet build DiscordLLMChatBot.sln -c Release
.\DiscordLLMChatBot\bin\Release\net8.0-windows7.0\DiscordLLMChatBot.exe
```

> submodule の URL は SSH 形式（`git@github.com:...`）です。GitHub に SSH 鍵を登録していない場合は、先に `git config --global url."https://github.com/".insteadOf git@github.com:` を実行してから取得してください。

### 2. Ollama でモデルを取得する

```powershell
ollama pull gemma3:12b
```

ツールを使った応答を試す場合は、ツールに対応したモデル（設定画面の選択肢に「ツール対応」と表示されるもの）を使ってください。

### 3. 設定して起動する

1. アプリの左下の「設定」で、Discord ボットトークンを入力して「保存」を押し、Ollama の URL（既定は `http://localhost:11434`）と使用モデルを設定します。
2. 左のメニューの「ホーム」で「起動」を押します。状態が「稼働中」になれば準備完了です。
3. Discord で、ボットをメンションして話しかける（例: `@ボット名 こんにちは`）か、ボットに DM を送ります。

ボットの作成・サーバーへの招待の手順、スラッシュコマンドやプラグインの使い方は、[利用ガイド](doc/user_guide.md) を参照してください。

## ドキュメント

| ドキュメント | 内容 |
|---|---|
| [利用ガイド](doc/user_guide.md)（[英語版](doc/user_guide.en.md)） | 事前準備（ボットの作成・招待、Ollama）・初期設定・使い方・設定項目・ログ・トラブルシューティング |
| [プラグイン開発ガイド](doc/plugin_development.md)（[英語版](doc/plugin_development.en.md)） | MCP プラグインの作り方（マニフェスト・設定値・ツール・コマンド・プロンプト） |
| [サンプルのプラグイン](samples/plugins/README.md) | Python 版・C# 版のサンプルと入れ方 |
| [動作確認チェックリスト](doc/manual_test_checklist.md) | 実際の Discord・Ollama での動作確認の項目 |

## 注意事項

- ログ（実行ファイルのあるフォルダーの `logs/`）には、Discord ユーザーの発言内容がそのまま記録されます。他の人も使うサーバーにボットを置く場合は、ログを保存していることを利用者に伝えてください。
- プラグインは本体と同じ Windows ユーザーの権限で動きます。信頼できるプラグインだけを有効にしてください。

## ライセンス

[MIT License](LICENSE)
