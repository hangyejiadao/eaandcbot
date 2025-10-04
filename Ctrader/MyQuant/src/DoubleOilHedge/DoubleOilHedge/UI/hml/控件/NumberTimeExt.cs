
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

using DoubleOilHedge.UI.hml.Design;

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// 数字时间控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("数字时间控件")]
    [DefaultProperty("Value")]
    [DefaultEvent("ValueChanged")]
    [Designer(typeof(DottedLineBorderExtDesigner))]
    public class NumberTimeExt : Control {
        #region 新增事件

        public delegate void ValueChangedEventHandler(object sender, ValueChangedEventArgs e);

        private event ValueChangedEventHandler valueChanged;
        /// <summary>
        /// 时间更改事件
        /// </summary>
        [Description("时间更改事件")]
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

        private int lineWidth = 6;
        /// <summary>
        /// 线宽度(必须偶数)
        /// </summary>
        [DefaultValue(6)]
        [Description("线宽度(必须偶数)")]
        public int LineWidth {
            get { return lineWidth; }
            set {
                if (lineWidth == value || value % 2 != 0)
                    return;
                lineWidth = value;
                InitializeNumberTimeRectangle();
                Invalidate();
            }
        }

        private Color lineHighlightColor = Color.FromArgb(147, 112, 219);
        /// <summary>
        /// 线高亮颜色
        /// </summary>
        [DefaultValue(typeof(Color), "147, 112, 219")]
        [Description("线高亮颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LineHighlightColor {
            get { return lineHighlightColor; }
            set {
                if (lineHighlightColor == value)
                    return;
                lineHighlightColor = value;
                if (HourLineHighlightColor == Color.Empty)
                    highlight_hour_pen.Color = value;
                if (MinuteLineHighlightColor == Color.Empty)
                    highlight_minute_pen.Color = value;
                if (SecondLineHighlightColor == Color.Empty)
                    highlight_second_pen.Color = value;
                if (MillisecondLineHighlightColor == Color.Empty)
                    highlight_millisecond_pen.Color = value;

                split_sb.Color = value;
                Invalidate();
            }
        }

        private bool shadowShow = true;
        /// <summary>
        /// 是否显示线阴影
        /// </summary>
        [DefaultValue(true)]
        [Description("是否显示线阴影")]
        public bool ShadowShow {
            get { return shadowShow; }
            set {
                if (shadowShow == value)
                    return;
                shadowShow = value;
                Invalidate();
            }
        }

        private Color lineShadowColor = Color.FromArgb(220, 220, 220);
        /// <summary>
        /// 线阴影颜色
        /// </summary>
        [DefaultValue(typeof(Color), "220, 220, 220")]
        [Description("线阴影颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LineShadowColor {
            get { return lineShadowColor; }
            set {
                if (lineShadowColor == value)
                    return;
                lineShadowColor = value;
                Invalidate();
            }
        }

        private Color hourLineHighlightColor = Color.Empty;
        /// <summary>
        /// 小时高亮颜色
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("小时高亮颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color HourLineHighlightColor {
            get { return hourLineHighlightColor; }
            set {
                if (hourLineHighlightColor == value)
                    return;
                hourLineHighlightColor = value;
                if (value == Color.Empty)
                    highlight_hour_pen.Color = LineHighlightColor;
                else
                    highlight_hour_pen.Color = value;
                Invalidate();
            }
        }

        private Color minuteLineHighlightColor = Color.Empty;
        /// <summary>
        /// 分钟高亮颜色
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("分钟高亮颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color MinuteLineHighlightColor {
            get { return minuteLineHighlightColor; }
            set {
                if (minuteLineHighlightColor == value)
                    return;
                minuteLineHighlightColor = value;
                if (value == Color.Empty)
                    highlight_minute_pen.Color = LineHighlightColor;
                else
                    highlight_minute_pen.Color = value;
                Invalidate();
            }
        }

        private Color secondLineHighlightColor = Color.Empty;
        /// <summary>
        /// 秒高亮颜色
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("秒高亮颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SecondLineHighlightColor {
            get { return secondLineHighlightColor; }
            set {
                if (secondLineHighlightColor == value)
                    return;
                secondLineHighlightColor = value;
                if (value == Color.Empty)
                    highlight_second_pen.Color = LineHighlightColor;
                else
                    highlight_second_pen.Color = value;
                Invalidate();
            }
        }

        private Color millisecondLineHighlightColor = Color.Empty;
        /// <summary>
        /// 毫秒高亮颜色
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("毫秒高亮颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color MillisecondLineHighlightColor {
            get { return millisecondLineHighlightColor; }
            set {
                if (millisecondLineHighlightColor == value)
                    return;
                millisecondLineHighlightColor = value;
                if (value == Color.Empty)
                    highlight_millisecond_pen.Color = LineHighlightColor;
                else
                    highlight_millisecond_pen.Color = value;
                Invalidate();
            }
        }

        private DateTime value = DateTime.MinValue;
        /// <summary>
        /// 时间
        /// </summary>
        [Description("时间")]
        public DateTime Value {
            get { return value; }
            set {
                if (this.value == value)
                    return;
                this.value = value;
                Invalidate();

                OnValueChanged(new ValueChangedEventArgs() { Value = value });
            }
        }

        private NumberTimeFormats timeTypeFormat = NumberTimeFormats.HourMinuteSecond;
        /// <summary>
        /// 时间显示格式
        /// </summary>
        [DefaultValue(NumberTimeFormats.HourMinuteSecond)]
        [Description("时间显示格式")]
        public NumberTimeFormats TimeTypeFormat {
            get { return timeTypeFormat; }
            set {
                if (timeTypeFormat == value)
                    return;
                timeTypeFormat = value;
                InitializeNumberTimeRectangle();
                Invalidate();
            }
        }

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
                return new Size(280, 80);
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

        #region 字段

        /// <summary>
        /// 笔帽的一半
        /// </summary>
        private float cap_c = 0f;
        /// <summary>
        /// 数字笔画横向宽度
        /// </summary>
        private float line_w = 0f;
        /// <summary>
        /// 数字笔画纵向高度
        /// </summary>
        private float line_h = 0f;

        private RectangleF hour1_rect;
        private RectangleF hour2_rect;

        private RectangleF split1_rect;
        private RectangleF minute1_rect;
        private RectangleF minute2_rect;

        private RectangleF split2_rect;
        private RectangleF second1_rect;
        private RectangleF second2_rect;

        private RectangleF split3_rect;
        private RectangleF millisecond1_rect;
        private RectangleF millisecond2_rect;
        private RectangleF millisecond3_rect;

        private Pen highlight_hour_pen;
        private Pen highlight_minute_pen;
        private Pen highlight_second_pen;
        private Pen highlight_millisecond_pen;
        private Pen shadow_pen;
        private SolidBrush split_sb;
        #endregion

        public NumberTimeExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);

            InitializeNumberTimeRectangle();

            highlight_hour_pen = new Pen(HourLineHighlightColor == Color.Empty ? LineHighlightColor : HourLineHighlightColor, LineWidth);
            highlight_hour_pen.StartCap = LineCap.Triangle;
            highlight_hour_pen.EndCap = LineCap.Triangle;
            highlight_minute_pen = new Pen(MinuteLineHighlightColor == Color.Empty ? LineHighlightColor : MinuteLineHighlightColor, LineWidth);
            highlight_minute_pen.StartCap = LineCap.Triangle;
            highlight_minute_pen.EndCap = LineCap.Triangle;
            highlight_second_pen = new Pen(SecondLineHighlightColor == Color.Empty ? LineHighlightColor : SecondLineHighlightColor, LineWidth);
            highlight_second_pen.StartCap = LineCap.Triangle;
            highlight_second_pen.EndCap = LineCap.Triangle;
            highlight_millisecond_pen = new Pen(MillisecondLineHighlightColor == Color.Empty ? LineHighlightColor : MillisecondLineHighlightColor, LineWidth);
            highlight_millisecond_pen.StartCap = LineCap.Triangle;
            highlight_millisecond_pen.EndCap = LineCap.Triangle;
            shadow_pen = new Pen(lineShadowColor, LineWidth);
            shadow_pen.StartCap = LineCap.Triangle;
            shadow_pen.EndCap = LineCap.Triangle;
            split_sb = new SolidBrush(lineHighlightColor);

        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            if (Value == null)
                return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (TimeTypeFormat == NumberTimeFormats.Hour) {
                draw_num(g, highlight_hour_pen, hour1_rect, shadow_pen, int.Parse(Value.ToString("HH").Substring(0, 1)));
                draw_num(g, highlight_hour_pen, hour2_rect, shadow_pen, int.Parse(Value.ToString("HH").Substring(1, 1)));
            } else if (TimeTypeFormat == NumberTimeFormats.HourMinute) {
                draw_num(g, highlight_hour_pen, hour1_rect, shadow_pen, int.Parse(Value.ToString("HH").Substring(0, 1)));
                draw_num(g, highlight_hour_pen, hour2_rect, shadow_pen, int.Parse(Value.ToString("HH").Substring(1, 1)));

                draw_split(g, split_sb, split1_rect);
                draw_num(g, highlight_minute_pen, minute1_rect, shadow_pen, int.Parse(Value.ToString("mm").Substring(0, 1)));
                draw_num(g, highlight_minute_pen, minute2_rect, shadow_pen, int.Parse(Value.ToString("mm").Substring(1, 1)));
            } else if (TimeTypeFormat == NumberTimeFormats.HourMinuteSecond) {
                draw_num(g, highlight_hour_pen, hour1_rect, shadow_pen, int.Parse(Value.ToString("HH").Substring(0, 1)));
                draw_num(g, highlight_hour_pen, hour2_rect, shadow_pen, int.Parse(Value.ToString("HH").Substring(1, 1)));

                draw_split(g, split_sb, split1_rect);
                draw_num(g, highlight_minute_pen, minute1_rect, shadow_pen, int.Parse(Value.ToString("mm").Substring(0, 1)));
                draw_num(g, highlight_minute_pen, minute2_rect, shadow_pen, int.Parse(Value.ToString("mm").Substring(1, 1)));

                draw_split(g, split_sb, split2_rect);
                draw_num(g, highlight_second_pen, second1_rect, shadow_pen, int.Parse(Value.ToString("ss").Substring(0, 1)));
                draw_num(g, highlight_second_pen, second2_rect, shadow_pen, int.Parse(Value.ToString("ss").Substring(1, 1)));
            } else if (TimeTypeFormat == NumberTimeFormats.HourMinuteSecondMillisecond) {
                draw_num(g, highlight_hour_pen, hour1_rect, shadow_pen, int.Parse(Value.ToString("HH").Substring(0, 1)));
                draw_num(g, highlight_hour_pen, hour2_rect, shadow_pen, int.Parse(Value.ToString("HH").Substring(1, 1)));

                draw_split(g, split_sb, split1_rect);
                draw_num(g, highlight_minute_pen, minute1_rect, shadow_pen, int.Parse(Value.ToString("mm").Substring(0, 1)));
                draw_num(g, highlight_minute_pen, minute2_rect, shadow_pen, int.Parse(Value.ToString("mm").Substring(1, 1)));

                draw_split(g, split_sb, split2_rect);
                draw_num(g, highlight_second_pen, second1_rect, shadow_pen, int.Parse(Value.ToString("ss").Substring(0, 1)));
                draw_num(g, highlight_second_pen, second2_rect, shadow_pen, int.Parse(Value.ToString("ss").Substring(1, 1)));

                draw_split(g, split_sb, split3_rect);
                draw_num(g, highlight_millisecond_pen, millisecond1_rect, shadow_pen, int.Parse(Value.ToString("fff").Substring(0, 1)));
                draw_num(g, highlight_millisecond_pen, millisecond2_rect, shadow_pen, int.Parse(Value.ToString("fff").Substring(1, 1)));
                draw_num(g, highlight_millisecond_pen, millisecond3_rect, shadow_pen, int.Parse(Value.ToString("fff").Substring(2, 1)));
            }

        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            InitializeNumberTimeRectangle();
        }

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing) {
            if (disposing) {
                if (highlight_hour_pen != null)
                    highlight_hour_pen.Dispose();
                if (highlight_minute_pen != null)
                    highlight_minute_pen.Dispose();
                if (highlight_second_pen != null)
                    highlight_second_pen.Dispose();
                if (highlight_millisecond_pen != null)
                    highlight_millisecond_pen.Dispose();
                if (shadow_pen != null)
                    shadow_pen.Dispose();
                if (split_sb != null)
                    split_sb.Dispose();
            }
            base.Dispose(disposing);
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
        /// 初始化数字时间Rectangle
        /// </summary>
        private void InitializeNumberTimeRectangle() {
            cap_c = LineWidth / 2f;
            line_w = (float)LineWidth * 4;
            line_h = line_w;

            float rectf_w = line_w + LineWidth + 2;
            float rectf_h = line_h * 2 + LineWidth + 4;

            float split_w = LineWidth * 3;

            float start_x = 0f;
            if (TimeTypeFormat == NumberTimeFormats.Hour) {
                start_x = (ClientRectangle.Width - (rectf_w * 2 + LineWidth)) / 2f;
            } else if (TimeTypeFormat == NumberTimeFormats.HourMinute) {
                start_x = (ClientRectangle.Width - (rectf_w * 4 + LineWidth * 2 + split_w)) / 2f;
            } else if (TimeTypeFormat == NumberTimeFormats.HourMinuteSecond) {
                start_x = (ClientRectangle.Width - (rectf_w * 6 + LineWidth * 3 + split_w * 2)) / 2f;
            } else if (TimeTypeFormat == NumberTimeFormats.HourMinuteSecondMillisecond) {
                start_x = (ClientRectangle.Width - (rectf_w * 9 + LineWidth * 5 + split_w * 3)) / 2f;
            }
            float start_y = (ClientRectangle.Height - rectf_h) / 2f;


            hour1_rect = new RectangleF(start_x, start_y, rectf_w, rectf_h);
            hour2_rect = new RectangleF(hour1_rect.Right + LineWidth, start_y, rectf_w, rectf_h);

            split1_rect = new RectangleF(hour2_rect.Right, start_y, split_w, rectf_h);
            minute1_rect = new RectangleF(split1_rect.Right, start_y, rectf_w, rectf_h);
            minute2_rect = new RectangleF(minute1_rect.Right + LineWidth, start_y, rectf_w, rectf_h);

            split2_rect = new RectangleF(minute2_rect.Right, start_y, split_w, rectf_h);
            second1_rect = new RectangleF(split2_rect.Right, start_y, rectf_w, rectf_h);
            second2_rect = new RectangleF(second1_rect.Right + LineWidth, start_y, rectf_w, rectf_h);

            split3_rect = new RectangleF(second2_rect.Right, start_y, split_w, rectf_h);
            millisecond1_rect = new RectangleF(split3_rect.Right, start_y, rectf_w, rectf_h);
            millisecond2_rect = new RectangleF(millisecond1_rect.Right + LineWidth, start_y, rectf_w, rectf_h);
            millisecond3_rect = new RectangleF(millisecond2_rect.Right + LineWidth, start_y, rectf_w, rectf_h);

        }


        #region 绘制数字笔画
        //
        //    ---        1
        //    | |      11  12
        //    ---        2
        //    | |      21  22
        //    ---        3
        //
        private void draw_vertical_11(Graphics g, Pen pen, RectangleF bounds_rect) {
            float x1 = bounds_rect.X + cap_c;
            float y1 = bounds_rect.Y + LineWidth + 1;
            float x2 = bounds_rect.X + cap_c;
            float y2 = bounds_rect.Y + line_h + 1;
            g.DrawLine(pen, x1, y1, x2, y2);
        }
        private void draw_vertical_21(Graphics g, Pen pen, RectangleF bounds_rect) {
            float x1 = bounds_rect.X + cap_c;
            float y1 = bounds_rect.Y + LineWidth + line_h + 3;
            float x2 = bounds_rect.X + cap_c;
            float y2 = bounds_rect.Y + line_h + line_h + 3;
            g.DrawLine(pen, x1, y1, x2, y2);
        }

        private void draw_horizontal_1(Graphics g, Pen pen, RectangleF bounds_rect) {
            float x1 = 1 + bounds_rect.X + LineWidth;
            float y1 = bounds_rect.Y + cap_c;
            float x2 = 1 + bounds_rect.X + line_w;
            float y2 = bounds_rect.Y + cap_c;
            g.DrawLine(pen, x1, y1, x2, y2);
        }
        private void draw_horizontal_2(Graphics g, Pen pen, RectangleF bounds_rect) {
            float x1 = 1 + bounds_rect.X + LineWidth;
            float y1 = 2 + bounds_rect.Y + cap_c + line_h;
            float x2 = 1 + bounds_rect.X + line_w;
            float y2 = 2 + bounds_rect.Y + cap_c + line_h;
            g.DrawLine(pen, x1, y1, x2, y2);
        }
        private void draw_horizontal_3(Graphics g, Pen pen, RectangleF bounds_rect) {
            float x1 = 1 + bounds_rect.X + LineWidth;
            float y1 = 4 + bounds_rect.Y + cap_c + line_h + line_h;
            float x2 = 1 + bounds_rect.X + line_w;
            float y2 = 4 + bounds_rect.Y + cap_c + line_h + line_h;
            g.DrawLine(pen, x1, y1, x2, y2);
        }

        private void draw_vertical_12(Graphics g, Pen pen, RectangleF bounds_rect) {
            float x1 = bounds_rect.X + cap_c + 2 + line_w;
            float y1 = bounds_rect.Y + LineWidth + 1;
            float x2 = bounds_rect.X + cap_c + 2 + line_w;
            float y2 = bounds_rect.Y + line_h + 1;
            g.DrawLine(pen, x1, y1, x2, y2);
        }
        private void draw_vertical_22(Graphics g, Pen pen, RectangleF bounds_rect) {
            float x1 = bounds_rect.X + cap_c + 2 + line_w;
            float y1 = bounds_rect.Y + LineWidth + line_h + +3;
            float x2 = bounds_rect.X + cap_c + 2 + line_w;
            float y2 = bounds_rect.Y + line_h + line_h + 3;
            g.DrawLine(pen, x1, y1, x2, y2);
        }
        #endregion

        #region 绘制数字
        private void draw_0(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            draw_vertical_11(g, highlight_pen, bounds_rect);
            draw_vertical_21(g, highlight_pen, bounds_rect);

            draw_horizontal_1(g, highlight_pen, bounds_rect);
            if (ShadowShow)
                draw_horizontal_2(g, shadow_pen, bounds_rect);
            draw_horizontal_3(g, highlight_pen, bounds_rect);

            draw_vertical_12(g, highlight_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_1(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            if (ShadowShow)
                draw_vertical_11(g, shadow_pen, bounds_rect);
            if (ShadowShow)
                draw_vertical_21(g, shadow_pen, bounds_rect);

            if (ShadowShow)
                draw_horizontal_1(g, shadow_pen, bounds_rect);
            if (ShadowShow)
                draw_horizontal_2(g, shadow_pen, bounds_rect);
            if (ShadowShow)
                draw_horizontal_3(g, shadow_pen, bounds_rect);

            draw_vertical_12(g, highlight_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_2(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            if (ShadowShow)
                draw_vertical_11(g, shadow_pen, bounds_rect);
            draw_vertical_21(g, highlight_pen, bounds_rect);

            draw_horizontal_1(g, highlight_pen, bounds_rect);
            draw_horizontal_2(g, highlight_pen, bounds_rect);
            draw_horizontal_3(g, highlight_pen, bounds_rect);

            draw_vertical_12(g, highlight_pen, bounds_rect);
            if (ShadowShow)
                draw_vertical_22(g, shadow_pen, bounds_rect);
        }
        private void draw_3(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            if (ShadowShow)
                draw_vertical_11(g, shadow_pen, bounds_rect);
            if (ShadowShow)
                draw_vertical_21(g, shadow_pen, bounds_rect);

            draw_horizontal_1(g, highlight_pen, bounds_rect);
            draw_horizontal_2(g, highlight_pen, bounds_rect);
            draw_horizontal_3(g, highlight_pen, bounds_rect);

            draw_vertical_12(g, highlight_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_4(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            draw_vertical_11(g, highlight_pen, bounds_rect);
            if (ShadowShow)
                draw_vertical_21(g, shadow_pen, bounds_rect);

            if (ShadowShow)
                draw_horizontal_1(g, shadow_pen, bounds_rect);
            draw_horizontal_2(g, highlight_pen, bounds_rect);
            if (ShadowShow)
                draw_horizontal_3(g, shadow_pen, bounds_rect);

            draw_vertical_12(g, highlight_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_5(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            draw_vertical_11(g, highlight_pen, bounds_rect);
            if (ShadowShow)
                draw_vertical_21(g, shadow_pen, bounds_rect);

            draw_horizontal_1(g, highlight_pen, bounds_rect);
            draw_horizontal_2(g, highlight_pen, bounds_rect);
            draw_horizontal_3(g, highlight_pen, bounds_rect);

            if (ShadowShow)
                draw_vertical_12(g, shadow_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_6(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            draw_vertical_11(g, highlight_pen, bounds_rect);
            draw_vertical_21(g, highlight_pen, bounds_rect);

            draw_horizontal_1(g, highlight_pen, bounds_rect);
            draw_horizontal_2(g, highlight_pen, bounds_rect);
            draw_horizontal_3(g, highlight_pen, bounds_rect);

            if (ShadowShow)
                draw_vertical_12(g, shadow_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_7(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            if (ShadowShow)
                draw_vertical_11(g, shadow_pen, bounds_rect);
            if (ShadowShow)
                draw_vertical_21(g, shadow_pen, bounds_rect);

            draw_horizontal_1(g, highlight_pen, bounds_rect);
            if (ShadowShow)
                draw_horizontal_2(g, shadow_pen, bounds_rect);
            if (ShadowShow)
                draw_horizontal_3(g, shadow_pen, bounds_rect);

            draw_vertical_12(g, highlight_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_8(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            draw_vertical_11(g, highlight_pen, bounds_rect);
            draw_vertical_21(g, highlight_pen, bounds_rect);

            draw_horizontal_1(g, highlight_pen, bounds_rect);
            draw_horizontal_2(g, highlight_pen, bounds_rect);
            draw_horizontal_3(g, highlight_pen, bounds_rect);

            draw_vertical_12(g, highlight_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_9(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen) {
            draw_vertical_11(g, highlight_pen, bounds_rect);
            if (ShadowShow)
                draw_vertical_21(g, shadow_pen, bounds_rect);

            draw_horizontal_1(g, highlight_pen, bounds_rect);
            draw_horizontal_2(g, highlight_pen, bounds_rect);
            draw_horizontal_3(g, highlight_pen, bounds_rect);

            draw_vertical_12(g, highlight_pen, bounds_rect);
            draw_vertical_22(g, highlight_pen, bounds_rect);
        }
        private void draw_split(Graphics g, SolidBrush highlight_sb, RectangleF bounds_rect) {
            RectangleF top_rect = new RectangleF(bounds_rect.X + (bounds_rect.Width - LineWidth) / 2, bounds_rect.Y + (bounds_rect.Height / 2 - LineWidth) / 2, LineWidth, LineWidth);
            RectangleF bottom_rect = new RectangleF(bounds_rect.X + (bounds_rect.Width - LineWidth) / 2, bounds_rect.Y + bounds_rect.Height / 2 + (bounds_rect.Height / 2 - LineWidth) / 2, LineWidth, LineWidth);
            g.FillEllipse(highlight_sb, top_rect);
            g.FillEllipse(highlight_sb, bottom_rect);
        }

        /// <summary>
        /// 绘制数字
        /// </summary>
        /// <param name="g"></param>
        /// <param name="highlight_pen">数字高亮颜色</param>
        /// <param name="bounds_rect">数字的rect</param>
        /// <param name="shadow_pen">数字阴影颜色</param>
        /// <param name="num">数字</param>
        private void draw_num(Graphics g, Pen highlight_pen, RectangleF bounds_rect, Pen shadow_pen, int num) {
            switch (num) {
                case 0: {
                        draw_0(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 1: {
                        draw_1(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 2: {
                        draw_2(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 3: {
                        draw_3(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 4: {
                        draw_4(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 5: {
                        draw_5(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 6: {
                        draw_6(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 7: {
                        draw_7(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 8: {
                        draw_8(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
                case 9: {
                        draw_9(g, highlight_pen, bounds_rect, shadow_pen);
                        break;
                    }
            }
        }
        #endregion

        #endregion

        #region 类

        /// <summary>
        /// 时间更改事件参数
        /// </summary>
        [Description("时间更改事件参数")]
        public class ValueChangedEventArgs : EventArgs {
            /// <summary>
            /// 时间值
            /// </summary>
            [Description("时间值")]
            public DateTime Value { get; set; }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 时间显示格式
        /// </summary>
        [Description("时间显示格式")]
        public enum NumberTimeFormats {
            /// <summary>
            /// 时
            /// </summary>
            Hour,
            /// <summary>
            /// 时分
            /// </summary>
            HourMinute,
            /// <summary>
            /// 时分秒
            /// </summary>
            HourMinuteSecond,
            /// <summary>
            /// 时分秒毫秒
            /// </summary>
            HourMinuteSecondMillisecond,
        }

        #endregion

    }
}
