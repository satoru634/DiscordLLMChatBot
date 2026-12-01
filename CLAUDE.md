# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## プロジェクト概要

Ollama の API を利用して応答する、Discord 向けの基本的な LLM チャットボット。WPF-UI（`Wpf.Ui`）ベースのデスクトップ GUI アプリがボットをホストし、GUI から設定（Discord ボットトークン・Ollama の接続先・モデル等）の編集、ボットの起動・停止、動作ログの確認を行う。機能の詳細は仕様書（@.claude/specification.md）に定める。

```
Discord ユーザー ──(メッセージ)──▶ Discord ──▶ [DiscordBotLib] ──▶ [DiscordLLMChatBot] ──▶ [OllamaLib] ──▶ Ollama
                ◀──(返信)──────── Discord ◀── [DiscordBotLib] ◀── [DiscordLLMChatBot] ◀── [OllamaLib] ◀──
```

責務は次の 3 つに分ける。

| 構成要素 | 種別 | 責務 |
|---|---|---|
| `DiscordBotLib` | 別リポジトリ（Git submodule、フェーズ 1 で実装済み） | Discord 関連のクラスのみ（Discord.Net を利用した接続・メッセージ送受信等） |
| `OllamaLib` | 別リポジトリ（Git submodule、フェーズ 2 で実装済み） | Ollama 関連のクラスのみ（Ollama REST API クライアント等） |
| `DiscordLLMChatBot`（本リポジトリのメインプロジェクト） | WPF アプリ | GUI（View・ViewModel・UI ヘルパー）と、各ライブラリをつなぐチャットボット本体の制御 |
| `McpHostLib` | 別リポジトリ（Git submodule、フェーズ 9 で追加） | MCP 方式のプラグインの管理と MCP クライアント（仕様 7.6・7.8）。MCP の C# SDK（`ModelContextProtocol.Core`）を利用 |

本リポジトリは `ComfyUIToolsTemplate`（WPF-UI + DI + MVVM + 多言語化のテンプレート）から作成したもので、基盤整理（フェーズ 0: `ComfyUILibs` submodule の削除と必要クラスの移植、`DiscordLLMChatBot` へのリネーム）は完了済み。Discord 関連の機能は `DiscordBotLib`（フェーズ 1）、Ollama 関連の機能は `OllamaLib`（フェーズ 2）、チャットボット本体はアプリ側（フェーズ 3）に実装済み。画面（フェーズ 4）も、ボット制御画面・ログ画面・設定画面を実装済みで、テンプレート由来のサンプル画面は残っていない。利用者向けドキュメント（`doc/`）の作成と、実際の Discord・Ollama での動作確認（フェーズ 5）も完了しており、計画していた作業はすべて終えている（@.claude/implementation_status.md を参照）。続けて、仕様書 7 章の拡張機能（スラッシュコマンド・システムプロンプトのプリセット・LLM が使えるツール・MCP 方式のプラグイン）をフェーズ 6〜9 で実装し、フェーズ 10 で仕上げ（プラグイン開発者向けのドキュメントとサンプル、動作確認）を行った。拡張機能についても、計画していた作業はすべて終えている。

## 詳細ドキュメント

タスク開始前に、関連するドキュメントを確認すること。

- 仕様書（機能仕様。実装・テストはこれに従う）: @.claude/specification.md
- 実装状況・ロードマップ: @.claude/implementation_status.md
- 技術スタック・アーキテクチャ: @.claude/tech_stack.md
- ディレクトリ構成: @.claude/directory_structure.md
- クラス概要（submodule を含む全クラスの処理概要）: `.claude/class_overview.md`
- クラス関係図（Mermaid。領域ごとの依存関係）: `.claude/class_diagram.md`
- シーケンス図（Mermaid。発言から返信まで・スラッシュコマンド・ボットの起動と停止・プラグイン・コマンドの登録し直しの処理の流れ）: `.claude/sequence_diagram.md`
- 状態遷移図（Mermaid。ボットの接続状態・プラグインの動作の状態・プラグインの有効化・秘密の値・コマンドの登録し直し）: `.claude/state_diagram.md`
- スレッドとイベントの一覧（処理が動くスレッド・イベントの発生元と受け取る側・ロック・中断）: `.claude/threads_and_events.md`
- 設定ファイルとログの JSON の例（形式・項目・例）: `.claude/json_examples.md`

クラス概要・クラス関係図・シーケンス図・状態遷移図・スレッドとイベントの一覧・JSON の例は分量が多いため、常には読み込まない（`@` を付けていない）。クラスの役割や依存関係、処理の順序やスレッドの切り離し、状態の移り変わり、設定ファイルやログの形を調べるときに読むこと。

利用者向けのドキュメントは `doc/` にある（`doc/user_guide.md`: 利用ガイド、`doc/user_guide.en.md`: 利用ガイドの英語版、`doc/manual_test_checklist.md`: 実環境での動作確認チェックリスト、`doc/plugin_development.md`: プラグイン開発ガイド、`doc/plugin_development.en.md`: プラグイン開発ガイドの英語版）。機能や画面を変更した場合は、これらも合わせて更新すること（利用ガイド・プラグイン開発ガイドは日本語版・英語版の両方。英語版の画面の名前・文言は `Strings.en.resx` の表示に合わせる）。リポジトリ直下の `README.md`（日本語）・`README.en.md`（英語）には概要と簡単な実行方法だけを書き、詳しい内容は `doc/` に置く。主な機能・動作環境・実行方法が変わった場合は、両方の README を更新すること。プラグインの仕様（マニフェスト・ツール・コマンド・プロンプトの扱い、起動と停止）を変更した場合は、プラグイン開発ガイド（日本語版・英語版）とサンプルのプラグイン（`samples/plugins/`）も見直すこと。

## ビルド・テスト

```powershell
# アプリのビルド（ソリューション経由。submodule のライブラリ・テストも含む）
dotnet build DiscordLLMChatBot.sln

# ユニットテスト実行（xUnit）
dotnet test DiscordLLMChatBot.sln
# 単一テストのみ実行する場合
dotnet test DiscordLLMChatBot.sln --filter "FullyQualifiedName~LocalizationManagerTests"
```

環境によっては `dotnet test` が xunit.v3 のテストを検出できないことがある（既知の環境依存事象）。その場合は各テストプロジェクトの exe を直接実行する（xunit.v3 の in-process ランナー）ことでテスト結果を確認できる。

- アプリ: `DiscordLLMChatBotTests/bin/Debug/net8.0-windows7.0/DiscordLLMChatBotTests.exe`
- DiscordBotLib: `DiscordBotLib/DiscordBotLibTests/bin/Debug/net8.0/DiscordBotLibTests.exe`
- OllamaLib: `OllamaLib/OllamaLibTests/bin/Debug/net8.0/OllamaLibTests.exe`
- McpHostLib: `McpHostLib/McpHostLibTests/bin/Debug/net8.0/McpHostLibTests.exe`

## 開発ルール

- ファイルの変更や追加を行う前に、作業ブランチを切ること。
- クラスを追加・変更したら、対応するユニットテストを追加すること（テストフレームワーク: xUnit、配置先: `DiscordLLMChatBotTests/<同じ名前空間>/`）。
- ユニットテストがパスするまで次の実装に進まないこと。
- 指示があるまでコミットしないこと。
- ファイルやディレクトリ構成を変更した場合は、CLAUDE.md および `.claude` 配下に記載の該当箇所も変更する。
- クラスを追加・削除した場合や、クラスの役割・依存関係を変えた場合は、`.claude/class_overview.md` と `.claude/class_diagram.md` も更新する（submodule のクラスも含む）。処理の流れ（呼び出しの順序・待つかどうか・スレッドの切り離し）を変えた場合は、`.claude/sequence_diagram.md` も更新する。状態やその遷移の条件を変えた場合は、`.claude/state_diagram.md` も更新する。イベント・スレッドの切り離し・ロックを追加・変更した場合は、`.claude/threads_and_events.md` も更新する。設定ファイル・ログの項目を追加・変更した場合は、`.claude/json_examples.md` も更新する。
- 仕様を変更・追加する場合は、実装より先に `.claude/specification.md` を更新する。
- プルリクマージ後は、作業ブランチをローカル・リモート共に削除し、master ブランチを最新にする。
- `DiscordBotLib` / `OllamaLib` / `McpHostLib` は別リポジトリのため、変更する場合は各 submodule のリポジトリ側でブランチを切り、コミット・プルリクを行う。そのうえで本リポジトリ側の submodule 参照を更新する。各ライブラリ固有のルールは、それぞれの `CLAUDE.md`（作成後）に従う。

## コーディング規約

- 非同期メソッドは必ず `async`/`await` を使用（`Task.Result` / `.Wait()` 禁止）
- nullable 有効化済み（`#nullable enable`、`ImplicitUsings` 有効）
- 各ライブラリは独自の例外型（例: `DiscordBotException` / `OllamaException`）を定義して外部に公開し、アプリ側はそれを捕捉してログ出力・UI 通知を行う
- 配置先の原則
  - Discord API（Discord.Net）を直接扱うコードは `DiscordBotLib` に置く
  - Ollama API を直接呼び出すコードは `OllamaLib` に置く
  - GUI 固有の実装（View・ViewModel・UI ヘルパー）と、各ライブラリを組み合わせるチャットボットの制御ロジックは本リポジトリに置く
  - MCP 方式のプラグイン（マニフェスト・プロセスの管理・MCP クライアント）のコードは `McpHostLib` に置く
  - `DiscordBotLib`・`OllamaLib`・`McpHostLib` は互いに参照しない（それらをつなぐのは本リポジトリの役目）
- Discord ボットトークン等の秘密情報をソースコード・リポジトリに含めない（設定ファイル `DiscordLLMChatBot_setting.json` は実行ディレクトリに出力され、Git 管理外）。トークンは DPAPI で暗号化して保存し、平文でログ等に出力しない

## 外部 API 概要

### Discord（`DiscordBotLib` 経由で利用）

- ライブラリ: [Discord.Net](https://github.com/discord-net/Discord.Net)（`DiscordSocketClient` による Gateway 接続）
- メッセージ本文を読むため、Discord Developer Portal で **Message Content Intent** を有効化し、`GatewayIntents.MessageContent` を指定する必要がある
- 1 メッセージあたりの文字数上限は 2000 文字のため、長い応答は分割して送信する

### Ollama（`OllamaLib` 経由で利用）

既定の接続先は `http://localhost:11434`。

- `POST /api/chat` — 会話履歴（`messages`: `system` / `user` / `assistant`）を送信して応答を取得する。本アプリでは `stream: false` で使い、`think` パラメーターは送らない（仕様 2.6）
- `GET /api/tags` — ローカルにあるモデル一覧を取得する（設定画面でのモデル選択に利用）
- `POST /api/show` — モデルの機能（`capabilities`。ツールに対応しているか）を取得する（仕様 7.4.2）。ツール付きの問い合わせは `POST /api/chat` に `tools` を付けて行う（仕様 7.4.1）
- `GET /api/version` — 接続確認（将来の拡張で利用予定）
