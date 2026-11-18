using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using DiscordBotLib.Models;

namespace DiscordLLMChatBot.Services.Plugins
{
    /// <summary>
    /// プラグインのツールの引数の型（JSON Schema）と、スラッシュコマンドの引数との変換（仕様 7.2.3）。
    /// </summary>
    public static class PluginCommandOptions
    {
        /// <summary>引数の最大数（Discord の上限）。</summary>
        public const int MaxOptions = 25;

        /// <summary>選択肢の最大数（Discord の上限）。</summary>
        public const int MaxChoices = 25;

        /// <summary>説明・選択肢の最大の長さ（Discord の上限）。</summary>
        public const int MaxTextLength = 100;

        /// <summary>引数の名前の決まり（英小文字・数字・<c>-</c>・<c>_</c> の 1〜32 文字）。</summary>
        private static readonly Regex OptionNamePattern = new Regex("^[a-z0-9_-]{1,32}$", RegexOptions.CultureInvariant);

        /// <summary>
        /// ツールの引数の型から、コマンドの引数を作る。変換できない場合は false を返す（仕様 7.2.3）。
        /// </summary>
        /// <param name="inputSchema">ツールの引数の型（<c>inputSchema</c>）</param>
        /// <param name="options">コマンドの引数（必須のものが先。それぞれの中では書いた順）</param>
        public static bool TryConvert(JsonElement inputSchema, out IReadOnlyList<SlashCommandOptionDefinition> options)
        {
            options = Array.Empty<SlashCommandOptionDefinition>();
            if (inputSchema.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            {
                return true;
            }

            if (inputSchema.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!inputSchema.TryGetProperty("properties", out JsonElement properties) || properties.ValueKind == JsonValueKind.Null)
            {
                return true;
            }

            if (properties.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            HashSet<string> required = new HashSet<string>(StringComparer.Ordinal);
            if (inputSchema.TryGetProperty("required", out JsonElement requiredElement) && requiredElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in requiredElement.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        required.Add(item.GetString()!);
                    }
                }
            }

            List<SlashCommandOptionDefinition> result = new List<SlashCommandOptionDefinition>();
            foreach (JsonProperty property in properties.EnumerateObject())
            {
                if (!TryConvertProperty(property, required.Contains(property.Name), out SlashCommandOptionDefinition? option))
                {
                    return false;
                }

                result.Add(option);
                if (result.Count > MaxOptions)
                {
                    return false;
                }
            }

            // Discord の決まりに合わせて、必須の引数を先に並べる（OrderBy は安定なので、それぞれの中では書いた順のまま）
            options = result.OrderBy(o => o.IsRequired ? 0 : 1).ToArray();
            return true;
        }

        /// <summary>
        /// 実行されたコマンドの引数（引数名 → 値）から、ツールに渡す引数の JSON のオブジェクトを作る。省略された引数は含めない。
        /// </summary>
        /// <param name="values">コマンドの引数（文字列は <see cref="string"/>、整数は <see cref="long"/>、数値は <see cref="double"/>、真偽値は <see cref="bool"/>）</param>
        public static JsonElement BuildArguments(IReadOnlyDictionary<string, object?> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            using MemoryStream stream = new MemoryStream();
            // 日本語などをエスケープせずに書く（プラグインに渡す JSON・ログを読みやすくするため）
            using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, object?> pair in values)
                {
                    switch (pair.Value)
                    {
                        case null:
                            break;
                        case string s:
                            writer.WriteString(pair.Key, s);
                            break;
                        case bool b:
                            writer.WriteBoolean(pair.Key, b);
                            break;
                        case long l:
                            writer.WriteNumber(pair.Key, l);
                            break;
                        case int i:
                            writer.WriteNumber(pair.Key, i);
                            break;
                        case double d:
                            writer.WriteNumber(pair.Key, d);
                            break;
                        default:
                            writer.WriteString(pair.Key, Convert.ToString(pair.Value, System.Globalization.CultureInfo.InvariantCulture));
                            break;
                    }
                }

                writer.WriteEndObject();
            }

            using JsonDocument document = JsonDocument.Parse(stream.ToArray());
            return document.RootElement.Clone();
        }

        /// <summary>
        /// 文字列を最大の長さに切り詰める（サロゲートペアの途中では切らない）。
        /// </summary>
        public static string Truncate(string text, int maxLength)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (text.Length <= maxLength)
            {
                return text;
            }

            int length = maxLength;
            if (length > 0 && char.IsHighSurrogate(text[length - 1]))
            {
                length--;
            }

            return text[..length];
        }

        private static bool TryConvertProperty(JsonProperty property, bool isRequired, out SlashCommandOptionDefinition option)
        {
            option = null!;
            JsonElement schema = property.Value;
            if (!OptionNamePattern.IsMatch(property.Name) || schema.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!schema.TryGetProperty("type", out JsonElement typeElement) || !TryGetType(typeElement, out SlashCommandOptionType type))
            {
                return false;
            }

            string description = schema.TryGetProperty("description", out JsonElement descriptionElement)
                && descriptionElement.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(descriptionElement.GetString())
                    ? Truncate(descriptionElement.GetString()!.Trim(), MaxTextLength)
                    : property.Name;

            IReadOnlyList<SlashCommandChoice>? choices = null;
            if (type != SlashCommandOptionType.Boolean && schema.TryGetProperty("enum", out JsonElement enumElement) && enumElement.ValueKind != JsonValueKind.Null)
            {
                if (!TryGetChoices(enumElement, type, out choices))
                {
                    return false;
                }
            }

            option = new SlashCommandOptionDefinition(property.Name, description, type, isRequired, choices);
            return true;
        }

        /// <summary>
        /// <c>type</c> を引数の型にする。null を含む配列（<c>["string", "null"]</c> など）は、null 以外の 1 つの型として扱う。
        /// </summary>
        private static bool TryGetType(JsonElement typeElement, out SlashCommandOptionType type)
        {
            type = default;
            string? name = null;
            if (typeElement.ValueKind == JsonValueKind.String)
            {
                name = typeElement.GetString();
            }
            else if (typeElement.ValueKind == JsonValueKind.Array)
            {
                string[] names = typeElement.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String && e.GetString() != "null")
                    .Select(e => e.GetString()!)
                    .ToArray();
                if (names.Length == 1)
                {
                    name = names[0];
                }
            }

            switch (name)
            {
                case "string":
                    type = SlashCommandOptionType.String;
                    return true;
                case "integer":
                    type = SlashCommandOptionType.Integer;
                    return true;
                case "number":
                    type = SlashCommandOptionType.Number;
                    return true;
                case "boolean":
                    type = SlashCommandOptionType.Boolean;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 列挙（<c>enum</c>）を選択肢にする。値が型に合わない・数が多すぎる・長さが合わない場合は false を返す。
        /// </summary>
        private static bool TryGetChoices(JsonElement enumElement, SlashCommandOptionType type, out IReadOnlyList<SlashCommandChoice>? choices)
        {
            choices = null;
            if (enumElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            List<SlashCommandChoice> result = new List<SlashCommandChoice>();
            foreach (JsonElement item in enumElement.EnumerateArray())
            {
                string? value = type switch
                {
                    SlashCommandOptionType.String when item.ValueKind == JsonValueKind.String => item.GetString(),
                    SlashCommandOptionType.Integer when item.ValueKind == JsonValueKind.Number && item.TryGetInt64(out _) => item.GetRawText(),
                    SlashCommandOptionType.Number when item.ValueKind == JsonValueKind.Number => item.GetRawText(),
                    _ => null,
                };
                if (value == null || value.Length is 0 or > MaxTextLength)
                {
                    return false;
                }

                result.Add(new SlashCommandChoice(value, value));
            }

            if (result.Count is 0 or > MaxChoices)
            {
                return false;
            }

            choices = result;
            return true;
        }
    }
}
