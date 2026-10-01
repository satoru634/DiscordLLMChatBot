using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace ComfyUIToolsTemplate.Common
{
    /// <summary>
    /// JSON ファイル・文字列の読み書きを行うユーティリティ。
    /// 日本語などの非 ASCII 文字をエスケープせず、インデント付きで出力する。
    /// （ComfyUILibs.Common.JsonLoader から移植）
    /// </summary>
    public class JsonLoader
    {
        /// <summary>
        /// 指定されたパスから JSON データを読み込み、指定された型にデシリアライズする。
        /// </summary>
        /// <typeparam name="T">デシリアライズ先の型</typeparam>
        /// <param name="inputPath">入力パス</param>
        /// <returns>デシリアライズ結果。JSON が null の場合は新しいインスタンス</returns>
        static public T ReadJson<T>(string inputPath) where T : new()
        {
            string json = "";
            using (StreamReader sr = new StreamReader(inputPath))
            {
                json = sr.ReadToEnd();
            }

            return DeserializeJson<T>(json);
        }

        /// <summary>
        /// 指定されたストリームから JSON データを読み込み、指定された型にデシリアライズする。
        /// </summary>
        /// <typeparam name="T">デシリアライズ先の型</typeparam>
        /// <param name="inputStream">入力ストリーム（読み込み後に破棄される）</param>
        /// <returns>デシリアライズ結果。JSON が null の場合は新しいインスタンス</returns>
        static public T ReadJson<T>(Stream inputStream) where T : new()
        {
            string json = "";
            using (StreamReader sr = new StreamReader(inputStream))
            {
                json = sr.ReadToEnd();
            }

            return DeserializeJson<T>(json);
        }

        /// <summary>
        /// 指定された JSON 文字列をデシリアライズして、指定された型のオブジェクトを返す。
        /// </summary>
        /// <typeparam name="T">デシリアライズ先の型</typeparam>
        /// <param name="json">JSON 文字列</param>
        /// <returns>デシリアライズ結果。入力または結果が null の場合は新しいインスタンス</returns>
        static public T DeserializeJson<T>(string? json) where T : new()
        {
            if (json == null)
            {
                return new T();
            }

            JsonSerializerOptions options = new JsonSerializerOptions();
            options.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
            options.WriteIndented = true;
            T? data = JsonSerializer.Deserialize<T>(json, options);
            return data != null ? data : new T();
        }

        /// <summary>
        /// 指定されたデータを JSON 形式でファイルに書き込む。出力先ディレクトリが無い場合は作成する。
        /// </summary>
        /// <typeparam name="T">書き込み対象の型</typeparam>
        /// <param name="outputPath">出力先パス</param>
        /// <param name="data">書き込み対象のデータ</param>
        static public void WriteJson<T>(string outputPath, in T data)
        {
            // JSON のオプションを設定
            JsonSerializerOptions options = new JsonSerializerOptions();
            options.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
            options.WriteIndented = true;

            // ディレクトリが存在しない場合は作成
            if (!Path.Exists(Path.GetDirectoryName(outputPath)))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? "");
            }

            // JSON をシリアライズしてファイルに書き込む
            string json = JsonSerializer.Serialize(data, options);
            using (StreamWriter sw = new StreamWriter(outputPath, false, Encoding.UTF8))
            {
                sw.WriteLine(json);
            }

            return;
        }
    }
}
