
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
    /// RadioButtonExt控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("RadioButtonExt控件")]
    [DefaultProperty("Checked")]
    [DefaultEvent("CheckedChanged")]
    [Designer(typeof(RadioButtonExtDesigner))]
    public class RadioButtonExt : Control {
        #region 新增事件

        public delegate void CheckedChangedEventHandler(object sender, CheckedChangedEventArgs e);

        private event CheckedChangedEventHandler checkedChanged;
        /// <summary>
        /// 控件状态更改事件
        /// </summary>
        [Description("控件状态更改事件")]
        public event CheckedChangedEventHandler CheckedChanged {
            add { checkedChanged += value; }
            remove { checkedChanged -= value; }
        }

        #endregion

        #region 停用事件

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

        #region 

        private Styles style = Styles.Default;
        /// <summary>
        /// 控件风格
        /// </summary>
        [DefaultValue(Styles.Default)]
        [Description("控件风格")]
        public Styles Style {
            get { return style; }
            set {
                if (style == value)
                    return;

                style = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private OperateScopes operateScope = OperateScopes.Box;
        /// <summary>
        /// 更改状态操作范围
        /// </summary>
        [DefaultValue(OperateScopes.Box)]
        [Description("更改状态操作范围")]
        public OperateScopes OperateScope {
            get { return operateScope; }
            set {
                if (operateScope == value)
                    return;

                operateScope = value;
            }
        }

        /// <summary>
        /// 否自动调整控件的大小以显示其完整内容。
        /// </summary>
        [Browsable(true)]
        [DefaultValue(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [EditorBrowsable(EditorBrowsableState.Always)]
        [Localizable(true)]
        [RefreshProperties(RefreshProperties.All)]
        [Description("否自动调整控件的大小以显示其完整内容。")]
        public override bool AutoSize {
            get { return base.AutoSize; }
            set {
                if (base.AutoSize == value)
                    return;

                base.AutoSize = value;
                if (base.AutoSize) {
                    UpdateAutoSize();
                } else {
                    InitializeRectangle();
                    Invalidate();
                }
            }
        }

        private int circular = 0;
        /// <summary>
        /// 控件圆角大小
        /// </summary>
        [DefaultValue(0)]
        [Description("控件圆角大小")]
        public int Circular {
            get { return circular; }
            set {
                if (circular == value || value < 0)
                    return;

                circular = value;
                Invalidate();
            }
        }

        private TextAligns textAlign = TextAligns.Right;
        /// <summary>
        /// 文本对齐方式
        /// </summary>
        [DefaultValue(TextAligns.Right)]
        [Description("文本对齐方式")]
        public TextAligns TextAlign {
            get { return textAlign; }
            set {
                if (textAlign == value)
                    return;

                textAlign = value;
                if (AutoSize) {
                    UpdateAutoSize();
                } else {
                    InitializeRectangle();
                    Invalidate();
                }
            }
        }

        private bool _checked = false;
        /// <summary>
        /// 状态
        /// </summary>
        [DefaultValue(false)]
        [Description("状态")]
        public bool Checked {
            get { return _checked; }
            set {
                if (_checked == value)
                    return;

                if (value == false || Parent == null) {
                    _checked = value;
                    Invalidate();
                } else if (Parent != null) {
                    UpdateChecked(value);
                }

                if (!DesignMode) {
                    OnCheckedChanged(new CheckedChangedEventArgs() { Checked = value });
                }
            }
        }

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

        #region 图标

        private int boxRadius = 10;
        /// <summary>
        /// 图标半径大小
        /// </summary>
        [DefaultValue(10)]
        [Description("图标半径大小")]
        public int BoxRadius {
            get { return boxRadius; }
            set {
                if (boxRadius == value || value < 1)
                    return;

                boxRadius = value;
                if (AutoSize) {
                    UpdateAutoSize();
                } else {
                    InitializeRectangle();
                    Invalidate();
                }
            }
        }

        private int boxBorder = 1;
        /// <summary>
        /// 图标边框画笔大小
        /// </summary>
        [DefaultValue(1)]
        [Description("图标边框画笔大小")]
        public int BoxBorder {
            get { return boxBorder; }
            set {
                if (boxBorder == value || value < 0)
                    return;

                boxBorder = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private int boxSpace = 10;
        /// <summary>
        /// 图标与文本的间距
        /// </summary>
        [DefaultValue(10)]
        [Description("图标与文本的间距")]
        public int BoxSpace {
            get { return boxSpace; }
            set {
                if (boxSpace == value || value < 0)
                    return;

                boxSpace = value;
                if (AutoSize) {
                    UpdateAutoSize();
                }
                InitializeRectangle();
                Invalidate();
            }
        }

        private BoxTypes boxType = BoxTypes.DefaultChar;
        /// <summary>
        /// 图标类型
        /// </summary>
        [DefaultValue(BoxTypes.DefaultChar)]
        [Description("图标类型")]
        public BoxTypes BoxType {
            get { return boxType; }
            set {
                if (boxType == value)
                    return;

                boxType = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        #region 自定义图片

        private ImageList imageList;
        /// <summary>
        /// 自定义图片
        /// </summary>
        [Description("自定义图片")]
        [DefaultValue(null)]
        [RefreshProperties(RefreshProperties.Repaint)]
        public ImageList ImageList {
            get {
                return imageList;
            }
            set {
                if (imageList == value)
                    return;

                EventHandler eventHandler1 = new EventHandler(ImageListRecreateHandle);
                EventHandler eventHandler2 = new EventHandler(DetachImageList);
                if (imageList != null) {
                    imageList.RecreateHandle -= eventHandler1;
                    imageList.Disposed -= eventHandler2;
                }
                if (value != null) {
                    customCheckedImage = null;
                    customUnCheckedImage = null;
                }
                imageList = value;
                customCheckedImageIndex.ImageList = value;
                customUnCheckedImageIndex.ImageList = value;
                if (value != null) {
                    value.RecreateHandle += eventHandler1;
                    value.Disposed += eventHandler2;
                } else {
                    customCheckedImageIndex.Index = -1;
                    customCheckedImageIndex.Key = string.Empty;
                    customUnCheckedImageIndex.Index = -1;
                    customUnCheckedImageIndex.Key = string.Empty;
                }
                Invalidate();
            }
        }

        private Image customCheckedImage = null;
        /// <summary>
        /// 已选中状态图标图片
        /// </summary>
        [DefaultValue(null)]
        [Description("已选中状态图标图片")]
        public Image CustomCheckedImage {
            get {
                if (customCheckedImage != null) {
                    return customCheckedImage;
                } else {
                    if (imageList != null) {
                        int index = customCheckedImageIndex.ActualIndex;
                        if (index >= imageList.Images.Count)
                            return null;
                        if (index >= 0)
                            return imageList.Images[index];
                    }
                    return null;
                }
            }
            set {
                if (customCheckedImage == value)
                    return;

                customCheckedImage = value;
                customCheckedImageIndex.Index = -1;
                customCheckedImageIndex.Key = string.Empty;
                Invalidate();
            }
        }

        private Indexer customCheckedImageIndex = new Indexer();
        /// <summary>
        /// 已选中状态图标图片Index
        /// </summary>
        [Description("已选中状态图标图片Index")]
        [DefaultValue(-1)]
        [Localizable(true)]
        [RefreshProperties(RefreshProperties.Repaint)]
        [TypeConverter(typeof(ImageIndexConverter))]
        public int CustomCheckedImageIndex {
            get {
                if (customCheckedImageIndex.Index != -1 && imageList != null && customCheckedImageIndex.Index >= imageList.Images.Count)
                    return imageList.Images.Count - 1;
                return customCheckedImageIndex.Index;
            }
            set {
                if (customCheckedImageIndex.Index == value || value < -1)
                    return;

                customCheckedImageIndex.Index = value;
                Invalidate();
            }
        }

        /// <summary>
        /// 已选中状态图标图片Key
        /// </summary>
        [Description("已选中状态图标图片Key")]
        [DefaultValue("")]
        [Localizable(true)]
        [RefreshProperties(RefreshProperties.Repaint)]
        [TypeConverter(typeof(ImageKeyConverter))]
        public string CustomCheckedImageKey {
            get {
                return customCheckedImageIndex.Key;
            }
            set {
                if (customCheckedImageIndex.Key == value)
                    return;

                customCheckedImageIndex.Key = value;
                Invalidate();
            }
        }



        private Image customUnCheckedImage = null;
        /// <summary>
        /// 未选中状态图标图片
        /// </summary>
        [DefaultValue(null)]
        [Description("未选中状态图标图片")]
        public Image CustomUnCheckedImage {
            get {
                if (customUnCheckedImage != null) {
                    return customUnCheckedImage;
                } else {
                    if (imageList != null) {
                        int index = customUnCheckedImageIndex.ActualIndex;
                        if (index >= imageList.Images.Count)
                            return null;
                        if (index >= 0)
                            return imageList.Images[index];
                    }
                    return null;
                }
            }
            set {
                if (customUnCheckedImage == value)
                    return;

                customUnCheckedImage = value;
                customUnCheckedImageIndex.Index = -1;
                customUnCheckedImageIndex.Key = string.Empty;
                Invalidate();
            }
        }

        private Indexer customUnCheckedImageIndex = new Indexer();
        /// <summary>
        /// 未选中状态图标图片Index
        /// </summary>
        [Description("未选中状态图标图片Index")]
        [DefaultValue(-1)]
        [Localizable(true)]
        [RefreshProperties(RefreshProperties.Repaint)]
        [TypeConverter(typeof(ImageIndexConverter))]
        public int CustomUnCheckedImageIndex {
            get {
                if (customUnCheckedImageIndex.Index != -1 && imageList != null && customUnCheckedImageIndex.Index >= imageList.Images.Count)
                    return imageList.Images.Count - 1;
                return customUnCheckedImageIndex.Index;
            }
            set {
                if (customUnCheckedImageIndex.Index == value || value < -1)
                    return;

                customUnCheckedImageIndex.Index = value;
                Invalidate();
            }
        }

        /// <summary>
        /// 未选中状态图标图片Key
        /// </summary>
        [Description("未选中状态图标图片Key")]
        [DefaultValue("")]
        [Localizable(true)]
        [RefreshProperties(RefreshProperties.Repaint)]
        [TypeConverter(typeof(ImageKeyConverter))]
        public string CustomUnCheckedImageKey {
            get {
                return customUnCheckedImageIndex.Key;
            }
            set {
                if (customUnCheckedImageIndex.Key == value)
                    return;

                customUnCheckedImageIndex.Key = value;
                Invalidate();
            }
        }
        #endregion

        #endregion

        #endregion

        #region（未选中）

        private Color unCheckedBackColor = Color.Empty;
        /// <summary>
        /// 背景颜色（未选中）
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("背景颜色（未选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color UnCheckedBackColor {
            get { return unCheckedBackColor; }
            set {
                if (unCheckedBackColor == value)
                    return;

                unCheckedBackColor = value;
                Invalidate();
            }
        }

        private Color unCheckedTextColor = Color.FromArgb(64, 64, 64);
        /// <summary>
        /// 文本颜色（未选中）
        /// </summary>
        [DefaultValue(typeof(Color), "64, 64, 64")]
        [Description("文本颜色（未选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color UnCheckedTextColor {
            get { return unCheckedTextColor; }
            set {
                if (unCheckedTextColor == value)
                    return;

                unCheckedTextColor = value;
                Invalidate();
            }
        }


        private Color unCheckedBoxBackColor = Color.Empty;
        /// <summary>
        /// 图标颜色（未选中）
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("图标颜色（未选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color UnCheckedBoxBackColor {
            get { return unCheckedBoxBackColor; }
            set {
                if (unCheckedBoxBackColor == value)
                    return;

                unCheckedBoxBackColor = value;
                Invalidate();
            }
        }

        private Color unCheckedBoxBorderColor = Color.FromArgb(221, 216, 206);
        /// <summary>
        /// 图标边框颜色（未选中）
        /// </summary>
        [DefaultValue(typeof(Color), "221, 216, 206")]
        [Description("图标边框颜色（未选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color UnCheckedBoxBorderColor {
            get { return unCheckedBoxBorderColor; }
            set {
                if (unCheckedBoxBorderColor == value)
                    return;

                unCheckedBoxBorderColor = value;
                Invalidate();
            }
        }

        private Color unCheckedBoxCharColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 图标符号颜色（未选中）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("图标符号颜色（未选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color UnCheckedBoxCharColor {
            get { return unCheckedBoxCharColor; }
            set {
                if (unCheckedBoxCharColor == value)
                    return;

                unCheckedBoxCharColor = value;
                Invalidate();
            }
        }

        #endregion

        #region（选中）

        private Color checkedBackColor = Color.Empty;
        /// <summary>
        /// 背景颜色（选中）
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("背景颜色（选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CheckedBackColor {
            get { return checkedBackColor; }
            set {
                if (checkedBackColor == value)
                    return;

                checkedBackColor = value;
                Invalidate();
            }
        }

        private Color checkedTextColor = Color.FromArgb(64, 64, 64);
        /// <summary>
        /// 文本颜色（选中）
        /// </summary>
        [DefaultValue(typeof(Color), "64, 64, 64")]
        [Description("文本颜色（选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CheckedTextColor {
            get { return checkedTextColor; }
            set {
                if (checkedTextColor == value)
                    return;

                checkedTextColor = value;
                Invalidate();
            }
        }


        private Color checkedBoxBackColor = Color.FromArgb(205, 220, 57);
        /// <summary>
        /// 图标颜色（选中）
        /// </summary>
        [DefaultValue(typeof(Color), "205, 220, 57")]
        [Description("图标颜色（选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CheckedBoxBackColor {
            get { return checkedBoxBackColor; }
            set {
                if (checkedBoxBackColor == value)
                    return;

                checkedBoxBackColor = value;
                Invalidate();
            }
        }

        private Color checkedBoxBorderColor = Color.FromArgb(205, 220, 57);
        /// <summary>
        /// 图标边框颜色（选中）
        /// </summary>
        [DefaultValue(typeof(Color), "205, 220, 57")]
        [Description("图标边框颜色（选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CheckedBoxBorderColor {
            get { return checkedBoxBorderColor; }
            set {
                if (checkedBoxBorderColor == value)
                    return;

                checkedBoxBorderColor = value;
                Invalidate();
            }
        }

        private Color checkedBoxCharColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 图标符号颜色（选中）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("图标符号颜色（选中）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CheckedBoxCharColor {
            get { return checkedBoxCharColor; }
            set {
                if (checkedBoxCharColor == value)
                    return;

                checkedBoxCharColor = value;
                Invalidate();
            }
        }

        #endregion

        #region（鼠标进入）

        private Color enterBackColor = Color.FromArgb(192, 210, 27);
        /// <summary>
        /// 背景颜色（鼠标进入）限于Styles.Button
        /// </summary>
        [DefaultValue(typeof(Color), "192, 210, 27")]
        [Description("背景颜色（鼠标进入）限于Styles.Button")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color EnterBackColor {
            get { return enterBackColor; }
            set {
                if (enterBackColor == value)
                    return;

                enterBackColor = value;
                Invalidate();
            }
        }

        private Color enterBoxBorderColor = Color.FromArgb(205, 220, 57);
        /// <summary>
        /// 图标边框颜色（鼠标进入）限于Styles.Default
        /// </summary>
        [DefaultValue(typeof(Color), "205, 220, 57")]
        [Description("图标边框颜色（鼠标进入）限于Styles.Default")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color EnterBoxBorderColor {
            get { return enterBoxBorderColor; }
            set {
                if (enterBoxBorderColor == value)
                    return;

                enterBoxBorderColor = value;
                Invalidate();
            }
        }

        #endregion

        #region （禁止）
        private Color disableBackColor = Color.FromArgb(224, 224, 224);
        /// <summary>
        /// 背景颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "224, 224, 224")]
        [Description("背景颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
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
        /// 文本颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "192, 192, 192")]
        [Description("文本颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DisableTextColor {
            get { return disableTextColor; }
            set {
                if (disableTextColor == value)
                    return;

                disableTextColor = value;
                Invalidate();
            }
        }

        private Color disableBoxBackColor = Color.FromArgb(224, 224, 224);
        /// <summary>
        /// 图标颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "224, 224, 224")]
        [Description("图标颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DisableBoxBackColor {
            get { return disableBoxBackColor; }
            set {
                if (disableBoxBackColor == value)
                    return;

                disableBoxBackColor = value;
                Invalidate();
            }
        }

        private Color disableBoxBorderColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 图标边框颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("图标边框颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DisableBoxBorderColor {
            get { return disableBoxBorderColor; }
            set {
                if (disableBoxBorderColor == value)
                    return;

                disableBoxBorderColor = value;
                Invalidate();
            }
        }

        private Color disableBoxCharColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 图标符号颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("图标符号颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DisableBoxCharColor {
            get { return disableBoxCharColor; }
            set {
                if (disableBoxCharColor == value)
                    return;

                disableBoxCharColor = value;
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

        public new Size Size {
            get { return base.Size; }
            set {
                if (AutoSize || base.Size == value)
                    return;

                base.Size = value;
                if (AutoSize) {
                    UpdateAutoSize();
                }
            }

        }

        /// <summary>
        /// 内边距限于AutoSize
        /// </summary>
        [Description("内边距限于AutoSize")]
        public new Padding Padding {
            get { return base.Padding; }
            set {
                if (base.Padding == value)
                    return;

                base.Padding = value;
                if (AutoSize) {
                    UpdateAutoSize();
                }
            }

        }

        public override string Text {
            get { return base.Text; }
            set {
                if (base.Text == value)
                    return;

                base.Text = value;
                if (AutoSize) {
                    UpdateAutoSize();
                } else {
                    InitializeRectangle();
                    Invalidate();
                }
            }
        }

        protected override Size DefaultSize {
            get {
                return new Size(120, 23);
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
        /// 鼠标进入状态
        /// </summary>
        private bool mouseEnter = false;
        /// <summary>
        /// 图标rect
        /// </summary>
        private RectangleF box_rect;
        /// <summary>
        /// 文本rect
        /// </summary>
        private RectangleF text_rect;

        #endregion

        public RadioButtonExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, true);

            AutoSize = true;
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            #region color

            Color back_color = Color.Empty;
            Color text_color = Color.Empty;
            Color box_back_color = Color.Empty;
            Color box_border_color = Color.Empty;
            Color box_char_color = Color.Empty;

            if (Enabled) {
                back_color = Checked == true ? CheckedBackColor : UnCheckedBackColor;
                if (Style == Styles.Button && mouseEnter) {
                    back_color = EnterBackColor;
                }
                text_color = Checked == true ? CheckedTextColor : UnCheckedTextColor;

                box_back_color = Checked == true ? CheckedBoxBackColor : UnCheckedBoxBackColor;
                box_border_color = Checked == true ? CheckedBoxBorderColor : UnCheckedBoxBorderColor;
                if (Style == Styles.Default && mouseEnter) {
                    box_border_color = EnterBoxBorderColor;
                }
                box_char_color = Checked == true ? CheckedBoxCharColor : UnCheckedBoxCharColor;
            } else {
                back_color = DisableBackColor;
                text_color = DisableTextColor;

                box_back_color = DisableBoxBackColor;
                box_border_color = DisableBoxBorderColor;
                box_char_color = DisableBoxCharColor;
            }

            #endregion

            #region back
            if (back_color != Color.Empty) {
                SolidBrush back_sb = new SolidBrush(back_color);
                if (Circular > 0) {
                    SmoothingMode sm = g.SmoothingMode;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    GraphicsPath back_rect_gp = ControlCommom.TransformCircular(ClientRectangle, Circular);
                    g.FillPath(back_sb, back_rect_gp);
                    g.SmoothingMode = sm;
                    back_rect_gp.Dispose();
                } else {
                    g.FillRectangle(back_sb, ClientRectangle);
                }
                back_sb.Dispose();
            }
            #endregion

            #region text
            if (text_color != Color.Empty) {
                SolidBrush text_sb = new SolidBrush(text_color);
                g.DrawString(Text, Font, text_sb, text_rect);
                text_sb.Dispose();
            }
            #endregion

            #region box

            RectangleF box_rect_tmp = ControlCommom.TransformRectangleF(box_rect, BoxBorder);

            #region back
            if (Style == Styles.Default && box_back_color != Color.Empty) {
                SolidBrush box_back_sb = new SolidBrush(box_back_color);
                g.FillEllipse(box_back_sb, box_rect_tmp);
                box_back_sb.Dispose();
            }
            #endregion

            #region border
            if (box_border_color != Color.Empty) {
                if (Style == Styles.Default && BoxBorder > 0) {
                    Pen box_border_pen = new Pen(box_border_color, BoxBorder);
                    g.DrawEllipse(box_border_pen, box_rect_tmp);
                    box_border_pen.Dispose();
                }
            }
            #endregion

            #region char

            #region 默认符号
            if (BoxType == BoxTypes.DefaultChar) {
                if (box_char_color != Color.Empty) {
                    float min_grid = BoxRadius * 2 / 9f;
                    Pen box_char_pen = new Pen(box_char_color, BoxRadius / 4f - 0.5f);
                    if (Checked) {
                        PointF[] box_char_line = new PointF[] {
                        new PointF(box_rect.X+min_grid*2,box_rect.Y+ min_grid * 4.5f),
                        new PointF(box_rect.X+min_grid *4,box_rect.Y+  min_grid * 6),
                        new PointF(box_rect.X+min_grid*6.5f ,box_rect.Y+  min_grid*3)
                        };

                        g.DrawLines(box_char_pen, box_char_line);
                    } else {
                        if (Style == Styles.Button) {
                            PointF line_left_s = new PointF(box_rect.X + min_grid * 2, box_rect.Y + min_grid * 2);
                            PointF line_left_e = new PointF(box_rect.X + min_grid * 6, box_rect.Y + min_grid * 6);

                            PointF line_right_s = new PointF(box_rect.X + min_grid * 6, box_rect.Y + min_grid * 2);
                            PointF line_right_e = new PointF(box_rect.X + min_grid * 2, box_rect.Y + min_grid * 6);
                            g.DrawLine(box_char_pen, line_left_s, line_left_e);
                            g.DrawLine(box_char_pen, line_right_s, line_right_e);
                        }
                    }
                    box_char_pen.Dispose();
                }
            }
            #endregion
            #region 正常圆点
            else if (BoxType == BoxTypes.NormalDot) {
                SolidBrush box_char_sb = new SolidBrush(box_char_color);
                float diameter = BoxRadius * 2f / 3f;
                RectangleF radius_rectf = new RectangleF(
                    box_rect.X + box_rect.Width / 2f - diameter / 2f,
                    box_rect.Y + box_rect.Height / 2f - diameter / 2f,
                    diameter,
                    diameter
                    );
                g.FillEllipse(box_char_sb, radius_rectf);
                box_char_sb.Dispose();
            }
            #endregion 
            #region 自定义图案
            else {
                if (Checked) {
                    if (CustomCheckedImage != null) {
                        g.DrawImage(CustomCheckedImage, box_rect);
                    }
                } else {
                    if (CustomUnCheckedImage != null) {
                        g.DrawImage(CustomUnCheckedImage, box_rect);
                    }
                }
            }
            #endregion

            #endregion

            #endregion

            #region 激活边框
            if (activatedState) {
                Pen activate_pen = new Pen(ActivateColor) { DashStyle = DashStyle.Dash };
                g.DrawRectangle(activate_pen, text_rect.X - 1, text_rect.Y - 1, text_rect.Width + 2, text_rect.Height + 2);
                activate_pen.Dispose();
            }
            #endregion
        }

        protected override void OnEnter(EventArgs e) {
            base.OnEnter(e);

            if (DesignMode)
                return;

            activatedState = true;
            Invalidate();
        }

        protected override void OnLeave(EventArgs e) {
            base.OnLeave(e);

            if (DesignMode)
                return;

            activatedState = false;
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

        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);

            if (DesignMode)
                return;

            Select();
            activatedState = false;

            if (Style == Styles.Button) {
                UpdateChecked(!Checked);
            } else {
                if (OperateScope == OperateScopes.Box) {
                    if (box_rect.Contains(e.Location)) {
                        UpdateChecked(!Checked);
                    }
                } else {
                    if (box_rect.Contains(e.Location) || text_rect.Contains(e.Location)) {
                        UpdateChecked(!Checked);
                    }
                }
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e) {
            if (DesignMode)
                return;

            base.OnMouseClick(e);
        }

        protected override void OnMouseEnter(EventArgs e) {
            base.OnMouseEnter(e);

            if (DesignMode)
                return;

            if (Style == Styles.Button) {
                if (mouseEnter == false) {
                    mouseEnter = true;
                    Cursor = Cursors.Hand;
                    Invalidate();
                }
            } else {
                if (box_rect.Contains(PointToClient(MousePosition))) {
                    if (mouseEnter == true) {
                        mouseEnter = false;
                        Cursor = Cursors.Hand;
                        Invalidate();
                    }
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);

            if (DesignMode)
                return;

            activatedState = false;
            if (mouseEnter == true) {
                mouseEnter = false;
                Cursor = Cursors.Default;
                Invalidate();
            }

        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);

            if (DesignMode)
                return;

            if (Style == Styles.Default) {
                bool result = box_rect.Contains(PointToClient(MousePosition));
                if (mouseEnter != result) {
                    mouseEnter = result;
                    Invalidate();
                }
            }
        }

        protected override bool ProcessDialogKey(Keys keyData) {
            if (DesignMode)
                return base.ProcessDialogKey(keyData);

            if (activatedState) {
                #region Space
                if (keyData == Keys.Space) {
                    UpdateChecked(!Checked);
                    return false;
                }
                #endregion
            }

            return base.ProcessDialogKey(keyData);
        }

        protected override void OnParentChanged(EventArgs e) {
            base.OnParentChanged(e);
            if (Parent != null) {
                UpdateChecked(Checked);
            }
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);

            InitializeRectangle();
            Invalidate();
        }

        #endregion

        #region 虚方法

        protected virtual void OnCheckedChanged(CheckedChangedEventArgs e) {
            if (checkedChanged != null) {
                checkedChanged(this, e);
            }
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 初始化Rectangle
        /// </summary>
        private void InitializeRectangle() {
            RectangleF rectf = AutoSize ? new RectangleF(ClientRectangle.X + Padding.Left, ClientRectangle.Y + Padding.Top, ClientRectangle.Width - Padding.Left - Padding.Right, ClientRectangle.Height - Padding.Top - Padding.Bottom) : ClientRectangle;
            SizeF box_sizef = new SizeF(boxRadius * 2, boxRadius * 2);
            SizeF text_sizef = GetTextSize();

            switch (TextAlign) {
                case TextAligns.Top:
                case TextAligns.Bottom: {
                        if (textAlign == TextAligns.Top) {
                            text_rect = new RectangleF(
                               rectf.X + (rectf.Width - text_sizef.Width) / 2f,
                               rectf.Y + (rectf.Height - text_sizef.Height - BoxSpace - box_sizef.Height) / 2f,
                               text_sizef.Width,
                               text_sizef.Height);

                            box_rect = new RectangleF(
                               rectf.X + (rectf.Width - box_sizef.Width) / 2f,
                               text_rect.Bottom + BoxSpace,
                               box_sizef.Width,
                               box_sizef.Height);
                        } else if (textAlign == TextAligns.Bottom) {
                            box_rect = new RectangleF(
                               rectf.X + (rectf.Width - box_sizef.Width) / 2f,
                               rectf.Y + (rectf.Height - box_sizef.Height - BoxSpace - text_sizef.Height) / 2f,
                               box_sizef.Width,
                               box_sizef.Height);

                            text_rect = new RectangleF(
                               rectf.X + (rectf.Width - text_sizef.Width) / 2f,
                               box_rect.Bottom + BoxSpace,
                               text_sizef.Width,
                               text_sizef.Height);
                        }
                        break;
                    }
                case TextAligns.Left:
                case TextAligns.Right: {
                        if (textAlign == TextAligns.Right) {
                            box_rect = new RectangleF(
                               rectf.X,
                               rectf.Y + (rectf.Height - box_sizef.Height) / 2f,
                               box_sizef.Width,
                               box_sizef.Height);

                            text_rect = new RectangleF(
                               box_rect.Right + BoxSpace,
                               rectf.Y + (rectf.Height - text_sizef.Height) / 2f,
                               text_sizef.Width,
                               text_sizef.Height);
                        } else if (textAlign == TextAligns.Left) {
                            text_rect = new RectangleF(
                               rectf.X,
                               rectf.Y + (rectf.Height - text_sizef.Height) / 2f,
                               text_sizef.Width,
                               text_sizef.Height);

                            box_rect = new RectangleF(
                               text_rect.Right + BoxSpace,
                               rectf.Y + (rectf.Height - box_sizef.Height) / 2f,
                               box_sizef.Width,
                               box_sizef.Height);
                        }
                        break;
                    }
            }
        }

        /// <summary>
        /// 更新控件size
        /// </summary>
        private void UpdateAutoSize() {
            if (!AutoSize && ((Anchor & (AnchorStyles.Left | AnchorStyles.Right)) == (AnchorStyles.Left | AnchorStyles.Right) || (Anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) == (AnchorStyles.Top | AnchorStyles.Bottom)))
                return;

            SizeF box_sizef = new SizeF(boxRadius * 2, boxRadius * 2);
            SizeF text_sizef = GetTextSize();
            SizeF size = SizeF.Empty;
            float text_border = 2;
            switch (TextAlign) {
                case TextAligns.Top:
                case TextAligns.Bottom: {
                        size = new SizeF(Math.Max(box_sizef.Width, text_sizef.Width) + Padding.Left + Padding.Right + text_border * 2, box_sizef.Height + BoxSpace + text_sizef.Height + Padding.Top + Padding.Bottom + text_border * 2);
                        break;
                    }
                case TextAligns.Left:
                case TextAligns.Right: {
                        size = new SizeF(box_sizef.Width + BoxSpace + text_sizef.Width + Padding.Left + Padding.Right + text_border * 2, Math.Max(box_sizef.Height, text_sizef.Height) + Padding.Top + Padding.Bottom + text_border * 2);
                        break;
                    }
            }

            SetBounds(Location.X, Location.Y, (int)size.Width, (int)size.Height, BoundsSpecified.Size);
        }

        /// <summary>
        /// 获取文本size
        /// </summary>
        /// <returns></returns>
        private SizeF GetTextSize() {
            IntPtr hDC = WindowNavigate.GetWindowDC(Handle);
            Graphics g = Graphics.FromHdc(hDC);

            SizeF text_sizef = g.MeasureString(Text, Font);

            g.Dispose();
            WindowNavigate.ReleaseDC(Handle, hDC);

            return text_sizef;
        }

        /// <summary>
        /// 更新checked状态
        /// </summary>
        /// <param name="_checked"></param>
        private void UpdateChecked(bool _checked) {
            #region 选中
            if (_checked) {
                if (Parent != null) {
                    Type t = typeof(RadioButtonExt);
                    ControlCollection cs = Parent.Controls;
                    foreach (Control c in cs) {
                        if (c.GetType() == t && !c.Equals(this)) {
                            RadioButtonExt rb = (RadioButtonExt)c;
                            if (rb._checked) {
                                rb._checked = false;
                                rb.Invalidate();
                            }
                        }
                    }
                    this._checked = _checked;
                } else {
                    this._checked = _checked;
                }
                Invalidate();
            }
            #endregion
            #region 取消
            else {
                if (Parent == null)
                    return;

                Type t = typeof(RadioButtonExt);
                bool selected = false;
                ControlCollection cs = Parent.Controls;
                foreach (Control c in cs) {
                    if (c.GetType() == t && !c.Equals(this)) {
                        if (((RadioButtonExt)c).Checked) {
                            selected = true;
                            break;
                        }
                    }
                }
                if (selected) {
                    this._checked = _checked;
                    Invalidate();
                }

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
            ImageList = null;
        }

        #endregion

        #region 类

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

        /// <summary>
        /// 控件状态更改事件参数
        /// </summary>
        [Description("控件状态更改事件参数")]
        public class CheckedChangedEventArgs : EventArgs {
            /// <summary>
            /// 控件状态
            /// </summary>
            [Description("控件状态")]
            public bool Checked { get; set; }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 文本对齐方式
        /// </summary>
        [Description("文本对齐方式")]
        public enum TextAligns {
            /// <summary>
            /// 顶部
            /// </summary>
            Top,
            /// <summary>
            /// 右边
            /// </summary>
            Right,
            /// <summary>
            /// 底部
            /// </summary>
            Bottom,
            /// <summary>
            /// 左边
            /// </summary>
            Left
        }

        /// <summary>
        /// 图标的类型
        /// </summary>
        [Description("图标的类型")]
        public enum BoxTypes {
            /// <summary>
            /// 正常圆点
            /// </summary>
            NormalDot,
            /// <summary>
            /// 默认符号
            /// </summary>
            DefaultChar,
            /// <summary>
            /// 自定义图片
            /// </summary>
            CustomImage
        }

        /// <summary>
        /// 控件风格
        /// </summary>
        [Description("控件风格")]
        public enum Styles {
            /// <summary>
            /// 默认
            /// </summary>
            Default,
            /// <summary>
            /// 按钮
            /// </summary>
            Button
        }

        /// <summary>
        /// 更改状态操作范围
        /// </summary>
        [Description("更改状态操作范围")]
        public enum OperateScopes {
            /// <summary>
            /// 图标范围
            /// </summary>
            Box,
            /// <summary>
            /// (图标和文本)范围
            /// </summary>
            BoxText
        }

        #endregion
    }
}
