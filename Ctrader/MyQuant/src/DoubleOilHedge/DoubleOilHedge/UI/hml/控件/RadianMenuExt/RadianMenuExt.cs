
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
using System.Drawing.Text;

using DoubleOilHedge.UI.hml.Commom;
using DoubleOilHedge.UI.hml.Design;

namespace DoubleOilHedge.UI.hml.控件.RadianMenuExt {
    /// <summary>
    /// GDI不规则圆弧菜单控件(控件版)(废弃)
    /// </summary>
    [ToolboxItem(true)]
    [Description("GDI不规则圆弧菜单控件(控件版)(废弃)")]
    [DefaultProperty("Items")]
    [DefaultEvent("ItemClick")]
    [Designer(typeof(DottedLineBorderExtDesigner))]
    public class RadianMenuExt : Control {
        #region 新增事件

        public delegate void ItemClickEventHandler(object sender, ItemClickEventArgs e);

        private event ItemClickEventHandler itemClick;
        /// <summary>
        /// 圆弧选项单击事件
        /// </summary>
        [Description("圆弧选项单击事件")]
        public event ItemClickEventHandler ItemClick {
            add { itemClick += value; }
            remove { itemClick -= value; }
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

        private int circleRadius = 50;
        /// <summary>
        /// 圆半径
        /// </summary>
        [DefaultValue(50)]
        [Description("圆半径(默认50)")]
        public int CircleRadius {
            get { return circleRadius; }
            set {
                if (circleRadius == value || value < 1)
                    return;
                circleRadius = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private int radianOpacity = 150;
        /// <summary>
        /// 圆弧透明度(0-255)
        /// </summary>
        [DefaultValue(150)]
        [Description("圆弧透明度(0-255)(默认150)")]
        public int RadianOpacity {
            get { return radianOpacity; }
            set {
                if (radianOpacity == value || radianOpacity < 0 || radianOpacity > 255)
                    return;
                radianOpacity = value;
                Invalidate();
            }
        }

        private int radianTextOpacity = 220;
        /// <summary>
        /// 圆弧文字透明度(0-255)
        /// </summary>
        [DefaultValue(220)]
        [Description("圆弧文字透明度(0-255)(默认220)")]
        public int RadianTextOpacity {
            get { return radianTextOpacity; }
            set {
                if (radianTextOpacity == value || radianTextOpacity < 0 || radianTextOpacity > 255)
                    return;
                radianTextOpacity = value;
                Invalidate();
            }
        }

        private int radianWidth = 36;
        /// <summary>
        /// 圆弧宽度
        /// </summary>
        [DefaultValue(36)]
        [Description("圆弧宽度(默认36)")]
        public int RadianWidth {
            get { return radianWidth; }
            set {
                if (radianWidth == value || value < 0)
                    return;
                radianWidth = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private int radianWidthShakeLargen = 10;
        /// <summary>
        /// 圆弧宽度震动时放大值(默认10)
        /// </summary>
        [DefaultValue(10)]
        [Description("圆弧宽度震动时放大值(默认10)")]
        public int RadianWidthShakeLargen {
            get { return radianWidthShakeLargen; }
            set {
                if (radianWidthShakeLargen == value || value < 0)
                    return;
                radianWidthShakeLargen = value;
                InitializeRectangle();
                Invalidate();
            }
        }

        private int radianShakeTime = 350;
        /// <summary>
        /// 圆弧震动动画播放的总时间(默认350毫秒)
        /// </summary>
        [DefaultValue(350)]
        [Description("圆弧震动动画播放的总时间(默认350毫秒)")]
        public int RadianShakeTime {
            get {
                return radianShakeTime;
            }
            set {
                if (radianShakeTime == value || value < 1)
                    return;
                radianShakeTime = value;
                if (!DesignMode) {
                    for (int i = 0; i < Items.Count; i++) {
                        Items[i].AnimationShake.Options.AllTransformTime = value;
                    }
                }
            }
        }

        private bool radianIsRotate = false;
        /// <summary>
        /// 圆弧是否旋转动画
        /// </summary>
        [DefaultValue(false)]
        [Description("圆弧是否旋转动画")]
        public bool RadianIsRotate {
            get { return radianIsRotate; }
            set {
                if (radianIsRotate == value)
                    return;
                radianIsRotate = value;

                if (!Enabled)
                    return;

                if (!DesignMode) {
                    if (value) {
                        InitializeRadianAnimation();
                    } else {
                        UnInitializeRadianAnimation();
                    }
                }
            }
        }

        private int radianRotateTime = 1000;
        /// <summary>
        /// 圆弧旋转动画播放的总时间(默认1000毫秒)
        /// </summary>
        [DefaultValue(1000)]
        [Description("圆弧旋转动画播放的总时间(默认1000毫秒)")]
        public int RadianRotateTime {
            get { return radianRotateTime; }
            set {
                if (radianRotateTime == value || value < 1)
                    return;
                radianRotateTime = value;

                if (!DesignMode) {
                    for (int i = 0; i < Items.Count; i++) {
                        Items[i].AnimationRadian.Options.AllTransformTime = value;
                    }
                }
            }
        }

        private RadianMenuItemCollection radianMenuItemCollection;
        /// <summary>
        /// 圆弧选项配置列表
        /// </summary>
        [Description("圆弧选项配置列表")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public RadianMenuItemCollection Items {
            get {
                if (radianMenuItemCollection == null)
                    radianMenuItemCollection = new RadianMenuItemCollection(this);
                return radianMenuItemCollection;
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
                return new Size(450, 450);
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
        /// 选中圆弧选项
        /// </summary>
        private RadianMenuItem selectedItem = null;

        /// <summary>
        /// 缩放动画对象
        /// </summary>
        private AnimationTimer animationZoon = null;

        /// <summary>
        /// 控件缩放状态
        /// </summary>
        private RadianZoonStates radianZoonState = RadianZoonStates.Max;

        /// <summary>
        /// 圆弧背景色
        /// </summary>
        private SolidBrush radian_sb = new SolidBrush(Color.White);

        /// <summary>
        /// 圆弧文本颜色
        /// </summary>
        private SolidBrush text_sb = new SolidBrush(Color.White);

        /// <summary>
        /// 文本格式
        /// </summary>
        private StringFormat text_sf = new StringFormat() { FormatFlags = StringFormatFlags.NoClip, Trimming = StringTrimming.None, Alignment = StringAlignment.Center };

        #endregion

        public RadianMenuExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);

            if (!DesignMode) {
                animationZoon = new AnimationTimer(this, new AnimationOptions() { EveryNewTimer = false });
                animationZoon.Animationing += new AnimationTimer.AnimationEventHandler(AnimationZoon_Animationing);
                animationZoon.AnimationEnding += new AnimationTimer.AnimationEventHandler(AnimationZoon_AnimationEnding);
                animationZoon.AnimationType = AnimationTypes.EaseOut;
                animationZoon.Options.EveryNewTimer = false;
            }
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            SmoothingMode sm = g.SmoothingMode;
            TextRenderingHint trh = g.TextRenderingHint;

            Pen activeborder_pen = null;
            if (activatedState) {
                activeborder_pen = new Pen(ActivateColor) { DashStyle = DashStyle.Dash };
            }

            for (int i = Items.Count - 1; i >= 0; i--) {
                if (radianZoonState == RadianZoonStates.Min && i > 0)
                    continue;

                int back_opacity = RadianOpacity;
                int text_opacity = RadianTextOpacity;
                float progress = 100f;
                if ((radianZoonState == RadianZoonStates.Maxing || radianZoonState == RadianZoonStates.Mining) && i > 0) {
                    if (radianZoonState == RadianZoonStates.Maxing) {
                        progress = Items[i].RadianHideProgress;
                    } else if (radianZoonState == RadianZoonStates.Mining) {
                        progress = 100f - Items[i].RadianHideProgress;
                    }
                    back_opacity = (int)(back_opacity / 100f * progress);
                    back_opacity = ControlCommom.VerifyRGB(back_opacity);
                    text_opacity = (int)(text_opacity / 100f * progress);
                    text_opacity = ControlCommom.VerifyRGB(text_opacity);
                }

                radian_sb.Color = Color.FromArgb(back_opacity, Items[i].RadianColor);
                #region 圆弧背景
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(radian_sb, Items[i].RadianPath);
                #region 激活边框
                if (activatedState && activatedStateIndex == i) {
                    g.DrawPath(activeborder_pen, Items[i].RadianPath);
                }
                #endregion

                g.SmoothingMode = sm;
                #endregion

                #region 文本
                if (!string.IsNullOrWhiteSpace(Items[i].Text) && Items[i].TextFont != null) {
                    text_sb.Color = Color.FromArgb(text_opacity, Items[i].TextColor);
                    SizeF str_size = Items[i].TextSize;
                    if (i == 0)//圆心
                    {
                        str_size = new SizeF(str_size.Width + 2f, str_size.Height + 2f);
                        g.DrawString(Items[i].Text, Items[i].TextFont, text_sb, new RectangleF(Items[i].RadianNowRectF.X + (Items[i].RadianNowRectF.Width - str_size.Width) / 2, Items[i].RadianNowRectF.Y + (Items[i].RadianNowRectF.Height - str_size.Height) / 2, str_size.Width, str_size.Height));
                    } else//圆弧
                      {
                        float angle_sum = 0f;
                        double degrees = (2 * Math.PI * Items[i].RadianNormalRectF.Width / 2f + Items[i].RadianNormalWidth / 2f) / 360f;//一度弧长
                        float angle = (float)((float)str_size.Width / Items[i].Text.Length / degrees);//一个字符要旋转的角度

                        g.TranslateTransform(ClientRectangle.Width / 2f, ClientRectangle.Height / 2f);//更改起始坐标
                        g.RotateTransform(90 + Items[i].RadianNowStartAngle);//更改起始角度

                        g.TextRenderingHint = TextRenderingHint.AntiAlias;
                        for (int j = 0; j < Items[i].Text.Length; j++) {
                            angle_sum += angle;
                            g.RotateTransform(angle);
                            g.DrawString(Items[i].Text[j].ToString(), Items[i].TextFont, text_sb, 0, -Items[i].RadianNowRectF.Height / 2 + (Items[i].RadianNowWidth - str_size.Height) / 2, text_sf);
                        }
                        g.TextRenderingHint = trh;

                        g.RotateTransform(-(90 + Items[i].RadianNowStartAngle + angle_sum));
                        g.TranslateTransform(-ClientRectangle.Width / 2f, -ClientRectangle.Height / 2f);//更改起始坐标

                    }
                }

                #endregion
            }

            if (activeborder_pen != null)
                activeborder_pen.Dispose();

        }

        protected override void OnEnter(EventArgs e) {
            base.OnEnter(e);

            if (DesignMode)
                return;

            for (int i = 0; i < Items.Count; i++) {
                activatedState = true;
                activatedStateIndex = i;
                Invalidate();
                break;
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
            if (activatedState) {
                #region Left
                if (keyData == Keys.Left) {
                    if (radianZoonState == RadianZoonStates.Max) {
                        activatedStateIndex--;
                        if (activatedStateIndex < 0) {
                            activatedStateIndex = Items.Count - 1;
                        }
                        Invalidate();
                    }

                    return false;
                }
                #endregion
                #region Right
                else if (keyData == Keys.Right) {
                    if (radianZoonState == RadianZoonStates.Max) {
                        activatedStateIndex++;
                        if (activatedStateIndex > Items.Count - 1) {
                            activatedStateIndex = 0;
                        }
                        Invalidate();
                    }

                    return false;
                }
                #endregion
                #region Up
                else if (keyData == Keys.Up) {
                    if (radianZoonState == RadianZoonStates.Min || radianZoonState == RadianZoonStates.Mining) {
                        if (RadianIsRotate == true) {
                            for (int i = 1; i < Items.Count; i++) {
                                Items[i].AnimationRadian.Stop();
                            }
                        }
                        radianZoonState = RadianZoonStates.Maxing;
                        for (int i = 0; i < Items.Count; i++) {
                            Items[i].RadianHideBeforeRectF = Items[i].RadianNowRectF;
                            Items[i].RadianHideProgress = 0f;
                            animationZoon.Start(AnimationIntervalTypes.Add, 0);
                        }
                    }

                    return false;
                }
                #endregion
                #region Down
                else if (keyData == Keys.Down) {
                    if (radianZoonState == RadianZoonStates.Max || radianZoonState == RadianZoonStates.Maxing) {
                        if (RadianIsRotate == true) {
                            for (int i = 1; i < Items.Count; i++) {
                                Items[i].AnimationRadian.Stop();
                            }
                        }
                        activatedStateIndex = 0;
                        radianZoonState = RadianZoonStates.Mining;
                        for (int i = 0; i < Items.Count; i++) {
                            Items[i].RadianHideBeforeRectF = Items[i].RadianNowRectF;
                            Items[i].RadianHideProgress = 100f;
                        }
                        animationZoon.Start(AnimationIntervalTypes.Add, 0);
                    }

                    return false;
                }
                #endregion
                #region Enter、Space
                else if (keyData == Keys.Enter || keyData == Keys.Space) {
                    OnItemClick(new ItemClickEventArgs() { Item = Items[activatedStateIndex] });

                    return false;
                }
                #endregion
            }

            return base.ProcessDialogKey(keyData);
        }

        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);

            if (DesignMode)
                return;

            if (e.Button == MouseButtons.Right) {
                if (selectedItem != null && selectedItem.Index == 0) {
                    if (RadianIsRotate == true) {
                        for (int i = 1; i < Items.Count; i++) {
                            Items[i].AnimationRadian.Stop();
                        }
                    }
                    bool iszoon = false;
                    if (radianZoonState == RadianZoonStates.Max || radianZoonState == RadianZoonStates.Maxing) {
                        radianZoonState = RadianZoonStates.Mining;
                        iszoon = true;
                    } else if (radianZoonState == RadianZoonStates.Min || radianZoonState == RadianZoonStates.Mining) {
                        radianZoonState = RadianZoonStates.Maxing;
                        iszoon = false;
                    }
                    for (int i = 0; i < Items.Count; i++) {
                        Items[i].RadianHideBeforeRectF = Items[i].RadianNowRectF;
                        Items[i].RadianHideProgress = iszoon ? 100f : 0f;

                    }
                    animationZoon.Start(AnimationIntervalTypes.Add, 0);
                }
            } else {
                if (selectedItem != null) {
                    OnItemClick(new ItemClickEventArgs() { Item = selectedItem });
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);

            if (DesignMode)
                return;

            for (int i = 0; i < Items.Count; i++) {
                if (radianZoonState != RadianZoonStates.Max && i > 0)
                    return;

                if (Items[i].RadianPath.IsVisible(e.Location))//鼠标进入
                {
                    if (Items[i].RadianMoveState == RadianMoveStates.Leave) {
                        selectedItem = Items[i];
                        if (RadianIsRotate == true && i > 0) {
                            Items[i].AnimationRadian.Suspend();
                        }

                        Items[i].RadianMoveState = RadianMoveStates.EnterAnimation;

                        Items[i].AnimationShake.AnimationType = AnimationTypes.ElasticOut;
                        Items[i].AnimationShake.Options.AllTransformTime = RadianShakeTime;
                        Items[i].AnimationShake.Start(AnimationIntervalTypes.Add, Items[i].AnimationShake.AnimationUsedTime);
                    }
                } else//鼠标离开
                  {
                    if (Items[i].RadianMoveState == RadianMoveStates.Enter || Items[i].RadianMoveState == RadianMoveStates.EnterAnimation) {
                        if (selectedItem != null && selectedItem.Equals(Items[i]))
                            selectedItem = null;
                        Items[i].RadianMoveState = RadianMoveStates.LeaveAnimation;

                        if (RadianIsRotate == true && i > 0) {
                            Items[i].AnimationRadian.Continue();
                        }

                        Items[i].AnimationShake.AnimationType = AnimationTypes.BackIn;
                        Items[i].AnimationShake.Options.AllTransformTime = RadianShakeTime;
                        Items[i].AnimationShake.Start(AnimationIntervalTypes.Subtrac, Items[i].AnimationShake.AnimationUsedTime);
                    }
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);

            if (DesignMode)
                return;

            selectedItem = null;
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            InitializeRectangle();
        }

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing) {
            if (disposing) {
                if (animationZoon != null)
                    animationZoon.Dispose();
                if (radian_sb != null)
                    radian_sb.Dispose();
                if (text_sb != null)
                    text_sb.Dispose();
                if (text_sf != null)
                    text_sf.Dispose();
                for (int i = 0; i < Items.Count; i++) {
                    if (Items[i].AnimationShake != null)
                        Items[i].AnimationShake.Dispose();

                    if (Items[i].AnimationRadian != null)
                        Items[i].AnimationRadian.Dispose();

                    if (Items[i].RadianPath != null)
                        Items[i].RadianPath.Dispose();

                    if (Items[i].TextFont != null)
                        Items[i].TextFont.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        #endregion

        #region 虚方法

        protected virtual void OnItemClick(ItemClickEventArgs e) {
            if (itemClick != null) {
                itemClick(this, e);
            }
        }

        #endregion

        #region 私有方法

        #region 动画

        /// <summary>
        /// 震动动画进行中
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        protected void AnimationShake_Animationing(object sender, AnimationEventArgs e) {
            RadianMenuItem rmi = (RadianMenuItem)e.Data;
            float w = (float)(rmi.RadianNormalRectF.Width + RadianWidthShakeLargen * e.ProgressValue * 2);
            float h = (float)(rmi.RadianNormalRectF.Height + RadianWidthShakeLargen * e.ProgressValue * 2);
            float x = (ClientRectangle.Width - w) / 2f;
            float y = (ClientRectangle.Height - h) / 2f;
            rmi.RadianNowRectF = new RectangleF(x, y, w, h);
            float v = (float)(RadianWidthShakeLargen * e.ProgressValue * 2);
            rmi.RadianNowWidth = (int)(rmi.RadianNormalWidth + v);

            if (rmi.Index == 0) {
                GraphicsPath gp_out = new GraphicsPath();
                gp_out.AddEllipse(rmi.RadianNowRectF);
                GraphicsPath gp_dis = rmi.RadianPath;
                rmi.RadianPath = gp_out;
                gp_dis.Dispose();
            } else {
                GraphicsPath gp_out = new GraphicsPath();
                GraphicsPath gp_in = new GraphicsPath();
                gp_out.AddArc(rmi.RadianNowRectF.X, rmi.RadianNowRectF.Y, rmi.RadianNowRectF.Width, rmi.RadianNowRectF.Height, rmi.RadianNowStartAngle, rmi.RadianSweepAngle);
                gp_in.AddArc(rmi.RadianNowRectF.X + rmi.RadianNowWidth, rmi.RadianNowRectF.Y + rmi.RadianNowWidth, rmi.RadianNowRectF.Width - rmi.RadianNowWidth * 2, rmi.RadianNowRectF.Height - rmi.RadianNowWidth * 2, rmi.RadianNowStartAngle, rmi.RadianSweepAngle);
                gp_in.Reverse();
                gp_out.AddPath(gp_in, true);
                gp_out.CloseFigure();
                GraphicsPath gp_dis = rmi.RadianPath;
                rmi.RadianPath = gp_out;
                gp_dis.Dispose();
            }
            Invalidate();
        }

        /// <summary>
        /// 震动动画结束
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        protected void AnimationShake_AnimationEnding(object sender, AnimationEventArgs e) {
            RadianMenuItem rmi = (RadianMenuItem)e.Data;
            if (rmi.RadianMoveState == RadianMoveStates.LeaveAnimation) {
                rmi.RadianMoveState = RadianMoveStates.Leave;
            } else if (rmi.RadianMoveState == RadianMoveStates.EnterAnimation) {
                rmi.RadianMoveState = RadianMoveStates.Enter;
            }
        }

        /// <summary>
        /// 旋转动画进行中
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        protected void AnimationRadian_Animationing(object sender, AnimationEventArgs e) {
            RadianMenuItem rmi = (RadianMenuItem)e.Data;
            if (rmi.RadianMoveState == RadianMoveStates.Leave) {
                float original = 0f;
                if (rmi.RadianRotateValue < 0)//旋转方向
                {
                    original = rmi.AnimationRadian.Options.AllTransformValue < 0 ? rmi.RadianStartAngle : rmi.RadianStartAngle + rmi.RadianRotateValue;
                } else {
                    original = rmi.AnimationRadian.Options.AllTransformValue > 0 ? rmi.RadianStartAngle : rmi.RadianStartAngle + rmi.RadianRotateValue;
                }
                rmi.RadianNowStartAngle = (float)(original + e.AllTransformValue * e.ProgressValue);


                GraphicsPath gp_out = new GraphicsPath();
                GraphicsPath gp_in = new GraphicsPath();
                gp_out.AddArc(rmi.RadianNormalRectF.X, rmi.RadianNormalRectF.Y, rmi.RadianNormalRectF.Width, rmi.RadianNormalRectF.Height, rmi.RadianNowStartAngle, rmi.RadianSweepAngle);
                gp_in.AddArc(rmi.RadianNormalRectF.X + rmi.RadianNormalWidth, rmi.RadianNormalRectF.Y + rmi.RadianNormalWidth, rmi.RadianNormalRectF.Width - rmi.RadianNormalWidth * 2, rmi.RadianNormalRectF.Height - rmi.RadianNormalWidth * 2, rmi.RadianNowStartAngle, rmi.RadianSweepAngle);
                gp_in.Reverse();
                gp_out.AddPath(gp_in, true);
                gp_out.CloseFigure();
                GraphicsPath gp_dis = rmi.RadianPath;
                rmi.RadianPath = gp_out;
                gp_dis.Dispose();
                Invalidate();
            }
        }

        /// <summary>
        /// 旋转动画间隔重复事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        protected void AnimationRadian_AnimationRepetition(object sender, AnimationEventArgs e) {
            RadianMenuItem rmi = (RadianMenuItem)e.Data;
            rmi.AnimationRadian.Options.AllTransformValue = -1 * rmi.AnimationRadian.Options.AllTransformValue;
        }

        /// <summary>
        /// 缩放动画事件事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        protected void AnimationZoon_Animationing(object sender, AnimationEventArgs e) {
            for (int i = 1; i < Items.Count; i++) {
                float w = 0f;
                float h = 0f;
                if (radianZoonState == RadianZoonStates.Maxing) {
                    w = (float)(Items[i].RadianHideBeforeRectF.Width + (Items[i].RadianNormalRectF.Width - Items[i].RadianHideBeforeRectF.Width) * e.ProgressValue);
                    h = (float)(Items[i].RadianHideBeforeRectF.Height + (Items[i].RadianNormalRectF.Height - Items[i].RadianHideBeforeRectF.Height) * e.ProgressValue);
                } else if (radianZoonState == RadianZoonStates.Mining) {
                    w = (float)(Items[i].RadianHideBeforeRectF.Width - (Items[i].RadianHideBeforeRectF.Width - Items[i].RadianHideRectF.Width) * e.ProgressValue);
                    h = (float)(Items[i].RadianHideBeforeRectF.Height - (Items[i].RadianHideBeforeRectF.Height - Items[i].RadianHideRectF.Height) * e.ProgressValue);
                }
                float x = (ClientRectangle.Width - w) / 2f;
                float y = (ClientRectangle.Height - h) / 2f;
                Items[i].RadianNowRectF = new RectangleF(x, y, w, h);
                Items[i].RadianNowWidth = Items[i].RadianNormalWidth;

                GraphicsPath gp_out = new GraphicsPath();
                GraphicsPath gp_in = new GraphicsPath();
                gp_out.AddArc(Items[i].RadianNowRectF.X, Items[i].RadianNowRectF.Y, Items[i].RadianNowRectF.Width, Items[i].RadianNowRectF.Height, Items[i].RadianNowStartAngle, Items[i].RadianSweepAngle);
                gp_in.AddArc(Items[i].RadianNowRectF.X + Items[i].RadianNowWidth, Items[i].RadianNowRectF.Y + Items[i].RadianNowWidth, Items[i].RadianNowRectF.Width - Items[i].RadianNowWidth * 2, Items[i].RadianNowRectF.Height - Items[i].RadianNowWidth * 2, Items[i].RadianNowStartAngle, Items[i].RadianSweepAngle);
                gp_in.Reverse();
                gp_out.AddPath(gp_in, true);
                gp_out.CloseFigure();
                GraphicsPath gp_dis = Items[i].RadianPath;
                Items[i].RadianPath = gp_out;
                gp_dis.Dispose();
                Items[i].RadianHideProgress = (float)(e.ProgressValue * 100);

            }
            Invalidate();
        }

        /// <summary>
        /// 缩放动画结束
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        protected void AnimationZoon_AnimationEnding(object sender, AnimationEventArgs e) {
            if (radianZoonState == RadianZoonStates.Mining) {
                radianZoonState = RadianZoonStates.Min;
            } else if (radianZoonState == RadianZoonStates.Maxing) {
                if (RadianIsRotate == true) {
                    for (int i = 1; i < Items.Count; i++) {
                        Items[i].AnimationRadian.Start(AnimationIntervalTypes.Add, 0);
                    }
                }
                radianZoonState = RadianZoonStates.Max;
            }
        }

        #endregion

        /// <summary>
        /// 初始化圆弧控件大小位置
        /// </summary>
        private void InitializeRectangle() {
            float client_width = ClientRectangle.Width;
            float client_height = ClientRectangle.Height;
            float diameter = CircleRadius * 2;//直径

            for (int i = 0; i < Items.Count; i++) {
                Items[i].Index = i;
                #region 圆心
                if (i == 0) {
                    float w = diameter;
                    float h = diameter;
                    float x = (client_width - w) / 2f;
                    float y = (client_height - h) / 2f;

                    float max_w = w + (float)RadianWidthShakeLargen * 2;
                    float max_h = h + (float)RadianWidthShakeLargen * 2;
                    float max_x = (client_width - max_w) / 2f;
                    float max_y = (client_height - max_h) / 2f;

                    Items[i].RadianNormalRectF = new RectangleF(x, y, w, h);
                    Items[i].RadianMaxRectF = new RectangleF(max_x, max_y, max_w, max_h);
                    Items[i].RadianNowRectF = Items[i].RadianNormalRectF;

                    GraphicsPath gp_out = new GraphicsPath();
                    gp_out.AddEllipse(Items[i].RadianNormalRectF);
                    Items[i].RadianPath = gp_out;
                }
                #endregion
                #region 圆弧
                else {
                    float w = diameter + (float)RadianWidth * 2 * i;
                    float h = diameter + (float)RadianWidth * 2 * i;
                    float x = (client_width - w) / 2f;
                    float y = (client_height - h) / 2f;

                    float max_w = w + (float)RadianWidthShakeLargen * 2;
                    float max_h = h + (float)RadianWidthShakeLargen * 2;
                    float max_x = (client_width - max_w) / 2f;
                    float max_y = (client_height - max_h) / 2f;

                    Items[i].RadianNormalRectF = new RectangleF(x, y, w, h);
                    Items[i].RadianMaxRectF = new RectangleF(max_x, max_y, max_w, max_h);
                    Items[i].RadianHideRectF = new RectangleF(Items[0].RadianNormalRectF.X, Items[0].RadianNormalRectF.Y, Items[0].RadianNormalRectF.Width, Items[0].RadianNormalRectF.Height);
                    Items[i].RadianNowRectF = Items[i].RadianNormalRectF;

                    Items[i].RadianNormalWidth = RadianWidth;
                    Items[i].RadianMaxWidth = RadianWidth + RadianWidthShakeLargen * 2;
                    Items[i].RadianNowWidth = RadianWidth;
                    Items[i].RadianNowStartAngle = Items[i].RadianStartAngle;

                    GraphicsPath gp_out = new GraphicsPath();
                    GraphicsPath gp_in = new GraphicsPath();
                    gp_out.AddArc(Items[i].RadianNormalRectF.X, Items[i].RadianNormalRectF.Y, Items[i].RadianNormalRectF.Width, Items[i].RadianNormalRectF.Height, Items[i].RadianNowStartAngle, Items[i].RadianSweepAngle);
                    gp_in.AddArc(Items[i].RadianNormalRectF.X + Items[i].RadianNormalWidth, Items[i].RadianNormalRectF.Y + Items[i].RadianNormalWidth, Items[i].RadianNormalRectF.Width - Items[i].RadianNormalWidth * 2, Items[i].RadianNormalRectF.Height - Items[i].RadianNormalWidth * 2, Items[i].RadianNowStartAngle, Items[i].RadianSweepAngle);
                    gp_in.Reverse();
                    gp_out.AddPath(gp_in, true);
                    gp_out.CloseFigure();
                    Items[i].RadianPath = gp_out;
                }
                #endregion
                #region
                if (!DesignMode) {
                    if (Items[i].AnimationShake == null) {
                        Items[i].AnimationShake = new AnimationTimer(this, new AnimationOptions());
                        Items[i].AnimationShake.Options.Data = Items[i];
                        Items[i].AnimationShake.Animationing += new AnimationTimer.AnimationEventHandler(AnimationShake_Animationing);
                        Items[i].AnimationShake.AnimationEnding += new AnimationTimer.AnimationEventHandler(AnimationShake_AnimationEnding);
                    }
                }
                #endregion
            }
            InitializeText();
        }

        /// <summary>
        /// 初始化圆弧文本
        /// </summary>
        private void InitializeText() {
            Graphics g = CreateGraphics();
            for (int i = 0; i < Items.Count; i++) {
                Items[i].TextSize = g.MeasureString(Items[i].Text, Items[i].TextFont);
            }
            g.Dispose();
        }

        /// <summary>
        /// 加载旋转动画
        /// </summary>
        private void InitializeRadianAnimation() {
            for (int i = 1; i < Items.Count; i++) {
                if (Items[i].RadianRotateValue != 0) {
                    Items[i].AnimationRadian = new AnimationTimer(this, new AnimationOptions() { EveryNewTimer = false });
                    Items[i].AnimationRadian.Animationing += new AnimationTimer.AnimationEventHandler(AnimationRadian_Animationing);
                    Items[i].AnimationRadian.AnimationRepetition += new AnimationTimer.AnimationEventHandler(AnimationRadian_AnimationRepetition);

                    Items[i].AnimationRadian.Options.AnimationTimerType = AnimationTimerTypes.AlwaysRepeatAnimation;
                    Items[i].AnimationRadian.Options.Data = Items[i];
                    Items[i].AnimationRadian.Options.AllTransformValue = Items[i].RadianRotateValue;
                    Items[i].AnimationRadian.Options.AllTransformTime = RadianRotateTime;
                    Items[i].AnimationRadian.AnimationType = AnimationTypes.UniformMotion;
                    Items[i].AnimationRadian.Options.EveryNewTimer = false;
                    Items[i].AnimationRadian.Start(AnimationIntervalTypes.Add, 0);
                }
            }
        }

        /// <summary>
        /// 卸载旋转动画
        /// </summary>
        private void UnInitializeRadianAnimation() {
            for (int i = 1; i < Items.Count; i++) {
                if (Items[i].RadianRotateValue != 0) {
                    if (Items[i].AnimationRadian != null) {
                        Items[i].AnimationRadian.Dispose();
                        Items[i].AnimationRadian = null;
                    }
                }
            }
        }

        #endregion

        #region 类

        /// <summary>
        /// 圆弧选项集合
        /// </summary>
        [Description("圆弧选项集合")]
        [Editor(typeof(CollectionEditorExt), typeof(UITypeEditor))]
        public sealed class RadianMenuItemCollection : IList, ICollection, IEnumerable {
            private ArrayList radianMenuItemList = new ArrayList();
            private RadianMenuExt owner;

            public RadianMenuItemCollection(RadianMenuExt owner) {
                this.owner = owner;
            }

            #region IEnumerable

            public IEnumerator GetEnumerator() {
                RadianMenuItem[] listArray = new RadianMenuItem[radianMenuItemList.Count];
                for (int index = 0; index < listArray.Length; ++index) {
                    listArray[index] = (RadianMenuItem)radianMenuItemList[index];
                }
                return listArray.GetEnumerator();
            }

            #endregion

            #region ICollection

            public void CopyTo(Array array, int index) {
                for (int i = 0; i < Count; i++) {
                    array.SetValue(radianMenuItemList[i], i + index);
                }
            }

            public int Count {
                get {
                    return radianMenuItemList.Count;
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
                if (!(value is RadianMenuItem)) {
                    throw new ArgumentException("RadianMenuItem");
                }
                return Add((RadianMenuItem)value);
            }

            public int Add(RadianMenuItem item) {
                if (item == null) {
                    throw new ArgumentNullException("item");
                }

                radianMenuItemList.Add(item);
                owner.InitializeRectangle();
                owner.Invalidate();
                return Count - 1;
            }

            public void Clear() {
                for (int i = 0; i < Count; i++) {
                    RadianMenuItem item = (RadianMenuItem)radianMenuItemList[i];
                    if (item.AnimationShake != null) {
                        item.AnimationShake.Dispose();
                        item.AnimationShake = null;
                    }
                    if (item.AnimationRadian != null) {
                        item.AnimationRadian.Dispose();
                        item.AnimationRadian = null;
                    }
                    if (item.RadianPath != null) {
                        item.RadianPath.Dispose();
                        item.RadianPath = null;
                    }
                    if (item.TextFont != null) {
                        item.TextFont.Dispose();
                        item.TextFont = null;
                    }
                }
                radianMenuItemList.Clear();
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public bool Contains(object value) {
                if (value == null)
                    throw new ArgumentNullException("value");
                return IndexOf(value) != -1;
            }

            bool IList.Contains(object item) {
                if (item is RadianMenuItem) {
                    return Contains((RadianMenuItem)item);
                }
                return false;
            }

            public int IndexOf(object item) {
                if (item is RadianMenuItem) {
                    return radianMenuItemList.IndexOf(item);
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
                if (!(value is RadianMenuItem)) {
                    throw new ArgumentException("RadianMenuItem");
                }

                RadianMenuItem item = (RadianMenuItem)value;
                if (item.AnimationShake != null) {
                    item.AnimationShake.Dispose();
                    item.AnimationShake = null;
                }
                if (item.AnimationRadian != null) {
                    item.AnimationRadian.Dispose();
                    item.AnimationRadian = null;
                }
                if (item.RadianPath != null) {
                    item.RadianPath.Dispose();
                    item.RadianPath = null;
                }
                if (item.TextFont != null) {
                    item.TextFont.Dispose();
                    item.TextFont = null;
                }
                radianMenuItemList.Remove(item);
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public void Remove(RadianMenuItem item) {
                if (item.AnimationShake != null) {
                    item.AnimationShake.Dispose();
                    item.AnimationShake = null;
                }
                if (item.AnimationRadian != null) {
                    item.AnimationRadian.Dispose();
                    item.AnimationRadian = null;
                }
                if (item.RadianPath != null) {
                    item.RadianPath.Dispose();
                    item.RadianPath = null;
                }
                if (item.TextFont != null) {
                    item.TextFont.Dispose();
                    item.TextFont = null;
                }
                radianMenuItemList.Remove(item);
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public void RemoveAt(int index) {
                RadianMenuItem item = (RadianMenuItem)radianMenuItemList[index];
                if (item.AnimationShake != null) {
                    item.AnimationShake.Dispose();
                    item.AnimationShake = null;
                }
                if (item.AnimationRadian != null) {
                    item.AnimationRadian.Dispose();
                    item.AnimationRadian = null;
                }
                if (item.RadianPath != null) {
                    item.RadianPath.Dispose();
                    item.RadianPath = null;
                }
                if (item.TextFont != null) {
                    item.TextFont.Dispose();
                    item.TextFont = null;
                }
                radianMenuItemList.RemoveAt(index);
                owner.InitializeRectangle();
                owner.Invalidate();
            }

            public RadianMenuItem this[int index] {
                get {
                    return (RadianMenuItem)radianMenuItemList[index];
                }
                set {
                    radianMenuItemList[index] = value;
                }
            }

            object IList.this[int index] {
                get {
                    return radianMenuItemList[index];
                }
                set {
                    radianMenuItemList[index] = (RadianMenuItem)value;
                }
            }

            #endregion

        }

        /// <summary>
        /// 圆弧选项
        /// </summary>
        [Description("圆弧选项")]
        public class RadianMenuItem {
            private int index = -1;
            /// <summary>
            /// 当前圆弧索引
            /// </summary>
            [Browsable(false)]
            [DefaultValue(-1)]
            [Description("当前圆弧索引")]
            public int Index {
                get { return index; }
                set {
                    if (index == value)
                        return;
                    index = value;
                }
            }

            private AnimationTimer animationShake = null;
            /// <summary>
            /// 震动动画对象
            /// </summary>
            [Browsable(false)]
            [DefaultValue(null)]
            [Description("震动动画对象")]
            public AnimationTimer AnimationShake {
                get { return animationShake; }
                set {
                    if (animationShake == value)
                        return;
                    animationShake = value;
                }
            }

            private AnimationTimer animationRadian = null;
            /// <summary>
            /// 旋转动画对象
            /// </summary>
            [Browsable(false)]
            [DefaultValue(null)]
            [Description("旋转动画对象")]
            public AnimationTimer AnimationRadian {
                get { return animationRadian; }
                set {
                    if (animationRadian == value)
                        return;
                    animationRadian = value;
                }
            }

            private RectangleF radianNormalRectF;
            /// <summary>
            /// 圆弧选项默认Rect
            /// </summary>
            [Browsable(false)]
            [Description("圆弧选项默认Rect")]
            public RectangleF RadianNormalRectF {
                get { return radianNormalRectF; }
                set {
                    if (radianNormalRectF == value)
                        return;
                    radianNormalRectF = value;
                }
            }

            private RectangleF radianMaxRectF;
            /// <summary>
            /// 圆弧选项最大Rect
            /// </summary>
            [Browsable(false)]
            [Description("圆弧选项最大Rect")]
            public RectangleF RadianMaxRectF {
                get { return radianMaxRectF; }
                set {
                    if (radianMaxRectF == value)
                        return;
                    radianMaxRectF = value;
                }
            }

            private RectangleF radianHideRectF;
            /// <summary>
            /// 圆弧选项隐藏Rect
            /// </summary>
            [Browsable(false)]
            [Description("圆弧选项隐藏Rect")]
            public RectangleF RadianHideRectF {
                get { return radianHideRectF; }
                set {
                    if (radianHideRectF == value)
                        return;
                    radianHideRectF = value;
                }
            }

            private RectangleF radianHideBeforeRectF;
            /// <summary>
            /// 圆弧选项隐藏前Rect
            /// </summary>
            [Browsable(false)]
            [Description("圆弧选项隐藏前Rect")]
            public RectangleF RadianHideBeforeRectF {
                get { return radianHideBeforeRectF; }
                set {
                    if (radianHideBeforeRectF == value)
                        return;
                    radianHideBeforeRectF = value;
                }
            }

            private RectangleF radianNowRectF;
            /// <summary>
            /// 圆弧选项当前Rect
            /// </summary>
            [Browsable(false)]
            [Description("圆弧选项当前Rect")]
            public RectangleF RadianNowRectF {
                get { return radianNowRectF; }
                set {
                    if (radianNowRectF == value)
                        return;
                    radianNowRectF = value;
                }
            }

            private float radianHideProgress = 100f;
            /// <summary>
            /// 圆弧选项隐藏过程进度
            /// </summary>
            [Browsable(false)]
            [DefaultValue(100f)]
            [Description("圆弧选项隐藏过程进度")]
            public float RadianHideProgress {
                get { return radianHideProgress; }
                set {
                    if (radianHideProgress == value)
                        return;
                    radianHideProgress = value;
                }
            }

            private GraphicsPath radianPath = new GraphicsPath();
            /// <summary>
            /// 圆弧选项Path
            /// </summary>
            [Browsable(false)]
            [Description("圆弧选项Path")]
            public GraphicsPath RadianPath {
                get { return radianPath; }
                set {
                    if (radianPath == value)
                        return;
                    radianPath = value;
                }
            }

            private RadianMoveStates radianMoveState = RadianMoveStates.Leave;
            /// <summary>
            /// 圆弧选项鼠标状态
            /// </summary>
            [Browsable(false)]
            [Description("圆弧选项鼠标状态")]
            public RadianMoveStates RadianMoveState {
                get { return radianMoveState; }
                set {
                    if (radianMoveState == value)
                        return;
                    radianMoveState = value;
                }
            }

            private string text = "";
            /// <summary>
            /// 圆弧选项文本
            /// </summary>
            [Browsable(true)]
            [DefaultValue("")]
            [Description("圆弧选项文本")]
            public string Text {
                get { return text; }
                set {
                    if (text == value || value == null)
                        return;
                    text = value;
                }
            }

            private Font textFont = new Font("幼圆", 12, FontStyle.Bold);
            /// <summary>
            /// 文本字体
            /// </summary>
            [Browsable(true)]
            [DefaultValue(typeof(Font), "幼圆, 12pt, style=Bold")]
            [Description("文本字体")]
            public Font TextFont {
                get {
                    if (textFont == null)
                        textFont = new Font("幼圆", 12, FontStyle.Bold);
                    return textFont;
                }
                set {
                    if (textFont == value)
                        return;
                    textFont = value;
                }
            }

            private SizeF textSize = SizeF.Empty;
            /// <summary>
            /// 文本大小
            /// </summary>
            [Browsable(false)]
            [DefaultValue(typeof(Font), "0,0")]
            [Description("文本大小")]
            public SizeF TextSize {
                get {
                    return textSize;
                }
                set {
                    if (textSize == value)
                        return;
                    textSize = value;
                }
            }

            private Color textColor = Color.White;
            /// <summary>
            /// 文本字体颜色
            /// </summary>
            [Browsable(true)]
            [DefaultValue(typeof(Color), "White")]
            [Description("文本字体颜色")]
            public Color TextColor {
                get { return textColor; }
                set {
                    if (textColor == value)
                        return;
                    textColor = value;
                }
            }

            private Color radianColor = Color.YellowGreen;
            /// <summary>
            /// 圆弧颜色
            /// </summary>
            [Browsable(true)]
            [DefaultValue(typeof(Color), "YellowGreen")]
            [Description("圆弧颜色")]
            public Color RadianColor {
                get { return radianColor; }
                set {
                    if (radianColor == value)
                        return;
                    radianColor = value;
                }
            }

            private float radianStartAngle = 0f;
            /// <summary>
            ///  圆弧开始角度
            /// </summary>
            [Browsable(true)]
            [DefaultValue(0f)]
            [Description("圆弧开始角度")]
            public float RadianStartAngle {
                get { return radianStartAngle; }
                set {
                    if (radianStartAngle == value || value < -360 || value > 360)
                        return;
                    radianStartAngle = value;
                }
            }

            private float radianSweepAngle = 90f;
            /// <summary>
            /// 圆弧从 RadianStartAngle 参数到圆弧的结束点沿顺时针方向度量的角（以度为单位）。
            /// </summary>
            [Browsable(true)]
            [DefaultValue(90f)]
            [Description("圆弧从 RadianStartAngle 参数到圆弧的结束点沿顺时针方向度量的角（以度为单位）。")]
            public float RadianSweepAngle {
                get { return radianSweepAngle; }
                set {
                    if (radianSweepAngle == value || value < -360 || value > 360)
                        return;
                    radianSweepAngle = value;
                }
            }

            private int radianRotateValue = 0;
            /// <summary>
            /// 圆弧要旋转的角度(-180至180)
            /// </summary>
            [Browsable(true)]
            [DefaultValue(0)]
            [Description("弧度要旋转的角度(-180至180)(默认0)")]
            public int RadianRotateValue {
                get { return radianRotateValue; }
                set {
                    if (radianRotateValue == value || value < -180 || value > 180)
                        return;
                    radianRotateValue = value;
                }
            }

            private float radianNowStartAngle;
            /// <summary>
            /// 当前圆弧开始角度
            /// </summary>
            [Browsable(false)]
            [Description("当前圆弧开始角度")]
            public float RadianNowStartAngle {
                get { return radianNowStartAngle; }
                set {
                    if (radianNowStartAngle == value || value < -360 || value > 360)
                        return;
                    radianNowStartAngle = value;
                }
            }

            private int radianNormalWidth;
            /// <summary>
            /// 圆弧默认宽度
            /// </summary>
            [Browsable(false)]
            [Description("圆弧默认宽度")]
            public int RadianNormalWidth {
                get { return radianNormalWidth; }
                set {
                    if (radianNormalWidth == value)
                        return;
                    radianNormalWidth = value;
                }
            }

            private int radianMaxWidth;
            /// <summary>
            /// 圆弧最大宽度
            /// </summary>
            [Browsable(false)]
            [Description("圆弧最大宽度")]
            public int RadianMaxWidth {
                get { return radianMaxWidth; }
                set {
                    if (radianMaxWidth == value)
                        return;
                    radianMaxWidth = value;
                }
            }

            private int radianNowWidth;
            /// <summary>
            /// 当前圆弧宽度
            /// </summary>
            [Browsable(false)]
            [Description("当前圆弧宽度")]
            public int RadianNowWidth {
                get { return radianNowWidth; }
                set {
                    if (radianNowWidth == value)
                        return;
                    radianNowWidth = value;
                }
            }
        }

        /// <summary>
        /// 圆弧选项单击事件参数
        /// </summary>
        [Description("圆弧选项单击事件参数")]
        public class ItemClickEventArgs : EventArgs {
            /// <summary>
            /// 圆弧选项
            /// </summary>
            [Description("圆弧选项")]
            public RadianMenuItem Item { get; set; }
        }

        #endregion

        #region 枚举
        /// <summary>
        /// 圆弧选项鼠标状态
        /// </summary>
        [Description("圆弧选项鼠标状态")]
        public enum RadianMoveStates {
            /// <summary>
            /// 光标已离开可视区
            /// </summary>
            Leave,
            /// <summary>
            /// 光标已离开可视区(动画还在进行中)
            /// </summary>
            LeaveAnimation,
            /// <summary>
            /// 光标已进入可视区
            /// </summary>
            Enter,
            /// <summary>
            /// 光标已进入可视区(动画还在进行中)
            /// </summary>
            EnterAnimation
        }

        /// <summary>
        /// 控件缩放状态
        /// </summary>
        [Description("控件缩放状态")]
        public enum RadianZoonStates {
            /// <summary>
            /// 已最大化
            /// </summary>
            Max,
            /// <summary>
            /// 最大化中
            /// </summary>
            Maxing,
            /// <summary>
            /// 已最小化
            /// </summary>
            Min,
            /// <summary>
            /// 最小化中
            /// </summary>
            Mining
        }
        #endregion
    }

}
