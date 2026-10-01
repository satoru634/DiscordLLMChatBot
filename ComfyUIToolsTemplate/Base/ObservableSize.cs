namespace ComfyUIToolsTemplate.Base
{
    /// <summary>
    /// 変更通知に対応したサイズ（幅, 高さ）。JSON へのシリアライズを想定し、<see cref="Size"/> と相互変換できる。
    /// （ComfyUILibs.Base.ObservableSize から移植）
    /// </summary>
    public partial class ObservableSize : ObservableObject
    {
        /// <summary>幅。</summary>
        [ObservableProperty]
        private double _width;

        /// <summary>高さ。</summary>
        [ObservableProperty]
        private double _height;

        /// <summary>
        /// サイズ 0 × 0 で初期化する。
        /// </summary>
        public ObservableSize()
        {
            _width = 0;
            _height = 0;
        }

        /// <summary>
        /// 指定したサイズで初期化する。
        /// </summary>
        /// <param name="width">幅</param>
        /// <param name="height">高さ</param>
        public ObservableSize(double width, double height)
        {
            _width = width;
            _height = height;
        }

        /// <summary>
        /// <see cref="Size"/> に変換する。
        /// </summary>
        public Size ToSize()
        {
            return new Size(Width, Height);
        }

        /// <summary>
        /// <see cref="Size"/> の値を取り込む。
        /// </summary>
        /// <param name="size">取り込むサイズ</param>
        public void FromSize(Size size)
        {
            Width = size.Width;
            Height = size.Height;
        }
    }
}
