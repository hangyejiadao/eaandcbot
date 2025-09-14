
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

using System.Collections;
using System.ComponentModel;
using System.Drawing.Design;
using System.Drawing.Drawing2D;

using DoubleOilHedge.UI.hml.Design;

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// Chart分析图控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("Chart分析图控件")]
    [DefaultProperty("ColorItems")]
    [Designer(typeof(DottedLineBorderExtDesigner))]
    public class ChartExt : Control {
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

        private bool borderShow = false;
        /// <summary>
        ///是否显示边框
        /// </summary>
        [DefaultValue(false)]
        [Description("是否显示边框")]
        public bool BorderShow {
            get { return borderShow; }
            set {
                if (borderShow == value)
                    return;
                borderShow = value;
                Invalidate();
            }
        }

        private Color borderColor = Color.FromArgb(192, 192, 192);
        /// <summary>
        /// 边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "192, 192, 192")]
        [Description("边框颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BorderColor {
            get { return borderColor; }
            set {
                if (borderColor == value)
                    return;
                borderColor = value;
                Invalidate();
            }
        }

        private ChartColorType colorType = ChartColorType.Normal;
        /// <summary>
        /// 线区域背景颜色类型
        /// </summary>
        [DefaultValue(ChartColorType.Normal)]
        [Description("线区域背景颜色类型")]
        public ChartColorType ColorType {
            get { return colorType; }
            set {
                if (colorType == value)
                    return;
                colorType = value;
                Invalidate();
            }
        }

        private int colorItemsOpacity = 200;
        /// <summary>
        /// 线区域背景颜色级别透明度
        /// </summary>
        [DefaultValue(200)]
        [Description("线区域背景颜色级别透明度")]
        public int ColorItemsOpacity {
            get { return colorItemsOpacity; }
            set {
                if (colorItemsOpacity == value || value < 0 || value > 255)
                    return;
                colorItemsOpacity = value;
                Invalidate();
            }
        }

        private ColorItemCollection colorItemCollection;
        /// <summary>
        /// 线区域背景颜色级别配置集合
        /// </summary>
        [Description("线区域背景颜色级别配置集合")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ColorItemCollection ColorItems {
            get {
                if (colorItemCollection == null)
                    colorItemCollection = new ColorItemCollection(this);
                return colorItemCollection;
            }
        }

        #region 网格

        private int gridsWidthIntervalPixel = 15;
        /// <summary>
        /// 网格宽度间隔像素
        /// </summary>
        [DefaultValue(15)]
        [Description("网格宽度间隔像素")]
        public int GridsWidthIntervalPixel {
            get { return gridsWidthIntervalPixel; }
            set {
                if (gridsWidthIntervalPixel == value)
                    return;
                gridsWidthIntervalPixel = value;
                Invalidate();
            }
        }

        private int gridsHeightIntervalPixel = 15;
        /// <summary>
        /// 网格高度间隔像素
        /// </summary>
        [DefaultValue(15)]
        [Description("网格高度间隔像素")]
        public int GridsHeightIntervalPixel {
            get { return gridsHeightIntervalPixel; }
            set {
                if (gridsHeightIntervalPixel == value)
                    return;
                gridsHeightIntervalPixel = value;
                Invalidate();
            }
        }

        private Color gridsColor = Color.Gainsboro;
        /// <summary>
        /// 网格颜色
        /// </summary>
        [DefaultValue(typeof(Color), "Gainsboro")]
        [Description("网格颜色")]
        public Color GridsColor {
            get { return gridsColor; }
            set {
                if (gridsColor == value)
                    return;
                gridsColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 鼠标线

        private bool hLineShow = true;
        /// <summary>
        /// 是否显示横向鼠标线
        /// </summary>
        [DefaultValue(true)]
        [Description("是否显示横向鼠标线")]
        public bool HLineShow {
            get { return hLineShow; }
            set {
                if (hLineShow == value)
                    return;
                hLineShow = value;
                Invalidate();
            }
        }

        private Color hLineColor = Color.FromArgb(200, 147, 112, 219);
        /// <summary>
        /// 横向鼠标线颜色
        /// </summary>
        [DefaultValue(typeof(Color), "200, 147, 112, 219")]
        [Description("横向鼠标线颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color HLineColor {
            get { return hLineColor; }
            set {
                if (hLineColor == value)
                    return;
                hLineColor = value;
                Invalidate();
            }
        }

        private bool vLineShow = true;
        /// <summary>
        /// 是否显示纵向鼠标线
        /// </summary>
        [DefaultValue(true)]
        [Description("是否显示纵向鼠标线")]
        public bool VLineShow {
            get { return vLineShow; }
            set {
                if (vLineShow == value)
                    return;
                vLineShow = value;
                Invalidate();
            }
        }

        private Color vLineColor = Color.FromArgb(200, 147, 112, 219);
        /// <summary>
        /// 横鼠标向线颜色
        /// </summary>
        [DefaultValue(typeof(Color), "200, 147, 112, 219")]
        [Description("渐变结束颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color VLineColor {
            get { return vLineColor; }
            set {
                if (vLineColor == value)
                    return;
                vLineColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 线区

        /// <summary>
        /// 线区边界厚度
        /// </summary>
        [DefaultValue(2)]
        [Description("线区边界厚度")]
        public int LineThickness {
            get { return lineThickness; }
            set {
                if (lineThickness == value)
                    return;
                lineThickness = value;
                Invalidate();
            }
        }

        private Color lineBackColor = Color.FromArgb(151, 147, 112, 219);
        /// <summary>
        /// 线区域背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "151, 147, 112, 219")]
        [Description("线区域背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LineBackColor {
            get { return lineBackColor; }
            set {
                if (lineBackColor == value)
                    return;
                lineBackColor = value;
                Invalidate();
            }
        }
        private int lineThickness = 2;

        private Color lineColor = Color.FromArgb(147, 112, 219);
        /// <summary>
        /// 线区边界颜色
        /// </summary>
        [DefaultValue(typeof(Color), "147, 112, 219")]
        [Description("线区边界颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LineColor {
            get { return lineColor; }
            set {
                if (lineColor == value)
                    return;
                lineColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 圆点

        private bool lineDotShow = false;
        /// <summary>
        /// 是否显示线上圆点
        /// </summary>
        [DefaultValue(false)]
        [Description("是否显示线上圆点")]
        public bool LineDotShow {
            get { return lineDotShow; }
            set {
                if (lineDotShow == value)
                    return;
                lineDotShow = value;
                Invalidate();
            }
        }

        private int lineDotRadius = 3;
        /// <summary>
        /// 线上圆点半径
        /// </summary>
        [DefaultValue(3)]
        [Description("线上圆点半径")]
        public int LineDotRadius {
            get { return lineDotRadius; }
            set {
                if (lineDotRadius == value)
                    return;
                lineDotRadius = value;
                Invalidate();
            }
        }

        private Color lineDotColor = Color.FromArgb(147, 112, 219);
        /// <summary>
        /// 线上圆点颜色
        /// </summary>
        [DefaultValue(typeof(Color), "147, 112, 219")]
        [Description("线上圆点颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LineDotColor {
            get { return lineDotColor; }
            set {
                if (lineDotColor == value)
                    return;
                lineDotColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 提示

        private bool tipShow = false;
        /// <summary>
        /// 是否显示提示
        /// </summary>
        [DefaultValue(false)]
        [Description("是否显示提示")]
        public bool TipShow {
            get { return tipShow; }
            set {
                if (tipShow == value)
                    return;
                tipShow = value;
                Invalidate();
            }
        }

        private Color tipBackColor = Color.FromArgb(151, 147, 112, 219);
        /// <summary>
        /// 提示背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "151, 147, 112, 219")]
        [Description("提示背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TipBackColor {
            get { return tipBackColor; }
            set {
                if (tipBackColor == value)
                    return;
                tipBackColor = value;
                Invalidate();
            }
        }

        private Font tipFont = new Font("宋体", 11);
        /// <summary>
        /// 提示字体
        /// </summary>
        [DefaultValue(typeof(Font), "宋体, 11pt")]
        [Description("提示字体")]
        public Font TipFont {
            get { return tipFont; }
            set {
                if (tipFont == value)
                    return;
                tipFont = value;
                Invalidate();
            }
        }

        private Color tipColor = Color.FromArgb(64, 64, 64);
        /// <summary>
        /// 提示字体颜色
        /// </summary>
        [DefaultValue(typeof(Color), "64, 64, 64")]
        [Description("提示字体颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TipColor {
            get { return tipColor; }
            set {
                if (tipColor == value)
                    return;
                tipColor = value;
                Invalidate();
            }
        }

        #endregion

        #endregion

        #region 重写属性

        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public override Color BackColor {
            get {
                return base.BackColor;
            }
            set {
                base.BackColor = value;
            }
        }

        protected override Size DefaultSize {
            get {
                return new Size(300, 150); ;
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

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        private ArrayList pathpoints = new ArrayList();

        private Point movepoint = new Point(0, 0);//鼠标坐标

        private bool enterLeave = false;//鼠标状态

        #endregion

        public ChartExt() {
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rectf = new RectangleF(0, 0, ClientRectangle.Width - 1, ClientRectangle.Height - 1);

            #region 网格

            Pen grids_pen = new Pen(GridsColor);
            g.DrawRectangle(grids_pen, rectf.X, rectf.Y, rectf.Width, rectf.Height);//外边框

            int r_count = (int)Math.Ceiling(rectf.Height / GridsHeightIntervalPixel);//行线
            for (int i = r_count - 1; i > -1; i--) {
                float y = rectf.Height - GridsHeightIntervalPixel * i;
                g.DrawLine(grids_pen, 0, y, rectf.Width, y);
            }

            int c_count = (int)Math.Ceiling(rectf.Width / GridsWidthIntervalPixel);//列线
            c_count++;
            for (int i = 0; i < c_count; i++) {
                float x = GridsWidthIntervalPixel * i;
                g.DrawLine(grids_pen, x, 0, x, rectf.Height);
            }
            grids_pen.Dispose();

            #endregion

            #region 线

            if (pathpoints.Count < 2) {
                goto border;
            }

            #region 线区坐标
            float max = -1;
            float sum = 0;
            Point[] points = new Point[pathpoints.Count];
            for (int i = 0; i < pathpoints.Count; i++) {
                if ((float)pathpoints[i] > max)
                    max = (float)pathpoints[i];
                sum += (float)pathpoints[i];
                points[i] = new Point((int)(rectf.Width - i * GridsWidthIntervalPixel), (int)(rectf.Height - rectf.Height * (float)pathpoints[i]));
            }
            #endregion

            #region 线区
            GraphicsPath line_gp = new GraphicsPath();
            GraphicsPath lineback_gp = new GraphicsPath();
            line_gp.AddCurve(points, 0.5f);
            lineback_gp.AddCurve(points, 0.5f);
            lineback_gp.AddLine(points[pathpoints.Count - 1].X, ClientRectangle.Height, points[0].X, ClientRectangle.Height);

            Pen line_pen = new Pen(LineColor, LineThickness);
            Brush lineback_sb = null;
            LinearGradientBrush lineback_lgb = null;
            if (ColorType == ChartColorType.Normal) {
                lineback_sb = new SolidBrush(LineBackColor);
            } else {
                Color[] colors = new Color[ColorItems.Count];
                float[] interval = new float[ColorItems.Count];
                for (int i = 0; i < ColorItems.Count; i++) {
                    colors[i] = Color.FromArgb(ColorItemsOpacity, ColorItems[i].Color);
                    interval[i] = ColorItems[i].Position;
                }
                //Positions开始值必须为0,结束值必须为1
                interval[0] = 0.0f;
                interval[ColorItems.Count - 1] = 1.0f;
                lineback_lgb = new LinearGradientBrush(ClientRectangle, Color.Transparent, Color.Transparent, 270);
                lineback_lgb.InterpolationColors = new ColorBlend() { Colors = colors, Positions = interval };
            }

            g.FillPath(ColorType == ChartColorType.Normal ? lineback_sb : lineback_lgb, lineback_gp);
            g.DrawPath(line_pen, line_gp);
            line_gp.Dispose();
            lineback_gp.Dispose();
            line_pen.Dispose();
            if (lineback_sb != null)
                lineback_sb.Dispose();
            if (lineback_lgb != null)
                lineback_lgb.Dispose();
            #endregion

            #region 点
            if (LineDotShow) {
                SolidBrush linedot_sb = new SolidBrush(LineDotColor);
                for (int i = 0; i < points.Count(); i++) {
                    g.FillEllipse(linedot_sb, new Rectangle(points[i].X - LineDotRadius, points[i].Y - LineDotRadius, LineDotRadius * 2, LineDotRadius * 2));
                }
            }
            #endregion

            #region 提示
            if (TipShow) {
                SizeF max_size = g.MeasureString("当前最大峰值:100%", TipFont);
                string max_str = string.Format("当前最大峰值:{0}%", (int)(max * rectf.Height));
                Rectangle max_rect = new Rectangle(10, 10, (int)max_size.Width + 1, (int)max_size.Height);
                SolidBrush max_sb = new SolidBrush(TipColor);
                SolidBrush maxback_sb = new SolidBrush(TipBackColor);
                g.FillRectangle(maxback_sb, max_rect);
                g.DrawString(max_str, tipFont, max_sb, max_rect);


                string avg_str = string.Format("当前平均峰值:{0}%", (int)(sum / pathpoints.Count * 100));
                Rectangle avg_rect = new Rectangle(10, 10 + (int)max_size.Height + 10, (int)max_size.Width + 1, (int)max_size.Height);
                g.FillRectangle(maxback_sb, avg_rect);
                g.DrawString(avg_str, tipFont, max_sb, avg_rect);
                max_sb.Dispose();
                maxback_sb.Dispose();
            }
            #endregion

            #endregion

            #region 鼠标线、鼠标值

            if (enterLeave && movepoint != null) {
                #region 鼠标线

                if (HLineShow) {
                    Pen h_pen = new Pen(HLineColor);
                    g.DrawLine(h_pen, 0, movepoint.Y, ClientRectangle.Width, movepoint.Y);
                    h_pen.Dispose();
                }
                if (vLineShow) {
                    Pen v_pen = new Pen(VLineColor);
                    g.DrawLine(v_pen, movepoint.X, 0, movepoint.X, Height);
                    v_pen.Dispose();
                }

                #endregion

                #region 鼠标值
                string str = string.Format("{0}%", (int)((rectf.Height - movepoint.Y) / rectf.Height * 100));
                SolidBrush str_sb = new SolidBrush(TipColor);
                SizeF s = g.MeasureString(str, TipFont);

                Rectangle str_rect = new Rectangle(movepoint.X + 5, movepoint.Y - (int)s.Height - 5, (int)s.Width, (int)s.Height);
                if (str_rect.Right > ClientRectangle.Width) {
                    str_rect.X = movepoint.X - str_rect.Width - 5;
                }
                if (str_rect.Y < 0) {
                    str_rect.Y = movepoint.Y + 20 + 5;
                }

                SolidBrush back_sb = new SolidBrush(TipBackColor);
                g.FillRectangle(back_sb, str_rect);
                g.DrawString(str, tipFont, str_sb, str_rect.X, str_rect.Y);
                back_sb.Dispose();
                str_sb.Dispose();

                #endregion
            }

        #endregion

        border:
            #region 边框
            if (BorderShow) {
                Pen border_pen = new Pen(BorderColor, 1);
                g.DrawRectangle(border_pen, ClientRectangle.X, ClientRectangle.Y, ClientRectangle.Width - 1, ClientRectangle.Height - 1);

                if (border_pen != null)
                    border_pen.Dispose();
            }

            #endregion
        }

        protected override void OnMouseEnter(EventArgs e) {
            base.OnMouseEnter(e);

            enterLeave = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);

            enterLeave = false;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if (e.Location != movepoint) {
                movepoint = e.Location;
                Invalidate();
            }
        }

        #endregion

        #region 公开方法

        /// <summary>
        /// 添加路径值
        /// </summary>
        /// <param name="value"></param>
        public void AddPathPoint(float value) {
            ArrayList new_pathpoints = new ArrayList();
            new_pathpoints.Add(value);
            for (int i = 0; i < pathpoints.Count; i++) {
                if (ClientRectangle.Width - i * GridsWidthIntervalPixel >= 0) {
                    new_pathpoints.Add(pathpoints[i]);
                } else {
                    break;
                }
            }
            pathpoints = new_pathpoints;
            Invalidate();
        }

        #endregion

        #region 类

        /// <summary>
        /// 线区域背景颜色级别配置集合
        /// </summary>
        [Description("线区域背景颜色级别配置集合")]
        [Editor(typeof(CollectionEditorExt), typeof(UITypeEditor))]
        public sealed class ColorItemCollection : IList, ICollection, IEnumerable {
            private ArrayList colorItemList = new ArrayList();
            private ChartExt owner;

            public ColorItemCollection(ChartExt owner) {
                this.owner = owner;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                ColorItem[] listArray = new ColorItem[colorItemList.Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (ColorItem)colorItemList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(colorItemList[i], i + index);
                }
            }

            public int Count {
                get {
                    return colorItemList.Count;
                }
            }

            public bool IsSynchronized {
                get {
                    return false;
                }
            }

            public object SyncRoot {
                get {
                    return this;
                }
            }

            #endregion

            #region IList

            public int Add(object value) {
                if (!(value is ColorItem)) {
                    throw new ArgumentException("ColorItem");
                }
                return Add((ColorItem)value);
            }

            public int Add(ColorItem item) {
                colorItemList.Add(item);
                owner.Invalidate();
                return Count - 1;
            }

            public void Clear() {
                colorItemList.Clear();
                owner.Invalidate();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is ColorItem) {
                    return Contains((ColorItem)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is ColorItem) {
                    return colorItemList.IndexOf(item);
                }
                return -1;
            }

            public void Insert(int index, object value) {
                throw new NotImplementedException();
            }

            public bool IsFixedSize {
                get { return false; }
            }

            public bool IsReadOnly {
                get { return false; }
            }

            public void Remove(object value) {
                if (!(value is ColorItem)) {
                    throw new ArgumentException("ColorItem");
                }
                Remove((ColorItem)value);
            }

            public void Remove(ColorItem item) {
                colorItemList.Remove(item);
                owner.Invalidate();
            }

            public void RemoveAt(int index) {
                colorItemList.RemoveAt(index);
                owner.Invalidate();
            }

            public ColorItem this[int index] {
                get {
                    return (ColorItem)colorItemList[index];
                }
                set {
                    colorItemList[index] = value;
                }
            }

            object IList.this[int index] {
                get {
                    return colorItemList[index];
                }
                set {
                    colorItemList[index] = (ColorItem)value;
                }
            }

            #endregion

        }

        /// <summary>
        /// 线区域背景颜色级别配置
        /// </summary>
        [Description("线区域背景颜色级别配置")]
        public class ColorItem {
            private float position = 0f;
            /// <summary>
            ///渐变值0-1
            /// </summary>
            [DefaultValue(0f)]
            [Description("渐变值0-1")]
            public float Position {
                get { return position; }
                set {
                    if (position == value || value < 0 || value > 1)
                        return;
                    position = value;
                }
            }

            private Color color = Color.Empty;
            /// <summary>
            /// 渐变值对应渐变颜色
            /// </summary>
            [DefaultValue(typeof(Color), "Empty")]
            [Description("渐变值对应渐变颜色")]
            public Color Color {
                get { return color; }
                set {
                    if (color == value)
                        return;
                    color = value;
                }
            }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 线区域背景颜色类型
        /// </summary>
        [Description("线区域背景颜色类型")]
        public enum ChartColorType {
            /// <summary>
            /// 正常
            /// </summary>
            Normal,
            /// <summary>
            /// 渐变
            /// </summary>
            Gradient
        }

        #endregion
    }

}
