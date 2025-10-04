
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
using System.ComponentModel.Design;
using System.Drawing.Design;
using System.Drawing.Drawing2D;

using DoubleOilHedge.UI.hml.Commom;
using DoubleOilHedge.UI.hml.Design;

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// 多点滑块滑杆控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("多点滑块滑杆控件")]
    [DefaultProperty("Items")]
    [DefaultEvent("ValueChanged")]
    [Designer(typeof(DottedLineBorderExtDesigner))]
    public class MultidropSlideBarExt : Control {
        #region 新增事件

        public delegate void ValueChangedEventHandler(object sender, ValueChangedEventArgs e);

        private event ValueChangedEventHandler valueChanged;
        /// <summary>
        /// 滑块选项值更改事件
        /// </summary>
        [Description("滑块选项值更改事件")]
        public event ValueChangedEventHandler ValueChanged {
            add { valueChanged += value; }
            remove { valueChanged -= value; }
        }

        public delegate void GlobalEventHandler(object sender, GlobalValueChangedEventArgs e);

        private event GlobalEventHandler globalValueChanged;
        /// <summary>
        /// 滑块选项值更改事件参数(根据全局值修改)
        /// </summary>
        [Description("滑块选项值更改事件参数(根据全局值修改)")]
        public event GlobalEventHandler GlobalValueChanged {
            add { globalValueChanged += value; }
            remove { globalValueChanged -= value; }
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

        private SlideOrientation orientation = SlideOrientation.HorizontalBottom;
        /// <summary>
        /// 滑块方向位置
        /// </summary>
        [DefaultValue(SlideOrientation.HorizontalBottom)]
        [Description("滑块方向位置")]
        public SlideOrientation Orientation {
            get { return orientation; }
            set {
                if (orientation == value)
                    return;
                orientation = value;
                InitializeMultidropSlideBarRectangle();
                Invalidate();
            }
        }

        private Color activateColor = Color.FromArgb(128, 128, 128);
        /// <summary>
        /// 控件激活的虚线框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "128, 128, 128")]
        [Description("控件激活的虚线框颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color ActivateColor {
            get { return activateColor; }
            set {
                if (activateColor == value)
                    return;
                activateColor = value;
                Invalidate();
            }
        }

        private Color slideLockNormalBackColor = Color.FromArgb(115, 255, 255, 255);
        /// <summary>
        /// 滑块锁定背景颜色（正常）
        /// </summary>
        [DefaultValue(typeof(Color), "115, 255, 255, 255")]
        [Description(" 滑块锁定背景颜色（正常）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SlideLockNormalBackColor {
            get { return slideLockNormalBackColor; }
            set {
                if (slideLockNormalBackColor == value)
                    return;
                slideLockNormalBackColor = value;
                Invalidate();
            }
        }

        private Color slideLockDisableBackColor = Color.FromArgb(128, 128, 128);
        /// <summary>
        /// 滑块锁定背景颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "128, 128, 128")]
        [Description(" 滑块锁定背景颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SlideLockDisableBackColor {
            get { return slideLockDisableBackColor; }
            set {
                if (slideLockDisableBackColor == value)
                    return;
                slideLockDisableBackColor = value;
                Invalidate();
            }
        }

        private int slidePadding = 6;
        /// <summary>
        /// 控件边距
        /// </summary>
        [DefaultValue(6)]
        [Description("控件边距")]
        public int SlidePadding {
            get { return slidePadding; }
            set {
                if (slidePadding == value || value < 0)
                    return;
                slidePadding = value;
                InitializeMultidropSlideBarRectangle();
                Invalidate();
            }
        }

        private int border = 0;
        /// <summary>
        /// 控件边框
        /// </summary>
        [DefaultValue(0)]
        [Description("控件边框")]
        public int Border {
            get { return border; }
            set {
                if (border == value || value < 0)
                    return;
                border = value;
                Invalidate();
            }
        }

        private Color borderColor = Color.FromArgb(128, 128, 128);
        /// <summary>
        /// 控件边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "128, 128, 128")]
        [Description("控件边框颜色")]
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

        private float scrollInterval = 1f;
        /// <summary>
        /// 鼠标滚轮或键盘上下键移动间隔值
        /// </summary>
        [DefaultValue(1f)]
        [Description("鼠标滚轮或键盘上下键移动间隔值")]
        public float ScrollInterval {
            get { return scrollInterval; }
            set {
                if (scrollInterval == value || value < 0)
                    return;
                scrollInterval = value;
            }
        }

        private float maxValue = 100f;
        /// <summary>
        /// 最大值
        /// </summary>
        [DefaultValue(100f)]
        [Description("最大值")]
        public float MaxValue {
            get { return maxValue; }
            set {
                if (maxValue == value || value < minValue)
                    return;
                maxValue = value;
                Invalidate();
            }
        }

        private float minValue = 0f;
        /// <summary>
        /// 最小值
        /// </summary>
        [DefaultValue(0f)]
        [Description("最小值")]
        public float MinValue {
            get { return minValue; }
            set {
                if (minValue == value || value > maxValue)
                    return;
                minValue = value;
                Invalidate();
            }
        }


        private MultidropSlideBarColorItemCollection multidropSlideBarColorItemCollection;
        /// <summary>
        /// 滑块条颜色级别配置集合
        /// </summary>
        [DefaultValue(null)]
        [Description("滑块条颜色级别配置集合")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public MultidropSlideBarColorItemCollection BarColorItems {
            get {
                if (multidropSlideBarColorItemCollection == null)
                    multidropSlideBarColorItemCollection = new MultidropSlideBarColorItemCollection(this);
                return multidropSlideBarColorItemCollection;
            }
        }

        private MultidropSlideBarColorItemCollection multidropSlideBarProgressColorItemCollection;
        /// <summary>
        /// 滑块条进度颜色级别配置集合
        /// </summary>
        [DefaultValue(null)]
        [Description("滑块条进度颜色级别配置集合")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public MultidropSlideBarColorItemCollection BarProgressColorItems {
            get {
                if (multidropSlideBarProgressColorItemCollection == null)
                    multidropSlideBarProgressColorItemCollection = new MultidropSlideBarColorItemCollection(this);
                return multidropSlideBarProgressColorItemCollection;
            }
        }

        #region 滑条

        private int slideBarThickness = 8;
        /// <summary>
        /// 滑条背景大小
        /// </summary>
        [DefaultValue(8)]
        [Description("滑条背景大小")]
        public int SlideBarThickness {
            get { return slideBarThickness; }
            set {
                if (slideBarThickness == value || value < 0)
                    return;
                slideBarThickness = value;
                Invalidate();
            }
        }

        private bool slideBarRadius = true;
        /// <summary>
        /// 背景是否为圆角
        /// </summary>
        [DefaultValue(true)]
        [Description("背景是否为圆角")]
        public bool SlideBarRadius {
            get { return slideBarRadius; }
            set {
                if (slideBarRadius == value)
                    return;
                slideBarRadius = value;
                Invalidate();
            }
        }

        private Color slideBarNormalBackColor = Color.FromArgb(76, 240, 128, 128);
        /// <summary>
        /// 滑条背景颜色（正常）
        /// </summary>
        [DefaultValue(typeof(Color), "76, 240, 128, 128")]
        [Description("滑条背景颜色（正常）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SlideBarNormalBackColor {
            get { return slideBarNormalBackColor; }
            set {
                if (slideBarNormalBackColor == value)
                    return;
                slideBarNormalBackColor = value;
                Invalidate();
            }
        }

        private Color slideBarDisableBackColor = Color.FromArgb(224, 224, 224);
        /// <summary>
        /// 滑条背景颜色（禁止）
        /// </summary>
        [Browsable(true)]
        [DefaultValue(typeof(Color), "224, 224, 224")]
        [Description("滑条背景颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SlideBarDisableBackColor {
            get { return slideBarDisableBackColor; }
            set {
                if (slideBarDisableBackColor == value)
                    return;
                slideBarDisableBackColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 滑块

        private int slideWidth = 20;
        /// <summary>
        /// 滑块宽度
        /// </summary>
        [DefaultValue(20)]
        [Description("滑块宽度")]
        public int SlideWidth {
            get { return slideWidth; }
            set {
                if (slideWidth == value || value < 0)
                    return;
                slideWidth = value;
                InitializeMultidropSlideBarRectangle();
                Invalidate();
            }
        }

        private int slideHeight = 20;
        /// <summary>
        /// 滑块高度
        /// </summary>
        [DefaultValue(20)]
        [Description("滑块高度")]
        public int SlideHeight {
            get { return slideHeight; }
            set {
                if (slideHeight == value || value < 0)
                    return;
                slideHeight = value;
                InitializeMultidropSlideBarRectangle();
                Invalidate();
            }
        }

        private int slideRadius = 10;
        /// <summary>
        /// 滑块圆角大小
        /// </summary>
        [DefaultValue(10)]
        [Description("滑块圆角大小")]
        public int SlideRadius {
            get { return slideRadius; }
            set {
                if (slideRadius == value || value < 0)
                    return;
                slideRadius = value;
                InitializeMultidropSlideBarRectangle();
                Invalidate();
            }
        }

        private Color slideNormalBackColor = Color.FromArgb(255, 128, 128);
        /// <summary>
        /// 滑块背景颜色（正常）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 128, 128")]
        [Description("滑块背景颜色（正常）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SlideNormalBackColor {
            get { return slideNormalBackColor; }
            set {
                if (slideNormalBackColor == value)
                    return;
                slideNormalBackColor = value;
                Invalidate();
            }
        }

        private Color slideDisableBackColor = Color.FromArgb(192, 192, 192);
        /// <summary>
        /// 滑块背景颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "192, 192, 192")]
        [Description("滑块背景颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SlideDisableBackColor {
            get { return slideDisableBackColor; }
            set {
                if (slideDisableBackColor == value)
                    return;
                slideDisableBackColor = value;
                Invalidate();
            }
        }

        private MultidropSlideBarItemCollection multidropSlideBarItemCollection;
        /// <summary>
        /// 滑块选项集合
        /// </summary>
        [DefaultValue(null)]
        [Description("滑块选项集合")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public MultidropSlideBarItemCollection Items {
            get {
                if (multidropSlideBarItemCollection == null)
                    multidropSlideBarItemCollection = new MultidropSlideBarItemCollection(this);
                return multidropSlideBarItemCollection;
            }
        }

        #endregion

        #region 滑块进度

        private Color slideProgressNormalBackColor = Color.FromArgb(175, 240, 128, 128);
        /// <summary>
        /// 滑块进度背景颜色(仅限于只有一个滑块)（正常）
        /// </summary>
        [DefaultValue(typeof(Color), "175, 240, 128, 128")]
        [Description("滑块进度背景颜色(仅限于只有一个滑块)（正常）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SlideProgressNormalBackColor {
            get { return slideProgressNormalBackColor; }
            set {
                if (slideProgressNormalBackColor == value)
                    return;
                slideProgressNormalBackColor = value;
                Invalidate();
            }
        }

        private Color slideProgressDisableBackColor = Color.FromArgb(128, 128, 128);
        /// <summary>
        /// 滑块进度背景颜色(仅限于只有一个滑块)（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "128, 128, 128")]
        [Description("滑块进度背景颜色(仅限于只有一个滑块)（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color SlideProgressDisableBackColor {
            get { return slideProgressDisableBackColor; }
            set {
                if (slideProgressDisableBackColor == value)
                    return;
                slideProgressDisableBackColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 提示信息

        private bool tipShow = true;
        /// <summary>
        /// 是否显示提示信息
        /// </summary>
        [DefaultValue(true)]
        [Description("是否显示提示信息")]
        public bool TipShow {
            get { return tipShow; }
            set {
                if (tipShow == value)
                    return;
                tipShow = value;
                Invalidate();
            }
        }

        private Font tipFont = new Font("宋体", 11, FontStyle.Regular);
        /// <summary>
        /// 提示信息字体
        /// </summary>
        [DefaultValue(typeof(Font), "宋体,11pt,style=Regular")]
        [Description("提示信息字体")]
        public Font TipFont {
            get { return tipFont; }
            set {
                if (tipFont == value)
                    return;
                tipFont = value;
                Invalidate();
            }
        }

        private Color tipNormalBackColor = Color.FromArgb(180, 255, 128, 128);
        /// <summary>
        /// 提示信息背景颜色（正常）
        /// </summary>
        [DefaultValue(typeof(Color), "180, 255, 128, 128")]
        [Description("提示信息背景颜色（正常）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TipNormalBackColor {
            get { return tipNormalBackColor; }
            set {
                if (tipNormalBackColor == value)
                    return;
                tipNormalBackColor = value;
                Invalidate();
            }
        }

        private Color tipDisableBackColor = Color.FromArgb(224, 224, 224);
        /// <summary>
        /// 提示信息背景颜色（禁止）
        /// </summary>
        [Browsable(true)]
        [DefaultValue(typeof(Color), "224, 224, 224")]
        [Description("提示信息背景颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TipDisableBackColor {
            get { return tipDisableBackColor; }
            set {
                if (tipDisableBackColor == value)
                    return;
                tipDisableBackColor = value;
                Invalidate();
            }
        }

        private Color tipNormalTextColor = Color.FromArgb(150, 255, 255, 255);
        /// <summary>
        /// 提示信息文本颜色（正常）
        /// </summary>
        [DefaultValue(typeof(Color), "150,255, 255, 255")]
        [Description("提示信息文本颜色（正常）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TipNormalTextColor {
            get { return tipNormalTextColor; }
            set {
                if (tipNormalTextColor == value)
                    return;
                tipNormalTextColor = value;
                Invalidate();
            }
        }

        private Color tipDisableTextColor = Color.FromArgb(128, 128, 128);
        /// <summary>
        /// 提示信息文本颜色（禁止）
        /// </summary>
        [Browsable(true)]
        [DefaultValue(typeof(Color), "128, 128, 128")]
        [Description("提示信息文本颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TipDisableTextColor {
            get { return tipDisableTextColor; }
            set {
                if (tipDisableTextColor == value)
                    return;
                tipDisableTextColor = value;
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
                return new Size(300, 60);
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
        /// 控件激活状态
        /// </summary>
        private bool activatedState = false;

        /// <summary>
        /// 控件激活状态选项索引
        /// </summary>
        private int activatedStateIndex = -1;

        /// <summary>
        /// 控件激活鼠标选中选项索引
        /// </summary>
        private int selectIndex = -1;

        /// <summary>
        /// 鼠标状态
        /// </summary>
        private SlideMoveStatus move_status = SlideMoveStatus.Leave;
        /// <summary>
        /// 鼠标坐标
        /// </summary>
        private Point move_point;

        #endregion

        public MultidropSlideBarExt() {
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
            Rectangle rectf = new Rectangle(SlidePadding, SlidePadding, ClientRectangle.Width - SlidePadding * 2, ClientRectangle.Height - SlidePadding * 2);

            #region 滑条

            #region
            if (Orientation == SlideOrientation.HorizontalTop || Orientation == SlideOrientation.HorizontalBottom) {
                int bar_back_x_start = rectf.X;
                int bar_back_x_end = rectf.Right;
                int bar_back_y = Orientation == SlideOrientation.HorizontalTop ? SlidePadding + SlideHeight / 2 : rectf.Bottom - SlideHeight / 2 - SlidePadding;

                if (BarColorItems.Count < 2) {
                    Pen bar_back_pen = new Pen(Enabled ? SlideBarNormalBackColor : SlideBarDisableBackColor, SlideBarThickness);
                    if (SlideBarRadius) {
                        bar_back_pen.StartCap = LineCap.Round;
                        bar_back_pen.EndCap = LineCap.Round;
                        bar_back_x_start += SlideBarThickness / 2;
                        bar_back_x_end -= SlideBarThickness / 2;
                    }
                    g.DrawLine(bar_back_pen, bar_back_x_start, bar_back_y, bar_back_x_end, bar_back_y);
                    bar_back_pen.Dispose();
                } else {
                    RectangleF bar_back_rectf = new RectangleF(bar_back_x_start, bar_back_y - SlideBarThickness / 2f, bar_back_x_end - bar_back_x_start, SlideBarThickness);
                    DrawBarLinearGradient(g, bar_back_rectf, true);
                }
            }
            #endregion
            #region
            else {
                int bar_back_x_start = rectf.Y;
                int bar_back_x_end = rectf.Bottom;
                int bar_back_y = Orientation == SlideOrientation.VerticalLeft ? SlidePadding + SlideWidth / 2 : rectf.Right - SlideWidth / 2 - SlidePadding;

                if (BarColorItems.Count < 2) {
                    Pen bar_back_pen = new Pen(Enabled ? SlideBarNormalBackColor : SlideBarDisableBackColor, SlideBarThickness);
                    if (SlideBarRadius) {
                        bar_back_pen.StartCap = LineCap.Round;
                        bar_back_pen.EndCap = LineCap.Round;
                        bar_back_x_start += SlideBarThickness / 2;
                        bar_back_x_end -= SlideBarThickness / 2;
                    }
                    g.DrawLine(bar_back_pen, bar_back_y, bar_back_x_start, bar_back_y, bar_back_x_end);
                    bar_back_pen.Dispose();
                } else {
                    RectangleF bar_back_rectf = new RectangleF(bar_back_y - SlideBarThickness / 2f, bar_back_x_start, SlideBarThickness, bar_back_x_end - bar_back_x_start);
                    DrawBarLinearGradient(g, bar_back_rectf, false);
                }
            }
            #endregion

            #endregion

            #region 滑条进度值
            if (Items.Count == 1) {
                #region
                if (Orientation == SlideOrientation.HorizontalTop || Orientation == SlideOrientation.HorizontalBottom) {
                    int bar_progress_x_start = rectf.X;
                    int bar_progress_x_end = (int)(Items[0].SlideRect.Right - Items[0].SlideRect.Width) + SlideWidth / 2;
                    int bar_progress_y = Orientation == SlideOrientation.HorizontalTop ? SlidePadding + SlideHeight / 2 : rectf.Bottom - SlideHeight / 2 - SlidePadding;

                    if (BarProgressColorItems.Count < 2) {
                        Pen bar_progress_pen = new Pen(Enabled ? SlideProgressNormalBackColor : SlideProgressDisableBackColor, SlideBarThickness);
                        if (SlideBarRadius) {
                            bar_progress_pen.StartCap = LineCap.Round;
                            bar_progress_x_start += SlideBarThickness / 2;
                        }
                        g.DrawLine(bar_progress_pen, bar_progress_x_start, bar_progress_y, bar_progress_x_end, bar_progress_y);
                        bar_progress_pen.Dispose();
                    } else {
                        RectangleF bar_progress_rectf = new RectangleF(bar_progress_x_start, bar_progress_y - SlideBarThickness / 2f, bar_progress_x_end - bar_progress_x_start, SlideBarThickness);
                        DrawProgressLinearGradient(g, bar_progress_rectf, true);
                    }
                }
                #endregion
                #region
                else {
                    int bar_progress_x_start = rectf.Bottom;
                    int bar_progress_x_end = (int)(Items[0].SlideRect.Bottom - Items[0].SlideRect.Height);
                    int bar_progress_y = Orientation == SlideOrientation.VerticalLeft ? SlidePadding + SlideWidth / 2 : rectf.Right - SlideWidth / 2 - SlidePadding;
                    if (BarProgressColorItems.Count < 2) {
                        Pen bar_progress_pen = new Pen(Enabled ? SlideProgressNormalBackColor : SlideProgressDisableBackColor, SlideBarThickness);
                        if (SlideBarRadius) {
                            bar_progress_pen.StartCap = LineCap.Round;
                            bar_progress_x_start -= SlideBarThickness / 2;
                        }
                        g.DrawLine(bar_progress_pen, bar_progress_y, bar_progress_x_start, bar_progress_y, bar_progress_x_end);
                        bar_progress_pen.Dispose();
                    } else {
                        RectangleF bar_progress_rectf = new RectangleF(bar_progress_y - SlideBarThickness / 2f, bar_progress_x_end, SlideBarThickness, bar_progress_x_start - bar_progress_x_end);
                        DrawProgressLinearGradient(g, bar_progress_rectf, false);
                    }
                }
                #endregion
            }
            #endregion

            #region  滑块
            SolidBrush slidebar_back_sb = new SolidBrush(Enabled ? SlideNormalBackColor : SlideDisableBackColor);

            SolidBrush lock_slide_sb = new SolidBrush(Enabled ? SlideLockNormalBackColor : SlideLockDisableBackColor);

            SolidBrush normal_slide_back_sb = null;
            SolidBrush normal_tip_back_sb = null;
            SolidBrush normal_tip_text_sb = null;
            Pen normal_tip_line_pen = null;

            SolidBrush disable_slide_back_sb = null;
            SolidBrush disable_tip_back_sb = null;
            SolidBrush disable_tip_text_sb = null;
            Pen disable_tip_line_pen = null;

            Pen activate_border_pen = null;

            SolidBrush commom_slide_back_sb = null;
            SolidBrush commom_tip_back_sb = null;
            SolidBrush commom_tip_text_sb = null;
            Pen commom_tip_line_pen = null;
            bool subitemsSlideBackBrush = false;
            bool subitemsTipBackBrush = false;
            bool subitemsTipTextBrush = false;
            bool subitemsTipLinePen = false;

            #region 全局颜色
            if (Enabled) {
                normal_slide_back_sb = new SolidBrush(SlideNormalBackColor);
                normal_tip_back_sb = new SolidBrush(TipNormalBackColor);
                normal_tip_text_sb = new SolidBrush(TipNormalTextColor);
                normal_tip_line_pen = new Pen(TipNormalBackColor, 2);

                activate_border_pen = new Pen(ActivateColor, 1) { DashStyle = DashStyle.Dash };
            } else {
                disable_slide_back_sb = new SolidBrush(SlideDisableBackColor);
                disable_tip_back_sb = new SolidBrush(TipDisableBackColor);
                disable_tip_text_sb = new SolidBrush(TipDisableTextColor);
                disable_tip_line_pen = new Pen(TipDisableBackColor, 2);
            }
            #endregion

            int line_area = 6;//连线区域大小
            for (int i = 0; i < Items.Count; i++) {
                #region 滑块
                if (Enabled) {
                    #region
                    if (Items[i].SlideNormalBackColor == Color.Empty) {
                        subitemsSlideBackBrush = false;
                        commom_slide_back_sb = normal_slide_back_sb;
                    } else {
                        subitemsSlideBackBrush = true;
                        commom_slide_back_sb = new SolidBrush(Items[i].SlideNormalBackColor);
                    }
                    #endregion
                } else {
                    #region
                    if (Items[i].SlideDisableBackColor == Color.Empty) {
                        subitemsSlideBackBrush = false;
                        commom_slide_back_sb = disable_slide_back_sb;
                    } else {
                        subitemsSlideBackBrush = true;
                        commom_slide_back_sb = new SolidBrush(Items[i].SlideDisableBackColor);
                    }
                    #endregion
                }

                RectangleF slide_rectf = new RectangleF(Items[i].SlideRect.X, Items[i].SlideRect.Y, Items[i].SlideRect.Width, Items[i].SlideRect.Height);
                GraphicsPath slide_gp = ControlCommom.TransformCircular(slide_rectf, SlideRadius);
                g.FillPath(commom_slide_back_sb, slide_gp);
                if (Enabled && activatedState && activatedStateIndex == i) {
                    g.DrawPath(activate_border_pen, slide_gp);
                }
                slide_gp.Dispose();

                #region 锁
                if (Items[i].SlideLock) {
                    float min_lock_diameter = Math.Min(Items[i].SlideRect.Width, Items[i].SlideRect.Height) / 3f;
                    RectangleF slide_lock_rectf = new RectangleF(Items[i].SlideRect.X + (Items[i].SlideRect.Width - min_lock_diameter) / 2f, Items[i].SlideRect.Y + (Items[i].SlideRect.Height - min_lock_diameter) / 2f, min_lock_diameter, min_lock_diameter);
                    g.FillEllipse(lock_slide_sb, slide_lock_rectf);
                }
                #endregion

                #region 释放
                if (subitemsSlideBackBrush && commom_slide_back_sb != null) {
                    commom_slide_back_sb.Dispose();
                    commom_slide_back_sb = null;
                }
                #endregion

                #endregion

                #region 计算提示信息的位置
                if (TipShow) {
                    string tooltiptext_str = Items[i].Value.ToString("F2");
                    Size tooltiptext_size = g.MeasureString(tooltiptext_str, TipFont, new SizeF()).ToSize();

                    Rectangle tooltipback_rect = new Rectangle(0, 0, tooltiptext_size.Width, tooltiptext_size.Height);
                    if (Orientation == SlideOrientation.HorizontalTop) {
                        tooltipback_rect.X = (int)Items[i].SlideRect.X + ((int)Items[i].SlideRect.Width - tooltipback_rect.Width) / 2;
                        if (tooltipback_rect.X < 0)
                            tooltipback_rect.X = 0;
                        tooltipback_rect.Y = (int)Items[i].SlideRect.Bottom + line_area;
                        if (i > 0 && tooltipback_rect.X < Items[i - 1].TipRect.Right + line_area) {
                            tooltipback_rect.X = Items[i - 1].TipRect.Right + line_area;
                        }
                    } else if (Orientation == SlideOrientation.HorizontalBottom) {
                        tooltipback_rect.X = (int)Items[i].SlideRect.X + ((int)Items[i].SlideRect.Width - tooltipback_rect.Width) / 2;
                        if (tooltipback_rect.X < 0)
                            tooltipback_rect.X = 0;
                        tooltipback_rect.Y = (int)Items[i].SlideRect.Y - line_area - tooltipback_rect.Height;
                        if (i > 0 && tooltipback_rect.X < Items[i - 1].TipRect.Right + line_area) {
                            tooltipback_rect.X = Items[i - 1].TipRect.Right + line_area;
                        }
                    } else if (Orientation == SlideOrientation.VerticalLeft) {
                        tooltipback_rect.X = (int)Items[i].SlideRect.Right + line_area;
                        tooltipback_rect.Y = (int)Items[i].SlideRect.Y + ((int)Items[i].SlideRect.Height - tooltipback_rect.Height) / 2;
                        if (tooltipback_rect.Y > rectf.Bottom - tooltipback_rect.Height)
                            tooltipback_rect.Y = rectf.Bottom - tooltipback_rect.Height;
                        if (i > 0 && tooltipback_rect.Y > Items[i - 1].TipRect.Y - line_area - tooltipback_rect.Height) {
                            tooltipback_rect.Y = Items[i - 1].TipRect.Y - line_area - tooltipback_rect.Height;
                        }
                    } else if (Orientation == SlideOrientation.VerticalRight) {
                        tooltipback_rect.X = (int)Items[i].SlideRect.X - line_area - tooltipback_rect.Width;
                        tooltipback_rect.Y = (int)Items[i].SlideRect.Y + ((int)Items[i].SlideRect.Height - tooltipback_rect.Height) / 2;
                        if (tooltipback_rect.Y > rectf.Bottom - tooltipback_rect.Height)
                            tooltipback_rect.Y = rectf.Bottom - tooltipback_rect.Height;
                        if (i > 0 && tooltipback_rect.Y > Items[i - 1].TipRect.Y - line_area - tooltipback_rect.Height) {
                            tooltipback_rect.Y = Items[i - 1].TipRect.Y - line_area - tooltipback_rect.Height;
                        }
                    }

                    Items[i].TipRect = tooltipback_rect;
                }
                #endregion
            }

            #region 提示信息
            if (TipShow) {
                for (int i = Items.Count - 1; i >= 0; i--) {
                    #region
                    if (Enabled) {
                        #region
                        if (Items[i].TipNormalBackColor == Color.Empty) {
                            subitemsTipBackBrush = false;
                            commom_tip_back_sb = normal_tip_back_sb;
                            subitemsTipLinePen = false;
                            commom_tip_line_pen = normal_tip_line_pen;
                        } else {
                            subitemsTipBackBrush = true;
                            commom_tip_back_sb = new SolidBrush(Items[i].TipNormalBackColor);
                            subitemsTipLinePen = true;
                            commom_tip_line_pen = new Pen(Items[i].TipNormalBackColor, 2);
                        }

                        if (Items[i].TipNormalTextColor == Color.Empty) {
                            subitemsTipTextBrush = false;
                            commom_tip_text_sb = normal_tip_text_sb;
                        } else {
                            subitemsTipTextBrush = true;
                            commom_tip_text_sb = new SolidBrush(Items[i].TipNormalTextColor);
                        }
                        #endregion
                    } else {
                        #region
                        if (Items[i].TipDisableBackColor == Color.Empty) {
                            subitemsTipBackBrush = false;
                            commom_tip_back_sb = disable_tip_back_sb;
                            subitemsTipLinePen = false;
                            commom_tip_line_pen = disable_tip_line_pen;
                        } else {
                            subitemsTipBackBrush = true;
                            commom_tip_back_sb = new SolidBrush(Items[i].TipDisableBackColor);
                            subitemsTipLinePen = true;
                            commom_tip_line_pen = new Pen(Items[i].TipDisableBackColor, 2);
                        }

                        if (Items[i].TipDisableTextColor == Color.Empty) {
                            subitemsTipTextBrush = false;
                            commom_tip_text_sb = disable_tip_text_sb;
                        } else {
                            subitemsTipTextBrush = true;
                            commom_tip_text_sb = new SolidBrush(Items[i].TipDisableTextColor);
                        }
                        #endregion
                    }
                    #endregion

                    #region
                    if (Orientation == SlideOrientation.HorizontalTop || Orientation == SlideOrientation.HorizontalBottom) {
                        if (i == Items.Count - 1) {
                            if (Items[i].TipRect.Right > rectf.Right)
                                Items[i].TipRect = new Rectangle(rectf.Right - Items[i].TipRect.Width, Items[i].TipRect.Y, Items[i].TipRect.Width, Items[i].TipRect.Height);
                        } else {
                            if (Items[i].TipRect.Right + line_area > Items[i + 1].TipRect.X)
                                Items[i].TipRect = new Rectangle(Items[i + 1].TipRect.X - Items[i].TipRect.Width - line_area, Items[i].TipRect.Y, Items[i].TipRect.Width, Items[i].TipRect.Height);
                        }

                        Items[i].Slidepoint = new PointF(Items[i].SlideRect.X + Items[i].SlideRect.Width / 2, Items[i].SlideRect.Bottom);
                        Items[i].TipPoint = new PointF(Items[i].TipRect.X + Items[i].TipRect.Width / 2, Items[i].TipRect.Y);
                        if (Orientation == SlideOrientation.HorizontalBottom) {
                            Items[i].Slidepoint = new PointF(Items[i].SlideRect.X + Items[i].SlideRect.Width / 2, Items[i].SlideRect.Y);
                            Items[i].TipPoint = new PointF(Items[i].TipRect.X + Items[i].TipRect.Width / 2, Items[i].TipRect.Bottom);
                        }
                    } else if (Orientation == SlideOrientation.VerticalLeft || Orientation == SlideOrientation.VerticalRight) {
                        if (i == Items.Count - 1) {
                            if (Items[i].TipRect.Y < rectf.Y)
                                Items[i].TipRect = new Rectangle(Items[i].TipRect.X, rectf.Y, Items[i].TipRect.Width, Items[i].TipRect.Height);
                        } else {
                            if (Items[i].TipRect.Y < Items[i + 1].TipRect.Bottom + line_area)
                                Items[i].TipRect = new Rectangle(Items[i].TipRect.X, Items[i + 1].TipRect.Bottom + line_area, Items[i].TipRect.Width, Items[i].TipRect.Height);
                        }

                        Items[i].Slidepoint = new PointF(Items[i].SlideRect.Right, Items[i].SlideRect.Bottom - Items[i].SlideRect.Height / 2);
                        Items[i].TipPoint = new PointF(Items[i].TipRect.Left, Items[i].TipRect.Bottom - Items[i].TipRect.Height / 2);
                        if (Orientation == SlideOrientation.VerticalRight) {
                            Items[i].Slidepoint = new PointF(Items[i].SlideRect.X, Items[i].SlideRect.Bottom - Items[i].SlideRect.Height / 2);
                            Items[i].TipPoint = new PointF(Items[i].TipRect.Right, Items[i].TipRect.Bottom - Items[i].TipRect.Height / 2);
                        }
                    }
                    #endregion

                    g.DrawLine(commom_tip_line_pen, Items[i].Slidepoint, Items[i].TipPoint);
                    g.FillRectangle(commom_tip_back_sb, Items[i].TipRect);
                    string tooltiptext_str = Items[i].Value.ToString("F2");
                    g.DrawString(tooltiptext_str, TipFont, commom_tip_text_sb, Items[i].TipRect);

                    #region 释放
                    if (subitemsTipLinePen && commom_tip_line_pen != null) {
                        commom_tip_line_pen.Dispose();
                        commom_tip_line_pen = null;
                    }
                    if (subitemsTipBackBrush && commom_tip_back_sb != null) {
                        commom_tip_back_sb.Dispose();
                        commom_tip_back_sb = null;
                    }
                    if (subitemsTipTextBrush && commom_tip_text_sb != null) {
                        commom_tip_text_sb.Dispose();
                        commom_tip_text_sb = null;
                    }
                    #endregion
                }
            }
            #endregion


            #region 释放全局画笔
            if (lock_slide_sb != null)
                lock_slide_sb.Dispose();

            if (slidebar_back_sb != null)
                slidebar_back_sb.Dispose();
            if (normal_slide_back_sb != null)
                normal_slide_back_sb.Dispose();
            if (normal_tip_back_sb != null)
                normal_tip_back_sb.Dispose();
            if (normal_tip_text_sb != null)
                normal_tip_text_sb.Dispose();
            if (normal_tip_line_pen != null)
                normal_tip_line_pen.Dispose();

            if (disable_slide_back_sb != null)
                disable_slide_back_sb.Dispose();
            if (disable_tip_back_sb != null)
                disable_tip_back_sb.Dispose();
            if (disable_tip_text_sb != null)
                disable_tip_text_sb.Dispose();
            if (disable_tip_line_pen != null)
                disable_tip_line_pen.Dispose();


            if (commom_slide_back_sb != null)
                commom_slide_back_sb.Dispose();
            if (commom_tip_back_sb != null)
                commom_tip_back_sb.Dispose();
            if (commom_tip_text_sb != null)
                commom_tip_text_sb.Dispose();
            if (commom_tip_line_pen != null)
                commom_tip_line_pen.Dispose();

            if (activate_border_pen != null)
                activate_border_pen.Dispose();
            #endregion

            #endregion

            #region 边框
            if (Border > 0) {
                Pen border_pen = new Pen(BorderColor, Border);
                g.DrawRectangle(border_pen, new Rectangle(ClientRectangle.X, ClientRectangle.Y, Width - Border, ClientRectangle.Height - Border));
                border_pen.Dispose();
            }

            #endregion
        }

        protected override void OnEnter(EventArgs e) {
            base.OnEnter(e);

            if (DesignMode)
                return;

            for (int i = 0; i < Items.Count; i++) {
                if (!Items[i].SlideLock) {
                    activatedState = true;
                    activatedStateIndex = i;
                    Invalidate();
                    break;
                }
            }

        }

        protected override void OnLeave(EventArgs e) {
            base.OnLeave(e);

            if (DesignMode)
                return;

            activatedState = false;
            activatedStateIndex = -1;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) {
            base.OnGotFocus(e);

            if (DesignMode)
                return;

            activatedState = true;
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e) {
            base.OnLostFocus(e);

            if (DesignMode)
                return;

            activatedState = false;
            Invalidate();
        }

        protected override bool ProcessDialogKey(Keys keyData) {
            if (DesignMode) {
                return base.ProcessDialogKey(keyData);
            }

            if (activatedState) {
                #region Left
                if (keyData == Keys.Left) {
                    int tmp_index = activatedStateIndex - 1;
                    for (int i = tmp_index; i >= -1; i--) {
                        int index = i > -1 ? i : Items.Count - 1;
                        if (!Items[index].SlideLock) {
                            activatedStateIndex = index;
                            Invalidate();
                            break;
                        } else if (index == Items.Count - 1) {
                            for (int j = index; j > activatedStateIndex; j--) {
                                if (!Items[j].SlideLock) {
                                    activatedStateIndex = j;
                                    Invalidate();
                                    break;
                                }
                            }
                        }
                    }
                    return false;
                }
                #endregion
                #region Right
                else if (keyData == Keys.Right) {
                    int tmp_index = activatedStateIndex + 1;
                    for (int i = tmp_index; i <= Items.Count; i++) {
                        int index = i < Items.Count ? i : 0;
                        if (!Items[index].SlideLock) {
                            activatedStateIndex = index;
                            Invalidate();
                            break;
                        } else if (index == 0) {
                            for (int j = index; j < activatedStateIndex; j++) {
                                if (!Items[j].SlideLock) {
                                    activatedStateIndex = j;
                                    Invalidate();
                                    break;
                                }
                            }
                        }
                    }
                    return false;
                }
                #endregion
                #region Up
                else if (keyData == Keys.Up) {
                    float value_tmp = Items[activatedStateIndex].Value + ScrollInterval;

                    if (activatedStateIndex >= Items.Count - 1) {
                        if (value_tmp > MaxValue) {
                            value_tmp = MinValue;
                        }
                    } else {
                        if (value_tmp > Items[activatedStateIndex + 1].Value) {
                            value_tmp = Items[activatedStateIndex + 1].Value;
                        }
                    }

                    if (value_tmp != Items[activatedStateIndex].Value) {
                        Items[activatedStateIndex].UpdateValue(value_tmp);
                    }
                    return false;
                }
                #endregion
                #region Down
                else if (keyData == Keys.Down) {
                    float value_tmp = Items[activatedStateIndex].Value - ScrollInterval;

                    if (activatedStateIndex <= 0) {
                        if (value_tmp < minValue) {
                            value_tmp = minValue;
                        }
                    } else {
                        if (value_tmp < Items[activatedStateIndex - 1].Value) {
                            value_tmp = Items[activatedStateIndex - 1].Value;
                        }
                    }

                    if (value_tmp != Items[activatedStateIndex].Value) {
                        Items[activatedStateIndex].UpdateValue(value_tmp);
                    }
                    return false;
                }
                #endregion
            }

            return base.ProcessDialogKey(keyData);
        }

        protected override void OnMouseEnter(EventArgs e) {
            base.OnMouseEnter(e);

            if (DesignMode)
                return;

            move_status = SlideMoveStatus.Enter;
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);

            if (DesignMode)
                return;

            move_status = SlideMoveStatus.Leave;
            selectIndex = -1;
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);

            if (DesignMode)
                return;

            move_status = SlideMoveStatus.Down;
            Point point = PointToClient(MousePosition);
            move_point = point;
            int active_index = GetSelectedSlideIndex(point);

            if (active_index > -1) {
                if (!Items[active_index].SlideLock) {
                    selectIndex = active_index;
                    Select();
                    activatedStateIndex = active_index;
                    Invalidate();
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);

            if (DesignMode)
                return;

            move_status = SlideMoveStatus.Up;
            selectIndex = -1;
        }

        protected override void OnMouseWheel(MouseEventArgs e) {
            base.OnMouseWheel(e);

            if (DesignMode)
                return;

            if (activatedState) {
                #region Up
                if (e.Delta > 0) {
                    float value_tmp = Items[activatedStateIndex].Value + ScrollInterval;

                    if (activatedStateIndex >= Items.Count - 1) {
                        if (value_tmp > MaxValue) {
                            value_tmp = MinValue;
                        }
                    } else {
                        if (value_tmp > Items[activatedStateIndex + 1].Value) {
                            value_tmp = Items[activatedStateIndex + 1].Value;
                        }
                    }

                    if (value_tmp != Items[activatedStateIndex].Value) {
                        Items[activatedStateIndex].UpdateValue(value_tmp);
                    }
                }
                #endregion
                #region Down
                else if (e.Delta < 0) {
                    float value_tmp = Items[activatedStateIndex].Value - ScrollInterval;

                    if (activatedStateIndex <= 0) {
                        if (value_tmp < minValue) {
                            value_tmp = minValue;
                        }
                    } else {
                        if (value_tmp < Items[activatedStateIndex - 1].Value) {
                            value_tmp = Items[activatedStateIndex - 1].Value;
                        }
                    }

                    if (value_tmp != Items[activatedStateIndex].Value) {
                        Items[activatedStateIndex].UpdateValue(value_tmp);
                    }
                }
                #endregion
            }
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);

            if (DesignMode)
                return;

            if (move_status == SlideMoveStatus.Down) {
                if (selectIndex > -1) {
                    InitializeSlideValueByPoint(Items[selectIndex], e.Button == MouseButtons.Right);
                }
            } else {
                Point point = PointToClient(MousePosition);
                int index = GetSelectedSlideIndex(point);
                Cursor = index > -1 && !Items[index].SlideLock ? Cursors.Hand : Cursors.Default;
            }

        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);

            InitializeMultidropSlideBarRectangle();
        }

        #endregion

        #region 虚方法

        protected virtual void OnSlideValueChanged(ValueChangedEventArgs e) {
            if (valueChanged != null) {
                valueChanged(this, e);
            }
        }

        protected virtual void OnSlideGlobalValueChanged(GlobalValueChangedEventArgs e) {
            if (globalValueChanged != null) {
                globalValueChanged(this, e);
            }
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 初始化所有滑块Rectangle
        /// </summary>
        /// <param name="item"></param>
        private void InitializeMultidropSlideBarRectangle() {
            for (int i = 0; i < Items.Count; i++) {
                InitializeMultidropSlideBarItemRectangle(Items[i]);
            }
        }

        /// <summary>
        /// 初始化指定滑块Rectangle
        /// </summary>
        /// <param name="item"></param>
        private void InitializeMultidropSlideBarItemRectangle(MultidropSlideBarItem item) {
            Rectangle rect = new Rectangle(SlidePadding, SlidePadding, ClientRectangle.Width - SlidePadding * 2, ClientRectangle.Height - SlidePadding * 2);

            int index = Items.IndexOf(item);
            if (Orientation == SlideOrientation.HorizontalBottom || Orientation == SlideOrientation.HorizontalTop) {
                float back_l = rect.Width - SlideWidth - (Items.Count - 1) * SlideWidth;
                int slide_x = SlidePadding + SlideWidth / 2 + (int)(item.Value / (Math.Abs(MinValue) + Math.Abs(MaxValue)) * back_l);
                if (slide_x < 0)
                    slide_x = 0;
                if (slide_x > rect.Right - SlideWidth / 2)
                    slide_x = rect.Right - SlideWidth / 2;

                int slide_y = Orientation == SlideOrientation.HorizontalTop ? rect.Y : rect.Bottom - SlideHeight - SlidePadding;
                item.SlideRect = new RectangleF(slide_x - SlideWidth / 2 + index * SlideWidth, slide_y, SlideWidth, SlideHeight);
            } else {
                float back_l = rect.Height - SlideHeight - (Items.Count - 1) * SlideHeight;
                int slide_y = rect.Bottom - SlideHeight / 2 - (int)(item.Value / (Math.Abs(MinValue) + Math.Abs(MaxValue)) * back_l);
                if (slide_y < 0)
                    slide_y = 0;
                if (slide_y > rect.Bottom - SlideHeight / 2)
                    slide_y = rect.Bottom - SlideHeight / 2;
                int slide_x = Orientation == SlideOrientation.VerticalLeft ? rect.X : rect.Right - SlideWidth - SlidePadding;
                item.SlideRect = new RectangleF(slide_x, slide_y - SlideHeight / 2 - index * SlideHeight, SlideWidth, SlideHeight);
            }
        }

        /// <summary>
        /// 根据当前鼠标坐标计算滑块值
        /// </summary>
        /// <param name="item">当前滑块</param>
        /// <param name="isGlobal">是否为全局值</param>
        private void InitializeSlideValueByPoint(MultidropSlideBarItem item, bool isGlobal) {
            Rectangle rect = new Rectangle(SlidePadding, SlidePadding, ClientRectangle.Width - SlidePadding * 2, ClientRectangle.Height - SlidePadding * 2);
            Point point = PointToClient(MousePosition);

            if (Orientation == SlideOrientation.HorizontalTop || Orientation == SlideOrientation.HorizontalBottom) {
                if (point.X == move_point.X)
                    return;

                int index = Items.IndexOf(item);
                float value_l = Math.Abs(MinValue) + Math.Abs(MaxValue);//值总长度
                float back_l = rect.Width - SlideWidth - (Items.Count - 1) * SlideWidth;//背景总长度
                float increment = value_l / back_l;//一个像素代表曾值量

                float value = item.Value;
                value += increment * (point.X - move_point.X);
                move_point = point;

                if (isGlobal)
                    item.UpdateGlobalValue(value);
                else
                    item.UpdateValue(value);
            } else {
                if (point.Y == move_point.Y)
                    return;

                int index = Items.IndexOf(item);
                float value_l = Math.Abs(MinValue) + Math.Abs(MaxValue);//值总长度
                float back_l = rect.Height - SlideHeight - (Items.Count - 1) * SlideHeight;//背景总长度
                float increment = value_l / back_l;//一个像素代表曾值量

                float value = item.Value;
                value -= increment * (point.Y - move_point.Y);
                move_point = point;

                if (isGlobal)
                    item.UpdateGlobalValue(value);
                else
                    item.UpdateValue(value);
            }
        }

        /// <summary>
        /// 获取选中滑块索引
        /// </summary>
        /// <param name="point">当前鼠标坐标</param>
        /// <returns></returns>
        private int GetSelectedSlideIndex(Point point) {
            for (int i = 0; i < Items.Count; i++) {
                if (Items[i].SlideRect.Contains(point))
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// 绘制滑块条渐变背景色
        /// </summary>
        /// <param name="g"></param>
        /// <param name="rectf">渐变背景色rectf</param>
        /// <param name="ishorizontal">是否横向</param>
        private void DrawBarLinearGradient(Graphics g, RectangleF rectf, bool ishorizontal) {
            if (SlideBarRadius) {
                GraphicsPath bar_back_gp = new GraphicsPath();
                if (ishorizontal) {
                    bar_back_gp.AddArc(new RectangleF(rectf.X, rectf.Y, SlideBarThickness, SlideBarThickness), 90, 180);
                    bar_back_gp.AddArc(new RectangleF(rectf.Right - SlideBarThickness, rectf.Top, SlideBarThickness, SlideBarThickness), 270, 180);
                } else {
                    bar_back_gp.AddArc(new RectangleF(rectf.X, rectf.Y, SlideBarThickness, SlideBarThickness), 180, 180);
                    bar_back_gp.AddArc(new RectangleF(rectf.X, rectf.Bottom - SlideBarThickness, SlideBarThickness, SlideBarThickness), 0, 180);
                }
                bar_back_gp.CloseFigure();
                if (Enabled) {
                    LinearGradientBrush bar_back_lgb = GetLinearGradientBrush(BarColorItems, rectf, ishorizontal ? 0f : 270f);
                    g.FillPath(bar_back_lgb, bar_back_gp);
                    bar_back_lgb.Dispose();
                } else {
                    SolidBrush bar_back_sb = new SolidBrush(SlideBarDisableBackColor);
                    g.FillPath(bar_back_sb, bar_back_gp);
                    bar_back_sb.Dispose();
                }
                bar_back_gp.Dispose();
            } else {
                if (Enabled) {
                    LinearGradientBrush bar_back_lgb = GetLinearGradientBrush(BarColorItems, rectf, ishorizontal ? 0f : 270f);
                    g.FillRectangle(bar_back_lgb, rectf);
                    bar_back_lgb.Dispose();
                } else {
                    SolidBrush bar_back_sb = new SolidBrush(SlideBarDisableBackColor);
                    g.FillRectangle(bar_back_sb, rectf);
                    bar_back_sb.Dispose();
                }
            }
        }

        /// <summary>
        /// 绘制滑块条进度渐变背景色
        /// </summary>
        /// <param name="g"></param>
        /// <param name="rectf">渐变背景色rectf</param>
        /// <param name="ishorizontal">是否横向</param>
        private void DrawProgressLinearGradient(Graphics g, RectangleF rectf, bool ishorizontal) {
            if (SlideBarRadius) {
                GraphicsPath bar_progress_gp = new GraphicsPath();
                if (ishorizontal) {
                    bar_progress_gp.AddArc(new RectangleF(rectf.X, rectf.Y, SlideBarThickness, SlideBarThickness), 90, 180);
                    bar_progress_gp.AddLine(new PointF(rectf.Right, rectf.Top), new PointF(rectf.Right, rectf.Bottom));
                } else {
                    bar_progress_gp.AddArc(new RectangleF(rectf.X, rectf.Bottom - SlideBarThickness, SlideBarThickness, SlideBarThickness), 0, 180);
                    bar_progress_gp.AddLine(new PointF(rectf.X, rectf.Y), new PointF(rectf.Right, rectf.Y));

                }
                bar_progress_gp.CloseFigure();
                if (Enabled) {
                    LinearGradientBrush bar_progress_lgb = GetLinearGradientBrush(BarProgressColorItems, rectf, ishorizontal ? 0f : 270f);
                    g.FillPath(bar_progress_lgb, bar_progress_gp);
                    bar_progress_lgb.Dispose();
                } else {
                    SolidBrush bar_progress_sb = new SolidBrush(SlideBarDisableBackColor);
                    g.FillPath(bar_progress_sb, bar_progress_gp);
                    bar_progress_sb.Dispose();
                }
                bar_progress_gp.Dispose();
            } else {
                if (Enabled) {
                    LinearGradientBrush bar_progress_lgb = GetLinearGradientBrush(BarProgressColorItems, rectf, ishorizontal ? 0f : 270f);
                    g.FillRectangle(bar_progress_lgb, rectf);
                    bar_progress_lgb.Dispose();
                } else {
                    SolidBrush bar_progress_sb = new SolidBrush(SlideBarDisableBackColor);
                    g.FillRectangle(bar_progress_sb, rectf);
                    bar_progress_sb.Dispose();
                }
            }
        }

        /// <summary>
        /// 获取渐变画笔
        /// </summary>
        /// <param name="list"></param>
        /// <param name="rectf"></param>
        /// <param name="angle"></param>
        /// <returns></returns>
        private LinearGradientBrush GetLinearGradientBrush(MultidropSlideBarColorItemCollection list, RectangleF rectf, float angle) {
            LinearGradientBrush lgb = null;
            if (list.Count > 1) {
                if (list[0].Position != 0)
                    list[0].Position = 0;
                if (list[list.Count - 1].Position != 1)
                    list[list.Count - 1].Position = 1;

                Color[] colors = new Color[list.Count];
                float[] positions = new float[list.Count];
                for (int i = 0; i < list.Count; i++) {
                    colors[i] = list[i].Color;
                    positions[i] = list[i].Position;
                }
                ColorBlend blend = new ColorBlend() { Positions = positions, Colors = colors };
                lgb = new LinearGradientBrush(rectf, Color.Transparent, Color.Transparent, angle, true) { InterpolationColors = blend };
            }
            return lgb;
        }

        #endregion

        #region 类

        /// <summary>
        /// 滑块选项集合
        /// </summary>
        [Description("滑块选项集合")]
        [Editor(typeof(CollectionEditorExt), typeof(UITypeEditor))]
        public sealed class MultidropSlideBarItemCollection : IList, ICollection, IEnumerable {
            private ArrayList multidropSlideBarItemList = new ArrayList();
            private MultidropSlideBarExt owner;

            public MultidropSlideBarItemCollection(MultidropSlideBarExt owner) {
                this.owner = owner;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                MultidropSlideBarItem[] listArray = new MultidropSlideBarItem[Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (MultidropSlideBarItem)multidropSlideBarItemList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(multidropSlideBarItemList[i], i + index);
                }
            }

            public int Count {
                get {
                    return multidropSlideBarItemList.Count;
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

            /// <summary>
            /// 添加滑块选项（返回插入滑块选项的索引）
            /// </summary>
            /// <param name="value"></param>
            /// <returns></returns>
            public int Add(object value) {
                if (!(value is MultidropSlideBarItem)) {
                    throw new ArgumentException("MultidropSlideBarItem");
                }
                return Add((MultidropSlideBarItem)value);
            }

            /// <summary>
            /// 添加滑块选项（返回插入滑块选项的索引）
            /// </summary>
            /// <param name="item"></param>
            /// <returns></returns>
            public int Add(MultidropSlideBarItem item) {
                if (item == null) {
                    throw new ArgumentNullException("item");
                }

                item.UpdateOwner(owner);

                float value_tmp = item.DefaultValue;
                if (value_tmp < owner.MinValue)
                    value_tmp = owner.MinValue;
                if (value_tmp > owner.MaxValue)
                    value_tmp = owner.MaxValue;

                int insert_index = 0;
                ArrayList multidropSlideBarItemList_tmp = new ArrayList();
                if (multidropSlideBarItemList.Count == 0) {
                    multidropSlideBarItemList_tmp.Add(item);
                    item.UpdateDefaultValue(value_tmp);
                } else {
                    #region 获取插入的索引
                    for (int i = 0; i < multidropSlideBarItemList.Count; i++) {
                        if (value_tmp >= ((MultidropSlideBarItem)multidropSlideBarItemList[i]).Value) {
                            insert_index += 1;
                        } else {
                            break;
                        }
                    }
                    #endregion

                    for (int i = 0; i < multidropSlideBarItemList.Count; i++) {
                        if (insert_index == 0 && i == 0) {
                            multidropSlideBarItemList_tmp.Add(item);
                            item.UpdateDefaultValue(value_tmp);
                            multidropSlideBarItemList_tmp.Add(multidropSlideBarItemList[i]);
                        } else {
                            multidropSlideBarItemList_tmp.Add(multidropSlideBarItemList[i]);
                            if (i + 1 == insert_index) {
                                multidropSlideBarItemList_tmp.Add(item);
                                item.UpdateDefaultValue(value_tmp);
                            }
                        }
                    }
                }
                multidropSlideBarItemList = multidropSlideBarItemList_tmp;
                owner.InitializeMultidropSlideBarRectangle();
                owner.Invalidate();
                return insert_index;
            }

            public void Clear() {
                multidropSlideBarItemList.Clear();
                owner.Invalidate();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is MultidropSlideBarItem) {
                    return Contains((MultidropSlideBarItem)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is MultidropSlideBarItem) {
                    return multidropSlideBarItemList.IndexOf(item);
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
                if (!(value is MultidropSlideBarItem)) {
                    throw new ArgumentException("MultidropSlideBarItem");
                }
                multidropSlideBarItemList.Remove((MultidropSlideBarItem)value);
                owner.Invalidate();
            }

            public void Remove(MultidropSlideBarItem item) {
                multidropSlideBarItemList.Remove(item);
                owner.Invalidate();
            }

            public void RemoveAt(int index) {
                multidropSlideBarItemList.RemoveAt(index);
                owner.Invalidate();
            }

            public MultidropSlideBarItem this[int index] {
                get {
                    return (MultidropSlideBarItem)multidropSlideBarItemList[index];
                }
            }

            object IList.this[int index] {
                get {
                    return multidropSlideBarItemList[index];
                }
                set {
                    throw new NotImplementedException();
                }
            }

            #endregion

        }

        /// <summary>
        /// 滑块条颜色级别配置集合
        /// </summary>
        [Description("滑块条颜色级别配置集合")]
        [Editor(typeof(CollectionEditorExt), typeof(UITypeEditor))]
        public sealed class MultidropSlideBarColorItemCollection : IList, ICollection, IEnumerable {
            private ArrayList multidropSlideBarColorItemList = new ArrayList();
            private MultidropSlideBarExt owner;

            public MultidropSlideBarColorItemCollection(MultidropSlideBarExt owner) {
                this.owner = owner;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                MultidropSlideBarColorItem[] listArray = new MultidropSlideBarColorItem[Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (MultidropSlideBarColorItem)multidropSlideBarColorItemList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(multidropSlideBarColorItemList[i], i + index);
                }
            }

            public int Count {
                get {
                    return multidropSlideBarColorItemList.Count;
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
                if (!(value is MultidropSlideBarColorItem)) {
                    throw new ArgumentException("MultidropSlideBarColorItem");
                }
                return Add((MultidropSlideBarColorItem)value);
            }

            public int Add(MultidropSlideBarColorItem item) {
                if (item == null) {
                    throw new ArgumentNullException("item");
                }
                multidropSlideBarColorItemList.Add(item);
                owner.Invalidate();
                return Count - 1;
            }

            public void Clear() {
                multidropSlideBarColorItemList.Clear();
                owner.Invalidate();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is MultidropSlideBarColorItem) {
                    return Contains((MultidropSlideBarColorItem)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is MultidropSlideBarColorItem) {
                    return multidropSlideBarColorItemList.IndexOf(item);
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
                if (!(value is MultidropSlideBarColorItem)) {
                    throw new ArgumentException("MultidropSlideBarColorItem");
                }
                Remove((MultidropSlideBarColorItem)value);
            }

            public void Remove(MultidropSlideBarColorItem item) {
                multidropSlideBarColorItemList.Remove(item);
                owner.Invalidate();
            }

            public void RemoveAt(int index) {
                multidropSlideBarColorItemList.RemoveAt(index);
                owner.Invalidate();
            }

            public MultidropSlideBarColorItem this[int index] {
                get {
                    return (MultidropSlideBarColorItem)multidropSlideBarColorItemList[index];
                }
                set {
                    multidropSlideBarColorItemList[index] = value;
                    owner.Invalidate();
                }
            }

            object IList.this[int index] {
                get {
                    return multidropSlideBarColorItemList[index];
                }
                set {
                    multidropSlideBarColorItemList[index] = (MultidropSlideBarColorItem)value;
                    owner.Invalidate();
                }
            }

            #endregion
        }

        /// <summary>
        /// 滑块选项
        /// </summary>
        [Description("滑块选项")]
        public class MultidropSlideBarItem {
            private MultidropSlideBarExt owner;

            public MultidropSlideBarItem() {

            }

            #region 滑块

            private RectangleF slideRect = new RectangleF();
            /// <summary>
            /// 滑块rect
            /// </summary>
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [Description("滑块rect")]
            public RectangleF SlideRect {
                get { return slideRect; }
                set {
                    if (slideRect == value)
                        return;
                    slideRect = value;
                }
            }

            private bool slideLock = false;
            /// <summary>
            /// 滑块是否锁定
            /// </summary>
            [Browsable(true)]
            [DefaultValue(false)]
            [Description("滑块是否锁定")]
            public bool SlideLock {
                get { return slideLock; }
                set {
                    if (slideLock == value)
                        return;
                    slideLock = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private float value = 0;
            /// <summary>
            /// 滑块值
            /// </summary>
            [Browsable(false)]
            [Description("滑块值")]
            public float Value {
                get {
                    return DefaultValueInit ? value : defaultValue;
                }
            }

            private float defaultValue = 0;
            /// <summary>
            /// 滑块初始化值
            /// </summary>
            [Browsable(true)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DefaultValue(0)]
            [Description("滑块初始化值")]
            public float DefaultValue {
                get { return defaultValue; }
                set {
                    defaultValue = value;
                }
            }

            private bool defaultValueInit = false;
            /// <summary>
            /// 滑块初始化值是否已初始化到滑块上
            /// </summary>
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DefaultValue(false)]
            [Description("滑块初始化值是否已初始化到滑块上")]
            public bool DefaultValueInit {
                get { return defaultValueInit; }
                set {
                    defaultValueInit = value;
                }
            }

            private PointF slidePoint = new Point();
            /// <summary>
            /// 滑块连线的坐标
            /// </summary>
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [Description("滑块连线的坐标")]
            public PointF Slidepoint {
                get { return slidePoint; }
                set {
                    if (slidePoint == value)
                        return;
                    slidePoint = value;
                }
            }

            private PointF tipPoint = new Point();
            /// <summary>
            /// 提示信息连线的坐标
            /// </summary>
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [Description("提示信息连线的坐标")]
            public PointF TipPoint {
                get { return tipPoint; }
                set {
                    if (tipPoint == value)
                        return;
                    tipPoint = value;
                }
            }

            private Color slideNormalBackColor = Color.Empty;
            /// <summary>
            /// 滑块颜色
            /// </summary>
            [Browsable(true)]
            [DefaultValue(typeof(Color), "Empty")]
            [Description("滑块颜色")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color SlideNormalBackColor {
                get { return slideNormalBackColor; }
                set {
                    if (slideNormalBackColor == value)
                        return;
                    slideNormalBackColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color slideDisableBackColor = Color.Empty;
            /// <summary>
            /// 滑块背景颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "Empty")]
            [Description("滑块背景颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color SlideDisableBackColor {
                get { return slideDisableBackColor; }
                set {
                    if (slideDisableBackColor == value)
                        return;
                    slideDisableBackColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            #endregion

            #region 提示信息

            private Rectangle tipRect = new Rectangle();
            /// <summary>
            /// 提示信息rect
            /// </summary>
            [Browsable(false)]
            [Description("提示信息rect")]
            public Rectangle TipRect {
                get { return tipRect; }
                set {
                    if (tipRect == value)
                        return;
                    tipRect = value;
                }
            }

            private Color tipNormalBackColor = Color.Empty;
            /// <summary>
            /// 提示信息背景颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "Empty")]
            [Description("提示信息背景颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color TipNormalBackColor {
                get { return tipNormalBackColor; }
                set {
                    if (tipNormalBackColor == value)
                        return;
                    tipNormalBackColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color tipDisableBackColor = Color.Empty;
            /// <summary>
            /// 提示信息背景颜色（禁止）
            /// </summary>
            [Browsable(true)]
            [DefaultValue(typeof(Color), "Empty")]
            [Description("提示信息背景颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color TipDisableBackColor {
                get { return tipDisableBackColor; }
                set {
                    if (tipDisableBackColor == value)
                        return;
                    tipDisableBackColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color tipNormalTextColor = Color.Empty;
            /// <summary>
            /// 提示信息文本颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "Empty")]
            [Description("提示信息文本颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color TipNormalTextColor {
                get { return tipNormalTextColor; }
                set {
                    if (tipNormalTextColor == value)
                        return;
                    tipNormalTextColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color tipDisableTextColor = Color.Empty;
            /// <summary>
            /// 提示信息文本颜色（禁止）
            /// </summary>
            [Browsable(true)]
            [DefaultValue(typeof(Color), "Empty")]
            [Description("提示信息文本颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color TipDisableTextColor {
                get { return tipDisableTextColor; }
                set {
                    if (tipDisableTextColor == value)
                        return;
                    tipDisableTextColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            #endregion

            #region 公开方法

            /// <summary>
            /// 更改主容器控件
            /// </summary>
            /// <param name="owner"></param>
            [Description("更改主容器控件")]
            internal void UpdateOwner(MultidropSlideBarExt owner) {
                this.owner = owner;
            }

            /// <summary>
            /// 初始化滑块初始化值
            /// </summary>
            /// <param name="value"></param>
            [Description("初始化滑块初始化值")]
            internal void UpdateDefaultValue(float value) {
                DefaultValueInit = true;
                this.value = value;

                if (!owner.DesignMode) {
                    owner.OnSlideValueChanged(new ValueChangedEventArgs() { Item = this });
                }
            }

            /// <summary>
            /// 更改值
            /// </summary>
            /// <param name="value"></param>
            [Description("更改值")]
            public void UpdateValue(float value) {
                if (owner == null) {
                    throw new ArgumentNullException("滑块选项值修改方法调用必须在添加到集合之后");
                }

                if (SlideLock)
                    return;

                if (value < owner.MinValue)
                    value = owner.MinValue;
                if (value > owner.MaxValue)
                    value = owner.MaxValue;

                if (this.value == value)
                    return;


                int index = owner.Items.IndexOf(this);

                if (owner.Items.Count > 1) {
                    #region 防止大于右边滑块值
                    if (value > this.value) {
                        if (index < owner.Items.Count - 1) {
                            if (value > owner.Items[index + 1].Value) {
                                value = owner.Items[index + 1].Value;
                            }
                        }
                    }
                    #endregion
                    #region 防止大于左边滑块值
                    else if (value < this.value) {
                        if (index > 0) {
                            if (value < owner.Items[index - 1].Value) {
                                value = owner.Items[index - 1].Value;
                            }
                        }
                    }
                    #endregion
                }

                this.value = value;
                owner.InitializeMultidropSlideBarItemRectangle(this);
                owner.Invalidate();

                if (!owner.DesignMode) {
                    owner.OnSlideValueChanged(new ValueChangedEventArgs() { Item = this });
                }
            }

            /// <summary>
            /// 更改全局值值
            /// </summary>
            /// <param name="value"></param>
            public void UpdateGlobalValue(float value) {
                if (owner == null) {
                    throw new ArgumentNullException("滑块选项值修改方法调用必须在添加到集合之后");
                }

                if (SlideLock)
                    return;

                if (value < owner.MinValue)
                    value = owner.MinValue;
                if (value > owner.MaxValue)
                    value = owner.MaxValue;

                if (this.value == value)
                    return;

                List<int> updateIndexList = new List<int>();
                if (owner.Items.Count > 1) {
                    #region 防止大于右边禁止滑块值
                    if (value > this.value) {
                        int index = owner.Items.IndexOf(this);
                        int lock_index = owner.Items.Count - 1;

                        for (int i = index + 1; i < owner.Items.Count; i++) {
                            if (owner.Items[i].SlideLock) {
                                lock_index = i;
                                if (value > owner.Items[i].value) {
                                    value = owner.Items[i].value;
                                }
                                break;
                            }
                        }
                        for (int i = index + 1; i <= lock_index; i++) {
                            if (value > owner.Items[i].Value) {
                                updateIndexList.Add(i);
                                owner.Items[i].value = value;
                                owner.InitializeMultidropSlideBarItemRectangle(owner.Items[i]);
                            }
                        }
                    }
                    #endregion
                    #region 防止大于左边禁止滑块值
                    else if (value < this.value) {
                        int index = owner.Items.IndexOf(this);
                        int lock_index = 0;

                        for (int i = index - 1; i > -1; i--) {
                            if (owner.Items[i].SlideLock) {
                                lock_index = i;
                                if (value < owner.Items[i].value) {
                                    value = owner.Items[i].value;
                                }
                                break;
                            }
                        }
                        for (int i = index - 1; i >= lock_index; i--) {
                            if (value < owner.Items[i].Value) {
                                updateIndexList.Add(i);
                                owner.Items[i].value = value;
                                owner.InitializeMultidropSlideBarItemRectangle(owner.Items[i]);
                            }
                        }

                    }
                    #endregion
                }
                this.value = value;
                owner.InitializeMultidropSlideBarItemRectangle(this);
                owner.Invalidate();

                if (!owner.DesignMode) {
                    owner.OnSlideGlobalValueChanged(new GlobalValueChangedEventArgs() { Item = this, UpdateIndexList = updateIndexList });
                }
            }

            #endregion
        }

        /// <summary>
        /// 滑块条颜色级别配置
        /// </summary>
        [Description("滑块条颜色级别配置")]
        public class MultidropSlideBarColorItem {
            private float position = 0f;
            /// <summary>
            /// 渐变值0-1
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

            private Color color = Color.FromArgb(255, 128, 128);
            /// <summary>
            /// 渐变值对应渐变颜色
            /// </summary>
            [DefaultValue(typeof(Color), "255, 128, 128")]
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

        /// <summary>
        /// 滑块选项值更改事件参数
        /// </summary>
        [Description("滑块选项值更改事件参数")]
        public class ValueChangedEventArgs : EventArgs {
            /// <summary>
            /// 滑块选项
            /// </summary>
            [Description("滑块选项")]
            public MultidropSlideBarItem Item { get; set; }
        }

        /// <summary>
        /// 滑块选项值更改事件参数(根据全局值修改)
        /// </summary>
        [Description("滑块选项值更改事件参数(根据全局值修改)")]
        public class GlobalValueChangedEventArgs : EventArgs {
            /// <summary>
            /// 滑块选项
            /// </summary>
            [Description("滑块选项")]
            public MultidropSlideBarItem Item { get; set; }

            /// <summary>
            /// 受全局值影响的选项列表
            /// </summary>
            [Description("受全局值影响的选项列表")]
            public List<int> UpdateIndexList { get; set; }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 滑块鼠标状态
        /// </summary>
        [Description("滑块鼠标状态")]
        private enum SlideMoveStatus {
            /// <summary>
            /// 鼠标进入
            /// </summary>
            Enter,
            /// <summary>
            /// 鼠标离开
            /// </summary>
            Leave,
            /// <summary>
            /// 鼠标按下
            /// </summary>
            Down,
            /// <summary>
            /// 鼠标按下释放
            /// </summary>
            Up
        }

        /// <summary>
        /// 滑块方向位置
        /// </summary>
        [Description("滑块方向位置")]
        public enum SlideOrientation {
            /// <summary>
            ///水平放置靠近上边
            /// </summary>
            HorizontalTop,
            /// <summary>
            /// 水平放置靠近下边
            /// </summary>
            HorizontalBottom,
            /// <summary>
            /// 垂直放置靠近左边
            /// </summary>
            VerticalLeft,
            /// <summary>
            /// 垂直放置靠近右边
            /// </summary>
            VerticalRight,
        }

        #endregion

    }
}
