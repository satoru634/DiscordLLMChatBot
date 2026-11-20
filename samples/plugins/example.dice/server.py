"""サンプルのプラグイン「サイコロ」（Python 版）。

MCP の Python SDK（mcp 2.x の MCPServer）で書いた、標準入出力で通信する MCP サーバー。
DiscordLLMChatBot の plugins フォルダーに置き、「プラグイン」画面で有効にして使う。

- ツール: roll_dice（サイコロを振る）・flip_coin（コインを投げる）
- プロンプト: game_master（引数なし。プリセット「サイコロ: game_master」になる）
- 設定（plugin.json の settings）: 環境変数 MAX_DICE・DEFAULT_SIDES・SHOW_EACH で受け取る
"""

import os
import random
import sys
from typing import Annotated

from mcp.server import MCPServer
from mcp.server.mcpserver.exceptions import ToolError
from pydantic import Field

# 標準出力は MCP の通信に使うため、ログや print の出力先は標準エラーにする。
# 本体は標準エラーを UTF-8 として読む（異常終了したときの詳細に、最後の 10 行が記録される）。
sys.stderr.reconfigure(encoding="utf-8")


def _get_int_setting(name: str, default: int) -> int:
    """数値の設定を環境変数から読む（値がない・整数でない場合は既定値）。"""
    value = os.environ.get(name, "")
    try:
        return int(float(value))
    except ValueError:
        return default


def _get_bool_setting(name: str, default: bool) -> bool:
    """真偽値の設定を環境変数から読む（本体は true / false の文字列で渡す）。"""
    value = os.environ.get(name, "").strip().lower()
    if value == "":
        return default
    return value == "true"


# 設定は起動するときに環境変数で渡される（変更は、プラグインを起動し直したときに反映される）
MAX_DICE = max(1, _get_int_setting("MAX_DICE", 10))
DEFAULT_SIDES = _get_int_setting("DEFAULT_SIDES", 6)
SHOW_EACH = _get_bool_setting("SHOW_EACH", True)

mcp = MCPServer("example.dice")


@mcp.tool()
def roll_dice(
    count: Annotated[int, Field(description="振るサイコロの数（1 以上）")] = 1,
    sides: Annotated[int, Field(description="サイコロの面の数（2 以上。0 の場合は設定の既定の面の数）")] = 0,
) -> str:
    """サイコロを振って、出た目と合計を返します。サイコロやダイスを振るように頼まれたとき、ランダムな数が必要なときに使います。"""
    # 関数の説明（docstring）がツールの説明に、引数の型と Field の説明が JSON Schema（inputSchema）になる。
    # 説明は LLM がツールを選ぶ手がかりになり、スラッシュコマンドの引数の説明にも使われる。
    # 省略できる引数には既定値を付ける（int | None にすると JSON Schema が anyOf になり、スラッシュコマンドにできない）。
    if sides == 0:
        sides = DEFAULT_SIDES
    if count < 1 or count > MAX_DICE:
        # ToolError を投げると、失敗（isError）の結果として返る。本文は LLM（またはコマンドの返信）に渡る。
        raise ToolError(f"サイコロの数は 1〜{MAX_DICE} 個にしてください。")
    if sides < 2 or sides > 1000:
        raise ToolError("面の数は 2〜1000 にしてください。")

    rolls = [random.randint(1, sides) for _ in range(count)]
    result = f"{count}d{sides} の合計: {sum(rolls)}"
    if SHOW_EACH and count > 1:
        result += "（出た目: " + ", ".join(str(r) for r in rolls) + "）"
    print(f"roll_dice: {count}d{sides} -> {rolls}", file=sys.stderr)
    return result


@mcp.tool()
def flip_coin() -> str:
    """コインを投げて、表か裏かを返します。"""
    return random.choice(["表", "裏"])


@mcp.prompt()
def game_master() -> str:
    """テーブルトーク RPG のゲームマスターとして振る舞う。"""
    # 引数のないプロンプトは、本体の読み取り専用のプリセット（システムプロンプト）になる
    return (
        "あなたはテーブルトーク RPG のゲームマスターです。"
        "プレイヤーの行動に応じて、情景を短く生き生きと描写してください。"
        "行動の成否を決めるときは、ツール roll_dice でサイコロを振り、出た目を示してから結果を語ってください。"
    )


if __name__ == "__main__":
    mcp.run()  # 既定で標準入出力（stdio）で通信する
