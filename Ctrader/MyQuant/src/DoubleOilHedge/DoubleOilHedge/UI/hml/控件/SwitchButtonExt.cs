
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
using System.Drawing.Text;

using DoubleOilHedge.UI.hml.Commom;
using DoubleOilHedge.UI.hml.Design;

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// Switch开关按钮控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("Switch开关按钮控件")]
    [DefaultProperty("Status")]
    [DefaultEvent("StatusChanged")]
    public class SwitchButtonExt : Control, IAnimationStaticTimer {
        #region 新增事件

        public delegate void CheckedChangedEventHandler(object sender, CheckedChangedEventArgs e);

        private event CheckedChangedEventHandler checkedChanged;
        /// <summary>
        /// 开关状态更改事件
        /// </summary>
        [Description("开关状态更改事件")]
        public event CheckedChangedEventHandler CheckedChanged {
            add { checkedChanged += value; }
            remove { checkedChanged -= value; }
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
        public new event EventHandler BackColorChanged {
            add { base.BackColorChanged += value; }
            remove { base.BackColorChanged -= value; }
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

        private SwitchSlideStyles style = SwitchSlideStyles.Quadrangle;
        /// <summary>
        /// 开关类型
        /// </summary>
        [DefaultValue(SwitchSlideStyles.Quadrangle)]
        [Description("开关类型")]
        public SwitchSlideStyles Style {
            get { return style; }
            set {
                if (style == value)
                    return;
                style = value;
                InitializeButtomSwitchRectangle();
                Invalidate();
            }
        }

        private int borderThickness = 0;
        /// <summary>
        /// 背景边框画笔大小
        /// </summary>
        [DefaultValue(0)]
        [Description("背景边框画笔大小")]
        public int BorderThickness {
            get { return borderThickness; }
            set {
                if (borderThickness == value || value < 0)
                    return;
                borderThickness = value;
                InitializeButtomSwitchRectangle();
                Invalidate();
            }
        }

        /// <summary>
        /// 滑块动画滑动时间(毫秒)
        /// </summary>
        [DefaultValue(150)]
        [Description("滑块动画滑动时间(毫秒)")]
        public int SlideTime {
            get { return (int)options.AllTransformTime; }
            set {
                if (options.AllTransformTime == value)
                    return;
                options.AllTransformTime = value;
            }
        }

        private int slideRadius = 5;
        /// <summary>
        /// 滑块圆角大小(限于SwitchButtomTypes.Quadrangle)
        /// </summary>
        [DefaultValue(5)]
        [Description("滑块圆角大小(限于SwitchButtomTypes.Quadrangle)")]
        public int SlideRadius {
            get { return slideRadius; }
            set {
                if (slideRadius == value)
                    return;
                slideRadius = value;
                if (Style == SwitchSlideStyles.Quadrangle) {
                    InitializeButtomSwitchRectangle();
                    Invalidate();
                }
            }
        }

        private int slideBorderThickness = 0;
        /// <summary>
        /// 滑块边框画笔大小
        /// </summary>
        [DefaultValue(0)]
        [Description("滑块边框画笔大小")]
        public int SlideBorderThickness {
            get { return slideBorderThickness; }
            set {
                if (slideBorderThickness == value || value < 0)
                    return;
                slideBorderThickness = value;
                InitializeButtomSwitchRectangle();
                Invalidate();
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

        private string checkedText = "开";
        /// <summary>
        /// 开启文本
        /// </summary>
        [DefaultValue("开")]
        [Description("开启文本")]
        public string CheckedText {
            get { return checkedText; }
            set {
                if (checkedText == value)
                    return;
                checkedText = value;
                Invalidate();
            }
        }

        private string unCheckedText = "关";
        /// <summary>
        /// 关闭文本
        /// </summary>
        [DefaultValue("关")]
        [Description("关闭文本")]
        public string UnCheckedText {
            get { return unCheckedText; }
            set {
                if (unCheckedText == value)
                    return;
                unCheckedText = value;
                Invalidate();
            }
        }

        private bool _Checked = false;
        /// <summary>
        /// 开关状态
        /// </summary>
        [DefaultValue(false)]
        [Description("开关状态")]
        public bool Checked {
            get { return _Checked; }
            set {
                if (_Checked == value)
                    return;
                _Checked = value;
                usedTime = 0;
                InitializeButtomSwitchRectangle();
                Invalidate();

                if (!DesignMode) {
                    OnCheckedChanged(new CheckedChangedEventArgs() { Checked = _Checked });
                }
            }
        }

        #region（关闭）

        private Color unCheckedBackColor = Color.FromArgb(224, 224, 224);
        /// <summary>
        /// 背景颜色（关闭）
        /// </summary>
        [DefaultValue(typeof(Color), "224, 224, 224")]
        [Description("背景颜色（关闭）")]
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

        private Color unCheckedBorderColor = Color.FromArgb(245, 165, 166);
        /// <summary>
        /// 背景边框颜色（关闭）
        /// </summary>
        [DefaultValue(typeof(Color), "245, 165, 166")]
        [Description("背景边框颜色（关闭）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color UnCheckedBorderColor {
            get { return unCheckedBorderColor; }
            set {
                if (unCheckedBorderColor == value)
                    return;
                unCheckedBorderColor = value;
                Invalidate();
            }
        }

        private Color unCheckedSlideBackColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 滑块颜色（关闭）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("滑块颜色（关闭）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color UnCheckedSlideBackColor {
            get { return unCheckedSlideBackColor; }
            set {
                if (unCheckedSlideBackColor == value)
                    return;
                unCheckedSlideBackColor = value;
                Invalidate();
            }
        }

        private Color unCheckedSlideBorderColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 滑块边框颜色（关闭）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("滑块边框颜色（关闭）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color UnCheckedSlideBorderColor {
            get { return unCheckedSlideBorderColor; }
            set {
                if (unCheckedSlideBorderColor == value)
                    return;
                unCheckedSlideBorderColor = value;
                InitializeButtomSwitchRectangle();
                Invalidate();
            }
        }

        private Color unCheckedTextColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 文本颜色（关闭）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("文本颜色（关闭）")]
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
        #endregion

        #region （开启）

        private Color checkedBackColor = Color.FromArgb(255, 0, 0);
        /// <summary>
        /// 背景颜色颜色（开启）
        /// </summary>
        [DefaultValue(typeof(Color), "167, 204, 233")]
        [Description("背景颜色颜色（开启）")]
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

        private Color checkedSlideBackColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 滑块颜色（开启）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("滑块颜色（开启）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color CheckedSlideBackColor {
            get { return checkedSlideBackColor; }
            set {
                if (checkedSlideBackColor == value)
                    return;
                checkedSlideBackColor = value;
                Invalidate();
            }
        }

        #endregion

        #region （禁止）
        private Color disableBackColor = Color.FromArgb(224, 224, 224);
        /// <summary>
        /// 背景颜色颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "224, 224, 224")]
        [Description("背景颜色颜色（禁止）")]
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

        private Color disableBorderColor = Color.FromArgb(192, 192, 192);
        /// <summary>
        /// 背景边框颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "192, 192, 192")]
        [Description("背景边框颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DisableBorderColor {
            get { return disableBorderColor; }
            set {
                if (disableBorderColor == value)
                    return;
                disableBorderColor = value;
                Invalidate();
            }
        }

        private Color disableSlideBackColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 滑块颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("滑块颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DisableSlideBackColor {
            get { return disableSlideBackColor; }
            set {
                if (disableSlideBackColor == value)
                    return;
                disableSlideBackColor = value;
                Invalidate();
            }
        }

        private Color disableSlideBorderColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 滑块边框颜色（禁止）
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("滑块边框颜色（禁止）")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DisableSlideBorderColor {
            get { return disableSlideBorderColor; }
            set {
                if (disableSlideBorderColor == value)
                    return;
                disableSlideBorderColor = value;
                InitializeButtomSwitchRectangle();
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
                return new Size(90, 30);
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
        public override Color BackColor {
            get {
                return Color.Transparent;
            }
            set {
                base.BackColor = Color.Transparent;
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
        /// 控件激活状态
        /// </summary>
        private bool activatedState = false;

        /// <summary>
        /// 滑块信息
        /// </summary>
        private SwitchSlide switchSlide = new SwitchSlide();

        /// <summary>
        /// 动画中
        /// </summary>
        private bool slideing = false;

        /// <summary>
        /// 选项文字垂直居中
        /// </summary>
        private static StringFormat text_sf = new StringFormat() { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center };
        /// <summary>
        /// 动画已使用的时间
        /// </summary>
        private double usedTime = 0;
        /// <summary>
        /// 动画参数
        /// </summary>
        private AnimationOptions options = new AnimationOptions() { AllTransformTime = 150 };
        #endregion

        public SwitchButtonExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);

            Font = new Font("宋体", 11, FontStyle.Bold);

            InitializeButtomSwitchRectangle();
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;


            Color back_color = Color.Empty;
            Color border_color = Color.Empty;
            Color slide_back_color = Color.Empty;
            Color slide_border_color = Color.Empty;
            Color text_color = Color.Empty;
            if (Enabled) {
                back_color = Checked ? CheckedBackColor : UnCheckedBackColor;
                border_color = UnCheckedBorderColor;
                slide_back_color = Checked ? CheckedSlideBackColor : UnCheckedSlideBackColor;
                slide_border_color = UnCheckedSlideBorderColor;
                text_color = UnCheckedTextColor;
            } else {
                back_color = DisableBackColor;
                border_color = DisableBorderColor;
                slide_back_color = DisableSlideBackColor;
                slide_border_color = DisableSlideBorderColor;
                text_color = DisableTextColor;
            }

            switch (Style) {
                case SwitchSlideStyles.Quadrangle: {
                        DrawQuadrangle(g, back_color, border_color, slide_back_color, slide_border_color, text_color);
                        break;
                    }
                case SwitchSlideStyles.Excircle: {
                        DrawExcircle(g, back_color, border_color, slide_back_color, slide_border_color, text_color);
                        break;
                    }
                case SwitchSlideStyles.Dot: {
                        DrawDot(g, back_color, border_color, slide_back_color, slide_border_color, text_color);
                        break;
                    }
                case SwitchSlideStyles.Annular: {
                        DrawAnnular(g, back_color, border_color, slide_back_color, text_color);
                        break;
                    }
                case SwitchSlideStyles.Internal: {
                        DrawInternal(g, back_color, slide_back_color, text_color);
                        break;
                    }
            }


            if (activatedState) {
                Pen activate_pen = new Pen(ActivateColor) { DashStyle = DashStyle.Dash };
                g.DrawRectangle(activate_pen, ClientRectangle.X, ClientRectangle.Y, ClientRectangle.Width - 1, ClientRectangle.Height - 1);
                activate_pen.Dispose();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);

            if (DesignMode)
                return;

            if (e.Button == MouseButtons.Left) {
                if (slideing) {
                    usedTime = options.AllTransformTime - usedTime;
                } else {
                    usedTime = 0;
                }
                slideing = true;
                _Checked = !Checked;
                switchSlide.slide_prepare = switchSlide.slide_current;
                AnimationStaticTimer.AnimationStart(this);
                OnCheckedChanged(new CheckedChangedEventArgs() { Checked = _Checked });
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e) {
            base.OnMouseDoubleClick(e);

            if (DesignMode)
                return;
            if (e.Button == MouseButtons.Left) {
                OnMouseClick(new MouseEventArgs(e.Button, 1, e.X, e.Y, e.Delta));
            }
        }

        protected override void OnMouseEnter(EventArgs e) {
            base.OnMouseEnter(e);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);
            Cursor = Cursors.Default;
        }

        protected override void OnEnter(EventArgs e) {
            activatedState = true;
            Invalidate();
            base.OnEnter(e);
        }

        protected override void OnLeave(EventArgs e) {
            activatedState = false;
            Invalidate();
            base.OnLeave(e);
        }

        protected override void OnGotFocus(EventArgs e) {
            activatedState = true;
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e) {
            activatedState = false;
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override bool ProcessDialogKey(Keys keyData) {
            if (activatedState) {

                #region Enter、Space
                if (keyData == Keys.Enter || keyData == Keys.Space) {

                    Checked = !Checked;
                    return false;
                }
                #endregion
            }

            return base.ProcessDialogKey(keyData);
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            InitializeButtomSwitchRectangle();
        }

        #endregion

        #region 虚方法

        protected virtual void OnCheckedChanged(CheckedChangedEventArgs e) {
            if (checkedChanged != null) {
                checkedChanged(this, e);
            }
        }

        #endregion

        #region 公开方法

        /// <summary>
        /// 滑动动画中
        /// </summary>
        [Description("禁止手动调用")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void Animationing() {
            usedTime += AnimationStaticTimer.timer.Interval;
            if (usedTime > options.AllTransformTime) {
                usedTime = options.AllTransformTime;
                AnimationStaticTimer.AnimationStop(this);
                slideing = false;
            }

            double progress = AnimationTimer.GetProgress(AnimationTypes.EaseOut, options, usedTime);
            if (slideing == false) {
                if (progress < 0)
                    progress = 0;
                if (progress > 1)
                    progress = 1;

                usedTime = 0;
            }

            if (Checked) {
                switchSlide.slide_current.X = (float)(switchSlide.slide_prepare.X + (switchSlide.slide_on.X - switchSlide.slide_prepare.X) * progress);
            } else {
                switchSlide.slide_current.X = (float)(switchSlide.slide_prepare.X - (switchSlide.slide_prepare.X - switchSlide.slide_off.X) * progress);
            }

            if (Style == SwitchSlideStyles.Internal) {
                if (Checked) {
                    switchSlide.slide_current.Y = (float)(switchSlide.slide_prepare.Y + (switchSlide.slide_on.Y - switchSlide.slide_prepare.Y) * progress);
                    switchSlide.slide_current.Width = (float)(switchSlide.slide_prepare.Width + (switchSlide.slide_on.Width - switchSlide.slide_prepare.Width) * progress);
                    switchSlide.slide_current.Height = switchSlide.slide_current.Width;
                } else {
                    switchSlide.slide_current.Y = (float)(switchSlide.slide_prepare.Y - (switchSlide.slide_prepare.Y - switchSlide.slide_off.Y) * progress);
                    switchSlide.slide_current.Width = (float)(switchSlide.slide_prepare.Width - (switchSlide.slide_prepare.Width - switchSlide.slide_off.Width) * progress);
                    switchSlide.slide_current.Height = switchSlide.slide_current.Width;
                }
            }
            Invalidate();
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 初始化开关按钮Rectangle
        /// </summary>
        private void InitializeButtomSwitchRectangle() {
            RectangleF rectf = ClientRectangle;
            #region Quadrangle
            if (Style == SwitchSlideStyles.Quadrangle) {
                int padding = 3;

                switchSlide.slide_back.Width = rectf.Width;
                switchSlide.slide_back.Height = rectf.Height;
                switchSlide.slide_back.X = rectf.X;
                switchSlide.slide_back.Y = rectf.Y;

                switchSlide.slide_off.Width = (switchSlide.slide_back.Width - BorderThickness * 2) / 2f - padding * 2;
                switchSlide.slide_off.Height = switchSlide.slide_back.Height - BorderThickness * 2 - padding * 2;
                switchSlide.slide_off.Y = switchSlide.slide_back.Y + BorderThickness + padding;
                switchSlide.slide_off.X = switchSlide.slide_back.X + BorderThickness + padding;

                switchSlide.slide_on.Width = switchSlide.slide_off.Width;
                switchSlide.slide_on.Height = switchSlide.slide_off.Height;
                switchSlide.slide_on.Y = switchSlide.slide_off.Y;
                switchSlide.slide_on.X = switchSlide.slide_back.Right - BorderThickness - padding - switchSlide.slide_on.Width;
            }
            #endregion
            #region Internal
            else if (Style == SwitchSlideStyles.Internal) {
                float padding = 4;

                switchSlide.slide_back.Width = rectf.Width;
                switchSlide.slide_back.Height = rectf.Height;
                switchSlide.slide_back.X = rectf.X;
                switchSlide.slide_back.Y = rectf.Y;

                switchSlide.slide_off.Width = rectf.Height;
                switchSlide.slide_off.Height = rectf.Height;
                switchSlide.slide_off.Y = rectf.Y;
                switchSlide.slide_off.X = rectf.X;

                switchSlide.slide_on.Width = switchSlide.slide_off.Width - padding * 2;
                switchSlide.slide_on.Height = switchSlide.slide_on.Width;
                switchSlide.slide_on.Y = ClientRectangle.Y + padding;
                switchSlide.slide_on.X = rectf.Right - padding - switchSlide.slide_on.Width;
            }
            #endregion
            #region Excircle
            else if (Style == SwitchSlideStyles.Excircle) {
                int padding = 5;

                switchSlide.slide_back.Width = rectf.Width - padding * 2;
                switchSlide.slide_back.Height = rectf.Height - padding * 2;
                switchSlide.slide_back.X = rectf.X + padding;
                switchSlide.slide_back.Y = rectf.Y + padding;

                switchSlide.slide_off.Width = rectf.Height;
                switchSlide.slide_off.Height = rectf.Height;
                switchSlide.slide_off.Y = rectf.Y;
                switchSlide.slide_off.X = rectf.X;

                switchSlide.slide_on.Width = switchSlide.slide_off.Width;
                switchSlide.slide_on.Height = switchSlide.slide_off.Height;
                switchSlide.slide_on.Y = switchSlide.slide_off.Y;
                switchSlide.slide_on.X = rectf.Right - switchSlide.slide_on.Width;
            }
            #endregion
            #region Dot
            else if (Style == SwitchSlideStyles.Dot) {
                float padding = 2;
                switchSlide.slide_back.Width = rectf.Width - padding * 2;
                switchSlide.slide_back.Height = rectf.Height / 5f;
                switchSlide.slide_back.X = rectf.X + padding;
                switchSlide.slide_back.Y = rectf.Y + (rectf.Height - switchSlide.slide_back.Height) / 2f;

                switchSlide.slide_off.Width = rectf.Height;
                switchSlide.slide_off.Height = rectf.Height;
                switchSlide.slide_off.Y = rectf.Y;
                switchSlide.slide_off.X = rectf.X;

                switchSlide.slide_on.Width = switchSlide.slide_off.Width;
                switchSlide.slide_on.Height = switchSlide.slide_on.Width;
                switchSlide.slide_on.Y = switchSlide.slide_off.Y;
                switchSlide.slide_on.X = rectf.Right - switchSlide.slide_on.Width;
            }
            #endregion
            #region Annular
            else if (Style == SwitchSlideStyles.Annular) {
                float padding = rectf.Height / 8f;

                switchSlide.slide_back.Width = rectf.Width;
                switchSlide.slide_back.Height = rectf.Height;
                switchSlide.slide_back.X = rectf.X;
                switchSlide.slide_back.Y = rectf.Y;

                switchSlide.slide_off.Width = padding * 4;
                switchSlide.slide_off.Height = padding * 4;
                switchSlide.slide_off.Y = rectf.Y + padding * 2;
                switchSlide.slide_off.X = rectf.X + padding * 2;

                switchSlide.slide_on.Width = switchSlide.slide_off.Width;
                switchSlide.slide_on.Height = switchSlide.slide_on.Width;
                switchSlide.slide_on.Y = switchSlide.slide_off.Y;
                switchSlide.slide_on.X = rectf.Right - padding * 2 - switchSlide.slide_on.Width;
            }
            #endregion
            switchSlide.slide_current = Checked ? switchSlide.slide_on : switchSlide.slide_off;
        }

        /// <summary>
        /// 绘制四边形开关
        /// </summary>
        /// <param name="g"></param>
        /// <param name="back_color"></param>
        /// <param name="border_color"></param>
        /// <param name="slide_back_color"></param>
        /// <param name="slide_border_color"></param>
        /// <param name="text_color"></param>
        private void DrawQuadrangle(Graphics g, Color back_color, Color border_color, Color slide_back_color, Color slide_border_color, Color text_color) {
            //背景
            SolidBrush back_sb = new SolidBrush(back_color);
            GraphicsPath back_gp = ControlCommom.TransformCircular(ControlCommom.TransformRectangleF(switchSlide.slide_back, BorderThickness), SlideRadius);
            g.FillPath(back_sb, back_gp);
            if (BorderThickness > 0) {
                Pen back_border_pen = new Pen(border_color, BorderThickness);
                g.DrawPath(back_border_pen, back_gp);
                back_border_pen.Dispose();
            }
            back_gp.Dispose();

            //开启文本
            if (!string.IsNullOrWhiteSpace(CheckedText)) {
                Rectangle on_text_rect = new Rectangle((int)switchSlide.slide_off.X, (int)switchSlide.slide_off.Y, (int)switchSlide.slide_off.Width, (int)switchSlide.slide_off.Height);
                SolidBrush text_sb = new SolidBrush(text_color);
                g.DrawString(CheckedText, Font, text_sb, on_text_rect, text_sf);
                text_sb.Dispose();
            }
            //关闭文本
            if (!string.IsNullOrWhiteSpace(UnCheckedText)) {
                Rectangle off_text_rect = new Rectangle((int)switchSlide.slide_on.X, (int)switchSlide.slide_on.Y, (int)switchSlide.slide_on.Width, (int)switchSlide.slide_on.Height);
                SolidBrush text_sb = new SolidBrush(text_color);
                g.DrawString(UnCheckedText, Font, text_sb, off_text_rect, text_sf);
                text_sb.Dispose();

            }


            //滑块
            SolidBrush slide_back_sb = new SolidBrush(slide_back_color);
            GraphicsPath slide_back_gp = ControlCommom.TransformCircular(ControlCommom.TransformRectangleF(switchSlide.slide_current, SlideBorderThickness), SlideRadius);
            g.FillPath(slide_back_sb, slide_back_gp);
            if (BorderThickness > 0) {
                Pen slide_border_pen = new Pen(slide_border_color, SlideBorderThickness);
                g.DrawPath(slide_border_pen, slide_back_gp);
                slide_border_pen.Dispose();
            }
            slide_back_gp.Dispose();
            slide_back_sb.Dispose();

            //滑块竖线1
            float avg_w = (switchSlide.slide_current.Width - SlideBorderThickness * 2) / 10f;
            float avg_h = (switchSlide.slide_current.Height - SlideBorderThickness * 2) / 5f;
            RectangleF slideline_left_rectf = new RectangleF();
            slideline_left_rectf.Width = avg_w;
            slideline_left_rectf.Height = avg_h * 3;
            slideline_left_rectf.X = switchSlide.slide_current.X + SlideBorderThickness + avg_w * 3;
            slideline_left_rectf.Y = switchSlide.slide_current.Y + SlideBorderThickness + avg_h;

            RectangleF slideline_right_rectf = new RectangleF();
            slideline_right_rectf.Width = avg_w;
            slideline_right_rectf.Height = avg_h * 3;
            slideline_right_rectf.X = slideline_left_rectf.Right + avg_w * 2;
            slideline_right_rectf.Y = slideline_left_rectf.Y;

            g.FillRectangle(back_sb, slideline_left_rectf);
            g.FillRectangle(back_sb, slideline_right_rectf);
            back_sb.Dispose();
        }

        /// <summary>
        /// 绘制内圆开关
        /// </summary>
        /// <param name="g"></param>
        /// <param name="back_color"></param>
        /// <param name="slide_back_color"></param>
        /// <param name="text_color"></param>
        private void DrawInternal(Graphics g, Color back_color, Color slide_back_color, Color text_color) {
            //背景
            SolidBrush back_sb = new SolidBrush(back_color);
            RectangleF back_tmp = new RectangleF(switchSlide.slide_back.X, switchSlide.slide_back.Y, switchSlide.slide_back.Width - 1, switchSlide.slide_back.Height - 1);
            GraphicsPath back_gp = ControlCommom.TransformCircular(back_tmp, back_tmp.Height / 2f);
            g.FillPath(back_sb, back_gp);
            back_gp.Dispose();
            back_sb.Dispose();

            //滑块
            SolidBrush slide_back_sb = new SolidBrush(slide_back_color);
            RectangleF slide_back_tmp = new RectangleF(switchSlide.slide_current.X, switchSlide.slide_current.Y, switchSlide.slide_current.Width - 1, switchSlide.slide_current.Height - 1);
            GraphicsPath slide_back_gp = ControlCommom.TransformCircular(slide_back_tmp, slide_back_tmp.Height / 2f);
            g.FillPath(slide_back_sb, slide_back_gp);
            slide_back_gp.Dispose();
            slide_back_sb.Dispose();
        }

        /// <summary>
        /// 绘制外圆开关
        /// </summary>
        /// <param name="g"></param>
        /// <param name="back_color"></param>
        /// <param name="border_color"></param>
        /// <param name="slide_back_color"></param>
        /// <param name="slide_border_color"></param>
        /// <param name="text_color"></param>
        private void DrawExcircle(Graphics g, Color back_color, Color border_color, Color slide_back_color, Color slide_border_color, Color text_color) {
            //背景
            SolidBrush back_sb = new SolidBrush(back_color);
            RectangleF back_tmp = ControlCommom.TransformRectangleF(switchSlide.slide_back, BorderThickness);
            GraphicsPath back_gp = ControlCommom.TransformCircular(back_tmp, back_tmp.Height / 2f);
            g.FillPath(back_sb, back_gp);
            if (BorderThickness > 0) {
                Pen back_border_pen = new Pen(border_color, BorderThickness);
                g.DrawPath(back_border_pen, back_gp);
                back_border_pen.Dispose();
            }
            back_gp.Dispose();
            back_sb.Dispose();


            //开启文本
            if (!string.IsNullOrWhiteSpace(CheckedText)) {
                Rectangle on_text_rect = new Rectangle((int)switchSlide.slide_off.X, (int)switchSlide.slide_off.Y, (int)switchSlide.slide_off.Width, (int)switchSlide.slide_off.Height);
                SolidBrush text_sb = new SolidBrush(text_color);
                g.DrawString(CheckedText, Font, text_sb, on_text_rect, text_sf);
                text_sb.Dispose();
            }
            //关闭文本 
            if (!string.IsNullOrWhiteSpace(UnCheckedText)) {
                Rectangle off_text_rect = new Rectangle((int)switchSlide.slide_on.X, (int)switchSlide.slide_on.Y, (int)switchSlide.slide_on.Width, (int)switchSlide.slide_on.Height);
                SolidBrush text_sb = new SolidBrush(text_color);
                g.DrawString(UnCheckedText, Font, text_sb, off_text_rect, text_sf);
                text_sb.Dispose();
            }

            //滑块
            SolidBrush slide_back_sb = new SolidBrush(slide_back_color);
            RectangleF slide_back_tmp = new RectangleF(switchSlide.slide_current.X, switchSlide.slide_current.Y, switchSlide.slide_current.Width - 1, switchSlide.slide_current.Height - 1);
            RectangleF slide_back_current_rectf = ControlCommom.TransformRectangleF(slide_back_tmp, SlideBorderThickness);
            GraphicsPath slide_back_gp = ControlCommom.TransformCircular(slide_back_current_rectf, slide_back_current_rectf.Height / 2f);
            g.FillPath(slide_back_sb, slide_back_gp);
            if (SlideBorderThickness > 0) {
                Pen slide_border_pen = new Pen(slide_border_color, SlideBorderThickness);
                g.DrawPath(slide_border_pen, slide_back_gp);
                slide_border_pen.Dispose();
            }
            slide_back_gp.Dispose();
            slide_back_sb.Dispose();
        }

        /// <summary>
        /// 绘制圆点开关
        /// </summary>
        /// <param name="g"></param>
        /// <param name="back_color"></param>
        /// <param name="border_color"></param>
        /// <param name="slide_back_color"></param>
        /// <param name="slide_border_color"></param>
        /// <param name="text_color"></param>
        private void DrawDot(Graphics g, Color back_color, Color border_color, Color slide_back_color, Color slide_border_color, Color text_color) {
            //背景
            SolidBrush back_sb = new SolidBrush(back_color);
            RectangleF back_tmp = ControlCommom.TransformRectangleF(switchSlide.slide_back, BorderThickness);
            GraphicsPath backdrop_gp = ControlCommom.TransformCircular(back_tmp, back_tmp.Height / 2f);
            g.FillPath(back_sb, backdrop_gp);
            if (BorderThickness > 0) {
                Pen back_border_pen = new Pen(border_color, BorderThickness);
                g.DrawPath(back_border_pen, backdrop_gp);
                back_border_pen.Dispose();
            }
            backdrop_gp.Dispose();
            back_sb.Dispose();

            //滑块
            SolidBrush slide_back_sb = new SolidBrush(slide_back_color);
            RectangleF slide_back_tmp = new RectangleF(switchSlide.slide_current.X, switchSlide.slide_current.Y, switchSlide.slide_current.Width - 1, switchSlide.slide_current.Height - 1);
            RectangleF slide_back_current_rectf = ControlCommom.TransformRectangleF(slide_back_tmp, SlideBorderThickness);
            GraphicsPath slide_back_gp = ControlCommom.TransformCircular(slide_back_current_rectf, slide_back_current_rectf.Height / 2f);
            g.FillPath(slide_back_sb, slide_back_gp);
            if (SlideBorderThickness > 0) {
                Pen slide_border_pen = new Pen(slide_border_color, SlideBorderThickness);
                g.DrawPath(slide_border_pen, slide_back_gp);
                slide_border_pen.Dispose();
            }
            slide_back_gp.Dispose();
            slide_back_sb.Dispose();
        }

        /// <summary>
        /// 绘制环形开关
        /// </summary>
        /// <param name="g"></param>
        /// <param name="back_color"></param>
        /// <param name="border_color"></param>
        /// <param name="text_color"></param>
        /// <param name="slide_back_color"></param>
        private void DrawAnnular(Graphics g, Color back_color, Color border_color, Color slide_back_color, Color text_color) {
            //背景
            float padding = switchSlide.slide_back.Height / 8;
            SolidBrush back_sb = new SolidBrush(back_color);
            RectangleF back_tmp = new RectangleF(switchSlide.slide_back.X, switchSlide.slide_back.Y, switchSlide.slide_back.Width - 1, switchSlide.slide_back.Height - 1);
            RectangleF back_rectf = ControlCommom.TransformRectangleF(back_tmp, (int)padding);
            GraphicsPath backdrop_gp = ControlCommom.TransformCircular(back_rectf, back_rectf.Height / 2f);
            g.FillPath(back_sb, backdrop_gp);

            Pen back_border_pen = new Pen(border_color, padding);
            g.DrawPath(back_border_pen, backdrop_gp);
            back_sb.Dispose();
            back_border_pen.Dispose();
            backdrop_gp.Dispose();

            //滑块
            SolidBrush slide_back_sb = new SolidBrush(slide_back_color);
            RectangleF slide_back_tmp = new RectangleF(switchSlide.slide_current.X, switchSlide.slide_current.Y, switchSlide.slide_current.Width - 1, switchSlide.slide_current.Height - 1);
            g.FillEllipse(slide_back_sb, slide_back_tmp);
            slide_back_sb.Dispose();
        }

        #endregion

        #region 类

        /// <summary>
        /// 滑块信息
        /// </summary>
        [Description("滑块信息")]
        public class SwitchSlide {
            /// <summary>
            ///滑块背景rect 
            /// </summary>
            [Description("滑块背景rect")]
            public RectangleF slide_back;
            /// <summary>
            /// 滑块关闭rect
            /// </summary>
            [Description("滑块关闭rect")]
            public RectangleF slide_off;
            /// <summary>
            /// 滑块开启rect
            /// </summary>
            [Description("滑块开启rect")]
            public RectangleF slide_on;
            /// <summary>
            /// 滑块当前rect
            /// </summary>
            [Description("滑块当前rect")]
            public RectangleF slide_current;
            /// <summary>
            /// 滑块动画前rect
            /// </summary>
            [Description("滑块动画前rect")]
            public RectangleF slide_prepare;
        }

        /// <summary>
        /// 开关状态更改事件参数
        /// </summary>
        [Description("开关状态更改事件参数")]
        public class CheckedChangedEventArgs : EventArgs {
            /// <summary>
            /// 开关状态
            /// </summary>
            [Description("开关状态")]
            public bool Checked { get; set; }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 开关显示风格类型
        /// </summary>
        [Description("开关显示风格类型")]
        public enum SwitchSlideStyles {
            /// <summary>
            /// 四边
            /// </summary>
            Quadrangle,
            /// <summary>
            /// 内圆
            /// </summary>
            Internal,
            /// <summary>
            /// 外圆
            /// </summary>
            Excircle,
            /// <summary>
            /// 圆点
            /// </summary>
            Dot,
            /// <summary>
            /// 环形
            /// </summary>
            Annular
        }

        #endregion
    }
}
