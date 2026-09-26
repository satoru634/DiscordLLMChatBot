# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## プロジェクト概要

ComfyUI と通信する WPF-UI (`Wpf.Ui`) ベースのデスクトップ GUI アプリを新規に作る際の土台となるテンプレートリポジトリ。

ComfyUI との通信・ワークフロー制御などのビジネスロジックは共通ライブラリ `ComfyUILibs`（別リポジトリ、Git submodule）に切り出し、本リポジトリ側は GUI（View・ViewModel・UI ヘルパー）に専念する構成方針を採る。WPF-UI + DI（.NET Generic Host）+ MVVM（CommunityToolkit.Mvvm）+ 多言語化（`LocalizationManager` + `.resx`）の一式をあらかじめ用意済み。

新規プロジェクトを始める場合は、このリポジトリを GitHub の `Use this template` から複製したうえで、`ComfyUIToolsTemplate` という名前（ソリューション名・csproj・フォルダ名・namespace・設定ファイル名）を新プロジェクト名に置き換えること。

## 詳細ドキュメント

タスク開始前に、関連するドキュメントを確認すること。

- 実装状況: @.claude/implementation_status.md
- 技術スタック: @.claude/tech_stack.md
- ディレクトリ構成: @.claude/directory_structure.md

## ビルド・テスト

```powershell
# アプリのビルド（ComfyUIToolsTemplate.sln 経由。ComfyUILibs / ComfyUILibsTests も含む）
dotnet build ComfyUIToolsTemplate.sln

# ユニットテスト実行（xUnit、ComfyUILibsTests / ComfyUIToolsTemplateTests）
dotnet test ComfyUIToolsTemplate.sln
# 単一テストのみ実行する場合
dotnet test ComfyUIToolsTemplate.sln --filter "FullyQualifiedName~LocalizationManagerTests"
```

環境によっては `dotnet test` が xunit.v3 のテストを検出できないことがある（`ComfyUILibsTests` でも同様の事象が起きる既知の環境依存事象）。その場合は該当テストプロジェクトの `bin/**/net8.0-windows7.0/<プロジェクト名>.exe` を直接実行する（xunit.v3 の in-process ランナー）ことでテスト結果を確認できる。

## 開発ルール

- ファイルの変更や追加を行う前に、作業ブランチを切ること。
- クラスを追加・変更したら、対応するユニットテストを追加すること（テストフレームワーク: xUnit、配置先: `ComfyUIToolsTemplateTests/<同じ名前空間>/`）。
- ユニットテストがパスするまで次の実装に進まないこと。
- 指示があるまでコミットしないこと。
- ファイルやディレクトリ構成を変更した場合は、CLAUDE.md および `.claude` 配下に記載の該当箇所も変更する。
- プルリクマージ後は、作業ブランチをローカル・リモート共に削除し、master ブランチを最新にする。

## コーディング規約

- 非同期メソッドは必ず `async`/`await` を使用（`Task.Result` / `.Wait()` 禁止）
- nullable 有効化済み（`#nullable enable`、`ImplicitUsings` 有効）
- `ComfyUILibs` 由来の例外は `ComfyUIException` 系の独自例外として扱う
- GUI 固有の実装（View・ViewModel・UI ヘルパー）は本リポジトリに置き、ComfyUI API を直接呼び出すロジックは `ComfyUILibs` 側に置く

## ComfyUI API 概要

`ComfyUILibs.Services.ComfyUIClient` 経由で以下を利用する（直接呼び出しは禁止、DI 経由で利用すること）。用途固有の処理（特定ワークフローの実行ランナー等）を追加する場合も `ComfyUILibs` 側に実装する。

- `POST /prompt` — ワークフロー送信、`prompt_id` 取得
- `GET /history/{prompt_id}` — 実行結果取得
- `POST /upload/image` — 画像アップロード
- `ws://host/ws?clientId={uuid}` — 実行進捗の WebSocket 監視
