using System.Windows.Media;

namespace ComfyUIToolsTemplate.Models
{
    /// <summary>
    /// テンプレート由来のサンプルデータ（DataPage のランダムカラー一覧表示用）。
    /// プロジェクト固有の実装に置き換わるまでの暫定モデル。
    /// </summary>
    public struct DataColor
    {
        /// <summary>表示するランダムカラー。</summary>
        public Brush Color { get; set; }
    }
}
