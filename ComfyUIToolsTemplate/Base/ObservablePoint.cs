namespace ComfyUIToolsTemplate.Base
{
    /// <summary>
    /// 変更通知に対応した座標（X, Y）。JSON へのシリアライズを想定し、<see cref="Point"/> と相互変換できる。
    /// （ComfyUILibs.Base.ObservablePoint から移植）
    /// </summary>
    public partial class ObservablePoint : ObservableObject
    {
        /// <summary>X 座標。</summary>
        [ObservableProperty]
        private double _x;

        /// <summary>Y 座標。</summary>
        [ObservableProperty]
        private double _y;

        /// <summary>
        /// 原点 (0, 0) で初期化する。
        /// </summary>
        public ObservablePoint()
        {
            _x = 0;
            _y = 0;
        }

        /// <summary>
        /// 指定した座標で初期化する。
        /// </summary>
        /// <param name="x">X 座標</param>
        /// <param name="y">Y 座標</param>
        public ObservablePoint(double x, double y)
        {
            _x = x;
            _y = y;
        }

        /// <summary>
        /// <see cref="Point"/> に変換する。
        /// </summary>
        public Point ToPoint()
        {
            return new Point(X, Y);
        }

        /// <summary>
        /// <see cref="Point"/> の値を取り込む。
        /// </summary>
        /// <param name="point">取り込む座標</param>
        public void FromPoint(Point point)
        {
            X = point.X;
            Y = point.Y;
            return;
        }
    }
}
