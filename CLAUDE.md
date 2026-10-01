# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## プロジェクト概要

Ollama の API を利用して応答する、Discord 向けの基本的な LLM チャットボット。WPF-UI（`Wpf.Ui`）ベースのデスクトップ GUI アプリがボットをホストし、GUI から設定（Discord ボットトークン・Ollama の接続先・モデル等）の編集、ボットの起動・停止、動作ログの確認を行う。

```
Discord ユーザー ──(メッセージ)──▶ Discord ──▶ [DiscordBotLib] ──▶ [DiscordLLMChatBot] ──▶ [OllamaLib] ──▶ Ollama
                ◀──(返信)──────── Discord ◀── [DiscordBotLib] ◀── [DiscordLLMChatBot] ◀── [OllamaLib] ◀──
```

責務は次の 3 つに分ける。

| 構成要素 | 種別 | 責務 |
|---|---|---|
| `DiscordBotLib` | 別リポジトリ（Git submodule、作成済み・中身は未実装） | Discord 関連のクラスのみ（Discord.Net を利用した接続・メッセージ送受信等） |
| `OllamaLib` | 別リポジトリ（Git submodule、**未作成・今後追加**） | Ollama 関連のクラスのみ（Ollama REST API クライアント等） |
| `DiscordLLMChatBot`（本リポジトリのメインプロジェクト） | WPF アプリ | GUI（View・ViewModel・UI ヘルパー）と、2 つのライブラリをつなぐチャットボット本体の制御 |

本リポジトリは `ComfyUIToolsTemplate`（WPF-UI + DI + MVVM + 多言語化のテンプレート）から作成したもので、**現時点ではテンプレート直後の状態のまま**である。名前の置き換え（`ComfyUIToolsTemplate` → `DiscordLLMChatBot`）や、不要になった `ComfyUILibs` submodule の削除は未実施で、実装ロードマップのフェーズ 0 で行う（@.claude/implementation_status.md を参照）。

## 詳細ドキュメント

タスク開始前に、関連するドキュメントを確認すること。

- 実装状況・ロードマップ: @.claude/implementation_status.md
- 技術スタック・アーキテクチャ: @.claude/tech_stack.md
- ディレクトリ構成: @.claude/directory_structure.md

## ビルド・テスト

```powershell
# アプリのビルド（ソリューション経由。submodule のライブラリ・テストも含む）
dotnet build DiscordLLMChatBot.sln

# ユニットテスト実行（xUnit）
dotnet test DiscordLLMChatBot.sln
# 単一テストのみ実行する場合
dotnet test DiscordLLMChatBot.sln --filter "FullyQualifiedName~LocalizationManagerTests"
```

※ フェーズ 0（リネーム）が完了するまでは、ソリューション名は `ComfyUIToolsTemplate.sln` のまま。また `.sln` に `ComfyUILibs` のプロジェクトが残っているため、submodule を削除するまではソリューション単位のビルドは失敗する（MSB3202）。それまでは `dotnet build ComfyUIToolsTemplateTests/ComfyUIToolsTemplateTests.csproj` のように csproj を直接指定してビルドする（コードはすでに `ComfyUILibs` に依存していない）。

環境によっては `dotnet test` が xunit.v3 のテストを検出できないことがある（既知の環境依存事象）。その場合は該当テストプロジェクトの `bin/**/net8.0-windows7.0/<プロジェクト名>.exe` を直接実行する（xunit.v3 の in-process ランナー）ことでテスト結果を確認できる。

## 開発ルール

- ファイルの変更や追加を行う前に、作業ブランチを切ること。
- クラスを追加・変更したら、対応するユニットテストを追加すること（テストフレームワーク: xUnit、配置先: `DiscordLLMChatBotTests/<同じ名前空間>/`）。
- ユニットテストがパスするまで次の実装に進まないこと。
- 指示があるまでコミットしないこと。
- ファイルやディレクトリ構成を変更した場合は、CLAUDE.md および `.claude` 配下に記載の該当箇所も変更する。
- プルリクマージ後は、作業ブランチをローカル・リモート共に削除し、master ブランチを最新にする。
- `DiscordBotLib` / `OllamaLib` は別リポジトリのため、変更する場合は各 submodule のリポジトリ側でブランチを切り、コミット・プルリクを行う。そのうえで本リポジトリ側の submodule 参照を更新する。各ライブラリ固有のルールは、それぞれの `CLAUDE.md`（作成後）に従う。

## コーディング規約

- 非同期メソッドは必ず `async`/`await` を使用（`Task.Result` / `.Wait()` 禁止）
- nullable 有効化済み（`#nullable enable`、`ImplicitUsings` 有効）
- 各ライブラリは独自の例外型（例: `DiscordBotException` / `OllamaException`）を定義して外部に公開し、アプリ側はそれを捕捉してログ出力・UI 通知を行う
- 配置先の原則
  - Discord API（Discord.Net）を直接扱うコードは `DiscordBotLib` に置く
  - Ollama API を直接呼び出すコードは `OllamaLib` に置く
  - GUI 固有の実装（View・ViewModel・UI ヘルパー）と、両ライブラリを組み合わせるチャットボットの制御ロジックは本リポジトリに置く
  - `DiscordBotLib` と `OllamaLib` は互いに参照しない（両者をつなぐのは本リポジトリの役目）
- Discord ボットトークン等の秘密情報をソースコード・リポジトリに含めない（設定ファイル `DiscordLLMChatBot_setting.json` は実行ディレクトリに出力され、Git 管理外）

## 外部 API 概要

### Discord（`DiscordBotLib` 経由で利用）

- ライブラリ: [Discord.Net](https://github.com/discord-net/Discord.Net)（`DiscordSocketClient` による Gateway 接続）
- メッセージ本文を読むため、Discord Developer Portal で **Message Content Intent** を有効化し、`GatewayIntents.MessageContent` を指定する必要がある
- 1 メッセージあたりの文字数上限は 2000 文字のため、長い応答は分割して送信する

### Ollama（`OllamaLib` 経由で利用）

既定の接続先は `http://localhost:11434`。

- `POST /api/chat` — 会話履歴（`messages`: `system` / `user` / `assistant`）を送信して応答を取得する（`stream` 指定でストリーミング応答（NDJSON）にも対応）
- `GET /api/tags` — ローカルにあるモデル一覧を取得する（設定画面でのモデル選択に利用）
- `GET /api/version` — 接続確認に利用する
