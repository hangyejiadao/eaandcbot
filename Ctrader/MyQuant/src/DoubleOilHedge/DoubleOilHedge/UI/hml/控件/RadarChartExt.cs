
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

using DoubleOilHedge.UI.hml.Commom;
using DoubleOilHedge.UI.hml.Design;

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// 雷达分析图控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("雷达分析图控件")]
    [DefaultProperty("ChartLineItems")]
    [Designer(typeof(DottedLineBorderExtDesigner))]
    public class RadarChartExt : Control, IAnimationStaticTimer {
        #region 停用事件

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

        private int animationTime = 200;
        /// <summary>
        /// 动画时间
        /// </summary>
        [DefaultValue(200)]
        [Description("动画时间")]
        public int AnimationTime {
            get { return animationTime; }
            set {
                if (animationTime == value)
                    return;
                animationTime = value;
                options.AllTransformTime = value;
            }
        }

        private ChartTypes chartType = ChartTypes.Circle;
        /// <summary>
        /// 雷达分析图显示类型
        /// </summary>
        [DefaultValue(ChartTypes.Circle)]
        [Description("雷达分析图显示类型")]
        public ChartTypes ChartType {
            get { return chartType; }
            set {
                if (chartType == value)
                    return;
                chartType = value;
                Invalidate();
            }
        }

        private ChartAnchors chartAnchor = ChartAnchors.Left;
        /// <summary>
        /// 分析图布局
        /// </summary>
        [DefaultValue(ChartAnchors.Left)]
        [Description("分析图布局")]
        public ChartAnchors ChartAnchor {
            get { return chartAnchor; }
            set {
                if (chartAnchor == value)
                    return;
                chartAnchor = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private Size chartSize = new Size(200, 200);
        /// <summary>
        /// 分析图Size
        /// </summary>
        [DefaultValue(typeof(Size), "200, 200")]
        [Description("分析图Size")]
        public Size ChartSize {
            get { return chartSize; }
            set {
                if (chartSize == value || value.Width < 2 || value.Height < 2)
                    return;
                chartSize = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private ChartLoopCollection chartLoopCollection;
        /// <summary>
        /// 分析图环形配置集合
        /// </summary>
        [Browsable(false)]
        [Description("分析图环形配置集合")]
        public ChartLoopCollection ChartLoopItems {
            get {
                if (chartLoopCollection == null)
                    chartLoopCollection = new ChartLoopCollection(this);
                return chartLoopCollection;
            }
        }

        private ChartLineCollection chartLineCollection;
        /// <summary>
        /// 分析图角度线配置集合
        /// </summary>
        [Description("分析图角度线配置集合")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ChartLineCollection ChartLineItems {
            get {
                if (chartLineCollection == null)
                    chartLineCollection = new ChartLineCollection(this);
                return chartLineCollection;
            }
        }

        private ChartItemCollection chartItemCollection;
        /// <summary>
        /// 分析图选项集合
        /// </summary>
        [Browsable(false)]
        [Description("分析图选项集合")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ChartItemCollection ChartItemItems {
            get {
                if (chartItemCollection == null)
                    chartItemCollection = new ChartItemCollection(this);
                return chartItemCollection;
            }
        }

        #region  环形

        private int loopCount = 5;
        /// <summary>
        /// 环形数量
        /// </summary>
        [DefaultValue(5)]
        [Description("环形数量")]
        public int LoopCount {
            get { return loopCount; }
            set {
                if (loopCount == value || value < 1)
                    return;
                loopCount = value;
                InitializeChartLoop();
                InitializeRectangle();
                Invalidate();
            }
        }

        private float loopInterval = 20f;
        /// <summary>
        /// 环形间隔值
        /// </summary>
        [DefaultValue(20f)]
        [Description("环形间隔值")]
        public float LoopInterval {
            get { return loopInterval; }
            set {
                if (loopInterval == value || value < 0f)
                    return;
                loopInterval = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private int loopBorderthickness = 1;
        /// <summary>
        /// 环形线厚度
        /// </summary>
        [DefaultValue(1)]
        [Description("环形线厚度")]
        public int LoopBorderthickness {
            get { return loopBorderthickness; }
            set {
                if (loopBorderthickness == value || loopBorderthickness < 1)
                    return;
                loopBorderthickness = value;
                Invalidate();
            }
        }

        private Color loopBorderColor = Color.FromArgb(224, 224, 224);
        /// <summary>
        /// 环形线颜色
        /// </summary>
        [DefaultValue(typeof(Color), "224, 224, 224")]
        [Description("环形线颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LoopBorderColor {
            get { return loopBorderColor; }
            set {
                if (loopBorderColor == value)
                    return;
                loopBorderColor = value;
                Invalidate();
            }
        }

        private Color loopOddBackColor = Color.FromArgb(62, 224, 224, 224);
        /// <summary>
        /// 奇数环形背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "62, 224, 224, 224")]
        [Description("奇数环形背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LoopOddBackColor {
            get { return loopOddBackColor; }
            set {
                if (loopOddBackColor == value)
                    return;
                loopOddBackColor = value;
                Invalidate();
            }
        }

        private Color loopEvenBackColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 偶数环形背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("偶数环形背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LoopEvenBackColor {
            get { return loopEvenBackColor; }
            set {
                if (loopEvenBackColor == value)
                    return;
                loopEvenBackColor = value;
                Invalidate();
            }
        }

        private Color loopScaleTextColor = Color.FromArgb(128, 128, 128);
        /// <summary>
        /// 环形刻度文本颜色
        /// </summary>
        [DefaultValue(typeof(Color), "128, 128, 128")]
        [Description("环形刻度文本颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LoopScaleTextColor {
            get { return loopScaleTextColor; }
            set {
                if (loopScaleTextColor == value)
                    return;
                loopScaleTextColor = value;
                Invalidate();
            }
        }

        private Color loopLineTextColor = Color.FromArgb(0, 192, 192);
        /// <summary>
        /// 环形选项文本颜色
        /// </summary>
        [DefaultValue(typeof(Color), "0, 192, 192")]
        [Description("环形选项文本颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LoopLineTextColor {
            get { return loopLineTextColor; }
            set {
                if (loopLineTextColor == value)
                    return;
                loopLineTextColor = value;
                Invalidate();
            }
        }

        private bool loopLineMaxValueShow = false;
        /// <summary>
        /// 动画中是否显示环形选项最大值高亮背景颜色
        /// </summary>
        [DefaultValue(false)]
        [Description("动画中是否显示环形选项最大值高亮背景颜色")]
        public bool LoopLineMaxValueShow {
            get { return loopLineMaxValueShow; }
            set {
                if (loopLineMaxValueShow == value)
                    return;
                loopLineMaxValueShow = value;
                Invalidate();
            }
        }

        private Color loopLineMaxValueTextColor = Color.FromArgb(255, 128, 128);
        /// <summary>
        /// 环形选项最大值高亮背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "255, 128, 128")]
        [Description("环形选项最大值高亮背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LoopLineMaxValueTextColor {
            get { return loopLineMaxValueTextColor; }
            set {
                if (loopLineMaxValueTextColor == value)
                    return;
                loopLineMaxValueTextColor = value;
                Invalidate();
            }
        }

        private bool loopLineMinValueShow = false;
        /// <summary>
        /// 动画中是否显示环形选项最小值高亮背景颜色
        /// </summary>
        [DefaultValue(false)]
        [Description("动画中是否显示环形选项最小值高亮背景颜色")]
        public bool LoopLineMinValueShow {
            get { return loopLineMinValueShow; }
            set {
                if (loopLineMinValueShow == value)
                    return;
                loopLineMinValueShow = value;
                Invalidate();
            }
        }

        private Color loopLineMinValueTextColor = Color.FromArgb(65, 105, 225);
        /// <summary>
        /// 环形选项最小值高亮背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "65, 105, 225")]
        [Description("环形选项最小值高亮背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color LoopLineMinValueTextColor {
            get { return loopLineMinValueTextColor; }
            set {
                if (loopLineMinValueTextColor == value)
                    return;
                loopLineMinValueTextColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 选项列表

        private bool optionAreaShow = true;
        /// <summary>
        /// 是否显示选项列表
        /// </summary>
        [DefaultValue(true)]
        [Description("是否显示选项列表")]
        public bool OptionAreaShow {
            get { return optionAreaShow; }
            set {
                if (optionAreaShow == value)
                    return;
                optionAreaShow = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private int optionAreaWidth = 40;
        /// <summary>
        /// 选项列表区域宽度
        /// </summary>
        [DefaultValue(40)]
        [Description("选项列表区域宽度")]
        public int OptionAreaWidth {
            get { return optionAreaWidth; }
            set {
                if (optionAreaWidth == value || optionAreaWidth < 0)
                    return;
                optionAreaWidth = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private Color optionTextColor = Color.FromArgb(128, 128, 128);
        /// <summary>
        /// 选项文本颜色
        /// </summary>
        [DefaultValue(typeof(Color), "128, 128, 128")]
        [Description("选项文本颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color OptionTextColor {
            get { return optionTextColor; }
            set {
                if (optionTextColor == value)
                    return;
                optionTextColor = value;
                Invalidate();
            }
        }

        private Color optionTipTextColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 选项提示文本颜色
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("选项提示文本颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color OptionTipTextColor {
            get { return optionTipTextColor; }
            set {
                if (optionTipTextColor == value)
                    return;
                optionTipTextColor = value;
                Invalidate();
            }
        }

        #endregion

        #region 标题

        private TitleAnchors titleAnchor = TitleAnchors.Bottom;
        /// <summary>
        /// 标题布局
        /// </summary>
        [DefaultValue(TitleAnchors.Bottom)]
        [Description("标题布局")]
        public TitleAnchors TitleAnchor {
            get { return titleAnchor; }
            set {
                if (titleAnchor == value)
                    return;
                titleAnchor = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private int titleAreaHeight = 30;
        /// <summary>
        /// 标题文本区域高度
        /// </summary>
        [DefaultValue(30)]
        [Description("标题文本区域高度")]
        public int TitleAreaHeight {
            get { return titleAreaHeight; }
            set {
                if (titleAreaHeight == value || titleAreaHeight < 0)
                    return;
                titleAreaHeight = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private string title = "";
        /// <summary>
        /// 标题
        /// </summary>
        [DefaultValue("")]
        [Description("标题")]
        public string Title {
            get { return title; }
            set {
                if (title == value)
                    return;
                title = value;
                Invalidate();
            }
        }

        private Color titleColor = Color.FromArgb(219, 112, 147);
        /// <summary>
        /// 标题颜色
        /// </summary>
        [DefaultValue(typeof(Color), "219, 112, 147")]
        [Description("标题颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TitleColor {
            get { return titleColor; }
            set {
                if (titleColor == value)
                    return;
                titleColor = value;
                Invalidate();
            }
        }

        #endregion

        #endregion

        #region 重写属性

        protected override Padding DefaultPadding {
            get {
                return new Padding(10);
            }
        }

        public new Padding Padding {
            get {
                return base.Padding;
            }
            set {
                if (Padding == value)
                    return;
                Padding = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        protected override Size DefaultSize {
            get {
                return new Size(150, 150); ;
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
        /// 雷达分析图信息
        /// </summary>
        private ChartRectangle ChartMainRect = new ChartRectangle();
        /// <summary>
        /// 分析图选项状态
        /// </summary>
        private ChartItemMoveStatuss ChartItemMoveStatus = ChartItemMoveStatuss.Normal;
        /// <summary>
        /// 默认开始角度
        /// </summary>
        private float DefaultAngle = 270f;
        /// <summary>
        /// 选中环形对角线
        /// </summary>
        private ItemLine SelectItemLine = null;
        /// <summary>
        /// 动画已使用的时间
        /// </summary>
        private double usedTime = 0;
        /// <summary>
        /// 动画参数
        /// </summary>
        private AnimationOptions options = new AnimationOptions() { AllTransformTime = 200 };
        #endregion

        public RadarChartExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);

            InitializeChartLoop();
            InitializeRectangle();
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            if (ChartLineItems.Count < 3)
                return;

            Graphics g = e.Graphics;
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            GraphicsPath loop_gp = new GraphicsPath();
            #region 环形

            Pen loopBorder_pen = new Pen(LoopBorderColor, LoopBorderthickness);
            SolidBrush loopoddback_sb = new SolidBrush(LoopOddBackColor);
            SolidBrush loopevenback_sb = new SolidBrush(LoopEvenBackColor);
            SolidBrush looplinetext_sb = new SolidBrush(LoopLineTextColor);
            SolidBrush looplinemaxvaluetext_sb = LoopLineMaxValueShow ? new SolidBrush(LoopLineMaxValueTextColor) : null;
            SolidBrush looplineminvaluetext_sb = LoopLineMinValueShow ? new SolidBrush(LoopLineMinValueTextColor) : null;

            for (int i = 0; i < ChartLoopItems.Count; i++) {
                if (ChartLoopItems[i].DataPoints.Length < 3)
                    continue;

                if (ChartType == ChartTypes.Rhombus) {
                    loop_gp.Reset();
                    loop_gp.AddPolygon(ChartLoopItems[i].DataPoints);
                    loop_gp.CloseFigure();
                    g.DrawPath(loopBorder_pen, loop_gp);

                    loop_gp.Reset();
                    loop_gp.AddPolygon(ChartLoopItems[i].DataPoints);
                    if (i > 0) {
                        loop_gp.StartFigure();
                        loop_gp.AddPolygon(ChartLoopItems[i - 1].DataPoints);
                    }
                    g.FillPath(i % 2 == 0 ? loopoddback_sb : loopevenback_sb, loop_gp);
                } else {
                    loop_gp.Reset();
                    loop_gp.AddEllipse(new RectangleF(ChartLoopItems[i].LoopCenter.X - ChartLoopItems[i].LoopRadius, ChartLoopItems[i].LoopCenter.Y - ChartLoopItems[i].LoopRadius, ChartLoopItems[i].LoopRadius * 2, ChartLoopItems[i].LoopRadius * 2));
                    g.DrawPath(loopBorder_pen, loop_gp);

                    loop_gp.Reset();
                    loop_gp.AddEllipse(new RectangleF(ChartLoopItems[i].LoopCenter.X - ChartLoopItems[i].LoopRadius, ChartLoopItems[i].LoopCenter.Y - ChartLoopItems[i].LoopRadius, ChartLoopItems[i].LoopRadius * 2, ChartLoopItems[i].LoopRadius * 2));
                    if (i > 0) {
                        loop_gp.StartFigure();
                        loop_gp.AddEllipse(new RectangleF(ChartLoopItems[i - 1].LoopCenter.X - ChartLoopItems[i - 1].LoopRadius, ChartLoopItems[i - 1].LoopCenter.Y - ChartLoopItems[i - 1].LoopRadius, ChartLoopItems[i - 1].LoopRadius * 2, ChartLoopItems[i - 1].LoopRadius * 2));
                    }
                    g.FillPath(i % 2 == 0 ? loopoddback_sb : loopevenback_sb, loop_gp);
                }
            }

            #endregion

            #region 角度线
            float maxValue = 0f;
            float minValue = 0f;
            List<int> maxIndexList = new List<int>();
            List<int> minIndexList = new List<int>();

            if (LoopLineMaxValueShow && ChartItemItems.Count > 0) {
                for (int i = 0; i < ChartItemItems[0].DataTargrt.Length; i++) {
                    if (i == 0) {
                        maxValue = ChartItemItems[0].DataTargrt[0];
                    }
                    if (ChartItemItems[0].DataTargrt[i] > maxValue) {
                        maxValue = ChartItemItems[0].DataTargrt[i];
                        maxIndexList.Clear();
                        maxIndexList.Add(i);
                    } else if (ChartItemItems[0].DataTargrt[i] == maxValue) {
                        maxIndexList.Add(i);
                    }
                }
            }

            if (LoopLineMinValueShow && ChartItemItems.Count > 0) {
                for (int i = 0; i < ChartItemItems[0].DataTargrt.Length; i++) {
                    if (i == 0) {
                        minValue = ChartItemItems[0].DataTargrt[0];
                    }
                    if (ChartItemItems[0].DataTargrt[i] < minValue) {
                        minValue = ChartItemItems[0].DataTargrt[i];
                        minIndexList.Clear();
                        minIndexList.Add(i);
                    } else if (ChartItemItems[0].DataTargrt[i] == minValue) {
                        minIndexList.Add(i);
                    }
                }
            }

            for (int i = 0; i < ChartLineItems.Count; i++) {
                string loopline_txt = ChartLineItems[i].LineText;
                SizeF loopline_textsize = g.MeasureString(loopline_txt, Font);
                PointF loopline_txt_point = ChartLineItems[i].LineEndPoint;
                if (ChartLineItems[i].LineAngle == 0) {
                    loopline_txt_point.Y = loopline_txt_point.Y - loopline_textsize.Height / 2;
                } else if (ChartLineItems[i].LineAngle < 90) {

                } else if (ChartLineItems[i].LineAngle == 90) {
                    loopline_txt_point.X = loopline_txt_point.X - loopline_textsize.Width / 2;
                } else if (ChartLineItems[i].LineAngle < 180) {
                    loopline_txt_point.X = loopline_txt_point.X - loopline_textsize.Width;
                } else if (ChartLineItems[i].LineAngle == 180) {
                    loopline_txt_point.Y = loopline_txt_point.Y - loopline_textsize.Height / 2;
                    loopline_txt_point.X = loopline_txt_point.X - loopline_textsize.Width;
                } else if (ChartLineItems[i].LineAngle < 270) {
                    loopline_txt_point.Y = loopline_txt_point.Y - loopline_textsize.Height;
                    loopline_txt_point.X = loopline_txt_point.X - loopline_textsize.Width;
                } else if (ChartLineItems[i].LineAngle == 270) {
                    loopline_txt_point.Y = loopline_txt_point.Y - loopline_textsize.Height;
                    loopline_txt_point.X = loopline_txt_point.X - loopline_textsize.Width / 2;
                } else if (ChartLineItems[i].LineAngle < 360) {
                    loopline_txt_point.Y = loopline_txt_point.Y - loopline_textsize.Height;
                }

                SolidBrush sb = looplinetext_sb;
                if (maxIndexList.IndexOf(i) != -1) {
                    sb = looplinemaxvaluetext_sb;
                }
                if (minIndexList.IndexOf(i) != -1) {
                    sb = looplineminvaluetext_sb;
                }

                g.DrawString(loopline_txt, Font, sb, loopline_txt_point);

            }

            for (int j = 0; j < ChartLineItems.Count; j++) {
                g.DrawLine(loopBorder_pen, ChartLineItems[j].LoopCenter, ChartLineItems[j].LineEndPoint);
            }

            #endregion

            loop_gp.Dispose();
            loopBorder_pen.Dispose();
            loopoddback_sb.Dispose();
            loopevenback_sb.Dispose();
            looplinetext_sb.Dispose();
            if (looplinemaxvaluetext_sb != null)
                looplinemaxvaluetext_sb.Dispose();
            if (looplineminvaluetext_sb != null)
                looplineminvaluetext_sb.Dispose();
            #region 数据
            SolidBrush databack_sb = new SolidBrush(Color.White);
            if (ChartItemItems.Count > 0) {
                GraphicsPath databack_gp = new GraphicsPath();
                Pen databorder_pen = new Pen(Color.White, 1);
                Pen datadot_pen = new Pen(Color.White, 1);

                for (int i = 0; i < ChartItemItems.Count; i++) {
                    if (ChartItemItems[i].DataPoints.Length < 2)
                        continue;

                    databack_gp.Reset();
                    databack_gp.AddPolygon(ChartItemItems[i].DataPoints);
                    databack_gp.CloseFigure();

                    databack_sb.Color = Color.FromArgb(50, ChartItemItems[i].BackColor);
                    g.FillPath(databack_sb, databack_gp);

                    databorder_pen.Color = ChartItemItems[i].BackColor;
                    g.DrawPath(databorder_pen, databack_gp);

                    datadot_pen.Color = ChartItemItems[i].BackColor;
                    for (int j = 0; j < ChartItemItems[i].DataPoints.Length; j++) {
                        g.DrawEllipse(datadot_pen, ChartItemItems[i].DataRectF[j]);
                    }
                }
                databack_gp.Dispose();
                databorder_pen.Dispose();
                datadot_pen.Dispose();

            }

            #endregion

            g.SmoothingMode = sm;

            #region 数据选项
            if (OptionAreaShow) {
                float desc_padding = 5;
                float descitem_height = 0;

                SolidBrush descitem_sb = new SolidBrush(Color.White);
                SolidBrush desctext_sb = new SolidBrush(OptionTextColor);
                for (int i = 0; i < ChartItemItems.Count; i++) {
                    descitem_sb.Color = ChartItemItems[i].BackColor;
                    SizeF desc_size = g.MeasureString(ChartItemItems[i].Text, Font);
                    RectangleF desc_item_rect = new RectangleF(ChartMainRect.OptionRect.X + desc_padding, ChartMainRect.OptionRect.Y + descitem_height, 20, 10);
                    RectangleF desctxt_rect = new RectangleF(ChartMainRect.OptionRect.X + desc_padding + desc_item_rect.Width + 5, ChartMainRect.OptionRect.Y + descitem_height, ChartMainRect.OptionRect.Width - desc_padding - desc_item_rect.Width - 5, desc_size.Height);

                    g.FillRectangle(descitem_sb, desc_item_rect);
                    g.DrawString(ChartItemItems[i].Text, Font, desctext_sb, desctxt_rect);

                    descitem_height += desc_size.Height + desc_padding;
                }

                descitem_sb.Dispose();
                desctext_sb.Dispose();
            }
            #endregion

            #region 刻度
            SolidBrush loopscaletext_sb = new SolidBrush(LoopScaleTextColor);
            Pen loopscaletext_pen = new Pen(LoopScaleTextColor);
            for (int i = 0; i < ChartLoopItems.Count; i++) {
                string loopscale_txt = (LoopInterval * (i + 1)).ToString();
                SizeF loopscale_size = g.MeasureString(loopscale_txt, Font);
                g.DrawLine(loopscaletext_pen, ChartLoopItems[i].DataPoints[0].X, ChartLoopItems[i].DataPoints[0].Y, ChartLoopItems[i].DataPoints[0].X + 3, ChartLoopItems[i].DataPoints[0].Y);

                g.DrawString(loopscale_txt, Font, loopscaletext_sb, new RectangleF(ChartLoopItems[i].DataPoints[0].X + 5, ChartLoopItems[i].DataPoints[0].Y - loopscale_size.Height / 2, loopscale_size.Width, loopscale_size.Height));
            }
            loopscaletext_sb.Dispose();
            #endregion

            #region 数据点提示

            if (ChartItemMoveStatus == ChartItemMoveStatuss.Enter) {
                if (SelectItemLine != null) {
                    float datadottipback_padding = 2;
                    databack_sb.Color = Color.FromArgb(100, ChartItemItems[SelectItemLine.ItemIndex].BackColor);
                    Pen tipborder_pen = new Pen(ChartItemItems[SelectItemLine.ItemIndex].BackColor);
                    SolidBrush datadottiptext_sb = new SolidBrush(OptionTipTextColor);
                    StringFormat datadottiptext_sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

                    string datadottip_txt = SelectItemLine.LineIndex >= ChartItemItems[SelectItemLine.ItemIndex].DataTargrt.Count() ? " " : ChartItemItems[SelectItemLine.ItemIndex].DataTargrt[SelectItemLine.LineIndex].ToString();
                    SizeF datadottiptxt_size = g.MeasureString(datadottip_txt, Font);
                    RectangleF datadottip_rect = new RectangleF(ChartItemItems[SelectItemLine.ItemIndex].DataRectF[SelectItemLine.LineIndex].X - (datadottiptxt_size.Width + datadottipback_padding * 2) / 2, ChartItemItems[SelectItemLine.ItemIndex].DataRectF[SelectItemLine.LineIndex].Y - datadottiptxt_size.Height - datadottipback_padding * 3, datadottiptxt_size.Width + datadottipback_padding * 2, datadottiptxt_size.Height + datadottipback_padding * 2);

                    g.FillRectangle(databack_sb, datadottip_rect);
                    g.DrawRectangle(tipborder_pen, datadottip_rect.X, datadottip_rect.Y, datadottip_rect.Width, datadottip_rect.Height);
                    g.DrawString(datadottip_txt, Font, datadottiptext_sb, datadottip_rect, datadottiptext_sf);

                    datadottiptext_sb.Dispose();
                    tipborder_pen.Dispose();
                    datadottiptext_sf.Dispose();
                }
            }

            #endregion
            databack_sb.Dispose();

            #region 标题
            SolidBrush title_sb = new SolidBrush(TitleColor);
            StringFormat title_sf = new StringFormat() { Alignment = StringAlignment.Center };

            g.DrawString(Title, Font, title_sb, ChartMainRect.TitleRect, title_sf);
            title_sb.Dispose();
            title_sf.Dispose();
            #endregion


            #region 边框
            if (BorderShow) {
                Pen border_pen = new Pen(BorderColor, 1);
                g.DrawRectangle(border_pen, ClientRectangle.X, ClientRectangle.Y, ClientRectangle.Width - 1, ClientRectangle.Height - 1);

                if (border_pen != null)
                    border_pen.Dispose();
            }

            #endregion

        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if (ChartMainRect.ChartRect.Contains(e.Location)) {
                for (int i = 0; i < ChartItemItems.Count; i++) {
                    for (int j = 0; j < ChartItemItems[i].DataRectF.Length; j++) {
                        if (ChartItemItems[i].DataRectF[j].Contains(e.Location)) {
                            SelectItemLine = new ItemLine() { ItemIndex = i, LineIndex = j };
                            ChartItemMoveStatus = ChartItemMoveStatuss.Enter;
                            Invalidate();
                            return;
                        }
                    }
                }
                if (ChartItemMoveStatus != ChartItemMoveStatuss.Normal) {
                    ChartItemMoveStatus = ChartItemMoveStatuss.Normal;
                    Invalidate();
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);
            if (ChartItemMoveStatus != ChartItemMoveStatuss.Normal) {
                ChartItemMoveStatus = ChartItemMoveStatuss.Normal;
                Invalidate();
            }
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            InitializeRectangle();
        }

        #endregion

        #region 公开方法

        /// <summary>
        /// 值更改动画中(禁止手动调用)
        /// </summary>
        [Description("值更改动画中(禁止手动调用)")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void Animationing() {
            bool finish = false;
            usedTime += AnimationStaticTimer.timer.Interval;
            if (usedTime > options.AllTransformTime) {
                usedTime = options.AllTransformTime;
                AnimationStaticTimer.AnimationStop(this);
                finish = true;
            }

            double progress = AnimationTimer.GetProgress(AnimationTypes.EaseBoth, options, usedTime);
            if (finish) {
                if (progress < 0)
                    progress = 0;
                if (progress > 1)
                    progress = 1;

                usedTime = 0;
            }

            #region 数据
            PointF chart_center = new PointF(ChartMainRect.ChartRect.X + ChartMainRect.ChartRect.Width / 2, ChartMainRect.ChartRect.Y + ChartMainRect.ChartRect.Height / 2);
            for (int i = 0; i < ChartItemItems.Count; i++) {
                ChartItemItems[i].DataPoints = new PointF[ChartLineItems.Count];
                ChartItemItems[i].DataRectF = new RectangleF[ChartLineItems.Count];

                float sum = ChartLoopItems.Count * LoopInterval;
                int datalen = ChartItemItems[i].DataCurrent.Count();
                int linelen = ChartLineItems.Count;
                for (int j = 0; j < linelen; j++) {
                    float value = (float)(ChartItemItems[i].DataCurrent[j] + (ChartItemItems[i].DataTargrt[j] - ChartItemItems[i].DataBefore[j]) * progress);
                    PointF pointf = chart_center;
                    if (j < datalen) {
                        pointf = ControlCommom.CalculatePointForAngle(chart_center, ChartLineItems[j].LoopRadius * value / sum, ChartLineItems[j].LineAngle);
                    }
                    ChartItemItems[i].DataCurrent[j] = value;
                    ChartItemItems[i].DataPoints[j] = pointf;
                    ChartItemItems[i].DataRectF[j] = new RectangleF(ChartItemItems[i].DataPoints[j].X - 2, ChartItemItems[i].DataPoints[j].Y - 2, 4, 4);
                }
            }
            #endregion
            Invalidate();
        }

        /// <summary>
        /// 动画更新数据
        /// </summary>
        /// <param name="AnimationData"></param>
        public void AnimationChangeData(List<ChartItemAnimationData> AnimationData) {
            if (AnimationData.Count != ChartItemItems.Count)
                return;

            bool dataChanged = false;
            for (int i = 0; i < ChartItemItems.Count; i++) {
                for (int j = 0; j < ChartItemItems[i].DataCurrent.Length; j++) {
                    if (ChartItemItems[i].DataCurrent[j] != AnimationData[i].Data[j]) {
                        dataChanged = true;
                        break;
                    }
                }
            }
            if (dataChanged) {
                for (int i = 0; i < ChartItemItems.Count; i++) {
                    ChartItemItems[i].DataBefore = ChartItemItems[i].DataCurrent;
                    ChartItemItems[i].DataTargrt = AnimationData[i].Data;
                }
                usedTime = 0;
                AnimationStaticTimer.AnimationStart(this);
            }
        }

        /// <summary>
        /// 绑定数据后更新
        /// </summary>
        public void DataBind() {
            for (int i = 0; i < ChartItemItems.Count; i++) {
                ChartItemItems[i].DataBefore = ChartItemItems[i].DataCurrent;
                ChartItemItems[i].DataTargrt = ChartItemItems[i].DataCurrent;
                InitializeRectangle();
                Invalidate();
            }
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 初始化环形配置
        /// </summary>
        private void InitializeChartLoop() {
            ChartLoopItems.Clear();
            for (int i = 0; i < LoopCount; i++) {
                ChartLoopItems.Add(new ChartLoop());
            }
        }

        /// <summary>
        /// 初始化控件布局
        /// </summary>
        private void InitializeRectangle() {
            if (ChartLineItems.Count < 3)
                return;

            float now_radius = 0f;
            float now_angle = DefaultAngle;
            Rectangle rect = new Rectangle(ClientRectangle.X + Padding.Left, ClientRectangle.Y + Padding.Top, ClientRectangle.Width - Padding.Left - Padding.Right, ClientRectangle.Height - Padding.Top - Padding.Bottom);
            Rectangle option_rect = new Rectangle();
            int ptionarea_width = !OptionAreaShow ? 0 : OptionAreaWidth;
            #region Rect
            if (TitleAnchor == TitleAnchors.Top) {
                ChartMainRect.TitleRect = new RectangleF(rect.X, rect.Y, rect.Width, TitleAreaHeight);
                if (ChartAnchor == ChartAnchors.Left) {
                    ChartMainRect.OptionRect = !OptionAreaShow ? option_rect : new RectangleF(rect.Right - ptionarea_width, rect.Y + TitleAreaHeight, ptionarea_width, rect.Height - TitleAreaHeight);
                    ChartMainRect.ChartRect = new RectangleF(rect.X + (rect.Width - ptionarea_width - ChartSize.Width) / 2, rect.Y + TitleAreaHeight + (rect.Height - ChartSize.Height) / 2, ChartSize.Width, ChartSize.Height);
                } else {
                    ChartMainRect.OptionRect = !OptionAreaShow ? option_rect : new RectangleF(rect.X, rect.Y + TitleAreaHeight, ptionarea_width, rect.Height - TitleAreaHeight);
                    ChartMainRect.ChartRect = new RectangleF(rect.X + ptionarea_width + (rect.Width - ptionarea_width - ChartSize.Width) / 2, rect.Y + TitleAreaHeight + (rect.Height - ChartSize.Height) / 2, ChartSize.Width, ChartSize.Height);
                }
            } else {
                ChartMainRect.TitleRect = new RectangleF(rect.X, rect.Bottom - TitleAreaHeight, rect.Width, TitleAreaHeight);
                if (ChartAnchor == ChartAnchors.Left) {
                    ChartMainRect.OptionRect = !OptionAreaShow ? option_rect : new RectangleF(rect.Right - ptionarea_width, rect.Y, ptionarea_width, rect.Height - TitleAreaHeight);
                    ChartMainRect.ChartRect = new RectangleF(rect.X + (rect.Width - ptionarea_width - ChartSize.Width) / 2, rect.Y + (rect.Height - ChartSize.Height) / 2, ChartSize.Width, ChartSize.Height);
                } else {
                    ChartMainRect.OptionRect = !OptionAreaShow ? option_rect : new RectangleF(rect.X, rect.Y, ptionarea_width, rect.Height - TitleAreaHeight);
                    ChartMainRect.ChartRect = new RectangleF(rect.X + ptionarea_width + (rect.Width - ptionarea_width - ChartSize.Width) / 2, rect.Y + (rect.Height - ChartSize.Height) / 2, ChartSize.Width, ChartSize.Height);
                }
            }
            #endregion

            PointF chart_center = new PointF(ChartMainRect.ChartRect.X + ChartMainRect.ChartRect.Width / 2, ChartMainRect.ChartRect.Y + ChartMainRect.ChartRect.Height / 2);
            float chart_radius = Math.Min(ChartMainRect.ChartRect.Width, ChartMainRect.ChartRect.Height) / 2;

            #region 圆环
            for (int i = 0; i < ChartLoopItems.Count; i++) {
                ChartLoopItems[i].DataPoints = new PointF[ChartLineItems.Count];

                now_angle = DefaultAngle;
                now_radius = chart_radius / ChartLoopItems.Count * (i + 1);
                ChartLoopItems[i].LoopCenter = chart_center;
                ChartLoopItems[i].LoopRadius = now_radius;

                for (int j = 0; j < ChartLineItems.Count; j++) {
                    now_angle = DefaultAngle + 360f / ChartLineItems.Count * j;
                    if (now_angle > 360)
                        now_angle -= 360;

                    ChartLoopItems[i].DataPoints[j] = ControlCommom.CalculatePointForAngle(chart_center, now_radius, now_angle);
                }
            }

            #endregion

            #region 角度线
            now_angle = DefaultAngle;
            now_radius = chart_radius / ChartLoopItems.Count * ChartLoopItems.Count;

            for (int j = 0; j < ChartLineItems.Count; j++) {
                now_angle = DefaultAngle + 360f / ChartLineItems.Count * j;
                if (now_angle > 360)
                    now_angle -= 360;

                ChartLineItems[j].LoopCenter = chart_center;
                ChartLineItems[j].LoopRadius = now_radius;
                ChartLineItems[j].LineAngle = now_angle;
                ChartLineItems[j].LineEndPoint = ControlCommom.CalculatePointForAngle(chart_center, now_radius, now_angle);
            }
            #endregion

            #region 数据
            for (int i = 0; i < ChartItemItems.Count; i++) {
                ChartItemItems[i].DataPoints = new PointF[ChartLineItems.Count];
                ChartItemItems[i].DataRectF = new RectangleF[ChartLineItems.Count];

                float sum = ChartLoopItems.Count * LoopInterval;
                int datalen = ChartItemItems[i].DataCurrent.Count();
                int linelen = ChartLineItems.Count;
                for (int j = 0; j < linelen; j++) {
                    PointF pointf = chart_center;
                    if (j < datalen) {
                        pointf = ControlCommom.CalculatePointForAngle(chart_center, ChartLineItems[j].LoopRadius * ChartItemItems[i].DataCurrent[j] / sum, ChartLineItems[j].LineAngle);
                    }
                    ChartItemItems[i].DataPoints[j] = pointf;
                    ChartItemItems[i].DataRectF[j] = new RectangleF(ChartItemItems[i].DataPoints[j].X - 2, ChartItemItems[i].DataPoints[j].Y - 2, 4, 4);
                }
            }
            #endregion

        }

        #endregion

        #region 类

        /// <summary>
        /// 分析图环形配置集合
        /// </summary>
        [Description("分析图环形配置集合")]
        [Editor(typeof(CollectionEditorExt), typeof(UITypeEditor))]
        public sealed class ChartLoopCollection : IList, ICollection, IEnumerable {
            private ArrayList chartLoopList = new ArrayList();
            private RadarChartExt owner;

            public ChartLoopCollection(RadarChartExt owner) {
                this.owner = owner;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                ChartLoop[] listArray = new ChartLoop[chartLoopList.Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (ChartLoop)chartLoopList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(chartLoopList[i], i + index);
                }
            }

            public int Count {
                get {
                    return chartLoopList.Count;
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
                if (!(value is ChartLoop)) {
                    throw new ArgumentException("ChartLoop");
                }
                return Add((ChartLoop)value);
            }

            public int Add(ChartLoop item) {
                chartLoopList.Add(item);
                owner.InitializeRectangle();
                owner.Invalidate();
                return Count - 1;
            }

            public void Clear() {
                chartLoopList.Clear();
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is ChartLoop) {
                    return Contains((ChartLoop)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is ChartLoop) {
                    return chartLoopList.IndexOf(item);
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
                if (!(value is ChartLoop)) {
                    throw new ArgumentException("ChartLoop");
                }
                Remove((ChartLoop)value);
            }

            public void Remove(ChartLoop item) {
                chartLoopList.Remove(item);
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public void RemoveAt(int index) {
                chartLoopList.RemoveAt(index);
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public ChartLoop this[int index] {
                get {
                    if (index >= Count)
                        return null;
                    return (ChartLoop)chartLoopList[index];
                }
                set {
                    chartLoopList[index] = value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            object IList.this[int index] {
                get {
                    return chartLoopList[index];
                }
                set {
                    chartLoopList[index] = (ChartLoop)value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            #endregion

        }

        /// <summary>
        /// 分析图角度线配置集合
        /// </summary>
        [Description("分析图角度线配置集合")]
        [Editor(typeof(CollectionEditorExt), typeof(UITypeEditor))]
        public sealed class ChartLineCollection : IList, ICollection, IEnumerable {
            private ArrayList chartLineList = new ArrayList();
            private RadarChartExt owner;

            public ChartLineCollection(RadarChartExt owner) {
                this.owner = owner;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                ChartLine[] listArray = new ChartLine[chartLineList.Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (ChartLine)chartLineList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(chartLineList[i], i + index);
                }
            }

            public int Count {
                get {
                    return chartLineList.Count;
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
                if (!(value is ChartLine)) {
                    throw new ArgumentException("ChartLine");
                }
                return Add((ChartLine)value);
            }

            public int Add(ChartLine item) {
                chartLineList.Add(item);
                owner.InitializeRectangle();
                owner.Invalidate();
                return Count - 1;
            }

            public void Clear() {
                chartLineList.Clear();
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is ChartLine) {
                    return Contains((ChartLine)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is ChartLine) {
                    return chartLineList.IndexOf(item);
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
                if (!(value is ChartLine)) {
                    throw new ArgumentException("ChartLine");
                }
                Remove((ChartLine)value);
            }

            public void Remove(ChartLine item) {
                chartLineList.Remove(item);
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public void RemoveAt(int index) {
                chartLineList.RemoveAt(index);
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public ChartLine this[int index] {
                get {
                    if (index >= Count)
                        return null;
                    return (ChartLine)chartLineList[index];
                }
                set {
                    chartLineList[index] = value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            object IList.this[int index] {
                get {
                    return chartLineList[index];
                }
                set {
                    chartLineList[index] = (ChartLine)value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            #endregion

        }

        /// <summary>
        /// 分析图选项集合
        /// </summary>
        [Description("分析图选项集合")]
        [Editor(typeof(CollectionEditorExt), typeof(UITypeEditor))]
        public sealed class ChartItemCollection : IList, ICollection, IEnumerable {
            private ArrayList chartItemList = new ArrayList();
            private RadarChartExt owner;

            public ChartItemCollection(RadarChartExt owner) {
                this.owner = owner;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                ChartItem[] listArray = new ChartItem[chartItemList.Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (ChartItem)chartItemList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(chartItemList[i], i + index);
                }
            }

            public int Count {
                get {
                    return chartItemList.Count;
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
                if (!(value is ChartItem)) {
                    throw new ArgumentException("ChartItem");
                }
                return Add((ChartItem)value);
            }

            public int Add(ChartItem value) {
                chartItemList.Add(value);
                return Count - 1;
            }

            public void Clear() {
                chartItemList.Clear();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is ChartItem) {
                    return Contains((ChartItem)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is ChartItem) {
                    return chartItemList.IndexOf(item);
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
                if (!(value is ChartItem)) {
                    throw new ArgumentException("ChartItem");
                }
                chartItemList.Remove((ChartItem)value);
            }

            public void Remove(ChartItem item) {
                chartItemList.Remove(item);
            }

            public void RemoveAt(int index) {
                chartItemList.RemoveAt(index);
            }

            public ChartItem this[int index] {
                get {
                    return (ChartItem)chartItemList[index];
                }
                set {
                    chartItemList[index] = value;
                }
            }

            object IList.this[int index] {
                get {
                    return chartItemList[index];
                }
                set {
                    chartItemList[index] = (ChartItem)value;
                }
            }

            #endregion

        }

        /// <summary>
        /// 分析图信息
        /// </summary>
        [Description("分析图信息")]
        public class ChartRectangle {
            /// <summary>
            /// 雷达分析图标题Rect
            /// </summary>
            public RectangleF TitleRect;
            /// <summary>
            /// 雷达分析图选项Rect
            /// </summary>
            public RectangleF OptionRect;
            /// <summary>
            /// 雷达分析图Rect
            /// </summary>
            public RectangleF ChartRect;
        }

        /// <summary>
        /// 环形对角线
        /// </summary>
        [Description("环形对角线")]
        public class ItemLine {
            /// <summary>
            /// 选项索引
            /// </summary>
            [Description("选项索引")]
            public int ItemIndex { get; set; }
            /// <summary>
            /// 对角线索引
            /// </summary>
            [Description("对角线索引")]
            public int LineIndex { get; set; }
        }

        /// <summary>
        /// 分析图环形配置
        /// </summary>
        [Description("分析图环形配置")]
        public class ChartLoop {
            /// <summary>
            /// 环形中心坐标
            /// </summary>
            [Description("环形中心坐标")]
            public PointF LoopCenter { get; set; }
            /// <summary>
            /// 环形半径
            /// </summary>
            [Description("环形半径")]
            public float LoopRadius { get; set; }
            /// <summary>
            /// 角度值坐标
            /// </summary>
            [Description("角度值坐标")]
            public PointF[] DataPoints { get; set; }
        }

        /// <summary>
        /// 分析图角度线配置
        /// </summary>
        [Description("分析图角度线配置")]
        public class ChartLine {
            /// <summary>
            /// 环形中心坐标
            /// </summary>
            [Browsable(false)]
            [Description("环形中心坐标")]
            public PointF LoopCenter { get; set; }
            /// <summary>
            /// 环形半径
            /// </summary>
            [Browsable(false)]
            [Description("环形半径")]
            public float LoopRadius { get; set; }
            /// <summary>
            /// 角度线文本
            /// </summary>
            [Description("角度线文本")]
            public string LineText { get; set; }
            /// <summary>
            /// 角度线角度
            /// </summary>
            [Browsable(false)]
            [Description("角度线角度")]
            public float LineAngle { get; set; }
            /// <summary>
            /// 角度线终点坐标
            /// </summary>
            [Browsable(false)]
            [Description("角度线终点坐标")]
            public PointF LineEndPoint { get; set; }

        }

        /// <summary>
        /// 分析图选项
        /// </summary>
        [Description("分析图选项")]
        public class ChartItem {
            /// <summary>
            /// 分析图选项文本
            /// </summary>
            [Description("分析图选项文本")]
            public string Text { get; set; }

            /// <summary>
            /// 分析图选项背景颜色
            /// </summary>
            [Description("分析图选项背景颜色")]
            public Color BackColor { get; set; }

            /// <summary>
            /// 当前角度线上数据
            /// </summary>
            [Description("当前角度线上数据")]
            public float[] DataCurrent { get; set; }

            /// <summary>
            /// 运动前角度线上数据
            /// </summary>
            [Description("运动前角度线上数据")]
            public float[] DataBefore { get; set; }
            /// <summary>
            /// 目标角度线上数据
            /// </summary>
            [Description("目标角度线上数据")]
            public float[] DataTargrt { get; set; }

            /// <summary>
            /// 角度线上数据坐标
            /// </summary>
            [Description("角度线上数据坐标")]
            public PointF[] DataPoints { get; set; }

            /// <summary>
            /// 角度线上数据RectF
            /// </summary>
            [Description("角度线上数据RectF")]
            public RectangleF[] DataRectF { get; set; }
        }

        /// <summary>
        /// 分析图选项动画数据
        /// </summary>
        [Description("分析图选项数据")]
        public class ChartItemAnimationData {
            /// <summary>
            /// 角度线上数据
            /// </summary>
            [Description("角度线上数据")]
            public float[] Data { get; set; }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 雷达分析图显示类型
        /// </summary>
        [Description("雷达分析图显示类型")]
        public enum ChartTypes {
            /// <summary>
            /// 圆形
            /// </summary>
            Circle,
            /// <summary>
            /// 菱形
            /// </summary>
            Rhombus
        }

        /// <summary>
        /// 分析图布局
        /// </summary>
        [Description("分析图布局")]
        public enum ChartAnchors {
            /// <summary>
            /// 左边
            /// </summary>
            Left,
            /// <summary>
            /// 右边
            /// </summary>
            Right
        }

        /// <summary>
        /// 描述布局
        /// </summary>
        [Description("描述布局")]
        public enum TitleAnchors {
            /// <summary>
            /// 顶部
            /// </summary>
            Top,
            /// <summary>
            /// 底部
            /// </summary>
            Bottom
        }

        /// <summary>
        /// 分析图选项状态
        /// </summary>
        [Description("分析图选项状态")]
        public enum ChartItemMoveStatuss {
            /// <summary>
            /// 正常
            /// </summary>
            Normal,
            /// <summary>
            /// 鼠标进入
            /// </summary>
            Enter
        }

        #endregion
    }
}
