
/*****版权***************************************************************

版权：  唧唧复唧唧木兰当户织
作者：  唧唧复唧唧木兰当户织
日期：  2020-10-28
描述：  禁止删除下面的木兰诗,
        博客 https://www.cnblogs.com/tlmbem/ ,
        源码地址 https://gitee.com/tlmbem/hml ,
        授权使用在 https://gitee.com/tlmbem/hml 上有介绍。
	
              	木兰诗
              	
        唧唧复唧唧，木兰当户织。
        不闻机杼声，唯闻女叹息。 
        问女何所思，问女何所忆。
        女亦无所思，女亦无所忆。
        昨夜见军帖，可汗大点兵，
        军书十二卷，卷卷有爷名。
        阿爷无大儿，木兰无长兄，
        愿为市鞍马，从此替爷征。 
        东市买骏马，西市买鞍鞯，
        南市买辔头，北市买长鞭。
        旦辞爷娘去，暮宿黄河边，
        不闻爷娘唤女声，但闻黄河流水鸣溅溅。
        旦辞黄河去，暮至黑山头，
        不闻爷娘唤女声，但闻燕山胡骑鸣啾啾。 
        万里赴戎机，关山度若飞。
        朔气传金柝，寒光照铁衣。
        将军百战死，壮士十年归。 
        归来见天子，天子坐明堂。
        策勋十二转，赏赐百千强。
        可汗问所欲，木兰不用尚书郎，
        愿驰千里足，送儿还故乡。
        爷娘闻女来，出郭相扶将；
        阿姊闻妹来，当户理红妆；
        小弟闻姊来，磨刀霍霍向猪羊。
        开我东阁门，坐我西阁床，
        脱我战时袍，著我旧时裳。
        当窗理云鬓，对镜帖花黄。
        出门看火伴，火伴皆惊忙，
        同行十二年，不知木兰是女郎。 
        
*********************************************************************/

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing.Design;
using System.Drawing.Drawing2D;

using DoubleOilHedge.UI.hml.Commom;
using DoubleOilHedge.UI.hml.Design;

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// 百分比进度控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("百分比进度控件")]
    [DefaultProperty("Value")]
    [DefaultEvent("ValueChanged")]
    [Designer(typeof(DottedLineBorderExtDesigner))]
    public class PercentageProgressExt : Control {
        #region 新增事件

        public delegate void ValueChangedEventHandler(object sender, ValueChangedEventArgs e);

        private event ValueChangedEventHandler valueChanged;
        /// <summary>
        /// 百分比值更改事件
        /// </summary>
        [Description("百分比值更改事件")]
        public event ValueChangedEventHandler ValueChanged {
            add { valueChanged += value; }
            remove { valueChanged -= value; }
        }

        #endregion

        #region 停用事件

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler PaddingChanged {
            add { base.PaddingChanged += value; }
            remove { base.PaddingChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler TabIndexChanged {
            add { base.TabIndexChanged += value; }
            remove { base.TabIndexChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler TabStopChanged {
            add { base.TabStopChanged += value; }
            remove { base.TabStopChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler TextChanged {
            add { base.TextChanged += value; }
            remove { base.TextChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler FontChanged {
            add { base.FontChanged += value; }
            remove { base.FontChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler ForeColorChanged {
            add { base.ForeColorChanged += value; }
            remove { base.ForeColorChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler RightToLeftChanged {
            add { base.RightToLeftChanged += value; }
            remove { base.RightToLeftChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler ImeModeChanged {
            add { base.ImeModeChanged += value; }
            remove { base.ImeModeChanged -= value; }
        }

        #endregion

        #region 新增属性

        private PercentageType type = PercentageType.Annulus;
        /// <summary>
        /// 百分比显示类型
        /// </summary>
        [DefaultValue(PercentageType.Annulus)]
        [Description("百分比显示类型")]
        public PercentageType Type {
            get { return type; }
            set {
                if (type == value)
                    return;
                type = value;
                Invalidate();
            }
        }

        private int arcRadius = 50;
        /// <summary>
        /// 圆形半径
        /// </summary>
        [DefaultValue(50)]
        [Description("圆形半径")]
        public int ArcRadius {
            get { return arcRadius; }
            set {
                if (arcRadius == value || value < 0)
                    return;
                arcRadius = value;
                Invalidate();
            }
        }

        private int arcAngle = 360;
        /// <summary>
        /// 圆弧弧度大小
        /// </summary>
        [DefaultValue(360)]
        [Description("圆弧弧度大小")]
        public int ArcAngle {
            get { return arcAngle; }
            set {
                if (arcAngle == value || value < 0 || value > 360)
                    return;
                arcAngle = value;
                Invalidate();
            }
        }

        private int arcThickness = 10;
        /// <summary>
        /// 弧线大小
        /// </summary>
        [DefaultValue(10)]
        [Description("弧线大小")]
        public int ArcThickness {
            get { return arcThickness; }
            set {
                if (arcThickness == value || value < 0 || value > ArcRadius)
                    return;
                arcThickness = value;
                Invalidate();
            }
        }

        private bool arcRound = false;
        /// <summary>
        /// 弧线是否为圆角
        /// </summary>
        [DefaultValue(false)]
        [Description("弧线是否为圆角")]
        public bool ArcRound {
            get { return arcRound; }
            set {
                if (arcRound == value)
                    return;
                arcRound = value;
                Invalidate();
            }
        }

        private Color arcAnnulusBackColor = Color.Empty;
        /// <summary>
        /// 环形背景颜色(仅限于Annulus、Sector)
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("环形背景颜色(仅限于Annulus、Sector)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color ArcAnnulusBackColor {
            get { return arcAnnulusBackColor; }
            set {
                if (arcAnnulusBackColor == value)
                    return;
                arcAnnulusBackColor = value;
                Invalidate();
            }
        }

        private Color arcBackColor = Color.FromArgb(112, 220, 220, 220);
        /// <summary>
        /// 弧线背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "112, 220, 220, 220")]
        [Description("弧线背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color ArcBackColor {
            get { return arcBackColor; }
            set {
                if (arcBackColor == value)
                    return;
                arcBackColor = value;
                Invalidate();
            }
        }

        private Color arcColor = Color.FromArgb(227, 240, 128, 128);
        /// <summary>
        /// 弧线颜色
        /// </summary>
        [DefaultValue(typeof(Color), "227, 240, 128, 128")]
        [Description("弧线颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color ArcColor {
            get { return arcColor; }
            set {
                if (arcColor == value)
                    return;
                arcColor = value;
                Invalidate();
            }
        }

        #region 方形

        private int squareWidth = 10;
        /// <summary>
        /// 方形小格大小
        /// </summary>
        [DefaultValue(10)]
        [Description("方形小格大小")]
        public int SquareWidth {
            get { return squareWidth; }
            set {
                if (squareWidth == value || value < 0)
                    return;
                squareWidth = value;
                Invalidate();
            }
        }

        private Color squareBorderColor = Color.FromArgb(149, 255, 255, 255);
        /// <summary>
        /// 方形小格边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "149, 255, 255, 255")]
        [Description("方形小格边框颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SquareBorderColor {
            get { return squareBorderColor; }
            set {
                if (squareBorderColor == value)
                    return;
                squareBorderColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 值文本

        private float value = 0f;
        /// <summary>
        /// 百分比值(0-1)
        /// </summary>
        [DefaultValue(0f)]
        [Description("百分比值(0-1)")]
        public float Value {
            get { return value; }
            set {
                if (this.value == value || value < 0 || value > 1)
                    return;
                this.value = value;
                Invalidate();

                OnValueChanged(new ValueChangedEventArgs() { Value = this.value });
            }
        }

        private Font valueFont = new Font("宋体", 15);
        /// <summary>
        /// 百分比值字体
        /// </summary>
        [DefaultValue(typeof(Font), "宋体, 15pt")]
        [Description("百分比值字体")]
        public Font ValueFont {
            get { return valueFont; }
            set {
                if (valueFont == value)
                    return;
                valueFont = value;
                Invalidate();
            }
        }

        private Color valueColor = Color.FromArgb(227, 255, 255, 255);
        /// <summary>
        /// 百分比值颜色
        /// </summary>
        [DefaultValue(typeof(Color), "227, 255, 255, 255")]
        [Description("百分比值颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color ValueColor {
            get { return valueColor; }
            set {
                if (valueColor == value)
                    return;
                valueColor = value;
                Invalidate();
            }
        }

        #endregion

        #endregion

        #region 重写属性

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        protected new bool DesignMode {
            get {
                if (GetService(typeof(IDesignerHost)) != null || LicenseManager.UsageMode == LicenseUsageMode.Designtime) {
                    return true;   //界面设计模式
                } else {
                    return false;//运行时模式
                }
            }
        }

        protected override Size DefaultSize {
            get {
                return new Size(100, 100);
            }
        }

        protected override ImeMode DefaultImeMode {
            get {
                return ImeMode.Disable;
            }
        }

        #endregion

        #region 停用属性

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new Padding Padding {
            get {
                return base.Padding;
            }
            set {
                base.Padding = value;
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new int TabIndex {
            get { return 0; }
            set { base.TabIndex = 0; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new bool TabStop {
            get { return false; }
            set { base.TabStop = false; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public override string Text {
            get {
                return base.Text;
            }
            set {
                base.Text = value;
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public override Font Font {
            get {
                return base.Font;
            }
            set {
                base.Font = value;
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public override Color ForeColor {
            get {
                return base.ForeColor;
            }
            set {
                base.ForeColor = value;
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public override RightToLeft RightToLeft {
            get {
                return base.RightToLeft;
            }
            set {
                base.RightToLeft = value;
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new ImeMode ImeMode {
            get {
                return base.ImeMode;
            }
            set {
                base.ImeMode = value;
            }
        }

        #endregion

        public PercentageProgressExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            Rectangle rect = new Rectangle(ClientRectangle.X + (ClientRectangle.Width / 2 - ArcRadius) + 1, ClientRectangle.Y + (ClientRectangle.Height / 2 - ArcRadius) + 1, ArcRadius * 2 - 2, ArcRadius * 2 - 2);

            #region 环形
            if (Type == PercentageType.Annulus) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                #region 背景
                Pen arcback_pen = new Pen(ArcBackColor, ArcThickness);
                g.DrawArc(arcback_pen, ControlCommom.TransformRectangleByPen(rect, ArcThickness), 270, 360);
                arcback_pen.Dispose();
                #endregion

                if (ArcAnnulusBackColor != Color.Empty) {
                    SolidBrush arcannulusback_sb = new SolidBrush(ArcAnnulusBackColor);
                    g.FillPie(arcannulusback_sb, rect.X + ArcThickness / 2, rect.Y + ArcThickness / 2, rect.Width - ArcThickness, rect.Height - ArcThickness, 270, 360);
                    arcannulusback_sb.Dispose();
                }

                #region 百分比值
                Pen arc_pen = new Pen(ArcColor, ArcThickness);
                if (ArcRound) {
                    arc_pen.StartCap = LineCap.Round;
                    arc_pen.EndCap = LineCap.Round;
                }
                g.DrawArc(arc_pen, ControlCommom.TransformRectangleByPen(rect, ArcThickness), 270, 360 * Value);
                arc_pen.Dispose();
                #endregion

                #region 文本
                DrawValueText(g, rect);
                #endregion

            }
            #endregion
            #region 扇形
            else if (Type == PercentageType.Sector) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                #region 背景
                SolidBrush arcback_sb = new SolidBrush(ArcBackColor);
                g.FillPie(arcback_sb, rect.X, rect.Y, rect.Width, rect.Height, 270, 360);
                arcback_sb.Dispose();
                #endregion

                if (ArcAnnulusBackColor != Color.Empty) {
                    SolidBrush arcannulusback_sb = new SolidBrush(ArcAnnulusBackColor);
                    g.FillPie(arcannulusback_sb, rect.X + ArcThickness / 2, rect.Y + ArcThickness / 2, rect.Width - ArcThickness, rect.Height - ArcThickness, 270, 360);
                    arcannulusback_sb.Dispose();
                }

                #region 百分比值
                SolidBrush arc_sb = new SolidBrush(ArcColor);
                g.FillPie(arc_sb, rect.X, rect.Y, rect.Width, rect.Height, 270, 360 * Value);
                arc_sb.Dispose();
                #endregion

                #region 文本
                DrawValueText(g, rect);
                #endregion

            }
            #endregion
            #region 圆弧
            else if (Type == PercentageType.Arc) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int start = ArcAngle == 360 ? 270 : 180 + (180 - ArcAngle) / 2;

                #region 背景
                Pen arcback_pen = new Pen(ArcBackColor, ArcThickness);
                g.DrawArc(arcback_pen, ControlCommom.TransformRectangleByPen(rect, ArcThickness), start, ArcAngle);
                arcback_pen.Dispose();
                #endregion

                #region 百分比值
                Pen arc_pen = new Pen(ArcColor, ArcThickness);
                if (ArcRound) {
                    arc_pen.EndCap = LineCap.Round;
                }
                g.DrawArc(arc_pen, ControlCommom.TransformRectangleByPen(rect, ArcThickness), start, ArcAngle * Value);
                arc_pen.Dispose();
                #endregion

                #region 文本
                DrawValueText(g, rect);
                #endregion

            }
            #endregion
            #region 方形
            else if (Type == PercentageType.Quadrangle) {
                RectangleF rectf = new RectangleF();
                rectf.Width = 10 + SquareWidth * 10;
                rectf.Height = 10 + SquareWidth * 10;
                rectf.X = ClientRectangle.X + (ClientRectangle.Width - rectf.Width) / 2;
                rectf.Y = ClientRectangle.Bottom - rectf.Height;

                #region 背景
                SolidBrush arcback_sb = new SolidBrush(ArcBackColor);
                g.FillRectangle(arcback_sb, rectf);
                arcback_sb.Dispose();
                #endregion

                #region 百分比值
                SolidBrush arc_sb = new SolidBrush(ArcColor);
                string str = Value.ToString("F4");
                int index = str.IndexOf('.');
                int row = int.Parse(str.Substring(index + 1, 1));
                RectangleF row_rectf = new RectangleF();
                row_rectf.Width = rectf.Width;
                row_rectf.Height = row * 1 + row * SquareWidth;
                row_rectf.X = rectf.X;
                row_rectf.Y = rectf.Bottom - row_rectf.Height;
                g.FillRectangle(arc_sb, row_rectf);

                int col = int.Parse(str.Substring(index + 2, 1));
                if (col > 0) {
                    RectangleF col_rectf = new RectangleF();
                    col_rectf.Width = col * 1 + col * SquareWidth;
                    col_rectf.Height = SquareWidth + 1;
                    col_rectf.X = rectf.X;
                    col_rectf.Y = row_rectf.Y - col_rectf.Height;
                    g.FillRectangle(arc_sb, col_rectf);
                }

                arc_sb.Dispose();
                #endregion

                #region 边框
                Pen arcbackborder_pen = new Pen(SquareBorderColor, 1);
                for (int i = 0; i < 11; i++)//行
                {
                    g.DrawLine(arcbackborder_pen, rectf.X, rectf.Y + i * 1 + i * SquareWidth, rectf.Right, rectf.Y + i * 1 + i * SquareWidth);
                }
                for (int i = 0; i < 11; i++)//列
                {
                    g.DrawLine(arcbackborder_pen, rectf.X + i * 1 + i * SquareWidth, rectf.Y, rectf.X + i * 1 + i * SquareWidth, rectf.Bottom);
                }
                arcbackborder_pen.Dispose();
                #endregion

                #region 百分比值文本
                string value_str = (Value * 100).ToString("F0") + "%";
                StringFormat value_sf = new StringFormat();
                value_sf.FormatFlags = StringFormatFlags.NoWrap;
                value_sf.Alignment = StringAlignment.Center;
                value_sf.Trimming = StringTrimming.None;
                Size value_size = g.MeasureString(value_str, ValueFont, new Size(), value_sf).ToSize();
                SolidBrush value_sb = new SolidBrush(ValueColor);
                g.DrawString(value_str, ValueFont, value_sb, new RectangleF(rectf.X + (rectf.Width - value_size.Width) / 2, rectf.Y - value_size.Height, value_size.Width, value_size.Height), value_sf);
                value_sb.Dispose();
                value_sf.Dispose();
                #endregion

            }
            #endregion
            #region 条形
            else if (Type == PercentageType.Bar) {
                if (ArcRound) {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                }
                RectangleF rectf = new RectangleF();
                rectf.Width = ClientRectangle.Width - (ArcRound ? ArcThickness : 0);
                rectf.Height = ArcThickness;
                rectf.X = ClientRectangle.X + (ArcRound ? ArcThickness / 2 : 0);
                rectf.Y = ClientRectangle.Bottom - rectf.Height;

                #region 背景
                Pen arcback_pen = new Pen(ArcBackColor, ArcThickness);
                if (ArcRound) {
                    arcback_pen.StartCap = LineCap.Round;
                    arcback_pen.EndCap = LineCap.Round;
                }
                g.DrawLine(arcback_pen, rectf.X, rectf.Bottom - rectf.Height / 2, rectf.Right, rectf.Bottom - rectf.Height / 2);
                arcback_pen.Dispose();
                #endregion

                #region 百分比值
                Pen arc_pen = new Pen(ArcColor, ArcThickness);
                if (ArcRound) {
                    arc_pen.StartCap = LineCap.Round;
                    arc_pen.EndCap = LineCap.Round;
                }
                g.DrawLine(arc_pen, rectf.X, rectf.Bottom - rectf.Height / 2, (int)(rectf.Right * Value), rectf.Bottom - rectf.Height / 2);
                arc_pen.Dispose();
                #endregion

                #region 百分比值文本
                string value_str = (Value * 100).ToString("F0") + "%";
                StringFormat value_sf = new StringFormat();
                value_sf.FormatFlags = StringFormatFlags.NoWrap;
                value_sf.Alignment = StringAlignment.Center;
                value_sf.Trimming = StringTrimming.None;
                Size value_size = g.MeasureString(value_str, ValueFont, new Size(), value_sf).ToSize();
                SolidBrush value_sb = new SolidBrush(ValueColor);
                g.DrawString(value_str, ValueFont, value_sb, new RectangleF(rectf.X + (rectf.Width - value_size.Width) / 2, rectf.Y - value_size.Height, value_size.Width, value_size.Height), value_sf);
                value_sb.Dispose();
                value_sf.Dispose();
                #endregion

            }
            #endregion

        }

        #endregion

        #region 虚方法

        protected virtual void OnValueChanged(ValueChangedEventArgs e) {
            if (valueChanged != null) {
                valueChanged(this, e);
            }
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 绘制百分值文本
        /// </summary>
        /// <param name="g"></param>
        /// <param name="rect"></param>
        private void DrawValueText(Graphics g, RectangleF rectf) {
            string value_str = (Value * 100).ToString("F0") + "%";
            StringFormat value_sf = new StringFormat();
            value_sf.FormatFlags = StringFormatFlags.NoWrap;
            value_sf.Alignment = StringAlignment.Center;
            value_sf.Trimming = StringTrimming.None;
            Size value_size = g.MeasureString(value_str, ValueFont, new Size(), value_sf).ToSize();
            SolidBrush value_sb = new SolidBrush(ValueColor);
            g.DrawString(value_str, ValueFont, value_sb, new RectangleF(rectf.X + (rectf.Width - value_size.Width) / 2f, rectf.Y + (rectf.Height - value_size.Height) / 2f, value_size.Width, value_size.Height), value_sf);
            value_sb.Dispose();
            value_sf.Dispose();
        }

        #endregion

        #region 类

        /// <summary>
        /// 百分比值更改事件参数
        /// </summary>
        [Description("百分比值更改事件参数")]
        public class ValueChangedEventArgs : EventArgs {
            /// <summary>
            /// 百分比值
            /// </summary>
            [Description("百分比值")]
            public float Value { get; set; }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 百分比显示类型
        /// </summary>
        [Description("百分比显示类型")]
        public enum PercentageType {
            /// <summary>
            /// 环形
            /// </summary>
            Annulus,
            /// <summary>
            /// 圆弧
            /// </summary>
            Arc,
            /// <summary>
            /// 扇形
            /// </summary>
            Sector,
            /// <summary>
            /// 方形
            /// </summary>
            Quadrangle,
            /// <summary>
            ///  条形
            /// </summary>
            Bar
        }

        #endregion

    }
}
