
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

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// ListBoxExt控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("ListBoxExt控件")]
    [DefaultProperty("Items")]
    [DefaultEvent("ItemClick")]
    public class ListBoxExt : Control {
        #region 新增事件

        public delegate void ItemClickEventHandler(object sender, ItemClickEventArgs e);
        private event ItemClickEventHandler itemClick;
        /// <summary>
        /// 选项单击事件
        /// </summary>
        [Description("选项单击事件")]
        public event ItemClickEventHandler ItemClick {
            add { itemClick += value; }
            remove { itemClick -= value; }
        }

        public delegate void ItemSelectedChangedEventHandler(object sender, ItemSelectedChangedEventArgs e);
        private event ItemSelectedChangedEventHandler itemSelectedChanged;
        /// <summary>
        /// 选项选中状态更改事件
        /// </summary>
        [Description("选项选中状态更改事件")]
        public event ItemSelectedChangedEventHandler ItemSelectedChanged {
            add { itemSelectedChanged += value; }
            remove { itemSelectedChanged -= value; }
        }

        public delegate void SelectedChangedEventHandler(object sender, SelectedIndexChangedEventArgs e);
        private event SelectedChangedEventHandler selectedIndexChanged;
        /// <summary>
        /// 选中选项更改事件（限制于单选）
        /// </summary>
        [Description("选中选项更改事件")]
        public event SelectedChangedEventHandler SelectedIndexChanged {
            add { selectedIndexChanged += value; }
            remove { selectedIndexChanged -= value; }
        }

        public delegate void DrawItemEventHandler(object sender, DrawItemEventArgs e);
        private event DrawItemEventHandler drawItem;
        /// <summary>
        /// 选项自定义绘制事件
        /// </summary>
        [Description("选项自定义绘制事件")]
        public event DrawItemEventHandler DrawItem {
            add { drawItem += value; }
            remove { drawItem -= value; }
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
        public new event EventHandler TextChanged {
            add { base.TextChanged += value; }
            remove { base.TextChanged -= value; }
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

        private Color activateColor = Color.Gray;
        /// <summary>
        /// 控件激活的虚线框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "Gray")]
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

        private DrawTypes drawType = DrawTypes.Default;
        /// <summary>
        /// 选项绘制方式
        /// </summary>
        [DefaultValue(DrawTypes.Default)]
        [Description("选项绘制方式")]
        public DrawTypes DrawType {
            get { return drawType; }
            set {
                if (drawType == value)
                    return;

                drawType = value;
                Invalidate();
            }
        }

        private int borderWidth = 1;
        /// <summary>
        /// 边框宽度
        /// </summary>
        [DefaultValue(1)]
        [Description("边框宽度")]
        public int BorderWidth {
            get { return borderWidth; }
            set {
                if (borderWidth == value || value < 0)
                    return;

                borderWidth = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private Color borderColor = Color.FromArgb(192, 192, 192);
        /// <summary>
        /// 边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "192, 192, 192")]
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

        private bool multiple = false;
        /// <summary>
        /// 是否多想选中
        /// </summary>
        [DefaultValue(false)]
        [Description("是否多想选中")]
        public bool Multiple {
            get { return multiple; }
            set {
                if (multiple == value)
                    return;

                multiple = value;

                if (multiple == false) {
                    bool readly = false;
                    foreach (Item item in Items) {
                        if (readly) {
                            item.Selected = false;
                        } else {
                            if (item.Selected) {
                                readly = true;
                            }
                        }
                    }
                }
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

        private ItemCollection itemCollection;
        /// <summary>
        /// 选项集合
        /// </summary>
        [Description("选项集合")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ItemCollection Items {
            get {
                if (itemCollection == null)
                    itemCollection = new ItemCollection(this);
                return itemCollection;
            }
        }

        #region 选项

        private int itemBHeight = 24;
        /// <summary>
        /// 选项高度
        /// </summary>
        [DefaultValue(24)]
        [Description("选项高度")]
        public int ItemHeight {
            get { return itemBHeight; }
            set {
                if (itemBHeight == value || value < 0)
                    return;

                itemBHeight = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private ItemBorderStyles itemBorderStyle = ItemBorderStyles.Line;
        /// <summary>
        /// 选项边框风格
        /// </summary>
        [DefaultValue(ItemBorderStyles.Line)]
        [Description("选项边框风格")]
        public ItemBorderStyles ItemBorderStyle {
            get { return itemBorderStyle; }
            set {
                if (itemBorderStyle == value)
                    return;

                itemBorderStyle = value;
                Invalidate();
            }
        }

        private Color itemBorderColor = Color.FromArgb(224, 224, 224);
        /// <summary>
        /// 选项边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "224, 224, 224")]
        [Description(" 选项边框颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color ItemBorderColor {
            get { return itemBorderColor; }
            set {
                if (itemBorderColor == value)
                    return;

                itemBorderColor = value;
                Invalidate();
            }
        }

        private bool itemImageShow = false;
        /// <summary>
        /// 是否显示选项图片
        /// </summary>
        [DefaultValue(false)]
        [Description("是否显示选项图片")]
        public bool ItemImageShow {
            get { return itemImageShow; }
            set {
                if (itemImageShow == value)
                    return;

                itemImageShow = value;
                Invalidate();
            }
        }

        private Size itemImageSize = new Size(22, 22);
        /// <summary>
        /// 选项图片Size
        /// </summary>
        [DefaultValue(typeof(Size), "22,22")]
        [Description("选项图片Size")]
        public Size ItemImageSize {
            get { return itemImageSize; }
            set {
                if (itemImageSize == value)
                    return;

                itemImageSize = value;
                Invalidate();
            }
        }

        private ImageList itemImageList;
        /// <summary>
        /// 选项图片List
        /// </summary>
        [Description("选项图片List")]
        [DefaultValue(null)]
        [RefreshProperties(RefreshProperties.Repaint)]
        public ImageList ItemImageList {
            get {
                return itemImageList;
            }
            set {
                if (itemImageList == value)
                    return;

                EventHandler eventHandler1 = new EventHandler(ImageListRecreateHandle);
                EventHandler eventHandler2 = new EventHandler(DetachImageList);
                if (itemImageList != null) {
                    itemImageList.RecreateHandle -= eventHandler1;
                    itemImageList.Disposed -= eventHandler2;
                }
                if (value != null) {
                    itemImage = null;
                }
                itemImageList = value;
                itemImageIndex.ImageList = value;
                if (value != null) {
                    value.RecreateHandle += eventHandler1;
                    value.Disposed += eventHandler2;
                } else {
                    itemImageIndex.Index = -1;
                    itemImageIndex.Key = string.Empty;
                }
                Invalidate();
            }
        }

        private Image itemImage = null;
        /// <summary>
        /// 选项图片
        /// </summary>
        [DefaultValue(null)]
        [Description("选项图片")]
        public Image ItemImage {
            get {
                if (itemImage != null) {
                    return itemImage;
                } else {
                    if (itemImageList != null) {
                        int index = itemImageIndex.ActualIndex;
                        if (index >= itemImageList.Images.Count)
                            return null;
                        if (index >= 0)
                            return itemImageList.Images[index];
                    }
                    return null;
                }
            }
            set {
                if (itemImage == value)
                    return;

                itemImage = value;
                itemImageIndex.Index = -1;
                itemImageIndex.Key = string.Empty;
                Invalidate();
            }
        }

        private Indexer itemImageIndex = new Indexer();
        /// <summary>
        /// 选项图片Index
        /// </summary>
        [Description("选项图片Index")]
        [DefaultValue(-1)]
        [Localizable(true)]
        [RefreshProperties(RefreshProperties.Repaint)]
        [TypeConverter(typeof(ImageIndexConverter))]
        public int ItemImageIndex {
            get {
                if (itemImageIndex.Index != -1 && itemImageList != null && itemImageIndex.Index >= itemImageList.Images.Count)
                    return itemImageList.Images.Count - 1;
                return itemImageIndex.Index;
            }
            set {
                if (itemImageIndex.Index == value || value < -1)
                    return;

                itemImageIndex.Index = value;
                Invalidate();
            }
        }

        /// <summary>
        /// 选项图片Key
        /// </summary>
        [Description("选项图片Key")]
        [DefaultValue("")]
        [Localizable(true)]
        [RefreshProperties(RefreshProperties.Repaint)]
        [TypeConverter(typeof(ImageKeyConverter))]
        public string ItemImageKey {
            get {
                return itemImageIndex.Key;
            }
            set {
                if (itemImageIndex.Key == value)
                    return;

                itemImageIndex.Key = value;
                Invalidate();
            }
        }

        private Color normalBackColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 选项背景颜色（正常）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description(" 选项背景颜色（正常）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        [NotifyParentProperty(true)]
        public Color NormalBackColor {
            get { return normalBackColor; }
            set {
                if (normalBackColor == value)
                    return;

                normalBackColor = value;
                Invalidate();
            }
        }

        private Color normalTextColor = Color.FromArgb(128, 128, 128);
        /// <summary>
        /// 选项文本颜色（正常）
        /// </summary>
        [DefaultValue(typeof(Color), "128, 128, 128")]
        [Description(" 选项文本颜色（正常）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        [NotifyParentProperty(true)]
        public Color NormalTextColor {
            get { return normalTextColor; }
            set {
                if (normalTextColor == value)
                    return;

                normalTextColor = value;
                Invalidate();
            }
        }

        private Color enterBackColor = Color.FromArgb(189, 208, 188);
        /// <summary>
        /// 选项背景颜色（鼠标进入）
        /// </summary>
        [DefaultValue(typeof(Color), "189, 208, 188")]
        [Description(" 选项背景颜色（鼠标进入）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        [NotifyParentProperty(true)]
        public Color EnterBackColor {
            get { return enterBackColor; }
            set {
                if (enterBackColor == value)
                    return;

                enterBackColor = value;
                Invalidate();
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
                Invalidate();
            }
        }

        private Color selectedBackColor = Color.FromArgb(176, 197, 175);
        /// <summary>
        /// 选项背景颜色（选中）
        /// </summary>
        [DefaultValue(typeof(Color), "176, 197, 175")]
        [Description(" 选项背景颜色（选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        [NotifyParentProperty(true)]
        public Color SelectedBackColor {
            get { return selectedBackColor; }
            set {
                if (selectedBackColor == value)
                    return;

                selectedBackColor = value;
                Invalidate();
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
                Invalidate();
            }
        }

        private Color disableBackColor = Color.FromArgb(234, 234, 234);
        /// <summary>
        /// 选项背景颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "234, 234, 234")]
        [Description(" 选项背景颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        [NotifyParentProperty(true)]
        public Color DisableBackColor {
            get { return disableBackColor; }
            set {
                if (disableBackColor == value)
                    return;

                disableBackColor = value;
                Invalidate();
            }
        }

        private Color disableTextColor = Color.FromArgb(192, 192, 192);
        /// <summary>
        /// 选项文本颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "192, 192, 192")]
        [Description("选项文本颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        [NotifyParentProperty(true)]
        public Color DisableTextColor {
            get { return disableTextColor; }
            set {
                if (disableTextColor == value)
                    return;

                disableTextColor = value;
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
                return new Size(100, 200);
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
        /// 列表区域Rect
        /// </summary>
        private Rectangle mainRect = Rectangle.Empty;
        /// <summary>
        /// 真实列表区域Rect
        /// </summary>
        private Rectangle mainRealityRect = Rectangle.Empty;

        /// <summary>
        /// 是否按下鼠标
        /// </summary>
        private bool ismovedown = false;
        /// <summary>
        /// 鼠标按下的坐标
        /// </summary>
        private Point movedownpoint = Point.Empty;
        /// <summary>
        /// 鼠标按下信息
        /// </summary>
        private MouseDownClass mousedowninfo = new MouseDownClass();

        #endregion

        public ListBoxExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);

            InitializeRectangle();
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            Graphics g = e.Graphics;

            #region 边框

            if (BorderWidth > 0) {
                Pen border_pen = new Pen(BorderColor, BorderWidth);
                border_pen.Alignment = PenAlignment.Inset;
                int border = BorderWidth == 1 ? -1 : 0;
                g.DrawRectangle(border_pen, new Rectangle(ClientRectangle.X, ClientRectangle.Y, ClientRectangle.Width + border, ClientRectangle.Height + border));
                border_pen.Dispose();
            }

            #endregion

            #region 背景

            SolidBrush back_sb = new SolidBrush(BackColor);
            g.FillRectangle(back_sb, mainRect);
            back_sb.Dispose();

            #endregion

            #region 选项

            Region client_region = null;
            Region main_region = null;
            if (BorderWidth > 0) {
                client_region = g.Clip.Clone();
                main_region = new Region(mainRect);
                g.Clip = main_region;
            }

            #region 颜色

            Pen itemborder_pen = null;
            LinearGradientBrush itemborder_lgb = null;
            if (ItemBorderStyle == ItemBorderStyles.Line) {
                itemborder_pen = new Pen(ItemBorderColor, 1);
            } else if (ItemBorderStyle == ItemBorderStyles.GradualLine) {
                itemborder_lgb = new LinearGradientBrush(new PointF(mainRect.X, mainRect.Y), new PointF(mainRect.Right, mainRect.Y), Color.Transparent, Color.Transparent);
                ColorBlend itemborder_cb = new ColorBlend();
                itemborder_cb.Colors = new Color[] { Color.Transparent, ItemBorderColor, ItemBorderColor, Color.Transparent };
                itemborder_cb.Positions = new float[] { 0.0f, 0.23f, 0.70f, 1.0f };
                itemborder_lgb.InterpolationColors = itemborder_cb;
                itemborder_pen = new Pen(itemborder_lgb, 1);
            }

            SolidBrush item_normal_back_sb = new SolidBrush(NormalBackColor);
            SolidBrush item_enter_back_sb = new SolidBrush(EnterBackColor);
            SolidBrush item_selected_back_sb = new SolidBrush(SelectedBackColor);
            SolidBrush item_disable_back_sb = new SolidBrush(DisableBackColor);

            SolidBrush item_normal_text_sb = new SolidBrush(NormalTextColor);
            SolidBrush item_enter_text_sb = new SolidBrush(EnterTextColor);
            SolidBrush item_selected_text_sb = new SolidBrush(SelectedTextColor);
            SolidBrush item_disable_text_sb = new SolidBrush(DisableTextColor);

            #endregion

            #region 绘制
            List<Brush> brushList = new List<Brush>();
            List<Pen> penList = new List<Pen>();

            for (int i = 0; i < Items.Count; i++) {
                if (Items[i].Rect.Bottom >= mainRect.Y && Items[i].Rect.Y <= mainRect.Bottom) {
                    SolidBrush commom_back_sb = null;
                    SolidBrush commom_text_sb = null;
                    bool custom_back_sb = false;
                    bool custom_text_sb = false;
                    Image commom_image = null;
                    if (ItemImageShow) {
                        commom_image = Items[i].Image == null ? commom_image = ItemImage : Items[i].Image;
                    }
                    if (Items[i].Enabled == false) {
                        if (Items[i].DisableBackColor == Color.Empty) {
                            commom_back_sb = item_disable_back_sb;
                        } else {
                            custom_back_sb = true;
                            commom_back_sb = new SolidBrush(Items[i].DisableBackColor);
                        }
                        if (Items[i].DisableTextColor == Color.Empty) {
                            commom_text_sb = item_disable_text_sb;
                        } else {
                            custom_text_sb = true;
                            commom_text_sb = new SolidBrush(Items[i].DisableTextColor);
                        }
                    } else {
                        if (Items[i].Selected == true) {
                            if (Items[i].SelectedBackColor == Color.Empty) {
                                commom_back_sb = item_selected_back_sb;
                            } else {
                                custom_back_sb = true;
                                commom_back_sb = new SolidBrush(Items[i].SelectedBackColor);
                            }
                            if (Items[i].SelectedTextColor == Color.Empty) {
                                commom_text_sb = item_selected_text_sb;
                            } else {
                                custom_text_sb = true;
                                commom_text_sb = new SolidBrush(Items[i].SelectedTextColor);
                            }
                        } else {
                            if (Items[i].MouseStatus == ItemMouseStatuss.Enter) {
                                if (Items[i].EnterBackColor == Color.Empty) {
                                    commom_back_sb = item_enter_back_sb;
                                } else {
                                    custom_back_sb = true;
                                    commom_back_sb = new SolidBrush(Items[i].EnterBackColor);
                                }
                                if (Items[i].EnterTextColor == Color.Empty) {
                                    commom_text_sb = item_enter_text_sb;
                                } else {
                                    custom_text_sb = true;
                                    commom_text_sb = new SolidBrush(Items[i].EnterTextColor);
                                }
                            } else {
                                if (Items[i].NormalBackColor == Color.Empty) {
                                    commom_back_sb = item_normal_back_sb;
                                } else {
                                    custom_back_sb = true;
                                    commom_back_sb = new SolidBrush(Items[i].NormalBackColor);
                                }
                                if (Items[i].NormalTextColor == Color.Empty) {
                                    commom_text_sb = item_normal_text_sb;
                                } else {
                                    custom_text_sb = true;
                                    commom_text_sb = new SolidBrush(Items[i].NormalTextColor);
                                }
                            }
                        }
                    }
                    if (DrawType == DrawTypes.Default) {
                        PaintItem(Items[i], g, commom_image, itemborder_pen, commom_back_sb, commom_text_sb);
                    } else {
                        OnDrawItem(new DrawItemEventArgs() { g = g, Image = commom_image, Item = Items[i], BackBrush = commom_back_sb, TextBrush = commom_text_sb, BrushList = brushList, PenList = penList });
                    }
                    if (custom_back_sb && commom_back_sb != null)
                        commom_back_sb.Dispose();
                    if (custom_text_sb && commom_text_sb != null)
                        commom_text_sb.Dispose();
                }
            }
            foreach (Brush item in brushList) {
                if (item != null)
                    item.Dispose();
            }
            foreach (Pen item in penList) {
                if (item != null)
                    item.Dispose();
            }

            #region 释放全局画笔

            if (itemborder_pen != null)
                itemborder_pen.Dispose();

            if (itemborder_lgb != null)
                itemborder_lgb.Dispose();

            if (item_normal_back_sb != null)
                item_normal_back_sb.Dispose();
            if (item_enter_back_sb != null)
                item_enter_back_sb.Dispose();
            if (item_selected_back_sb != null)
                item_selected_back_sb.Dispose();
            if (item_disable_back_sb != null)
                item_disable_back_sb.Dispose();

            if (item_normal_text_sb != null)
                item_normal_text_sb.Dispose();
            if (item_enter_text_sb != null)
                item_enter_text_sb.Dispose();
            if (item_selected_text_sb != null)
                item_selected_text_sb.Dispose();
            if (item_disable_text_sb != null)
                item_disable_text_sb.Dispose();

            #endregion

            #endregion

            #region 滚动条
            if (mainRealityRect.Height > mainRect.Height) {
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

                #endregion

                #region 滑条
                g.FillRectangle(bar_back_sb, Scroll.Rect);
                #endregion

                #region  滑块
                PointF sp_start = new PointF(Scroll.SlideRect.X + Scroll.Thickness / 2, Scroll.SlideRect.Y);
                PointF sp_end = new PointF(Scroll.SlideRect.X + Scroll.Thickness / 2, Scroll.SlideRect.Bottom);

                g.DrawLine(slide_back_pen, sp_start, sp_end);
                #endregion

                #region 释放画笔

                if (bar_back_sb != null)
                    bar_back_sb.Dispose();
                if (slide_back_pen != null)
                    slide_back_pen.Dispose();

                #endregion
            }
            #endregion

            if (main_region != null) {
                g.Clip = client_region;
                main_region.Dispose();
            }

            #endregion

            #region 激活tab边框
            if (activatedState && activatedStateIndex > -1 && activatedStateIndex < Items.Count) {
                Pen activate_pen = new Pen(ActivateColor, 1) { DashStyle = DashStyle.Dash, Alignment = PenAlignment.Left };
                Item item = Items[activatedStateIndex];
                Rectangle active_rect = new Rectangle((int)(item.Rect.X + 2), (int)(item.Rect.Y + 2), (int)(item.Rect.Width - 5), (int)(item.Rect.Height - 5));
                g.DrawRectangle(activate_pen, active_rect);
                activate_pen.Dispose();
            }
            #endregion

        }

        protected override void OnEnter(EventArgs e) {
            activatedState = true;
            activatedStateIndex = 0;
            Invalidate();
            base.OnEnter(e);
        }

        protected override void OnLeave(EventArgs e) {
            activatedState = false;
            activatedStateIndex = -1;
            Invalidate();
            base.OnLeave(e);
        }

        protected override void OnGotFocus(EventArgs e) {
            activatedState = true;
            activatedStateIndex = 0;
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e) {
            activatedState = false;
            activatedStateIndex = -1;
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);

            if (DesignMode)
                return;

            if (ResetItemsMouseStatus()) {
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);

            if (DesignMode)
                return;

            if (!Focused) {
                Focus();
            }

            ismovedown = true;
            movedownpoint = e.Location;

            if (Scroll.Rect.Contains(e.Location)) {
                if (Scroll.SlideRect.Contains(e.Location)) {
                    mousedowninfo.Type = MouseDownTypes.Scroll;
                    mousedowninfo.Sender = Scroll;
                } else {
                    mousedowninfo.Type = MouseDownTypes.None;
                    mousedowninfo.Sender = null;
                }
            } else if (mainRect.Contains(e.Location)) {
                Item item = FindMouseDownItem(e.Location);
                if (item != null) {
                    mousedowninfo.Type = MouseDownTypes.MainItem;
                    mousedowninfo.Sender = item;
                } else {
                    mousedowninfo.Type = MouseDownTypes.None;
                    mousedowninfo.Sender = null;
                }
            } else {
                mousedowninfo.Type = MouseDownTypes.None;
                mousedowninfo.Sender = null;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);

            if (DesignMode)
                return;

            ismovedown = false;
            movedownpoint = Point.Empty;
            mousedowninfo.Type = MouseDownTypes.None;
            mousedowninfo.Sender = null;
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);

            if (DesignMode)
                return;

            if (ismovedown) {
                if (mousedowninfo.Type == MouseDownTypes.Scroll) {
                    if (mousedowninfo.Type == MouseDownTypes.Scroll && (ScrollClass)mousedowninfo.Sender == Scroll) {
                        int offset = e.Location.Y - movedownpoint.Y;
                        movedownpoint = e.Location;
                        MouseMoveWheel(offset);
                    }
                }
            } else {
                UpdateItemsMouseStatus(e.Location);
            }

        }

        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);

            if (DesignMode)
                return;

            if (e.Button == MouseButtons.Left) {
                if (mousedowninfo.Type == MouseDownTypes.MainItem) {
                    UpdateItemSelectedStatusForDown((Item)mousedowninfo.Sender, e.Location);
                    OnItemClick(new ItemClickEventArgs() { Item = (Item)mousedowninfo.Sender });
                }
            }
        }

        protected override bool ProcessDialogKey(Keys keyData) {
            if (DesignMode) {
                return base.ProcessDialogKey(keyData);
            }

            if (activatedState) {
                #region Up
                if (keyData == Keys.Up) {
                    int tmp_index = activatedStateIndex - 1;
                    for (int i = tmp_index; i >= -1; i--) {
                        int index = i > -1 ? i : Items.Count - 1;
                        if (Items[index].Enabled) {
                            activatedStateIndex = index;
                            Invalidate();
                            break;
                        } else if (index == Items.Count - 1) {
                            for (int j = index; j > activatedStateIndex; j--) {
                                if (Items[j].Enabled) {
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
                #region Down
                else if (keyData == Keys.Down) {
                    int tmp_index = activatedStateIndex + 1;
                    for (int i = tmp_index; i <= Items.Count; i++) {
                        int index = i < Items.Count ? i : 0;
                        if (Items[index].Enabled) {
                            activatedStateIndex = index;
                            Invalidate();
                            break;
                        } else if (index == 0) {
                            for (int j = index; j < activatedStateIndex; j++) {
                                if (Items[j].Enabled) {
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
                else if (keyData == Keys.Enter) {
                    if (activatedStateIndex > -1 && activatedStateIndex < Items.Count) {
                        Point point = new Point((int)(Items[activatedStateIndex].Rect.X + 1), (int)(Items[activatedStateIndex].Rect.Y + 1));
                        UpdateItemSelectedStatusForDown(Items[activatedStateIndex], point);
                        OnItemClick(new ItemClickEventArgs() { Item = Items[activatedStateIndex] });
                        return false;
                    }
                }
            }

            return base.ProcessDialogKey(keyData);
        }

        protected override void OnMouseWheel(MouseEventArgs e) {
            base.OnMouseWheel(e);

            if (DesignMode)
                return;

            int offset = e.Delta > 1 ? -1 : 1;
            MouseMoveWheel(offset);
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);

            InitializeMainRectangle();
            Scroll.Rect = new Rectangle(ClientRectangle.Right - BorderWidth - Scroll.Thickness, ClientRectangle.Top + BorderWidth, Scroll.Thickness, ClientRectangle.Height - BorderWidth * 2);
            InitializeMainRealityRectangle();
            Invalidate();
        }

        #endregion

        #region 虚方法

        protected virtual void OnItemClick(ItemClickEventArgs e) {
            if (itemClick != null) {
                itemClick(this, e);
            }
        }

        protected virtual void OnItemSelectedChanged(ItemSelectedChangedEventArgs e) {
            if (itemSelectedChanged != null) {
                itemSelectedChanged(this, e);
            }
        }

        protected virtual void OnSelectedIndexChanged(SelectedIndexChangedEventArgs e) {
            if (selectedIndexChanged != null) {
                selectedIndexChanged(this, e);
            }
        }

        protected virtual void OnDrawItem(DrawItemEventArgs e) {
            if (drawItem != null) {
                drawItem(this, e);
            }
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 初始化控件Rect
        /// </summary>
        public void InitializeRectangle() {
            InitializeMainRectangle();
            InitializeMainRealityRectangle();
            InitializeScrollRectangle();
            UpdateItemsRect();
        }

        /// <summary>
        /// 初始化列表区域Rect
        /// </summary>
        private void InitializeMainRectangle() {
            mainRect = new Rectangle(ClientRectangle.X + BorderWidth, ClientRectangle.Top + BorderWidth, ClientRectangle.Width - BorderWidth * 2, ClientRectangle.Height - BorderWidth * 2);
        }

        /// <summary>
        /// 初始化真实列表区域Rect
        /// </summary>
        protected internal void InitializeMainRealityRectangle() {
            mainRealityRect = new Rectangle(mainRect.X, mainRect.Y, mainRect.Width, 0);

            int y = mainRealityRect.Y;
            if (mainRealityRect.Bottom < mainRect.Bottom) {
                y += mainRect.Bottom - mainRealityRect.Bottom;
            }
            if (y > mainRect.Y) {
                y = mainRect.Y;
            }
            mainRealityRect = new Rectangle(mainRealityRect.X, y, mainRealityRect.Width, mainRealityRect.Height);

            int h = 0;
            for (int i = 0; i < Items.Count; i++) {
                h += ItemHeight;
                Items[i].Rect = new RectangleF(mainRect.Left, mainRect.Top + i * ItemHeight, mainRect.Width, ItemHeight);
            }
            mainRealityRect = new Rectangle(mainRealityRect.X, mainRealityRect.Y, mainRealityRect.Width, h);

            UpdateScrollSlideRectLocation();
        }

        /// <summary>
        /// 初始化滚动条Rect
        /// </summary>
        private void InitializeScrollRectangle() {
            Scroll.Rect = new Rectangle(mainRect.Right - Scroll.Thickness, mainRect.Top, Scroll.Thickness, mainRect.Height);
            float bi = mainRect.Height / (float)mainRealityRect.Height;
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
        /// 更新所有选项的鼠标状态
        /// </summary>
        /// <param name="mousePoint">鼠标坐标</param>
        private void UpdateItemsMouseStatus(Point mousePoint) {
            bool result = false;
            bool isInMainRect = mainRect.Contains(mousePoint) && !Scroll.Rect.Contains(mousePoint);
            foreach (Item item in Items) {
                if (item.Enabled) {
                    if (isInMainRect && item.Rect.Contains(mousePoint)) {
                        if (item.MouseStatus == ItemMouseStatuss.Normal) {
                            item.MouseStatus = ItemMouseStatuss.Enter;
                            result = true;
                        }
                    } else {
                        if (item.MouseStatus == ItemMouseStatuss.Enter) {
                            item.MouseStatus = ItemMouseStatuss.Normal;
                            result = true;
                        }
                    }
                }
            }

            if (result) {
                Invalidate();
            }
        }

        /// <summary>
        /// 重置所有选项鼠标状态
        /// </summary>
        /// <returns></returns>
        private bool ResetItemsMouseStatus() {
            bool result = false;
            foreach (Item item in Items) {
                if (item.MouseStatus != ItemMouseStatuss.Normal) {
                    item.MouseStatus = ItemMouseStatuss.Normal;
                    result = true;
                }
            }
            return result;
        }

        /// <summary>
        /// 查找被按下的选项
        /// </summary>
        /// <param name="mousePoint">鼠标坐标</param>
        /// <returns>没有为null</returns>
        private Item FindMouseDownItem(Point mousePoint) {
            foreach (Item item in Items) {
                if (item.Enabled) {
                    if (item.Rect.Contains(mousePoint)) {
                        return item;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// 更新选项的选中状态(鼠标点击)
        /// </summary>
        /// <param name="down_item">要判断的选项</param>
        /// <param name="mousePoint">要判断的选项的坐标</param>
        /// <returns></returns>
        private void UpdateItemSelectedStatusForDown(Item down_item, Point mousePoint) {
            if (Multiple) {
                for (int i = 0; i < Items.Count; i++) {
                    if (Items[i].Enabled && down_item == Items[i] && Items[i].Rect.Contains(mousePoint)) {
                        Items[i].UpdateItemStatus(!Items[i].Selected);
                        Invalidate();
                        OnItemSelectedChanged(new ItemSelectedChangedEventArgs() { Item = Items[i] });
                        break;
                    }
                }
            } else {
                for (int i = 0; i < Items.Count; i++) {
                    if (Items[i].Enabled && down_item == Items[i] && Items[i].Rect.Contains(mousePoint)) {
                        if (Items[i].Selected == false) {
                            int index = GetSelectedIndex();
                            Items[i].UpdateItemStatus(true);
                            Invalidate();
                            OnItemSelectedChanged(new ItemSelectedChangedEventArgs() { Item = Items[i] });


                            if (index > -1 && index != i) {
                                for (int j = 0; j < Items.Count; j++) {
                                    if (i != j) {
                                        Items[j].UpdateItemStatus(false);
                                    }
                                }
                                OnSelectedIndexChanged(new SelectedIndexChangedEventArgs() { Item = Items[i] });
                            }
                            break;
                        }
                    }
                }
            }
        }
        /// <summary>
        /// 更新选项的选中状态
        /// </summary>
        /// <param name="down_item">要判断的选项</param>
        /// <param name="isselected">是否选中</param>
        /// <returns></returns>
        private void UpdateItemSelectedStatus(Item down_item, bool isselected) {
            if (Multiple) {
                for (int i = 0; i < Items.Count; i++) {
                    if (Items[i].Enabled && down_item == Items[i]) {
                        Items[i].UpdateItemStatus(isselected);
                        Invalidate();
                        OnItemSelectedChanged(new ItemSelectedChangedEventArgs() { Item = Items[i] });
                        break;
                    }
                }
            } else {
                for (int i = 0; i < Items.Count; i++) {
                    if (Items[i].Enabled && down_item == Items[i]) {
                        if (Items[i].Selected == false) {
                            int index = GetSelectedIndex();
                            Items[i].UpdateItemStatus(true);
                            Invalidate();
                            OnItemSelectedChanged(new ItemSelectedChangedEventArgs() { Item = Items[i] });


                            if (index > -1 && index != i) {
                                for (int j = 0; j < Items.Count; j++) {
                                    if (i != j) {
                                        Items[j].UpdateItemStatus(false);
                                    }
                                }
                                OnSelectedIndexChanged(new SelectedIndexChangedEventArgs() { Item = Items[i] });
                            }
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// 获取选中选项索引（限制于单选）
        /// </summary>
        /// <returns></returns>
        private int GetSelectedIndex() {
            for (int i = 0; i < Items.Count; i++) {
                if (Items[i].Selected) {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 获取选中选项索引（限制于多选）
        /// </summary>
        /// <returns></returns>
        private List<int> GetSelectedIndexs() {
            List<int> resultList = new List<int>();
            for (int i = 0; i < Items.Count; i++) {
                if (Items[i].Selected) {
                    resultList.Add(i);
                }
            }
            return resultList;
        }

        /// <summary>
        /// 更新滑块的RectLocation
        /// </summary>
        private void UpdateScrollSlideRectLocation() {
            float slide_height = Scroll.Rect.Height * (mainRect.Height / (float)mainRealityRect.Height);
            if (slide_height < Scroll.SlideMinHeight) {
                slide_height = Scroll.SlideMinHeight;
            }
            float h = mainRect.Y - mainRealityRect.Y;
            if (mainRealityRect.Y < 0) {
                h = mainRect.Y + Math.Abs(mainRealityRect.Y);
            }
            float slide_y = Scroll.Rect.Y + (Scroll.Rect.Height - slide_height) * h / (mainRealityRect.Height - mainRect.Height);

            Scroll.SlideRect = new RectangleF(Scroll.Rect.X, slide_y, Scroll.SlideRect.Width, slide_height);

        }

        /// <summary>
        /// 更新所有选项Rect
        /// </summary>
        private void UpdateItemsRect() {
            for (int i = 0; i < Items.Count; i++) {
                Items[i].Rect = new RectangleF(mainRect.Left, mainRealityRect.Top + i * ItemHeight, mainRect.Width, ItemHeight);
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

            float scroll_h = mainRealityRect.Height - mainRect.Height < 0 ? 0 : mainRealityRect.Height - mainRect.Height;
            mainRealityRect.Y = (int)(mainRect.Y - scroll_h * bi);

            UpdateItemsRect();
            Invalidate();
        }

        /// <summary>
        /// 绘制当前选项
        /// </summary>
        /// <param name="item"></param>
        /// <param name="g"></param>
        /// <param name="image"></param>
        /// <param name="itemborder_pen"></param>
        /// <param name="commom_back_sb"></param>
        /// <param name="commom_text_sb"></param>
        protected virtual void PaintItem(Item item, Graphics g, Image image, Pen itemborder_pen, SolidBrush commom_back_sb, SolidBrush commom_text_sb) {
            #region 选项背景
            g.FillRectangle(commom_back_sb, item.Rect);
            #endregion

            #region 选项图片
            int image_padding = 2;
            if (ItemImageShow && image != null) {
                Rectangle image_rect = new Rectangle((int)(item.Rect.X + image_padding), (int)(item.Rect.Y + (item.Rect.Height - image.Height) / 2), image.Width, image.Height);

                g.DrawImage(image, image_rect);
            }
            #endregion

            #region 选项文本

            SizeF text_size = g.MeasureString(item.Text, Font);
            float text_x = mainRect.X + (ItemImageShow ? ItemImageSize.Width + image_padding * 2 : 0);

            RectangleF text_rect = new RectangleF(text_x, item.Rect.Y + (item.Rect.Height - text_size.Height) / 2f, text_size.Width, text_size.Height);
            g.DrawString(item.Text, Font, commom_text_sb, text_rect);

            #endregion

            #region 选项边框
            if (ItemBorderStyle != ItemBorderStyles.None) {
                g.DrawLine(itemborder_pen, item.Rect.X, item.Rect.Bottom - 1, item.Rect.Right, item.Rect.Bottom - 1);
            }
            #endregion
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ImageListRecreateHandle(object sender, EventArgs e) {
            if (!IsHandleCreated)
                return;
            Invalidate();
        }

        /// <summary>
        /// 控件分离ImageList
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void DetachImageList(object sender, EventArgs e) {
            ItemImageList = null;
        }

        #endregion

        #region 类

        /// <summary>
        ///选项集合
        /// </summary>
        [Description("选项集合")]
        [Editor(typeof(CollectionEditorExt), typeof(UITypeEditor))]
        public sealed class ItemCollection : IList, ICollection, IEnumerable {
            private ListBoxExt owner = null;

            private ArrayList itemList = new ArrayList();

            public ItemCollection(ListBoxExt owner) {
                this.owner = owner;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                Item[] listArray = new Item[itemList.Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (Item)itemList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(itemList[i], i + index);
                }
            }

            public int Count {
                get {
                    return itemList.Count;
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
                if (!(value is Item)) {
                    throw new ArgumentException("Item");
                }
                return Add((Item)value);
            }

            public int Add(Item item) {
                if (item == null) {
                    throw new ArgumentNullException("item");
                }
                item.owner = owner;
                itemList.Add(item);
                owner.InitializeMainRealityRectangle();
                owner.Invalidate();
                return Count - 1;
            }

            public void Clear() {
                itemList.Clear();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is Item) {
                    return Contains((Item)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is Item) {
                    return itemList.IndexOf(item);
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
                if (!(value is Item)) {
                    throw new ArgumentException("Item");
                }
                Remove((Item)value);
            }

            public void Remove(Item item) {
                itemList.Remove(item);
                owner.InitializeMainRealityRectangle();
                owner.Invalidate();
            }

            public void RemoveAt(int index) {
                owner.InitializeMainRealityRectangle();
                itemList.RemoveAt(index);
                owner.Invalidate();
            }

            public Item this[int index] {
                get {
                    return (Item)itemList[index];
                }
                set {
                    Item item = value;
                    itemList[index] = item;
                }
            }

            object IList.this[int index] {
                get {
                    return itemList[index];
                }
                set {
                    Item item = (Item)value;
                    itemList[index] = item;
                }
            }

            #endregion
        }

        /// <summary>
        /// 选项
        /// </summary>
        [Description("选项")]
        public class Item {
            #region 字段

            protected internal ListBoxExt owner = null;

            #endregion

            #region 属性

            private bool enabled = true;
            /// <summary>
            /// 选项是否启用
            /// </summary>
            [Description("选项是否启用")]
            [DefaultValue(true)]
            public bool Enabled {
                get { return enabled; }
                set {
                    if (enabled == value)
                        return;

                    enabled = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private ItemMouseStatuss mouseStatus = ItemMouseStatuss.Normal;
            /// <summary>
            /// 选项鼠标状态
            /// </summary>
            [Description("选项鼠标状态")]
            [DefaultValue(ItemMouseStatuss.Normal)]
            [Browsable(false)]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public ItemMouseStatuss MouseStatus {
                get { return mouseStatus; }
                set {
                    if (mouseStatus == value)
                        return;

                    mouseStatus = value;
                }
            }

            private bool selected = false;
            /// <summary>
            /// 选项是否选中
            /// </summary>
            [Description("选项是否选中")]
            [DefaultValue(false)]
            public bool Selected {
                get { return selected; }
                set {
                    if (selected == value)
                        return;

                    if (owner != null) {
                        Point point = new Point((int)(Rect.X + 1), (int)(Rect.Y + 1));
                        owner.UpdateItemSelectedStatus(this, value);
                    }
                }
            }

            private string text = "";
            /// <summary>
            /// 选项文本
            /// </summary>
            [Description("选项文本")]
            [DefaultValue("")]
            public string Text {
                get { return text; }
                set {
                    if (text == value)
                        return;

                    text = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private object data = null;
            /// <summary>
            /// 选项自定义数据
            /// </summary>
            [Description("选项自定义数据")]
            [Browsable(false)]
            public object Data {
                get { return data; }
                set {
                    data = value;
                }
            }

            private Image image = null;
            /// <summary>
            /// 列表图片
            /// </summary>
            [Description("列表图片")]
            [DefaultValue(null)]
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

            private RectangleF rect = RectangleF.Empty;
            /// <summary>
            /// 选项Rect
            /// </summary>
            [Description("选项Rect")]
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

            #region 颜色

            private Color normalBackColor = Color.Empty;
            /// <summary>
            /// 选项背景颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 选项背景颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color NormalBackColor {
                get { return normalBackColor; }
                set {
                    if (normalBackColor == value)
                        return;

                    normalBackColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color normalTextColor = Color.Empty;
            /// <summary>
            /// 选项文本颜色（正常）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 选项文本颜色（正常）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color NormalTextColor {
                get { return normalTextColor; }
                set {
                    if (normalTextColor == value)
                        return;

                    normalTextColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color enterBackColor = Color.Empty;
            /// <summary>
            /// 选项背景颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 选项背景颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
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

            private Color enterTextColor = Color.Empty;
            /// <summary>
            /// 选项文本颜色（鼠标进入）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 选项文本颜色（鼠标进入）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color EnterTextColor {
                get { return enterTextColor; }
                set {
                    if (enterTextColor == value)
                        return;

                    enterTextColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color selectedBackColor = Color.Empty;
            /// <summary>
            /// 选项背景颜色（选中）(限于MainTab类型)
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 选项背景颜色（选中）(限于MainTab类型)")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color SelectedBackColor {
                get { return selectedBackColor; }
                set {
                    if (selectedBackColor == value)
                        return;

                    selectedBackColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color selectedTextColor = Color.Empty;
            /// <summary>
            /// 选项文本颜色（选中）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 选项文本颜色（选中）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color SelectedTextColor {
                get { return selectedTextColor; }
                set {
                    if (selectedTextColor == value)
                        return;

                    selectedTextColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color disableBackColor = Color.Empty;
            /// <summary>
            /// 选项背景颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 选项背景颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color DisableBackColor {
                get { return disableBackColor; }
                set {
                    if (disableBackColor == value)
                        return;

                    disableBackColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            private Color disableTextColor = Color.Empty;
            /// <summary>
            /// 选项文本颜色（禁止）
            /// </summary>
            [DefaultValue(typeof(Color), "")]
            [Description(" 选项文本颜色（禁止）")]
            [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
            public Color DisableTextColor {
                get { return disableTextColor; }
                set {
                    if (disableTextColor == value)
                        return;

                    disableTextColor = value;
                    if (owner != null) {
                        owner.Invalidate();
                    }
                }
            }

            #endregion

            #endregion

            public Item() {

            }

            public Item(ListBoxExt owner) {
                owner = owner;
            }

            #region

            /// <summary>
            /// 修改选项选中状态但不触发事件和界面刷新
            /// </summary>
            /// <param name="isselected"></param>
            public void UpdateItemStatus(bool isselected) {
                selected = isselected;
            }

            #endregion

        }

        /// <summary>
        /// 滚动条
        /// </summary>
        [Description("滚动条")]
        [TypeConverter(typeof(EmptyConverter))]
        public class ScrollClass {
            #region 字段

            private ListBoxExt owner = null;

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

            public ScrollClass(ListBoxExt owner) {
                this.owner = owner;
            }

        }

        /// <summary>
        /// 鼠标按下功能类型
        /// </summary>
        [Description("鼠标按下功能类型")]
        protected internal class MouseDownClass {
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
        /// 选项单击事件参数
        /// </summary>
        [Description("选项单击事件参数")]
        public class ItemClickEventArgs : EventArgs {
            /// <summary>
            /// 选项
            /// </summary>
            [Description("选项")]
            public Item Item { get; set; }
        }

        /// <summary>
        /// 选项选中状态更改事件参数
        /// </summary>
        [Description("选项选中状态更改事件参数")]
        public class ItemSelectedChangedEventArgs : EventArgs {
            /// <summary>
            /// 选项
            /// </summary>
            [Description("选项")]
            public Item Item { get; set; }
        }

        /// <summary>
        /// 选中选项更改事件参数(限制于单选)
        /// </summary>
        [Description("选中选项更改事件参数(限制于单选)")]
        public class SelectedIndexChangedEventArgs : EventArgs {
            /// <summary>
            /// 选中选项
            /// </summary>
            [Description("选中选项")]
            public Item Item { get; set; }
        }

        /// <summary>
        /// 选项自定义绘制事件参数
        /// </summary>
        [Description("选项自定义绘制事件参数")]
        public class DrawItemEventArgs : EventArgs {
            /// <summary>
            /// Graphics
            /// </summary>
            [Description("Graphics")]
            public Graphics g { get; set; }

            /// <summary>
            /// 当前选项
            /// </summary>
            [Description("当前选项")]
            public Item Item { get; set; }

            /// <summary>
            /// 当前选项图片
            /// </summary>
            [Description("当前选项图片")]
            public Image Image { get; set; }

            /// <summary>
            /// 当前选项背景画笔
            /// </summary>
            [Description("当前选项背景画笔")]
            public SolidBrush BackBrush { get; set; }

            /// <summary>
            /// 当前选项文本画笔
            /// </summary>
            [Description("当前选项文本画笔")]
            public SolidBrush TextBrush { get; set; }

            /// <summary>
            /// 自定义Pen列表(最后自动释放)
            /// </summary>
            [Description("自定义Pen列表(最后自动释放)")]
            public List<Pen> PenList { get; set; }

            /// <summary>
            /// 自定义Brush列表(最后自动释放)
            /// </summary>
            [Description("自定义Brush列表(最后自动释放)")]
            public List<Brush> BrushList { get; set; }

        }

        /// <summary>
        /// ImageList自定义索引管理
        /// </summary>
        [Description("ImageList自定义索引管理")]
        public class Indexer {
            private string key = string.Empty;
            private int index = -1;
            private bool useIntegerIndex = true;
            private ImageList imageList;

            public virtual ImageList ImageList {
                get {
                    return imageList;
                }
                set {
                    imageList = value;
                }
            }

            public virtual string Key {
                get {
                    return key;
                }
                set {
                    index = -1;
                    key = value == null ? string.Empty : value;
                    useIntegerIndex = false;
                }
            }

            public virtual int Index {
                get {
                    return index;
                }
                set {
                    key = string.Empty;
                    index = value;
                    useIntegerIndex = true;
                }
            }

            public virtual int ActualIndex {
                get {
                    if (useIntegerIndex)
                        return Index;
                    if (ImageList != null)
                        return ImageList.Images.IndexOfKey(Key);
                    return -1;
                }
            }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 选项绘制方式
        /// </summary>
        [Description("选项绘制方式")]
        public enum DrawTypes {
            /// <summary>
            /// 默认
            /// </summary>
            Default,
            /// <summary>
            /// 自定义
            /// </summary>
            Custom
        }

        /// <summary>
        /// 选项边框风格
        /// </summary>
        [Description("选项边框风格")]
        public enum ItemBorderStyles {
            /// <summary>
            /// 没有
            /// </summary>
            None,
            /// <summary>
            /// 线
            /// </summary>
            Line,
            /// <summary>
            /// 渐变线
            /// </summary>
            GradualLine
        }

        /// <summary>
        /// 鼠标单击类型
        /// </summary>
        [Description("鼠标单击类型")]
        protected internal enum MouseDownTypes {
            /// <summary>
            /// 空
            /// </summary>
            None,
            /// <summary>
            /// 选项按下
            /// </summary>
            MainItem,
            /// <summary>
            /// 滚动条按下
            /// </summary>
            Scroll
        }

        /// <summary>
        ///选项鼠标状态
        /// </summary>
        [Description("选项鼠标状态")]
        public enum ItemMouseStatuss {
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
    }
}
