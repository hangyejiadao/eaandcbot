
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
using System.Drawing.Imaging;
using System.Text.RegularExpressions;

using DoubleOilHedge.UI.hml.Design;

using WinformControlLibraryExtension;

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// 颜色选择美化控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("颜色选择美化控件")]
    [DefaultProperty("ColorPicker")]
    [Designer(typeof(ColorExtDesigner))]
    public class ColorExt : Control {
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

        private bool readOnly = false;
        /// <summary>
        /// 是否只读
        /// </summary>
        [DefaultValue(false)]
        [Description("是否只读")]
        public bool ReadOnly {
            get { return readOnly; }
            set {
                if (readOnly == value)
                    return;
                readOnly = value;
            }
        }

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

        private Color borderColor = Color.FromArgb(192, 192, 192);
        /// <summary>
        /// 边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "192, 192, 192")]
        [Description("边框颜色")]
        public Color BorderColor {
            get { return borderColor; }
            set {
                if (borderColor == value)
                    return;
                borderColor = value;
                Invalidate();
            }
        }

        private ColorImageAligns colorImageAlign = ColorImageAligns.Right;
        /// <summary>
        /// 颜色图片位置
        /// </summary>
        [DefaultValue(ColorImageAligns.Right)]
        [Description("颜色图片位置")]
        public ColorImageAligns ColorImageAlign {
            get { return colorImageAlign; }
            set {
                if (colorImageAlign == value)
                    return;
                colorImageAlign = value;
                Invalidate();
                UpdateLocationSize();
            }
        }

        private ColorTextAligns colorTextAlign = ColorTextAligns.Right;
        /// <summary>
        /// 颜色文本位置
        /// </summary>
        [DefaultValue(ColorTextAligns.Right)]
        [Description("颜色文本位置")]
        public ColorTextAligns ColorTextAlign {
            get { return colorTextAlign; }
            set {
                if (colorTextAlign == value)
                    return;
                colorTextAlign = value;
                colorTextBox.TextAlign = value == ColorTextAligns.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                if (ColorStyle == ColorStyles.ColorPanel) {
                    Invalidate();
                }
            }
        }

        private ColorStyles colorStyle = ColorStyles.Editor;
        /// <summary>
        /// 颜色输入框类型
        /// </summary>
        [DefaultValue(ColorStyles.Editor)]
        [Description("颜色输入框类型")]
        public ColorStyles ColorStyle {
            get { return colorStyle; }
            set {
                if (colorStyle == value)
                    return;
                colorStyle = value;
                UpdateColorStyle();
                Invalidate();
                UpdateLocationSize();
            }
        }

        private ColorPickerExt colorPicker = null;
        /// <summary>
        /// 颜色选择面板
        /// </summary>
        [Browsable(true)]
        [Description("颜色选择面板")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ColorPickerExt ColorPicker {
            get { return colorPicker; }
            set { colorPicker = value; }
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

        [DefaultValue(typeof(Color), "255,255,255")]
        public override Color BackColor {
            get {
                return base.BackColor;
            }
            set {
                base.BackColor = value;
                colorTextBox.BackColor = value;
                Invalidate();
            }
        }

        [DefaultValue(typeof(Color), "105, 105, 105")]
        public override Color ForeColor {
            get {
                return base.ForeColor;
            }
            set {
                base.ForeColor = value;
                colorTextBox.ForeColor = value;
                Invalidate();
            }
        }

        protected override Cursor DefaultCursor {
            get {
                return Cursors.Default;
            }
        }

        protected override Size DefaultSize {
            get {
                return new Size(130, 24);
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
        protected bool activatedState = false;

        /// <summary>
        /// 背景图
        /// </summary>
        private static Image back_image = Resources.squaresback;

        /// <summary>
        /// 颜色面板显示状态
        /// </summary>
        private bool displayStatus = false;

        private ToolStripDropDown tsdd = null;

        private ToolStripControlHost tsch = null;

        private ColorTextBox colorTextBox = new ColorTextBox();

        private int image_width = 18;

        private int image_height = 18;

        private int image_padding = 2;

        private int border = 1;

        /// <summary>
        /// 控件颜色存放
        /// </summary>
        private string colorstr = null;

        private Rectangle image_rect = Rectangle.Empty;
        private Rectangle color_rect = Rectangle.Empty;
        #endregion

        public ColorExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.ContainerControl, true);

            BackColor = Color.FromArgb(255, 255, 255);
            ForeColor = Color.FromArgb(105, 105, 105);
            Font = new Font("微软雅黑", 9);

            ColorPicker = new ColorPickerExt();

            tsdd = new ToolStripDropDown() { Padding = Padding.Empty };
            tsch = new ToolStripControlHost(ColorPicker) { Margin = Padding.Empty, Padding = Padding.Empty };
            tsdd.Items.Add(tsch);

            tsdd.Closed += new ToolStripDropDownClosedEventHandler(tsdd_Closed);
            ColorPicker.BottomBarConfirmClick += new ColorPickerExt.BottomBarIiemClickEventHandler(ColorPicker_ConfirmClick);
            ColorPicker.BottomBarClearClick += new ColorPickerExt.BottomBarIiemClickEventHandler(ColorPicker_ClearClick);
            ColorPicker.ColorValueChanged += new ColorPickerExt.ColorValueChangedEventHandler(ColorPicker_ValueChanged);

            colorTextBox.LostFocus += new EventHandler(colorTextBox_LostFocus);
            colorTextBox.TextChanged += new EventHandler(colorTextBox_TextChanged);
            Controls.Add(colorTextBox);

            UpdateLocationSize();
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            #region 控件激活状态虚线框
            if (ColorStyle == ColorStyles.ColorPanel && activatedState) {
                Pen backborder_pen = new Pen(BorderColor, 1);
                backborder_pen.DashStyle = DashStyle.Dash;
                Rectangle rect = new Rectangle(ClientRectangle.X + 2, ClientRectangle.Y + 2, ClientRectangle.Width - 4 - border, ClientRectangle.Height - 4 - border);
                g.DrawRectangle(backborder_pen, rect);
                backborder_pen.Dispose();
            }
            #endregion

            #region 图片、文本

            ImageAttributes back_image_ia = new ImageAttributes();//背景图平铺 
            back_image_ia.SetWrapMode(WrapMode.Tile);
            g.DrawImage(back_image, image_rect, 0, 0, image_rect.Width, image_rect.Height, GraphicsUnit.Pixel, back_image_ia);
            SolidBrush argb_sb = new SolidBrush(ColorPicker.ColorValue);
            g.FillRectangle(argb_sb, image_rect);
            argb_sb.Dispose();
            back_image_ia.Dispose();

            if (ColorStyle == ColorStyles.ColorPanel) {
                string argb_format = colorstr;
                SolidBrush color_sb = new SolidBrush(ForeColor);
                StringFormat color_sf = new StringFormat() { Alignment = ColorTextAlign == ColorTextAligns.Left ? StringAlignment.Near : StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.None, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(argb_format, Font, color_sb, new Rectangle(color_rect.X, color_rect.Y, color_rect.Width - 2, color_rect.Height), color_sf);
                color_sb.Dispose();
                color_sf.Dispose();
            }
            #endregion

            #region 边框
            if (BorderShow) {
                Pen backborder_pen = new Pen(BorderColor, 1);
                g.DrawRectangle(backborder_pen, new Rectangle(ClientRectangle.X, ClientRectangle.Y, ClientRectangle.Width - 1, ClientRectangle.Height - 1));
                backborder_pen.Dispose();
            }
            #endregion

        }

        protected override void OnEnter(EventArgs e) {
            base.OnEnter(e);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            activatedState = true;
            if (ColorStyle == ColorStyles.ColorPanel) {
                Invalidate();
            } else {
                colorTextBox.Select();
            }
        }

        protected override void OnLeave(EventArgs e) {
            base.OnLeave(e);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            activatedState = false;
            if (ColorStyle == ColorStyles.ColorPanel) {
                Invalidate();
            }
        }

        protected override void OnGotFocus(EventArgs e) {
            base.OnGotFocus(e);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            activatedState = true;
        }

        protected override void OnLostFocus(EventArgs e) {
            base.OnLostFocus(e);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            activatedState = false;
            if (displayStatus == true) {
                tsdd.Close();
            }
        }

        protected override bool ProcessDialogKey(Keys keyData) {
            if (DesignMode) {
                return base.ProcessDialogKey(keyData);
            }

            if (ReadOnly)
                return true;

            if (activatedState) {
                #region Enter
                if (keyData == Keys.Enter) {
                    OnMouseClick(new MouseEventArgs(MouseButtons.Left, 1, Location.X + Width / 2, Location.Y + Height / 2, 0));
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

            if (ReadOnly)
                return;

            if (ColorStyle == ColorStyles.Editor) {
                Point point = PointToClient(MousePosition);
                if (image_rect.Contains(point)) {
                    if (Cursor != Cursors.Hand)
                        Cursor = Cursors.Hand;
                } else {
                    if (Cursor != Cursors.Default)
                        Cursor = Cursors.Default;
                }
            } else {
                if (Cursor != Cursors.Hand)
                    Cursor = Cursors.Hand;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            if (ColorStyle == ColorStyles.Editor) {
                Point point = PointToClient(MousePosition);
                if (image_rect.Contains(point)) {
                    if (Cursor != Cursors.Hand)
                        Cursor = Cursors.Hand;
                } else {
                    if (Cursor != Cursors.Default)
                        Cursor = Cursors.Default;
                }
            } else {
                if (Cursor != Cursors.Hand)
                    Cursor = Cursors.Hand;
            }
        }

        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            Select();

            if (e.Button == MouseButtons.Left) {
                if (!displayStatus) {
                    tsdd.Show(PointToScreen(new Point(0, Height + 2)));
                    ColorPicker.InitializeColor();
                }
            }
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);

            UpdateLocationSize();
        }

        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) {
            base.SetBoundsCore(x, y, width, DefaultSize.Height, specified);
            Invalidate();
        }

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing) {
            if (disposing) {
                if (ColorPicker != null)
                    ColorPicker.Dispose();
            }
            base.Dispose(disposing);
        }

        #endregion

        #region 私有方法

        #region 颜色面板事件

        /// <summary>
        /// 颜色面板清除事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ColorPicker_ClearClick(object sender, EventArgs e) {
            SetLocalColorByColorPicker(ColorPicker.ColorValue);
            Select();
            tsdd.Close();
        }

        /// <summary>
        /// 颜色面板确定事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ColorPicker_ConfirmClick(object sender, EventArgs e) {
            SetLocalColorByColorPicker(ColorPicker.ColorValue);
            Select();
            tsdd.Close();
        }

        /// <summary>
        /// 颜色面板值更改事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ColorPicker_ValueChanged(object sender, EventArgs e) {
            SetLocalColorByColorPicker(ColorPicker.ColorValue);
            UpdateLocalColorUI();
        }

        /// <summary>
        /// 隐藏颜色面板弹层事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void tsdd_Closed(object sender, ToolStripDropDownClosedEventArgs e) {
            displayStatus = false;
            Invalidate();
        }

        #endregion

        #region 日期输入框 事件

        private void colorTextBox_LostFocus(object sender, EventArgs e) {
            Color? color = ColorPicker.ValidColor(colorTextBox.Text);
            if (color.HasValue) {
                ColorPicker.UpdateDateValueNotInvalidate(color.Value);
            } else {
                SetLocalColorByColorPicker(ColorPicker.ColorValue);
                UpdateLocalColorUI();
            }
        }

        private void colorTextBox_TextChanged(object sender, EventArgs e) {
            Color? color = ColorPicker.ValidColor(colorTextBox.Text);
            if (color.HasValue) {
                ColorPicker.UpdateDateValueNotInvalidate(color.Value);
            }
        }

        #endregion

        /// <summary>
        /// 更新颜色输入框Location、Size
        /// </summary>
        private void UpdateLocationSize() {
            colorTextBox.Height = DefaultSize.Height - 6;
            colorTextBox.Width = Width - image_width - image_padding * 2 - border * 2 - 2;
            colorTextBox.Location = ColorImageAlign == ColorImageAligns.Left ? new Point(image_width + image_padding * 2 + border * 2, 3) : new Point(border + 2, 3);

            if (ColorImageAlign == ColorImageAligns.Right) {
                image_rect = new Rectangle(ClientRectangle.Right - image_width - image_padding * 2, ClientRectangle.Y + (ClientRectangle.Height - image_height) / 2, image_width, image_height);
                color_rect = new Rectangle(ClientRectangle.X + border, ClientRectangle.Y, ClientRectangle.Width - image_width - image_padding * 2 - border * 2, ClientRectangle.Height);

            } else {
                image_rect = new Rectangle(ClientRectangle.X + image_padding + border, ClientRectangle.Y + (ClientRectangle.Height - image_height) / 2, image_width, image_height);
                color_rect = new Rectangle(ClientRectangle.X + image_width + image_padding * 2, ClientRectangle.Y, ClientRectangle.Width - image_width - image_padding * 2 - border * 2, ClientRectangle.Height);
            }
        }

        /// <summary>
        /// 更新颜色输入框功能类型
        /// </summary>
        private void UpdateColorStyle() {
            if (ColorStyle == ColorStyles.Editor) {
                colorTextBox.Enabled = true;
                colorTextBox.Visible = true;
            } else {
                colorTextBox.Enabled = false;
                colorTextBox.Visible = false;
            }

        }

        /// <summary>
        /// 设置控件颜色根据面板颜色
        /// </summary>
        /// <param name="color"></param>
        private void SetLocalColorByColorPicker(Color? color) {
            colorstr = string.Format("{0},{1},{2},{3}", color.Value.A, color.Value.R, color.Value.G, color.Value.B);
        }

        /// <summary>
        /// 更新颜色控件颜色UI
        /// </summary>
        private void UpdateLocalColorUI() {
            colorTextBox.Text = colorstr;

            Invalidate();
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 颜色图片位置
        /// </summary>
        [Description("颜色图片位置")]
        public enum ColorImageAligns {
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
        /// 颜色文本位置
        /// </summary>
        [Description("颜色文本位置")]
        public enum ColorTextAligns {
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
        /// 颜色输入框类型
        /// </summary>
        [Description("颜色输入框类型")]
        public enum ColorStyles {
            /// <summary>
            /// 可编辑
            /// </summary>
            Editor,
            /// <summary>
            /// 只能颜色面板选择
            /// </summary>
            ColorPanel
        }

        #endregion
    }

    /// <summary>
    /// 颜色面板美化控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("颜色面板美化控件")]
    [DefaultProperty("ColorValue")]
    [DefaultEvent("BottomBarConfirmClick")]
    [Designer(typeof(ColorPickerExtDesigner))]
    [TypeConverter(typeof(EmptyConverter))]
    public class ColorPickerExt : Control {
        #region 新增事件

        public delegate void ColorValueChangedEventHandler(object sender, ColorValueChangedEventArgs e);

        private event ColorValueChangedEventHandler colorValueChanged;
        /// <summary>
        /// 颜色值更改事件
        /// </summary>
        [Description("颜色值更改事件")]
        public event ColorValueChangedEventHandler ColorValueChanged {
            add { colorValueChanged += value; }
            remove { colorValueChanged -= value; }
        }

        public delegate void HtmlColorItemClickEventHandler(object sender, HtmlColorItemClickEventArgs e);

        private event HtmlColorItemClickEventHandler htmlColorItemClick;
        /// <summary>
        /// html颜色面板选项单击事件
        /// </summary>
        [Description("html颜色面板选项单击事件")]
        public event HtmlColorItemClickEventHandler HtmlColorItemClick {
            add { htmlColorItemClick += value; }
            remove { htmlColorItemClick -= value; }
        }

        public delegate void ColorItemClickEventHandler(object sender, ColorItemClickEventArgs e);

        private event ColorItemClickEventHandler themeColorItemClick;
        /// <summary>
        /// 主题颜色面板选项单击事件
        /// </summary>
        [Description("主题颜色面板选项单击事件")]
        public event ColorItemClickEventHandler ThemeColorItemClick {
            add { themeColorItemClick += value; }
            remove { themeColorItemClick -= value; }
        }

        private event ColorItemClickEventHandler standardColorItemClick;
        /// <summary>
        /// 标准颜色面板选项单击事件
        /// </summary>
        [Description("标准颜色面板选项单击事件")]
        public event ColorItemClickEventHandler StandardColorItemClick {
            add { standardColorItemClick += value; }
            remove { standardColorItemClick -= value; }
        }

        private event ColorItemClickEventHandler customColorItemClick;
        /// <summary>
        /// 自定义颜色面板选项单击事件
        /// </summary>
        [Description("自定义颜色面板选项单击事件")]
        public event ColorItemClickEventHandler CustomColorItemClick {
            add { customColorItemClick += value; }
            remove { customColorItemClick -= value; }
        }

        #region 底部选项

        public delegate void BottomBarIiemClickEventHandler(object sender, BottomBarIiemClickEventArgs e);

        private event BottomBarIiemClickEventHandler bottomBarCustomClick;
        /// <summary>
        ///自定义颜色单击事件
        /// </summary>
        [Description("自定义颜色单击事件")]
        public event BottomBarIiemClickEventHandler BottomBarCustomClick {
            add { bottomBarCustomClick += value; }
            remove { bottomBarCustomClick -= value; }
        }

        private event BottomBarIiemClickEventHandler bottomBarClearClick;
        /// <summary>
        ///清除单击事件
        /// </summary>
        [Description("清除单击事件")]
        public event BottomBarIiemClickEventHandler BottomBarClearClick {
            add { bottomBarClearClick += value; }
            remove { bottomBarClearClick -= value; }
        }

        private event BottomBarIiemClickEventHandler bottomBarConfirmClick;
        /// <summary>
        ///确认单击事件
        /// </summary>
        [Description("确认单击事件")]
        public event BottomBarIiemClickEventHandler BottomBarConfirmClick {
            add { bottomBarConfirmClick += value; }
            remove { bottomBarConfirmClick -= value; }
        }
        #endregion

        #endregion

        #region 停用事件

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
        public new event EventHandler DockChanged {
            add { base.DockChanged += value; }
            remove { base.DockChanged -= value; }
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

        private bool colorReadOnly = false;
        /// <summary>
        /// 颜色面板是否只读
        /// </summary>
        [DefaultValue(false)]
        [Description("颜色面板是否只读")]
        public bool ColorReadOnly {
            get { return colorReadOnly; }
            set {
                if (colorReadOnly == value)
                    return;
                colorReadOnly = value;
                Invalidate();
            }
        }

        private bool colorInput = true;
        /// <summary>
        /// 是否允许颜色输入框输入
        /// </summary>
        [DefaultValue(true)]
        [Description("是否允许颜色输入框输入")]
        public bool ColorInput {
            get { return colorInput; }
            set {
                if (colorInput == value)
                    return;
                colorInput = value;
                colorTextBox.Enabled = value;
            }
        }

        private colorTypes colorType = colorTypes.Default;
        /// <summary>
        /// 颜色面板选中类型
        /// </summary>
        [DefaultValue(colorTypes.Default)]
        [Description("颜色面板选中类型")]
        public colorTypes ColorType {
            get { return colorType; }
            set {
                if (colorType == value)
                    return;
                colorType = value;
                Invalidate();
            }
        }

        private Color topBarBtnForeColor = Color.FromArgb(158, 158, 158);
        /// <summary>
        /// 顶部按钮字体颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "158, 158, 158")]
        [Description("顶部按钮字体颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TopBarBtnForeColor {
            get { return topBarBtnForeColor; }
            set {
                if (topBarBtnForeColor == value)
                    return;
                topBarBtnForeColor = value;
                Invalidate();
            }
        }

        private Color topBarBtnForeSelectColor = Color.FromArgb(153, 204, 204);
        /// <summary>
        /// 顶部按钮字体颜色(选中)
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 204")]
        [Description("顶部按钮字体颜色(选中)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TopBarBtnForeSelectColor {
            get { return topBarBtnForeSelectColor; }
            set {
                if (topBarBtnForeSelectColor == value)
                    return;
                topBarBtnForeSelectColor = value;
                Invalidate();
            }
        }

        private Color themeTitleForeColor = Color.FromArgb(153, 204, 204);
        /// <summary>
        /// 主题颜色标题字体颜色
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 204")]
        [Description("主题颜色标题字体颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color ThemeTitleForeColor {
            get { return themeTitleForeColor; }
            set {
                if (themeTitleForeColor == value)
                    return;
                themeTitleForeColor = value;
                Invalidate();
            }
        }

        private Color standardTitleForeColor = Color.FromArgb(153, 204, 204);
        /// <summary>
        /// 标准颜色标题字体颜色
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 204")]
        [Description("标准颜色标题字体颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color StandardTitleForeColor {
            get { return standardTitleForeColor; }
            set {
                if (standardTitleForeColor == value)
                    return;
                standardTitleForeColor = value;
                Invalidate();
            }
        }

        private Color customTitleForeColor = Color.FromArgb(153, 204, 204);
        /// <summary>
        /// 自定义颜色标题字体颜色
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 204")]
        [Description("自定义颜色标题字体颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CustomTitleForeColor {
            get { return customTitleForeColor; }
            set {
                if (customTitleForeColor == value)
                    return;
                customTitleForeColor = value;
                Invalidate();
            }
        }

        private Color customSelectLineColor = Color.FromArgb(107, 142, 35);
        /// <summary>
        /// 自定义颜色选中颜色
        /// </summary>
        [DefaultValue(typeof(Color), "107, 142, 35")]
        [Description("自定义颜色选中颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CustomSelectLineColor {
            get { return customSelectLineColor; }
            set {
                if (customSelectLineColor == value)
                    return;
                customSelectLineColor = value;
                Invalidate();
            }
        }

        private Color currentTextForeColor = Color.FromArgb(105, 105, 105);
        /// <summary>
        /// 当前颜色字体颜色
        /// </summary>
        [DefaultValue(typeof(Color), "105, 105, 105")]
        [Description("当前颜色字体颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CurrentTextForeColor {
            get { return currentTextForeColor; }
            set {
                if (currentTextForeColor == value)
                    return;
                currentTextForeColor = value;
                Invalidate();
            }
        }

        #region 底部按钮
        private Color bottomBarBtnBackColor = Color.FromArgb(153, 204, 204);
        /// <summary>
        /// 底部按钮背景颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 204")]
        [Description("底部按钮背景颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnBackColor {
            get { return bottomBarBtnBackColor; }
            set {
                if (bottomBarBtnBackColor == value)
                    return;
                bottomBarBtnBackColor = value;
                Invalidate();
            }
        }

        private Color bottomBarBtnForeColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 底部按钮字体颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "255,255,255")]
        [Description("底部按钮字体颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnForeColor {
            get { return bottomBarBtnForeColor; }
            set {
                if (bottomBarBtnForeColor == value)
                    return;
                bottomBarBtnForeColor = value;
                Invalidate();
            }
        }

        private Color bottomBarBtnBackDisabledColor = Color.FromArgb(170, 192, 192, 192);
        /// <summary>
        /// 底部按钮背景颜色(禁用)
        /// </summary>
        [DefaultValue(typeof(Color), "170, 192, 192, 192")]
        [Description("底部按钮背景颜色(禁用)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnBackDisabledColor {
            get { return bottomBarBtnBackDisabledColor; }
            set {
                if (bottomBarBtnBackDisabledColor == value)
                    return;
                bottomBarBtnBackDisabledColor = value;
                Invalidate();
            }
        }

        private Color bottomBarBtnForeDisabledColor = Color.FromArgb(170, 255, 255, 255);
        /// <summary>
        /// 底部按钮字体颜色(禁用)
        /// </summary>
        [DefaultValue(typeof(Color), "170, 255, 255, 255")]
        [Description("底部按钮字体颜色(禁用)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnForeDisabledColor {
            get { return bottomBarBtnForeDisabledColor; }
            set {
                if (bottomBarBtnForeDisabledColor == value)
                    return;
                bottomBarBtnForeDisabledColor = value;
                Invalidate();
            }
        }

        private Color bottomBarBtnBackEnterColor = Color.FromArgb(200, 153, 204, 204);
        /// <summary>
        /// 底部按钮背景颜色(鼠标进入)
        /// </summary>
        [DefaultValue(typeof(Color), "200, 153, 204, 204")]
        [Description("底部按钮背景颜色(鼠标进入)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnBackEnterColor {
            get { return bottomBarBtnBackEnterColor; }
            set {
                if (bottomBarBtnBackEnterColor == value)
                    return;
                bottomBarBtnBackEnterColor = value;
                Invalidate();
            }
        }

        private Color bottomBarBtnForeEnterColor = Color.FromArgb(200, 255, 255, 255);
        /// <summary>
        /// 底部按钮字体颜色(鼠标进入)
        /// </summary>
        [DefaultValue(typeof(Color), "200,255,255,255")]
        [Description("底部按钮字体颜色(鼠标进入)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnForeEnterColor {
            get { return bottomBarBtnForeEnterColor; }
            set {
                if (bottomBarBtnForeEnterColor == value)
                    return;
                bottomBarBtnForeEnterColor = value;
                Invalidate();
            }
        }

        #endregion

        private Color colorValue = Color.Empty;
        /// <summary>
        /// 颜色
        /// </summary>
        [DefaultValue(typeof(Color), "Empty")]
        [Description("颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color ColorValue {
            get { return colorValue; }
            set {
                if (colorValue == value)
                    return;

                ColorValueChangedEventArgs arg = new ColorValueChangedEventArgs() { OldColorValue = colorValue, NewColorValue = value };

                colorValue = value;

                OnColorValueChanged(arg);
            }
        }

        #endregion

        #region  重写属性

        protected new bool Enabled {
            get {
                return base.Enabled;
            }
            set {
                base.Enabled = value;
                Invalidate();
            }
        }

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

        [DefaultValue(typeof(Color), "255, 255, 255")]
        public override Color BackColor {
            get {
                return base.BackColor;
            }
            set {
                base.BackColor = value;
            }
        }

        /// <summary>
        /// 控件默认内边距
        /// </summary>
        [DefaultValue(typeof(Padding), "5,5,5,5")]
        [Description("控件默认内边距")]
        protected override Padding DefaultPadding {
            get {
                return new Padding(5, 5, 5, 5);
            }
        }

        /// <summary>
        /// 控件默认大小
        /// </summary>
        [DefaultValue(typeof(Size), "465, 285")]
        [Description("控件默认大小")]
        protected override Size DefaultSize {
            get {
                return new Size(465, 330);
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

        [DefaultValue(DockStyle.None)]
        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public override DockStyle Dock {
            get {
                return DockStyle.None;
            }
            set {
                base.Dock = DockStyle.None;
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public override Size MinimumSize {
            get {
                return base.MinimumSize;
            }
            set {
                base.MinimumSize = value;
            }
        }

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public override Size MaximumSize {
            get {
                return base.MaximumSize;
            }
            set {
                base.MaximumSize = value;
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
        /// 背景图
        /// </summary>
        private static Image back_image = Resources.squaresback;
        /// <summary>
        /// 滑块背景颜色
        /// </summary>
        private Color border_slide_back_color;
        /// <summary>
        /// 渐变框当前颜色
        /// </summary>
        private Color gradual_color;
        /// <summary>
        /// 原始颜色
        /// </summary>
        private Color defaultColorValue = Color.Empty;
        /// <summary>
        /// 当前颜色
        /// </summary>
        private Color currentValue = Color.Empty;
        /// <summary>
        /// 渐变框图片
        /// </summary>
        private Bitmap gradual_bmp;
        /// <summary>
        /// 渐变栏图片
        /// </summary>
        private Bitmap gradual_bar_bmp;
        /// <summary>
        /// 当前鼠标状态
        /// </summary>
        private ColorMoveStatuss colorMoveStatus = ColorMoveStatuss.Normal;
        /// <summary>
        /// 开始颜色对象
        /// </summary>
        private ColorClass ColorObject;
        /// <summary>
        /// 自定义标题颜色选中行号
        /// </summary>
        private int custom_select_row_index = 0;
        /// <summary>
        /// 自定义标题颜色选中列号
        /// </summary>
        private int custom_select_cel_index = 0;

        private static readonly StringFormat text_left_sf = new StringFormat() { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoClip };
        private static readonly StringFormat text_center_sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoClip };
        private static readonly StringFormat text_right_sf = new StringFormat() { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoClip };

        private int colorTextWidth = 100;

        private ColorTextBox colorTextBox = new ColorTextBox();

        /// <summary>
        /// 画笔管理
        /// </summary>
        private SolidBrushManage SolidBrushManageObject;

        #endregion

        public ColorPickerExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.ContainerControl, true);

            BackColor = Color.FromArgb(255, 255, 255);
            border_slide_back_color = Color.FromArgb(200, 255, 255, 255);

            ColorObject = new ColorClass(this);
            InitializeControlRectangle();

            SolidBrushManageObject = new SolidBrushManage(this);

            gradual_bmp = new Bitmap(ColorObject.GradualRect.Width, ColorObject.GradualRect.Height);
            gradual_bar_bmp = new Bitmap(ColorObject.GradualBarRect.Width, ColorObject.GradualBarRect.Height);

            Update_GradualBar_Image();

            colorTextBox.TextAlign = HorizontalAlignment.Left;
            colorTextBox.LostFocus += new EventHandler(colorTextBox_LostFocus);
            colorTextBox.TextChanged += new EventHandler(colorTextBox_TextChanged);
            Controls.Add(colorTextBox);
            UpdateLocationSize();

            InitializeColor();
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            #region 背景
            SolidBrushManageObject.common_sb.Color = BackColor;
            g.FillRectangle(SolidBrushManageObject.common_sb, g.ClipBounds);
            #endregion

            #region 顶部按钮
            Color top_defaultcolorbtn_fore_color = ColorType == colorTypes.Default ? TopBarBtnForeSelectColor : TopBarBtnForeColor;
            SolidBrushManageObject.common_sb.Color = top_defaultcolorbtn_fore_color;
            g.DrawString(ColorObject.DefaultColorBtn.Text, SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.DefaultColorBtn.Rect, text_center_sf);
            if (ColorType == colorTypes.Default) {
                g.DrawLines(SolidBrushManageObject.border_pen, new Point[] {
                new Point(ColorObject.ColorRect.X, ColorObject.DefaultColorBtn.Rect.Bottom),
                new Point(ColorObject.DefaultColorBtn.Rect.Left, ColorObject.DefaultColorBtn.Rect.Bottom),
                new Point(ColorObject.DefaultColorBtn.Rect.Left, ColorObject.DefaultColorBtn.Rect.Top),
                new Point(ColorObject.DefaultColorBtn.Rect.Right, ColorObject.DefaultColorBtn.Rect.Top),
                new Point(ColorObject.DefaultColorBtn.Rect.Right, ColorObject.DefaultColorBtn.Rect.Bottom),
                new Point(ColorObject.ColorRect.Right, ColorObject.DefaultColorBtn.Rect.Bottom)});
            }

            Color top_htmlcolorbtn_fore_color = ColorType == colorTypes.Html ? TopBarBtnForeSelectColor : TopBarBtnForeColor;
            SolidBrushManageObject.common_sb.Color = top_htmlcolorbtn_fore_color;
            g.DrawString(ColorObject.HtmlColorBtn.Text, SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.HtmlColorBtn.Rect, text_center_sf);
            if (ColorType == colorTypes.Html) {
                g.DrawLines(SolidBrushManageObject.border_pen, new Point[] {
                new Point(ColorObject.ColorRect.X, ColorObject.HtmlColorBtn.Rect.Bottom),
                new Point(ColorObject.HtmlColorBtn.Rect.Left, ColorObject.HtmlColorBtn.Rect.Bottom),
                new Point(ColorObject.HtmlColorBtn.Rect.Left, ColorObject.HtmlColorBtn.Rect.Top),
                new Point(ColorObject.HtmlColorBtn.Rect.Right, ColorObject.HtmlColorBtn.Rect.Top),
                new Point(ColorObject.HtmlColorBtn.Rect.Right, ColorObject.HtmlColorBtn.Rect.Bottom),
                new Point(ColorObject.ColorRect.Right, ColorObject.HtmlColorBtn.Rect.Bottom)});
            }
            #endregion

            #region 颜色面板
            if (ColorType == colorTypes.Default) {
                #region 主题颜色
                SolidBrushManageObject.common_sb.Color = ThemeTitleForeColor;
                g.DrawString("主题颜色", SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.ThemeTitleRect, text_left_sf);
                ColorItemClass theme_colors_item_enter = null;
                for (int i = 0; i < ColorObject.ThemeColorsItem.GetLength(0); i++) {
                    for (int j = 0; j < ColorObject.ThemeColorsItem.GetLength(1); j++) {
                        SolidBrushManageObject.common_sb.Color = ColorManage.ThemeColors[i, j];
                        g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.ThemeColorsItem[i, j].Rect);
                        if (ColorObject.ThemeColorsItem[i, j].MoveStatus == ColorItemMoveStatuss.Enter) {
                            theme_colors_item_enter = ColorObject.ThemeColorsItem[i, j];
                        }
                    }
                }
                if (theme_colors_item_enter != null) {
                    Rectangle rect = new Rectangle(theme_colors_item_enter.Rect.X - 1, theme_colors_item_enter.Rect.Y - 1, theme_colors_item_enter.Rect.Width + 1, theme_colors_item_enter.Rect.Height + 1);
                    g.DrawRectangle(SolidBrushManageObject.border_ts_pen, rect);
                }
                #endregion

                #region 标准颜色
                SolidBrushManageObject.common_sb.Color = StandardTitleForeColor;
                g.DrawString("标准颜色", SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.StandardTitleRect, text_left_sf);
                for (int i = 0; i < ColorObject.StandardColorsItem.GetLength(0); i++) {
                    for (int j = 0; j < ColorObject.StandardColorsItem.GetLength(1); j++) {
                        SolidBrushManageObject.common_sb.Color = ColorManage.StandardColors[i, j];
                        g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.StandardColorsItem[i, j].Rect);
                        if (ColorObject.StandardColorsItem[i, j].MoveStatus == ColorItemMoveStatuss.Enter) {
                            Rectangle rect = new Rectangle(ColorObject.StandardColorsItem[i, j].Rect.X - 1, ColorObject.StandardColorsItem[i, j].Rect.Y - 1, ColorObject.StandardColorsItem[i, j].Rect.Width + 1, ColorObject.StandardColorsItem[i, j].Rect.Height + 1);
                            g.DrawRectangle(SolidBrushManageObject.border_ts_pen, rect);
                        }
                    }
                }
                #endregion
            } else if (ColorType == colorTypes.Html) {
                #region html颜色
                for (int i = 0; i < ColorObject.HtmlColorsItem.Count; i++) {
                    for (int j = 0; j < ColorObject.HtmlColorsItem[i].ColorsRects.Count; j++) {
                        SolidBrushManageObject.common_sb.Color = ColorManage.HtmlColors[i].Colors[j];
                        g.FillPolygon(SolidBrushManageObject.common_sb, ColorObject.HtmlColorsItem[i].ColorsRects[j].pointfs);
                    }
                }
                #endregion
            }
            #endregion

            #region 自定义颜色
            SolidBrushManageObject.common_sb.Color = CustomTitleForeColor;
            g.DrawString("自定义颜色", SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.CustomTitleRect, text_left_sf);
            for (int i = 0; i < ColorObject.CustomColorsItem.GetLength(0); i++) {
                for (int j = 0; j < ColorObject.CustomColorsItem.GetLength(1); j++) {
                    //背景
                    g.DrawImage(back_image, ColorObject.CustomColorsItem[i, j].Rect, 0, 0, ColorObject.CustomColorsItem[i, j].Rect.Width, ColorObject.CustomColorsItem[i, j].Rect.Height, GraphicsUnit.Pixel, SolidBrushManageObject.back_image_ia);

                    SolidBrushManageObject.common_sb.Color = ColorManage.CustomColors[i, j];
                    g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.CustomColorsItem[i, j].Rect);

                    Rectangle rect = new Rectangle(ColorObject.CustomColorsItem[i, j].Rect.X, ColorObject.CustomColorsItem[i, j].Rect.Y, ColorObject.CustomColorsItem[i, j].Rect.Width - 1, ColorObject.CustomColorsItem[i, j].Rect.Height - 1);
                    g.DrawRectangle(ColorObject.CustomColorsItem[i, j].MoveStatus == ColorItemMoveStatuss.Enter ? SolidBrushManageObject.border_ts_pen : SolidBrushManageObject.border_pen, rect);

                    if (custom_select_row_index == i && custom_select_cel_index == j) {
                        SolidBrushManageObject.common_pen.Color = CustomSelectLineColor;
                        float w = SolidBrushManageObject.common_pen.Width;
                        SolidBrushManageObject.common_pen.Width = 2;
                        g.DrawLine(SolidBrushManageObject.common_pen, new Point(ColorObject.CustomColorsItem[i, j].Rect.Left, ColorObject.CustomColorsItem[i, j].Rect.Bottom + 3), new Point(ColorObject.CustomColorsItem[i, j].Rect.Right, ColorObject.CustomColorsItem[i, j].Rect.Bottom + 3));
                        SolidBrushManageObject.common_pen.Width = w;
                    }
                }
            }
            #endregion

            #region Gradual
            Rectangle gradual_border_rect = new Rectangle(ColorObject.GradualRect.X - 1, ColorObject.GradualRect.Y - 1, ColorObject.GradualRect.Width + 1, ColorObject.GradualRect.Height + 1);
            g.DrawRectangle(SolidBrushManageObject.border_pen, gradual_border_rect);

            g.DrawImage(gradual_bmp, ColorObject.GradualRect);

            if (ColorObject.GradualSelectPoint != Point.Empty) {
                Rectangle point_rect_in = new Rectangle(ColorObject.GradualRect.X + ColorObject.GradualSelectPoint.X - 2, ColorObject.GradualRect.Y + ColorObject.GradualSelectPoint.Y - 2, 4, 4);
                Rectangle point_rect_out = new Rectangle(ColorObject.GradualRect.X + ColorObject.GradualSelectPoint.X - 3, ColorObject.GradualRect.Y + ColorObject.GradualSelectPoint.Y - 3, 6, 6);
                SolidBrushManageObject.common_pen.Color = Color.Black;
                g.DrawEllipse(SolidBrushManageObject.common_pen, point_rect_in);
                SolidBrushManageObject.common_pen.Color = Color.White;
                g.DrawEllipse(SolidBrushManageObject.common_pen, point_rect_out);
            }
            #endregion

            #region GradualBar
            g.DrawImage(gradual_bar_bmp, ColorObject.GradualBarRect);
            g.DrawRectangle(SolidBrushManageObject.border_pen, ColorObject.GradualBarRect);
            SolidBrushManageObject.common_sb.Color = border_slide_back_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.GradualBarSlideRect);
            g.DrawRectangle(SolidBrushManageObject.border_slide_pen, ColorObject.GradualBarSlideRect);
            #endregion

            #region A
            //背景
            g.DrawImage(back_image, ColorObject.CurrentValue_A_Rect, 0, 0, ColorObject.CurrentValue_A_Rect.Width, ColorObject.CurrentValue_A_Rect.Height, GraphicsUnit.Pixel, SolidBrushManageObject.back_image_ia);
            //渐变      
            SolidBrushManageObject.argb_lgb.LinearColors = new Color[] { Color.Transparent, Color.FromArgb(byte.MaxValue, currentValue) };
            g.FillRectangle(SolidBrushManageObject.argb_lgb, ColorObject.CurrentValue_A_Rect);
            //边框  
            g.DrawRectangle(SolidBrushManageObject.border_pen, ColorObject.CurrentValue_A_Rect);
            //滑块背景
            SolidBrushManageObject.common_sb.Color = border_slide_back_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.CurrentValue_A_SlideRect);
            //滑块边框
            g.DrawRectangle(SolidBrushManageObject.border_slide_pen, ColorObject.CurrentValue_A_SlideRect);
            //文本     
            SolidBrushManageObject.common_sb.Color = CurrentTextForeColor;
            Rectangle a_rect = new Rectangle(ColorObject.CurrentValue_A_Rect.Right, ColorObject.CurrentValue_A_Rect.Y, 20, ColorObject.CurrentValue_A_Rect.Height);
            g.DrawString("A", SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, a_rect, text_right_sf);
            #endregion

            #region R
            //背景
            g.DrawImage(back_image, ColorObject.CurrentValue_R_Rect, 0, 0, ColorObject.CurrentValue_R_Rect.Width, ColorObject.CurrentValue_R_Rect.Height, GraphicsUnit.Pixel, SolidBrushManageObject.back_image_ia);
            //渐变      
            SolidBrushManageObject.argb_lgb.LinearColors = new Color[] { Color.Transparent, Color.Red };
            g.FillRectangle(SolidBrushManageObject.argb_lgb, ColorObject.CurrentValue_R_Rect);
            g.DrawRectangle(SolidBrushManageObject.border_pen, ColorObject.CurrentValue_R_Rect);
            //边框  
            SolidBrushManageObject.common_sb.Color = border_slide_back_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.CurrentValue_R_SlideRect);
            //滑块边框
            g.DrawRectangle(SolidBrushManageObject.border_slide_pen, ColorObject.CurrentValue_R_SlideRect);
            //文本     
            SolidBrushManageObject.common_sb.Color = CurrentTextForeColor;
            Rectangle r_rect = new Rectangle(ColorObject.CurrentValue_R_Rect.Right, ColorObject.CurrentValue_R_Rect.Y, 20, ColorObject.CurrentValue_R_Rect.Height);
            g.DrawString("R", SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, r_rect, text_right_sf);
            #endregion

            #region G
            //背景
            g.DrawImage(back_image, ColorObject.CurrentValue_G_Rect, 0, 0, ColorObject.CurrentValue_G_Rect.Width, ColorObject.CurrentValue_G_Rect.Height, GraphicsUnit.Pixel, SolidBrushManageObject.back_image_ia);
            //渐变      
            SolidBrushManageObject.argb_lgb.LinearColors = new Color[] { Color.Transparent, Color.Green };
            g.FillRectangle(SolidBrushManageObject.argb_lgb, ColorObject.CurrentValue_G_Rect);
            g.DrawRectangle(SolidBrushManageObject.border_pen, ColorObject.CurrentValue_G_Rect);
            //边框  
            SolidBrushManageObject.common_sb.Color = border_slide_back_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.CurrentValue_G_SlideRect);
            //滑块边框
            g.DrawRectangle(SolidBrushManageObject.border_slide_pen, ColorObject.CurrentValue_G_SlideRect);
            //文本     
            SolidBrushManageObject.common_sb.Color = CurrentTextForeColor;
            Rectangle g_rect = new Rectangle(ColorObject.CurrentValue_G_Rect.Right, ColorObject.CurrentValue_G_Rect.Y, 20, ColorObject.CurrentValue_G_Rect.Height);
            g.DrawString("G", SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, g_rect, text_right_sf);
            #endregion

            #region B
            //背景
            g.DrawImage(back_image, ColorObject.CurrentValue_B_Rect, 0, 0, ColorObject.CurrentValue_B_Rect.Width, ColorObject.CurrentValue_B_Rect.Height, GraphicsUnit.Pixel, SolidBrushManageObject.back_image_ia);
            //渐变      
            SolidBrushManageObject.argb_lgb.LinearColors = new Color[] { Color.Transparent, Color.Blue };
            g.FillRectangle(SolidBrushManageObject.argb_lgb, ColorObject.CurrentValue_B_Rect);
            g.DrawRectangle(SolidBrushManageObject.border_pen, ColorObject.CurrentValue_B_Rect);
            //边框  
            SolidBrushManageObject.common_sb.Color = border_slide_back_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.CurrentValue_B_SlideRect);
            //滑块边框
            g.DrawRectangle(SolidBrushManageObject.border_slide_pen, ColorObject.CurrentValue_B_SlideRect);
            //文本     
            SolidBrushManageObject.common_sb.Color = CurrentTextForeColor;
            Rectangle b_rect = new Rectangle(ColorObject.CurrentValue_B_Rect.Right, ColorObject.CurrentValue_B_Rect.Y, 20, ColorObject.CurrentValue_B_Rect.Height);
            g.DrawString("B", SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, b_rect, text_right_sf);
            #endregion

            #region 当前颜色值
            SolidBrushManageObject.common_sb.Color = CurrentTextForeColor;
            string newcolor_str = "当前颜色:";
            g.DrawString(newcolor_str, SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.CurrentColorTextRect, text_left_sf);
            Pen colortext_border_pen = new Pen(Color.FromArgb(192, 192, 192), 1);
            g.DrawRectangle(colortext_border_pen, new Rectangle(colorTextBox.Location.X - 3, colorTextBox.Location.Y - 4, colorTextBox.Size.Width + 4, colorTextBox.Height + 5));
            colortext_border_pen.Dispose();

            g.DrawImage(back_image, ColorObject.CurrentColorRect, 0, 0, ColorObject.CurrentColorRect.Width, ColorObject.CurrentColorRect.Height, GraphicsUnit.Pixel, SolidBrushManageObject.back_image_ia);
            if (currentValue != Color.Empty) {
                SolidBrushManageObject.common_sb.Color = Color.FromArgb(byte.MaxValue, currentValue);
                g.FillRectangle(SolidBrushManageObject.common_sb, new Rectangle(ColorObject.CurrentColorRect.X, ColorObject.CurrentColorRect.Y, ColorObject.CurrentColorRect.Width / 2, ColorObject.CurrentColorRect.Height));
                SolidBrushManageObject.common_sb.Color = currentValue;
                g.FillRectangle(SolidBrushManageObject.common_sb, new Rectangle(ColorObject.CurrentColorRect.X + ColorObject.CurrentColorRect.Width / 2, ColorObject.CurrentColorRect.Y, ColorObject.CurrentColorRect.Width / 2, ColorObject.CurrentColorRect.Height));
            }

            g.DrawRectangle(SolidBrushManageObject.border_pen, ColorObject.CurrentColorRect);
            g.DrawLine(SolidBrushManageObject.border_pen, new Point(ColorObject.CurrentColorRect.X + ColorObject.CurrentColorRect.Width / 2, ColorObject.CurrentColorRect.Y), new Point(ColorObject.CurrentColorRect.X + ColorObject.CurrentColorRect.Width / 2, ColorObject.CurrentColorRect.Bottom));
            #endregion

            #region 原始颜色值
            SolidBrushManageObject.common_sb.Color = CurrentTextForeColor;
            string oldcolor_str = ColorValue == Color.Empty ? "原始颜色:" : string.Format("原始颜色: {0},{1},{2},{3}", ColorValue.A, ColorValue.R, ColorValue.G, ColorValue.B);
            g.DrawString(oldcolor_str, SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.OriginalColorTextRect, text_left_sf);

            g.DrawImage(back_image, ColorObject.OriginalColorRect, 0, 0, ColorObject.OriginalColorRect.Width, ColorObject.OriginalColorRect.Height, GraphicsUnit.Pixel, SolidBrushManageObject.back_image_ia);

            if (ColorValue != Color.Empty) {
                SolidBrushManageObject.common_sb.Color = Color.FromArgb(byte.MaxValue, ColorValue);
                g.FillRectangle(SolidBrushManageObject.common_sb, new Rectangle(ColorObject.OriginalColorRect.X, ColorObject.OriginalColorRect.Y, ColorObject.OriginalColorRect.Width / 2, ColorObject.OriginalColorRect.Height));
                SolidBrushManageObject.common_sb.Color = ColorValue;
                g.FillRectangle(SolidBrushManageObject.common_sb, new Rectangle(ColorObject.OriginalColorRect.X + ColorObject.OriginalColorRect.Width / 2, ColorObject.OriginalColorRect.Y, ColorObject.OriginalColorRect.Width / 2, ColorObject.OriginalColorRect.Height));
            }

            g.DrawRectangle(SolidBrushManageObject.border_pen, ColorObject.OriginalColorRect);
            g.DrawLine(SolidBrushManageObject.border_pen, new Point(ColorObject.OriginalColorRect.X + ColorObject.OriginalColorRect.Width / 2, ColorObject.OriginalColorRect.Y), new Point(ColorObject.OriginalColorRect.X + ColorObject.OriginalColorRect.Width / 2, ColorObject.OriginalColorRect.Bottom));
            #endregion

            #region 底部按钮
            Color bottom_custom_back_color = ColorReadOnly || !Enabled ? BottomBarBtnBackDisabledColor : ColorObject.CustomBtn.MoveStatus == ColorItemMoveStatuss.Enter ? BottomBarBtnBackEnterColor : BottomBarBtnBackColor;
            Color bottom_custom_fore_color = ColorReadOnly || !Enabled ? BottomBarBtnForeDisabledColor : ColorObject.CustomBtn.MoveStatus == ColorItemMoveStatuss.Enter ? BottomBarBtnForeEnterColor : BottomBarBtnForeColor;
            SolidBrushManageObject.common_sb.Color = bottom_custom_back_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.CustomBtn.Rect);
            SolidBrushManageObject.common_sb.Color = bottom_custom_fore_color;
            g.DrawString(ColorObject.CustomBtn.Text, SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.CustomBtn.Rect, text_center_sf);

            Color bottom_clear_back_color = ColorReadOnly || !Enabled ? BottomBarBtnBackDisabledColor : ColorObject.ClearBtn.MoveStatus == ColorItemMoveStatuss.Enter ? BottomBarBtnBackEnterColor : BottomBarBtnBackColor;
            Color bottom_clear_fore_color = ColorReadOnly || !Enabled ? BottomBarBtnForeDisabledColor : ColorObject.ClearBtn.MoveStatus == ColorItemMoveStatuss.Enter ? BottomBarBtnForeEnterColor : BottomBarBtnForeColor;
            SolidBrushManageObject.common_sb.Color = bottom_clear_back_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.ClearBtn.Rect);
            SolidBrushManageObject.common_sb.Color = bottom_clear_fore_color;
            g.DrawString(ColorObject.ClearBtn.Text, SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.ClearBtn.Rect, text_center_sf);

            Color bottom_confirm_back_color = ColorReadOnly || !Enabled ? BottomBarBtnBackDisabledColor : ColorObject.ConfirmBtn.MoveStatus == ColorItemMoveStatuss.Enter ? BottomBarBtnBackEnterColor : BottomBarBtnBackColor;
            Color bottom_confirm_fore_color = ColorReadOnly || !Enabled ? BottomBarBtnForeDisabledColor : ColorObject.ConfirmBtn.MoveStatus == ColorItemMoveStatuss.Enter ? BottomBarBtnForeEnterColor : BottomBarBtnForeColor;
            SolidBrushManageObject.common_sb.Color = bottom_confirm_back_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, ColorObject.ConfirmBtn.Rect);
            SolidBrushManageObject.common_sb.Color = bottom_confirm_fore_color;
            g.DrawString(ColorObject.ConfirmBtn.Text, SolidBrushManageObject.text_font, SolidBrushManageObject.common_sb, ColorObject.ConfirmBtn.Rect, text_center_sf);
            #endregion

        }

        protected override void OnLostFocus(EventArgs e) {
            base.OnLostFocus(e);

            if (DesignMode)
                return;

            if (SolidBrushManageObject != null)
                SolidBrushManageObject.ReleaseSolidBrushs();
        }

        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);

            if (DesignMode)
                return;

            if (ColorReadOnly)
                return;

            if (e.Button == MouseButtons.Left) {
                Focus();

                Point point = PointToClient(MousePosition);

                #region 顶部按钮
                if (ColorObject.DefaultColorBtn.Rect.Contains(point) && ColorType != colorTypes.Default) {
                    ColorType = colorTypes.Default;
                    Invalidate();
                } else if (ColorObject.HtmlColorBtn.Rect.Contains(point) && ColorType != colorTypes.Html) {
                    ColorType = colorTypes.Html;
                    Invalidate();
                }
                #endregion
                #region Theme
                if (colorMoveStatus == ColorMoveStatuss.ThemeDown) {
                    if (ColorObject.ThemeRect.Contains(point)) {
                        for (int i = 0; i < ColorObject.ThemeColorsItem.GetLength(0); i++) {
                            for (int j = 0; j < ColorObject.ThemeColorsItem.GetLength(1); j++) {
                                if (ColorObject.ThemeColorsItem[i, j].Rect.Contains(point)) {
                                    if (ColorObject.CurrentValue_A_SlideValue == 0) {
                                        ColorObject.CurrentValue_A_SlideValue = 255;
                                        Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
                                    }

                                    currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, ColorManage.ThemeColors[ColorObject.ThemeColorsItem[i, j].ColorRowIndex, ColorObject.ThemeColorsItem[i, j].ColorColIndex]);
                                    ColorObject.CurrentValue_R_SlideValue = currentValue.R;
                                    ColorObject.CurrentValue_G_SlideValue = currentValue.G;
                                    ColorObject.CurrentValue_B_SlideValue = currentValue.B;
                                    Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                                    Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                                    Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

                                    UpdateColorText();

                                    gradual_color = ColorManage.ThemeColors[ColorObject.ThemeColorsItem[i, j].ColorRowIndex, ColorObject.ThemeColorsItem[i, j].ColorColIndex];
                                    ColorObject.GradualSelectPoint = Point.Empty;
                                    Update_Gradual_Image();

                                    OnThemeColorItemClick(new ColorItemClickEventArgs() { Item = ColorObject.ThemeColorsItem[i, j] });

                                    Invalidate();
                                }
                            }
                        }
                    }
                }
                #endregion
                #region Standard
                if (colorMoveStatus == ColorMoveStatuss.StandardDown) {
                    if (ColorObject.StandardRect.Contains(point)) {
                        for (int i = 0; i < ColorObject.StandardColorsItem.GetLength(0); i++) {
                            for (int j = 0; j < ColorObject.StandardColorsItem.GetLength(1); j++) {
                                if (ColorObject.StandardColorsItem[i, j].Rect.Contains(point)) {
                                    if (ColorObject.CurrentValue_A_SlideValue == 0) {
                                        ColorObject.CurrentValue_A_SlideValue = 255;
                                        Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
                                    }

                                    currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, ColorManage.StandardColors[ColorObject.StandardColorsItem[i, j].ColorRowIndex, ColorObject.StandardColorsItem[i, j].ColorColIndex]);
                                    ColorObject.CurrentValue_R_SlideValue = currentValue.R;
                                    ColorObject.CurrentValue_G_SlideValue = currentValue.G;
                                    ColorObject.CurrentValue_B_SlideValue = currentValue.B;
                                    Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                                    Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                                    Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

                                    UpdateColorText();

                                    gradual_color = ColorManage.StandardColors[ColorObject.StandardColorsItem[i, j].ColorRowIndex, ColorObject.StandardColorsItem[i, j].ColorColIndex];
                                    ColorObject.GradualSelectPoint = Point.Empty;
                                    Update_Gradual_Image();

                                    OnStandardColorItemClick(new ColorItemClickEventArgs() { Item = ColorObject.StandardColorsItem[i, j] });

                                    Invalidate();
                                }
                            }
                        }
                    }
                }
                #endregion
                #region html
                if (colorMoveStatus == ColorMoveStatuss.HtmlDown) {
                    GraphicsPath html_gp = new GraphicsPath();
                    Region html_r = new Region();
                    for (int i = 0; i < ColorObject.HtmlColorsItem.Count; i++) {
                        for (int j = 0; j < ColorObject.HtmlColorsItem[i].ColorsRects.Count; j++) {
                            bool isselect = false;
                            html_gp.Reset();
                            html_gp.AddPolygon(ColorObject.HtmlColorsItem[i].ColorsRects[j].pointfs);
                            html_r.MakeEmpty();
                            html_r.Union(html_gp);
                            if (html_r.IsVisible(point)) {
                                if (ColorObject.CurrentValue_A_SlideValue == 0) {
                                    ColorObject.CurrentValue_A_SlideValue = 255;
                                    Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
                                }

                                currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, ColorManage.HtmlColors[i].Colors[j]);
                                ColorObject.CurrentValue_R_SlideValue = currentValue.R;
                                ColorObject.CurrentValue_G_SlideValue = currentValue.G;
                                ColorObject.CurrentValue_B_SlideValue = currentValue.B;
                                Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                                Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                                Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

                                UpdateColorText();

                                gradual_color = ColorManage.HtmlColors[i].Colors[j];
                                ColorObject.GradualSelectPoint = Point.Empty;
                                Update_Gradual_Image();

                                OnHtmlColorItemClick(new HtmlColorItemClickEventArgs() { Item = ColorObject.HtmlColorsItem[i].ColorsRects[j] });

                                Invalidate();
                                isselect = true;
                                break;
                            }
                            if (isselect) {
                                break;
                            }
                        }
                    }
                    html_gp.Dispose();
                    html_r.Dispose();
                }
                #endregion
                #region Custom
                if (colorMoveStatus == ColorMoveStatuss.CustomDown) {
                    if (ColorObject.CustomRect.Contains(point)) {
                        for (int i = 0; i < ColorObject.CustomColorsItem.GetLength(0); i++) {
                            for (int j = 0; j < ColorObject.CustomColorsItem.GetLength(1); j++) {
                                if (ColorObject.CustomColorsItem[i, j].Rect.Contains(point)) {
                                    custom_select_row_index = i;
                                    custom_select_cel_index = j;

                                    if (ColorObject.CurrentValue_A_SlideValue == 0) {
                                        ColorObject.CurrentValue_A_SlideValue = 255;
                                        Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
                                    }

                                    currentValue = ColorManage.CustomColors[ColorObject.CustomColorsItem[i, j].ColorRowIndex, ColorObject.CustomColorsItem[i, j].ColorColIndex];
                                    ColorObject.CurrentValue_A_SlideValue = currentValue.A;
                                    ColorObject.CurrentValue_R_SlideValue = currentValue.R;
                                    ColorObject.CurrentValue_G_SlideValue = currentValue.G;
                                    ColorObject.CurrentValue_B_SlideValue = currentValue.B;
                                    Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
                                    Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                                    Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                                    Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

                                    UpdateColorText();

                                    gradual_color = ColorManage.CustomColors[ColorObject.CustomColorsItem[i, j].ColorRowIndex, ColorObject.CustomColorsItem[i, j].ColorColIndex];
                                    ColorObject.GradualSelectPoint = Point.Empty;
                                    Update_Gradual_Image();

                                    OnCustomColorItemClick(new ColorItemClickEventArgs() { Item = ColorObject.CustomColorsItem[i, j] });

                                    Invalidate();
                                }
                            }
                        }
                    }
                }
                #endregion
                #region CustomBtn
                if (colorMoveStatus == ColorMoveStatuss.CustomDown) {
                    if (ColorObject.CustomBtn.Rect.Contains(point)) {
                        OnCustomClick(new BottomBarIiemClickEventArgs() { Item = ColorObject.CustomBtn });
                    }
                }
                #endregion
                #region ClearBtn
                if (colorMoveStatus == ColorMoveStatuss.ClearDown) {
                    if (ColorObject.ClearBtn.Rect.Contains(point)) {
                        OnClearClick(new BottomBarIiemClickEventArgs() { Item = ColorObject.ClearBtn });
                    }
                }
                #endregion
                #region ConfirmBtn
                if (colorMoveStatus == ColorMoveStatuss.ConfirmDown) {
                    if (ColorObject.ConfirmBtn.Rect.Contains(point)) {
                        OnConfirmClick(new BottomBarIiemClickEventArgs() { Item = ColorObject.ConfirmBtn });
                    }
                }
                #endregion
            }
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);

            if (DesignMode)
                return;

            if (ColorReadOnly)
                return;

            if (ColorObject.ColorRect.Contains(e.Location)) {
                if (ColorType == colorTypes.Default) {
                    #region Theme
                    if (ColorObject.ThemeRect.Contains(e.Location)) {
                        colorMoveStatus = ColorMoveStatuss.ThemeDown;
                    }
                    #endregion
                    #region Standard
                    else if (ColorObject.StandardRect.Contains(e.Location)) {
                        colorMoveStatus = ColorMoveStatuss.StandardDown;
                    }
                    #endregion
                } else if (ColorType == colorTypes.Html) {
                    #region html
                    colorMoveStatus = ColorMoveStatuss.HtmlDown;
                    #endregion
                }
            }
            #region Custom
            else if (ColorObject.CustomRect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.CustomDown;
                for (int i = 0; i < ColorObject.CustomColorsItem.GetLength(0); i++) {
                    for (int j = 0; j < ColorObject.CustomColorsItem.GetLength(1); j++) {
                        if (ColorObject.CustomColorsItem[i, j].Rect.Contains(e.Location)) {
                            custom_select_row_index = i;
                            custom_select_cel_index = j;
                        }
                    }
                }
            }
            #endregion
            #region Gradual
            else if (ColorObject.GradualRect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.GradualDown;
                Calculate_GradualSelectPoint_Value(e.Location);

                if (ColorObject.CurrentValue_A_SlideValue == 0) {
                    ColorObject.CurrentValue_A_SlideValue = 255;
                    Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
                }

                currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, gradual_bmp.GetPixel(ColorObject.GradualSelectPoint.X, ColorObject.GradualSelectPoint.Y));
                ColorObject.CurrentValue_R_SlideValue = currentValue.R;
                ColorObject.CurrentValue_G_SlideValue = currentValue.G;
                ColorObject.CurrentValue_B_SlideValue = currentValue.B;

                Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);
                Invalidate();
            }
            #endregion
            #region GradualBar
            else if (ColorObject.GradualBarRect.Contains(e.Location) || ColorObject.GradualBarSlideRect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.GradualBarDown;
                Calculate_GradualBar_Value(e.Location);
                Color color = gradual_bar_bmp.GetPixel(ColorObject.GradualBarRect.Width / 2, ColorObject.GradualBarSlideValue);

                if (ColorObject.CurrentValue_A_SlideValue == 0) {
                    ColorObject.CurrentValue_A_SlideValue = 255;
                    Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
                }

                currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, color);
                gradual_color = color;
                ColorObject.GradualSelectPoint = Point.Empty;
                ColorObject.CurrentValue_R_SlideValue = currentValue.R;
                ColorObject.CurrentValue_G_SlideValue = currentValue.G;
                ColorObject.CurrentValue_B_SlideValue = currentValue.B;

                Update_GradualBar_Rect(ColorObject.GradualBarSlideValue);
                Update_Gradual_Image();
                Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);
                Invalidate();
            }
            #endregion
            #region A
            else if (ColorObject.CurrentValue_A_Rect.Contains(e.Location) || ColorObject.CurrentValue_A_SlideRect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.ADown;
                Calculate_A_Value(e.Location);
                currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, currentValue);
                Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
                Invalidate();
            }
            #endregion
            #region R
            else if (ColorObject.CurrentValue_R_Rect.Contains(e.Location) || ColorObject.CurrentValue_R_SlideRect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.RDown;
                Calculate_R_Value(e.Location);
                currentValue = Color.FromArgb(currentValue.A, ColorObject.CurrentValue_R_SlideValue, currentValue.G, currentValue.B);
                Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                Invalidate();
            }
            #endregion
            #region G
            else if (ColorObject.CurrentValue_G_Rect.Contains(e.Location) || ColorObject.CurrentValue_G_SlideRect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.GDown;
                Calculate_G_Value(e.Location);
                currentValue = Color.FromArgb(currentValue.A, currentValue.R, ColorObject.CurrentValue_G_SlideValue, currentValue.B);
                Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                Invalidate();
            }
            #endregion
            #region B
            else if (ColorObject.CurrentValue_B_Rect.Contains(e.Location) || ColorObject.CurrentValue_B_SlideRect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.BDown;
                Calculate_B_Value(e.Location);
                currentValue = Color.FromArgb(currentValue.A, currentValue.R, currentValue.G, ColorObject.CurrentValue_B_SlideValue);
                Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);
                Invalidate();
            }
            #endregion
            #region CustomBtn
            else if (ColorObject.CustomBtn.Rect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.CustomDown;
            }
            #endregion
            #region ClearBtn
            else if (ColorObject.ClearBtn.Rect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.ClearDown;
            }
            #endregion
            #region ConfirmBtn
            else if (ColorObject.ConfirmBtn.Rect.Contains(e.Location)) {
                colorMoveStatus = ColorMoveStatuss.ConfirmDown;
            }
            #endregion
            #region
            else {
                colorMoveStatus = ColorMoveStatuss.Normal;
            }
            #endregion

        }

        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);

            base.OnMouseDown(e);

            if (ColorReadOnly)
                return;

            colorMoveStatus = ColorMoveStatuss.Normal;
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);

            base.OnMouseDown(e);

            if (ColorReadOnly)
                return;

            if (colorMoveStatus == ColorMoveStatuss.Normal) {
                bool isenter = false;
                #region 顶部按钮
                if (ColorObject.DefaultColorBtn.Rect.Contains(e.Location) || ColorObject.HtmlColorBtn.Rect.Contains(e.Location)) {
                    isenter = true;
                }
                #endregion
                if (ColorType == colorTypes.Default) {
                    #region Theme
                    if (ColorObject.ThemeRect.Contains(e.Location)) {
                        for (int i = 0; i < ColorObject.ThemeColorsItem.GetLength(0); i++) {
                            for (int j = 0; j < ColorObject.ThemeColorsItem.GetLength(1); j++) {
                                if (ColorObject.ThemeColorsItem[i, j].Rect.Contains(e.Location)) {
                                    ColorObject.ThemeColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Enter;
                                } else {
                                    ColorObject.ThemeColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                                }
                            }
                        }
                    } else {
                        for (int i = 0; i < ColorObject.ThemeColorsItem.GetLength(0); i++) {
                            for (int j = 0; j < ColorObject.ThemeColorsItem.GetLength(1); j++) {
                                ColorObject.ThemeColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                            }
                        }
                    }
                    #endregion
                    #region Standard
                    if (ColorObject.StandardRect.Contains(e.Location)) {
                        for (int i = 0; i < ColorObject.StandardColorsItem.GetLength(0); i++) {
                            for (int j = 0; j < ColorObject.StandardColorsItem.GetLength(1); j++) {
                                if (ColorObject.StandardColorsItem[i, j].Rect.Contains(e.Location)) {
                                    ColorObject.StandardColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Enter;
                                } else {
                                    ColorObject.StandardColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                                }
                            }
                        }
                    } else {
                        for (int i = 0; i < ColorObject.StandardColorsItem.GetLength(0); i++) {
                            for (int j = 0; j < ColorObject.StandardColorsItem.GetLength(1); j++) {
                                ColorObject.StandardColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                            }
                        }
                    }
                    #endregion
                }
                #region Custom
                if (ColorObject.CustomRect.Contains(e.Location)) {
                    for (int i = 0; i < ColorObject.CustomColorsItem.GetLength(0); i++) {
                        for (int j = 0; j < ColorObject.CustomColorsItem.GetLength(1); j++) {
                            if (ColorObject.CustomColorsItem[i, j].Rect.Contains(e.Location)) {
                                ColorObject.CustomColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Enter;
                            } else {
                                ColorObject.CustomColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                            }
                        }
                    }
                } else {
                    for (int i = 0; i < ColorObject.CustomColorsItem.GetLength(0); i++) {
                        for (int j = 0; j < ColorObject.CustomColorsItem.GetLength(1); j++) {
                            ColorObject.CustomColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                        }
                    }
                }
                #endregion
                #region CustomBtn
                if (ColorObject.CustomBtn.Rect.Contains(e.Location)) {
                    ColorObject.CustomBtn.MoveStatus = ColorItemMoveStatuss.Enter;
                    isenter = true;
                } else {
                    ColorObject.CustomBtn.MoveStatus = ColorItemMoveStatuss.Normal;
                }
                #endregion
                #region ClearBtn
                if (ColorObject.ClearBtn.Rect.Contains(e.Location)) {
                    ColorObject.ClearBtn.MoveStatus = ColorItemMoveStatuss.Enter;
                    isenter = true;
                } else {
                    ColorObject.ClearBtn.MoveStatus = ColorItemMoveStatuss.Normal;
                }
                #endregion
                #region ConfirmBtn
                if (ColorObject.ConfirmBtn.Rect.Contains(e.Location)) {
                    ColorObject.ConfirmBtn.MoveStatus = ColorItemMoveStatuss.Enter;
                    isenter = true;
                } else {
                    ColorObject.ConfirmBtn.MoveStatus = ColorItemMoveStatuss.Normal;
                }
                #endregion
                Cursor = isenter ? Cursors.Hand : Cursors.Default;
            }
            #region Gradual
            else if (colorMoveStatus == ColorMoveStatuss.GradualDown) {
                Calculate_GradualSelectPoint_Value(e.Location);
                currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, gradual_bmp.GetPixel(ColorObject.GradualSelectPoint.X, ColorObject.GradualSelectPoint.Y));
                ColorObject.CurrentValue_R_SlideValue = currentValue.R;
                ColorObject.CurrentValue_G_SlideValue = currentValue.G;
                ColorObject.CurrentValue_B_SlideValue = currentValue.B;

                Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

                UpdateColorText();

                Invalidate();
            }
            #endregion
            #region GradualBar
            else if (colorMoveStatus == ColorMoveStatuss.GradualBarDown) {
                Calculate_GradualBar_Value(e.Location);
                Color color = gradual_bar_bmp.GetPixel(ColorObject.GradualBarRect.Width / 2, ColorObject.GradualBarSlideValue);
                currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, color);
                gradual_color = color;
                ColorObject.CurrentValue_R_SlideValue = currentValue.R;
                ColorObject.CurrentValue_G_SlideValue = currentValue.G;
                ColorObject.CurrentValue_B_SlideValue = currentValue.B;

                Update_GradualBar_Rect(ColorObject.GradualBarSlideValue);
                Update_Gradual_Image();
                Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
                Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
                Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

                UpdateColorText();

                Invalidate();
            }
            #endregion
            #region A
            else if (colorMoveStatus == ColorMoveStatuss.ADown) {
                Calculate_A_Value(e.Location);
                currentValue = Color.FromArgb(ColorObject.CurrentValue_A_SlideValue, currentValue);
                Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);

                UpdateColorText();

                Invalidate();
            }
            #endregion
            #region R
            else if (colorMoveStatus == ColorMoveStatuss.RDown) {
                Calculate_R_Value(e.Location);
                currentValue = Color.FromArgb(currentValue.A, ColorObject.CurrentValue_R_SlideValue, currentValue.G, currentValue.B);
                Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);

                UpdateColorText();

                Invalidate();
            }
            #endregion
            #region G
            else if (colorMoveStatus == ColorMoveStatuss.GDown) {
                Calculate_G_Value(e.Location);
                currentValue = Color.FromArgb(currentValue.A, currentValue.R, ColorObject.CurrentValue_G_SlideValue, currentValue.B);
                Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);

                UpdateColorText();

                Invalidate();
            }
            #endregion
            #region B
            else if (colorMoveStatus == ColorMoveStatuss.BDown) {
                Calculate_B_Value(e.Location);
                currentValue = Color.FromArgb(currentValue.A, currentValue.R, currentValue.G, ColorObject.CurrentValue_B_SlideValue);
                Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

                UpdateColorText();

                Invalidate();
            }
            #endregion

        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);

            InitializeControlRectangle();
        }

        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) {
            base.SetBoundsCore(x, y, DefaultSize.Width, DefaultSize.Height, specified);
            Invalidate();
        }

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing) {
            if (disposing) {
                if (SolidBrushManageObject != null)
                    SolidBrushManageObject.ReleaseSolidBrushs();
                if (gradual_bmp != null)
                    gradual_bmp.Dispose();
                if (gradual_bar_bmp != null)
                    gradual_bar_bmp.Dispose();
            }
            base.Dispose(disposing);
        }

        #endregion

        #region 虚方法

        /// <summary>
        /// 颜色值更改事件
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnColorValueChanged(ColorValueChangedEventArgs e) {
            if (colorValueChanged != null) {
                colorValueChanged(this, e);
            }
        }

        /// <summary>
        /// html颜色面板选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnHtmlColorItemClick(HtmlColorItemClickEventArgs e) {
            if (htmlColorItemClick != null) {
                htmlColorItemClick(this, e);
            }
        }

        /// <summary>
        /// 主题颜色面板选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnThemeColorItemClick(ColorItemClickEventArgs e) {
            if (themeColorItemClick != null) {
                themeColorItemClick(this, e);
            }
        }

        /// <summary>
        /// 标准颜色面板选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnStandardColorItemClick(ColorItemClickEventArgs e) {
            if (standardColorItemClick != null) {
                standardColorItemClick(this, e);
            }
        }

        /// <summary>
        /// 自定义颜色面板选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnCustomColorItemClick(ColorItemClickEventArgs e) {
            if (customColorItemClick != null) {
                customColorItemClick(this, e);
            }
        }

        /// <summary>
        /// 自定义颜色单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnCustomClick(BottomBarIiemClickEventArgs e) {
            ColorManage.CustomColors[custom_select_row_index, custom_select_cel_index] = currentValue;
            int row = ColorManage.CustomColors.GetLength(0);
            int cel = ColorManage.CustomColors.GetLength(1);

            if (custom_select_cel_index < cel - 1) {
                custom_select_cel_index += 1;
            } else if (custom_select_row_index == 0) {
                custom_select_row_index = 1;
                custom_select_cel_index = 0;
            } else if (custom_select_row_index == 1) {
                custom_select_row_index = 0;
                custom_select_cel_index = 0;
            }
            Invalidate();

            if (bottomBarCustomClick != null) {
                bottomBarCustomClick(this, e);
            }
        }

        /// <summary>
        /// 清除单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnClearClick(BottomBarIiemClickEventArgs e) {
            ColorValue = Color.Empty;

            if (bottomBarClearClick != null) {
                bottomBarClearClick(this, e);
            }
        }

        /// <summary>
        /// 确认单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnConfirmClick(BottomBarIiemClickEventArgs e) {
            ColorValue = currentValue;

            if (bottomBarConfirmClick != null) {
                bottomBarConfirmClick(this, e);
            }
        }

        #endregion

        #region 私有方法

        #region 颜色输入框事件

        private void colorTextBox_LostFocus(object sender, EventArgs e) {
            Color? color = ValidColor(colorTextBox.Text);
            if (!color.HasValue) {
                UpdateColorText();
            }
        }

        private void colorTextBox_TextChanged(object sender, EventArgs e) {
            Color? color = ValidColor(colorTextBox.Text);
            if (color.HasValue) {
                UpdateColorInputValue(color.Value);
            }
        }

        #endregion

        /// <summary>
        /// 初始化控件布局
        /// </summary>
        private void InitializeControlRectangle() {
            #region

            int color_width = 203;//颜色面板宽度
            int color_height = 212;//颜色面板高度

            int top_btn_width = 70;//头部按钮宽度
            int top_btn_height = 20;//头部按钮高度

            int theme_title_height = 30;// 主题颜色标题高度
            int theme_item_width = 14;//主题颜色选项宽度
            int theme_item_height = 14;//主题颜色选项高度

            int standard_title_height = 30;//标准颜色标题高度
            int standard_item_width = 14;//标准颜色选项宽度
            int standard_item_height = 14;//标准颜色选项高度

            int html_item_side = 8;//html颜色选项六边形边长

            int custom_title_height = 30;//自定义颜色标题高度
            int custom_item_width = 14;//自定义颜色选项宽度
            int custom_item_height = 14;//自定义颜色选项高度

            int gradual_width = 200;//渐变框宽度
            int gradual_height = 135;//渐变框高度

            int gradualbar_width = 30;//渐变栏宽度
            int gradualbar_height = 220;//渐变栏高度
            int gradualbar_slide_height = 6;//渐变栏滑块高度

            int argb_width = 180;//ARGB宽度
            int argb_height = 12;// ARGB高度
            int argb_slide_width = 6;//ARGB滑块宽度

            int current_text_height = 20;//当前颜色文本高度

            int bottom_btn_width = 50;//底部按钮宽度
            int bottom_btn_height = 30;//底部按钮高度
            #endregion

            ColorObject.ColorRect = new Rectangle(ClientRectangle.X + Padding.Left, ClientRectangle.Y + Padding.Top, color_width, color_height);

            ColorObject.DefaultColorBtn.Rect = new Rectangle(ColorObject.ColorRect.Left + 10, ClientRectangle.Y + Padding.Top, top_btn_width, top_btn_height);
            ColorObject.HtmlColorBtn.Rect = new Rectangle(ColorObject.DefaultColorBtn.Rect.Right, ClientRectangle.Y + Padding.Top, top_btn_width, top_btn_height);

            int theme_color_rect_width = theme_item_width * ColorObject.ThemeColorsItem.GetLength(0) + theme_item_width / 2 * (ColorObject.ThemeColorsItem.GetLength(0) - 1);
            int theme_color_rect_height = theme_item_height * ColorObject.ThemeColorsItem.GetLength(1) + theme_item_height / 2;
            ColorObject.ThemeTitleRect = new Rectangle(ClientRectangle.X + Padding.Left, ClientRectangle.Y + Padding.Top + top_btn_height, theme_color_rect_width, theme_title_height);
            ColorObject.ThemeRect = new Rectangle(ClientRectangle.X + Padding.Left, ColorObject.ThemeTitleRect.Bottom, theme_color_rect_width, theme_color_rect_height);
            for (int i = 0; i < ColorObject.ThemeColorsItem.GetLength(0); i++) {
                for (int j = 0; j < ColorObject.ThemeColorsItem.GetLength(1); j++) {
                    int x = ColorObject.ThemeRect.X + (theme_item_width / 2 + theme_item_width) * i;
                    int y = ColorObject.ThemeTitleRect.Bottom + theme_item_height * j + (j > 0 ? theme_item_height / 2 : 0);
                    ColorObject.ThemeColorsItem[i, j].Rect = new Rectangle(x, y, theme_item_width, theme_item_height);
                    ColorObject.ThemeColorsItem[i, j].ColorRowIndex = i;
                    ColorObject.ThemeColorsItem[i, j].ColorColIndex = j;
                    ColorObject.ThemeColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                }
            }

            int tandard_color_rect_width = standard_item_width * ColorObject.StandardColorsItem.GetLength(1) + standard_item_width / 2 * (ColorObject.StandardColorsItem.GetLength(1) - 1);
            int tandard_color_rect_height = standard_item_height * ColorObject.StandardColorsItem.GetLength(0) + standard_item_height / 2 * (ColorObject.StandardColorsItem.GetLength(0) - 1);
            ColorObject.StandardTitleRect = new Rectangle(ClientRectangle.X + Padding.Left, ColorObject.ThemeRect.Bottom, tandard_color_rect_width, standard_title_height);
            ColorObject.StandardRect = new Rectangle(ClientRectangle.X + Padding.Left, ColorObject.StandardTitleRect.Bottom, tandard_color_rect_width, tandard_color_rect_height);
            for (int i = 0; i < ColorObject.StandardColorsItem.GetLength(0); i++) {
                for (int j = 0; j < ColorObject.StandardColorsItem.GetLength(1); j++) {
                    int x = ColorObject.ThemeRect.X + (theme_item_width / 2 + theme_item_width) * j;
                    int y = ColorObject.StandardTitleRect.Bottom + theme_item_height * i + (i > 0 ? theme_item_height / 2 : 0);
                    ColorObject.StandardColorsItem[i, j].Rect = new Rectangle(x, y, theme_item_width, theme_item_height);
                    ColorObject.StandardColorsItem[i, j].ColorRowIndex = i;
                    ColorObject.StandardColorsItem[i, j].ColorColIndex = j;
                    ColorObject.StandardColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                }
            }

            int custom_color_rect_width = custom_item_width * ColorObject.CustomColorsItem.GetLength(1) + custom_item_width / 2 * (ColorObject.CustomColorsItem.GetLength(1) - 1);
            int custom_color_rect_height = custom_item_height * ColorObject.CustomColorsItem.GetLength(0) + custom_item_height / 2 * (ColorObject.CustomColorsItem.GetLength(0) - 1);
            ColorObject.CustomTitleRect = new Rectangle(ClientRectangle.X + Padding.Left, ColorObject.StandardRect.Bottom, tandard_color_rect_width, custom_title_height);
            ColorObject.CustomRect = new Rectangle(ClientRectangle.X + Padding.Left, ColorObject.CustomTitleRect.Bottom, tandard_color_rect_width, tandard_color_rect_height);
            for (int i = 0; i < ColorObject.CustomColorsItem.GetLength(0); i++) {
                for (int j = 0; j < ColorObject.CustomColorsItem.GetLength(1); j++) {
                    int x = ColorObject.ThemeRect.X + (theme_item_width / 2 + theme_item_width) * j;
                    int y = ColorObject.CustomTitleRect.Bottom + theme_item_height * i + (i > 0 ? theme_item_height / 2 : 0);
                    ColorObject.CustomColorsItem[i, j].Rect = new Rectangle(x, y, theme_item_width, theme_item_height);
                    ColorObject.CustomColorsItem[i, j].ColorRowIndex = i;
                    ColorObject.CustomColorsItem[i, j].ColorColIndex = j;
                    ColorObject.CustomColorsItem[i, j].MoveStatus = ColorItemMoveStatuss.Normal;
                }
            }

            double html_w = html_item_side * Math.Cos(2 * Math.PI / 360 * 30);
            double html_h = html_item_side * Math.Sin(2 * Math.PI / 360 * 30);
            double html_top = 10;
            double html_left = (ColorObject.ColorRect.Width - ColorObject.HtmlColorsItem[ColorObject.HtmlColorsItem.Count / 2].ColorsRects.Count * html_w * 2) / 2;
            for (int i = 0; i < ColorObject.HtmlColorsItem.Count; i++) {
                int num = Math.Abs(ColorObject.HtmlColorsItem.Count / 2 - i);
                for (int j = 0; j < ColorObject.HtmlColorsItem[i].ColorsRects.Count; j++) {
                    ColorObject.HtmlColorsItem[i].ColorsRects[j].pointfs[0] = new PointF((float)(ClientRectangle.Left + html_left + num * html_w + j * html_w * 2 + html_w), (float)(ColorObject.DefaultColorBtn.Rect.Bottom + html_top + i * (html_h + html_item_side)));
                    ColorObject.HtmlColorsItem[i].ColorsRects[j].pointfs[1] = new PointF((float)(ClientRectangle.Left + html_left + num * html_w + j * html_w * 2 + html_w + html_w), (float)(ColorObject.DefaultColorBtn.Rect.Bottom + html_top + i * (html_h + html_item_side) + html_h));
                    ColorObject.HtmlColorsItem[i].ColorsRects[j].pointfs[2] = new PointF((float)(ClientRectangle.Left + html_left + num * html_w + j * html_w * 2 + html_w + html_w), (float)(ColorObject.DefaultColorBtn.Rect.Bottom + html_top + i * (html_h + html_item_side) + html_h + html_item_side));
                    ColorObject.HtmlColorsItem[i].ColorsRects[j].pointfs[3] = new PointF((float)(ClientRectangle.Left + html_left + num * html_w + j * html_w * 2 + html_w), (float)(ColorObject.DefaultColorBtn.Rect.Bottom + html_top + i * (html_h + html_item_side) + html_h + html_item_side + html_h));
                    ColorObject.HtmlColorsItem[i].ColorsRects[j].pointfs[4] = new PointF((float)(ClientRectangle.Left + html_left + num * html_w + j * html_w * 2), (float)(ColorObject.DefaultColorBtn.Rect.Bottom + html_top + i * (html_h + html_item_side) + html_h + html_item_side));
                    ColorObject.HtmlColorsItem[i].ColorsRects[j].pointfs[5] = new PointF((float)(ClientRectangle.Left + html_left + num * html_w + j * html_w * 2), (float)(ColorObject.DefaultColorBtn.Rect.Bottom + html_top + i * (html_h + html_item_side) + html_h));
                }
            }

            ColorObject.GradualRect = new Rectangle(ColorObject.ThemeRect.Right + 10, ClientRectangle.Y + Padding.Top + 5, gradual_width, gradual_height);
            ColorObject.GradualBarRect = new Rectangle(ColorObject.GradualRect.Right + 10, ClientRectangle.Y + Padding.Top + 5, gradualbar_width, gradualbar_height);
            ColorObject.GradualBarSlideRect = new Rectangle(ColorObject.GradualBarRect.X, ColorObject.GradualBarRect.Y + gradualbar_slide_height / 2, ColorObject.GradualBarRect.Width, gradualbar_slide_height);

            ColorObject.CurrentValue_A_Rect = new Rectangle(ColorObject.GradualRect.X, ColorObject.GradualRect.Bottom + 10, argb_width, argb_height);
            ColorObject.CurrentValue_A_SlideRect = new Rectangle(ColorObject.CurrentValue_A_Rect.Right - argb_slide_width / 2, ColorObject.CurrentValue_A_Rect.Y, argb_slide_width, ColorObject.CurrentValue_A_Rect.Height);

            ColorObject.CurrentValue_R_Rect = new Rectangle(ColorObject.GradualRect.X, ColorObject.CurrentValue_A_Rect.Bottom + 10, argb_width, argb_height);
            ColorObject.CurrentValue_R_SlideRect = new Rectangle(ColorObject.CurrentValue_R_Rect.Right - argb_slide_width / 2, ColorObject.CurrentValue_R_Rect.Y, argb_slide_width, ColorObject.CurrentValue_R_Rect.Height);

            ColorObject.CurrentValue_G_Rect = new Rectangle(ColorObject.GradualRect.X, ColorObject.CurrentValue_R_Rect.Bottom + 10, argb_width, argb_height);
            ColorObject.CurrentValue_G_SlideRect = new Rectangle(ColorObject.CurrentValue_G_Rect.Right - argb_slide_width / 2, ColorObject.CurrentValue_G_Rect.Y, argb_slide_width, ColorObject.CurrentValue_G_Rect.Height);

            ColorObject.CurrentValue_B_Rect = new Rectangle(ColorObject.GradualRect.X, ColorObject.CurrentValue_G_Rect.Bottom + 10, argb_width, argb_height);
            ColorObject.CurrentValue_B_SlideRect = new Rectangle(ColorObject.CurrentValue_B_Rect.Right - argb_slide_width / 2, ColorObject.CurrentValue_B_Rect.Y, argb_slide_width, ColorObject.CurrentValue_B_Rect.Height);

            ColorObject.CurrentColorRect = new Rectangle(ColorObject.GradualRect.X, ColorObject.CurrentValue_B_SlideRect.Bottom + 10, current_text_height * 2, current_text_height);
            ColorObject.CurrentColorTextRect = new Rectangle(ColorObject.CurrentColorRect.Right, ColorObject.CurrentValue_B_SlideRect.Bottom + 10, tandard_color_rect_width, current_text_height);

            ColorObject.OriginalColorRect = new Rectangle(ColorObject.GradualRect.X, ColorObject.CurrentColorRect.Bottom + 5, current_text_height * 2, current_text_height);
            ColorObject.OriginalColorTextRect = new Rectangle(ColorObject.CurrentColorRect.Right, ColorObject.CurrentColorRect.Bottom + 5, tandard_color_rect_width, current_text_height);

            ColorObject.ConfirmBtn.Rect = new Rectangle(ClientRectangle.Right - bottom_btn_width - 5, ClientRectangle.Bottom - bottom_btn_height - 5, bottom_btn_width, bottom_btn_height);
            ColorObject.ClearBtn.Rect = new Rectangle(ColorObject.ConfirmBtn.Rect.X - 5 - bottom_btn_width, ClientRectangle.Bottom - bottom_btn_height - 5, bottom_btn_width, bottom_btn_height);
            ColorObject.CustomBtn.Rect = new Rectangle(ColorObject.ClearBtn.Rect.X - 5 - 20 - bottom_btn_width, ClientRectangle.Bottom - bottom_btn_height - 5, bottom_btn_width + 20, bottom_btn_height);

        }

        /// <summary>
        /// 计算渐变框选中点坐标值
        /// </summary>
        /// <param name="point"></param>
        private void Calculate_GradualSelectPoint_Value(Point point) {
            int x = point.X - ColorObject.GradualRect.X;
            if (x < 0)
                x = 0;
            if (x > ColorObject.GradualRect.Width - 1)
                x = ColorObject.GradualRect.Width - 1;
            int y = point.Y - ColorObject.GradualRect.Y;
            if (y < 0)
                y = 0;
            if (y > ColorObject.GradualRect.Height - 1)
                y = ColorObject.GradualRect.Height - 1;
            ColorObject.GradualSelectPoint = new Point(x, y);
        }
        /// <summary>
        /// 计算渐变栏滑块值
        /// </summary>
        /// <param name="point"></param>
        private void Calculate_GradualBar_Value(Point point) {
            int sum = ColorObject.GradualBarRect.Height - 1;
            int s = (int)(sum * (point.Y - ColorObject.GradualBarRect.Y) / (float)ColorObject.GradualBarRect.Height);
            if (s < 0)
                s = 0;
            if (s > sum)
                s = sum;
            ColorObject.GradualBarSlideValue = s;
        }

        /// <summary>
        /// 计算A滑块值
        /// </summary>
        /// <param name="point"></param>
        private void Calculate_A_Value(Point point) {
            int a = (int)(255 * (point.X - ColorObject.CurrentValue_A_Rect.X) / (float)ColorObject.CurrentValue_A_Rect.Width);
            if (a < byte.MinValue)
                a = byte.MinValue;
            if (a > byte.MaxValue)
                a = byte.MaxValue;
            ColorObject.CurrentValue_A_SlideValue = a;
        }
        /// <summary>
        /// 计算R滑块值
        /// </summary>
        /// <param name="point"></param>
        private void Calculate_R_Value(Point point) {
            int r = (int)(255 * (point.X - ColorObject.CurrentValue_R_Rect.X) / (float)ColorObject.CurrentValue_R_Rect.Width);
            if (r < byte.MinValue)
                r = byte.MinValue;
            if (r > byte.MaxValue)
                r = byte.MaxValue;
            ColorObject.CurrentValue_R_SlideValue = r;
        }
        /// <summary>
        /// 计算G滑块值
        /// </summary>
        /// <param name="point"></param>
        private void Calculate_G_Value(Point point) {
            int g = (int)(255 * (point.X - ColorObject.CurrentValue_G_Rect.X) / (float)ColorObject.CurrentValue_G_Rect.Width);
            if (g < byte.MinValue)
                g = byte.MinValue;
            if (g > byte.MaxValue)
                g = byte.MaxValue;
            ColorObject.CurrentValue_G_SlideValue = g;
        }
        /// <summary>
        /// 计算B滑块值
        /// </summary>
        /// <param name="point"></param>
        private void Calculate_B_Value(Point point) {
            int b = (int)(255 * (point.X - ColorObject.CurrentValue_B_Rect.X) / (float)ColorObject.CurrentValue_B_Rect.Width);
            if (b < byte.MinValue)
                b = byte.MinValue;
            if (b > byte.MaxValue)
                b = byte.MaxValue;
            ColorObject.CurrentValue_B_SlideValue = b;
        }

        /// <summary>
        /// 渐变栏滑块调整
        /// </summary>
        /// <param name="s"></param>
        private void Update_GradualBar_Rect(int s) {
            float sum = ColorObject.GradualBarRect.Height - 1;
            ColorObject.GradualBarSlideRect.Y = (int)(ColorObject.GradualBarRect.Y + ColorObject.GradualBarRect.Height * s / sum - ColorObject.GradualBarSlideRect.Height / 2);
        }
        /// <summary>
        /// A滑块调整
        /// </summary>
        /// <param name="a"></param>
        private void Update_A_Rect(int a) {
            ColorObject.CurrentValue_A_SlideRect.X = (int)(ColorObject.CurrentValue_A_Rect.X + ColorObject.CurrentValue_A_Rect.Width * a / 255f - ColorObject.CurrentValue_A_SlideRect.Width / 2);
        }
        /// <summary>
        /// R滑块调整
        /// </summary>
        /// <param name="r"></param>
        private void Update_R_Rect(int r) {
            ColorObject.CurrentValue_R_SlideRect.X = (int)(ColorObject.CurrentValue_R_Rect.X + ColorObject.CurrentValue_R_Rect.Width * r / 255f - ColorObject.CurrentValue_R_SlideRect.Width / 2);
        }
        /// <summary>
        /// G滑块调整
        /// </summary>
        /// <param name="g"></param>
        private void Update_G_Rect(int g) {
            ColorObject.CurrentValue_G_SlideRect.X = (int)(ColorObject.CurrentValue_G_Rect.X + ColorObject.CurrentValue_G_Rect.Width * g / 255f - ColorObject.CurrentValue_G_SlideRect.Width / 2);
        }
        /// <summary>
        /// B滑块调整
        /// </summary>
        /// <param name="b"></param>
        private void Update_B_Rect(int b) {
            ColorObject.CurrentValue_B_SlideRect.X = (int)(ColorObject.CurrentValue_B_Rect.X + ColorObject.CurrentValue_B_Rect.Width * b / 255f - ColorObject.CurrentValue_B_SlideRect.Width / 2);
        }

        /// <summary>
        /// 更新渐变框图片
        /// </summary>
        private void Update_Gradual_Image() {
            Rectangle bmp_rect = new Rectangle(0, 0, gradual_bmp.Width, gradual_bmp.Height);
            Graphics g = Graphics.FromImage(gradual_bmp);

            SolidBrushManageObject.common_sb.Color = gradual_color;
            g.FillRectangle(SolidBrushManageObject.common_sb, bmp_rect);

            g.FillRectangle(SolidBrushManageObject.gradual_h_lgb, bmp_rect);
            g.FillRectangle(SolidBrushManageObject.gradual_v_lgb, bmp_rect);

            g.Dispose();
        }

        /// <summary>
        /// 更新渐变栏图片
        /// </summary>
        private void Update_GradualBar_Image() {
            Rectangle barbmp_rect = new Rectangle(0, 0, gradual_bar_bmp.Width, gradual_bar_bmp.Height);
            Graphics g = Graphics.FromImage(gradual_bar_bmp);
            LinearGradientBrush gradualbar_lgb = new LinearGradientBrush(ColorObject.GradualBarRect, Color.Transparent, Color.Transparent, 90) { InterpolationColors = new ColorBlend() { Colors = ColorManage.GradualBarcolors, Positions = ColorManage.GradualBarInterval } };
            g.FillRectangle(gradualbar_lgb, barbmp_rect);
            gradualbar_lgb.Dispose();
            g.Dispose();
        }

        /// <summary>
        /// 更新日期输入框Location、Size
        /// </summary>
        private void UpdateLocationSize() {
            colorTextBox.Width = colorTextWidth;
            colorTextBox.Height = ColorObject.CurrentColorTextRect.Height;
            colorTextBox.Location = new Point(ColorObject.CurrentColorTextRect.X + 60, ColorObject.CurrentColorTextRect.Y + 3);
        }

        /// <summary>
        /// 更新输入框颜色文本
        /// </summary>
        private void UpdateColorText() {
            colorTextBox.Text = string.Format("{0},{1},{2},{3}", ColorObject.CurrentValue_A_SlideValue, ColorObject.CurrentValue_R_SlideValue, ColorObject.CurrentValue_G_SlideValue, ColorObject.CurrentValue_B_SlideValue);
        }

        /// <summary>
        /// 修改颜色面板颜色值
        /// </summary>
        /// <param name="color"></param>
        private void UpdateColorInputValue(Color color) {
            ColorObject.CurrentValue_A_SlideValue = color.A;
            ColorObject.CurrentValue_R_SlideValue = color.R;
            ColorObject.CurrentValue_G_SlideValue = color.G;
            ColorObject.CurrentValue_B_SlideValue = color.B;

            Update_R_Rect(ColorObject.CurrentValue_A_SlideValue);
            Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
            Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
            Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

            gradual_color = color;
            ColorObject.GradualSelectPoint = Point.Empty;
            Update_Gradual_Image();

            Invalidate();
        }

        #endregion

        #region 公开方法

        /// <summary>
        /// 初始化面板颜色
        /// </summary>
        public void InitializeColor() {
            currentValue = ColorValue;
            defaultColorValue = ColorValue;

            ColorObject.CurrentValue_A_SlideValue = currentValue.A;
            ColorObject.CurrentValue_R_SlideValue = currentValue.R;
            ColorObject.CurrentValue_G_SlideValue = currentValue.G;
            ColorObject.CurrentValue_B_SlideValue = currentValue.B;
            gradual_color = Color.FromArgb(byte.MaxValue, currentValue);
            ColorObject.GradualSelectPoint = Point.Empty;
            Update_Gradual_Image();
            Update_A_Rect(ColorObject.CurrentValue_A_SlideValue);
            Update_R_Rect(ColorObject.CurrentValue_R_SlideValue);
            Update_G_Rect(ColorObject.CurrentValue_G_SlideValue);
            Update_B_Rect(ColorObject.CurrentValue_B_SlideValue);

            UpdateColorText();
        }

        /// <summary>
        /// 验证颜色字符串是否有效
        /// </summary>
        /// <param name="color"></param>
        /// <returns></returns>
        public Color? ValidColor(string color) {
            color = color.Replace(" ", "");
            Color? color_tmp = null;
            string argb_reg = @"^((2[0-4][0-9]|25[0-5]|[01]?[0-9][0-9]?),){2}((2[0-4][0-9]|25[0-5]|[01]?[0-9][0-9]?),)?(2[0-4][0-9]|25[0-5]|[01]?[0-9][0-9]?)$";//ARGB
            string h16_reg = @"^#([0-9a-fA-F]{6}[0-9a-fA-F]{8}|[0-9a-fA-F]{3}|[0-9a-fA-F]{4})$";//十六进制颜色
            if (Regex.IsMatch(color, argb_reg)) {
                string[] color_arr = color.Split(',');
                if (color_arr.Length == 3) {
                    color_tmp = Color.FromArgb(255, int.Parse(color_arr[0]), int.Parse(color_arr[1]), int.Parse(color_arr[2]));
                } else if (color_arr.Length == 4) {
                    color_tmp = Color.FromArgb(int.Parse(color_arr[0]), int.Parse(color_arr[1]), int.Parse(color_arr[2]), int.Parse(color_arr[3]));
                }
            } else if (Regex.IsMatch(color, h16_reg)) {
                color_tmp = ColorTranslator.FromHtml(color);
            }
            return color_tmp;
        }

        /// <summary>
        ///  更新颜色面板的颜色但不刷新颜色面板界面
        /// </summary>
        /// <param name="date"></param>
        public void UpdateDateValueNotInvalidate(Color color) {
            if (colorValue == color)
                return;

            ColorValueChangedEventArgs arg = new ColorValueChangedEventArgs() { OldColorValue = colorValue, NewColorValue = color };
            colorValue = color;

            OnColorValueChanged(arg);
        }

        #endregion

        #region  类

        /// <summary>
        /// 顶部选项
        /// </summary>
        [Description("顶部选项")]
        public class TopBarItemClass {
            public ColorPickerExt parent;
            public ColorClass ower;

            public TopBarItemClass(ColorPickerExt parent, ColorClass ower) {
                this.parent = parent;
                this.ower = ower;
            }

            /// <summary>
            /// 顶部选项rect信息
            /// </summary>
            public Rectangle Rect;

            /// <summary>
            ///顶部选项文本
            /// </summary>
            public string Text;

        }

        /// <summary>
        /// 底部选项
        /// </summary>
        [Description("底部选项")]
        public class BottomBarItemClass {
            public ColorPickerExt parent;
            public ColorClass ower;

            public BottomBarItemClass(ColorPickerExt parent, ColorClass ower) {
                this.parent = parent;
                this.ower = ower;
            }

            /// <summary>
            /// 底部选项rect信息
            /// </summary>
            public Rectangle Rect;

            /// <summary>
            ///底部选项文本
            /// </summary>
            public string Text;

            private ColorItemMoveStatuss moveStatus = ColorItemMoveStatuss.Normal;
            /// <summary>
            /// 底部选项鼠标状态
            /// </summary>
            [DefaultValue(ColorItemMoveStatuss.Normal)]
            [Description("底部选项鼠标状态")]
            public ColorItemMoveStatuss MoveStatus {
                get { return moveStatus; }
                set {
                    if (moveStatus == value)
                        return;
                    moveStatus = value;
                    if (parent != null) {
                        parent.Invalidate();
                    }
                }
            }

        }

        /// <summary>
        /// 颜色面板
        /// </summary>
        [Description("颜色面板")]
        public class ColorClass {
            public ColorPickerExt parent;

            public ColorClass(ColorPickerExt parent) {
                this.parent = parent;

                DefaultColorBtn = new TopBarItemClass(parent, this) { Text = "默认颜色" };
                HtmlColorBtn = new TopBarItemClass(parent, this) { Text = "Html颜色" };

                ThemeColorsItem = new ColorItemClass[ColorManage.ThemeColors.GetLength(0), ColorManage.ThemeColors.GetLength(1)];
                for (int i = 0; i < ColorManage.ThemeColors.GetLength(0); i++) {
                    for (int j = 0; j < ColorManage.ThemeColors.GetLength(1); j++) {
                        ThemeColorsItem[i, j] = new ColorItemClass(parent, this);
                    }
                }
                StandardColorsItem = new ColorItemClass[ColorManage.StandardColors.GetLength(0), ColorManage.StandardColors.GetLength(1)];
                for (int i = 0; i < ColorManage.StandardColors.GetLength(0); i++) {
                    for (int j = 0; j < ColorManage.StandardColors.GetLength(1); j++) {
                        StandardColorsItem[i, j] = new ColorItemClass(parent, this);
                    }
                }

                HtmlColorsItem = new List<HtmlColorsRectItem>();
                for (int i = 0; i < ColorManage.HtmlColors.Count; i++) {
                    HtmlColorsRectItem RectItem = new HtmlColorsRectItem();
                    for (int j = 0; j < ColorManage.HtmlColors[i].Colors.Count; j++) {
                        RectItem.ColorsRects.Add(new HtmlColorsRectPointItem() { pointfs = new PointF[6] });
                    }
                    HtmlColorsItem.Add(RectItem);
                }

                CustomColorsItem = new ColorItemClass[ColorManage.CustomColors.GetLength(0), ColorManage.CustomColors.GetLength(1)];
                for (int i = 0; i < ColorManage.CustomColors.GetLength(0); i++) {
                    for (int j = 0; j < ColorManage.CustomColors.GetLength(1); j++) {
                        CustomColorsItem[i, j] = new ColorItemClass(parent, this);
                    }
                }

                CustomBtn = new BottomBarItemClass(parent, this) { Text = "自定义颜色", MoveStatus = ColorItemMoveStatuss.Normal };
                ClearBtn = new BottomBarItemClass(parent, this) { Text = "清除", MoveStatus = ColorItemMoveStatuss.Normal };
                ConfirmBtn = new BottomBarItemClass(parent, this) { Text = "确定", MoveStatus = ColorItemMoveStatuss.Normal };
            }

            /// <summary>
            /// 默认颜色按钮
            /// </summary>
            public TopBarItemClass DefaultColorBtn;
            /// <summary>
            /// Html颜色按钮
            /// </summary>
            public TopBarItemClass HtmlColorBtn;

            /// <summary>
            /// 颜色面板rect信息
            /// </summary>
            public Rectangle ColorRect;

            /// <summary>
            /// 主题颜色标题rect信息
            /// </summary>
            public Rectangle ThemeTitleRect;
            /// <summary>
            /// 主题颜色rect信息
            /// </summary>
            public Rectangle ThemeRect;
            /// <summary>
            /// 主题颜色选项列表
            /// </summary>
            public ColorItemClass[,] ThemeColorsItem;

            /// <summary>
            /// 标准颜色标题rect信息
            /// </summary>
            public Rectangle StandardTitleRect;
            /// <summary>
            ///  标准颜色rect信息
            /// </summary>
            public Rectangle StandardRect;
            /// <summary>
            /// 标准颜色选项列表
            /// </summary>
            public ColorItemClass[,] StandardColorsItem;

            /// <summary>
            /// html颜色选项列表
            /// </summary>
            public List<HtmlColorsRectItem> HtmlColorsItem;

            /// <summary>
            /// 自定义颜色标题rect信息
            /// </summary>
            public Rectangle CustomTitleRect;
            /// <summary>
            ///  自定义颜色rect信息
            /// </summary>
            public Rectangle CustomRect;
            /// <summary>
            /// 自定义颜色选项列表
            /// </summary>
            public ColorItemClass[,] CustomColorsItem;

            /// <summary>
            /// 当前颜色文本rect信息
            /// </summary>
            public Rectangle CurrentColorTextRect;
            /// <summary>
            /// 当前颜色rect信息
            /// </summary>
            public Rectangle CurrentColorRect;
            /// <summary>
            /// 原始颜色文本rect信息
            /// </summary>
            public Rectangle OriginalColorTextRect;
            /// <summary>
            /// 原始颜色rect信息
            /// </summary>
            public Rectangle OriginalColorRect;

            /// <summary>
            /// 渐变框rect信息
            /// </summary>
            public Rectangle GradualRect;
            /// <summary>
            /// 渐变框选中坐标
            /// </summary>
            public Point GradualSelectPoint = Point.Empty;
            /// <summary>
            /// 渐变栏rect信息
            /// </summary>
            public Rectangle GradualBarRect;
            /// <summary>
            /// 渐变栏滑块rect信息
            /// </summary>
            public Rectangle GradualBarSlideRect;
            /// <summary>
            /// 渐变栏滑块值
            /// </summary>
            public int GradualBarSlideValue;

            /// <summary>
            /// 当前颜色A的rect信息
            /// </summary>
            public Rectangle CurrentValue_A_Rect;
            /// <summary>
            /// 当前颜色滑块的rect信息
            /// </summary>
            public Rectangle CurrentValue_A_SlideRect;
            /// <summary>
            /// 当前颜色A滑块的值
            /// </summary>
            public int CurrentValue_A_SlideValue;
            /// <summary>
            /// 当前颜色R的rect信息
            /// </summary>
            public Rectangle CurrentValue_R_Rect;
            /// <summary>
            /// 当前颜色R滑块的rect信息
            /// </summary>
            public Rectangle CurrentValue_R_SlideRect;
            /// <summary>
            /// 当前颜色R滑块的值
            /// </summary>
            public int CurrentValue_R_SlideValue;
            /// <summary>
            /// 当前颜色G的rect信息
            /// </summary>
            public Rectangle CurrentValue_G_Rect;
            /// <summary>
            /// 当前颜色G滑块的rect信息
            /// </summary>
            public Rectangle CurrentValue_G_SlideRect;
            /// <summary>
            /// 当前颜色G滑块的值
            /// </summary>
            public int CurrentValue_G_SlideValue;
            /// <summary>
            /// 当前颜色B的rect信息
            /// </summary>
            public Rectangle CurrentValue_B_Rect;
            /// <summary>
            /// 当前颜色B滑块的rect信息
            /// </summary>
            public Rectangle CurrentValue_B_SlideRect;
            /// <summary>
            /// 当前颜色B滑块的值
            /// </summary>
            public int CurrentValue_B_SlideValue;

            /// <summary>
            /// 底部自定义颜色按钮
            /// </summary>
            public BottomBarItemClass CustomBtn;
            /// <summary>
            /// 底部清除按钮
            /// </summary>
            public BottomBarItemClass ClearBtn;
            /// <summary>
            /// 底部确定按钮
            /// </summary>
            public BottomBarItemClass ConfirmBtn;
        }

        /// <summary>
        /// 颜色面板选项
        /// </summary>
        [Description("颜色面板选项")]
        public class ColorItemClass {
            public ColorPickerExt parent;
            public ColorClass ower;

            public ColorItemClass(ColorPickerExt parent, ColorClass ower) {
                this.parent = parent;
                this.ower = ower;
            }

            /// <summary>
            /// 选项rect信息
            /// </summary>
            public Rectangle Rect;
            /// <summary>
            ///颜色表行索引
            /// </summary>
            public int ColorRowIndex;
            /// <summary>
            ///颜色表列索引
            /// </summary>
            public int ColorColIndex;

            private ColorItemMoveStatuss moveStatus = ColorItemMoveStatuss.Normal;
            /// <summary>
            /// 选项鼠标状态
            /// </summary>
            [DefaultValue(ColorItemMoveStatuss.Normal)]
            [Description("选项鼠标状态")]
            public ColorItemMoveStatuss MoveStatus {
                get { return moveStatus; }
                set {
                    if (moveStatus == value)
                        return;
                    moveStatus = value;
                    if (parent != null) {
                        parent.Invalidate();
                    }
                }
            }
        }

        /// <summary>
        /// html颜色集合
        /// </summary>
        [Description("html颜色集合")]
        public class HtmlColorsItem {
            public List<Color> Colors = new List<Color>();
        }

        /// <summary>
        /// html颜色选项集合
        /// </summary>
        [Description("html颜色选项集合")]
        public class HtmlColorsRectItem {
            public List<HtmlColorsRectPointItem> ColorsRects = new List<HtmlColorsRectPointItem>();
        }

        /// <summary>
        /// html颜色选项
        /// </summary>
        [Description("html颜色选项")]
        public class HtmlColorsRectPointItem {
            /// <summary>
            /// html六边形六个坐标
            /// </summary>
            public PointF[] pointfs;
        }

        /// <summary>
        /// 画笔管理
        /// </summary>
        [Description("画笔管理")]
        public class SolidBrushManage {
            private ColorPickerExt ower;

            public SolidBrushManage(ColorPickerExt ower) {
                this.ower = ower;
            }

            private Rectangle gradual_rect {
                get { return new Rectangle(0, 0, ower.ColorObject.GradualRect.Width - 1, ower.ColorObject.GradualRect.Height - 1); }
            }

            private Rectangle argb_lgb_rect {
                get { return new Rectangle(ower.ColorObject.CurrentValue_A_Rect.X - 1, 0, ower.ColorObject.CurrentValue_A_Rect.Width, ower.ColorObject.CurrentValue_A_Rect.Height); }
            }

            #region

            private ImageAttributes _back_image_ia = null;
            /// <summary>
            /// 背景图平铺
            /// </summary>
            public ImageAttributes back_image_ia {
                get {
                    if (_back_image_ia == null) {
                        _back_image_ia = new ImageAttributes();
                        back_image_ia.SetWrapMode(WrapMode.Tile);
                    }
                    return _back_image_ia;
                }
            }

            private LinearGradientBrush _gradual_h_lgb = null;
            /// <summary>
            /// 渐变框横向渐变画笔
            /// </summary>
            public LinearGradientBrush gradual_h_lgb {
                get {
                    if (_gradual_h_lgb == null)
                        _gradual_h_lgb = new LinearGradientBrush(gradual_rect, Color.White, Color.Transparent, 0f);
                    return _gradual_h_lgb;
                }
            }

            private LinearGradientBrush _gradual_v_lgb = null;
            /// <summary>
            /// 渐变框纵向渐变画笔
            /// </summary>
            public LinearGradientBrush gradual_v_lgb {
                get {
                    if (_gradual_v_lgb == null)
                        _gradual_v_lgb = new LinearGradientBrush(gradual_rect, Color.Transparent, Color.Black, 90f);
                    return _gradual_v_lgb;
                }
            }

            private LinearGradientBrush _argb_lgb = null;
            /// <summary>
            /// ARGB渐变画笔
            /// </summary>
            public LinearGradientBrush argb_lgb {
                get {
                    if (_argb_lgb == null)
                        _argb_lgb = new LinearGradientBrush(argb_lgb_rect, Color.Transparent, Color.Yellow, 0f);
                    return _argb_lgb;
                }
            }

            private Pen _border_pen = null;
            /// <summary>
            /// 边框钢笔
            /// </summary>
            public Pen border_pen {
                get {
                    if (_border_pen == null)
                        _border_pen = new Pen(Color.FromArgb(100, 102, 102, 102), 1);
                    return _border_pen;
                }
            }

            private Pen _border_ts_pen = null;
            /// <summary>
            /// 主题标准颜色选项边框钢笔
            /// </summary>
            public Pen border_ts_pen {
                get {
                    if (_border_ts_pen == null)
                        _border_ts_pen = new Pen(Color.FromArgb(255, 193, 7), 1);
                    return _border_ts_pen;
                }
            }

            private Pen _border_slide_pen = null;
            /// <summary>
            /// 滑块边框钢笔
            /// </summary>
            public Pen border_slide_pen {
                get {
                    if (_border_slide_pen == null)
                        _border_slide_pen = new Pen(Color.FromArgb(200, 105, 105, 105), 1);
                    return _border_slide_pen;
                }
            }

            private SolidBrush _common_sb = null;
            /// <summary>
            /// 通用随时更改颜色画笔
            /// </summary>
            public SolidBrush common_sb {
                get {
                    if (_common_sb == null)
                        _common_sb = new SolidBrush(Color.White);
                    return _common_sb;
                }
            }

            private Pen _common_pen = null;
            /// <summary>
            /// 通用随时更改颜色钢笔
            /// </summary>
            public Pen common_pen {
                get {
                    if (_common_pen == null)
                        _common_pen = new Pen(Color.White, 1);
                    return _common_pen;
                }
            }

            #endregion

            #region 字体

            private Font _text_font = null;
            /// <summary>
            /// 字体
            /// </summary>
            public Font text_font {
                get {
                    if (_text_font == null)
                        _text_font = new Font("微软雅黑", 9);
                    return _text_font;
                }
            }

            #endregion


            /// <summary>
            /// 释放所有画笔、字体
            /// </summary>
            public void ReleaseSolidBrushs() {
                #region
                if (_back_image_ia != null) {
                    _back_image_ia.Dispose();
                    _back_image_ia = null;
                }
                if (gradual_h_lgb != null) {
                    _gradual_h_lgb.Dispose();
                    _gradual_h_lgb = null;
                }
                if (gradual_v_lgb != null) {
                    _gradual_v_lgb.Dispose();
                    _gradual_v_lgb = null;
                }
                if (argb_lgb != null) {
                    _argb_lgb.Dispose();
                    _argb_lgb = null;
                }
                if (border_pen != null) {
                    _border_pen.Dispose();
                    _border_pen = null;
                }
                if (border_ts_pen != null) {
                    _border_ts_pen.Dispose();
                    _border_ts_pen = null;
                }
                if (border_slide_pen != null) {
                    _border_slide_pen.Dispose();
                    _border_slide_pen = null;
                }
                if (common_sb != null) {
                    _common_sb.Dispose();
                    _common_sb = null;
                }
                if (common_pen != null) {
                    _common_pen.Dispose();
                    _common_pen = null;
                }
                #endregion

                #region 字体
                if (text_font != null) {
                    _text_font.Dispose();
                    _text_font = null;
                }
                #endregion
            }
        }

        /// <summary>
        /// 颜色表管理
        /// </summary>
        [Description("颜色表管理")]
        public static class ColorManage {
            public static readonly Color[,] ThemeColors = new Color[10, 6] {
         { Color.FromArgb(255, 255, 255), Color.FromArgb(242, 242, 242), Color.FromArgb(216, 216, 216), Color.FromArgb(191, 191, 191), Color.FromArgb(165, 165, 165), Color.FromArgb(127, 127, 127) },
         { Color.FromArgb(0, 0, 0), Color.FromArgb(127, 127, 127), Color.FromArgb(89, 89, 89), Color.FromArgb(63, 63, 63), Color.FromArgb(38, 38, 38), Color.FromArgb(12, 12, 12) },
         { Color.FromArgb(238, 236, 225), Color.FromArgb(221, 217, 195), Color.FromArgb(196, 189, 151), Color.FromArgb(147, 137, 83), Color.FromArgb(73, 68, 41), Color.FromArgb(29, 27, 16) },
         { Color.FromArgb(31, 73, 125), Color.FromArgb(198, 217, 240), Color.FromArgb(141, 179, 226), Color.FromArgb(84, 141, 212), Color.FromArgb(23, 54, 93), Color.FromArgb(15, 36, 62) },
         { Color.FromArgb(79, 129, 189), Color.FromArgb(219, 229, 241), Color.FromArgb(184, 204, 228), Color.FromArgb(149, 179, 215), Color.FromArgb(54, 96, 146), Color.FromArgb(36, 64, 97) },
         { Color.FromArgb(192, 80, 77), Color.FromArgb(242, 220, 219), Color.FromArgb(229, 185, 183), Color.FromArgb(217, 150, 148), Color.FromArgb(149, 55, 52), Color.FromArgb(99, 36, 35) },
         { Color.FromArgb(155, 187, 89), Color.FromArgb(235, 241, 221), Color.FromArgb(215, 227, 188), Color.FromArgb(195, 214, 155), Color.FromArgb(118, 146, 60), Color.FromArgb(79, 97, 40) },
         { Color.FromArgb(128, 100, 162), Color.FromArgb(229, 224, 236), Color.FromArgb(204, 193, 217), Color.FromArgb(178, 162, 199), Color.FromArgb(95, 73, 122), Color.FromArgb(63, 49, 81) },
         { Color.FromArgb(75, 172, 198), Color.FromArgb(219, 238, 243), Color.FromArgb(183, 221, 232), Color.FromArgb(146, 205, 220), Color.FromArgb(49, 133, 155), Color.FromArgb(32, 88, 103) },
         { Color.FromArgb(247, 150, 70), Color.FromArgb(253, 234, 218), Color.FromArgb(251, 213, 181), Color.FromArgb(250, 192, 143), Color.FromArgb(227, 108, 9), Color.FromArgb(151, 72, 6) },
         };

            public static readonly Color[,] StandardColors = new Color[2, 10] {
         { Color.FromArgb(244, 67, 54), Color.FromArgb(233, 30, 99),Color.FromArgb(160, 115, 232), Color.FromArgb(156, 39, 176), Color.FromArgb(103, 58, 183), Color.FromArgb(63, 81, 181), Color.FromArgb(33, 150, 243), Color.FromArgb(33, 150, 243), Color.FromArgb(0, 188, 212),Color.FromArgb(158, 158, 158) },
         {Color.FromArgb(1, 255, 255), Color.FromArgb(0, 150, 136), Color.FromArgb(76, 175, 80), Color.FromArgb(139, 195, 74), Color.FromArgb(205, 220, 57), Color.FromArgb(255, 235, 59), Color.FromArgb(255, 193, 7), Color.FromArgb(255, 152, 0), Color.FromArgb(255, 87, 34),Color.FromArgb(121, 85, 72) }
         };

            public static Color[,] CustomColors = new Color[2, 10] {
         { Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0)},
         { Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0),Color.FromArgb(0, 0, 0,0)}
         };

            public static readonly Color[] GradualBarcolors = new Color[7] { Color.FromArgb(255, 0, 0), Color.FromArgb(255, 255, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(0, 255, 255), Color.FromArgb(0, 0, 255), Color.FromArgb(255, 0, 255), Color.FromArgb(255, 0, 0) };
            public static readonly float[] GradualBarInterval = new float[7] { 0.0f, 0.17f, 0.33f, 0.50f, 0.67f, 0.83f, 1.0f };

            public static List<HtmlColorsItem> HtmlColors = new List<HtmlColorsItem>() {
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#003366"),ColorTranslator.FromHtml("#336699"),ColorTranslator.FromHtml("#3366cc"),ColorTranslator.FromHtml("#003399"),ColorTranslator.FromHtml("#000099"),ColorTranslator.FromHtml("#0000cc"),ColorTranslator.FromHtml("#000066")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#006666"),ColorTranslator.FromHtml("#006699"),ColorTranslator.FromHtml("#0099cc"),ColorTranslator.FromHtml("#0066cc"),ColorTranslator.FromHtml("#0033cc"),ColorTranslator.FromHtml("#0000ff"),ColorTranslator.FromHtml("#3333ff"),ColorTranslator.FromHtml("#333399") }},
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#669999"),ColorTranslator.FromHtml("#009999"),ColorTranslator.FromHtml("#33cccc"),ColorTranslator.FromHtml("#00ccff"),ColorTranslator.FromHtml("#0099ff"),ColorTranslator.FromHtml("#0066ff"),ColorTranslator.FromHtml("#3366ff"),ColorTranslator.FromHtml("#3333cc"),ColorTranslator.FromHtml("#666699")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#339966"),ColorTranslator.FromHtml("#00cc99"),ColorTranslator.FromHtml("#00ffcc"),ColorTranslator.FromHtml("#00ffff"),ColorTranslator.FromHtml("#33ccff"),ColorTranslator.FromHtml("#3399ff"),ColorTranslator.FromHtml("#6699ff"),ColorTranslator.FromHtml("#6666ff"),ColorTranslator.FromHtml("#6600ff"),ColorTranslator.FromHtml("#6600cc")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#339933"),ColorTranslator.FromHtml("#00cc66"),ColorTranslator.FromHtml("#00ff99"),ColorTranslator.FromHtml("#66ffcc"),ColorTranslator.FromHtml("#66ffff"),ColorTranslator.FromHtml("#66ccff"),ColorTranslator.FromHtml("#99ccff"),ColorTranslator.FromHtml("#9999ff"),ColorTranslator.FromHtml("#9966ff"),ColorTranslator.FromHtml("#9933ff"),ColorTranslator.FromHtml("#9900ff")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#006600"),ColorTranslator.FromHtml("#00cc00"),ColorTranslator.FromHtml("#00ff00"),ColorTranslator.FromHtml("#66ff99"),ColorTranslator.FromHtml("#99ffcc"),ColorTranslator.FromHtml("#ccffff"),ColorTranslator.FromHtml("#ccccff"),ColorTranslator.FromHtml("#cc99ff"),ColorTranslator.FromHtml("#cc66ff"),ColorTranslator.FromHtml("#cc33ff"),ColorTranslator.FromHtml("#cc00ff"),ColorTranslator.FromHtml("#9900cc")}},
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#003300"),ColorTranslator.FromHtml("#009933"),ColorTranslator.FromHtml("#33cc33"),ColorTranslator.FromHtml("#66ff66"),ColorTranslator.FromHtml("#99ff99"),ColorTranslator.FromHtml("#ccffcc"),ColorTranslator.FromHtml("#ffffff"),ColorTranslator.FromHtml("#ffccff"),ColorTranslator.FromHtml("#ff99ff"),ColorTranslator.FromHtml("#ff66ff"),ColorTranslator.FromHtml("#ff00ff"),ColorTranslator.FromHtml("#cc00cc"),ColorTranslator.FromHtml("#660066")} },
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#333300"),ColorTranslator.FromHtml("#009900"),ColorTranslator.FromHtml("#66ff33"),ColorTranslator.FromHtml("#99ff66"),ColorTranslator.FromHtml("#ccff99"),ColorTranslator.FromHtml("#ffffcc"),ColorTranslator.FromHtml("#ffcccc"),ColorTranslator.FromHtml("#ff99cc"),ColorTranslator.FromHtml("#ff66cc"),ColorTranslator.FromHtml("#ff33cc"),ColorTranslator.FromHtml("#cc0099"),ColorTranslator.FromHtml("#993399")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#336600"),ColorTranslator.FromHtml("#669900"),ColorTranslator.FromHtml("#99ff33"),ColorTranslator.FromHtml("#ccff66"),ColorTranslator.FromHtml("#ffff99"),ColorTranslator.FromHtml("#ffcc99"),ColorTranslator.FromHtml("#ff9999"),ColorTranslator.FromHtml("#ff6699"),ColorTranslator.FromHtml("#ff3399"),ColorTranslator.FromHtml("#cc3399"),ColorTranslator.FromHtml("#990099")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#666633"),ColorTranslator.FromHtml("#99cc00"),ColorTranslator.FromHtml("#ccff33"),ColorTranslator.FromHtml("#ffff66"),ColorTranslator.FromHtml("#ffcc66"),ColorTranslator.FromHtml("#ff9966"),ColorTranslator.FromHtml("#ff6666"),ColorTranslator.FromHtml("#ff0066"),ColorTranslator.FromHtml("#d60094"),ColorTranslator.FromHtml("#993366")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#a58800"),ColorTranslator.FromHtml("#cccc00"),ColorTranslator.FromHtml("#ffff00"),ColorTranslator.FromHtml("#ffcc00"),ColorTranslator.FromHtml("#ff9933"),ColorTranslator.FromHtml("#ff6600"),ColorTranslator.FromHtml("#ff0033"),ColorTranslator.FromHtml("#cc0066"),ColorTranslator.FromHtml("#660033")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#996633"),ColorTranslator.FromHtml("#cc9900"),ColorTranslator.FromHtml("#ff9900"),ColorTranslator.FromHtml("#cc6600"),ColorTranslator.FromHtml("#ff3300"),ColorTranslator.FromHtml("#ff0000"),ColorTranslator.FromHtml("#cc0000"),ColorTranslator.FromHtml("#990033")}} ,
                new HtmlColorsItem(){  Colors=  new List<Color>(){ ColorTranslator.FromHtml("#663300"),ColorTranslator.FromHtml("#996600"),ColorTranslator.FromHtml("#cc3300"),ColorTranslator.FromHtml("#993300"),ColorTranslator.FromHtml("#990000"),ColorTranslator.FromHtml("#800000"),ColorTranslator.FromHtml("#993333")}}
                };

        }

        /// <summary>
        /// 颜色值更改事件参数
        /// </summary>
        [Description("颜色值更改事件参数")]
        public class ColorValueChangedEventArgs : EventArgs {
            /// <summary>
            /// 更改前颜色
            /// </summary>
            [Description("更改前颜色")]
            public Color OldColorValue { get; set; }
            /// <summary>
            /// 更改后颜色
            /// </summary>
            [Description("更改后颜色")]
            public Color NewColorValue { get; set; }
        }

        /// <summary>
        /// html选项单击事件参数
        /// </summary>
        [Description("html选项单击事件参数")]
        public class HtmlColorItemClickEventArgs : EventArgs {
            /// <summary>
            /// html颜色面板选项
            /// </summary>
            [Description("html颜色面板选项")]
            public HtmlColorsRectPointItem Item { get; set; }
        }

        /// <summary>
        /// 颜色选项单击事件参数
        /// </summary>
        [Description("颜色选项单击事件参数")]
        public class ColorItemClickEventArgs : EventArgs {
            /// <summary>
            /// 颜色面板选项
            /// </summary>
            [Description("颜色面板选项")]
            public ColorItemClass Item { get; set; }
        }

        /// <summary>
        /// 底部选项单击事件参数
        /// </summary>
        [Description("底部选项单击事件参数")]
        public class BottomBarIiemClickEventArgs : EventArgs {
            /// <summary>
            /// 底部选项
            /// </summary>
            [Description("底部选项")]
            public BottomBarItemClass Item { get; set; }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 鼠标在选项上状态
        /// </summary>
        [Description("鼠标在选项上状态")]
        public enum ColorItemMoveStatuss {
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
        /// 鼠标状态
        /// </summary>
        [Description("鼠标状态")]
        public enum ColorMoveStatuss {
            /// <summary>
            /// 正常
            /// </summary>
            Normal,
            /// <summary>
            /// Html颜色按下
            /// </summary>
            HtmlDown,
            /// <summary>
            /// 主题颜色按下
            /// </summary>
            ThemeDown,
            /// <summary>
            /// 标准颜色按下
            /// </summary>
            StandardDown,
            /// <summary>
            /// 渐变框按下
            /// </summary>
            GradualDown,
            /// <summary>
            /// 渐变栏按下
            /// </summary>
            GradualBarDown,
            /// <summary>
            /// A按下
            /// </summary>
            ADown,
            /// <summary>
            /// R按下
            /// </summary>
            RDown,
            /// <summary>
            /// G按下
            /// </summary>
            GDown,
            /// <summary>
            /// B按下
            /// </summary>
            BDown,
            /// <summary>
            /// 自定义颜色按下
            /// </summary>
            CustomDown,
            /// <summary>
            /// 清除按下
            /// </summary>
            ClearDown,
            /// <summary>
            /// 确认按下
            /// </summary>
            ConfirmDown
        }

        /// <summary>
        /// 颜色面板选中类型
        /// </summary>
        [Description("颜色面板选中类型")]
        public enum colorTypes {
            /// <summary>
            /// 默认颜色
            /// </summary>
            Default,
            /// <summary>
            ///Html颜色
            /// </summary>
            Html
        }

        #endregion
    }

    /// <summary>
    /// 颜色文本输入框
    /// </summary>
    [ToolboxItem(false)]
    [Description("颜色文本输入框")]
    public class ColorTextBox : TextBox {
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

        #endregion

        #region 扩展

        private const int WM_RBUTTONDOWN = 0x0204;

        #endregion

        public ColorTextBox() {
            ImeMode = ImeMode.Off;
            TextAlign = HorizontalAlignment.Right;
            TabStop = false;
            Cursor = Cursors.Default;
            BorderStyle = BorderStyle.None;
            ForeColor = Color.FromArgb(105, 105, 105);
        }

        #region 重写

        protected override void OnKeyDown(KeyEventArgs e) {
            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            switch (e.KeyCode) {
                #region Number
                case Keys.D0:
                case Keys.NumPad0:
                case Keys.D1:
                case Keys.NumPad1:
                case Keys.D2:
                case Keys.NumPad2:
                case Keys.D3:
                case Keys.NumPad3:
                case Keys.D4:
                case Keys.NumPad4:
                case Keys.D5:
                case Keys.NumPad5:
                case Keys.D6:
                case Keys.NumPad6:
                case Keys.D7:
                case Keys.NumPad7:
                case Keys.D8:
                case Keys.NumPad8:
                case Keys.D9:
                case Keys.NumPad9:
                case Keys.Oemcomma:
                case Keys.Left:
                case Keys.Right:
                case Keys.Back:
                case Keys.Control:
                case Keys.ControlKey: {
                        e.SuppressKeyPress = false;
                        break;
                    }
                case Keys.A:
                case Keys.V: {
                        if (e.Control)
                            e.SuppressKeyPress = false;
                        else
                            e.SuppressKeyPress = true;
                        break;
                    }
                case Keys.C: {
                        if (e.Control) {
                            SelectAll();
                            e.SuppressKeyPress = false;
                        } else
                            e.SuppressKeyPress = true;
                        break;
                    }
                #endregion
                default: {
                        e.SuppressKeyPress = true;
                        break;
                    }
            }
        }

        protected override void WndProc(ref Message m) {
            if (m.Msg == WM_RBUTTONDOWN)//WM_RBUTTONDOWN是为了不让出现鼠标菜单
                return;
            base.WndProc(ref m);
        }

        #endregion
    }

}
