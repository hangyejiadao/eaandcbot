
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

using DoubleOilHedge.UI.hml.Design;

using WinformControlLibraryExtension;

using Timer = System.Windows.Forms.Timer;

namespace DoubleOilHedge.UI.hml.控件.SlideMenuExt {
    /// <summary>
    /// SlideMenuPanelExt菜单面板控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("SlideMenuPanelExt菜单面板控件")]
    [DefaultProperty("Menu")]
    [DefaultEvent("ItemClick")]
    [TypeConverter(typeof(EmptyConverter))]
    [Designer(typeof(DottedLineBorderExtDesigner))]
    public class SlideMenuPanelExt : Control {
        #region 新增事件

        public delegate void NodeClickEventHandler(object sender, NodeClickEventArgs e);
        private event NodeClickEventHandler nodeClick;
        /// <summary>
        /// 节点单击事件
        /// </summary>
        [Description("节点单击事件")]
        public event NodeClickEventHandler NodeClick {
            add { nodeClick += value; }
            remove { nodeClick -= value; }
        }

        public delegate void DrawNodeEventHandler(object sender, DrawNodeEventArgs e);
        private event DrawNodeEventHandler drawNode;
        /// <summary>
        /// 节点绘制事件
        /// </summary>
        [Description("节点绘制事件")]
        public event DrawNodeEventHandler DrawNode {
            add { drawNode += value; }
            remove { drawNode -= value; }
        }

        public delegate void SelectedChangedEventHandler(object sender, SelectedChangedEventArgs e);
        private event SelectedChangedEventHandler selectedChanged;
        /// <summary>
        /// 选中选项更改事件
        /// </summary>
        [Description("选中选项更改事件")]
        public event SelectedChangedEventHandler SelectedChanged {
            add { selectedChanged += value; }
            remove { selectedChanged -= value; }
        }

        public delegate void DrawPaintEventHandler(object sender, DragPaintEventArgs e);
        private event DrawPaintEventHandler dragPaint;
        /// <summary>
        /// 拖载条绘制事件
        /// </summary>
        [Description("拖载条绘制事件")]
        public event DrawPaintEventHandler DragPaint {
            add { dragPaint += value; }
            remove { dragPaint -= value; }
        }

        #endregion

        #region 停用事件

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler MarginChanged {
            add { base.MarginChanged += value; }
            remove { base.MarginChanged -= value; }
        }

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
        public new event EventHandler BackgroundImageChanged {
            add { base.BackgroundImageChanged += value; }
            remove { base.BackgroundImageChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler BackgroundImageLayoutChanged {
            add { base.BackgroundImageLayoutChanged += value; }
            remove { base.BackgroundImageLayoutChanged -= value; }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new event EventHandler TextChanged {
            add { base.TextChanged += value; }
            remove { base.TextChanged -= value; }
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

        private bool borderShow = true;
        /// <summary>
        /// 是否显示边框
        /// </summary>
        [DefaultValue(true)]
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

        private Color borderColor = Color.FromArgb(100, 128, 128, 128);
        /// <summary>
        /// 边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "100, 128, 128, 128")]
        [Description(" 边框颜色")]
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

        private int lrAnimationAllTimer = 200;
        /// <summary>
        /// 展左右滑动动画总时间(毫秒)
        /// </summary>
        [DefaultValue(200)]
        [Description("展左右滑动动画总时间(毫秒)")]
        public int LRAnimationAllTimer {
            get { return lrAnimationAllTimer; }
            set {
                if (lrAnimationAllTimer == value)
                    return;

                lrAnimationAllTimer = value;
            }
        }

        private int ecAnimationAllTimer = 80;
        /// <summary>
        /// 展开折叠动画总时间(毫秒)
        /// </summary>
        [DefaultValue(80)]
        [Description("展开折叠动画总时间(毫秒)")]
        public int ECAnimationAllTimer {
            get { return ecAnimationAllTimer; }
            set {
                if (ecAnimationAllTimer == value)
                    return;

                ecAnimationAllTimer = value;
                Invalidate();
            }
        }

        private int nodeLRDistance = 10;
        /// <summary>
        /// 节点左右滑动滑动距离
        /// </summary>
        [Description("节点左右滑动滑动距离")]
        [DefaultValue(10)]
        public int NodeLRDistance {
            get { return nodeLRDistance; }
            set {
                if (nodeLRDistance == value || value < 0)
                    return;

                nodeLRDistance = value;
            }
        }

        private int nodeIndent = 16;
        /// <summary>
        /// 节点相对父节点缩进距离(限于NodeContentOrientations.Left)
        /// </summary>
        [Description("节点相对父节点缩进距离(限于NodeContentOrientations.Left)")]
        [DefaultValue(16)]
        public int NodeIndent {
            get { return nodeIndent; }
            set {
                if (nodeIndent == value)
                    return;

                nodeIndent = value;
                Invalidate();
            }
        }

        private bool nodeBorderShow = true;
        /// <summary>
        /// 是否显示节点边框
        /// </summary>
        [DefaultValue(true)]
        [Description("是否显示节点边框")]
        public bool NodeBorderShow {
            get { return nodeBorderShow; }
            set {
                if (nodeBorderShow == value)
                    return;

                nodeBorderShow = value;
                Invalidate();
            }
        }

        private NodeBorderStyles nodeBorderStyle = NodeBorderStyles.AroundBorder;
        /// <summary>
        /// 节点边框风格
        /// </summary>
        [DefaultValue(NodeBorderStyles.AroundBorder)]
        [Description("节点边框风格")]
        public NodeBorderStyles NodeBorderStyle {
            get { return nodeBorderStyle; }
            set {
                if (nodeBorderStyle == value)
                    return;

                nodeBorderStyle = value;
                Invalidate();
            }
        }

        private Color nodeBorderColor = Color.FromArgb(100, 128, 128, 128);
        /// <summary>
        /// 节点边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "100, 128, 128, 128")]
        [Description(" 节点边框颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color NodeBorderColor {
            get { return nodeBorderColor; }
            set {
                if (nodeBorderColor == value)
                    return;

                nodeBorderColor = value;
                Invalidate();
            }
        }

        private int nodeTextPaddingLeft = 0;
        /// <summary>
        /// 节点文本左边距
        /// </summary>
        [Description("节点文本左边距")]
        [DefaultValue(0)]
        public int NodeTextPaddingLeft {
            get { return nodeTextPaddingLeft; }
            set {
                if (nodeTextPaddingLeft == value || value < 0)
                    return;

                nodeTextPaddingLeft = value;
                Invalidate();
            }
        }


        private int nodeTextPaddingRight = 0;
        /// <summary>
        /// 节点文本右边距
        /// </summary>
        [Description("节点文本右边距")]
        [DefaultValue(0)]
        public int NodeTextPaddingRight {
            get { return nodeTextPaddingRight; }
            set {
                if (nodeTextPaddingRight == value || value < 0)
                    return;

                nodeTextPaddingRight = value;
                Invalidate();
            }
        }

        private int nodeImagePaddingLeft = 0;
        /// <summary>
        /// 节点图片左边距
        /// </summary>
        [Description("节点图片左边距")]
        [Localizable(true)]
        [DefaultValue(0)]
        public int NodeImagePaddingLeft {
            get { return nodeImagePaddingLeft; }
            set {
                if (nodeImagePaddingLeft == value || value < 0)
                    return;

                nodeImagePaddingLeft = value;
                Invalidate();
            }
        }

        private int nodeImagePaddingRight = 0;
        /// <summary>
        /// 节点图片右边距
        /// </summary>
        [Description("节点图片右边距")]
        [Localizable(true)]
        [DefaultValue(0)]
        public int NodeImagePaddingRight {
            get { return nodeImagePaddingRight; }
            set {
                if (nodeImagePaddingRight == value || value < 0)
                    return;

                nodeImagePaddingRight = value;
                Invalidate();
            }
        }

        public ToolClass tool;
        /// <summary>
        /// 工具栏
        /// </summary>
        [Description("工具栏")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ToolClass Tool {
            get {
                if (tool == null)
                    tool = new ToolClass(this);
                return tool;
            }
        }

        public NodeMenuClass menu;
        /// <summary>
        /// 菜单
        /// </summary>
        [Description("菜单")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public NodeMenuClass Menu {
            get {
                if (menu == null)
                    menu = new NodeMenuClass(this);
                return menu;
            }
        }

        public NodeMenuTabClass menuTab;
        /// <summary>
        /// 选项
        /// </summary>
        [Description("选项")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public NodeMenuTabClass MenuTab {
            get {
                if (menuTab == null)
                    menuTab = new NodeMenuTabClass(this);
                return menuTab;
            }
        }

        private ScrollClass scroll;
        /// <summary>
        /// 滚动条
        /// </summary>
        [Description("滚动条")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ScrollClass Scroll {
            get {
                if (scroll == null)
                    scroll = new ScrollClass(this);
                return scroll;
            }
        }

        private DragClass drag;
        /// <summary>
        /// 拖载条
        /// </summary>
        [Description("拖载条")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public DragClass Drag {
            get {
                if (drag == null)
                    drag = new DragClass(this);
                return drag;
            }
        }

        private NodeCollection nodeCollection;
        /// <summary>
        /// 节点集合
        /// </summary>
        [DefaultValue(null)]
        [Description("节点集合")]
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public NodeCollection Nodes {
            get {
                if (nodeCollection == null)
                    nodeCollection = new NodeCollection(null);
                return nodeCollection;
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
                return new Size(200, 300);
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        protected override ImeMode DefaultImeMode {
            get {
                return ImeMode.Disable;
            }
        }

        #endregion

        #region 停用属性

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new Padding Margin {
            get {
                return base.Margin;
            }
            set {
                base.Margin = value;
            }
        }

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
        public new Image BackgroundImage {
            get {
                return base.BackgroundImage;
            }
            set {
                base.BackgroundImage = value;
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new ImageLayout BackgroundImageLayout {
            get {
                return base.BackgroundImageLayout;
            }
            set {
                base.BackgroundImageLayout = value;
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
        /// 动画播放定时器
        /// </summary>
        private Timer intervalTimer;

        /// <summary>
        /// 展左右滑动动画参数
        /// </summary>
        private AnimationOptions lrAnimationOptions;
        /// <summary>
        /// 左右滑动节点列表
        /// </summary>
        private List<Node> lrAnimationList = new List<Node>();

        /// <summary>
        /// 展开折叠动画参数
        /// </summary>
        private AnimationOptions ecAnimationOptions;
        /// <summary>
        /// 展开折叠节点列表
        /// </summary>
        private List<Node> ecAnimationList = new List<Node>();

        /// <summary>
        /// 菜单Rect
        /// </summary>
        private Rectangle menuRect = Rectangle.Empty;
        /// <summary>
        /// 真实菜单Rect
        /// </summary>
        private Rectangle realityMenuRect = Rectangle.Empty;

        /// <summary>
        /// 是否显示滚动条
        /// </summary>
        private bool isShowScroll = false;

        /// <summary>
        /// 鼠标按下信息
        /// </summary>
        private MouseDownClass MouseDownInfo = new MouseDownClass();
        /// <summary>
        /// 是否按下鼠标
        /// </summary>
        private bool ismovedown = false;
        /// <summary>
        /// 鼠标按下的坐标
        /// </summary>
        private Point movedownpoint = Point.Empty;

        /// <summary>
        /// 是否按下拖动鼠标
        /// </summary>
        private bool isdrawmovedown = false;
        /// <summary>
        /// 鼠标按下拖动的坐标
        /// </summary>
        private Point drawmovedownpoint = Point.Empty;

        #endregion

        public SlideMenuPanelExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.ContainerControl, true);

            InitializeRectangle();

            if (!DesignMode) {
                lrAnimationOptions = new AnimationOptions() { AllTransformTime = LRAnimationAllTimer };
                ecAnimationOptions = new AnimationOptions() { AllTransformTime = ECAnimationAllTimer };

                intervalTimer = new Timer();
                intervalTimer.Interval = 20;
                intervalTimer.Tick += new EventHandler(intervalTimer_Tick);
            }

        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            Graphics g = e.Graphics;

            #region 背景

            SolidBrush back_sb = new SolidBrush(BackColor);
            g.FillRectangle(back_sb, menuRect);
            back_sb.Dispose();

            #endregion

            #region Drag背景
            if (Drag.Enabled) {
                SolidBrush drag_sb = new SolidBrush(Drag.BackColor);
                g.FillRectangle(drag_sb, Drag.Rect);
                drag_sb.Dispose();

                OnDragPaint(new DragPaintEventArgs() { Rect = Drag.Rect, g = g });
            }
            #endregion

            #region 工具栏
            if (Tool.Enabled) {
                #region 背景
                SolidBrush tool_back_sb = new SolidBrush(Tool.BackColor);
                g.FillRectangle(tool_back_sb, Tool.Rect);
                tool_back_sb.Dispose();
                #endregion

                #region MinBtn
                if (Tool.MinBtn.Enabled) {
                    if (Tool.MinBtn.MouseStatus == NodeMouseStatuss.Enter) {
                        SolidBrush tool_min_back_sb = new SolidBrush(Tool.MinBtn.EnterBackColor);
                        g.FillRectangle(tool_min_back_sb, Tool.MinBtn.Rect);
                        tool_min_back_sb.Dispose();
                    }
                    g.DrawImage(Tool.MinBtn.Image != null ? Tool.MinBtn.Image : Resources.layout, Tool.MinBtn.Rect);
                }
                #endregion

                #region FixedBtn
                if (Tool.FixedBtn.Enabled) {
                    if (Tool.FixedBtn.MouseStatus == NodeMouseStatuss.Enter) {
                        SolidBrush tool_fixed_back_sb = new SolidBrush(Tool.FixedBtn.EnterBackColor);
                        g.FillRectangle(tool_fixed_back_sb, Tool.FixedBtn.Rect);
                        tool_fixed_back_sb.Dispose();
                    }
                    if (Tool.FixedBtn.ButtonChecked) {
                        g.DrawImage(Tool.FixedBtn.CheckImage != null ? Tool.FixedBtn.CheckImage : Resources._fixed, Tool.FixedBtn.Rect);
                    } else {
                        g.DrawImage(Tool.FixedBtn.UncheckImage != null ? Tool.FixedBtn.UncheckImage : Resources.unfixed, Tool.FixedBtn.Rect);
                    }

                }
                #endregion

                #region AllExpandBtn
                if (Tool.AllExpandBtn.Enabled) {
                    if (Tool.AllExpandBtn.MouseStatus == NodeMouseStatuss.Enter) {
                        SolidBrush tool_expand_back_sb = new SolidBrush(Tool.AllExpandBtn.EnterBackColor);
                        g.FillRectangle(tool_expand_back_sb, Tool.AllExpandBtn.Rect);
                        tool_expand_back_sb.Dispose();
                    }
                    g.DrawImage(Tool.AllExpandBtn.Image != null ? Tool.AllExpandBtn.Image : Resources.expandbtn, Tool.AllExpandBtn.Rect);
                }
                #endregion

                #region FirstExpandBtn
                if (Tool.FirstExpandBtn.Enabled) {
                    if (Tool.FirstExpandBtn.MouseStatus == NodeMouseStatuss.Enter) {
                        SolidBrush tool_firstexpand_back_sb = new SolidBrush(Tool.FirstExpandBtn.EnterBackColor);
                        g.FillRectangle(tool_firstexpand_back_sb, Tool.FirstExpandBtn.Rect);
                        tool_firstexpand_back_sb.Dispose();
                    }
                    g.DrawImage(Tool.FirstExpandBtn.Image != null ? Tool.FirstExpandBtn.Image : Resources.expandfirstbtn, Tool.FirstExpandBtn.Rect);
                }
                #endregion

                #region AllCollapseBtn
                if (Tool.AllCollapseBtn.Enabled) {
                    if (Tool.AllCollapseBtn.MouseStatus == NodeMouseStatuss.Enter) {
                        SolidBrush tool_collapse_back_sb = new SolidBrush(Tool.AllCollapseBtn.EnterBackColor);
                        g.FillRectangle(tool_collapse_back_sb, Tool.AllCollapseBtn.Rect);
                        tool_collapse_back_sb.Dispose();
                    }
                    g.DrawImage(Tool.AllCollapseBtn.Image != null ? Tool.AllCollapseBtn.Image : Resources.collapsebtn, Tool.AllCollapseBtn.Rect);
                }
                #endregion

                #region SearchClearBtn
                if (Tool.Search) {
                    if (Tool.SearchClearBtn.MouseStatus == NodeMouseStatuss.Enter) {
                        SolidBrush tool_searchclear_back_sb = new SolidBrush(Tool.SearchClearBtn.EnterBackColor);
                        g.FillRectangle(tool_searchclear_back_sb, Tool.SearchClearBtn.Rect);
                        tool_searchclear_back_sb.Dispose();
                    }
                    g.DrawImage(Tool.SearchClearBtn.Image != null ? Tool.SearchClearBtn.Image : Resources.searchclearbtn, Tool.SearchClearBtn.Rect);
                }
                #endregion
            }
            #endregion

            #region 节点

            #region 颜色

            Pen nodeborder_pen = null;
            LinearGradientBrush nodeborder_lgb = null;
            if (NodeBorderShow) {
                if (NodeBorderStyle == NodeBorderStyles.AroundBorder) {
                    nodeborder_pen = new Pen(NodeBorderColor, 1);
                } else {
                    nodeborder_lgb = new LinearGradientBrush(new PointF(menuRect.X, menuRect.Y), new PointF(menuRect.Right, menuRect.Y), Color.Transparent, Color.Transparent);
                    ColorBlend nodeborder_cb = new ColorBlend();
                    nodeborder_cb.Colors = new Color[] { Color.Transparent, NodeBorderColor, NodeBorderColor, Color.Transparent };
                    nodeborder_cb.Positions = new float[] { 0.0f, 0.23f, 0.70f, 1.0f };
                    nodeborder_lgb.InterpolationColors = nodeborder_cb;
                    nodeborder_pen = new Pen(nodeborder_lgb, 1);
                }
            }

            SolidBrush menu_normal_back_sb = new SolidBrush(Menu.NormalBackColor);
            SolidBrush menu_enter_back_sb = new SolidBrush(Menu.EnterBackColor);
            SolidBrush menu_disable_back_sb = new SolidBrush(Menu.DisableBackColor);

            SolidBrush menu_normal_text_sb = new SolidBrush(Menu.NormalTextColor);
            SolidBrush menu_enter_text_sb = new SolidBrush(Menu.EnterTextColor);
            SolidBrush menu_disable_text_sb = new SolidBrush(Menu.DisableTextColor);


            SolidBrush menutab_normal_back_sb = new SolidBrush(MenuTab.NormalBackColor);
            SolidBrush menutab_enter_back_sb = new SolidBrush(MenuTab.EnterBackColor);
            SolidBrush menutab_selected_back_sb = new SolidBrush(MenuTab.SelectedBackColor);
            SolidBrush menutab_disable_back_sb = new SolidBrush(MenuTab.DisableBackColor);

            SolidBrush menutab_normal_text_sb = new SolidBrush(MenuTab.NormalTextColor);
            SolidBrush menutab_enter_text_sb = new SolidBrush(MenuTab.EnterTextColor);
            SolidBrush menutab_selected_text_sb = new SolidBrush(MenuTab.SelectedTextColor);
            SolidBrush menutab_disable_text_sb = new SolidBrush(MenuTab.DisableTextColor);

            #endregion

            #region 绘制
            Region client_region = null;
            Region menu_region = null;
            if (Tool.Enabled) {
                client_region = g.Clip.Clone();
                menu_region = new Region(menuRect);
                g.Clip = menu_region;
            }

            RecursionNodePaint(Nodes, g, nodeborder_pen
                , menu_normal_back_sb, menu_enter_back_sb, menu_disable_back_sb, menu_normal_text_sb, menu_enter_text_sb, menu_disable_text_sb
                , menutab_normal_back_sb, menutab_enter_back_sb, menutab_selected_back_sb, menutab_disable_back_sb, menutab_normal_text_sb, menutab_enter_text_sb, menutab_selected_text_sb, menutab_disable_text_sb);

            if (menu_region != null) {
                g.Clip = client_region;
                menu_region.Dispose();
            }
            #endregion

            #region 释放全局画笔

            if (nodeborder_pen != null)
                nodeborder_pen.Dispose();

            if (nodeborder_lgb != null)
                nodeborder_lgb.Dispose();

            if (menu_normal_back_sb != null)
                menu_normal_back_sb.Dispose();
            if (menu_enter_back_sb != null)
                menu_enter_back_sb.Dispose();
            if (menu_disable_back_sb != null)
                menu_disable_back_sb.Dispose();

            if (menu_normal_text_sb != null)
                menu_normal_text_sb.Dispose();
            if (menu_enter_text_sb != null)
                menu_enter_text_sb.Dispose();
            if (menu_disable_text_sb != null)
                menu_disable_text_sb.Dispose();


            if (menutab_normal_back_sb != null)
                menutab_normal_back_sb.Dispose();
            if (menutab_enter_back_sb != null)
                menutab_enter_back_sb.Dispose();
            if (menutab_selected_back_sb != null)
                menutab_selected_back_sb.Dispose();
            if (menutab_disable_back_sb != null)
                menutab_disable_back_sb.Dispose();

            if (menutab_normal_text_sb != null)
                menutab_normal_text_sb.Dispose();
            if (menutab_enter_text_sb != null)
                menutab_enter_text_sb.Dispose();
            if (menutab_selected_text_sb != null)
                menutab_selected_text_sb.Dispose();
            if (menutab_disable_text_sb != null)
                menutab_disable_text_sb.Dispose();

            #endregion

            #endregion

            #region 滚动条
            if (realityMenuRect.Height > menuRect.Height) {
                if (!Scroll.Auto || isShowScroll) {
                    #region 画笔
                    SolidBrush bar_back_sb = null;
                    Pen slide_back_pen = null;

                    if (Enabled) {
                        bar_back_sb = new SolidBrush(Scroll.BarNormalBackColor);
                        slide_back_pen = new Pen(Scroll.SlideStatus == ScrollSlideMoveStatus.Normal ? Scroll.SlideNormalBackColor : Scroll.SlideEnterBackColor, Scroll.Thickness);
                    } else {
                        bar_back_sb = new SolidBrush(Scroll.BarDisableBackColor);
                        slide_back_pen = new Pen(Scroll.SlideDisableBackColor, Scroll.Thickness);
                    }

                    if (Scroll.SlideRadius) {
                        slide_back_pen.StartCap = LineCap.Round;
                        slide_back_pen.EndCap = LineCap.Round;
                    }
                    #endregion

                    #region 滑条
                    g.FillRectangle(bar_back_sb, Scroll.Rect);
                    #endregion

                    #region  滑块
                    PointF sp_start = PointF.Empty;
                    PointF sp_end = PointF.Empty;
                    if (Scroll.SlideRadius) {
                        sp_start = new PointF(Scroll.SlideRect.X + Scroll.Thickness / 2, Scroll.SlideRect.Y + Scroll.Thickness / 2);
                        sp_end = new PointF(Scroll.SlideRect.X + Scroll.Thickness / 2, Scroll.SlideRect.Bottom - Scroll.Thickness / 2);
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                    } else {
                        sp_start = new PointF(Scroll.SlideRect.X + Scroll.Thickness / 2, Scroll.SlideRect.Y);
                        sp_end = new PointF(Scroll.SlideRect.X + Scroll.Thickness / 2, Scroll.SlideRect.Bottom);
                    }
                    g.DrawLine(slide_back_pen, sp_start, sp_end);

                    #endregion

                    #region 释放全局画笔

                    if (bar_back_sb != null)
                        bar_back_sb.Dispose();
                    if (slide_back_pen != null)
                        slide_back_pen.Dispose();

                    #endregion
                }
            }
            #endregion

            #region 边框

            if (BorderShow) {
                Pen border_pen = new Pen(BorderColor, 1);
                g.DrawRectangle(border_pen, new Rectangle(ClientRectangle.X, ClientRectangle.Y, (int)(Drag.Rect.X - 1), ClientRectangle.Height - 1));
                border_pen.Dispose();
            }

            #endregion

        }

        protected override void OnMouseEnter(EventArgs e) {
            base.OnMouseEnter(e);

            if (DesignMode)
                return;

            isShowScroll = true;
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);

            if (DesignMode)
                return;

            if (!ismovedown) {
                isShowScroll = false;
            }

            if (Scroll.SlideStatus != ScrollSlideMoveStatus.Normal) {
                Scroll.SlideStatus = ScrollSlideMoveStatus.Normal;
                Invalidate();
            }

            Point point = PointToClient(MousePosition);
            UpdateToolButtonMouseStatus(point);
            UpdateNodeMouseStatus(point);
            AddNodeToLeftRightAnimation(point);
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);

            if (DesignMode)
                return;

            if (!Focused) {
                Focus();
            }

            ismovedown = true;
            Point point = PointToClient(MousePosition);
            movedownpoint = point;

            if (Tool.Enabled && Tool.Rect.Contains(e.Location)) {
                if (Tool.MinBtn.Rect.Contains(e.Location)) {
                    MouseDownInfo.Type = MouseDownTypes.ToolButton;
                    MouseDownInfo.Sender = Tool.MinBtn;
                } else if (Tool.FixedBtn.Rect.Contains(e.Location)) {
                    MouseDownInfo.Type = MouseDownTypes.ToolButton;
                    MouseDownInfo.Sender = Tool.FixedBtn;
                } else if (Tool.AllCollapseBtn.Rect.Contains(e.Location)) {
                    MouseDownInfo.Type = MouseDownTypes.ToolButton;
                    MouseDownInfo.Sender = Tool.AllCollapseBtn;
                } else if (Tool.AllExpandBtn.Rect.Contains(e.Location)) {
                    MouseDownInfo.Type = MouseDownTypes.ToolButton;
                    MouseDownInfo.Sender = Tool.AllExpandBtn;
                } else if (Tool.FirstExpandBtn.Rect.Contains(e.Location)) {
                    MouseDownInfo.Type = MouseDownTypes.ToolButton;
                    MouseDownInfo.Sender = Tool.FirstExpandBtn;
                } else if (Tool.SearchClearBtn.Rect.Contains(e.Location)) {
                    MouseDownInfo.Type = MouseDownTypes.ToolButton;
                    MouseDownInfo.Sender = Tool.SearchClearBtn;
                } else {
                    MouseDownInfo.Type = MouseDownTypes.None;
                    MouseDownInfo.Sender = null;
                }
            } else if (Scroll.Rect.Contains(e.Location)) {
                if (Scroll.SlideRect.Contains(e.Location)) {
                    MouseDownInfo.Type = MouseDownTypes.Scroll;
                    MouseDownInfo.Sender = Scroll;
                } else {
                    MouseDownInfo.Type = MouseDownTypes.None;
                    MouseDownInfo.Sender = null;
                }
            } else if (menuRect.Contains(e.Location)) {
                Node node = FindMouseDownNode(e.Location);
                if (node != null) {
                    MouseDownInfo.Type = MouseDownTypes.MenuNode;
                    MouseDownInfo.Sender = node;
                } else {
                    MouseDownInfo.Type = MouseDownTypes.None;
                    MouseDownInfo.Sender = null;
                }
            } else if (Drag.Enabled && Drag.Rect.Contains(e.Location)) {

                isdrawmovedown = true;
                drawmovedownpoint = MousePosition;
                MouseDownInfo.Type = MouseDownTypes.Drag;
                MouseDownInfo.Sender = Drag;
            } else {
                MouseDownInfo.Type = MouseDownTypes.None;
                MouseDownInfo.Sender = null;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);

            if (DesignMode)
                return;

            ismovedown = false;
            if (ClientRectangle.Contains(e.Location) == false) {
                isShowScroll = false;
                Invalidate();
            }

            if (MouseDownInfo.Type == MouseDownTypes.Drag) {
                Point point = MousePosition;
                int offset = point.X - drawmovedownpoint.X;
                drawmovedownpoint = point;
                Drag.OnDraged(new DragingEventArgs() { X = offset });
                isdrawmovedown = false;
            }

            MouseDownInfo.Type = MouseDownTypes.None;
            MouseDownInfo.Sender = null;
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);

            if (DesignMode)
                return;

            if (ismovedown) {
                Point point = PointToClient(MousePosition);

                if (MouseDownInfo.Type == MouseDownTypes.Scroll) {
                    bool isreset = false;

                    #region scroll
                    if (Scroll.SlideRect.Contains(point)) {
                        if (Scroll.SlideStatus != ScrollSlideMoveStatus.Enter) {
                            Scroll.SlideStatus = ScrollSlideMoveStatus.Enter;
                            isreset = true;
                        }
                    } else {
                        if (Scroll.SlideStatus != ScrollSlideMoveStatus.Normal) {
                            Scroll.SlideStatus = ScrollSlideMoveStatus.Normal;
                            isreset = true;
                        }
                    }
                    #endregion

                    if (ismovedown) {
                        if (MouseDownInfo.Type == MouseDownTypes.Scroll && (ScrollClass)MouseDownInfo.Sender == Scroll) {
                            int offset = point.Y - movedownpoint.Y;
                            movedownpoint = point;

                            MouseMoveWheel(offset);
                        }
                    }

                    if (isreset) {
                        Invalidate();
                    }
                } else if (MouseDownInfo.Type == MouseDownTypes.Drag) {
                    int offset = point.X - movedownpoint.X;
                    movedownpoint = point;
                    Drag.OnDraging(new DragingEventArgs() { X = offset });
                }
            } else {
                UpdateNodeMouseStatus(e.Location);
                AddNodeToLeftRightAnimation(e.Location);
            }

            UpdateToolButtonMouseStatus(e.Location);
            UpdateDrawMouseStatus(e.Location);
        }

        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);

            if (DesignMode)
                return;

            if (e.Button == MouseButtons.Left) {
                if (MouseDownInfo.Type == MouseDownTypes.MenuNode) {
                    AddNodeToExpandCollapseAnimation((Node)MouseDownInfo.Sender, e.Location);
                    UpdateNodeSelectedStatus((Node)MouseDownInfo.Sender, e.Location);
                    OnNodeClick(new NodeClickEventArgs() { Node = (Node)MouseDownInfo.Sender });
                } else if (MouseDownInfo.Type == MouseDownTypes.ToolButton) {
                    if (MouseDownInfo.Sender == Tool.MinBtn) {
                        Tool.MinBtn.OnClick(new EventArgs());
                    } else if (MouseDownInfo.Sender == Tool.FixedBtn) {
                        Tool.FixedBtn.ButtonChecked = !Tool.FixedBtn.ButtonChecked;
                        Tool.FixedBtn.OnClick(new EventArgs());
                        Invalidate();
                    } else if (MouseDownInfo.Sender == Tool.AllCollapseBtn) {
                        ExpandCollapse(false);
                        Tool.AllCollapseBtn.OnClick(new EventArgs());
                    } else if (MouseDownInfo.Sender == Tool.AllExpandBtn) {
                        ExpandCollapse(true);
                        Tool.AllExpandBtn.OnClick(new EventArgs());
                    } else if (MouseDownInfo.Sender == Tool.FirstExpandBtn) {
                        ExpandFirstNode();
                        Tool.FirstExpandBtn.OnClick(new EventArgs());

                    } else if (MouseDownInfo.Sender == Tool.SearchClearBtn) {
                        Tool.SearchText.Text = "";
                        Tool.SearchClearBtn.OnClick(new EventArgs());
                    }
                }
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e) {
            base.OnMouseWheel(e);

            if (DesignMode)
                return;

            int offset = e.Delta > 1 ? -1 : 1;
            MouseMoveWheel(offset);
        }

        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) {
            if (width < Drag.Width + 1) {
                width = Drag.Width + 1;
            }
            if (height < Tool.ButtonHeight + 1) {
                height = Tool.ButtonHeight + 1;
            }
            base.SetBoundsCore(x, y, width, height, specified);
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);

            InitializeDragRectangle();
            InitializeToolRectangle();
            InitializeMenuRectangle();
            Scroll.Rect = new Rectangle((int)Drag.Rect.X - Scroll.Thickness, Tool.Rect.Bottom, Scroll.Thickness, ClientRectangle.Height - Tool.Rect.Height);
            UpdateRealityMenuAndAllNodeRect();
            Invalidate();
        }

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing) {
            if (disposing) {
                if (intervalTimer != null)
                    intervalTimer.Dispose();
            }

            base.Dispose(disposing);
        }

        #endregion

        #region 虚方法

        protected virtual void OnNodeClick(NodeClickEventArgs e) {
            if (nodeClick != null) {
                nodeClick(this, e);
            }
        }

        protected virtual void OnSelectedChanged(SelectedChangedEventArgs e) {
            if (selectedChanged != null) {
                selectedChanged(this, e);
            }
        }

        protected virtual void OnDragPaint(DragPaintEventArgs e) {
            if (dragPaint != null) {
                dragPaint(this, e);
            }
        }

        protected virtual void OnDrawNode(DrawNodeEventArgs e) {
            if (drawNode != null) {
                drawNode(this, e);
            }
        }

        #endregion

        #region  公开方法

        /// <summary>
        /// 刷新所有节点信息(Level、Menu、ContainerHeight、NodeRect)
        /// </summary>
        public void RestMenuNodes() {
            SetNodeLevel();
            UpdateAllNodeContainerHeight();
            UpdateRealityMenuAndAllNodeRect();
            Invalidate();
        }

        /// <summary>
        /// 重新计算所有节点信息(Menu、ContainerHeight、NodeRect)
        /// </summary>
        public void UpdateMenuContentRect() {
            UpdateAllNodeContainerHeight();
            UpdateRealityMenuAndAllNodeRect();
            Invalidate();
        }

        /// <summary>
        /// 过滤并显示节点
        /// </summary>
        /// <param name="text">要查找的文本</param>
        public void FilterByText(string text) {
            for (int i = 0; i < Nodes.Count; i++) {
                RecursionFilter(Nodes[i], text);
            }
            UpdateAllNodeContainerHeight();
            UpdateRealityMenuAndAllNodeRect();
            Invalidate();
        }

        /// <summary>
        /// 只展开第一层节点其余的折叠起来
        /// </summary>
        public void ExpandFirstNode() {
            RecursionExpandFirstNode(Nodes);
            UpdateAllNodeContainerHeight();
            UpdateRealityMenuAndAllNodeRect();
            Invalidate();
        }

        /// <summary>
        /// 放弃过滤查询的结果
        /// </summary>
        public void GiveupFilter() {
            RecursionGiveupFilter(Nodes);
            UpdateAllNodeContainerHeight();
            UpdateRealityMenuAndAllNodeRect();
            Invalidate();
        }

        /// <summary>
        /// 展开或折叠节点
        /// </summary>
        /// <param name="isExpand">是否展开</param>
        public void ExpandCollapse(bool isExpand) {
            RecursionExpandCollapse(Nodes, isExpand);
            UpdateAllNodeContainerHeight();
            UpdateRealityMenuAndAllNodeRect();
            Invalidate();
        }

        /// <summary>
        /// 查找选中节点
        /// </summary>
        /// <returns></returns>
        public Node GetSelectedNode() {
            return RecursionGetSelectedNode(Nodes);
        }

        /// <summary>
        /// 查找选中节点
        /// </summary>
        /// <returns>节点集合状态是否有更新过</returns>
        public bool SetSelectedNode(Node node) {
            bool result = false;
            if (node == null) {
                result = RecursionClearSelectedNode(Nodes);
            } else if (node.ItemType == NodeTypes.Menu) {
                return false;
            } else {
                result = RecursionSetSelectedNode(Nodes, node);
            }
            if (result) {
                Invalidate();
                OnSelectedChanged(new SelectedChangedEventArgs() { Node = node });
            }
            return result;
        }

        /// <summary>
        /// 根据节点文本查找符合条件的节点
        /// </summary>
        /// <param name="text"></param>
        /// <returns></returns>
        public List<Node> FindNodeByText(string text) {
            List<Node> nl = new List<Node>();
            RecursionFindNodeByText(Nodes, text, nl);
            return nl;
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 初始化控件Rect
        /// </summary>
        public void InitializeRectangle() {
            InitializeDragRectangle();
            InitializeToolRectangle();
            InitializeMenuRectangle();
            InitializeRealityMenuRectangle();
            InitializeScrollRectangle();
        }

        /// <summary>
        /// 初始化拖载条Rect
        /// </summary>
        private void InitializeDragRectangle() {
            if (Drag.Enabled) {
                Drag.Rect = new RectangleF(ClientRectangle.Right - Drag.Width, ClientRectangle.Y, Drag.Width, ClientRectangle.Height);
            } else {
                Drag.Rect = new RectangleF(ClientRectangle.Right, ClientRectangle.Y, 0, ClientRectangle.Height);
            }
        }

        /// <summary>
        /// 初始化工具栏Rect
        /// </summary>
        private void InitializeToolRectangle() {
            int tool_btn_padding = 4;
            Size tool_btn_size = new Size(16, 16);
            int tool_height_tmp = Tool.ButtonHeight + (Tool.Search ? Tool.SearchHeight : 0);
            Tool.Rect = new Rectangle(ClientRectangle.X, ClientRectangle.Y, (int)Drag.Rect.X, Tool.Enabled ? tool_height_tmp : 0);

            Tool.MinBtn.Rect = new RectangleF(Tool.Rect.Right - (Tool.MinBtn.Enabled ? tool_btn_padding + tool_btn_size.Width : 0), Tool.Rect.Y + (Tool.ButtonHeight - tool_btn_size.Height) / 2, Tool.MinBtn.Enabled ? tool_btn_size.Width : 0, tool_btn_size.Height);
            Tool.FixedBtn.Rect = new RectangleF(Tool.MinBtn.Rect.X - (Tool.FixedBtn.Enabled ? tool_btn_padding + tool_btn_size.Width : 0), Tool.Rect.Y + (Tool.ButtonHeight - tool_btn_size.Height) / 2, Tool.FixedBtn.Enabled ? tool_btn_size.Width : 0, tool_btn_size.Height);
            Tool.AllExpandBtn.Rect = new RectangleF(Tool.FixedBtn.Rect.X - (Tool.AllExpandBtn.Enabled ? tool_btn_padding + tool_btn_size.Width : 0), Tool.Rect.Y + (Tool.ButtonHeight - tool_btn_size.Height) / 2, Tool.AllExpandBtn.Enabled ? tool_btn_size.Width : 0, tool_btn_size.Height);
            Tool.FirstExpandBtn.Rect = new RectangleF(Tool.AllExpandBtn.Rect.X - (Tool.FirstExpandBtn.Enabled ? tool_btn_padding + tool_btn_size.Width : 0), Tool.Rect.Y + (Tool.ButtonHeight - tool_btn_size.Height) / 2, Tool.FirstExpandBtn.Enabled ? tool_btn_size.Width : 0, tool_btn_size.Height);
            Tool.AllCollapseBtn.Rect = new RectangleF(Tool.FirstExpandBtn.Rect.X - (Tool.AllCollapseBtn.Enabled ? tool_btn_padding + tool_btn_size.Width : 0), Tool.Rect.Y + (Tool.ButtonHeight - tool_btn_size.Height) / 2, Tool.AllCollapseBtn.Enabled ? tool_btn_size.Width : 0, tool_btn_size.Height);

            if (Tool.Search) {
                Tool.SearchClearBtn.Rect = new RectangleF(Tool.Rect.Right - tool_btn_padding - tool_btn_size.Width, Tool.Rect.Bottom - (Tool.SearchHeight - tool_btn_size.Height) / 2 - tool_btn_size.Height, tool_btn_size.Width, tool_btn_size.Height);

                int text_padding = 2;
                Tool.SearchText.Size = new Size((int)(Tool.SearchClearBtn.Rect.X - tool_btn_padding - text_padding * 2), Tool.SearchHeight - text_padding * 2);
                Tool.SearchText.Location = new Point(Tool.Rect.X + text_padding, Tool.Rect.Bottom - (Tool.SearchHeight - Tool.SearchText.Size.Height) / 2 - Tool.SearchText.Size.Height);
            }
        }

        /// <summary>
        /// 初始化菜单Rect
        /// </summary>
        private void InitializeMenuRectangle() {
            menuRect = new Rectangle(ClientRectangle.X, Tool.Rect.Bottom, Tool.Rect.Width, ClientRectangle.Height - Tool.Rect.Height);
        }

        /// <summary>
        /// 初始化真实菜单Rect
        /// </summary>
        private void InitializeRealityMenuRectangle() {
            realityMenuRect = new Rectangle(menuRect.X, menuRect.Y, menuRect.Width, 0);
            UpdateAllNodeContainerHeight();
            UpdateRealityMenuAndAllNodeRect();
        }

        /// <summary>
        /// 初始化滚动条Rect
        /// </summary>
        private void InitializeScrollRectangle() {
            Scroll.Rect = new Rectangle((int)Drag.Rect.X - Scroll.Thickness, Tool.Rect.Bottom, Scroll.Thickness, ClientRectangle.Height - Tool.Rect.Height);
            float bi = menuRect.Height / (float)realityMenuRect.Height;
            if (bi > 1) {
                bi = 1;
            }
            float slide_height = Scroll.Rect.Height * bi;
            if (slide_height < Scroll.SlideMinHeight) {
                slide_height = Scroll.SlideMinHeight;
            }
            Scroll.SlideRect = new RectangleF(Scroll.Rect.X, Scroll.Rect.Y, Scroll.Thickness, slide_height);
        }

        /// <summary>
        /// 开始动画计时器
        /// </summary>
        private void IntervalTimerStart() {
            if (intervalTimer.Enabled == false && (lrAnimationList.Count > 0 || ecAnimationList.Count > 0)) {
                intervalTimer.Enabled = true;
            }
        }

        /// <summary>
        /// 停止动画计时器
        /// </summary>
        private void IntervalTimerStop() {
            if (intervalTimer.Enabled == true && lrAnimationList.Count < 1 && ecAnimationList.Count < 1) {
                intervalTimer.Enabled = false;
            }
        }

        /// <summary>
        /// 更新工具栏按钮鼠标状态
        /// </summary>
        /// <param name="mousePoint"></param>
        private void UpdateToolButtonMouseStatus(Point mousePoint) {
            if (Tool.Enabled) {
                bool is_invalidate = false;
                if (Tool.MinBtn.Enabled) {
                    bool isInButtonRect = Tool.MinBtn.Rect.Contains(mousePoint);
                    if (Tool.MinBtn.MouseStatus == NodeMouseStatuss.Enter != isInButtonRect) {
                        Tool.MinBtn.MouseStatus = isInButtonRect ? NodeMouseStatuss.Enter : NodeMouseStatuss.Normal;
                        is_invalidate = true;
                    }
                }
                if (Tool.FixedBtn.Enabled) {
                    bool isInButtonRect = Tool.FixedBtn.Rect.Contains(mousePoint);
                    if (Tool.FixedBtn.MouseStatus == NodeMouseStatuss.Enter != isInButtonRect) {
                        Tool.FixedBtn.MouseStatus = isInButtonRect ? NodeMouseStatuss.Enter : NodeMouseStatuss.Normal;
                        is_invalidate = true;
                    }
                }
                if (Tool.AllCollapseBtn.Enabled) {
                    bool isInButtonRect = Tool.AllCollapseBtn.Rect.Contains(mousePoint);
                    if (Tool.AllCollapseBtn.MouseStatus == NodeMouseStatuss.Enter != isInButtonRect) {
                        Tool.AllCollapseBtn.MouseStatus = isInButtonRect ? NodeMouseStatuss.Enter : NodeMouseStatuss.Normal;
                        is_invalidate = true;
                    }
                }
                if (Tool.AllExpandBtn.Enabled) {
                    bool isInButtonRect = Tool.AllExpandBtn.Rect.Contains(mousePoint);
                    if (Tool.AllExpandBtn.MouseStatus == NodeMouseStatuss.Enter != isInButtonRect) {
                        Tool.AllExpandBtn.MouseStatus = isInButtonRect ? NodeMouseStatuss.Enter : NodeMouseStatuss.Normal;
                        is_invalidate = true;
                    }
                }
                if (Tool.FirstExpandBtn.Enabled) {
                    bool isInButtonRect = Tool.FirstExpandBtn.Rect.Contains(mousePoint);
                    if (Tool.FirstExpandBtn.MouseStatus == NodeMouseStatuss.Enter != isInButtonRect) {
                        Tool.FirstExpandBtn.MouseStatus = isInButtonRect ? NodeMouseStatuss.Enter : NodeMouseStatuss.Normal;
                        is_invalidate = true;
                    }
                }
                if (Tool.Search) {
                    bool isInButtonRect = Tool.SearchClearBtn.Rect.Contains(mousePoint);
                    if (Tool.SearchClearBtn.MouseStatus == NodeMouseStatuss.Enter != isInButtonRect) {
                        Tool.SearchClearBtn.MouseStatus = isInButtonRect ? NodeMouseStatuss.Enter : NodeMouseStatuss.Normal;
                        is_invalidate = true;
                    }
                }
                if (is_invalidate) {
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// 更新拖动条鼠标状态
        /// </summary>
        /// <param name="mousePoint"></param>
        private void UpdateDrawMouseStatus(Point mousePoint) {
            if (Drag.Enabled) {
                if (Drag.Rect.Contains(mousePoint)) {
                    if (Cursor != Cursors.VSplit)
                        Cursor = Cursors.VSplit;
                } else {
                    if (isdrawmovedown == false) {
                        if (Cursor != Cursors.Default)
                            Cursor = Cursors.Default;
                    }
                }
            }
        }

        /// <summary>
        /// 递归查找查找并节点是否带有指定文本
        /// </summary>
        /// <param name="node"></param>
        /// <param name="text"></param>
        /// <returns></returns>
        private bool RecursionFilter(Node node, string text) {
            bool current_include = node.Text.Contains(text);

            bool children_include = false;
            for (int i = 0; i < node.Children.Count; i++) {
                if (RecursionFilter(node.Children[i], text)) {
                    children_include = true;
                    node.Children[i].Display = true;
                } else {
                    node.Children[i].Display = false;
                }
            }

            node.Display = current_include || children_include ? true : false;
            return node.Display;
        }

        /// <summary>
        /// 递归只展开第一层节点其余的折叠起来
        /// </summary>
        /// <param name="nodeList"></param>
        private void RecursionExpandFirstNode(NodeCollection nodeList) {
            foreach (Node node in nodeList) {
                node.Expand = node.Level == 0 ? true : false;
                RecursionExpandFirstNode(node.Children);
            }
        }

        /// <summary>
        /// 递归放弃过滤查询的结果
        /// </summary>
        /// <param name="nodeList"></param>
        private void RecursionGiveupFilter(NodeCollection nodeList) {
            foreach (Node node in nodeList) {
                node.Display = true;
                RecursionGiveupFilter(node.Children);
            }
        }

        /// <summary>
        /// 递归展开或折叠节点
        /// </summary>
        /// <param name="nodeList"></param>
        /// <param name="isExpand"></param>
        private void RecursionExpandCollapse(NodeCollection nodeList, bool isExpand) {
            foreach (Node node in nodeList) {
                node.Expand = isExpand;
                RecursionExpandCollapse(node.Children, isExpand);
            }
        }

        /// <summary>
        /// 更新节点的鼠标状态
        /// </summary>
        /// <param name="mousePoint">鼠标坐标</param>
        /// <returns>界面是否需要刷新</returns>
        private void UpdateNodeMouseStatus(Point mousePoint) {
            if (RecursionUpdateNodeMouseStatus(Nodes, mousePoint, menuRect.Contains(mousePoint) && !Scroll.Rect.Contains(mousePoint))) {
                Invalidate();
            }
        }

        /// <summary>
        /// 递归更新节点的鼠标状态
        /// </summary>
        /// <param name="nodeList"></param>
        /// <param name="mousePoint"></param>
        /// <param name="isInMenuRect"></param>
        private bool RecursionUpdateNodeMouseStatus(NodeCollection nodeList, Point mousePoint, bool isInMenuRect) {
            bool result = false;
            foreach (Node node in nodeList) {
                if (node.Enabled && node.Display) {
                    if (isInMenuRect && node.Rect.Contains(mousePoint)) {
                        if (node.MouseStatus == NodeMouseStatuss.Normal) {
                            node.MouseStatus = NodeMouseStatuss.Enter;
                            result = true;
                        }
                    } else {
                        if (node.MouseStatus == NodeMouseStatuss.Enter) {
                            node.MouseStatus = NodeMouseStatuss.Normal;
                            result = true;
                        }
                    }
                }
                if (RecursionUpdateNodeMouseStatus(node.Children, mousePoint, isInMenuRect)) {
                    result = true;
                }
            }
            return result;
        }

        /// <summary>
        /// 查找被按下的子节节点
        /// </summary>
        /// <param name="mousePoint">鼠标坐标</param>
        /// <returns>没有为null</returns>
        private Node FindMouseDownNode(Point mousePoint) {
            return RecursionFindMouseDownNode(Nodes, mousePoint);
        }

        /// <summary>
        /// 递归查找被按下的子节节点
        /// </summary>
        /// <param name="nodeList"></param>
        /// <param name="mousePoint"></param>
        private Node RecursionFindMouseDownNode(NodeCollection nodeList, Point mousePoint) {
            foreach (Node node in nodeList) {
                if (node.Enabled && node.Display) {
                    if (node.Rect.Contains(mousePoint)) {
                        return node;
                    }
                }
                Node chileren_node = RecursionFindMouseDownNode(node.Children, mousePoint);
                if (chileren_node != null) {
                    return chileren_node;
                }
            }
            return null;
        }

        /// <summary>
        /// 查找并添加符合条件的节点到左右滑动动画中
        /// </summary>
        /// <param name="mousePoint"></param>
        private void AddNodeToLeftRightAnimation(Point mousePoint) {
            RecursionAddNodeToLeftRightAnimation(Nodes, mousePoint, menuRect.Contains(mousePoint) && !Scroll.Rect.Contains(mousePoint));
            IntervalTimerStart();
        }

        /// <summary>
        /// 递归查找并添加符合条件的节点到左右滑动动画中
        /// </summary>
        /// <param name="nodeList"></param>
        /// <param name="mousePoint"></param>
        /// <param name="isInMenuRect"></param>
        private void RecursionAddNodeToLeftRightAnimation(NodeCollection nodeList, Point mousePoint, bool isInMenuRect) {
            foreach (Node node in nodeList) {
                bool node_text_center = node.ItemType == NodeTypes.Menu ? Menu.ContentOrientation == NodeContentOrientations.Center : MenuTab.ContentOrientation == NodeContentOrientations.Center;
                if (node.Enabled && node.Display && node_text_center == false) {
                    if (isInMenuRect && node.Rect.Contains(mousePoint)) {
                        if (node.LRAnimationStatus == NodeLRAnimationStatuss.Restoreed || node.LRAnimationStatus == NodeLRAnimationStatuss.Restoreing) {
                            node.LRAnimationStatus = NodeLRAnimationStatuss.Slideing;
                            lrAnimationList.Add(node);
                        }
                    } else {
                        if (node.LRAnimationStatus == NodeLRAnimationStatuss.Slideed || node.LRAnimationStatus == NodeLRAnimationStatuss.Slideing) {
                            node.LRAnimationStatus = NodeLRAnimationStatuss.Restoreing;
                            lrAnimationList.Add(node);
                        }
                    }
                }
                RecursionAddNodeToLeftRightAnimation(node.Children, mousePoint, isInMenuRect);
            }
        }

        /// <summary>
        /// 判断指定节点是否符合条件并添加到展开折叠动画中
        /// </summary>
        /// <param name="node"></param>
        /// <param name="mousePoint"></param>
        private void AddNodeToExpandCollapseAnimation(Node node, Point mousePoint) {
            if (node.Enabled && node.Display && node.Rect.Contains(mousePoint)) {
                if (node.ECAnimationStatus == NodeECAnimationStatuss.Expanded || node.ECAnimationStatus == NodeECAnimationStatuss.Expanding)//折叠
                {
                    if (node.ECAnimationTime == 0) {
                        node.ECAnimationTime = ECAnimationAllTimer;
                    }
                    node.ContainerHeightTmp = GetNodeNoAnimationExpandContainerHeight(node);
                    node.ECAnimationStatus = NodeECAnimationStatuss.Collapseing;
                } else//展开
                  {
                    node.ContainerHeightTmp = GetNodeNoAnimationExpandContainerHeight(node);
                    node.ECAnimationStatus = NodeECAnimationStatuss.Expanding;
                }
                ecAnimationList.Add(node);
                IntervalTimerStart();
                Invalidate();
            }
        }

        /// <summary>
        /// 更新节点的选中状态
        /// </summary>
        /// <param name="mousePoint"></param>
        /// <returns></returns>
        private void UpdateNodeSelectedStatus(Node down_node, Point mousePoint) {
            if (down_node.ItemType == NodeTypes.MenuTab) {
                Node node = RecursionUpdateNodeSelectedStatus(Nodes, down_node, mousePoint);
                if (node != null) {
                    Invalidate();
                    OnSelectedChanged(new SelectedChangedEventArgs() { Node = node });
                }
            }
        }

        /// <summary>
        /// 递归更新节点的选中状态并返回该节点
        /// </summary>
        /// <param name="nodeList"></param>
        /// <param name="mousePoint"></param>
        /// <returns></returns>
        private Node RecursionUpdateNodeSelectedStatus(NodeCollection nodeList, Node down_node, Point mousePoint) {
            Node result_node = null;//用来判断是否需要刷新
            foreach (Node node in nodeList) {
                if (down_node == node && node.Enabled && node.Display && node.Rect.Contains(mousePoint)) {
                    if (node.Selected == false) {
                        result_node = node;
                    }
                    node.Selected = true;
                } else {
                    node.Selected = false;
                }
                Node children_node = RecursionUpdateNodeSelectedStatus(node.Children, down_node, mousePoint);
                if (children_node != null) {
                    result_node = children_node;
                }
            }
            return result_node;
        }

        /// <summary>
        /// 递归查找选中节点
        /// </summary>
        /// <param name="nodeList"></param>
        /// <returns></returns>
        private Node RecursionGetSelectedNode(NodeCollection nodeList) {
            foreach (Node node in nodeList) {
                if (node.Selected) {
                    return node;
                }
                Node children_node = RecursionGetSelectedNode(node.Children);
                if (children_node != null) {
                    return children_node;
                }
            }
            return null;
        }

        /// <summary>
        /// 递归设置指定节点为选中节点
        /// </summary>
        /// <param name="nodeList"></param>
        /// <param name="current_node"></param>
        /// <returns>指定节点选中状态是否更改过</returns>
        private bool RecursionSetSelectedNode(NodeCollection nodeList, Node current_node) {
            bool result = false;
            foreach (Node node in nodeList) {
                if (current_node == node) {
                    if (node.Selected == false) {
                        node.Selected = true;
                        result = true;
                    }
                } else {
                    node.Selected = false;
                }
                bool children = RecursionSetSelectedNode(node.Children, current_node);
                if (children == true) {
                    result = children;
                }
            }
            return result;
        }

        /// <summary>
        /// 根据节点文本查找符合条件的节点
        /// </summary>
        /// <param name="nodeList"></param>
        /// <param name="text"></param>
        /// <param name="nl">查找结果集合</param>
        private void RecursionFindNodeByText(NodeCollection nodeList, string text, List<Node> nl) {
            foreach (Node node in nodeList) {
                if (node.Text == text) {
                    nl.Add(node);
                }
                RecursionFindNodeByText(node.Children, text, nl);
            }
        }

        /// <summary>
        /// 递归清除选中节点
        /// </summary>
        /// <param name="nodeList"></param>
        /// <returns>是否找到要清理的选中节点</returns>
        private bool RecursionClearSelectedNode(NodeCollection nodeList) {
            foreach (Node node in nodeList) {
                if (node.Selected) {
                    node.Selected = false;
                    return true;
                }
                bool children = RecursionClearSelectedNode(node.Children);
                if (children == true) {
                    return true;
                }
            }
            return false;
        }

        #region 节点Rect

        /// <summary>
        /// 设置所有节点深度
        /// </summary>
        private void SetNodeLevel() {
            RecursionSetNodeLevel(Nodes);
        }

        /// <summary>
        /// 递归设置所有节点深度
        /// </summary>
        /// <param name="nodeList"></param>
        private void RecursionSetNodeLevel(NodeCollection nodeList) {
            for (int i = 0; i < nodeList.Count; i++) {
                int level = nodeList[i].Parent == null ? 0 : nodeList[i].Parent.Level + 1;
                nodeList[i].Level = level;
                RecursionSetNodeLevel(nodeList[i].Children);
            }
        }

        /// <summary>
        /// 更新所有节点容器高度
        /// </summary>
        private void UpdateAllNodeContainerHeight() {
            for (int i = 0; i < Nodes.Count; i++) {
                Nodes[i].ContainerHeight = RecursionSetNodeContainerHeight(Nodes[i]);
            }
        }

        /// <summary>
        /// 递归设置节点容器高度
        /// </summary>
        /// <param name="node">节点</param>
        /// <returns>返回节点容器高度</returns>
        private int RecursionSetNodeContainerHeight(Node node) {
            int container_height = 0;

            if (node.ItemType == NodeTypes.MenuTab) {
                node.ContainerHeight = container_height;
                return container_height;
            } else {
                if (node.ECAnimationStatus == NodeECAnimationStatuss.Expanded || node.ECAnimationStatus == NodeECAnimationStatuss.Collapseed)//非动画中
                {
                    if (node.ECAnimationStatus == NodeECAnimationStatuss.Expanded) {
                        for (int i = 0; i < node.Children.Count; i++) {
                            if (node.Children[i].Display) {
                                container_height += node.Children[i].ItemType == NodeTypes.Menu ? Menu.Height : MenuTab.Height;
                            }
                            int children_container_height = RecursionSetNodeContainerHeight(node.Children[i]);
                            if (node.Children[i].ItemType == NodeTypes.Menu && (node.Children[i].ECAnimationStatus == NodeECAnimationStatuss.Expanding || node.Children[i].ECAnimationStatus == NodeECAnimationStatuss.Collapseing)) {
                                children_container_height = (int)(children_container_height * AnimationTimer.GetProgress(AnimationTypes.UniformMotion, ecAnimationOptions, node.Children[i].ECAnimationTime));
                            }
                            if (node.Children[i].Display) {
                                container_height += children_container_height;
                            }
                        }
                    } else if (node.ECAnimationStatus == NodeECAnimationStatuss.Collapseed) {
                        container_height = 0;
                    }
                } else if (node.ECAnimationStatus == NodeECAnimationStatuss.Expanding || node.ECAnimationStatus == NodeECAnimationStatuss.Collapseing)//动画中
                  {
                    double progress = AnimationTimer.GetProgress(AnimationTypes.UniformMotion, ecAnimationOptions, node.ECAnimationTime);
                    if (progress > 1) {
                        progress = 1;
                    }
                    if (progress < 0) {
                        progress = 0;
                    }
                    node.ContainerHeight = (int)(node.ContainerHeightTmp * progress);
                    container_height = node.ContainerHeight;
                }

                if (node.Display == false) {
                    container_height = 0;
                }
                node.ContainerHeight = container_height;
                return container_height;
            }
        }

        /// <summary>
        /// 获取指定节点在非动画展开状态下的容器深度
        /// </summary>
        /// <param name="node"></param>
        /// <returns>返回指定节点在非动画展开状态下的容器深度</returns>
        private int GetNodeNoAnimationExpandContainerHeight(Node node) {
            int container_height = 0;

            if (node.ItemType == NodeTypes.MenuTab) {
                return container_height;
            }

            for (int i = 0; i < node.Children.Count; i++) {
                container_height += GetNodeHeight(node.Children[i], node.Children[i].ECAnimationStatus == NodeECAnimationStatuss.Collapseed);
            }
            return container_height;
        }

        /// <summary>
        /// 获取指定节点实际高度(GetNodeNoAnimationExpandContainerHeight 调用)
        /// </summary>
        /// <param name="node">指定节点</param>
        /// <param name="ancestorCollapse">祖先节点是否折叠过</param>
        /// <returns>返回指定节点实际高度</returns>
        private int GetNodeHeight(Node node, bool ancestorCollapse) {
            int container_height = 0;

            if (node.ItemType == NodeTypes.MenuTab) {
                if (node.Display) {
                    container_height += MenuTab.Height;
                }
                return container_height;
            } else {
                if (node.Display) {
                    container_height += Menu.Height;
                }
                if (ancestorCollapse == true) {
                    return container_height;
                } else {
                    for (int i = 0; i < node.Children.Count; i++)//子子节及选项
                    {
                        if (node.Children[i].Display) {
                            bool collapse = ancestorCollapse ? true : node.Children[i].ECAnimationStatus == NodeECAnimationStatuss.Collapseed;
                            container_height += GetNodeHeight(node.Children[i], collapse);
                        }
                    }
                }
            }
            return container_height;
        }

        /// <summary>
        /// 更新计算真实菜单Rect和所有节点Rect
        /// </summary>
        private void UpdateRealityMenuAndAllNodeRect() {
            bool ancestorCollapse = false;//祖先节点是否折叠过
            int height = 0;
            for (int i = 0; i < Nodes.Count; i++) {
                RecursionSetNodeRect(Nodes, Nodes[i], ancestorCollapse);
                if (Nodes[i].Display) {
                    height += (Nodes[i].ItemType == NodeTypes.Menu ? Menu.Height : MenuTab.Height) + Nodes[i].ContainerHeight;
                }
            }

            realityMenuRect = new Rectangle(realityMenuRect.X, realityMenuRect.Y, realityMenuRect.Width, height);


            int y = realityMenuRect.Y;
            if (realityMenuRect.Bottom < menuRect.Bottom) {
                y += menuRect.Bottom - realityMenuRect.Bottom;
            }
            if (y > menuRect.Y) {
                y = menuRect.Y;
            }
            realityMenuRect = new Rectangle(realityMenuRect.X, y, realityMenuRect.Width, realityMenuRect.Height);

            bool ancestorCollapse2 = false;//祖先节点是否折叠过
            int height2 = 0;
            for (int i = 0; i < Nodes.Count; i++) {
                RecursionSetNodeRect(Nodes, Nodes[i], ancestorCollapse2);
                if (Nodes[i].Display) {
                    height2 += (Nodes[i].ItemType == NodeTypes.Menu ? Menu.Height : MenuTab.Height) + Nodes[i].ContainerHeight;
                }
            }

            UpdateScrollSlideRectLocation();
        }

        /// <summary>
        /// 更新滑块的RectLocation
        /// </summary>
        public void UpdateScrollSlideRectLocation() {
            float slide_height = Scroll.Rect.Height * (menuRect.Height / (float)realityMenuRect.Height);
            if (slide_height < Scroll.SlideMinHeight) {
                slide_height = Scroll.SlideMinHeight;
            }
            float h = menuRect.Y - realityMenuRect.Y;
            if (realityMenuRect.Y < 0) {
                h = menuRect.Y + Math.Abs(realityMenuRect.Y);
            }
            float slide_y = Scroll.Rect.Y + (Scroll.Rect.Height - slide_height) * h / (realityMenuRect.Height - menuRect.Height);

            Scroll.SlideRect = new RectangleF(Scroll.Rect.X, slide_y, Scroll.SlideRect.Width, slide_height);

        }

        /// <summary>
        /// 递归设置节点Rect
        /// </summary>
        /// <param name="nodeList">和节点相同位置的列表</param>
        /// <param name="node">节点</param>
        /// <param name="ancestorCollapse">祖先节点是否折叠过</param>
        private void RecursionSetNodeRect(NodeCollection nodeList, Node node, bool ancestorCollapse) {
            int node_index = nodeList.IndexOf(node);//节点在列表的索引值
            int node_x = 0;
            int node_y = 0;
            int node_h = 0;
            if (ancestorCollapse == true) {
                if (node.Parent.ECAnimationStatus == NodeECAnimationStatuss.Expanding || node.Parent.ECAnimationStatus == NodeECAnimationStatuss.Collapseing) {
                    node_h = node.ItemType == NodeTypes.Menu ? Menu.Height : MenuTab.Height;
                }

                if (node_index == 0)//0索引
                {
                    if (node.Level == 0)//0深度
                    {
                        node_y = realityMenuRect.Top;
                    } else {
                        node_y = (int)node.Parent.Rect.Bottom;
                    }
                } else {
                    int k_index = -1;
                    for (int k = node_index - 1; k >= 0; k--) {
                        if (nodeList[k].Display) {
                            k_index = k;
                            break;
                        }
                    }
                    if (k_index > -1) {
                        node_y = (int)nodeList[k_index].Rect.Bottom;
                    } else {
                        if (node.Level == 0) {
                            node_y = realityMenuRect.Top;
                        } else {
                            node_y = (int)node.Parent.Rect.Bottom;
                        }
                    }
                }
            } else {
                node_h = node.ItemType == NodeTypes.Menu ? Menu.Height : MenuTab.Height;
                if (node_index == 0) {
                    if (node.Level == 0) {
                        node_y = realityMenuRect.Top;
                    } else {
                        node_y = (int)node.Parent.Rect.Bottom;
                    }
                } else {
                    int k_index = -1;
                    for (int k = node_index - 1; k >= 0; k--) {
                        if (nodeList[k].Display) {
                            k_index = k;
                            break;
                        }
                    }
                    if (k_index > -1) {
                        node_y = (int)(nodeList[k_index].Rect.Bottom + nodeList[k_index].ContainerHeight);
                    } else {
                        if (node.Level == 0) {
                            node_y = realityMenuRect.Top;
                        } else {
                            node_y = (int)node.Parent.Rect.Bottom;
                        }
                    }
                }
            }

            node.Rect = new RectangleF(node_x, node_y, menuRect.Width, node_h);

            for (int i = 0; i < node.Children.Count; i++) {
                if (node.Parent != null && (node.Parent.ECAnimationStatus == NodeECAnimationStatuss.Expanding || node.Parent.ECAnimationStatus == NodeECAnimationStatuss.Collapseing)) {
                    ancestorCollapse = false;
                }
                bool collapse = ancestorCollapse ? true : node.ECAnimationStatus == NodeECAnimationStatuss.Collapseed ? true : false;
                RecursionSetNodeRect(node.Children, node.Children[i], collapse);
            }
        }

        /// <summary>
        /// 滚动条移动或鼠标滚轮移动
        /// </summary>
        /// <param name="offset"></param>
        private void MouseMoveWheel(int offset) {
            float y = Scroll.SlideRect.Y;
            y += offset;
            if (y < Scroll.Rect.Y) {
                y = Scroll.Rect.Y;
            }
            if (y > Scroll.Rect.Bottom - Scroll.SlideRect.Height) {
                y = Scroll.Rect.Bottom - Scroll.SlideRect.Height;
            }

            Scroll.SlideRect = new RectangleF(Scroll.SlideRect.Location.X, y, Scroll.SlideRect.Width, Scroll.SlideRect.Height);

            float bi = (float)(Scroll.SlideRect.Y - Scroll.Rect.Y) / (float)(Scroll.Rect.Height - Scroll.SlideRect.Height);

            float scroll_h = realityMenuRect.Height - menuRect.Height < 0 ? 0 : realityMenuRect.Height - menuRect.Height;
            realityMenuRect.Y = (int)(menuRect.Y - scroll_h * bi);


            bool ancestorCollapse = false;//祖先节点是否折叠过
            int height = 0;
            for (int i = 0; i < Nodes.Count; i++) {
                RecursionSetNodeRect(Nodes, Nodes[i], ancestorCollapse);
                if (Nodes[i].Display) {
                    height += (Nodes[i].ItemType == NodeTypes.Menu ? Menu.Height : MenuTab.Height) + Nodes[i].ContainerHeight;
                }
            }

            Invalidate();
        }

        #endregion

        #region 绘制

        /// <summary>
        /// 递归绘制所有节点
        /// </summary>
        /// <param name="nodeList"></param>
        /// <param name="g"></param>
        /// <param name="nodeborder_pen"></param>
        /// <param name="menu_normal_back_sb"></param>
        /// <param name="menu_enter_back_sb"></param>
        /// <param name="menu_disable_back_sb"></param>
        /// <param name="menu_normal_text_sb"></param>
        /// <param name="menu_enter_text_sb"></param>
        /// <param name="menu_disable_text_sb"></param>
        /// <param name="menutab_normal_back_sb"></param>
        /// <param name="menutab_enter_back_sb"></param>
        /// <param name="menutab_selected_back_sb"></param>
        /// <param name="menutab_disable_back_sb"></param>
        /// <param name="menutab_normal_text_sb"></param>
        /// <param name="menutab_enter_text_sb"></param>
        /// <param name="menutab_selected_text_sb"></param>
        /// <param name="menutab_disable_text_sb"></param>
        private void RecursionNodePaint(NodeCollection nodeList, Graphics g, Pen nodeborder_pen
            , SolidBrush menu_normal_back_sb, SolidBrush menu_enter_back_sb, SolidBrush menu_disable_back_sb, SolidBrush menu_normal_text_sb, SolidBrush menu_enter_text_sb, SolidBrush menu_disable_text_sb
            , SolidBrush menutab_normal_back_sb, SolidBrush menutab_enter_back_sb, SolidBrush menutab_selected_back_sb, SolidBrush menutab_disable_back_sb, SolidBrush menutab_normal_text_sb, SolidBrush menutab_enter_text_sb, SolidBrush menutab_selected_text_sb, SolidBrush menutab_disable_text_sb) {
            for (int i = 0; i < nodeList.Count; i++) {
                #region 绘制当前节点

                if (nodeList[i].Display && nodeList[i].Rect.Bottom >= ClientRectangle.Y && nodeList[i].Rect.Y <= ClientRectangle.Bottom) {
                    SolidBrush commom_back_sb = null;
                    SolidBrush commom_text_sb = null;
                    bool custom_back_sb = false;
                    bool custom_text_sb = false;

                    if (nodeList[i].Enabled == false) {
                        if (nodeList[i].DisableBackColor == Color.Empty) {
                            commom_back_sb = nodeList[i].ItemType == NodeTypes.Menu ? menu_disable_back_sb : menutab_disable_back_sb;
                        } else {
                            custom_back_sb = true;
                            commom_back_sb = new SolidBrush(nodeList[i].DisableBackColor);
                        }
                        if (nodeList[i].DisableTextColor == Color.Empty) {
                            commom_text_sb = nodeList[i].ItemType == NodeTypes.Menu ? menu_disable_text_sb : menutab_disable_text_sb;
                        } else {
                            custom_text_sb = true;
                            commom_text_sb = new SolidBrush(nodeList[i].DisableTextColor);
                        }
                    } else {
                        if (nodeList[i].MouseStatus == NodeMouseStatuss.Enter) {
                            if (nodeList[i].EnterBackColor == Color.Empty) {
                                commom_back_sb = nodeList[i].ItemType == NodeTypes.Menu ? menu_enter_back_sb : menutab_enter_back_sb;
                            } else {
                                custom_back_sb = true;
                                commom_back_sb = new SolidBrush(nodeList[i].EnterBackColor);
                            }
                            if (nodeList[i].EnterTextColor == Color.Empty) {
                                commom_text_sb = nodeList[i].ItemType == NodeTypes.Menu ? menu_enter_text_sb : menutab_enter_text_sb;
                            } else {
                                custom_text_sb = true;
                                commom_text_sb = new SolidBrush(nodeList[i].EnterTextColor);
                            }
                        } else {
                            if (nodeList[i].Selected == true) {
                                if (nodeList[i].SelectedBackColor == Color.Empty) {
                                    commom_back_sb = nodeList[i].ItemType == NodeTypes.Menu ? menu_normal_back_sb : menutab_selected_back_sb;
                                } else {
                                    custom_back_sb = true;
                                    commom_back_sb = new SolidBrush(nodeList[i].SelectedBackColor);
                                }
                                if (nodeList[i].SelectedTextColor == Color.Empty) {
                                    commom_text_sb = nodeList[i].ItemType == NodeTypes.Menu ? menu_normal_text_sb : menutab_selected_text_sb;
                                } else {
                                    custom_text_sb = true;
                                    commom_text_sb = new SolidBrush(nodeList[i].SelectedTextColor);
                                }
                            } else {
                                if (nodeList[i].NormalBackColor == Color.Empty) {
                                    commom_back_sb = nodeList[i].ItemType == NodeTypes.Menu ? menu_normal_back_sb : menutab_normal_back_sb;
                                } else {
                                    custom_back_sb = true;
                                    commom_back_sb = new SolidBrush(nodeList[i].NormalBackColor);
                                }
                                if (nodeList[i].NormalTextColor == Color.Empty) {
                                    commom_text_sb = nodeList[i].ItemType == NodeTypes.Menu ? menu_normal_text_sb : menutab_normal_text_sb;
                                } else {
                                    custom_text_sb = true;
                                    commom_text_sb = new SolidBrush(nodeList[i].NormalTextColor);
                                }
                            }
                        }
                    }

                    NodePaint(nodeList[i], g, nodeborder_pen, commom_back_sb, commom_text_sb);

                    if (custom_back_sb && commom_back_sb != null)
                        commom_back_sb.Dispose();
                    if (custom_text_sb && commom_text_sb != null)
                        commom_text_sb.Dispose();
                }

                #endregion

                #region 绘制子节点

                if (nodeList[i].ItemType == NodeTypes.Menu) {
                    if (nodeList[i].ECAnimationStatus == NodeECAnimationStatuss.Expanding || nodeList[i].ECAnimationStatus == NodeECAnimationStatuss.Expanded || nodeList[i].ECAnimationStatus == NodeECAnimationStatuss.Collapseing) {
                        Region container_region = null;
                        Region animation_region = null;
                        if (nodeList[i].ECAnimationStatus == NodeECAnimationStatuss.Expanding || nodeList[i].ECAnimationStatus == NodeECAnimationStatuss.Collapseing) {
                            container_region = g.Clip.Clone();
                            animation_region = new Region(new RectangleF(nodeList[i].Rect.X, nodeList[i].Rect.Bottom, nodeList[i].Rect.Width, nodeList[i].ContainerHeight));
                            g.Clip = animation_region;
                        }

                        RecursionNodePaint(nodeList[i].Children, g, nodeborder_pen
                             , menu_normal_back_sb, menu_enter_back_sb, menu_disable_back_sb, menu_normal_text_sb, menu_enter_text_sb, menu_disable_text_sb
                             , menutab_normal_back_sb, menutab_enter_back_sb, menutab_selected_back_sb, menutab_disable_back_sb, menutab_normal_text_sb, menutab_enter_text_sb, menutab_selected_text_sb, menutab_disable_text_sb);

                        if (animation_region != null) {
                            g.Clip = container_region;
                            animation_region.Dispose();
                        }
                    }

                }

                #endregion
            }
        }


        /// <summary>
        /// 绘制当前节点
        /// </summary>
        /// <param name="node"></param>
        /// <param name="g"></param>
        /// <param name="nodeborder_pen"></param>
        /// <param name="commom_back_sb"></param>
        /// <param name="commom_text_sb"></param>
        protected virtual void NodePaint(Node node, Graphics g, Pen nodeborder_pen, SolidBrush commom_back_sb, SolidBrush commom_text_sb) {
            #region 节点背景
            g.FillRectangle(commom_back_sb, node.Rect);
            #endregion

            #region 节点文本

            SizeF text_size = g.MeasureString(node.Text, Font);
            float text_x = 0;
            switch (node.ItemType == NodeTypes.Menu ? Menu.ContentOrientation : MenuTab.ContentOrientation) {
                case NodeContentOrientations.Left: {
                        int fold_image_w = Menu.FoldImageShow && Menu.FoldImageOrientation == NodeImageOrientations.Left ? Menu.FoldImageSize.Width + Menu.FoldImagePaddingLeft + Menu.FoldImagePaddingRight : 0;
                        int image_w = node.ItemType == NodeTypes.Menu ? Menu.ImageShow ? Menu.ImageSize.Width + NodeImagePaddingLeft + NodeImagePaddingRight : 0 : MenuTab.ImageShow ? MenuTab.ImageSize.Width + NodeImagePaddingLeft + NodeImagePaddingRight : 0;
                        if (node.LRAnimationStatus == NodeLRAnimationStatuss.Restoreed) {
                            text_x = node.Rect.X + node.Level * NodeIndent + fold_image_w + image_w + NodeTextPaddingLeft;
                        } else if (node.LRAnimationStatus == NodeLRAnimationStatuss.Slideed) {
                            text_x = node.Rect.X + node.Level * NodeIndent + fold_image_w + image_w + NodeTextPaddingLeft + NodeLRDistance;
                        } else if (node.LRAnimationStatus == NodeLRAnimationStatuss.Slideing) {
                            text_x = node.Rect.X + node.Level * NodeIndent + fold_image_w + image_w + NodeTextPaddingLeft + (float)(NodeLRDistance * AnimationTimer.GetProgress(AnimationTypes.EaseOut, lrAnimationOptions, node.LRAnimationTime));
                        } else if (node.LRAnimationStatus == NodeLRAnimationStatuss.Restoreing) {
                            text_x = node.Rect.X + node.Level * NodeIndent + fold_image_w + image_w + NodeTextPaddingLeft + (float)(NodeLRDistance * AnimationTimer.GetProgress(AnimationTypes.EaseOut, lrAnimationOptions, LRAnimationAllTimer - node.LRAnimationTime));
                        }
                        break;
                    }
                case NodeContentOrientations.Center: {
                        text_x = node.Rect.X + (node.Rect.Width - text_size.Width) / 2f;
                        break;
                    }
                case NodeContentOrientations.Right: {
                        int fold_image_w = Menu.FoldImageShow && Menu.FoldImageOrientation == NodeImageOrientations.Right ? Menu.FoldImageSize.Width + Menu.FoldImagePaddingLeft + Menu.FoldImagePaddingRight : 0;
                        int image_w = 0;
                        if (node.ItemType == NodeTypes.Menu) {
                            if (Menu.ImageShow && (Menu.ContentOrientation != NodeContentOrientations.Right && Menu.ContentOrientation != NodeContentOrientations.Right || Menu.ContentOrientation == NodeContentOrientations.Right && Menu.ContentOrientation == NodeContentOrientations.Right)) {
                                image_w = Menu.ImageSize.Width + NodeImagePaddingLeft + NodeImagePaddingRight;
                            }
                        } else {
                            if (MenuTab.ImageShow && (MenuTab.ContentOrientation != NodeContentOrientations.Right && MenuTab.ContentOrientation != NodeContentOrientations.Right || MenuTab.ContentOrientation == NodeContentOrientations.Right && MenuTab.ContentOrientation == NodeContentOrientations.Right)) {
                                image_w = MenuTab.ImageSize.Width + NodeImagePaddingLeft + NodeImagePaddingRight;
                            }
                        }

                        if (node.LRAnimationStatus == NodeLRAnimationStatuss.Restoreed) {
                            text_x = node.Rect.Right - fold_image_w - image_w - NodeTextPaddingRight - text_size.Width;
                        } else if (node.LRAnimationStatus == NodeLRAnimationStatuss.Slideed) {
                            text_x = node.Rect.Right - fold_image_w - image_w - NodeTextPaddingRight - text_size.Width - NodeLRDistance;
                        } else if (node.LRAnimationStatus == NodeLRAnimationStatuss.Slideing) {
                            text_x = node.Rect.Right - fold_image_w - image_w - NodeTextPaddingRight - text_size.Width - (float)(NodeLRDistance * AnimationTimer.GetProgress(AnimationTypes.EaseOut, lrAnimationOptions, node.LRAnimationTime));
                        } else if (node.LRAnimationStatus == NodeLRAnimationStatuss.Restoreing) {
                            text_x = node.Rect.Right - fold_image_w - image_w - NodeTextPaddingRight - text_size.Width - (float)(NodeLRDistance * AnimationTimer.GetProgress(AnimationTypes.EaseOut, lrAnimationOptions, LRAnimationAllTimer - node.LRAnimationTime));
                        }
                        break;
                    }
            }
            RectangleF text_rect = new RectangleF(text_x, node.Rect.Y + (node.Rect.Height - text_size.Height) / 2f, text_size.Width, text_size.Height);
            g.DrawString(node.Text, Font, commom_text_sb, text_rect);

            #endregion

            #region 节点图片
            if (node.ItemType == NodeTypes.Menu) {
                Image image = node.Image != null ? node.Image : Menu.Image;
                if (Menu.ImageShow && image != null) {
                    Rectangle image_rect = new Rectangle((int)(text_rect.X - Menu.ImageSize.Width - NodeTextPaddingLeft - NodeImagePaddingRight), (int)(node.Rect.Y + (node.Rect.Height - Menu.ImageSize.Height) / 2), Menu.ImageSize.Width, Menu.ImageSize.Height);
                    if (Menu.ContentOrientation == NodeContentOrientations.Right) {
                        image_rect = new Rectangle((int)(text_rect.Right + NodeTextPaddingLeft), (int)(node.Rect.Y + (node.Rect.Height - Menu.ImageSize.Height) / 2), Menu.ImageSize.Width, Menu.ImageSize.Height);
                    }
                    g.DrawImage(image, image_rect);
                }
            } else {
                Image image = node.Image != null ? node.Image : MenuTab.Image;
                if (MenuTab.ImageShow && image != null) {
                    Rectangle image_rect = new Rectangle((int)(text_rect.X - MenuTab.ImageSize.Width - NodeTextPaddingLeft - NodeImagePaddingRight), (int)(node.Rect.Y + (node.Rect.Height - MenuTab.ImageSize.Height) / 2), MenuTab.ImageSize.Width, MenuTab.ImageSize.Height);
                    if (Menu.ContentOrientation == NodeContentOrientations.Right) {
                        image_rect = new Rectangle((int)(text_rect.Right + NodeTextPaddingLeft), (int)(node.Rect.Y + (node.Rect.Height - MenuTab.ImageSize.Height) / 2), MenuTab.ImageSize.Width, MenuTab.ImageSize.Height);
                    }
                    g.DrawImage(image, image_rect);
                }
            }

            #endregion

            #region 节点展开折叠图片

            if (Menu.FoldImageShow && node.ItemType == NodeTypes.Menu) {
                Rectangle image_rect = new Rectangle((int)(node.Rect.Right - Menu.FoldImageSize.Width - Menu.FoldImagePaddingRight), (int)(node.Rect.Y + (node.Rect.Height - Menu.FoldImageSize.Height) / 2), Menu.FoldImageSize.Width, Menu.FoldImageSize.Height);
                if (Menu.FoldImageOrientation == NodeImageOrientations.Left) {
                    image_rect = new Rectangle((int)(node.Rect.X + Menu.FoldImagePaddingLeft), (int)(node.Rect.Y + (node.Rect.Height - Menu.FoldImageSize.Height) / 2), Menu.FoldImageSize.Width, Menu.FoldImageSize.Height);
                }
                if (node.ECAnimationStatus == NodeECAnimationStatuss.Expanded) {
                    if (Menu.FoldImageExpand != null) {
                        g.DrawImage(Menu.FoldImageExpand, image_rect);
                    }
                } else {
                    if (Menu.FoldImageCollapse != null) {
                        g.DrawImage(Menu.FoldImageCollapse, image_rect);
                    }
                }
            }

            #endregion

            #region 自定义节点绘制事件
            OnDrawNode(new DrawNodeEventArgs() { Node = node, TextRect = text_rect, g = g });
            #endregion

            #region 节点边框

            if (NodeBorderShow) {
                if (NodeBorderStyle == NodeBorderStyles.AroundBorder) {
                    g.DrawRectangle(nodeborder_pen, node.Rect.X, node.Rect.Y, node.Rect.Width - 1, node.Rect.Height);
                } else {
                    if (node.ItemType == NodeTypes.Menu) {
                        if (node.ECAnimationStatus == NodeECAnimationStatuss.Collapseed || node.Children.Count < 1) {
                            g.DrawLine(nodeborder_pen, node.Rect.X, node.Rect.Bottom - 1, node.Rect.Right, node.Rect.Bottom - 1);
                        }
                    } else {
                        if (node.Parent != null) {
                            int index = node.Parent.Children.IndexOf(node);
                            if (index == node.Parent.Children.Count - 1) {
                                g.DrawLine(nodeborder_pen, node.Rect.X, node.Rect.Bottom - 1, node.Rect.Right, node.Rect.Bottom - 1);
                            }
                        }
                    }
                }
            }

            #endregion
        }

        #endregion

        #region 动画

        /// <summary>
        /// 动画进行中事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void intervalTimer_Tick(object sender, EventArgs e) {
            #region 左右滑动
            for (int i = 0; i < lrAnimationList.Count; i++) {
                lrAnimationList[i].LRAnimationTime += intervalTimer.Interval;
                if (lrAnimationList[i].LRAnimationTime > LRAnimationAllTimer) {
                    lrAnimationList[i].LRAnimationTime = LRAnimationAllTimer;
                }
                Invalidate();
                if (lrAnimationList[i].LRAnimationTime == LRAnimationAllTimer) {
                    if (lrAnimationList[i].LRAnimationStatus == NodeLRAnimationStatuss.Slideing) {
                        lrAnimationList[i].LRAnimationStatus = NodeLRAnimationStatuss.Slideed;
                        lrAnimationList[i].LRAnimationTime = 0;
                        IntervalTimerStop();
                    } else if (lrAnimationList[i].LRAnimationStatus == NodeLRAnimationStatuss.Restoreing) {
                        lrAnimationList[i].LRAnimationStatus = NodeLRAnimationStatuss.Restoreed;
                        lrAnimationList[i].LRAnimationTime = 0;
                        IntervalTimerStop();
                    }
                }
            }

            List<Node> lrAnimationList_tmp = new List<Node>();

            for (int i = 0; i < lrAnimationList.Count; i++) {
                if (lrAnimationList[i].LRAnimationStatus == NodeLRAnimationStatuss.Slideing || lrAnimationList[i].LRAnimationStatus == NodeLRAnimationStatuss.Restoreing) {
                    lrAnimationList_tmp.Add(lrAnimationList[i]);
                }
            }
            lrAnimationList = lrAnimationList_tmp;

            #endregion

            #region  展开折叠

            for (int i = 0; i < ecAnimationList.Count; i++) {
                if (ecAnimationList[i].ECAnimationStatus == NodeECAnimationStatuss.Expanding) {
                    ecAnimationList[i].ECAnimationTime += intervalTimer.Interval;
                    if (ecAnimationList[i].ECAnimationTime > ECAnimationAllTimer) {
                        ecAnimationList[i].ECAnimationTime = ECAnimationAllTimer;
                    }


                    if (ecAnimationList[i].ECAnimationTime == ECAnimationAllTimer) {
                        ecAnimationList[i].ECAnimationStatus = NodeECAnimationStatuss.Expanded;
                        ecAnimationList[i].ECAnimationTime = 0;
                        IntervalTimerStop();
                    }
                } else if (ecAnimationList[i].ECAnimationStatus == NodeECAnimationStatuss.Collapseing) {
                    ecAnimationList[i].ECAnimationTime -= intervalTimer.Interval;
                    if (ecAnimationList[i].ECAnimationTime < 0) {
                        ecAnimationList[i].ECAnimationTime = 0;
                    }

                    if (ecAnimationList[i].ECAnimationTime == 0) {
                        ecAnimationList[i].ECAnimationStatus = NodeECAnimationStatuss.Collapseed;
                        ecAnimationList[i].ECAnimationTime = 0;
                        IntervalTimerStop();
                    }
                }

            }

            List<Node> ecAnimationList_tmp = new List<Node>();
            if (ecAnimationList.Count > 0) {
                UpdateAllNodeContainerHeight();
                UpdateRealityMenuAndAllNodeRect();
                Invalidate();
            }

            for (int i = 0; i < ecAnimationList.Count; i++) {
                if (ecAnimationList[i].ECAnimationStatus == NodeECAnimationStatuss.Expanding || ecAnimationList[i].ECAnimationStatus == NodeECAnimationStatuss.Collapseing) {
                    ecAnimationList_tmp.Add(ecAnimationList[i]);
                }
            }
            ecAnimationList = ecAnimationList_tmp;



            #endregion
        }

        #endregion

        #endregion

        #region 类

        /// <summary>
        ///节点集合
        /// </summary>
        [Description("节点集合")]
        public sealed class NodeCollection : IList, ICollection, IEnumerable {
            private Node ownerNode = null;

            private ArrayList nodeList = new ArrayList();

            public NodeCollection(Node ownerNode) {
                this.ownerNode = ownerNode;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                Node[] listArray = new Node[nodeList.Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (Node)nodeList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(nodeList[i], i + index);
                }
            }

            public int Count {
                get {
                    return nodeList.Count;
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
                if (!(value is Node)) {
                    throw new ArgumentException("Node");
                }
                return Add((Node)value);
            }

            public int Add(Node item) {
                if (item == null) {
                    throw new ArgumentNullException("item");
                }
                if (ownerNode != null) {
                    ownerNode.ItemType = NodeTypes.Menu;
                }
                item.Parent = ownerNode;
                nodeList.Add(item);
                return Count - 1;
            }

            public void Clear() {
                nodeList.Clear();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is Node) {
                    return Contains((Node)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is Node) {
                    return nodeList.IndexOf(item);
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
                if (!(value is Node)) {
                    throw new ArgumentException("Node");
                }
                Remove((Node)value);
            }

            public void Remove(Node item) {
                nodeList.Remove(item);
            }

            public void RemoveAt(int index) {
                nodeList.RemoveAt(index);
            }

            public Node this[int index] {
                get {
                    return (Node)nodeList[index];
                }
                set {
                    Node node = value;
                    node.Parent = ownerNode;
                    nodeList[index] = node;
                }
            }

            object IList.this[int index] {
                get {
                    return nodeList[index];
                }
                set {
                    Node node = (Node)value;
                    node.Parent = ownerNode;
                    nodeList[index] = node;
                }
            }

            #endregion
        }

        /// <summary>
        /// 节点
        /// </summary>
        [Description("节点")]
        public class Node {
            public Node(Node parent) {
                this.parent = parent;
            }

            private Node parent = null;
            /// <summary>
            /// 父节点
            /// </summary>
            [Description("父节点")]
            [DefaultValue(null)]
            [Browsable(false)]
            public Node Parent {
                get { return parent; }
                set {
                    if (parent == value)
                        return;

                    parent = value;
                }
            }

            private NodeTypes itemType = NodeTypes.Menu;
            /// <summary>
            /// 节点类型
            /// </summary>
            [Description("节点类型")]
            [DefaultValue(NodeTypes.Menu)]
            [Browsable(false)]
            public NodeTypes ItemType {
                get { return itemType; }
                set {
                    if (itemType == value)
                        return;

                    itemType = value;
                }
            }

            private bool enabled = true;
            /// <summary>
            /// 节点是否启用
            /// </summary>
            [Description("节点是否启用")]
            [DefaultValue(true)]
            public bool Enabled {
                get { return enabled; }
                set {
                    if (enabled == value)
                        return;

                    enabled = value;
                }
            }

            private bool display = true;
            /// <summary>
            /// 节点是否显示
            /// </summary>
            [Description("节点是否启用")]
            [DefaultValue(true)]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public bool Display {
                get { return display; }
                set {
                    if (display == value)
                        return;

                    display = value;
                }
            }

            private NodeMouseStatuss mouseStatus = NodeMouseStatuss.Normal;
            /// <summary>
            /// 节点鼠标状态
            /// </summary>
            [Description("节点鼠标状态")]
            [DefaultValue(NodeMouseStatuss.Normal)]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public NodeMouseStatuss MouseStatus {
                get { return mouseStatus; }
                set {
                    if (mouseStatus == value)
                        return;

                    mouseStatus = value;
                }
            }

            /// <summary>
            /// 节点是否展开
            /// </summary>
            [Description("节点是否展开")]
            public bool Expand {
                get {
                    return ECAnimationStatus == NodeECAnimationStatuss.Expanded || ECAnimationStatus == NodeECAnimationStatuss.Expanding;
                }
                set {
                    if (value == true) {
                        ECAnimationStatus = NodeECAnimationStatuss.Expanded;
                    } else {
                        ECAnimationStatus = NodeECAnimationStatuss.Collapseed;
                    }
                }
            }

            private bool selected = false;
            /// <summary>
            /// 节点是否选中
            /// </summary>
            [Description("节点是否选中")]
            [DefaultValue(false)]
            public bool Selected {
                get { return selected; }
                set {
                    if (selected == value)
                        return;

                    selected = value;
                }
            }

            private string text = "";
            /// <summary>
            /// 节点文本
            /// </summary>
            [Description("节点文本")]
            [DefaultValue("")]
            public string Text {
                get { return text; }
                set {
                    if (text == value)
                        return;

                    text = value;
                }
            }

            private object data = null;
            /// <summary>
            /// 节点自定义数据
            /// </summary>
            [Description("节点自定义数据")]
            public object Data {
                get { return data; }
                set {
                    data = value;
                }
            }

            private Image image = null;
            /// <summary>
            /// 菜单图片
            /// </summary>
            [Description("菜单图片")]
            [DefaultValue(null)]
            public Image Image {
                get { return image; }
                set {
                    if (image == value)
                        return;

                    image = value;
                }
            }

            private int level = 0;
            /// <summary>
            /// 节点深度
            /// </summary>
            [Description("节点深度")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Level {
                get { return level; }
                set {
                    if (level == value)
                        return;

                    level = value;
                }
            }

            private RectangleF rect = RectangleF.Empty;
            /// <summary>
            /// 节点Rect
            /// </summary>
            [Description("节点Rect")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public RectangleF Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;

                    rect = value;
                }
            }

            private int containerHeight = 0;
            /// <summary>
            /// 节点容器高度
            /// </summary>
            [Description("节点容器高度")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int ContainerHeight {
                get { return containerHeight; }
                set {
                    if (containerHeight == value)
                        return;

                    containerHeight = value;
                }
            }

            private int containerHeightTmp = 0;
            /// <summary>
            /// 节点非动画展开的容器高度
            /// </summary>
            [Description("节点非动画展开的容器高度")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int ContainerHeightTmp {
                get { return containerHeightTmp; }
                set {
                    if (containerHeightTmp == value)
                        return;

                    containerHeightTmp = value;
                }
            }

            private NodeCollection menuItemCollection;
            /// <summary>
            /// 子节点集合
            /// </summary>
            [Description("子节点集合")]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
            public NodeCollection Children {
                get {
                    if (menuItemCollection == null)
                        menuItemCollection = new NodeCollection(this);
                    return menuItemCollection;
                }
            }

            #region 颜色

            private Color normalBackColor = Color.Empty;
            /// <summary>
            /// 节点背景颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 节点背景颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color NormalBackColor {
                get { return normalBackColor; }
                set {
                    if (normalBackColor == value)
                        return;

                    normalBackColor = value;
                }
            }

            private Color normalTextColor = Color.Empty;
            /// <summary>
            /// 节点文本颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 节点文本颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color NormalTextColor {
                get { return normalTextColor; }
                set {
                    if (normalTextColor == value)
                        return;

                    normalTextColor = value;
                }
            }

            private Color enterBackColor = Color.Empty;
            /// <summary>
            /// 节点背景颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 节点背景颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color EnterBackColor {
                get { return enterBackColor; }
                set {
                    if (enterBackColor == value)
                        return;

                    enterBackColor = value;
                }
            }

            private Color enterTextColor = Color.Empty;
            /// <summary>
            /// 节点文本颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 节点文本颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color EnterTextColor {
                get { return enterTextColor; }
                set {
                    if (enterTextColor == value)
                        return;

                    enterTextColor = value;
                }
            }

            private Color selectedBackColor = Color.Empty;
            /// <summary>
            /// 节点背景颜色（选中）(限于MenuTab类型)
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 节点背景颜色（选中）(限于MenuTab类型)")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color SelectedBackColor {
                get { return selectedBackColor; }
                set {
                    if (selectedBackColor == value)
                        return;

                    selectedBackColor = value;
                }
            }

            private Color selectedTextColor = Color.Empty;
            /// <summary>
            /// 节点文本颜色（选中）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 节点文本颜色（选中）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color SelectedTextColor {
                get { return selectedTextColor; }
                set {
                    if (selectedTextColor == value)
                        return;

                    selectedTextColor = value;
                }
            }

            private Color disableBackColor = Color.Empty;
            /// <summary>
            /// 节点背景颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 节点背景颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color DisableBackColor {
                get { return disableBackColor; }
                set {
                    if (disableBackColor == value)
                        return;

                    disableBackColor = value;
                }
            }

            private Color disableTextColor = Color.Empty;
            /// <summary>
            /// 节点文本颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 节点文本颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color DisableTextColor {
                get { return disableTextColor; }
                set {
                    if (disableTextColor == value)
                        return;

                    disableTextColor = value;
                }
            }

            #endregion

            private NodeLRAnimationStatuss lRAnimationStatus = NodeLRAnimationStatuss.Restoreed;
            /// <summary>
            /// 节点文本左右动画状态
            /// </summary>
            [Description("节点文本左右动画状态")]
            [DefaultValue(NodeLRAnimationStatuss.Restoreed)]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public NodeLRAnimationStatuss LRAnimationStatus {
                get { return lRAnimationStatus; }
                set {
                    if (lRAnimationStatus == value)
                        return;

                    lRAnimationStatus = value;
                }
            }

            private int lRAnimationTime = 0;
            /// <summary>
            /// 节点文本左右动画已使用时间
            /// </summary>
            [Description("节点文本左右动画已使用时间")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int LRAnimationTime {
                get { return lRAnimationTime; }
                set {
                    if (lRAnimationTime == value)
                        return;

                    lRAnimationTime = value;
                }
            }

            private NodeECAnimationStatuss eCAnimationStatus = NodeECAnimationStatuss.Expanded;
            /// <summary>
            /// 节点子节展开折叠动画状态
            /// </summary>
            [Description("节点子节展开折叠动画状态")]
            [DefaultValue(NodeECAnimationStatuss.Collapseed)]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public NodeECAnimationStatuss ECAnimationStatus {
                get { return eCAnimationStatus; }
                set {
                    if (eCAnimationStatus == value)
                        return;

                    eCAnimationStatus = value;
                }
            }

            private int eCAnimationTime = 0;
            /// <summary>
            /// 节点子节展开折叠已使用时间
            /// </summary>
            [Description("节点子节展开折叠已使用时间")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int ECAnimationTime {
                get { return eCAnimationTime; }
                set {
                    if (eCAnimationTime == value)
                        return;

                    eCAnimationTime = value;
                }
            }
        }

        /// <summary>
        /// 菜单
        /// </summary>
        [Description("菜单")]
        [TypeConverter(typeof(EmptyConverter))]
        public class NodeMenuClass {
            private SlideMenuPanelExt owner = null;

            public NodeMenuClass(SlideMenuPanelExt owner) {
                this.owner = owner;
            }

            private int height = 35;
            /// <summary>
            ///  菜单高度
            /// </summary>
            [DefaultValue(35)]
            [Description(" 菜单高度")]
            [NotifyParentProperty(true)]
            public int Height {
                get { return height; }
                set {
                    if (height == value || value < 0)
                        return;

                    height = value;
                    owner.UpdateMenuContentRect();
                }
            }

            private NodeContentOrientations contentOrientation = NodeContentOrientations.Left;
            /// <summary>
            /// 菜单内容方位
            /// </summary>
            [DefaultValue(NodeContentOrientations.Left)]
            [Description(" 菜单内容方位")]
            [NotifyParentProperty(true)]
            public NodeContentOrientations ContentOrientation {
                get { return contentOrientation; }
                set {
                    if (contentOrientation == value)
                        return;

                    contentOrientation = value;
                    owner.Invalidate();
                }
            }

            private bool foldImageShow = true;
            /// <summary>
            /// 是否显示折叠图片
            /// </summary>
            [DefaultValue(true)]
            [Description("是否显示折叠图片")]
            [NotifyParentProperty(true)]
            public bool FoldImageShow {
                get { return foldImageShow; }
                set {
                    if (foldImageShow == value)
                        return;

                    foldImageShow = value;
                    owner.Invalidate();
                }
            }

            private Size foldImageSize = new Size(16, 16);
            /// <summary>
            /// 折叠图片Size
            /// </summary>
            [DefaultValue(typeof(Size), "16,16")]
            [Description("折叠图片Size")]
            [NotifyParentProperty(true)]
            public Size FoldImageSize {
                get { return foldImageSize; }
                set {
                    if (foldImageSize == value)
                        return;

                    foldImageSize = value;
                    owner.Invalidate();
                }
            }


            private int foldImagePaddingLeft = 0;
            /// <summary>
            /// 折叠图片左边距
            /// </summary>
            [Description("折叠图片左边距")]
            [DefaultValue(0)]
            [NotifyParentProperty(true)]
            public int FoldImagePaddingLeft {
                get { return foldImagePaddingLeft; }
                set {
                    if (foldImagePaddingLeft == value || value < 0)
                        return;

                    foldImagePaddingLeft = value;
                    owner.Invalidate();
                }
            }

            private int foldImagePaddingRight = 10;
            /// <summary>
            /// 折叠图片右边距
            /// </summary>
            [Description("折叠图片右边距")]
            [DefaultValue(10)]
            [NotifyParentProperty(true)]
            public int FoldImagePaddingRight {
                get { return foldImagePaddingRight; }
                set {
                    if (foldImagePaddingRight == value || value < 0)
                        return;

                    foldImagePaddingRight = value;
                    owner.Invalidate();
                }
            }

            private NodeImageOrientations foldImageOrientation = NodeImageOrientations.Right;
            /// <summary>
            /// 折叠图片方位
            /// </summary>
            [DefaultValue(NodeImageOrientations.Right)]
            [Description("折叠图片方位")]
            [NotifyParentProperty(true)]
            public NodeImageOrientations FoldImageOrientation {
                get { return foldImageOrientation; }
                set {
                    if (foldImageOrientation == value)
                        return;

                    foldImageOrientation = value;
                    owner.Invalidate();
                }
            }

            private Image foldImageExpand = null;
            /// <summary>
            /// 展开图片
            /// </summary>
            [DefaultValue(null)]
            [Description("展开图片")]
            [NotifyParentProperty(true)]
            public Image FoldImageExpand {
                get { return foldImageExpand; }
                set {
                    if (foldImageExpand == value)
                        return;

                    foldImageExpand = value;
                    owner.Invalidate();
                }
            }

            private Image foldImageCollapse = null;
            /// <summary>
            /// 折叠图片
            /// </summary>
            [DefaultValue(null)]
            [Description("折叠图片")]
            [NotifyParentProperty(true)]
            public Image FoldImageCollapse {
                get { return foldImageCollapse; }
                set {
                    if (foldImageCollapse == value)
                        return;

                    foldImageCollapse = value;
                    owner.Invalidate();
                }
            }

            private Image image = null;
            /// <summary>
            /// 菜单图片
            /// </summary>
            [DefaultValue(null)]
            [Description("菜单图片")]
            [NotifyParentProperty(true)]
            public Image Image {
                get { return image; }
                set {
                    if (image == value)
                        return;

                    image = value;
                    owner.Invalidate();
                }
            }

            private bool imageShow = true;
            /// <summary>
            /// 是否显示图片
            /// </summary>
            [DefaultValue(true)]
            [Description("是否显示图片")]
            [NotifyParentProperty(true)]
            public bool ImageShow {
                get { return imageShow; }
                set {
                    if (imageShow == value)
                        return;

                    imageShow = value;
                    owner.Invalidate();
                }
            }

            private Size imageSize = new Size(16, 16);
            /// <summary>
            /// 菜单图片Size
            /// </summary>
            [DefaultValue(typeof(Size), "16,16")]
            [Description("菜单图片Size")]
            [NotifyParentProperty(true)]
            public Size ImageSize {
                get { return imageSize; }
                set {
                    if (imageSize == value)
                        return;

                    imageSize = value;
                    owner.Invalidate();
                }
            }

            private Color normalBackColor = Color.FromArgb(189, 208, 188);
            /// <summary>
            /// 菜单背景颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "189, 208, 188")]
            [Description(" 菜单背景颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color NormalBackColor {
                get { return normalBackColor; }
                set {
                    if (normalBackColor == value)
                        return;

                    normalBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color normalTextColor = Color.FromArgb(255, 255, 255);
            /// <summary>
            /// 菜单文本颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "255, 255, 255")]
            [Description(" 菜单文本颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color NormalTextColor {
                get { return normalTextColor; }
                set {
                    if (normalTextColor == value)
                        return;

                    normalTextColor = value;
                    owner.Invalidate();
                }
            }

            private Color enterBackColor = Color.FromArgb(176, 197, 175);
            /// <summary>
            /// 菜单背景颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "176, 197, 175")]
            [Description(" 菜单背景颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color EnterBackColor {
                get { return enterBackColor; }
                set {
                    if (enterBackColor == value)
                        return;

                    enterBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color enterTextColor = Color.FromArgb(255, 255, 255);
            /// <summary>
            /// 菜单文本颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "255, 255, 255")]
            [Description(" 菜单文本颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color EnterTextColor {
                get { return enterTextColor; }
                set {
                    if (enterTextColor == value)
                        return;

                    enterTextColor = value;
                    owner.Invalidate();
                }
            }

            private Color disableBackColor = Color.Empty;
            /// <summary>
            /// 菜单背景颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "128, 128, 128")]
            [Description(" 菜单背景颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color DisableBackColor {
                get { return disableBackColor; }
                set {
                    if (disableBackColor == value)
                        return;

                    disableBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color disableTextColor = Color.Empty;
            /// <summary>
            /// 菜单文本颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "128, 128, 128")]
            [Description(" 菜单文本颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color DisableTextColor {
                get { return disableTextColor; }
                set {
                    if (disableTextColor == value)
                        return;

                    disableTextColor = value;
                    owner.Invalidate();
                }
            }
        }

        /// <summary>
        /// 选项
        /// </summary>
        [Description("选项")]
        [TypeConverter(typeof(EmptyConverter))]
        public class NodeMenuTabClass {
            private SlideMenuPanelExt owner = null;

            public NodeMenuTabClass(SlideMenuPanelExt owner) {
                this.owner = owner;
            }

            private int height = 30;
            /// <summary>
            /// 选项高度
            /// </summary>
            [DefaultValue(30)]
            [Description("选项高度")]
            public int Height {
                get { return height; }
                set {
                    if (height == value || value < 0)
                        return;

                    height = value;
                    owner.UpdateMenuContentRect();
                }
            }

            private NodeContentOrientations contentOrientation = NodeContentOrientations.Left;
            /// <summary>
            /// 选项内容方位
            /// </summary>
            [DefaultValue(NodeContentOrientations.Left)]
            [Description("选项内容方位")]
            [NotifyParentProperty(true)]
            public NodeContentOrientations ContentOrientation {
                get { return contentOrientation; }
                set {
                    if (contentOrientation == value)
                        return;

                    contentOrientation = value;
                    owner.Invalidate();
                }
            }

            private Image image = null;
            /// <summary>
            /// 选项图片
            /// </summary>
            [DefaultValue(null)]
            [Description("选项图片")]
            [NotifyParentProperty(true)]
            public Image Image {
                get { return image; }
                set {
                    if (image == value)
                        return;

                    image = value;
                    owner.Invalidate();
                }
            }

            private bool imageShow = true;
            /// <summary>
            /// 是否显示图片
            /// </summary>
            [DefaultValue(true)]
            [Description("是否显示图片")]
            [NotifyParentProperty(true)]
            public bool ImageShow {
                get { return imageShow; }
                set {
                    if (imageShow == value)
                        return;

                    imageShow = value;
                    owner.Invalidate();
                }
            }
            private Size imageSize = new Size(16, 16);
            /// <summary>
            /// 选项图片Size
            /// </summary>
            [DefaultValue(typeof(Size), "16,16")]
            [Description("选项图片Size")]
            [NotifyParentProperty(true)]
            public Size ImageSize {
                get { return imageSize; }
                set {
                    if (imageSize == value)
                        return;

                    imageSize = value;
                    owner.Invalidate();
                }
            }

            private Color normalBackColor = Color.FromArgb(168, 128, 187);
            /// <summary>
            /// 选项背景颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "168, 128, 187")]
            [Description(" 选项背景颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color NormalBackColor {
                get { return normalBackColor; }
                set {
                    if (normalBackColor == value)
                        return;

                    normalBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color normalTextColor = Color.FromArgb(255, 255, 255);
            /// <summary>
            /// 选项文本颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "255, 255, 255")]
            [Description(" 选项文本颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color NormalTextColor {
                get { return normalTextColor; }
                set {
                    if (normalTextColor == value)
                        return;

                    normalTextColor = value;
                    owner.Invalidate();
                }
            }

            private Color enterBackColor = Color.FromArgb(137, 101, 154);
            /// <summary>
            /// 选项背景颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "137, 101, 154")]
            [Description(" 选项背景颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color EnterBackColor {
                get { return enterBackColor; }
                set {
                    if (enterBackColor == value)
                        return;

                    enterBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color enterTextColor = Color.FromArgb(255, 255, 255);
            /// <summary>
            /// 选项文本颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "255, 255, 255")]
            [Description(" 选项文本颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color EnterTextColor {
                get { return enterTextColor; }
                set {
                    if (enterTextColor == value)
                        return;

                    enterTextColor = value;
                    owner.Invalidate();
                }
            }

            private Color selectedBackColor = Color.FromArgb(137, 101, 154);
            /// <summary>
            /// 选项背景颜色（选中）
            /// </summary>
            [DefaultValue(typeof(Color), "137, 101, 154")]
            [Description(" 选项背景颜色（选中）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color SelectedBackColor {
                get { return selectedBackColor; }
                set {
                    if (selectedBackColor == value)
                        return;

                    selectedBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color selectedTextColor = Color.FromArgb(255, 255, 255);
            /// <summary>
            /// 选项文本颜色（选中）
            /// </summary>
            [DefaultValue(typeof(Color), "255, 255, 255")]
            [Description(" 选项文本颜色（选中）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color SelectedTextColor {
                get { return selectedTextColor; }
                set {
                    if (selectedTextColor == value)
                        return;

                    selectedTextColor = value;
                    owner.Invalidate();
                }
            }

            private Color disableBackColor = Color.Empty;
            /// <summary>
            /// 选项背景颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "128, 128, 128")]
            [Description(" 选项背景颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color DisableBackColor {
                get { return disableBackColor; }
                set {
                    if (disableBackColor == value)
                        return;

                    disableBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color disableTextColor = Color.Empty;
            /// <summary>
            /// 选项文本颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "128, 128, 128")]
            [Description("选项文本颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color DisableTextColor {
                get { return disableTextColor; }
                set {
                    if (disableTextColor == value)
                        return;

                    disableTextColor = value;
                    owner.Invalidate();
                }
            }

        }

        /// <summary>
        /// 滚动条
        /// </summary>
        [Description("滚动条")]
        [TypeConverter(typeof(EmptyConverter))]
        public class ScrollClass {
            #region 字段

            private SlideMenuPanelExt owner = null;

            #endregion

            #region 属性

            private Rectangle rect = Rectangle.Empty;
            /// <summary>
            /// Rect
            /// </summary>
            [Description("Rect")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Rectangle Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;

                    rect = value;
                }
            }

            private bool auto = false;
            /// <summary>
            /// 滑条是否自动显示
            /// </summary>
            [DefaultValue(false)]
            [Description("滑条是否自动显示")]
            [NotifyParentProperty(true)]
            public bool Auto {
                get { return auto; }
                set {
                    if (auto == value)
                        return;

                    auto = value;
                    owner.Invalidate();
                }
            }

            private int thickness = 10;
            /// <summary>
            /// 滑条厚度
            /// </summary>
            [DefaultValue(10)]
            [Description("滑条厚度")]
            [NotifyParentProperty(true)]
            public int Thickness {
                get { return thickness; }
                set {
                    if (thickness == value || value < 0)
                        return;

                    thickness = value;
                    owner.InitializeScrollRectangle();
                    owner.Invalidate();
                }
            }

            #region 滑条

            private Color barNormalBackColor = Color.FromArgb(68, 128, 128, 128);
            /// <summary>
            /// 滑条背景颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "68, 128, 128, 128")]
            [Description("滑条背景颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color BarNormalBackColor {
                get { return barNormalBackColor; }
                set {
                    if (barNormalBackColor == value)
                        return;

                    barNormalBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color barDisableBackColor = Color.FromArgb(224, 224, 224);
            /// <summary>
            /// 滑条背景颜色（禁止）
            /// </summary>
            [Browsable(true)]
            [DefaultValue(typeof(Color), "224, 224, 224")]
            [Description("滑条背景颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color BarDisableBackColor {
                get { return barDisableBackColor; }
                set {
                    if (barDisableBackColor == value)
                        return;

                    barDisableBackColor = value;
                    owner.Invalidate();
                }
            }

            #endregion

            #region 滑块

            private bool slideRadius = false;
            /// <summary>
            /// 背景是否为圆角
            /// </summary>
            [DefaultValue(false)]
            [Description("背景是否为圆角")]
            [NotifyParentProperty(true)]
            public bool SlideRadius {
                get { return slideRadius; }
                set {
                    if (slideRadius == value)
                        return;

                    slideRadius = value;
                    owner.Invalidate();
                }
            }

            private int slideMinHeight = 26;
            /// <summary>
            /// 滑块最小高度
            /// </summary>
            [DefaultValue(26)]
            [Description("滑块最小高度")]
            [NotifyParentProperty(true)]
            public int SlideMinHeight {
                get { return slideMinHeight; }
                set {
                    if (slideMinHeight == value || value < 1)
                        return;
                    slideMinHeight = value;

                    owner.Invalidate();
                }
            }

            private Color slideNormalBackColor = Color.FromArgb(120, 64, 64, 64);
            /// <summary>
            /// 滑块背景颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "120, 64, 64, 64")]
            [Description("滑块背景颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color SlideNormalBackColor {
                get { return slideNormalBackColor; }
                set {
                    if (slideNormalBackColor == value)
                        return;

                    slideNormalBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color slideEnterBackColor = Color.FromArgb(160, 64, 64, 64);
            /// <summary>
            /// 滑块背景颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "160,64, 64, 64")]
            [Description("滑块背景颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color SlideEnterBackColor {
                get { return slideEnterBackColor; }
                set {
                    if (slideEnterBackColor == value)
                        return;

                    slideEnterBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color slideDisableBackColor = Color.FromArgb(192, 192, 192);
            /// <summary>
            /// 滑块背景颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "192, 192, 192")]
            [Description("滑块背景颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color SlideDisableBackColor {
                get { return slideDisableBackColor; }
                set {
                    if (slideDisableBackColor == value)
                        return;

                    slideDisableBackColor = value;
                    owner.Invalidate();
                }
            }

            private RectangleF slideRect = RectangleF.Empty;
            /// <summary>
            /// 滑块rect
            /// </summary>
            [Description("滑块rect")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public RectangleF SlideRect {
                get { return slideRect; }
                set { slideRect = value; }
            }

            private ScrollSlideMoveStatus slideStatus = ScrollSlideMoveStatus.Normal;
            /// <summary>
            /// 滑块鼠标状态
            /// </summary>
            [Browsable(false)]
            [Description("滑块鼠标状态")]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public ScrollSlideMoveStatus SlideStatus {
                get { return slideStatus; }
                set { slideStatus = value; }
            }
            #endregion

            #endregion

            public ScrollClass(SlideMenuPanelExt owner) {
                this.owner = owner;
            }

        }

        /// <summary>
        /// 拖载条
        /// </summary>
        [Description("拖载条")]
        [TypeConverter(typeof(EmptyConverter))]
        public class DragClass {
            #region 事件

            private event EventHandler click;
            /// <summary>
            /// 单击事件
            /// </summary>
            [Description("单击事件")]
            public event EventHandler Click {
                add { click += value; }
                remove { click -= value; }
            }

            public delegate void DragingEventHandler(object sender, DragingEventArgs e);

            private event DragingEventHandler draging;
            /// <summary>
            /// 拖动中事件
            /// </summary>
            [Description("拖动中事件")]
            public event DragingEventHandler Draging {
                add { draging += value; }
                remove { draging -= value; }
            }

            private event DragingEventHandler draged;
            /// <summary>
            /// 拖动完成事件
            /// </summary>
            [Description("拖动完成事件")]
            public event DragingEventHandler Draged {
                add { draged += value; }
                remove { draged -= value; }
            }

            #endregion

            #region 属性

            private bool enabled = true;
            /// <summary>
            /// 是否启用
            /// </summary>
            [Description("是否启用")]
            [DefaultValue(true)]
            [NotifyParentProperty(true)]
            public bool Enabled {
                get { return enabled; }
                set {
                    if (enabled == value)
                        return;

                    enabled = value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            private int width = 5;
            /// <summary>
            /// 拖载条宽度
            /// </summary>
            [Description("拖载条宽度")]
            [DefaultValue(5)]
            public int Width {
                get { return width; }
                set {
                    if (width == value || value < 0)
                        return;

                    width = value;

                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            private RectangleF rect = RectangleF.Empty;
            /// <summary>
            /// 按钮Rect
            /// </summary>
            [Description("按钮Rect")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public RectangleF Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;

                    rect = value;
                }
            }

            private Color backColor = Color.FromArgb(100, 176, 197, 175);
            /// <summary>
            /// 背景颜色
            /// </summary>
            [DefaultValue(typeof(Color), "100, 176, 197, 175")]
            [Description("背景颜色")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color BackColor {
                get { return backColor; }
                set {
                    if (backColor == value)
                        return;

                    backColor = value;
                    owner.Invalidate();
                }
            }

            #endregion

            #region 字段

            private SlideMenuPanelExt owner = null;

            #endregion

            public DragClass(SlideMenuPanelExt owner) {
                this.owner = owner;
            }

            #region  虚方法

            public virtual void OnClick(EventArgs e) {
                if (click != null) {
                    click(this, e);
                }
            }

            public virtual void OnDraging(DragingEventArgs e) {
                if (draging != null) {
                    draging(this, e);
                }
            }

            public virtual void OnDraged(DragingEventArgs e) {
                if (draged != null) {
                    draged(this, e);
                }
            }
            #endregion

        }

        /// <summary>
        /// 工具栏
        /// </summary>
        [Description("工具栏")]
        [TypeConverter(typeof(EmptyConverter))]
        public class ToolClass {
            #region 字段
            private SlideMenuPanelExt owner = null;
            #endregion

            #region 属性

            private bool enabled = true;
            /// <summary>
            /// 是否启用
            /// </summary>
            [Description("是否启用")]
            [DefaultValue(true)]
            [NotifyParentProperty(true)]
            public bool Enabled {
                get { return enabled; }
                set {
                    if (enabled == value)
                        return;

                    enabled = value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            private Rectangle rect = Rectangle.Empty;
            /// <summary>
            /// Rect
            /// </summary>
            [Description("Rect")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Rectangle Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;

                    rect = value;
                }
            }

            private int buttonHeight = 20;
            /// <summary>
            /// 工具栏高度
            /// </summary>
            [Description("工具栏高度")]
            [DefaultValue(20)]
            [NotifyParentProperty(true)]
            public int ButtonHeight {
                get { return buttonHeight; }
                set {
                    if (buttonHeight == value || value < 0)
                        return;

                    buttonHeight = value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            private bool search = true;
            /// <summary>
            /// 是否启用过滤功能
            /// </summary>
            [Description("是否启用过滤功能")]
            [DefaultValue(true)]
            [NotifyParentProperty(true)]
            public bool Search {
                get { return search; }
                set {
                    if (search == value)
                        return;

                    search = value;
                    if (search) {
                        owner.Controls.Add(searchText);
                    } else {
                        owner.Controls.Remove(searchText);
                    }
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            private int searchHeight = 24;
            /// <summary>
            /// 工具栏过滤功能高度
            /// </summary>
            [Description("工具栏过滤功能高度")]
            [DefaultValue(24)]
            [NotifyParentProperty(true)]
            public int SearchHeight {
                get { return searchHeight; }
                set {
                    if (searchHeight == value || value < 0)
                        return;

                    searchHeight = value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            private TextBox searchText;
            /// <summary>
            /// 过滤输入框
            /// </summary>
            [Description("过滤输入框")]
            [Browsable(false)]
            [NotifyParentProperty(true)]
            public TextBox SearchText {
                get { return searchText; }
            }

            private ToolButtonClass searchClearBtn;
            /// <summary>
            /// 过滤清空按钮
            /// </summary>
            [Description("过滤清空按钮")]
            [NotifyParentProperty(true)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
            public ToolButtonClass SearchClearBtn {
                get { return searchClearBtn; }
                set {
                    if (searchClearBtn == value)
                        return;

                    searchClearBtn = value;
                }
            }


            private ToolButtonClass allCollapseBtn;
            /// <summary>
            /// 折叠所有节点
            /// </summary>
            [Description("折叠所有节点")]
            [NotifyParentProperty(true)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
            public ToolButtonClass AllCollapseBtn {
                get { return allCollapseBtn; }
                set {
                    if (allCollapseBtn == value)
                        return;

                    allCollapseBtn = value;
                }
            }

            private ToolButtonClass allExpandBtn;
            /// <summary>
            /// 展开所有节点
            /// </summary>
            [Description("展开所有节点")]
            [NotifyParentProperty(true)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
            public ToolButtonClass AllExpandBtn {
                get { return allExpandBtn; }
                set {
                    if (allExpandBtn == value)
                        return;

                    allExpandBtn = value;
                }
            }

            private ToolButtonClass firstExpandBtn;
            /// <summary>
            /// 展开等级为0的节点
            /// </summary>
            [Description("展开等级为0的节点")]
            [NotifyParentProperty(true)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
            public ToolButtonClass FirstExpandBtn {
                get { return firstExpandBtn; }
                set {
                    if (firstExpandBtn == value)
                        return;

                    firstExpandBtn = value;
                }
            }

            private ToolCheckButtonClass fixedBtn;
            /// <summary>
            /// 固定按钮
            /// </summary>
            [Description("固定按钮")]
            [NotifyParentProperty(true)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
            public ToolCheckButtonClass FixedBtn {
                get { return fixedBtn; }
                set {
                    if (fixedBtn == value)
                        return;

                    fixedBtn = value;
                }
            }

            private ToolButtonClass minBtn;
            /// <summary>
            /// 最小化按钮
            /// </summary>
            [Description("最小化按钮")]
            [NotifyParentProperty(true)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
            public ToolButtonClass MinBtn {
                get { return minBtn; }
                set {
                    if (minBtn == value)
                        return;

                    minBtn = value;
                }
            }

            private Color backColor = Color.FromArgb(176, 197, 175);
            /// <summary>
            /// 背景颜色
            /// </summary>
            [DefaultValue(typeof(Color), "176, 197, 175")]
            [Description("背景颜色")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color BackColor {
                get { return backColor; }
                set {
                    if (backColor == value)
                        return;

                    backColor = value;
                    owner.Invalidate();
                }
            }

            #endregion

            public ToolClass(SlideMenuPanelExt owner) {
                this.owner = owner;
                allCollapseBtn = new ToolButtonClass(this.owner);
                allExpandBtn = new ToolButtonClass(this.owner);
                firstExpandBtn = new ToolButtonClass(this.owner);
                fixedBtn = new ToolCheckButtonClass(this.owner);
                minBtn = new ToolButtonClass(this.owner);
                searchText = new TextBox() { BorderStyle = BorderStyle.None };
                searchText.TabStop = false;
                searchText.AutoSize = false;
                searchText.Font = new Font("宋体", 11);
                searchText.ForeColor = Color.FromArgb(102, 102, 102);
                searchText.TextChanged += SearchText_TextChanged;
                searchClearBtn = new ToolButtonClass(this.owner);

                if (search) {
                    this.owner.Controls.Add(searchText);
                } else {
                    this.owner.Controls.Remove(searchText);
                }
            }

            #region 私有方法

            private void SearchText_TextChanged(object sender, EventArgs e) {
                string text = SearchText.Text.Trim();
                if (text == "") {
                    owner.GiveupFilter();
                } else {
                    owner.FilterByText(text);
                }
            }

            #endregion

        }

        /// <summary>
        /// 工具栏按钮
        /// </summary>
        [Description("工具栏按钮")]
        [TypeConverter(typeof(EmptyConverter))]
        public class ToolButtonClass {
            #region 事件

            private event EventHandler click;
            /// <summary>
            /// 单击事件
            /// </summary>
            [Description("单击事件")]
            public event EventHandler Click {
                add { click += value; }
                remove { click -= value; }
            }

            #endregion

            #region 字段

            private SlideMenuPanelExt owner = null;

            #endregion

            #region 属性

            private bool enabled = true;
            /// <summary>
            /// 是否启用
            /// </summary>
            [Description("是否启用")]
            [DefaultValue(true)]
            [NotifyParentProperty(true)]
            public bool Enabled {
                get { return enabled; }
                set {
                    if (enabled == value)
                        return;

                    enabled = value;
                    if (owner != null) {
                        owner.InitializeRectangle();
                        owner.Invalidate();
                    }
                }
            }

            private RectangleF rect = RectangleF.Empty;
            /// <summary>
            /// 按钮Rect
            /// </summary>
            [Description("按钮Rect")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public RectangleF Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;

                    rect = value;
                }
            }

            private Image image = null;
            /// <summary>
            /// 按钮图片
            /// </summary>
            [DefaultValue(null)]
            [Localizable(true)]
            [Description(" 按钮图片")]
            [NotifyParentProperty(true)]
            public Image Image {
                get { return image; }
                set {
                    if (image == value)
                        return;

                    image = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private NodeMouseStatuss mouseStatus = NodeMouseStatuss.Normal;
            /// <summary>
            /// 按钮鼠标状态
            /// </summary>
            [Description("按钮鼠标状态")]
            [DefaultValue(NodeMouseStatuss.Normal)]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public NodeMouseStatuss MouseStatus {
                get { return mouseStatus; }
                set {
                    if (mouseStatus == value)
                        return;

                    mouseStatus = value;
                }
            }

            private Color enterBackColor = Color.FromArgb(100, 64, 64, 64);
            /// <summary>
            /// 按钮背景颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "100, 64, 64, 64")]
            [Description(" 按钮背景颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color EnterBackColor {
                get { return enterBackColor; }
                set {
                    if (enterBackColor == value)
                        return;

                    enterBackColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            #endregion

            public ToolButtonClass(SlideMenuPanelExt owner) {
                this.owner = owner;
            }

            #region  虚方法

            public virtual void OnClick(EventArgs e) {
                if (click != null) {
                    click(this, e);
                }
            }

            #endregion
        }

        /// <summary>
        /// 工具栏状态按钮
        /// </summary>
        [Description("工具栏状态按钮")]
        [TypeConverter(typeof(EmptyConverter))]
        public class ToolCheckButtonClass {
            #region 事件

            private event EventHandler click;
            /// <summary>
            /// 单击事件
            /// </summary>
            [Description("单击事件")]
            public event EventHandler Click {
                add { click += value; }
                remove { click -= value; }
            }

            #endregion

            #region 属性

            private bool enabled = true;
            /// <summary>
            /// 是否启用
            /// </summary>
            [Description("是否启用")]
            [DefaultValue(true)]
            [NotifyParentProperty(true)]
            public bool Enabled {
                get { return enabled; }
                set {
                    if (enabled == value)
                        return;

                    enabled = value;
                    owner.InitializeRectangle();
                    owner.Invalidate();
                }
            }

            private RectangleF rect = RectangleF.Empty;
            /// <summary>
            /// 按钮Rect
            /// </summary>
            [Description("按钮Rect")]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            [NotifyParentProperty(true)]
            public RectangleF Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;

                    rect = value;
                }
            }

            private bool buttonChecked = true;
            /// <summary>
            /// 按钮状态
            /// </summary>
            [Description("按钮状态")]
            [DefaultValue(true)]
            [NotifyParentProperty(true)]
            public bool ButtonChecked {
                get { return buttonChecked; }
                set {
                    if (buttonChecked == value)
                        return;

                    buttonChecked = value;
                    owner.Invalidate();
                }
            }

            private Image uncheckImage = null;
            /// <summary>
            /// 按钮图片（正常）
            /// </summary>
            [DefaultValue(null)]
            [Localizable(true)]
            [Description(" 按钮图片（正常）")]
            [NotifyParentProperty(true)]
            public Image UncheckImage {
                get { return uncheckImage; }
                set {
                    if (uncheckImage == value)
                        return;

                    uncheckImage = value;
                    owner.Invalidate();
                }
            }

            private Image checkImage = null;
            /// <summary>
            /// 按钮图片（选中）
            /// </summary>
            [DefaultValue(null)]
            [Localizable(true)]
            [Description(" 按钮图片（选中）")]
            [NotifyParentProperty(true)]
            public Image CheckImage {
                get { return checkImage; }
                set {
                    if (checkImage == value)
                        return;

                    checkImage = value;
                    owner.Invalidate();
                }
            }

            private NodeMouseStatuss mouseStatus = NodeMouseStatuss.Normal;
            /// <summary>
            /// 鼠标状态
            /// </summary>
            [Description("鼠标状态")]
            [DefaultValue(NodeMouseStatuss.Normal)]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            [NotifyParentProperty(true)]
            public NodeMouseStatuss MouseStatus {
                get { return mouseStatus; }
                set {
                    if (mouseStatus == value)
                        return;

                    mouseStatus = value;
                }
            }

            private Color normalBackColor = Color.FromArgb(189, 208, 188);
            /// <summary>
            /// 按钮背景颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "189, 208, 188")]
            [Description(" 按钮背景颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color NormalBackColor {
                get { return normalBackColor; }
                set {
                    if (normalBackColor == value)
                        return;

                    normalBackColor = value;
                    owner.Invalidate();
                }
            }

            private Color enterBackColor = Color.FromArgb(100, 64, 64, 64);
            /// <summary>
            /// 按钮背景颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "100, 64, 64, 64")]
            [Description(" 按钮背景颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            [NotifyParentProperty(true)]
            public Color EnterBackColor {
                get { return enterBackColor; }
                set {
                    if (enterBackColor == value)
                        return;

                    enterBackColor = value;
                    owner.Invalidate();
                }
            }

            #endregion

            #region 字段

            private SlideMenuPanelExt owner = null;

            #endregion

            public ToolCheckButtonClass(SlideMenuPanelExt owner) {
                this.owner = owner;
            }

            #region  虚方法

            public virtual void OnClick(EventArgs e) {
                if (click != null) {
                    click(this, e);
                }
            }

            #endregion
        }

        /// <summary>
        /// 鼠标按下功能类型
        /// </summary>
        [Description("鼠标按下功能类型")]
        public class MouseDownClass {
            /// <summary>
            /// 鼠标按下功能类型
            /// </summary>
            [Description("鼠标按下功能类型")]
            public MouseDownTypes Type { get; set; }
            /// <summary>
            /// 鼠标按下功能对象
            /// </summary>
            [Description("鼠标按下功能对象")]
            public object Sender { get; set; }
        }

        /// <summary>
        /// 节点单击事件参数
        /// </summary>
        [Description("节点单击事件参数")]
        public class NodeClickEventArgs : EventArgs {
            /// <summary>
            /// 节点
            /// </summary>
            [Description("节点")]
            public Node Node { get; set; }
        }

        /// <summary>
        /// 选中节点更改事件参数
        /// </summary>
        [Description("选中节点更改事件参数")]
        public class SelectedChangedEventArgs : EventArgs {
            /// <summary>
            /// 选中节点
            /// </summary>
            [Description("选中节点")]
            public Node Node { get; set; }
        }

        /// <summary>
        /// 拖载条拖动事件参数
        /// </summary>
        [Description("拖载条拖动事件参数")]
        public class DragingEventArgs : EventArgs {
            /// <summary>
            /// 拖动值
            /// </summary>
            [Description("拖动值")]
            public int X { get; set; }
        }

        /// <summary>
        /// 拖载条绘制事件参数
        /// </summary>
        [Description("拖载条绘制事件参数")]
        public class DragPaintEventArgs : EventArgs {
            /// <summary>
            /// 拖载条Rect
            /// </summary>
            [Description("拖载条Rect")]
            public RectangleF Rect { get; set; }

            /// <summary>
            /// 拖载条Graphics
            /// </summary>
            [Description("拖载条Graphics")]
            public Graphics g { get; set; }
        }

        /// <summary>
        /// 节点绘制绘制事件参数
        /// </summary>
        [Description("节点绘制绘制事件参数")]
        public class DrawNodeEventArgs : EventArgs {
            /// <summary>
            /// 当前节点
            /// </summary>
            [Description("当前节点")]
            public Node Node { get; set; }

            /// <summary>
            /// 节点文本Rect
            /// </summary>
            [Description("节点文本Rect")]
            public RectangleF TextRect { get; set; }

            /// <summary>
            /// Graphics
            /// </summary>
            [Description("Graphics")]
            public Graphics g { get; set; }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 节点边框风格
        /// </summary>
        [Description("节点边框风格")]
        public enum NodeBorderStyles {
            /// <summary>
            /// 四周边框
            /// </summary>
            AroundBorder,
            /// <summary>
            /// 底部边框
            /// </summary>
            BottomBorder
        }

        /// <summary>
        /// 鼠标单击类型
        /// </summary>
        [Description("鼠标单击类型")]
        public enum MouseDownTypes {
            /// <summary>
            /// 空
            /// </summary>
            None,
            /// <summary>
            /// 工具栏按钮按下
            /// </summary>
            ToolButton,
            /// <summary>
            /// 节点按下
            /// </summary>
            MenuNode,
            /// <summary>
            /// 滚动条按下
            /// </summary>
            Scroll,
            /// <summary>
            /// 拖载条
            /// </summary>
            Drag
        }

        /// <summary>
        /// 节点文本左右动画状态
        /// </summary>
        [Description("节点文本左右动画状态")]
        public enum NodeLRAnimationStatuss {
            /// <summary>
            /// 还原中
            /// </summary>
            Restoreing,
            /// <summary>
            /// 原始
            /// </summary>
            Restoreed,
            /// <summary>
            /// 滑动中
            /// </summary>
            Slideing,
            /// <summary>
            /// 已滑动
            /// </summary>
            Slideed
        }

        /// <summary>
        /// 节点子节展开折叠动画状态
        /// </summary>
        [Description("节点子节展开折叠动画状态")]
        public enum NodeECAnimationStatuss {
            /// <summary>
            /// 折叠中
            /// </summary>
            Collapseing,
            /// <summary>
            /// 已折叠
            /// </summary>
            Collapseed,
            /// <summary>
            /// 展开中
            /// </summary>
            Expanding,
            /// <summary>
            /// 已展开
            /// </summary>
            Expanded

        }

        /// <summary>
        /// 节点图片方位
        /// </summary>
        [Description("节点图片方位")]
        public enum NodeImageOrientations {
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
        /// 节点内容方位
        /// </summary>
        [Description("节点内容方位")]
        public enum NodeContentOrientations {
            /// <summary>
            /// 左边
            /// </summary>
            Left,
            /// <summary>
            /// 右边
            /// </summary>
            Right,
            /// <summary>
            /// 居中
            /// </summary>
            Center
        }

        /// <summary>
        /// 节点类型
        /// </summary>
        [Description("节点类型")]
        public enum NodeTypes {
            /// <summary>
            /// 子节
            /// </summary>
            Menu,
            /// <summary>
            /// 选项
            /// </summary>
            MenuTab
        }

        /// <summary>
        ///节点鼠标状态
        /// </summary>
        [Description("节点鼠标状态")]
        public enum NodeMouseStatuss {
            /// <summary>
            /// 正常
            /// </summary>
            Normal,
            /// <summary>
            /// 鼠标进入
            /// </summary>
            Enter
        }

        /// <summary>
        /// 滚动条滑块鼠标状态
        /// </summary>
        [Description("滚动条滑块鼠标状态")]
        public enum ScrollSlideMoveStatus {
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

        #region test
        //public string getTest(NodeCollection menuList)
        //{
        //    StringBuilder str = new StringBuilder();
        //    for (int i = 0; i < menuList.Count; i++)
        //    {
        //        str.AppendLine(String.Format("name:{0} Display:{7}  containerHeight:{1}  containerHeightTmp:{6}  x:{2}  y:{3}  w:{4}  h:{5}",
        //            menuList[i].Text.PadRight(10, ' '),
        //            menuList[i].ContainerHeight.ToString().PadRight(10, ' '),
        //            menuList[i].Rect.X.ToString().PadRight(5, ' '),
        //            menuList[i].Rect.Y.ToString().PadRight(5, ' '),
        //            menuList[i].Rect.Width.ToString().PadRight(5, ' '),
        //            menuList[i].Rect.Height.ToString().PadRight(5, ' '),
        //            menuList[i].ContainerHeightTmp.ToString().PadRight(5, ' '),
        //            menuList[i].Display.ToString()));

        //        str.AppendLine(getTest(menuList[i].Children));
        //    }
        //    return str.ToString();
        //}
        #endregion

    }
}
