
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
    /// TabControl美化扩展
    /// </summary>
    [ToolboxItem(true)]
    [Description("TabControl美化扩展")]
    public class TabControlExt : TabControl {

        #region 新增属性

        private Color backColor = Color.White;
        /// <summary>
        /// TabContorl背景颜色
        /// </summary>
        [Browsable(true)]
        [EditorBrowsable(EditorBrowsableState.Always)]
        [Description("TabContorl背景颜色")]
        [DefaultValue(typeof(Color), "White")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public override Color BackColor {
            get { return backColor; }
            set {
                if (backColor == value)
                    return;
                backColor = value;
                Invalidate(true);
            }
        }

        private Color tabPageBorderColor = Color.FromArgb(153, 204, 153);
        /// <summary>
        /// TabContorl边框色
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 153")]
        [Description("TabContorl边框色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TabPageBorderColor {
            get { return tabPageBorderColor; }
            set {
                if (tabPageBorderColor == value)
                    return;
                tabPageBorderColor = value;
                Invalidate(true);
            }
        }

        #region 圆角

        private int tabRadiusLeftTop = 0;
        /// <summary>
        /// 左上角圆角
        /// </summary>
        [Description("左上角圆角")]
        [DefaultValue(0)]
        public int TabRadiusLeftTop {
            get { return tabRadiusLeftTop; }
            set {
                if (tabRadiusLeftTop == value)
                    return;
                tabRadiusLeftTop = value;
                Invalidate();
            }
        }

        private int tabRadiusRightTop = 0;
        /// <summary>
        /// 右上角圆角
        /// </summary>
        [Description("右上角圆角")]
        [DefaultValue(0)]
        public int TabRadiusRightTop {
            get { return tabRadiusRightTop; }
            set {
                if (tabRadiusRightTop == value)
                    return;
                tabRadiusRightTop = value;
                Invalidate();
            }
        }

        private int tabRadiusRightBottom = 0;
        /// <summary>
        /// 右下角圆角
        /// </summary>
        [Description("右下角圆角")]
        [DefaultValue(0)]
        public int TabRadiusRightBottom {
            get { return tabRadiusRightBottom; }
            set {
                if (tabRadiusRightBottom == value)
                    return;
                tabRadiusRightBottom = value;
                Invalidate();
            }
        }

        private int tabRadiusLeftBottom = 0;
        /// <summary>
        /// 左下角圆角
        /// </summary>
        [Description("左下角圆角")]
        [DefaultValue(0)]
        public int TabRadiusLeftBottom {
            get { return tabRadiusLeftBottom; }
            set {
                if (tabRadiusLeftBottom == value)
                    return;
                tabRadiusLeftBottom = value;
                Invalidate();
            }
        }

        #endregion

        #region Tab选项

        private Color tabBackNormalColor = Color.FromArgb(153, 204, 153);
        /// <summary>
        /// Tab选项背景颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 153")]
        [Description("Tab选项背景颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TabBackNormalColor {
            get { return tabBackNormalColor; }
            set {
                if (tabBackNormalColor == value)
                    return;
                tabBackNormalColor = value;
                Invalidate();
            }
        }

        private Color tabBackSelectedColor = Color.FromArgb(201, 153, 204, 153);
        /// <summary>
        /// Tab选项背景颜色(选中)
        /// </summary>
        [DefaultValue(typeof(Color), "201, 153, 204, 153")]
        [Description("Tab选项背景颜色(选中)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TabBackSelectedColor {
            get { return tabBackSelectedColor; }
            set {
                if (tabBackSelectedColor == value)
                    return;
                tabBackSelectedColor = value;
                Invalidate();
            }
        }

        private Color tabTextNormalColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// Tab选项文本颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("Tab选项文本颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TabTextNormalColor {
            get { return tabTextNormalColor; }
            set {
                if (tabTextNormalColor == value)
                    return;
                tabTextNormalColor = value;
                Invalidate();
            }
        }

        private Color tabTextSelectedColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// Tab选项文本颜色(选中)
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("Tab选项文本颜色(选中)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TabTextSelectedColor {
            get { return tabTextSelectedColor; }
            set {
                if (tabTextSelectedColor == value)
                    return;
                tabTextSelectedColor = value;
                Invalidate();
            }
        }

        private StringAlignment tabTextAlignment = StringAlignment.Near;
        /// <summary>
        /// Tab选项文本对齐方式
        /// </summary>
        [DefaultValue(StringAlignment.Near)]
        [Description("Tab选项文本对齐方式")]
        public StringAlignment TabTextAlignment {
            get { return tabTextAlignment; }
            set {
                if (tabTextAlignment == value)
                    return;
                tabTextAlignment = value;
                Invalidate();
            }
        }

        private bool textVertical = false;
        /// <summary>
        /// Tab选项文本是否垂直
        /// </summary>
        [Description("Tab选项文本是否垂直")]
        [DefaultValue(false)]
        public bool TextVertical {
            get { return textVertical; }
            set {
                if (textVertical == value)
                    return;
                textVertical = value;
                Invalidate();
            }
        }

        private Size tabImageSize = new Size(16, 16);
        /// <summary>
        /// tab选项图标大小
        /// </summary>
        [Description("左下角圆角")]
        [DefaultValue(typeof(Size), "16,16")]
        public Size TabImageSize {
            get { return tabImageSize; }
            set {
                if (tabImageSize == value)
                    return;
                tabImageSize = value;
                Invalidate();
            }
        }

        #endregion

        #region  关闭

        private bool tabCloseShow = false;
        /// <summary>
        /// Tab选项关闭按钮是否显示
        /// </summary>
        [Description("Tab选项关闭按钮是否显示")]
        [DefaultValue(false)]
        public bool TabCloseShow {
            get { return tabCloseShow; }
            set {
                if (tabCloseShow == value)
                    return;
                tabCloseShow = value;
                Invalidate();
            }
        }

        private Size tabCloseSize = new Size(10, 10);
        /// <summary>
        /// Tab关闭按钮Size
        /// </summary>
        [DefaultValue(typeof(Size), "10, 10")]
        [Description("Tab关闭按钮Size")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Size TabCloseSize {
            get { return tabCloseSize; }
            set {
                if (tabCloseSize == value)
                    return;
                tabCloseSize = value;
                Invalidate();
            }
        }
        private Color tabCloseBackColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// Tab关闭按钮背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("Tab关闭按钮背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TabCloseBackColor {
            get { return tabCloseBackColor; }
            set {
                if (tabCloseBackColor == value)
                    return;
                tabCloseBackColor = value;
                Invalidate();
            }
        }

        #endregion

        #endregion

        #region 重写属性

        [DefaultValue(TabDrawMode.OwnerDrawFixed)]
        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new TabDrawMode DrawMode {
            get { return TabDrawMode.OwnerDrawFixed; }
            set { base.DrawMode = TabDrawMode.OwnerDrawFixed; }
        }

        [DefaultValue(TabSizeMode.Fixed)]
        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public new TabSizeMode SizeMode {
            get { return TabSizeMode.Fixed; }
            set { base.SizeMode = TabSizeMode.Fixed; }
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

        protected override Size DefaultSize {
            get {
                return new Size(300, 200);
            }
        }

        #endregion

        #region 字段

        private int tabImageMarginLeft = 4;

        private int pd = 2;

        private int preNextBtnWidth = 40;

        #endregion

        public TabControlExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);

            DrawMode = TabDrawMode.OwnerDrawFixed;
            SizeMode = TabSizeMode.Fixed;
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            #region 绘制所有Tab选项

            SolidBrush back_normal_sb = new SolidBrush(TabBackNormalColor);
            SolidBrush back_selected_sb = new SolidBrush(TabBackSelectedColor);
            SolidBrush text_normal_sb = new SolidBrush(TabTextNormalColor);
            SolidBrush text_selected_sb = new SolidBrush(TabTextSelectedColor);
            StringFormat text_sf = new StringFormat() { Alignment = TabTextAlignment, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            Pen close_pen = new Pen(TabCloseBackColor, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round };

            Rectangle tab_rect = GetTabRectangle();
            Region client_region = null;
            Region tabitem_region = null;
            if (Alignment == TabAlignment.Top || Alignment == TabAlignment.Bottom) {
                client_region = g.Clip.Clone();
                tabitem_region = new Region(tab_rect);
                g.Clip = tabitem_region;

            }
            for (int i = 0; i < TabCount; i++) {
                Rectangle rect = GetTabRect(i);
                GraphicsPath path = ControlCommom.TransformCircular(rect, TabRadiusLeftTop, TabRadiusRightTop, TabRadiusRightBottom, TabRadiusLeftBottom);

                #region  绘制Tab选项背景颜色
                g.FillPath(i == SelectedIndex ? back_selected_sb : back_normal_sb, path);
                #endregion

                #region 绘制Tab选项图片
                if (ImageList != null && ImageList.Images.Count > 0) {
                    Image img = null;
                    if (TabPages[i].ImageIndex > -1) {
                        img = ImageList.Images[TabPages[i].ImageIndex];
                    } else if (TabPages[i].ImageKey.Trim().Length > 0) {
                        img = ImageList.Images[TabPages[i].ImageKey];
                    }
                    if (img != null) {
                        g.DrawImage(img, rect.X + tabImageMarginLeft, rect.Y + (rect.Height - TabImageSize.Height) / 2, TabImageSize.Width, TabImageSize.Height);
                    }
                }
                #endregion

                #region 绘制Tab选项文本
                if (ImageList != null && (TabPages[i].ImageIndex > -1 || TabPages[i].ImageKey.Trim().Length > 0)) {
                    rect = new Rectangle(rect.Left + TabImageSize.Width + tabImageMarginLeft * 2, rect.Top, rect.Width - TabImageSize.Width - tabImageMarginLeft * 2, rect.Height);
                }

                if (TextVertical) {
                    string text = TabPages[i].Text;
                    float sum = 0;
                    SizeF text_size = g.MeasureString(text, Font, new PointF(), text_sf);
                    for (int j = 0; j < text.Length; j++) {
                        RectangleF char_rect = new RectangleF(Padding.X + rect.X, Padding.Y + rect.Y + sum, text_size.Width, text_size.Height + 1);
                        g.DrawString(text.Substring(j, 1), Font, i == SelectedIndex ? text_selected_sb : text_normal_sb, char_rect, text_sf);
                        sum += text_size.Height + 1;
                    }
                } else {
                    g.DrawString(TabPages[i].Text, Font, i == SelectedIndex ? text_selected_sb : text_normal_sb, rect, text_sf);
                }
                #endregion

                #region 绘制关闭按钮
                if (TabCloseShow) {
                    RectangleF close_rect = GetTabCloseRectangle(i);
                    g.DrawLine(close_pen, new PointF(close_rect.X, close_rect.Y), new PointF(close_rect.Right, close_rect.Bottom));
                    g.DrawLine(close_pen, new PointF(close_rect.Right, close_rect.Y), new PointF(close_rect.Left, close_rect.Bottom));
                }
                #endregion
            }

            if (tabitem_region != null) {
                g.Clip = client_region;
                tabitem_region.Dispose();
            }

            if (back_normal_sb != null)
                back_normal_sb.Dispose();
            if (back_selected_sb != null)
                back_selected_sb.Dispose();
            if (text_normal_sb != null)
                text_normal_sb.Dispose();
            if (text_selected_sb != null)
                text_selected_sb.Dispose();
            if (text_sf != null)
                text_sf.Dispose();
            if (close_pen != null)
                close_pen.Dispose();
            #endregion

            #region 设置TabPage内容页边框色
            if (TabCount > 0) {
                Pen border_pen = new Pen(TabPageBorderColor, 1);
                Rectangle borderRect = TabPages[0].Bounds;
                borderRect.Inflate(1, 1);
                g.DrawRectangle(border_pen, borderRect);
                border_pen.Dispose();
            }
            #endregion
        }

        protected override void OnMouseClick(MouseEventArgs e) {
            if (!DesignMode) {
                if (TabCloseShow && e.Button == MouseButtons.Left) {
                    #region 关闭
                    Rectangle tab_rect = GetTabRectangle();
                    if (tab_rect.Contains(e.Location)) {
                        for (int i = 0; i < TabPages.Count; i++) {
                            if (GetTabCloseRectangle(i).Contains(e.Location)) {
                                int index = 0;
                                if (i >= TabPages.Count - 1) {
                                    index = i - 1;
                                    if (i < 0) {
                                        i = 0;
                                    }
                                } else {
                                    index = i + 1;
                                }
                                SelectedIndex = index;
                                TabPages.RemoveAt(i);
                                return;
                            }
                        }
                    }
                    #endregion
                }
            }

            base.OnMouseClick(e);
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 获取Tab选项区Rectangle
        /// </summary>
        /// <returns></returns>
        private Rectangle GetTabRectangle() {
            int tabitem_width = TabPages.Count * ItemSize.Width;
            if (Alignment == TabAlignment.Top || Alignment == TabAlignment.Bottom) {
                if (tabitem_width > ClientRectangle.Width - pd * 2) {
                    tabitem_width = ClientRectangle.Width - preNextBtnWidth - pd * 2;
                }
            }
            int y = 0;
            if (Alignment == TabAlignment.Top)
                y = ClientRectangle.Y + pd;
            else if (Alignment == TabAlignment.Bottom)
                y = ClientRectangle.Bottom - pd - ItemSize.Height;

            return new Rectangle(ClientRectangle.X + pd, y, tabitem_width, ItemSize.Height + pd);
        }

        /// <summary>
        /// 获取Tab选项关闭按钮Rectangle
        /// </summary>
        /// <param name="index"></param>
        /// <returns></returns>
        private RectangleF GetTabCloseRectangle(int index) {
            Rectangle rect = GetTabRect(index);
            RectangleF close_rect = new RectangleF(rect.Right - 10 - TabCloseSize.Width, rect.Y + (rect.Height - TabCloseSize.Height) / 2f, TabCloseSize.Width, TabCloseSize.Height);
            return close_rect;
        }

        #endregion

    }
}
