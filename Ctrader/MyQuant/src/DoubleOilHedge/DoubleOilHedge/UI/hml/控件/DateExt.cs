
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
using System.Globalization;

using DoubleOilHedge.UI.hml.Commom;
using DoubleOilHedge.UI.hml.Design;

using WinformControlLibraryExtension;

namespace DoubleOilHedge.UI.hml.控件 {
    /// <summary>
    /// 日期选择美化控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("日期选择美化控件")]
    [DefaultProperty("DatePicker")]
    [Designer(typeof(DateExtDesigner))]
    public class DateExt : Control {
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
                if (DateStyle == DateStyles.Editor) {
                    dateTextBox.SelectedText = "";
                }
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

        private DataImageAligns dataImageAlign = DataImageAligns.Right;
        /// <summary>
        /// 日期图片位置
        /// </summary>
        [DefaultValue(DataImageAligns.Right)]
        [Description("日期图片位置")]
        public DataImageAligns DataImageAlign {
            get { return dataImageAlign; }
            set {
                if (dataImageAlign == value)
                    return;
                dataImageAlign = value;
                Invalidate();
                UpdateLocationSize();
            }
        }

        private DataTextAligns dateTextAlign = DataTextAligns.Right;
        /// <summary>
        /// 日期文本位置
        /// </summary>
        [DefaultValue(DataTextAligns.Right)]
        [Description("日期文本位置")]
        public DataTextAligns DateTextAlign {
            get { return dateTextAlign; }
            set {
                if (dateTextAlign == value)
                    return;
                dateTextAlign = value;
                dateTextBox.TextAlign = value == DataTextAligns.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                if (DateStyle == DateStyles.DataPanel) {
                    Invalidate();
                }
            }
        }

        private DateStyles dateStyle = DateStyles.Editor;
        /// <summary>
        /// 日期输入框类型
        /// </summary>
        [DefaultValue(DateStyles.Editor)]
        [Description("日期输入框类型")]
        public DateStyles DateStyle {
            get { return dateStyle; }
            set {
                if (dateStyle == value)
                    return;
                dateStyle = value;
                UpdateDateStyle();
                Invalidate();
                UpdateLocationSize();
            }
        }

        private DatePickerExt datePicker = null;
        /// <summary>
        /// 日期选择面板
        /// </summary>
        [Browsable(true)]
        [Description("日期选择面板")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public DatePickerExt DatePicker {
            get { return datePicker; }
            set { datePicker = value; }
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
                dateTextBox.BackColor = value;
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
                dateTextBox.ForeColor = value;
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
        /// 日期控件文本选中类型索引（1年2月3日4时5分6秒）
        /// </summary>
        protected int selectIndex = 0;

        /// <summary>
        /// 日期面板显示状态
        /// </summary>
        private bool displayStatus = false;

        private ToolStripDropDown tsdd = null;

        private ToolStripControlHost tsch = null;

        private TextBox dateTextBox = new TextBox();

        private int image_width = 16;

        private int image_height = 16;

        private int image_padding = 2;

        private int border = 1;

        /// <summary>
        /// 鼠标是否按下
        /// </summary>
        private bool isMoveDown = false;

        /// <summary>
        /// 控件日期存放年
        /// </summary>
        private string yearstr = null;
        /// <summary>
        /// 控件日期存放月
        /// </summary>
        private string monthstr = null;
        /// <summary>
        /// 控件日期存放日
        /// </summary>
        private string daystr = null;
        /// <summary>
        /// 控件日期存放时
        /// </summary>
        private string hourstr = null;
        /// <summary>
        /// 控件日期存放分
        /// </summary>
        private string minutestr = null;
        /// <summary>
        /// 控件日期存放秒
        /// </summary>
        private string secondstr = null;

        private IFormatProvider date_ip = new CultureInfo("zh-CN", true);

        private Rectangle image_rect = Rectangle.Empty;
        private Rectangle date_rect = Rectangle.Empty;
        #endregion

        public DateExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.ContainerControl, true);

            BackColor = Color.FromArgb(255, 255, 255);
            ForeColor = Color.FromArgb(105, 105, 105);
            Font = new Font("微软雅黑", 9);

            DatePicker = new DatePickerExt();

            tsdd = new ToolStripDropDown() { Padding = Padding.Empty };
            tsch = new ToolStripControlHost(DatePicker) { Margin = Padding.Empty, Padding = Padding.Empty };
            tsdd.Items.Add(tsch);

            tsdd.Closed += new ToolStripDropDownClosedEventHandler(tsdd_Closed);
            DatePicker.BottomBarConfirmClick += new DatePickerExt.BottomBarIiemClickEventHandler(datePicker_BottomBarConfirmClick);
            DatePicker.BottomBarClearClick += new DatePickerExt.BottomBarIiemClickEventHandler(datePicker_BottomBarClearClick);
            datePicker.DateValueChanged += new DatePickerExt.DateValueChangedEventHandler(datePicker_DateValueChanged);
            DatePicker.DateDisplayTypeChanged += new DatePickerExt.DateDisplayTypeChangedEventHandler(datePicker_DateDisplayTypeChanged);

            dateTextBox.ImeMode = ImeMode.Off;
            dateTextBox.ShortcutsEnabled = false;
            dateTextBox.TextAlign = HorizontalAlignment.Right;
            dateTextBox.TabStop = false;
            dateTextBox.Cursor = Cursors.Default;
            dateTextBox.BorderStyle = BorderStyle.None;
            dateTextBox.LostFocus += new EventHandler(dateTextBox_LostFocus);
            dateTextBox.KeyDown += new KeyEventHandler(dateTextBox_KeyDown);
            dateTextBox.MouseDown += new MouseEventHandler(dateTextBox_MouseDown);
            dateTextBox.MouseUp += new MouseEventHandler(dateTextBox_MouseUp);
            dateTextBox.MouseMove += new MouseEventHandler(dateTextBox_MouseMove);

            Controls.Add(dateTextBox);

            UpdateLocationSize();
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            #region 控件激活状态虚线框
            if (DateStyle == DateStyles.DataPanel && activatedState) {
                Pen backborder_pen = new Pen(BorderColor, 1);
                backborder_pen.DashStyle = DashStyle.Dash;
                Rectangle rect = new Rectangle(ClientRectangle.X + 2, ClientRectangle.Y + 2, ClientRectangle.Width - 4 - border, ClientRectangle.Height - 4 - border);
                g.DrawRectangle(backborder_pen, rect);
                backborder_pen.Dispose();
            }
            #endregion

            #region 图片、文本
            g.DrawImage(Resources.date, image_rect);

            if (DateStyle == DateStyles.DataPanel) {
                SolidBrush date_sb = new SolidBrush(ForeColor);
                StringFormat date_sf = new StringFormat() { Alignment = DateTextAlign == DataTextAligns.Left ? StringAlignment.Near : StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.None, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(GetLocalDateFormatText(), Font, date_sb, new Rectangle(date_rect.X, date_rect.Y, date_rect.Width - 2, date_rect.Height), date_sf);
                date_sb.Dispose();
                date_sf.Dispose();
            }
            #endregion

            #region 边框
            if (BorderShow) {
                Pen backborder_pen = new Pen(BorderColor, border);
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
            if (DateStyle == DateStyles.DataPanel) {
                Invalidate();
            } else {
                if (yearstr != null)
                    SelectYear();
            }
        }

        protected override void OnLeave(EventArgs e) {
            base.OnLeave(e);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            activatedState = false;
            if (DateStyle == DateStyles.DataPanel) {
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
                #region Left
                if (keyData == Keys.Left) {
                    return false;
                }
                #endregion
                #region Right
                else if (keyData == Keys.Right) {
                    return false;
                }
                #endregion
                else if (keyData == Keys.Up) {
                    return false;
                } else if (keyData == Keys.Down) {
                    return false;
                }
                #region Enter
                  else if (keyData == Keys.Enter) {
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

            if (DateStyle == DateStyles.Editor) {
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

            if (DateStyle == DateStyles.Editor) {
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

            if (e.Button == MouseButtons.Left) {
                Focus();

                if (!displayStatus) {
                    DatePicker.InitializeDatePickerDateValue(GetLocalDate());
                    tsdd.Show(PointToScreen(new Point(0, Height + 2)));
                    DatePicker.SetActive();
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
                if (DatePicker != null)
                    DatePicker.Dispose();
            }
            base.Dispose(disposing);
        }

        #endregion

        #region 私有方法

        #region 日期面板事件

        /// <summary>
        /// 日期面板清除事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void datePicker_BottomBarClearClick(object sender, DatePickerExt.BottomBarIiemEventArgs e) {
            SetLocalDateByDatePicker(DatePicker.DateValue);
            UpdateLocalDateUI();
            tsdd.Close();
        }

        /// <summary>
        /// 日期面板确定事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void datePicker_BottomBarConfirmClick(object sender, DatePickerExt.BottomBarIiemEventArgs e) {
            Select();
            tsdd.Close();
        }

        /// <summary>
        /// 日期面板值更改事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void datePicker_DateValueChanged(object sender, DatePickerExt.DateValueChangedEventArgs e) {
            SetLocalDateByDatePicker(e.NewDateValue);
            UpdateLocalDateUI();
        }


        /// <summary>
        /// 显示功能类型更改事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void datePicker_DateDisplayTypeChanged(object sender, DatePickerExt.DateDisplayTypeChangedEventArgs e) {
            SetLocalDateByDatePicker(DatePicker.DateValue);
            UpdateLocalDateUI();
        }

        /// <summary>
        /// 隐藏日期面板弹层事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void tsdd_Closed(object sender, ToolStripDropDownClosedEventArgs e) {
            displayStatus = false;
            DatePicker.ClearSelectDate();
            Invalidate();
            Select();
        }

        #endregion

        #region 日期输入框 事件

        private void dateTextBox_LostFocus(object sender, EventArgs e) {
            if (ReadOnly)
                return;

            ValidYear();
        }

        private void dateTextBox_MouseDown(object sender, MouseEventArgs e) {
            WindowNavigate.HideCaret(dateTextBox.Handle);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            isMoveDown = true;
            Point point = dateTextBox.PointToClient(MousePosition);
            int index = dateTextBox.GetCharIndexFromPosition(point);
            if (index < 5) {
                selectIndex = 1;
                SelectYear();
            } else if (index < 8) {
                selectIndex = 2;
                SelectMonth();
            } else if (index < 11) {
                selectIndex = 3;
                SelectDay();
            } else if (index < 14) {
                selectIndex = 4;
                SelectHour();
            } else if (index < 17) {
                selectIndex = 5;
                SelectMinute();
            } else {
                selectIndex = 6;
                SelectSecond();
            }

        }

        private void dateTextBox_MouseUp(object sender, MouseEventArgs e) {
            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            isMoveDown = false;
        }

        private void dateTextBox_MouseMove(object sender, MouseEventArgs e) {
            WindowNavigate.HideCaret(dateTextBox.Handle);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            if (isMoveDown) {
                Point point = dateTextBox.PointToClient(MousePosition);
                int index = dateTextBox.GetCharIndexFromPosition(point);
                if (index < 5) {
                    selectIndex = 1;
                    SelectYear();
                } else if (index < 8) {
                    selectIndex = 2;
                    SelectMonth();
                } else if (index < 11) {
                    selectIndex = 3;
                    SelectDay();
                } else if (index < 14) {
                    selectIndex = 4;
                    SelectHour();
                } else if (index < 17) {
                    selectIndex = 5;
                    SelectMinute();
                } else {
                    selectIndex = 6;
                    SelectSecond();
                }
            }
        }

        private void dateTextBox_KeyDown(object sender, KeyEventArgs e) {
            WindowNavigate.HideCaret(dateTextBox.Handle);

            if (DesignMode)
                return;

            if (ReadOnly)
                return;

            switch (e.KeyCode) {
                #region Left
                case Keys.Left: {

                        if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.Year) {
                            if (yearstr == null) {
                                goto suppress;
                            }
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonth) {
                            ValidYear();
                            selectIndex--;
                            if (selectIndex < 1) {
                                selectIndex = 2;
                            }
                            UpdateSelect();
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDay) {
                            ValidYear();
                            selectIndex--;
                            if (selectIndex < 1) {
                                selectIndex = 3;
                            }
                            UpdateSelect();
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHour) {
                            ValidYear();
                            selectIndex--;
                            if (selectIndex < 1) {
                                selectIndex = 4;
                            }
                            UpdateSelect();
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinute) {
                            ValidYear();
                            selectIndex--;
                            if (selectIndex < 1) {
                                selectIndex = 5;
                            }
                            UpdateSelect();
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                            ValidYear();
                            selectIndex--;
                            if (selectIndex < 1) {
                                selectIndex = 6;
                            }
                            UpdateSelect();
                        }
                        break;
                    }
                #endregion
                #region Right
                case Keys.Right: {
                        if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.Year) {
                            if (yearstr == null) {
                                goto suppress;
                            }
                        }
                        if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonth) {
                            ValidYear();
                            selectIndex++;
                            if (selectIndex > 2) {
                                selectIndex = 1;
                            }
                            UpdateSelect();
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDay) {
                            ValidYear();
                            selectIndex++;
                            if (selectIndex > 3) {
                                selectIndex = 1;
                            }
                            UpdateSelect();
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHour) {
                            ValidYear();
                            selectIndex++;
                            if (selectIndex > 4) {
                                selectIndex = 1;
                            }
                            UpdateSelect();
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinute) {
                            ValidYear();
                            selectIndex++;
                            if (selectIndex > 5) {
                                selectIndex = 1;
                            }
                            UpdateSelect();
                        } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                            ValidYear();
                            selectIndex++;
                            if (selectIndex > 6) {
                                selectIndex = 1;
                            }
                            UpdateSelect();
                        }
                        break;
                    }
                #endregion
                #region Up
                case Keys.Up: {
                        if (selectIndex == 1) {
                            if (yearstr == null)
                                goto suppress;

                            int year = ConvertYear();
                            year += 1;
                            if (year > DatePicker.MaxValue.Year)
                                year = DatePicker.MaxValue.Year;
                            yearstr = year.ToString().PadLeft(4, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 2) {
                            if (monthstr == null)
                                goto suppress;

                            int month = ConvertMonth();
                            month += 1;
                            if (month > 12)
                                month = 12;
                            monthstr = month.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 3) {
                            if (yearstr == null || monthstr == null || daystr == null)
                                goto suppress;

                            int year = ConvertYear();
                            int month = ConvertMonth();
                            int days = DateTime.DaysInMonth(year, month);
                            int day = ConvertDay();
                            day += 1;
                            if (day > days)
                                day = days;
                            daystr = day.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 4) {
                            if (hourstr == null)
                                goto suppress;

                            int hour = ConvertHour();
                            hour += 1;
                            if (hour > 23)
                                hour = 23;
                            hourstr = hour.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 5) {
                            if (minutestr == null)
                                goto suppress;

                            int minute = ConvertMinute();
                            minute += 1;
                            if (minute > 59)
                                minute = 59;
                            minutestr = minute.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 6) {
                            if (secondstr == null)
                                goto suppress;

                            int second = ConvertSecond();
                            second += 1;
                            if (second > 59)
                                second = 59;
                            secondstr = second.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        }
                        break;
                    }
                #endregion
                #region Down
                case Keys.Down: {
                        if (selectIndex == 1) {
                            if (yearstr == null)
                                goto suppress;

                            int year = ConvertYear();
                            year -= 1;
                            if (year < DatePicker.MinValue.Year)
                                year = DatePicker.MinValue.Year;
                            yearstr = year.ToString().PadLeft(4, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 2) {
                            if (monthstr == null)
                                goto suppress;

                            int month = ConvertMonth();
                            month -= 1;
                            if (month < 1)
                                month = 1;
                            monthstr = month.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 3) {
                            if (yearstr == null || monthstr == null || daystr == null)
                                goto suppress;

                            int year = ConvertYear();
                            int month = ConvertMonth();
                            int days = DateTime.DaysInMonth(year, month);
                            int day = ConvertDay();
                            day -= 1;
                            if (day < 1)
                                day = 1;
                            daystr = day.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 4) {
                            if (hourstr == null)
                                goto suppress;

                            int hour = ConvertHour();
                            hour -= 1;
                            if (hour < 0)
                                hour = 0;
                            hourstr = hour.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 5) {
                            if (minutestr == null)
                                goto suppress;

                            int minute = ConvertMinute();
                            minute -= 1;
                            if (minute < 0)
                                minute = 0;
                            minutestr = minute.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        } else if (selectIndex == 6) {
                            if (secondstr == null)
                                goto suppress;

                            int second = ConvertSecond();
                            second -= 1;
                            if (second < 0)
                                second = 0;
                            secondstr = second.ToString().PadLeft(2, '0');
                            UpdateLocalDateUI();
                            UpdateSelect();
                        }
                        break;
                    }
                #endregion
                #region Number
                case Keys.D0:
                case Keys.NumPad0: {
                        UpdateLoaclDateByKey(0);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D1:
                case Keys.NumPad1: {
                        UpdateLoaclDateByKey(1);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D2:
                case Keys.NumPad2: {
                        UpdateLoaclDateByKey(2);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D3:
                case Keys.NumPad3: {
                        UpdateLoaclDateByKey(3);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D4:
                case Keys.NumPad4: {
                        UpdateLoaclDateByKey(4);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D5:
                case Keys.NumPad5: {
                        UpdateLoaclDateByKey(5);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D6:
                case Keys.NumPad6: {
                        UpdateLoaclDateByKey(6);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D7:
                case Keys.NumPad7: {
                        UpdateLoaclDateByKey(7);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D8:
                case Keys.NumPad8: {
                        UpdateLoaclDateByKey(8);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                case Keys.D9:
                case Keys.NumPad9: {
                        UpdateLoaclDateByKey(9);
                        UpdateLocalDateUI();
                        UpdateSelect();
                        break;
                    }
                    #endregion
            }

        suppress:
            e.SuppressKeyPress = true;
        }

        #endregion

        /// <summary>
        /// 更新日期输入框Location、Size
        /// </summary>
        private void UpdateLocationSize() {
            dateTextBox.Height = DefaultSize.Height - 6;
            dateTextBox.Width = Width - image_width - image_padding * 2 - border * 2;
            dateTextBox.Location = DataImageAlign == DataImageAligns.Left ? new Point(image_width + image_padding * 2 + border, 4) : new Point(border, 4);

            if (DataImageAlign == DataImageAligns.Right) {
                image_rect = new Rectangle(ClientRectangle.Right - image_width - image_padding * 2, ClientRectangle.Y + (ClientRectangle.Height - image_height) / 2, image_width, image_height);
                date_rect = new Rectangle(ClientRectangle.X + border, ClientRectangle.Y, ClientRectangle.Width - image_width - image_padding * 2 - border * 2, ClientRectangle.Height);

            } else {
                image_rect = new Rectangle(ClientRectangle.X + image_padding + border, ClientRectangle.Y + (ClientRectangle.Height - image_height) / 2, image_width, image_height);
                date_rect = new Rectangle(ClientRectangle.X + image_width + image_padding * 2 + border * 2, ClientRectangle.Y, ClientRectangle.Width - image_width - image_padding * 2 - border * 2, ClientRectangle.Height);
            }
        }

        /// <summary>
        /// 设置控件日期根据面板日期
        /// </summary>
        /// <param name="date"></param>
        private void SetLocalDateByDatePicker(DateTime? date) {
            if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.Year) {
                if (date.HasValue) {
                    yearstr = date.Value.Year.ToString().PadLeft(2, '4');
                } else {
                    yearstr = null;
                }
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonth) {

                if (date.HasValue) {
                    yearstr = date.Value.Year.ToString().PadLeft(4, '0');
                    monthstr = date.Value.Month.ToString().PadLeft(2, '0');
                } else {
                    yearstr = null;
                    monthstr = null;
                }
            } else if (DatePicker.YearMonthDayOrTime) {
                if (date.HasValue) {
                    yearstr = date.Value.Year.ToString().PadLeft(4, '0');
                    monthstr = date.Value.Month.ToString().PadLeft(2, '0');
                    daystr = date.Value.Day.ToString().PadLeft(2, '0');
                    if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHour || DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinute || DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                        hourstr = date.Value.Hour.ToString().PadLeft(2, '0');
                    } else {
                        hourstr = null;
                    }
                    if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinute || DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                        minutestr = date.Value.Minute.ToString().PadLeft(2, '0');
                    } else {
                        minutestr = null;
                    }
                    if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                        secondstr = date.Value.Second.ToString().PadLeft(2, '0');
                    } else {
                        secondstr = null;
                    }
                } else {
                    yearstr = null;
                    monthstr = null;
                    daystr = null;
                    hourstr = null;
                    minutestr = null;
                    secondstr = null;
                }
            }
        }

        /// <summary>
        /// 更新日期控件日期UI
        /// </summary>
        private void UpdateLocalDateUI() {
            if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.Year) {
                if (yearstr == null)
                    dateTextBox.Text = "";
                else
                    dateTextBox.Text = yearstr;
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonth) {
                if (yearstr == null && monthstr == null)
                    dateTextBox.Text = "";
                else
                    dateTextBox.Text = string.Format("{0}-{1}", yearstr, monthstr);
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDay) {
                if (yearstr == null && monthstr == null && daystr == null)
                    dateTextBox.Text = "";
                else
                    dateTextBox.Text = string.Format("{0}-{1}-{2}", yearstr, monthstr, daystr);
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHour) {
                if (yearstr == null && monthstr == null && daystr == null && hourstr == null)
                    dateTextBox.Text = "";
                else
                    dateTextBox.Text = string.Format("{0}-{1}-{2} {3}", yearstr, monthstr, daystr, hourstr);
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinute) {
                if (yearstr == null && monthstr == null && daystr == null && hourstr == null && minutestr == null)
                    dateTextBox.Text = "";
                else
                    dateTextBox.Text = string.Format("{0}-{1}-{2} {3}:{4}", yearstr, monthstr, daystr, hourstr, minutestr);
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                if (yearstr == null && monthstr == null && daystr == null && hourstr == null && minutestr == null && secondstr == null)
                    dateTextBox.Text = "";
                else
                    dateTextBox.Text = string.Format("{0}-{1}-{2} {3}:{4}:{5}", yearstr, monthstr, daystr, hourstr, minutestr, secondstr);
            }
        }

        /// <summary>
        /// 获取控件日期完整文本
        /// </summary>
        /// <returns></returns>
        private string GetLocalDateFormatText() {
            string datestr = "";
            if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.Year) {
                if (yearstr == null)
                    datestr = "";
                else
                    datestr = yearstr.PadLeft(4, '0');
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonth) {
                if (yearstr == null && monthstr == null)
                    datestr = "";
                else
                    datestr = string.Format("{0}-{1}", yearstr.PadLeft(4, '0'), monthstr.PadLeft(2, '0'));
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDay) {
                if (yearstr == null && monthstr == null && daystr == null)
                    datestr = "";
                else
                    datestr = string.Format("{0}-{1}-{2}", yearstr.PadLeft(4, '0'), monthstr.PadLeft(2, '0'), daystr.PadLeft(2, '0'));
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHour) {
                if (yearstr == null && monthstr == null && daystr == null && hourstr == null)
                    datestr = "";
                else
                    datestr = string.Format("{0}-{1}-{2} {3}", yearstr.PadLeft(4, '0'), monthstr.PadLeft(2, '0'), daystr.PadLeft(2, '0'), hourstr.PadLeft(2, '0'));
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinute) {
                if (yearstr == null && monthstr == null && daystr == null && hourstr == null && minutestr == null)
                    datestr = "";
                else
                    datestr = string.Format("{0}-{1}-{2} {3}:{4}", yearstr.PadLeft(4, '0'), monthstr.PadLeft(2, '0'), daystr.PadLeft(2, '0'), hourstr.PadLeft(2, '0'), minutestr.PadLeft(2, '0'));
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                if (yearstr == null && monthstr == null && daystr == null && hourstr == null && minutestr == null && secondstr == null)
                    datestr = "";
                else
                    datestr = string.Format("{0}-{1}-{2} {3}:{4}:{5}", yearstr.PadLeft(4, '0'), monthstr.PadLeft(2, '0'), daystr.PadLeft(2, '0'), hourstr.PadLeft(2, '0'), minutestr.PadLeft(2, '0'), secondstr.PadLeft(2, '0'));
            }
            return datestr;
        }

        /// <summary>
        /// 获取控件日期
        /// </summary>
        /// <returns></returns>
        private DateTime? GetLocalDate() {
            DateTime? result = null;
            if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.Year) {
                if (yearstr == null) {
                    result = null;
                } else {
                    DateTime date = DateTime.MinValue;
                    result = DateTime.ParseExact(string.Format("{0}", yearstr), DatePicker.GetDateFormat(), date_ip, DateTimeStyles.AllowWhiteSpaces);
                }
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonth) {
                if (yearstr == null || monthstr == null) {
                    result = null;
                } else {
                    DateTime date = DateTime.MinValue;
                    result = DateTime.ParseExact(string.Format("{0}-{1}", yearstr, monthstr), DatePicker.GetDateFormat(), date_ip, DateTimeStyles.AllowWhiteSpaces);
                }
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDay) {
                if (yearstr == null || monthstr == null || daystr == null) {
                    result = null;
                } else {
                    DateTime date = DateTime.MinValue;
                    result = DateTime.ParseExact(string.Format("{0}-{1}-{2}", yearstr, monthstr, daystr), DatePicker.GetDateFormat(), date_ip, DateTimeStyles.AllowWhiteSpaces);
                }
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHour) {
                if (yearstr == null || monthstr == null || daystr == null || hourstr == null) {
                    result = null;
                } else {
                    DateTime date = DateTime.MinValue;
                    result = DateTime.ParseExact(string.Format("{0}-{1}-{2} {3}:00:00", yearstr, monthstr, daystr, hourstr), DatePicker.GetDateFormat(), date_ip, DateTimeStyles.AllowWhiteSpaces);
                }
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinute) {
                if (yearstr == null || monthstr == null || daystr == null || hourstr == null || minutestr == null) {
                    result = null;
                } else {
                    DateTime date = DateTime.MinValue;
                    result = DateTime.ParseExact(string.Format("{0}-{1}-{2} {3}:{4}:00", yearstr, monthstr, daystr, hourstr, minutestr), DatePicker.GetDateFormat(), date_ip, DateTimeStyles.AllowWhiteSpaces);
                }
            } else if (DatePicker.DateDisplayType == DatePickerExt.DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                if (yearstr == null || monthstr == null || daystr == null || hourstr == null || minutestr == null || secondstr == null) {
                    result = null;
                } else {
                    DateTime date = DateTime.MinValue;
                    result = DateTime.ParseExact(string.Format("{0}-{1}-{2} {3}:{4}:{5}", yearstr, monthstr, daystr, hourstr, minutestr, secondstr), DatePicker.GetDateFormat(), date_ip, DateTimeStyles.AllowWhiteSpaces);
                }
            }
            return result;
        }

        /// <summary>
        /// 更新日期输入框功能类型
        /// </summary>
        private void UpdateDateStyle() {
            if (DateStyle == DateStyles.Editor) {
                dateTextBox.Enabled = true;
                dateTextBox.Visible = true;
            } else {
                dateTextBox.Enabled = false;
                dateTextBox.Visible = false;
            }

        }

        /// <summary>
        /// 键盘修改控件日期值
        /// </summary>
        /// <param name="number"></param>
        private void UpdateLoaclDateByKey(int number) {
            if (selectIndex == 1) {
                string year_tmp = RemoveChar(yearstr);
                if (number != 0 && year_tmp.Length < 4) {
                    yearstr = year_tmp + number.ToString();
                    if (int.Parse(yearstr) > DatePicker.MaxValue.Year) {
                        yearstr = DatePicker.MaxValue.Year.ToString();
                    } else {
                        yearstr = yearstr.PadLeft(2, '0');
                    }
                } else {
                    if (number != 0) {
                        yearstr = number.ToString().PadLeft(4, '0');
                    }
                }
            } else if (selectIndex == 2) {
                string month_tmp = RemoveChar(monthstr);
                if (number != 0 && month_tmp.Length < 2) {
                    monthstr = month_tmp + number.ToString();
                    if (int.Parse(monthstr) > 12) {
                        monthstr = number.ToString().PadLeft(2, '0');
                    } else {
                        monthstr = monthstr.PadLeft(2, '0');
                    }
                } else {
                    if (number != 0) {
                        monthstr = number.ToString().PadLeft(2, '0');
                    }
                }
            } else if (selectIndex == 3) {
                if (number != 0 && daystr.Length < 2) {
                    string day_tmp = RemoveChar(daystr);
                    int days = DateTime.DaysInMonth(int.Parse(yearstr), int.Parse(monthstr));
                    daystr = day_tmp + number.ToString();
                    if (int.Parse(daystr) > days) {
                        daystr = number.ToString().PadLeft(2, '0');
                    } else {
                        daystr = daystr.PadLeft(2, '0');
                    }
                } else {
                    if (number != 0) {
                        daystr = number.ToString().PadLeft(2, '0');
                    }
                }
            } else if (selectIndex == 4) {
                string hour_tmp = RemoveChar(hourstr);
                if (number != 0 && hour_tmp.Length < 2) {
                    hourstr = hour_tmp + number.ToString();
                    if (int.Parse(hourstr) > 23) {
                        hourstr = number.ToString().PadLeft(2, '0');
                    } else {
                        hourstr = hourstr.PadLeft(2, '0');
                    }
                } else {
                    if (number != 0) {
                        hourstr = number.ToString().PadLeft(2, '0');
                    }
                }
            } else if (selectIndex == 5) {
                string minute_tmp = RemoveChar(minutestr);
                if (number != 0 && minute_tmp.Length < 2) {
                    minutestr = minute_tmp + number.ToString();
                    if (int.Parse(minutestr) > 59) {
                        minutestr = number.ToString().PadLeft(2, '0');
                    } else {
                        minutestr = minutestr.PadLeft(2, '0');
                    }
                } else {
                    if (number != 0) {
                        minutestr = number.ToString().PadLeft(2, '0');
                    }
                }
            } else if (selectIndex == 6) {
                string second_tmp = RemoveChar(secondstr);
                if (number != 0 && second_tmp.Length < 2) {
                    secondstr = second_tmp + number.ToString();
                    if (int.Parse(secondstr) > 59) {
                        secondstr = number.ToString().PadLeft(2, '0');
                    } else {
                        secondstr = secondstr.PadLeft(2, '0');
                    }
                } else {
                    if (number != 0) {
                        secondstr = number.ToString().PadLeft(2, '0');
                    }
                }
            }
        }

        /// <summary>
        /// 验证年分有效性
        /// </summary>
        private void ValidYear() {
            if (yearstr == null)
                return;

            if (int.Parse(yearstr) > DatePicker.MaxValue.Year) {
                yearstr = DatePicker.MaxValue.Year.ToString();
                DatePicker.UpdateDateValueNotInvalidate(GetLocalDate());
            } else if (int.Parse(yearstr) < DatePicker.MinValue.Year) {
                yearstr = DatePicker.MinValue.Year.ToString();
                DatePicker.UpdateDateValueNotInvalidate(GetLocalDate());
            }
        }

        /// <summary>
        /// 转换成数字年
        /// </summary>
        /// <returns></returns>
        private int ConvertYear() {
            return int.Parse(yearstr);
        }

        /// <summary>
        /// 转换成数字月
        /// </summary>
        /// <returns></returns>
        private int ConvertMonth() {
            return int.Parse(monthstr);
        }

        /// <summary>
        /// 转换成数字日
        /// </summary>
        /// <returns></returns>
        private int ConvertDay() {
            return int.Parse(daystr);
        }

        /// <summary>
        /// 转换成数字时
        /// </summary>
        /// <returns></returns>
        private int ConvertHour() {
            return int.Parse(hourstr);
        }

        /// <summary>
        /// 转换成数字分
        /// </summary>
        /// <returns></returns>
        private int ConvertMinute() {
            return int.Parse(minutestr);
        }

        /// <summary>
        /// 转换成数字秒
        /// </summary>
        /// <returns></returns>
        private int ConvertSecond() {
            return int.Parse(secondstr);
        }

        /// <summary>
        /// 更新选中索引高亮状态
        /// </summary>
        private void UpdateSelect() {
            if (selectIndex == 1) {
                SelectYear();
            } else if (selectIndex == 2) {
                SelectMonth();
            } else if (selectIndex == 3) {
                SelectDay();
            } else if (selectIndex == 4) {
                SelectHour();
            } else if (selectIndex == 5) {
                SelectMinute();
            } else if (selectIndex == 6) {
                SelectSecond();
            }
        }

        /// <summary>
        /// 选中年
        /// </summary>
        private void SelectYear() {
            dateTextBox.Select();
            dateTextBox.SelectionStart = 0;
            dateTextBox.Select(0, 4);
        }

        /// <summary>
        /// 选中月
        /// </summary>
        private void SelectMonth() {
            dateTextBox.Select();
            dateTextBox.SelectionStart = 5;
            dateTextBox.Select(5, 2);
        }

        /// <summary>
        /// 选中日
        /// </summary>
        private void SelectDay() {
            dateTextBox.Select();
            dateTextBox.SelectionStart = 8;
            dateTextBox.Select(8, 2);
        }

        /// <summary>
        /// 选中时
        /// </summary>
        private void SelectHour() {
            dateTextBox.Select();
            dateTextBox.SelectionStart = 11;
            dateTextBox.Select(11, 2);
        }

        /// <summary>
        /// 选中分
        /// </summary>
        private void SelectMinute() {
            dateTextBox.Select();
            dateTextBox.SelectionStart = 14;
            dateTextBox.Select(14, 2);
        }

        /// <summary>
        /// 选中秒
        /// </summary>
        private void SelectSecond() {
            dateTextBox.Select();
            dateTextBox.SelectionStart = 17;
            dateTextBox.Select(17, 2);
        }

        /// <summary>
        /// 移除字符串左边的0字符
        /// </summary>
        /// <param name="str"></param>
        /// <returns></returns>
        private string RemoveChar(string str) {
            int index = -1;
            for (int i = 0; i < str.Length; i++) {
                if (str[i] == '0') {
                    index += 1;
                    continue;
                } else {
                    break;
                }
            }
            if (index == -1) {
                return str;
            } else {
                return str.Substring(index + 1);
            }
        }

        #endregion

        #region 枚举

        /// <summary>
        /// 日期图片位置
        /// </summary>
        [Description("日期图片位置")]
        public enum DataImageAligns {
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
        /// 日期文本位置
        /// </summary>
        [Description("日期文本位置")]
        public enum DataTextAligns {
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
        /// 日期输入框类型
        /// </summary>
        [Description("日期输入框类型")]
        public enum DateStyles {
            /// <summary>
            /// 可编辑
            /// </summary>
            Editor,
            /// <summary>
            /// 只能日期面板选择
            /// </summary>
            DataPanel
        }

        #endregion
    }

    /// <summary>
    /// 日期面板美化控件
    /// </summary>
    [ToolboxItem(true)]
    [Description("日期面板美化控件")]
    [DefaultProperty("DateValue")]
    [DefaultEvent("BottomBarConfirmClick")]
    [Designer(typeof(DatePickerExtDesigner))]
    [TypeConverter(typeof(EmptyConverter))]
    public class DatePickerExt : Control {
        #region 新增事件
        #region 顶部工具栏

        public delegate void TopBarIiemClickEventHandler(object sender, TopBarIiemEventArgs e);

        private event TopBarIiemClickEventHandler topBarPrevYearClick;
        /// <summary>
        /// 顶部工具栏上一年单击事件
        /// </summary>
        [Description("顶部工具栏上一年单击事件")]
        public event TopBarIiemClickEventHandler TopBarPrevYearClick {
            add { topBarPrevYearClick += value; }
            remove { topBarPrevYearClick -= value; }
        }

        private event TopBarIiemClickEventHandler topBarPrevMonthClick;
        /// <summary>
        /// 顶部工具栏上一月单击事件
        /// </summary>
        [Description("顶部工具栏上一月单击事件")]
        public event TopBarIiemClickEventHandler TopBarPrevMonthClick {
            add { topBarPrevMonthClick += value; }
            remove { topBarPrevMonthClick -= value; }
        }

        private event TopBarIiemClickEventHandler topBarMonthClick;
        /// <summary>
        /// 顶部工具栏月单击事件
        /// </summary>
        [Description("顶部工具栏月单击事件")]
        public event TopBarIiemClickEventHandler TopBarMonthClick {
            add { topBarMonthClick += value; }
            remove { topBarMonthClick -= value; }
        }

        private event TopBarIiemClickEventHandler topBarYearClick;
        /// <summary>
        /// 顶部工具栏年单击事件
        /// </summary>
        [Description("顶部工具栏年单击事件")]
        public event TopBarIiemClickEventHandler TopBarYearClick {
            add { topBarYearClick += value; }
            remove { topBarYearClick -= value; }
        }

        private event TopBarIiemClickEventHandler topBarNextMonthClick;
        /// <summary>
        /// 顶部工具栏下一月单击事件
        /// </summary>
        [Description("顶部工具栏下一月单击事件")]
        public event TopBarIiemClickEventHandler TopBarNextMonthClick {
            add { topBarNextMonthClick += value; }
            remove { topBarNextMonthClick -= value; }
        }

        private event TopBarIiemClickEventHandler topBarNextYearClick;
        /// <summary>
        /// 顶部工具栏下一年单击事件
        /// </summary>
        [Description("顶部工具栏下一年单击事件")]
        public event TopBarIiemClickEventHandler TopBarNextYearClick {
            add { topBarNextYearClick += value; }
            remove { topBarNextYearClick -= value; }
        }

        #endregion
        #region 日期面板

        public delegate void YearMainItemClickEventHandler(object sender, YearMainItemEventArgs e);

        private event YearMainItemClickEventHandler yearMainItemClick;
        /// <summary>
        /// 年面板年选项单击事件
        /// </summary>
        [Description("年面板年选项单击事件")]
        public event YearMainItemClickEventHandler YearMainItemClick {
            add { yearMainItemClick += value; }
            remove { yearMainItemClick -= value; }
        }

        public delegate void MonthMainItemClickEventHandler(object sender, MonthMainItemEventArgs e);

        private event MonthMainItemClickEventHandler monthMainItemClick;
        /// <summary>
        /// 月面板月选项单击事件
        /// </summary>
        [Description("月面板月选项单击事件")]
        public event MonthMainItemClickEventHandler MonthMainItemClick {
            add { monthMainItemClick += value; }
            remove { monthMainItemClick -= value; }
        }

        public delegate void DayMainItemClickEventHandler(object sender, DayMainItemEventArgs e);

        private event DayMainItemClickEventHandler dayMainItemClick;
        /// <summary>
        /// 日面板日选项单击事件
        /// </summary>
        [Description("日面板日选项单击事件")]
        public event DayMainItemClickEventHandler DayMainItemClick {
            add { dayMainItemClick += value; }
            remove { dayMainItemClick -= value; }
        }

        public delegate void TimeMainHourClickEventHandler(object sender, TimeMainHourEventArgs e);

        private event TimeMainHourClickEventHandler timeMainHourClick;
        /// <summary>
        /// 时间面板时选项单击事件
        /// </summary>
        [Description("时间面板时选项单击事件")]
        public event TimeMainHourClickEventHandler TimeMainHourClick {
            add { timeMainHourClick += value; }
            remove { timeMainHourClick -= value; }
        }

        public delegate void TimeMainMinuteClickEventHandler(object sender, TimeMainMinuteEventArgs e);

        private event TimeMainMinuteClickEventHandler timeMainMinuteClick;
        /// <summary>
        /// 时间面板分选项单击事件
        /// </summary>
        [Description("时间面板分选项单击事件")]
        public event TimeMainMinuteClickEventHandler TimeMainMinuteClick {
            add { timeMainMinuteClick += value; }
            remove { timeMainMinuteClick -= value; }
        }

        public delegate void TimeMainSecondClickEventHandler(object sender, TimeMainSecondEventArgs e);

        private event TimeMainSecondClickEventHandler timeMainSecondClick;
        /// <summary>
        /// 时间面板秒选项单击事件
        /// </summary>
        [Description("时间面板秒选项单击事件")]
        public event TimeMainSecondClickEventHandler TimeMainSecondClick {
            add { timeMainSecondClick += value; }
            remove { timeMainSecondClick -= value; }
        }
        #endregion
        #region 底部工具栏

        public delegate void BottomBarIiemClickEventHandler(object sender, BottomBarIiemEventArgs e);

        private event BottomBarIiemClickEventHandler bottomBarTimeClick;
        /// <summary>
        /// 底部工具栏时间单击事件
        /// </summary>
        [Description("底部工具栏时间单击事件")]
        public event BottomBarIiemClickEventHandler BottomBarTimeClick {
            add { bottomBarTimeClick += value; }
            remove { bottomBarTimeClick -= value; }
        }

        private event BottomBarIiemClickEventHandler bottomBarClearClick;
        /// <summary>
        /// 底部工具栏清除单击事件
        /// </summary>
        [Description("底部工具栏清除单击事件")]
        public event BottomBarIiemClickEventHandler BottomBarClearClick {
            add { bottomBarClearClick += value; }
            remove { bottomBarClearClick -= value; }
        }

        private event BottomBarIiemClickEventHandler bottomBarNowClick;
        /// <summary>
        /// 底部工具栏现在单击事件
        /// </summary>
        [Description("底部工具栏现在单击事件")]
        public event BottomBarIiemClickEventHandler BottomBarNowClick {
            add { bottomBarNowClick += value; }
            remove { bottomBarNowClick -= value; }
        }


        private event BottomBarIiemClickEventHandler bottomBarConfirmClick;
        /// <summary>
        /// 底部工具栏确认单击事件
        /// </summary>
        [Description("底部工具栏确认单击事件")]
        public event BottomBarIiemClickEventHandler BottomBarConfirmClick {
            add { bottomBarConfirmClick += value; }
            remove { bottomBarConfirmClick -= value; }
        }

        #endregion

        public delegate void DateValueChangedEventHandler(object sender, DateValueChangedEventArgs e);

        private event DateValueChangedEventHandler dateValueChanged;
        /// <summary>
        /// 日期值更改事件
        /// </summary>
        [Description("日期值更改事件")]
        public event DateValueChangedEventHandler DateValueChanged {
            add { dateValueChanged += value; }
            remove { dateValueChanged -= value; }
        }

        public delegate void DateDisplayTypeChangedEventHandler(object sender, DateDisplayTypeChangedEventArgs e);

        private event DateDisplayTypeChangedEventHandler dateDisplayTypeChanged;
        /// <summary>
        /// 显示功能类型更改事件
        /// </summary>
        [Description("显示功能类型更改事件")]
        public event DateDisplayTypeChangedEventHandler DateDisplayTypeChanged {
            add { dateDisplayTypeChanged += value; }
            remove { dateDisplayTypeChanged -= value; }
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

        private DateDisplayTypes dateDisplayType = DateDisplayTypes.YearMonthDay;
        /// <summary>
        /// 显示功能类型
        /// </summary>
        [DefaultValue(DateDisplayTypes.YearMonthDay)]
        [Description("显示功能类型")]
        public DateDisplayTypes DateDisplayType {
            get { return dateDisplayType; }
            set {
                if (dateDisplayType == value)
                    return;

                DateDisplayTypeChangedEventArgs arg = new DateDisplayTypeChangedEventArgs() { OldDateDisplayType = dateDisplayType, NewDateDisplayType = value };

                dateDisplayType = value;
                DateDisplayStatus = DateDisplayStatuss.Default;

                LoadDateForControl(DateValue);

                InitializeTimeRectangle();

                UpdateRectangleText();
                Invalidate();

                OnDateDisplayTypeChanged(arg);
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

        private DateDisplayStatuss dateDisplayStatus = DateDisplayStatuss.Default;
        /// <summary>
        /// 在指定显示功能类型下面板显示状态
        /// </summary>
        [Browsable(false)]
        [DefaultValue(DateDisplayStatuss.Default)]
        [Description("在指定显示功能类型下面板显示状态")]
        public DateDisplayStatuss DateDisplayStatus {
            get { return dateDisplayStatus; }
            set {
                if (dateDisplayStatus == value)
                    return;
                dateDisplayStatus = value;
            }
        }

        private bool dateReadOnly = false;
        /// <summary>
        /// 日期面板是否只读
        /// </summary>
        [DefaultValue(false)]
        [Description("日期面板是否只读")]
        public bool DateReadOnly {
            get { return dateReadOnly; }
            set {
                if (dateReadOnly == value)
                    return;
                dateReadOnly = value;
                UpdateRectangleText();
                Invalidate();
            }
        }

        private bool autoConfirm = false;
        /// <summary>
        /// 是否开启自动确认
        /// </summary>
        [DefaultValue(false)]
        [Description("是否开启自动确认")]
        public bool AutoConfirm {
            get { return autoConfirm; }
            set {
                if (autoConfirm == value)
                    return;
                autoConfirm = value;
            }
        }

        private bool minMaxInput = false;
        /// <summary>
        /// 最小值最大值是否限制输入值(否则只限制选择面板)
        /// </summary>
        [DefaultValue(false)]
        [Description("最小值最大值是否限制输入值(否则只限制选择面板)")]
        public bool MinMaxInput {
            get { return minMaxInput; }
            set {
                if (minMaxInput == value)
                    return;
                minMaxInput = value;
                UpdateRectangleText();
                Invalidate();
            }
        }

        private bool minMaxTip = true;
        /// <summary>
        /// 是否显示最小值最大值限制提示信息
        /// </summary>
        [DefaultValue(true)]
        [Description("是否显示最小值最大值限制提示信息")]
        public bool MinMaxTip {
            get { return minMaxTip; }
            set {
                if (minMaxTip == value)
                    return;
                minMaxTip = value;
                UpdateBottomRectangleText();
                Invalidate();
            }
        }

        private DateTime minValue = minDate;
        /// <summary>
        /// 最小日期
        /// </summary>
        [DefaultValue(typeof(DateTime), "1753,1,1")]
        [Description("最小日期")]
        public DateTime MinValue {
            get { return minValue; }
            set {
                if (minValue.Date == value.Date)
                    return;
                if (value.Date < minDate)
                    value = minDate;
                if (value.Date > MaxValue)
                    value = MaxValue;
                minValue = value.Date;
                UpdateBottomRectangleText();
                Invalidate();
            }
        }

        private DateTime maxValue = maxDate;
        /// <summary>
        /// 最大日期
        /// </summary>
        [DefaultValue(typeof(DateTime), "9998,12,31")]
        [Description("最大日期")]
        public DateTime MaxValue {
            get { return maxValue; }
            set {
                if (maxValue.Date == value.Date)
                    return;
                if (value.Date > maxDate)
                    value = maxDate;
                if (value.Date < MinValue)
                    value = MinValue;
                maxValue = value.Date;
                UpdateBottomRectangleText();
                Invalidate();
            }
        }

        private DateTime? dateValue = null;
        /// <summary>
        /// 日期
        /// </summary>
        [DefaultValue(null)]
        [Description("日期")]
        public DateTime? DateValue {
            get {
                if (dateValue.HasValue) {
                    if (DateDisplayType == DateDisplayTypes.Year || DateDisplayType == DateDisplayTypes.YearMonth || DateDisplayType == DateDisplayTypes.YearMonthDay)
                        return dateValue.Value.Date;
                    else
                        return dateValue.Value;
                } else
                    return null;
            }
            set {
                if (dateValue == value)
                    return;

                if (value.HasValue && MinMaxInput) {

                    if (DateDisplayType == DateDisplayTypes.Year) {
                        if (value.Value.Date.Year < MinValue.Year)
                            value = new DateTime(MinValue.Year, 0, 0);
                        if (value.Value.Date.Year > MaxValue.Year)
                            value = new DateTime(MaxValue.Year, 0, 0);
                    } else if (DateDisplayType == DateDisplayTypes.YearMonth) {
                        if (value.Value.Date.Year < MinValue.Year || value.Value.Date.Year >= MinValue.Year && value.Value.Date.Month < MinValue.Month)
                            value = new DateTime(MinValue.Year, MinValue.Month, 0);
                        if (value.Value.Date.Year > MaxValue.Year || value.Value.Date.Year <= MaxValue.Year && value.Value.Date.Month > MaxValue.Month)
                            value = new DateTime(MaxValue.Year, MaxValue.Month, 0);
                    } else if (YearMonthDayOrTime) {
                        if (value.Value.Date < MinValue)
                            value = MinValue;
                        if (value.Value.Date > MaxValue)
                            value = MaxValue;
                    }
                }

                if (dateValue == value)
                    return;

                DateValueChangedEventArgs arg = new DateValueChangedEventArgs() { OldDateValue = dateValue, NewDateValue = value };

                dateValue = value;

                LoadDateForControl(dateValue);

                UpdateRectangleText();
                Invalidate();

                OnDateValueChanged(arg);
            }
        }

        /// <summary>
        /// 该控件功能是否为包含日选择或时间选择
        /// </summary>
        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [Description("该控件功能是否为包含日选择或时间选择")]
        public bool YearMonthDayOrTime {
            get { return DateDisplayType == DateDisplayTypes.YearMonthDay || DateDisplayType == DateDisplayTypes.YearMonthDayHour || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond; }
        }

        #region 顶部工具栏

        private Color topBarBackColor = Color.FromArgb(153, 204, 153);
        /// <summary>
        /// 顶部工具栏背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 153")]
        [Description("顶部工具栏背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TopBarBackColor {
            get { return topBarBackColor; }
            set {
                if (topBarBackColor == value)
                    return;
                topBarBackColor = value;
            }
        }

        private Color topBarBtnForeNormalColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 顶部工具栏按钮字体颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("顶部工具栏按钮字体颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TopBarBtnForeNormalColor {
            get { return topBarBtnForeNormalColor; }
            set {
                if (topBarBtnForeNormalColor == value)
                    return;
                topBarBtnForeNormalColor = value;
            }
        }

        private Color topBarBtnForeEnterColor = Color.FromArgb(200, 255, 255, 255);
        /// <summary>
        /// 顶部工具栏按钮字体颜色(鼠标进入)
        /// </summary>
        [DefaultValue(typeof(Color), "200, 255, 255, 255")]
        [Description("顶部工具栏按钮字体颜色(鼠标进入)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TopBarBtnForeEnterColor {
            get { return topBarBtnForeEnterColor; }
            set {
                if (topBarBtnForeEnterColor == value)
                    return;
                topBarBtnForeEnterColor = value;
            }
        }

        #endregion

        #region 日期面板

        private Color dateBackNormalColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 日期面板背景颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("日期面板背景颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateBackNormalColor {
            get { return dateBackNormalColor; }
            set {
                if (dateBackNormalColor == value)
                    return;
                dateBackNormalColor = value;
            }
        }

        private Color dateBackSelectedColor = Color.FromArgb(153, 204, 153);
        /// <summary>
        /// 日期面板日期背景颜色(选中)
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 153")]
        [Description("日期面板日期背景颜色(选中)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateBackSelectedColor {
            get { return dateBackSelectedColor; }
            set {
                if (dateBackSelectedColor == value)
                    return;
                dateBackSelectedColor = value;
            }
        }

        private Color dateBackDisabledColor = Color.FromArgb(220, 220, 220);
        /// <summary>
        /// 日期面板日期背景颜色(禁用)
        /// </summary>
        [DefaultValue(typeof(Color), "220, 220, 220")]
        [Description("日期面板日期背景颜色(禁用)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateBackDisabledColor {
            get { return dateBackDisabledColor; }
            set {
                if (dateBackDisabledColor == value)
                    return;
                dateBackDisabledColor = value;
            }
        }

        private Color dateTitleForeColor = Color.FromArgb(105, 105, 105);
        /// <summary>
        /// 日期面板标题字体颜色
        /// </summary>
        [DefaultValue(typeof(Color), "105, 105, 105")]
        [Description("日期面板标题字体颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateTitleForeColor {
            get { return dateTitleForeColor; }
            set {
                if (dateTitleForeColor == value)
                    return;
                dateTitleForeColor = value;
            }
        }

        private Color dateForePastColor = Color.FromArgb(135, 206, 235);
        /// <summary>
        /// 日期面板过期日期字体颜色(过去)
        /// </summary>
        [DefaultValue(typeof(Color), "135, 206, 235")]
        [Description("日期面板过期日期字体颜色(过去)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateForePastColor {
            get { return dateForePastColor; }
            set {
                if (dateForePastColor == value)
                    return;
                dateForePastColor = value;
            }
        }

        private Color dateForeNormalColor = Color.FromArgb(153, 204, 153);
        /// <summary>
        /// 日期面板正常日期字体颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 153")]
        [Description("日期面板正常日期字体颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateForeNormalColor {
            get { return dateForeNormalColor; }
            set {
                if (dateForeNormalColor == value)
                    return;
                dateForeNormalColor = value;
            }
        }

        private Color dateForeFutureColor = Color.FromArgb(135, 206, 235);
        /// <summary>
        /// 日期面板未来日期字体颜色(未来)
        /// </summary>
        [DefaultValue(typeof(Color), "135, 206, 235")]
        [Description("日期面板未来日期字体颜色(未来)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateForeFutureColor {
            get { return dateForeFutureColor; }
            set {
                if (dateForeFutureColor == value)
                    return;
                dateForeFutureColor = value;
            }
        }

        private Color dateBackEnterColor = Color.FromArgb(189, 220, 220, 220);
        /// <summary>
        /// 日期面板日期背景颜色(鼠标进入)
        /// </summary>
        [DefaultValue(typeof(Color), "189, 220, 220, 220")]
        [Description("日期面板日期背景颜色(鼠标进入)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateBackEnterColor {
            get { return dateBackEnterColor; }
            set {
                if (dateBackEnterColor == value)
                    return;
                dateBackEnterColor = value;
            }
        }

        private Color dateForeSelectedColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 日期面板日期字体颜色(选中)
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("日期面板日期字体颜色(选中)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateForeSelectedColor {
            get { return dateForeSelectedColor; }
            set {
                if (dateForeSelectedColor == value)
                    return;
                dateForeSelectedColor = value;
            }
        }

        private Color dateForeDisabledColor = Color.FromArgb(192, 192, 192);
        /// <summary>
        /// 日期面板日期字体颜色(禁用)
        /// </summary>
        [DefaultValue(typeof(Color), "192, 192, 192")]
        [Description("日期面板日期字体颜色(禁用)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color DateForeDisabledColor {
            get { return dateForeDisabledColor; }
            set {
                if (dateForeDisabledColor == value)
                    return;
                dateForeDisabledColor = value;
            }
        }

        #region 时间

        private Color timeCrossLineColor = Color.FromArgb(40, 128, 128, 128);
        /// <summary>
        /// 时间选项分割线颜色
        /// </summary>
        [DefaultValue(typeof(Color), "40, 128, 128, 128")]
        [Description("时间选项分割线颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TimeCrossLineColor {
            get { return timeCrossLineColor; }
            set {
                if (timeCrossLineColor == value)
                    return;
                timeCrossLineColor = value;
            }
        }

        private Color timeBackSelectedColor = Color.FromArgb(153, 204, 153);
        /// <summary>
        /// 时间面板时间背景颜色(选中)
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 153")]
        [Description("时间面板时间字体颜色(选中)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TimeBackSelectedColor {
            get { return timeBackSelectedColor; }
            set {
                if (timeBackSelectedColor == value)
                    return;
                timeBackSelectedColor = value;
            }
        }

        private Color timeForeNormalColor = Color.FromArgb(153, 204, 153);
        /// <summary>
        /// 时间面板时间字体颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 153")]
        [Description("时间面板时间字体颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TimeForeNormalColor {
            get { return timeForeNormalColor; }
            set {
                if (timeForeNormalColor == value)
                    return;
                timeForeNormalColor = value;
            }
        }

        private Color timeForeSelectedColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 时间面板时间字体颜色(选中)
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("时间面板时间字体颜色(选中)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TimeForeSelectedColor {
            get { return timeForeSelectedColor; }
            set {
                if (timeForeSelectedColor == value)
                    return;
                timeForeSelectedColor = value;
            }
        }

        private Color timeScrollBackColor = Color.FromArgb(40, 128, 128, 128);
        /// <summary>
        /// 时间滚动条背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "40, 128, 128, 128")]
        [Description("时间滚动条背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TimeScrollBackColor {
            get { return timeScrollBackColor; }
            set {
                if (timeScrollBackColor == value)
                    return;
                timeScrollBackColor = value;

            }
        }

        private Color timeScrollSlideColor = Color.FromArgb(150, 128, 128, 128);
        /// <summary>
        /// 时间滚动条滑块颜色
        /// </summary>
        [DefaultValue(typeof(Color), "150,128, 128, 128")]
        [Description("时间滚动条滑块颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color TimeScrollSlideColor {
            get { return timeScrollSlideColor; }
            set {
                if (timeScrollSlideColor == value)
                    return;
                timeScrollSlideColor = value;

            }
        }

        #endregion

        #endregion

        #region 底部工具栏

        private Color bottomBarBackBorderColor = Color.FromArgb(233, 233, 233);
        /// <summary>
        /// 底部工具栏边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "233, 233, 233")]
        [Description("底部工具栏边框颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBackBorderColor {
            get { return bottomBarBackBorderColor; }
            set {
                if (bottomBarBackBorderColor == value)
                    return;
                bottomBarBackBorderColor = value;
            }
        }

        private Color bottomBarBackColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 底部工具栏背景颜色
        /// </summary>
        [DefaultValue(typeof(Color), "255, 255, 255")]
        [Description("底部工具栏背景颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBackColor {
            get { return bottomBarBackColor; }
            set {
                if (bottomBarBackColor == value)
                    return;
                bottomBarBackColor = value;
            }
        }

        private Color bottomBarTipForeColor = Color.FromArgb(255, 204, 153);
        /// <summary>
        /// 底部工具栏最小最大限制提示字体颜色
        /// </summary>
        [DefaultValue(typeof(Color), "255, 204, 153")]
        [Description("底部工具栏最小最大限制提示字体颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarTipForeColor {
            get { return bottomBarTipForeColor; }
            set {
                if (bottomBarTipForeColor == value)
                    return;
                bottomBarTipForeColor = value;
            }
        }

        #region 时钟

        private Color bottomBarClockBorderColor = Color.FromArgb(233, 143, 54);
        /// <summary>
        ///时钟边框颜色
        /// </summary>
        [DefaultValue(typeof(Color), "233, 143, 54")]
        [Description("时钟边框颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarClockBorderColor {
            get { return bottomBarClockBorderColor; }
            set {
                if (bottomBarClockBorderColor == value)
                    return;
                bottomBarClockBorderColor = value;
            }
        }

        private Color bottomBarClockDotColor = Color.FromArgb(0, 0, 0);
        /// <summary>
        ///时钟点颜色
        /// </summary>
        [DefaultValue(typeof(Color), "0, 0, 0")]
        [Description("时钟点颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarClockDotColor {
            get { return bottomBarClockDotColor; }
            set {
                if (bottomBarClockDotColor == value)
                    return;
                bottomBarClockDotColor = value;
                if (YearMonthDayOrTime) {
                    Invalidate();
                }
            }
        }

        private Color bottomBarClockHourColor = Color.FromArgb(71, 88, 126);
        /// <summary>
        ///时钟时指针颜色
        /// </summary>
        [DefaultValue(typeof(Color), "71, 88, 126")]
        [Description("时钟时指针颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarClockHourColor {
            get { return bottomBarClockHourColor; }
            set {
                if (bottomBarClockHourColor == value)
                    return;
                bottomBarClockHourColor = value;
            }
        }

        private Color bottomBarClockMinuteColor = Color.FromArgb(71, 88, 126);
        /// <summary>
        ///时钟分指针颜色
        /// </summary>
        [DefaultValue(typeof(Color), "71, 88, 126")]
        [Description("时钟分指针颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarClockMinuteColor {
            get { return bottomBarClockMinuteColor; }
            set {
                if (bottomBarClockMinuteColor == value)
                    return;
                bottomBarClockMinuteColor = value;
            }
        }

        private Color bottomBarClockSecondColor = Color.FromArgb(223, 137, 135);
        /// <summary>
        ///时钟秒指针颜色
        /// </summary>
        [DefaultValue(typeof(Color), "223, 137, 135")]
        [Description("时钟秒指针颜色")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarClockSecondColor {
            get { return bottomBarClockSecondColor; }
            set {
                if (bottomBarClockSecondColor == value)
                    return;
                bottomBarClockSecondColor = value;
            }
        }

        #endregion

        #region 按钮

        private Color bottomBarBtnBackNormalColor = Color.FromArgb(153, 204, 153);
        /// <summary>
        /// 底部工具栏按钮背景颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "153, 204, 153")]
        [Description("底部工具栏按钮背景颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnBackNormalColor {
            get { return bottomBarBtnBackNormalColor; }
            set {
                if (bottomBarBtnBackNormalColor == value)
                    return;
                bottomBarBtnBackNormalColor = value;
            }
        }

        private Color bottomBarBtnForeNormalColor = Color.FromArgb(255, 255, 255);
        /// <summary>
        /// 底部工具栏按钮字体颜色(正常)
        /// </summary>
        [DefaultValue(typeof(Color), "255,255,255")]
        [Description("底部工具栏按钮字体颜色(正常)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnForeNormalColor {
            get { return bottomBarBtnForeNormalColor; }
            set {
                if (bottomBarBtnForeNormalColor == value)
                    return;
                bottomBarBtnForeNormalColor = value;
            }
        }

        private Color bottomBarBtnBackEnterColor = Color.FromArgb(200, 153, 204, 153);
        /// <summary>
        /// 底部工具栏按钮背景颜色(鼠标进入)
        /// </summary>
        [DefaultValue(typeof(Color), "200, 153, 204, 153")]
        [Description("底部工具栏按钮背景颜色(鼠标进入)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnBackEnterColor {
            get { return bottomBarBtnBackEnterColor; }
            set {
                if (bottomBarBtnBackEnterColor == value)
                    return;
                bottomBarBtnBackEnterColor = value;
            }
        }

        private Color bottomBarBtnForeEnterColor = Color.FromArgb(200, 255, 255, 255);
        /// <summary>
        /// 底部工具栏按钮字体颜色(鼠标进入)
        /// </summary>
        [DefaultValue(typeof(Color), "200,255,255,255")]
        [Description("底部工具栏按钮字体颜色(鼠标进入)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnForeEnterColor {
            get { return bottomBarBtnForeEnterColor; }
            set {
                if (bottomBarBtnForeEnterColor == value)
                    return;
                bottomBarBtnForeEnterColor = value;
            }
        }

        private Color bottomBarBtnBackDisabledColor = Color.FromArgb(170, 153, 204, 153);
        /// <summary>
        /// 底部工具栏按钮背景颜色(禁用)
        /// </summary>
        [DefaultValue(typeof(Color), "170, 153, 204, 153")]
        [Description("底部工具栏按钮背景颜色(禁用)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnBackDisabledColor {
            get { return bottomBarBtnBackDisabledColor; }
            set {
                if (bottomBarBtnBackDisabledColor == value)
                    return;
                bottomBarBtnBackDisabledColor = value;
            }
        }

        private Color bottomBarBtnForeDisabledColor = Color.FromArgb(170, 255, 255, 255);
        /// <summary>
        /// 底部工具栏按钮字体颜色(禁用)
        /// </summary>
        [DefaultValue(typeof(Color), "170, 255, 255, 255")]
        [Description("底部工具栏按钮字体颜色(禁用)")]
        [Editor(typeof(ColorEditorExt), typeof(UITypeEditor))]
        public Color BottomBarBtnForeDisabledColor {
            get { return bottomBarBtnForeDisabledColor; }
            set {
                if (bottomBarBtnForeDisabledColor == value)
                    return;
                bottomBarBtnForeDisabledColor = value;
            }
        }

        #endregion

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

        /// <summary>
        /// 控件默认大小
        /// </summary>
        [DefaultValue(typeof(Size), "226, 298")]
        [Description("控件默认大小")]
        protected override Size DefaultSize {
            get {
                return new Size(226, 298); ;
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
        /// 最小日期
        /// </summary>
        private static readonly DateTime minDate = new DateTime(1753, 1, 1).Date;
        /// <summary>
        /// 最大日期
        /// </summary>
        private static readonly DateTime maxDate = new DateTime(9998, 12, 31).Date;

        /// <summary>
        /// 顶部工具栏高度
        /// </summary>
        private readonly int topbar_rect_height = 36;

        /// <summary>
        /// 日期面板宽度
        /// </summary>
        private readonly int date_rect_width = 226;
        /// <summary>
        /// 日期面板高度
        /// </summary>
        private readonly int date_rect_height = 226;
        /// <summary>
        /// 日期标题
        /// </summary>
        private readonly string[] days_titles = new string[] { "日", "一", "二", "三", "四", "五", "六" };
        /// <summary>
        /// 年面板年选项宽度
        /// </summary>
        private readonly int year_rectf_item_width = 66;
        /// <summary>
        /// 年面板年选项高度
        /// </summary>
        private readonly int year_rectf_item_height = 36;
        /// <summary>
        /// 月面板月选项宽度
        /// </summary>
        private readonly int month_rectf_item_width = 66;
        /// <summary>
        /// 月面板月选项高度
        /// </summary>
        private readonly int month_rectf_item_height = 36;
        /// <summary>
        /// 日面板月选项宽度
        /// </summary>
        private readonly int day_rectf_item_width = 30;
        /// <summary>
        /// 日面板月选项高度
        /// </summary>
        private readonly int day_rectf_item_height = 30;

        /// <summary>
        /// 时间面板顶部工具栏高度
        /// </summary>
        private readonly int time_topbar_rect_height = 36;

        /// <summary>
        /// 时间面板选项高度
        /// </summary>
        public int time_item_height = 26;
        /// <summary>
        /// 滚动条厚度
        /// </summary>
        private int timeScrollThickness = 8;

        /// <summary>
        /// 底部工具栏高度
        /// </summary>
        private readonly int bottombar_rect_height = 36;

        /// <summary>
        /// 开始日期对象
        /// </summary>
        private DateClass DateObject;

        /// <summary>
        /// 画笔管理
        /// </summary>
        private SolidBrushManage SolidBrushManageObject;

        /// <summary>
        /// 居中字体格式
        /// </summary>
        private static readonly StringFormat center_sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        #endregion

        public DatePickerExt() {
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.FromArgb(255, 255, 255);

            SolidBrushManageObject = new SolidBrushManage(this);
            DateObject = new DateClass();

            LoadDateForControl(DateValue);

            InitializeRectangle();
            UpdateRectangleText();
        }

        #region 重写

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            RectangleF rectf = new RectangleF(ClientRectangle.X, ClientRectangle.Y, ClientRectangle.Width, ClientRectangle.Height);

            #region 背景
            SolidBrush back_sb = new SolidBrush(BackColor);
            g.FillRectangle(back_sb, rectf);
            back_sb.Dispose();
            #endregion
            #region 顶部工具栏
            DrawTopBar(g);
            #endregion
            #region 年面板
            if (DateDisplayType == DateDisplayTypes.Year || DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                DrawYear(g);
            }
            #endregion
            #region 月面板
            else if (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                DrawYearMonth(g);
            }
            #endregion
            #region 日面板
            else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.Default) {
                DrawYearMonthDay(g);
            }
            #endregion
            #region 时间面板
            else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                DrawTime(g);
            }
            #endregion
            #region 底部工具栏
            DrawBottomBar(g);
            #endregion
            #region 控件激活的虚线
            if (activatedState) {
                #region 年
                #region
                if (DateDisplayType == DateDisplayTypes.Year) {
                    if (DateObject.YearMain.activeIndex == -2) {
                        DrawActiveBorder(g, DateObject.TopBar.prev_year_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == -1) {
                        DrawActiveBorder(g, DateObject.TopBar.next_year_btn.Rect);
                    } else if (0 <= DateObject.YearMain.activeIndex && DateObject.YearMain.activeIndex <= 11) {
                        DrawActiveBorder(g, DateObject.YearMain.itemArr[DateObject.YearMain.activeIndex].Rect);
                    } else if (DateObject.YearMain.activeIndex == 12) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_clear_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == 13) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_now_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == 14) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_confirm_btn.Rect);
                    }
                }
                #endregion
                #region
                else if (DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year) {
                    if (DateObject.YearMain.activeIndex == -3) {
                        DrawActiveBorder(g, DateObject.TopBar.prev_year_btn.Rect);
                    }
                    if (DateObject.YearMain.activeIndex == -2) {
                        DrawActiveBorder(g, DateObject.TopBar.monthyear_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == -1) {
                        DrawActiveBorder(g, DateObject.TopBar.next_year_btn.Rect);
                    } else if (0 <= DateObject.YearMain.activeIndex && DateObject.YearMain.activeIndex <= 11) {
                        DrawActiveBorder(g, DateObject.YearMain.itemArr[DateObject.YearMain.activeIndex].Rect);
                    } else if (DateObject.YearMain.activeIndex == 12) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_clear_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == 13) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_now_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == 14) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_confirm_btn.Rect);
                    }
                }
                #endregion
                #region
                else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                    if (DateObject.YearMain.activeIndex == -6) {
                        DrawActiveBorder(g, DateObject.TopBar.prev_year_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == -5) {
                        DrawActiveBorder(g, DateObject.TopBar.prev_month_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == -4) {
                        DrawActiveBorder(g, DateObject.TopBar.month_btn.Rect);
                    }
                    if (DateObject.YearMain.activeIndex == -3) {
                        DrawActiveBorder(g, DateObject.TopBar.year_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == -2) {
                        DrawActiveBorder(g, DateObject.TopBar.next_month_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == -1) {
                        DrawActiveBorder(g, DateObject.TopBar.next_year_btn.Rect);
                    } else if (0 <= DateObject.YearMain.activeIndex && DateObject.YearMain.activeIndex <= 11) {
                        DrawActiveBorder(g, DateObject.YearMain.itemArr[DateObject.YearMain.activeIndex].Rect);
                    } else if (DateObject.YearMain.activeIndex == 12) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_time_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == 13) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_clear_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == 14) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_now_btn.Rect);
                    } else if (DateObject.YearMain.activeIndex == 15) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_confirm_btn.Rect);
                    }
                }
                #endregion
                #endregion
                #region 月
                #region
                else if (DateDisplayType == DateDisplayTypes.YearMonth) {
                    if (DateDisplayStatus == DateDisplayStatuss.Default) {
                        if (DateObject.MonthMain.activeIndex == -3) {
                            DrawActiveBorder(g, DateObject.TopBar.prev_year_btn.Rect);
                        } else if (DateObject.MonthMain.activeIndex == -2) {
                            DrawActiveBorder(g, DateObject.TopBar.monthyear_btn.Rect);
                        } else if (DateObject.MonthMain.activeIndex == -1) {
                            DrawActiveBorder(g, DateObject.TopBar.next_year_btn.Rect);
                        } else if (0 <= DateObject.MonthMain.activeIndex && DateObject.MonthMain.activeIndex <= 11) {
                            DrawActiveBorder(g, DateObject.MonthMain.itemArr[DateObject.MonthMain.activeIndex].Rect);
                        } else if (DateObject.MonthMain.activeIndex == 12) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_clear_btn.Rect);
                        } else if (DateObject.MonthMain.activeIndex == 13) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_now_btn.Rect);
                        } else if (DateObject.MonthMain.activeIndex == 14) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_confirm_btn.Rect);
                        }
                    }
                }
                #endregion
                #region
                else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                    if (DateObject.MonthMain.activeIndex == -6) {
                        DrawActiveBorder(g, DateObject.TopBar.prev_year_btn.Rect);
                    } else if (DateObject.MonthMain.activeIndex == -5) {
                        DrawActiveBorder(g, DateObject.TopBar.prev_month_btn.Rect);
                    } else if (DateObject.MonthMain.activeIndex == -4) {
                        DrawActiveBorder(g, DateObject.TopBar.month_btn.Rect);
                    }
                    if (DateObject.MonthMain.activeIndex == -3) {
                        DrawActiveBorder(g, DateObject.TopBar.year_btn.Rect);
                    } else if (DateObject.MonthMain.activeIndex == -2) {
                        DrawActiveBorder(g, DateObject.TopBar.next_month_btn.Rect);
                    } else if (DateObject.MonthMain.activeIndex == -1) {
                        DrawActiveBorder(g, DateObject.TopBar.next_year_btn.Rect);
                    } else if (0 <= DateObject.MonthMain.activeIndex && DateObject.MonthMain.activeIndex <= 11) {
                        DrawActiveBorder(g, DateObject.MonthMain.itemArr[DateObject.MonthMain.activeIndex].Rect);
                    } else if (DateObject.MonthMain.activeIndex == 12) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_time_btn.Rect);
                    } else if (DateObject.MonthMain.activeIndex == 13) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_clear_btn.Rect);
                    } else if (DateObject.MonthMain.activeIndex == 14) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_now_btn.Rect);
                    } else if (DateObject.MonthMain.activeIndex == 15) {
                        DrawActiveBorder(g, DateObject.BottomBar.bottombar_confirm_btn.Rect);
                    }
                }
                #endregion
                #endregion
                #region 日
                #region
                else if (YearMonthDayOrTime) {
                    if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                        if (DateObject.DayMain.activeIndex == 0) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_time_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == 1) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_clear_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == 2) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_now_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == 3) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_confirm_btn.Rect);
                        }
                    } else {
                        if (DateObject.DayMain.activeIndex == -6) {
                            DrawActiveBorder(g, DateObject.TopBar.prev_year_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == -5) {
                            DrawActiveBorder(g, DateObject.TopBar.prev_month_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == -4) {
                            DrawActiveBorder(g, DateObject.TopBar.month_btn.Rect);
                        }
                        if (DateObject.DayMain.activeIndex == -3) {
                            DrawActiveBorder(g, DateObject.TopBar.year_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == -2) {
                            DrawActiveBorder(g, DateObject.TopBar.next_month_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == -1) {
                            DrawActiveBorder(g, DateObject.TopBar.next_year_btn.Rect);
                        } else if (7 <= DateObject.DayMain.activeIndex && DateObject.DayMain.activeIndex <= 48) {
                            DrawActiveBorder(g, DateObject.DayMain.itemArr[DateObject.DayMain.activeIndex].Rect);
                        } else if (DateObject.DayMain.activeIndex == 49) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_time_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == 50) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_clear_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == 51) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_now_btn.Rect);
                        } else if (DateObject.DayMain.activeIndex == 52) {
                            DrawActiveBorder(g, DateObject.BottomBar.bottombar_confirm_btn.Rect);
                        }
                    }
                }
                #endregion
                #endregion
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
        }

        protected override void OnLostFocus(EventArgs e) {
            base.OnLostFocus(e);

            if (DesignMode)
                return;

            activatedState = false;
            if (SolidBrushManageObject != null)
                SolidBrushManageObject.ReleaseSolidBrushs();
        }

        protected override bool ProcessDialogKey(Keys keyData) {
            if (DesignMode) {
                return base.ProcessDialogKey(keyData);
            }

            if (activatedState) {
                #region Left
                if (keyData == Keys.Left) {
                    int index_tmp = UpdateActiveIndexByKey(GetIndexOffset(KeyOffsetTypes.Left));
                    return false;
                }
                #endregion
                #region Right
                else if (keyData == Keys.Right) {
                    int index_tmp = UpdateActiveIndexByKey(GetIndexOffset(KeyOffsetTypes.Right));
                    return false;
                }
                #endregion
                #region Up
                else if (keyData == Keys.Up) {
                    int index_tmp = UpdateActiveIndexByKey(GetIndexOffset(KeyOffsetTypes.Up));
                    return false;
                }
                #endregion
                #region Down
                else if (keyData == Keys.Down) {
                    int index_tmp = UpdateActiveIndexByKey(GetIndexOffset(KeyOffsetTypes.Down));
                    return false;
                }
                #endregion
                #region Enter
                else if (keyData == Keys.Enter) {
                    ActiveIndexClick();
                    return false;
                }
                #endregion
            }

            return base.ProcessDialogKey(keyData);
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);

            if (DesignMode)
                return;

            if (DateReadOnly)
                return;

            #region  顶部工具栏鼠标按下释放
            DateObject.TopBar.prev_year_btn.ismovedown = false;
            DateObject.TopBar.prev_month_btn.ismovedown = false;
            DateObject.TopBar.next_month_btn.ismovedown = false;
            DateObject.TopBar.next_year_btn.ismovedown = false;
            DateObject.TopBar.next_month_btn.ismovedown = false;
            DateObject.TopBar.monthyear_btn.ismovedown = false;
            #endregion

            #region 年面板、年面板选项(鼠标按下释放、鼠标离开)
            if (DateDisplayType == DateDisplayTypes.Year || DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                DateObject.TimeMain.HourArea.MoveStatus = MoveStatuss.Normal;
                for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                    DateObject.YearMain.itemArr[i].ismovedown = false;
                    DateObject.YearMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                }
                DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.MoveStatus = MoveStatuss.Normal;
                DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.ismovedown = false;
            }
            #endregion
            #region 月面板、月面板选项(鼠标按下释放、鼠标离开)
            else if (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                DateObject.TimeMain.MinuteArea.MoveStatus = MoveStatuss.Normal;
                for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                    DateObject.MonthMain.itemArr[i].ismovedown = false;
                    DateObject.MonthMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                }
                DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.MoveStatus = MoveStatuss.Normal;
                DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.ismovedown = false;
            }
            #endregion
            #region 日面板、日面板选项(鼠标按下释放、鼠标离开)
            else if (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                DateObject.TimeMain.SecondArea.MoveStatus = MoveStatuss.Normal;
                for (int i = 0; i < DateObject.DayMain.itemArr.Length; i++) {
                    DateObject.DayMain.itemArr[i].ismovedown = false;
                    DateObject.DayMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                }
                DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.MoveStatus = MoveStatuss.Normal;
                DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.ismovedown = false;
            }
            #endregion
            #region 时间面板鼠标按下释放
            if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                #region 时区域鼠标按下释放
                DateObject.TimeMain.HourArea.ismovedown = false;
                for (int i = 0; i < DateObject.TimeMain.HourArea.itemArr.Length; i++) {
                    DateObject.TimeMain.HourArea.itemArr[i].ismovedown = false;
                }
                DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.ismovedown = false;
                #endregion
                #region 分区域鼠标按下释放
                DateObject.TimeMain.MinuteArea.ismovedown = false;
                for (int i = 0; i < DateObject.TimeMain.MinuteArea.itemArr.Length; i++) {
                    DateObject.TimeMain.MinuteArea.itemArr[i].ismovedown = false;
                }
                DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.ismovedown = false;
                #endregion
                #region 秒区域鼠标按下释放
                DateObject.TimeMain.SecondArea.ismovedown = false;
                for (int i = 0; i < DateObject.TimeMain.SecondArea.itemArr.Length; i++) {
                    DateObject.TimeMain.SecondArea.itemArr[i].ismovedown = false;
                }
                DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.ismovedown = false;
                #endregion
            }
            #endregion

            #region  底部工具栏鼠标按下释放
            DateObject.BottomBar.bottombar_time_btn.ismovedown = false;
            DateObject.BottomBar.bottombar_clear_btn.ismovedown = false;
            DateObject.BottomBar.bottombar_now_btn.ismovedown = false;
            DateObject.BottomBar.bottombar_confirm_btn.ismovedown = false;
            #endregion
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);

            if (DesignMode)
                return;

            if (DateReadOnly)
                return;

            if (activatedState == false) {
                Select();
            }
            if (!Focused) {
                Focus();
            }

            #region  顶部工具栏鼠标按下
            #region   上一年按钮鼠标按下
            if (DateObject.TopBar.prev_year_btn.Rect.Contains(e.Location)) {
                DateObject.TopBar.prev_year_btn.ismovedown = true;
            }
            #endregion
            #region 上一月按钮鼠标按下
            else if (DateObject.TopBar.prev_month_btn.Rect.Contains(e.Location)) {
                DateObject.TopBar.prev_month_btn.ismovedown = true;
            }
            #endregion
            #region 月按钮鼠标按下
            else if (DateObject.TopBar.month_btn.Rect.Contains(e.Location) && YearMonthDayOrTime) {
                DateObject.TopBar.month_btn.ismovedown = true;
            }
            #endregion
            #region 年按钮鼠标按下
            else if (DateObject.TopBar.year_btn.Rect.Contains(e.Location) && (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime)) {
                DateObject.TopBar.year_btn.ismovedown = true;
            }
            #endregion
            #region 下一月按钮鼠标按下
            else if (DateObject.TopBar.next_month_btn.Rect.Contains(e.Location)) {
                DateObject.TopBar.next_month_btn.ismovedown = true;
            }
            #endregion
            #region 下一年按钮鼠标按下
            else if (DateObject.TopBar.next_year_btn.Rect.Contains(e.Location)) {
                DateObject.TopBar.next_year_btn.ismovedown = true;
            }
            #endregion
            #endregion

            #region 年面板选项鼠标按下
            if (DateDisplayType == DateDisplayTypes.Year || DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                if (DateObject.YearMain.Rect.Contains(e.Location)) {
                    for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                        if (DateObject.YearMain.itemArr[i].Rect.Contains(e.Location)) {
                            DateObject.YearMain.itemArr[i].ismovedown = true;
                        }
                    }
                }
            }
            #endregion
            #region 月面板选项鼠标按下
            else if (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                    if (DateObject.MonthMain.itemArr[i].Rect.Contains(e.Location)) {
                        DateObject.MonthMain.itemArr[i].ismovedown = true;
                    }
                }

            }
            #endregion
            #region 日面板选项鼠标按下
            else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.Default) {
                for (int i = 0; i < DateObject.DayMain.itemArr.Length; i++) {
                    if (DateObject.DayMain.itemArr[i].Rect.Contains(e.Location)) {
                        DateObject.DayMain.itemArr[i].ismovedown = true;
                    }
                }
            }
            #endregion
            #region 时间面板鼠标按下
            else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                #region 滚动条滑块鼠标按下
                if (DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.ismovedown = true;
                    DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.movedownpoint = e.Location;

                } else if (DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.ismovedown = true;
                    DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.movedownpoint = e.Location;

                } else if (DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.ismovedown = true;
                    DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.movedownpoint = e.Location;

                }
                #endregion
                #region 时区域、时区域选项鼠标按下
                if (DateObject.TimeMain.HourArea.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.HourArea.ismovedown = true;
                    DateObject.TimeMain.HourArea.movedownpoint = e.Location;
                    int y = GetDisplayY(DateObject.TimeMain.HourArea.verticalScroll);
                    for (int i = 0; i < DateObject.TimeMain.HourArea.itemArr.Length; i++) {
                        if (DateObject.TimeMain.HourArea.itemArr[i].Rect != Rectangle.Empty) {
                            if (DateObject.TimeMain.HourArea.itemArr[i].Rect.Contains(new Point(e.Location.X, e.Location.Y - y))) {
                                DateObject.TimeMain.HourArea.itemArr[i].ismovedown = true;
                                break;
                            }
                        }
                    }
                }
                #endregion
                #region 分区域、分区域选项鼠标按下
                else if (DateObject.TimeMain.MinuteArea.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.MinuteArea.ismovedown = true;
                    DateObject.TimeMain.MinuteArea.movedownpoint = e.Location;
                    int y = GetDisplayY(DateObject.TimeMain.MinuteArea.verticalScroll);
                    for (int i = 0; i < DateObject.TimeMain.MinuteArea.itemArr.Length; i++) {
                        if (DateObject.TimeMain.MinuteArea.itemArr[i].Rect != Rectangle.Empty) {
                            if (DateObject.TimeMain.MinuteArea.itemArr[i].Rect.Contains(new Point(e.Location.X, e.Location.Y - y))) {
                                DateObject.TimeMain.MinuteArea.itemArr[i].ismovedown = true;
                                break;
                            }
                        }
                    }
                }
                #endregion
                #region 秒区域、秒区域选项鼠标按下
                else if (DateObject.TimeMain.SecondArea.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.SecondArea.ismovedown = true;
                    DateObject.TimeMain.SecondArea.movedownpoint = e.Location;
                    int y = GetDisplayY(DateObject.TimeMain.SecondArea.verticalScroll);
                    for (int i = 0; i < DateObject.TimeMain.SecondArea.itemArr.Length; i++) {
                        if (DateObject.TimeMain.SecondArea.itemArr[i].Rect != Rectangle.Empty) {
                            if (DateObject.TimeMain.SecondArea.itemArr[i].Rect.Contains(new Point(e.Location.X, e.Location.Y - y))) {
                                DateObject.TimeMain.SecondArea.itemArr[i].ismovedown = true;
                                break;
                            }
                        }
                    }
                }
                #endregion
            }
            #endregion

            #region  底部工具栏鼠标按下
            #region   时钟按钮鼠标按下
            if (DateObject.BottomBar.bottombar_time_btn.Rect.Contains(e.Location)) {
                DateObject.BottomBar.bottombar_time_btn.ismovedown = true;
            }
            #endregion
            #region 清除按钮鼠标按下
            else if (DateObject.BottomBar.bottombar_clear_btn.Rect.Contains(e.Location)) {
                DateObject.BottomBar.bottombar_clear_btn.ismovedown = true;
            }
            #endregion
            #region 现在按钮鼠标按下
            else if (DateObject.BottomBar.bottombar_now_btn.Rect.Contains(e.Location)) {
                DateObject.BottomBar.bottombar_now_btn.ismovedown = true;
            }
            #endregion
            #region 确认按钮鼠标按下
            else if (DateObject.BottomBar.bottombar_confirm_btn.Rect.Contains(e.Location)) {
                DateObject.BottomBar.bottombar_confirm_btn.ismovedown = true;
            }
            #endregion
            #endregion
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);

            if (DesignMode)
                return;

            if (DateReadOnly)
                return;

            #region  顶部工具栏鼠标按下释放
            DateObject.TopBar.prev_year_btn.ismovedown = false;
            DateObject.TopBar.prev_month_btn.ismovedown = false;
            DateObject.TopBar.next_month_btn.ismovedown = false;
            DateObject.TopBar.next_year_btn.ismovedown = false;
            DateObject.TopBar.next_month_btn.ismovedown = false;
            DateObject.TopBar.monthyear_btn.ismovedown = false;
            #endregion

            #region 年面板选项鼠标按下释放
            if (DateDisplayType == DateDisplayTypes.Year || DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                    DateObject.YearMain.itemArr[i].ismovedown = false;
                }
            }
            #endregion
            #region 月面板选项鼠标按下释放
            else if (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                    DateObject.MonthMain.itemArr[i].ismovedown = false;
                }
            }
            #endregion
            #region 日面板选项鼠标按下释放
            else if (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                for (int i = 0; i < DateObject.DayMain.itemArr.Length; i++) {
                    DateObject.DayMain.itemArr[i].ismovedown = false;
                }
            }
            #endregion
            #region 时间面板鼠标按下释放
            if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                #region 时区域鼠标按下释放
                DateObject.TimeMain.HourArea.ismovedown = false;
                for (int i = 0; i < DateObject.TimeMain.HourArea.itemArr.Length; i++) {
                    DateObject.TimeMain.HourArea.itemArr[i].ismovedown = false;
                }
                DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.ismovedown = false;
                #endregion
                #region 分区域鼠标按下释放
                DateObject.TimeMain.MinuteArea.ismovedown = false;
                for (int i = 0; i < DateObject.TimeMain.MinuteArea.itemArr.Length; i++) {
                    DateObject.TimeMain.MinuteArea.itemArr[i].ismovedown = false;
                }
                DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.ismovedown = false;
                #endregion
                #region 秒区域鼠标按下释放
                DateObject.TimeMain.SecondArea.ismovedown = false;
                for (int i = 0; i < DateObject.TimeMain.SecondArea.itemArr.Length; i++) {
                    DateObject.TimeMain.SecondArea.itemArr[i].ismovedown = false;
                }
                DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.ismovedown = false;
                #endregion
            }
            #endregion

            #region  底部工具栏鼠标按下释放
            DateObject.BottomBar.bottombar_time_btn.ismovedown = false;
            DateObject.BottomBar.bottombar_clear_btn.ismovedown = false;
            DateObject.BottomBar.bottombar_now_btn.ismovedown = false;
            DateObject.BottomBar.bottombar_confirm_btn.ismovedown = false;
            #endregion
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);

            if (DesignMode)
                return;

            if (DateReadOnly)
                return;

            bool isreset = false;
            bool isenter = false;

            #region 顶部工具栏鼠标进入离开（用于变色）
            if (DateObject.TopBar.Rect.Contains(e.Location)) {
                #region 上一年按钮
                if (DateObject.TopBar.prev_year_btn.Rect.Contains(e.Location)) {
                    DateObject.TopBar.prev_year_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.TopBar.prev_year_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 上一月按钮
                if (DateObject.TopBar.prev_month_btn.Rect.Contains(e.Location) && YearMonthDayOrTime) {
                    DateObject.TopBar.prev_month_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.TopBar.prev_month_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 月按钮
                if (DateObject.TopBar.month_btn.Rect.Contains(e.Location) && YearMonthDayOrTime) {
                    DateObject.TopBar.month_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.TopBar.month_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 年按钮
                if (DateObject.TopBar.year_btn.Rect.Contains(e.Location) && (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime)) {
                    DateObject.TopBar.year_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.TopBar.year_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 下一月按钮
                if (DateObject.TopBar.next_month_btn.Rect.Contains(e.Location) && YearMonthDayOrTime) {
                    DateObject.TopBar.next_month_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.TopBar.next_month_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 下一年按钮
                if (DateObject.TopBar.next_year_btn.Rect.Contains(e.Location)) {
                    DateObject.TopBar.next_year_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.TopBar.next_year_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
            } else {
                DateObject.TopBar.prev_year_btn.MoveStatus = MoveStatuss.Normal;
                DateObject.TopBar.prev_month_btn.MoveStatus = MoveStatuss.Normal;
                DateObject.TopBar.month_btn.MoveStatus = MoveStatuss.Normal;
                DateObject.TopBar.year_btn.MoveStatus = MoveStatuss.Normal;
                DateObject.TopBar.next_month_btn.MoveStatus = MoveStatuss.Normal;
                DateObject.TopBar.next_year_btn.MoveStatus = MoveStatuss.Normal;
            }
            #endregion

            #region 年面板鼠标进入离开（用于变色）
            if (DateDisplayType == DateDisplayTypes.Year || DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                #region
                if (DateObject.YearMain.Rect.Contains(e.Location)) {
                    for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                        if (DateObject.YearMain.itemArr[i].Rect.Contains(e.Location)) {
                            if (DateObject.YearMain.itemArr[i].DateItemType == DateItemTypes.Normal) {
                                DateObject.YearMain.itemArr[i].MoveStatus = MoveStatuss.Enter;
                                isenter = true;
                            }
                        } else {
                            DateObject.YearMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                        }
                    }
                }
                #endregion
                #region
                else {
                    for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                        DateObject.YearMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                    }
                }
                #endregion
            }
            #endregion
            #region 月面板鼠标进入离开（用于变色）
            else if (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                #region
                if (DateObject.MonthMain.Rect.Contains(e.Location)) {
                    for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                        if (DateObject.MonthMain.itemArr[i].Rect.Contains(e.Location)) {
                            if (DateObject.MonthMain.itemArr[i].DateItemType == DateItemTypes.Normal) {
                                DateObject.MonthMain.itemArr[i].MoveStatus = MoveStatuss.Enter;
                                isenter = true;
                            }
                        } else {
                            DateObject.MonthMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                        }
                    }
                }
                #endregion
                #region
                else {
                    for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                        DateObject.MonthMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                    }
                }
                #endregion
            }
            #endregion
            #region 日面板鼠标进入离开（用于变色）
            else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.Default) {
                #region
                if (DateObject.DayMain.Rect.Contains(e.Location)) {
                    for (int i = 0; i < DateObject.DayMain.itemArr.Length; i++) {
                        if (DateObject.DayMain.itemArr[i].Rect.Contains(e.Location)) {
                            if (DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Past || DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Normal || DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Future) {
                                DateObject.DayMain.itemArr[i].MoveStatus = MoveStatuss.Enter;
                                isenter = true;
                            }
                        } else {
                            DateObject.DayMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                        }
                    }
                }
                #endregion
                #region
                else {
                    for (int i = 0; i < DateObject.DayMain.itemArr.Length; i++) {
                        DateObject.DayMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                    }
                }
                #endregion
            }
            #endregion
            #region 时间面板鼠标
            else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                #region 时区域鼠标进入离开（用于滚轮）
                if (DateObject.TimeMain.HourArea.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.HourArea.MoveStatus = MoveStatuss.Enter;
                } else {
                    DateObject.TimeMain.HourArea.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 时区域滚动条鼠标进入离开（用于滚轮）
                if (DateObject.TimeMain.HourArea.verticalScroll.ScrollBack.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.HourArea.verticalScroll.ScrollBack.MoveStatus = MoveStatuss.Enter;
                } else {
                    DateObject.TimeMain.HourArea.verticalScroll.ScrollBack.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 分区域鼠标进入离开（用于滚轮）
                if (DateObject.TimeMain.MinuteArea.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.MinuteArea.MoveStatus = MoveStatuss.Enter;
                } else {
                    DateObject.TimeMain.MinuteArea.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 分区域滚动条鼠标进入离开（用于滚轮）
                if (DateObject.TimeMain.MinuteArea.verticalScroll.ScrollBack.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.MinuteArea.verticalScroll.ScrollBack.MoveStatus = MoveStatuss.Enter;
                } else {
                    DateObject.TimeMain.MinuteArea.verticalScroll.ScrollBack.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 秒区域鼠标进入离开（用于滚轮）
                if (DateObject.TimeMain.SecondArea.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.SecondArea.MoveStatus = MoveStatuss.Enter;
                } else {
                    DateObject.TimeMain.SecondArea.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 秒区域滚动条鼠标进入离开（用于滚轮）
                if (DateObject.TimeMain.SecondArea.verticalScroll.ScrollBack.Rect.Contains(e.Location)) {
                    DateObject.TimeMain.SecondArea.verticalScroll.ScrollBack.MoveStatus = MoveStatuss.Enter;
                } else {
                    DateObject.TimeMain.SecondArea.verticalScroll.ScrollBack.MoveStatus = MoveStatuss.Normal;
                }
                #endregion

                #region 滚动条滑块上下滚动
                if (DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.ismovedown) {
                    int offset = e.Location.Y - DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.movedownpoint.Y;
                    if (DateObject.TimeMain.HourArea.verticalScroll.IsResetScroll(offset)) {
                        DateObject.TimeMain.HourArea.verticalScroll.ScrollSlide.movedownpoint = e.Location;
                        isreset = true;
                    }
                } else if (DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.ismovedown) {
                    int offset = e.Location.Y - DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.movedownpoint.Y;
                    if (DateObject.TimeMain.MinuteArea.verticalScroll.IsResetScroll(offset)) {
                        DateObject.TimeMain.MinuteArea.verticalScroll.ScrollSlide.movedownpoint = e.Location;
                        isreset = true;
                    }
                } else if (DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.ismovedown) {
                    int offset = e.Location.Y - DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.movedownpoint.Y;
                    if (DateObject.TimeMain.SecondArea.verticalScroll.IsResetScroll(offset)) {
                        DateObject.TimeMain.SecondArea.verticalScroll.ScrollSlide.movedownpoint = e.Location;
                        isreset = true;
                    }
                }
                if (isreset) {
                    Invalidate();
                }
                #endregion
            }

            #endregion

            #region  底部工具栏鼠标进入离开（用于变色）
            if (DateObject.BottomBar.Rect.Contains(e.Location)) {
                #region 时钟按钮
                if (DateObject.BottomBar.bottombar_time_btn.Rect.Contains(e.Location)) {
                    DateObject.BottomBar.bottombar_time_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.BottomBar.bottombar_clear_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 清除按钮
                if (DateObject.BottomBar.bottombar_clear_btn.Rect.Contains(e.Location)) {
                    DateObject.BottomBar.bottombar_clear_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.BottomBar.bottombar_clear_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 现在按钮
                if (DateObject.BottomBar.bottombar_now_btn.Rect.Contains(e.Location) && DateObject.BottomBar.bottombar_now_btn.ItemStatus == BottomBarItemStatuss.Normal) {
                    DateObject.BottomBar.bottombar_now_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.BottomBar.bottombar_now_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
                #region 确认按钮
                if (DateObject.BottomBar.bottombar_confirm_btn.Rect.Contains(e.Location)) {
                    DateObject.BottomBar.bottombar_confirm_btn.MoveStatus = MoveStatuss.Enter;
                    isenter = true;
                } else {
                    DateObject.BottomBar.bottombar_confirm_btn.MoveStatus = MoveStatuss.Normal;
                }
                #endregion
            } else {
                DateObject.BottomBar.bottombar_time_btn.MoveStatus = MoveStatuss.Normal;
                DateObject.BottomBar.bottombar_clear_btn.MoveStatus = MoveStatuss.Normal;
                DateObject.BottomBar.bottombar_now_btn.MoveStatus = MoveStatuss.Normal;
                DateObject.BottomBar.bottombar_confirm_btn.MoveStatus = MoveStatuss.Normal;
            }
            #endregion

            Cursor = isenter ? Cursors.Hand : Cursors.Default;
            if (isreset || isenter) {
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e) {
            base.OnMouseWheel(e);

            if (DesignMode)
                return;

            if (DateReadOnly)
                return;

            #region 时区域、时区域滚动条滚动
            if (DateObject.TimeMain.HourArea.MoveStatus == MoveStatuss.Enter || DateObject.TimeMain.HourArea.verticalScroll.ScrollBack.MoveStatus == MoveStatuss.Enter) {
                int offset = e.Delta > 1 ? -1 : 1;
                if (DateObject.TimeMain.HourArea.verticalScroll.IsResetScroll(offset)) {
                    Invalidate();
                }
            }
            #endregion
            #region 分区域、分区域滚动条滚动
            else if (DateObject.TimeMain.MinuteArea.MoveStatus == MoveStatuss.Enter || DateObject.TimeMain.MinuteArea.verticalScroll.ScrollBack.MoveStatus == MoveStatuss.Enter) {
                int offset = e.Delta > 1 ? -1 : 1;
                if (DateObject.TimeMain.MinuteArea.verticalScroll.IsResetScroll(offset)) {
                    Invalidate();
                }
            }
            #endregion
            #region 秒区域、秒区域滚动条滚动
            else if (DateObject.TimeMain.SecondArea.MoveStatus == MoveStatuss.Enter || DateObject.TimeMain.SecondArea.verticalScroll.ScrollBack.MoveStatus == MoveStatuss.Enter) {
                int offset = e.Delta > 1 ? -1 : 1;
                if (DateObject.TimeMain.SecondArea.verticalScroll.IsResetScroll(offset)) {
                    Invalidate();
                }
            }
            #endregion
        }

        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);

            if (DesignMode)
                return;

            if (DateReadOnly)
                return;

            if (e.Button != MouseButtons.Left)
                return;

            #region 顶部工具栏
            if (DateObject.TopBar.Rect.Contains(e.Location) && DateDisplayStatus != DateDisplayStatuss.YearMonthDay_Time) {
                #region 上一年按钮
                if (DateObject.TopBar.prev_year_btn.ismovedown && DateObject.TopBar.prev_year_btn.Rect.Contains(e.Location)) {
                    OnTopBarPrevYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_year_btn.Text });
                    UpdateTopRectangleText();
                    UpdateYearMonthDayRectangleText();
                    Invalidate();
                }
                #endregion
                #region 上一月按钮
                else if (DateObject.TopBar.prev_month_btn.ismovedown && DateObject.TopBar.prev_month_btn.Rect.Contains(e.Location)) {
                    if (YearMonthDayOrTime) {
                        OnTopBarPrevMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_month_btn.Text });
                        UpdateTopRectangleText();
                        UpdateYearMonthDayRectangleText();
                        Invalidate();
                    }
                }
                #endregion
                #region 月按钮
                else if (DateObject.TopBar.month_btn.ismovedown && DateObject.TopBar.month_btn.Rect.Contains(e.Location) && YearMonthDayOrTime) {
                    if (YearMonthDayOrTime) {
                        OnTopBarMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.month_btn.Text });
                        UpdateTopRectangleText();
                        UpdateYearMonthDayRectangleText();
                        Invalidate();
                    }
                }
                #endregion
                #region 年按钮
                else if (DateObject.TopBar.year_btn.ismovedown && DateObject.TopBar.year_btn.Rect.Contains(e.Location) && (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime)) {
                    if (DateDisplayType == DateDisplayTypes.YearMonth || YearMonthDayOrTime) {
                        OnTopBarYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.year_btn.Text });
                        UpdateTopRectangleText();
                        UpdateYearMonthDayRectangleText();
                        Invalidate();
                    }
                }
                #endregion
                #region 下一月按钮
                else if (DateObject.TopBar.next_month_btn.ismovedown && DateObject.TopBar.next_month_btn.Rect.Contains(e.Location)) {
                    if (YearMonthDayOrTime) {
                        OnTopBarNextMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_month_btn.Text });
                        UpdateTopRectangleText();
                        UpdateYearMonthDayRectangleText();
                        Invalidate();
                    }
                }
                #endregion
                #region 下一年按钮
                else if (DateObject.TopBar.next_year_btn.ismovedown && DateObject.TopBar.next_year_btn.Rect.Contains(e.Location)) {
                    OnTopBarNextYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_year_btn.Text });
                    UpdateTopRectangleText();
                    UpdateYearMonthDayRectangleText();
                    Invalidate();
                }
                #endregion
            }
            #endregion

            #region 年选项单击
            else if (DateObject.YearMain.Rect.Contains(e.Location) && (DateDisplayType == DateDisplayTypes.Year || DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year)) {
                for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                    if (DateObject.YearMain.itemArr[i].ismovedown && DateObject.YearMain.itemArr[i].Rect.Contains(e.Location) && DateObject.YearMain.itemArr[i].DateItemType == DateItemTypes.Normal) {
                        OnYearMainItemClick(new YearMainItemEventArgs() { Item = DateObject.YearMain.itemArr[i] });
                        if (AutoConfirm && DateDisplayType == DateDisplayTypes.Year) {
                            OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                        }
                        UpdateTopRectangleText();
                        UpdateYearMonthDayRectangleText();
                        Invalidate();
                        break;
                    }
                }
            }
            #endregion
            #region 月选项单击
            else if (DateObject.MonthMain.Rect.Contains(e.Location) && DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.Default || YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                    if (DateObject.MonthMain.itemArr[i].ismovedown && DateObject.MonthMain.itemArr[i].Rect.Contains(e.Location) && DateObject.MonthMain.itemArr[i].DateItemType == DateItemTypes.Normal) {
                        OnMonthMainItemClick(new MonthMainItemEventArgs() { Item = DateObject.MonthMain.itemArr[i] });
                        if (AutoConfirm && DateDisplayType == DateDisplayTypes.YearMonth) {
                            OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                        }
                        UpdateTopRectangleText();
                        UpdateYearMonthDayRectangleText();
                        Invalidate();
                        break;
                    }
                }
            }
            #endregion
            #region 日选项单击
            else if (DateObject.DayMain.Rect.Contains(e.Location) && YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.Default) {
                for (int i = 0; i < DateObject.DayMain.itemArr.Length; i++) {
                    if (DateObject.DayMain.itemArr[i].ismovedown && DateObject.DayMain.itemArr[i].Rect.Contains(e.Location) && (DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Past || DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Normal || DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Future)) {
                        OnDayMainItemClick(new DayMainItemEventArgs() { Item = DateObject.DayMain.itemArr[i] });

                        if (DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Past) {
                            OnTopBarPrevMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_month_btn.Text });
                        } else if (DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Future) {
                            OnTopBarNextMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_month_btn.Text });
                        }
                        if (AutoConfirm) {
                            OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                        }
                        UpdateTopRectangleText();
                        UpdateYearMonthDayRectangleText();
                        Invalidate();
                        break;
                    }
                }
            }
            #endregion
            #region 时间面板
            else if (DateObject.TimeMain.Rect.Contains(e.Location) && YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                #region 时选项
                if (DateObject.TimeMain.HourArea.Rect.Contains(e.Location)) {
                    int y = GetDisplayY(DateObject.TimeMain.HourArea.verticalScroll);
                    for (int i = 0; i < DateObject.TimeMain.HourArea.itemArr.Length; i++) {
                        if (DateObject.TimeMain.HourArea.itemArr[i].ismovedown && DateObject.TimeMain.HourArea.itemArr[i].Rect.Contains(new Point(e.Location.X, e.Location.Y - y))) {
                            OnTimeMainHourClick(new TimeMainHourEventArgs() { Text = DateObject.TimeMain.HourArea.itemArr[i].Text, Value = DateObject.TimeMain.HourArea.itemArr[i].Value });
                            break;
                        }
                    }
                }
                #endregion
                #region 分选项
                else if (DateObject.TimeMain.MinuteArea.Rect.Contains(e.Location)) {
                    int y = GetDisplayY(DateObject.TimeMain.MinuteArea.verticalScroll);
                    for (int i = 0; i < DateObject.TimeMain.MinuteArea.itemArr.Length; i++) {
                        if (DateObject.TimeMain.MinuteArea.itemArr[i].ismovedown && DateObject.TimeMain.MinuteArea.itemArr[i].Rect.Contains(new Point(e.Location.X, e.Location.Y - y))) {
                            OnTimeMainMinuteClick(new TimeMainMinuteEventArgs() { Text = DateObject.TimeMain.MinuteArea.itemArr[i].Text, Value = DateObject.TimeMain.MinuteArea.itemArr[i].Value });
                            break;
                        }
                    }
                }
                #endregion
                #region 秒选项
                else if (DateObject.TimeMain.SecondArea.Rect.Contains(e.Location)) {
                    int y = GetDisplayY(DateObject.TimeMain.SecondArea.verticalScroll);
                    for (int i = 0; i < DateObject.TimeMain.SecondArea.itemArr.Length; i++) {
                        if (DateObject.TimeMain.SecondArea.itemArr[i].ismovedown && DateObject.TimeMain.SecondArea.itemArr[i].Rect.Contains(new Point(e.Location.X, e.Location.Y - y))) {
                            OnTimeMainSecondClick(new TimeMainSecondEventArgs() { Text = DateObject.TimeMain.SecondArea.itemArr[i].Text, Value = DateObject.TimeMain.SecondArea.itemArr[i].Value });
                            break;
                        }
                    }
                }
                #endregion
            }
            #endregion

            #region  底部工具栏
            else if (DateObject.BottomBar.Rect.Contains(e.Location)) {
                #region 时钟按钮
                if (DateObject.BottomBar.bottombar_time_btn.ismovedown && DateObject.BottomBar.bottombar_time_btn.Rect.Contains(e.Location)) {
                    OnBottomBarTimeClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_time_btn.Text });

                    Invalidate();
                }
                #endregion
                #region 清除按钮
                else if (DateObject.BottomBar.bottombar_clear_btn.ismovedown && DateObject.BottomBar.bottombar_clear_btn.Rect.Contains(e.Location)) {
                    OnBottomBarClearClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_clear_btn.Text });
                    if (AutoConfirm) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                }
                #endregion
                #region 现在按钮
                else if (DateObject.BottomBar.bottombar_now_btn.ismovedown && DateObject.BottomBar.bottombar_now_btn.Rect.Contains(e.Location) && DateObject.BottomBar.bottombar_now_btn.ItemStatus == BottomBarItemStatuss.Normal) {
                    OnBottomBarNowClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_now_btn.Text });
                    if (AutoConfirm) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                }
                #endregion
                #region 确认按钮
                else if (DateObject.BottomBar.bottombar_confirm_btn.ismovedown && DateObject.BottomBar.bottombar_confirm_btn.Rect.Contains(e.Location)) {
                    if (DateDisplayType == DateDisplayTypes.Year && DateObject.display_year != -1 ||
                        DateDisplayType == DateDisplayTypes.YearMonth && DateObject.display_year != -1 && DateObject.display_month != -1 ||
                        YearMonthDayOrTime && DateObject.display_year != -1 && DateObject.display_month != -1 && DateObject.display_day != -1) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                }
                #endregion
            }
            #endregion
        }

        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) {
            width = date_rect_width;
            height = topbar_rect_height + date_rect_height + bottombar_rect_height;
            base.SetBoundsCore(x, y, width, height, specified);
            InitializeRectangle();
        }

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing) {
            if (disposing) {
                if (SolidBrushManageObject != null)
                    SolidBrushManageObject.ReleaseSolidBrushs();
            }
            base.Dispose(disposing);
        }

        #endregion

        #region 虚方法

        #region 顶部工具栏
        /// <summary>
        /// 上一年
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTopBarPrevYearClick(TopBarIiemEventArgs e) {
            if (DateDisplayType == DateDisplayTypes.Year) {
                DateObject.year -= 12;
            } else if (DateDisplayType == DateDisplayTypes.YearMonth) {
                DateObject.year -= 1;
            } else if (YearMonthDayOrTime) {
                DateObject.year -= 1;
            }

            if (topBarPrevYearClick != null) {
                topBarPrevYearClick(this, e);
            }
        }
        /// <summary>
        /// 上一月
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTopBarPrevMonthClick(TopBarIiemEventArgs e) {
            if (YearMonthDayOrTime) {
                DateTime now = new DateTime(DateObject.year, DateObject.month, 1).AddMonths(-1);
                DateObject.year = now.Year;
                DateObject.month = now.Month;
            }

            if (topBarPrevMonthClick != null) {
                topBarPrevMonthClick(this, e);
            }
        }
        /// <summary>
        /// 显示月面板
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTopBarMonthClick(TopBarIiemEventArgs e) {
            if (YearMonthDayOrTime) {
                if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                    DateDisplayStatus = DateDisplayStatuss.Default;
                } else {
                    DateDisplayStatus = DateDisplayStatuss.YearMonthDay_Month;
                }
            }

            if (topBarMonthClick != null) {
                topBarMonthClick(this, e);
            }
        }
        /// <summary>
        /// 显示年面板
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTopBarYearClick(TopBarIiemEventArgs e) {
            if (DateDisplayType == DateDisplayTypes.YearMonth) {
                if (DateDisplayStatus == DateDisplayStatuss.YearMonth_Year) {
                    DateDisplayStatus = DateDisplayStatuss.Default;
                } else {
                    DateDisplayStatus = DateDisplayStatuss.YearMonth_Year;
                }
            } else if (YearMonthDayOrTime) {
                if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                    DateDisplayStatus = DateDisplayStatuss.Default;
                } else {
                    DateDisplayStatus = DateDisplayStatuss.YearMonthDay_Year;
                }
            }

            if (topBarYearClick != null) {
                topBarYearClick(this, e);
            }
        }
        /// <summary>
        /// 下一月
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTopBarNextMonthClick(TopBarIiemEventArgs e) {
            if (YearMonthDayOrTime) {
                DateTime now = new DateTime(DateObject.year, DateObject.month, 1).AddMonths(1);
                DateObject.year = now.Year;
                DateObject.month = now.Month;
            }

            if (topBarNextMonthClick != null) {
                topBarNextMonthClick(this, e);
            }
        }
        /// <summary>
        /// 下一年
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTopBarNextYearClick(TopBarIiemEventArgs e) {
            if (DateDisplayType == DateDisplayTypes.Year) {
                DateObject.year += 12;
            } else if (DateDisplayType == DateDisplayTypes.YearMonth) {
                DateObject.year += 1;
            } else if (YearMonthDayOrTime) {
                DateObject.year += 1;
            }

            if (topBarNextYearClick != null) {
                topBarNextYearClick(this, e);
            }
        }
        #endregion

        #region 日期面板
        /// <summary>
        /// 年面板年选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnYearMainItemClick(YearMainItemEventArgs e) {
            if (DateDisplayType == DateDisplayTypes.Year)//年功能年面板选中保存到display_year还没确定不保存到year
            {
                DateObject.display_year = e.Item.Value.Year;
                DateDisplayStatus = DateDisplayStatuss.Default;
            } else if (DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year)//年功能年面板选中保存到display_year、year
              {
                DateObject.year = e.Item.Value.Year;
                DateObject.display_year = e.Item.Value.Year;
                DateDisplayStatus = DateDisplayStatuss.Default;
            } else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year)//年功能年面板选中保存到display_year、year
              {
                DateObject.year = e.Item.Value.Year;
                DateObject.display_year = e.Item.Value.Year;
                DateObject.display_day = -1;
                DateDisplayStatus = DateDisplayStatuss.Default;
            }

            if (yearMainItemClick != null) {
                yearMainItemClick(this, e);
            }
        }
        /// <summary>
        /// 月面板月选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnMonthMainItemClick(MonthMainItemEventArgs e) {
            if (DateDisplayType == DateDisplayTypes.YearMonth) {
                if (DateObject.display_year == -1) {
                    DateObject.display_year = e.Item.Value.Year;
                }
                DateObject.display_month = e.Item.Value.Month;
                DateDisplayStatus = DateDisplayStatuss.Default;
            } else if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                if (DateObject.display_year == -1) {
                    DateObject.display_year = e.Item.Value.Year;
                }
                DateObject.month = e.Item.Value.Month;
                DateObject.display_month = e.Item.Value.Month;
                DateObject.day = -1;
                DateObject.display_day = -1;
                DateDisplayStatus = DateDisplayStatuss.Default;
            }

            if (monthMainItemClick != null) {
                monthMainItemClick(this, e);
            }
        }
        /// <summary>
        /// 日月面板日选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnDayMainItemClick(DayMainItemEventArgs e) {
            DateObject.display_year = e.Item.Value.Year;
            DateObject.display_month = e.Item.Value.Month;
            DateObject.display_day = e.Item.Value.Day;

            if (dayMainItemClick != null) {
                dayMainItemClick(this, e);
            }
        }
        /// <summary>
        /// 时间面板时选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTimeMainHourClick(TimeMainHourEventArgs e) {
            DateObject.display_hour = e.Value;
            Invalidate();

            if (timeMainHourClick != null) {
                timeMainHourClick(this, e);
            }
        }
        /// <summary>
        ///  时间面板分选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTimeMainMinuteClick(TimeMainMinuteEventArgs e) {
            DateObject.display_minute = e.Value;
            Invalidate();

            if (timeMainMinuteClick != null) {
                timeMainMinuteClick(this, e);
            }
        }
        /// <summary>
        ///  时间面板秒选项单击
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnTimeMainSecondClick(TimeMainSecondEventArgs e) {
            DateObject.display_second = e.Value;
            Invalidate();

            if (timeMainSecondClick != null) {
                timeMainSecondClick(this, e);
            }
        }
        #endregion

        #region 底部工具栏
        /// <summary>
        /// 时间
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnBottomBarTimeClick(BottomBarIiemEventArgs e) {
            if (YearMonthDayOrTime) {
                if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                    DateDisplayStatus = DateDisplayStatuss.Default;
                    DateObject.DayMain.activeIndex = 49;
                } else {
                    DateDisplayStatus = DateDisplayStatuss.YearMonthDay_Time;
                    DateObject.DayMain.activeIndex = 0;
                }
            }

            if (bottomBarTimeClick != null) {
                bottomBarTimeClick(this, e);
            }
        }
        /// <summary>
        /// 清除
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnBottomBarClearClick(BottomBarIiemEventArgs e) {
            DateTime now = DateTime.Now;
            DateObject.year = now.Year;
            DateObject.display_year = -1;
            DateObject.month = now.Month;
            DateObject.display_month = -1;
            DateObject.day = now.Day;
            DateObject.display_day = -1;
            DateObject.hour = 0;
            DateObject.display_hour = 0;
            DateObject.minute = 0;
            DateObject.display_minute = 0;
            DateObject.second = 0;
            DateObject.display_second = 0;
            dateValue = null;
            Invalidate();

            if (bottomBarClearClick != null) {
                bottomBarClearClick(this, e);
            }
        }
        /// <summary>
        /// 现在
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnBottomBarNowClick(BottomBarIiemEventArgs e) {
            DateTime now = DateTime.Now;

            if (DateDisplayType == DateDisplayTypes.Year) {
                DateObject.year = now.Year;
                DateObject.display_year = now.Year;
            }
            if (DateDisplayType == DateDisplayTypes.YearMonth) {
                DateObject.year = now.Year;
                DateObject.display_year = now.Year;
                DateObject.month = now.Month;
                DateObject.display_month = now.Month;
            }
            if (YearMonthDayOrTime) {
                DateObject.year = now.Year;
                DateObject.display_year = now.Year;
                DateObject.month = now.Month;
                DateObject.display_month = now.Month;
                DateObject.day = now.Day;
                DateObject.display_day = now.Day;

                if (DateDisplayType == DateDisplayTypes.YearMonthDayHour) {
                    DateObject.hour = now.Hour;
                    DateObject.display_hour = now.Hour;
                } else if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute) {
                    DateObject.hour = now.Hour;
                    DateObject.display_hour = now.Hour;
                    DateObject.minute = now.Minute;
                    DateObject.display_minute = now.Minute;
                } else if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                    DateObject.hour = now.Hour;
                    DateObject.display_hour = now.Hour;
                    DateObject.minute = now.Minute;
                    DateObject.display_minute = now.Minute;
                    DateObject.second = now.Second;
                    DateObject.display_second = now.Second;
                }
            }

            if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                DateDisplayStatus = DateDisplayStatuss.Default;
            }

            UpdateRectangleText();
            Invalidate();

            if (bottomBarNowClick != null) {
                bottomBarNowClick(this, e);
            }
        }
        /// <summary>
        /// 确认
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnBottomBarConfirmClick(BottomBarIiemEventArgs e) {
            if (DateDisplayType == DateDisplayTypes.Year) {
                DateObject.year = DateObject.display_year;
                DateValue = new DateTime(DateObject.year, 1, 1).Date;
            }
            if (DateDisplayType == DateDisplayTypes.YearMonth) {
                DateObject.year = DateObject.display_year;
                DateObject.month = DateObject.display_month;
                DateValue = new DateTime(DateObject.year, DateObject.month, 1).Date;
            }
            if (YearMonthDayOrTime) {
                DateObject.year = DateObject.display_year;
                DateObject.month = DateObject.display_month;
                DateObject.day = DateObject.display_day;
                if (DateDisplayType == DateDisplayTypes.YearMonthDay) {
                    DateValue = new DateTime(DateObject.year, DateObject.month, DateObject.day).Date;
                } else if (DateDisplayType == DateDisplayTypes.YearMonthDayHour) {
                    DateObject.hour = DateObject.display_hour;
                    DateValue = new DateTime(DateObject.year, DateObject.month, DateObject.day, DateObject.hour, 0, 0);
                } else if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute) {
                    DateObject.hour = DateObject.display_hour;
                    DateObject.minute = DateObject.display_minute;
                    DateValue = new DateTime(DateObject.year, DateObject.month, DateObject.day, DateObject.hour, DateObject.minute, 0);
                } else if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                    DateObject.hour = DateObject.display_hour;
                    DateObject.minute = DateObject.display_minute;
                    DateObject.second = DateObject.display_second;
                    DateValue = new DateTime(DateObject.year, DateObject.month, DateObject.day, DateObject.hour, DateObject.minute, DateObject.second);
                }
            }

            if (bottomBarConfirmClick != null) {
                bottomBarConfirmClick(this, e);
            }
        }
        #endregion

        /// <summary>
        /// 日期值更改
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnDateValueChanged(DateValueChangedEventArgs e) {
            if (dateValueChanged != null) {
                dateValueChanged(this, e);
            }
        }

        /// <summary>
        /// 显示功能类型更改
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnDateDisplayTypeChanged(DateDisplayTypeChangedEventArgs e) {
            if (dateDisplayTypeChanged != null) {
                dateDisplayTypeChanged(this, e);
            }
        }

        #endregion

        #region 公开方法

        /// <summary>
        /// 设置默认激活索引
        /// </summary>
        public void SetActive() {
            Select();
            Focus();
            activatedState = true;
            switch (DateDisplayType) {
                case DateDisplayTypes.Year: {
                        DateObject.YearMain.activeIndex = 0;
                        break;
                    }
                case DateDisplayTypes.YearMonth: {
                        if (DateDisplayStatus == DateDisplayStatuss.Default) {
                            DateObject.MonthMain.activeIndex = 0;
                        } else if (DateDisplayStatus == DateDisplayStatuss.YearMonth_Year) {
                            DateObject.YearMain.activeIndex = 0;
                        }

                        break;
                    }
                case DateDisplayTypes.YearMonthDay:
                case DateDisplayTypes.YearMonthDayHour:
                case DateDisplayTypes.YearMonthDayHourMinute:
                case DateDisplayTypes.YearMonthDayHourMinuteSecond: {
                        if (DateDisplayStatus == DateDisplayStatuss.Default) {
                            DateObject.DayMain.activeIndex = 7;
                        } else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                            DateObject.MonthMain.activeIndex = 0;
                        } else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                            DateObject.YearMain.activeIndex = 0;
                        }
                        break;
                    }
            }

            if (dateValue.HasValue) {
                DateObject.year = dateValue.Value.Year;
                DateObject.display_year = dateValue.Value.Year;
                DateObject.month = dateValue.Value.Month;
                DateObject.display_month = dateValue.Value.Month;
                DateObject.day = dateValue.Value.Day;
                DateObject.display_day = dateValue.Value.Day;
                DateObject.hour = dateValue.Value.Hour;
                DateObject.display_hour = dateValue.Value.Hour;
                DateObject.minute = dateValue.Value.Minute;
                DateObject.display_minute = dateValue.Value.Minute;
                DateObject.second = dateValue.Value.Second;
                DateObject.display_second = dateValue.Value.Second;
            } else {
                DateTime now = DateTime.Now;
                DateObject.year = now.Year;
                DateObject.display_year = -1;
                DateObject.month = now.Month;
                DateObject.display_month = -1;
                DateObject.day = now.Day;
                DateObject.display_day = -1;
                DateObject.hour = 0;
                DateObject.display_hour = 0;
                DateObject.minute = 0;
                DateObject.display_minute = 0;
                DateObject.second = 0;
                DateObject.display_second = 0;
            }
            UpdateRectangleText();
            DateDisplayStatus = DateDisplayStatuss.Default;
            Invalidate();
        }

        /// <summary>
        /// 清除已选择但没有确认的值
        /// </summary>
        public void ClearSelectDate() {
            DateObject.display_year = -1;
            DateObject.display_month = -1;
            DateObject.display_day = -1;
            DateObject.display_hour = 0;
            DateObject.display_minute = 0;
            DateObject.display_second = 0;
        }

        /// <summary>
        /// 获取日期格式
        /// </summary>
        /// <returns></returns>
        public string GetDateFormat() {
            string date_format = string.Empty;
            switch (DateDisplayType) {
                case DateDisplayTypes.Year: {
                        date_format = "yyyy";
                        break;
                    }
                case DateDisplayTypes.YearMonth: {
                        date_format = "yyyy-MM";
                        break;
                    }
                case DateDisplayTypes.YearMonthDay: {
                        date_format = "yyyy-MM-dd";
                        break;
                    }
                case DateDisplayTypes.YearMonthDayHour: {
                        date_format = "yyyy-MM-dd HH:mm:ss";
                        break;
                    }
                case DateDisplayTypes.YearMonthDayHourMinute: {
                        date_format = "yyyy-MM-dd HH:mm:ss";
                        break;
                    }
                case DateDisplayTypes.YearMonthDayHourMinuteSecond: {
                        date_format = "yyyy-MM-dd HH:mm:ss";
                        break;
                    }
            }

            return date_format;
        }

        /// <summary>
        /// 更新日期面板的日期但不刷新日期面板界面（触发DateValueChanged事件）
        /// </summary>
        /// <param name="date"></param>
        public void UpdateDateValueNotInvalidate(DateTime? date) {
            if (dateValue == date)
                return;

            if (date.HasValue && MinMaxInput) {
                if (date.Value.Date < MinValue)
                    date = MinValue;
                if (date.Value.Date > MaxValue)
                    date = MaxValue;
            }

            if (dateValue == date)
                return;

            DateValueChangedEventArgs arg = new DateValueChangedEventArgs() { OldDateValue = dateValue, NewDateValue = date };
            dateValue = date;

            OnDateValueChanged(arg);
        }

        /// <summary>
        /// 初始化日期面板的日期但不刷新日期面板界面
        /// </summary>
        /// <param name="date"></param>
        public void InitializeDatePickerDateValue(DateTime? date) {
            if (dateValue == date)
                return;

            dateValue = date;
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 初始化控件布局
        /// </summary>
        private void InitializeRectangle() {
            DateObject.TopBar.Rect = new Rectangle(ClientRectangle.X, ClientRectangle.Y, date_rect_width, topbar_rect_height);
            DateObject.YearMain.Rect = new Rectangle(ClientRectangle.X, ClientRectangle.Y + topbar_rect_height, date_rect_width, date_rect_height);
            DateObject.MonthMain.Rect = DateObject.YearMain.Rect;
            DateObject.DayMain.Rect = DateObject.YearMain.Rect;
            DateObject.TimeMain.TopBarRect = new Rectangle(ClientRectangle.X, ClientRectangle.Y, ClientRectangle.Width, time_topbar_rect_height);
            DateObject.TimeMain.Rect = new Rectangle(ClientRectangle.X, ClientRectangle.Y + time_topbar_rect_height, date_rect_width, ClientRectangle.Height - time_topbar_rect_height - bottombar_rect_height);
            DateObject.BottomBar.Rect = new Rectangle(ClientRectangle.X, ClientRectangle.Bottom - bottombar_rect_height, ClientRectangle.Width, bottombar_rect_height);

            #region 顶部工具栏
            int topbar_btn_rectf_width = 24;
            float topbar_avg_w = topbar_btn_rectf_width / 3f;
            float topbar_avg_h = DateObject.TopBar.Rect.Height / 6f;

            #region 上一年
            DateObject.TopBar.prev_year_btn.Rect = new Rectangle(DateObject.TopBar.Rect.X, DateObject.TopBar.Rect.Y, topbar_btn_rectf_width, DateObject.TopBar.Rect.Height);
            DateObject.TopBar.prev_year_btn.LineLeftPointArr = new Point[3];
            DateObject.TopBar.prev_year_btn.LineLeftPointArr[0] = new Point((int)(DateObject.TopBar.prev_year_btn.Rect.X + topbar_avg_w * 2 - 3), (int)(DateObject.TopBar.prev_year_btn.Rect.Y + topbar_avg_h * 2));
            DateObject.TopBar.prev_year_btn.LineLeftPointArr[1] = new Point((int)(DateObject.TopBar.prev_year_btn.Rect.X + topbar_avg_w), (int)(DateObject.TopBar.prev_year_btn.Rect.Y + topbar_avg_h * 3));
            DateObject.TopBar.prev_year_btn.LineLeftPointArr[2] = new Point((int)(DateObject.TopBar.prev_year_btn.Rect.X + topbar_avg_w * 2 - 3), (int)(DateObject.TopBar.prev_year_btn.Rect.Y + topbar_avg_h * 4));

            DateObject.TopBar.prev_year_btn.LineRightPointArr = new Point[3];
            DateObject.TopBar.prev_year_btn.LineRightPointArr[0] = new Point((int)(DateObject.TopBar.prev_year_btn.Rect.X + topbar_avg_w * 2), (int)(DateObject.TopBar.prev_year_btn.Rect.Y + topbar_avg_h * 2));
            DateObject.TopBar.prev_year_btn.LineRightPointArr[1] = new Point((int)(DateObject.TopBar.prev_year_btn.Rect.X + topbar_avg_w + 3), (int)(DateObject.TopBar.prev_year_btn.Rect.Y + topbar_avg_h * 3));
            DateObject.TopBar.prev_year_btn.LineRightPointArr[2] = new Point((int)(DateObject.TopBar.prev_year_btn.Rect.X + topbar_avg_w * 2), (int)(DateObject.TopBar.prev_year_btn.Rect.Y + topbar_avg_h * 4));
            #endregion
            #region 上一月
            DateObject.TopBar.prev_month_btn.Rect = new Rectangle(DateObject.TopBar.Rect.X + topbar_btn_rectf_width, DateObject.TopBar.Rect.Y, topbar_btn_rectf_width, DateObject.TopBar.Rect.Height);

            DateObject.TopBar.prev_month_btn.LineLeftPointArr = new Point[3];
            DateObject.TopBar.prev_month_btn.LineLeftPointArr[0] = new Point((int)(DateObject.TopBar.prev_month_btn.Rect.X + topbar_avg_w * 2 - 3), (int)(DateObject.TopBar.prev_month_btn.Rect.Y + topbar_avg_h * 2));
            DateObject.TopBar.prev_month_btn.LineLeftPointArr[1] = new Point((int)(DateObject.TopBar.prev_month_btn.Rect.X + topbar_avg_w), (int)(DateObject.TopBar.prev_month_btn.Rect.Y + topbar_avg_h * 3));
            DateObject.TopBar.prev_month_btn.LineLeftPointArr[2] = new Point((int)(DateObject.TopBar.prev_month_btn.Rect.X + topbar_avg_w * 2 - 3), (int)(DateObject.TopBar.prev_month_btn.Rect.Y + topbar_avg_h * 4));
            #endregion
            DateObject.TopBar.yearscope_btn.Rect = new Rectangle(DateObject.TopBar.Rect.X + (DateObject.TopBar.Rect.Width - 120) / 2, DateObject.TopBar.Rect.Y, 120, DateObject.TopBar.Rect.Height);
            DateObject.TopBar.monthyear_btn.Rect = new Rectangle(DateObject.TopBar.Rect.X + (DateObject.TopBar.Rect.Width - 60) / 2, DateObject.TopBar.Rect.Y, 60, DateObject.TopBar.Rect.Height);
            DateObject.TopBar.month_btn.Rect = new Rectangle(DateObject.TopBar.Rect.X + (DateObject.TopBar.Rect.Width - (37 + 60)) / 2, DateObject.TopBar.Rect.Y, 37, DateObject.TopBar.Rect.Height);
            DateObject.TopBar.year_btn.Rect = new Rectangle(DateObject.TopBar.Rect.X + (DateObject.TopBar.Rect.Width - (37 + 60)) / 2 + 37, DateObject.TopBar.Rect.Y, 60, DateObject.TopBar.Rect.Height);
            #region 下一月
            DateObject.TopBar.next_month_btn.Rect = new Rectangle(DateObject.TopBar.Rect.Right - topbar_btn_rectf_width - topbar_btn_rectf_width, DateObject.TopBar.Rect.Y, topbar_btn_rectf_width, DateObject.TopBar.Rect.Height);

            DateObject.TopBar.next_month_btn.LineRightPointArr = new Point[3];
            DateObject.TopBar.next_month_btn.LineRightPointArr[0] = new Point((int)(DateObject.TopBar.next_month_btn.Rect.Right - topbar_avg_w * 2 + 3), (int)(DateObject.TopBar.next_month_btn.Rect.Y + topbar_avg_h * 2));
            DateObject.TopBar.next_month_btn.LineRightPointArr[1] = new Point((int)(DateObject.TopBar.next_month_btn.Rect.Right - topbar_avg_w), (int)(DateObject.TopBar.next_month_btn.Rect.Y + topbar_avg_h * 3));
            DateObject.TopBar.next_month_btn.LineRightPointArr[2] = new Point((int)(DateObject.TopBar.next_month_btn.Rect.Right - topbar_avg_w * 2 + 3), (int)(DateObject.TopBar.next_month_btn.Rect.Y + topbar_avg_h * 4));
            #endregion
            #region 下一年
            DateObject.TopBar.next_year_btn.Rect = new Rectangle(DateObject.TopBar.Rect.Right - topbar_btn_rectf_width, DateObject.TopBar.Rect.Y, topbar_btn_rectf_width, DateObject.TopBar.Rect.Height);

            DateObject.TopBar.next_year_btn.LineLeftPointArr = new Point[3];
            DateObject.TopBar.next_year_btn.LineLeftPointArr[0] = new Point((int)(DateObject.TopBar.next_year_btn.Rect.Right - topbar_avg_w * 2 + 3), (int)(DateObject.TopBar.next_year_btn.Rect.Y + topbar_avg_h * 2));
            DateObject.TopBar.next_year_btn.LineLeftPointArr[1] = new Point((int)(DateObject.TopBar.next_year_btn.Rect.Right - topbar_avg_w), (int)(DateObject.TopBar.next_year_btn.Rect.Y + topbar_avg_h * 3));
            DateObject.TopBar.next_year_btn.LineLeftPointArr[2] = new Point((int)(DateObject.TopBar.next_year_btn.Rect.Right - topbar_avg_w * 2 + 3), (int)(DateObject.TopBar.next_year_btn.Rect.Y + topbar_avg_h * 4));

            DateObject.TopBar.next_year_btn.LineRightPointArr = new Point[3];
            DateObject.TopBar.next_year_btn.LineRightPointArr[0] = new Point((int)(DateObject.TopBar.next_year_btn.Rect.Right - topbar_avg_w * 2), (int)(DateObject.TopBar.next_year_btn.Rect.Y + topbar_avg_h * 2));
            DateObject.TopBar.next_year_btn.LineRightPointArr[1] = new Point((int)(DateObject.TopBar.next_year_btn.Rect.Right - topbar_avg_w - 3), (int)(DateObject.TopBar.next_year_btn.Rect.Y + topbar_avg_h * 3));
            DateObject.TopBar.next_year_btn.LineRightPointArr[2] = new Point((int)(DateObject.TopBar.next_year_btn.Rect.Right - topbar_avg_w * 2), (int)(DateObject.TopBar.next_year_btn.Rect.Y + topbar_avg_h * 4));
            #endregion
            #endregion
            #region 年面板
            int year_col = 3;
            int year_row = 4;
            float year_space_width = (date_rect_width - year_rectf_item_width * year_col) / (float)(year_col + 1);
            float year_space_height = (date_rect_height - year_rectf_item_height * year_row) / (float)(year_row + 1);
            for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                float x = DateObject.YearMain.Rect.X + year_space_width + i % year_col * (year_rectf_item_width + year_space_width);
                float y = DateObject.YearMain.Rect.Y + year_space_height + i / year_col * (year_rectf_item_height + year_space_height);
                DateObject.YearMain.itemArr[i].Rect = new Rectangle((int)x, (int)y, year_rectf_item_width, year_rectf_item_height);
            }
            #endregion
            #region 月面板
            int month_col = 3;
            int month_row = 4;
            float month_space_width = (date_rect_width - month_rectf_item_width * month_col) / (float)(month_col + 1);
            float month_space_height = (date_rect_height - month_rectf_item_height * month_row) / (float)(month_row + 1);
            for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                float x = DateObject.MonthMain.Rect.X + month_space_width + i % month_col * (month_rectf_item_width + month_space_width);
                float y = DateObject.MonthMain.Rect.Y + month_space_height + i / month_col * (month_rectf_item_height + month_space_height);
                DateObject.MonthMain.itemArr[i].Rect = new Rectangle((int)x, (int)y, month_rectf_item_width, month_rectf_item_height);
            }
            #endregion
            #region 日面板
            int days = DateTime.DaysInMonth(DateObject.year, DateObject.month);//指定月份的总天数
            DateTime first_day = new DateTime(DateObject.year, DateObject.month, 1);//指定年月的第一天
            int week_day = (int)first_day.DayOfWeek;//指定日期为星期几
            if (week_day == 0)
                week_day = 7;

            int day_col = 7;
            int day_row = 7;

            float day_space_width = 1;
            float day_space_height = 1;
            float day_space_left = (date_rect_width - day_rectf_item_width * day_col - day_space_width * (day_col - 1)) / 2f;
            float day_space_top = (date_rect_height - day_rectf_item_height * day_row - day_space_height * (day_row - 1)) / 2f;

            for (int i = 0; i < DateObject.DayMain.itemArr.Length; i++) {
                float x = DateObject.DayMain.Rect.X + day_space_left + i % day_col * (day_rectf_item_width + day_space_width);
                float y = DateObject.DayMain.Rect.Y + day_space_top + i / day_col * (day_rectf_item_height + day_space_height);
                DateObject.DayMain.itemArr[i].Rect = new Rectangle((int)x, (int)y, day_rectf_item_width, day_rectf_item_height);

                if (i < day_col)//绘制标题
                {
                    DateObject.DayMain.itemArr[i].DateItemType = DateItemTypes.Title;
                    DateObject.DayMain.itemArr[i].Value = DateTime.MinValue;
                    DateObject.DayMain.itemArr[i].Text = days_titles[i];
                } else if (i - 7 < week_day)//绘制指定月份上一个月的日期
                  {
                    int day = -(week_day - (i - 7));
                    DateObject.DayMain.itemArr[i].DateItemType = DateItemTypes.Past;
                    DateObject.DayMain.itemArr[i].Value = first_day.AddDays(day);
                    DateObject.DayMain.itemArr[i].Text = DateObject.DayMain.itemArr[i].Value.Day.ToString();
                } else if (i - 7 - week_day < days)//绘制指定月份的日期
                  {
                    int day = i - 7 - week_day;
                    DateObject.DayMain.itemArr[i].DateItemType = DateItemTypes.Normal;
                    DateObject.DayMain.itemArr[i].Value = first_day.AddDays(day);
                    DateObject.DayMain.itemArr[i].Text = DateObject.DayMain.itemArr[i].Value.Day.ToString();
                } else//绘制指定月份下一个月的日期
                  {
                    int day = i - 7 - week_day;
                    DateObject.DayMain.itemArr[i].DateItemType = DateItemTypes.Future;
                    DateObject.DayMain.itemArr[i].Value = first_day.AddDays(day);
                    DateObject.DayMain.itemArr[i].Text = DateObject.DayMain.itemArr[i].Value.Day.ToString();
                }
            }

            #endregion
            #region 时间面板
            InitializeTimeRectangle();
            #endregion
            #region 底部工具栏
            int bottombar_btn_rectf_width = 35;
            int bottombar_btn_rectf_height = 28;
            int bottombar_space_width = 2;
            int bottombar_space_right = 5;
            int bottombar_time_width = 26;
            int bottombar_btn_y = DateObject.BottomBar.Rect.Y + (DateObject.BottomBar.Rect.Height - bottombar_btn_rectf_height) / 2;

            int bottombar_tip_border_width = 5;
            DateObject.BottomBar.bottombar_minmaxborder_lab.LinePointArr = new Point[4];
            DateObject.BottomBar.bottombar_minmaxborder_lab.LinePointArr[0] = new Point(DateObject.BottomBar.Rect.X + 5 + bottombar_tip_border_width, DateObject.BottomBar.Rect.Y + 10);
            DateObject.BottomBar.bottombar_minmaxborder_lab.LinePointArr[1] = new Point(DateObject.BottomBar.Rect.X + 5, DateObject.BottomBar.Rect.Y + 10);
            DateObject.BottomBar.bottombar_minmaxborder_lab.LinePointArr[2] = new Point(DateObject.BottomBar.Rect.X + 5, DateObject.BottomBar.Rect.Bottom - 10);
            DateObject.BottomBar.bottombar_minmaxborder_lab.LinePointArr[3] = new Point(DateObject.BottomBar.Rect.X + 5 + bottombar_tip_border_width, DateObject.BottomBar.Rect.Bottom - 10);

            DateObject.BottomBar.bottombar_mindate_lab.Rect = new Rectangle(DateObject.BottomBar.Rect.X + 5 + bottombar_tip_border_width, DateObject.BottomBar.Rect.Y + 2, 0, 0);
            DateObject.BottomBar.bottombar_maxdate_lab.Rect = new Rectangle(DateObject.BottomBar.Rect.X + 5 + bottombar_tip_border_width, DateObject.BottomBar.Rect.Bottom - 18, 0, 0);

            DateObject.BottomBar.bottombar_confirm_btn.Rect = new Rectangle(DateObject.BottomBar.Rect.Right - bottombar_space_right - bottombar_btn_rectf_width, bottombar_btn_y, bottombar_btn_rectf_width, bottombar_btn_rectf_height);
            DateObject.BottomBar.bottombar_now_btn.Rect = new Rectangle(DateObject.BottomBar.bottombar_confirm_btn.Rect.X - bottombar_space_width - bottombar_btn_rectf_width, bottombar_btn_y, bottombar_btn_rectf_width, bottombar_btn_rectf_height);
            DateObject.BottomBar.bottombar_clear_btn.Rect = new Rectangle(DateObject.BottomBar.bottombar_now_btn.Rect.X - bottombar_space_width - bottombar_btn_rectf_width, bottombar_btn_y, bottombar_btn_rectf_width, bottombar_btn_rectf_height);
            DateObject.BottomBar.bottombar_time_btn.Rect = new Rectangle(DateObject.BottomBar.bottombar_clear_btn.Rect.X - bottombar_space_width - bottombar_time_width, bottombar_btn_y + (bottombar_btn_rectf_height - bottombar_time_width) / 2, bottombar_time_width, bottombar_time_width);

            #endregion


        }

        /// <summary>
        /// 初始化时间布局
        /// </summary>
        private void InitializeTimeRectangle() {

            #region 选项信息
            int item_w = 0;
            int item_y = DateObject.TimeMain.Rect.Y;
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHour) {
                item_w = DateObject.TimeMain.Rect.Width - timeScrollThickness;
            } else if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute) {
                item_w = (int)(((float)DateObject.TimeMain.Rect.Width - timeScrollThickness * 2) / 2f);
            } else if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                item_w = (int)(((float)DateObject.TimeMain.Rect.Width - timeScrollThickness * 3) / 3f);
            }
            #endregion

            #region 时分秒区域
            DateObject.TimeMain.HourArea.Rect = new RectangleF(DateObject.TimeMain.Rect.X, DateObject.TimeMain.Rect.Y, item_w, DateObject.TimeMain.Rect.Height);
            DateObject.TimeMain.MinuteArea.Rect = new RectangleF(DateObject.TimeMain.Rect.X + item_w + timeScrollThickness, DateObject.TimeMain.Rect.Y, item_w, DateObject.TimeMain.Rect.Height);
            DateObject.TimeMain.SecondArea.Rect = new RectangleF(DateObject.TimeMain.Rect.X + item_w * 2f + timeScrollThickness * 2, DateObject.TimeMain.Rect.Y, item_w, DateObject.TimeMain.Rect.Height);
            #endregion

            #region 时分秒选项
            for (int i = 0; i < DateObject.TimeMain.HourArea.itemArr.Length; i++) {
                DateObject.TimeMain.HourArea.itemArr[i].Rect = new Rectangle((int)DateObject.TimeMain.HourArea.Rect.X, item_y, item_w, time_item_height);
                item_y += time_item_height;
            }
            item_y = DateObject.TimeMain.Rect.Y;
            for (int i = 0; i < DateObject.TimeMain.MinuteArea.itemArr.Length; i++) {
                DateObject.TimeMain.MinuteArea.itemArr[i].Rect = new Rectangle((int)DateObject.TimeMain.MinuteArea.Rect.X, item_y, item_w, time_item_height);
                item_y += time_item_height;
            }
            item_y = DateObject.TimeMain.Rect.Y;
            for (int i = 0; i < DateObject.TimeMain.SecondArea.itemArr.Length; i++) {
                DateObject.TimeMain.SecondArea.itemArr[i].Rect = new Rectangle((int)DateObject.TimeMain.SecondArea.Rect.X, item_y, item_w, time_item_height);
                item_y += time_item_height;
            }
            #endregion

            #region 时分秒滚动条
            InitializeTimeScrollRectangle(DateObject.TimeMain.HourArea.verticalScroll, DateObject.TimeMain.HourArea.Rect, DateObject.TimeMain.HourArea.itemArr.Length, time_item_height);
            InitializeTimeScrollRectangle(DateObject.TimeMain.MinuteArea.verticalScroll, DateObject.TimeMain.MinuteArea.Rect, DateObject.TimeMain.MinuteArea.itemArr.Length, time_item_height);
            InitializeTimeScrollRectangle(DateObject.TimeMain.SecondArea.verticalScroll, DateObject.TimeMain.SecondArea.Rect, DateObject.TimeMain.SecondArea.itemArr.Length, time_item_height);
            #endregion
        }

        /// <summary>
        /// 初始化时间滚动条布局
        /// </summary>
        /// <param name="scroll_obj"></param>
        /// <param name="display_rect"></param>
        /// <param name="item_count"></param>
        /// <param name="item_height"></param>
        private void InitializeTimeScrollRectangle(VerticalScroll scroll_obj, RectangleF display_rect, int item_count, int item_height) {
            scroll_obj.DisplayRect = new RectangleF(display_rect.X, display_rect.Y, display_rect.Width, display_rect.Height);
            scroll_obj.ContentRect = new RectangleF(display_rect.X, display_rect.Y, display_rect.Width, item_count * item_height);

            scroll_obj.ScrollBack.Rect = new RectangleF(display_rect.Right, display_rect.Y, timeScrollThickness, display_rect.Height);
            float slide_h = scroll_obj.DisplayRect.Height * scroll_obj.ScrollBack.Rect.Height / scroll_obj.ContentRect.Height;
            if (scroll_obj.ContentRect.Height <= scroll_obj.DisplayRect.Height) {
                slide_h = scroll_obj.ScrollBack.Rect.Height;
            }
            scroll_obj.ScrollSlide.Rect = new RectangleF(scroll_obj.ScrollBack.Rect.X, scroll_obj.ScrollBack.Rect.Y, timeScrollThickness, slide_h);
        }

        /// <summary>
        /// 把时间值加载到控件上
        /// </summary>
        /// <param name="date"></param>
        private void LoadDateForControl(DateTime? date) {
            if (date.HasValue) {
                DateObject.year = date.Value.Year;
                DateObject.display_year = date.Value.Year;
                DateObject.month = date.Value.Month;
                DateObject.display_month = date.Value.Month;
                DateObject.day = date.Value.Day;
                DateObject.display_day = date.Value.Day;
            } else {
                DateTime now = DateTime.Now;
                if (MinMaxInput) {
                    if (now.Date < MinValue)
                        now = MinValue;
                    if (now.Date > MaxValue)
                        now = MaxValue;
                }

                DateObject.year = now.Year;
                DateObject.display_year = -1;
                DateObject.month = now.Month;
                DateObject.display_month = -1;
                DateObject.day = now.Day;
                DateObject.display_day = -1;
            }
        }

        /// <summary>
        /// 更新顶部画面信息
        /// </summary>
        private void UpdateTopRectangleText() {
            int start_year = GetStartYaer(DateObject.year);
            #region 顶部工具栏
            DateObject.TopBar.yearscope_btn.Text = string.Format("{0}年~{1}年", start_year.ToString().PadLeft(4, '0'), (start_year + 11).ToString().PadLeft(4, '0'));
            DateObject.TopBar.monthyear_btn.Text = DateObject.year + "年";
            DateObject.TopBar.month_btn.Text = string.Format("{0}月", DateObject.month.ToString().PadLeft(2, '0'));

            DateObject.TopBar.year_btn.Text = string.Format("{0}年", DateObject.year.ToString().PadLeft(4, '0'));
            #endregion
        }

        /// <summary>
        /// 更新年月日画面信息
        /// </summary>
        private void UpdateYearMonthDayRectangleText() {
            int start_year = GetStartYaer(DateObject.year);
            #region 年面板
            if (DateDisplayType == DateDisplayTypes.Year ||
                DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.YearMonth_Year ||
               YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                    DateTime now = new DateTime(start_year + i, 1, 1).Date;
                    DateObject.YearMain.itemArr[i].Value = now;
                    DateObject.YearMain.itemArr[i].Text = string.Format("{0}年", now.ToString("yyyy"));
                    DateObject.YearMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                    DateObject.YearMain.itemArr[i].DateItemType = now.Year < MinValue.Year || now.Year > MaxValue.Year ? DateItemTypes.Disabled : DateItemTypes.Normal;
                }
            }
            #endregion
            #region 月面板
            if (DateDisplayType == DateDisplayTypes.YearMonth && DateDisplayStatus == DateDisplayStatuss.Default ||
            YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                DateTime month_min = new DateTime(MinValue.Year, MinValue.Month, 1).Date;
                DateTime month_max = new DateTime(MaxValue.Year, MaxValue.Month, 1).Date;
                for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                    DateTime now = new DateTime(DateObject.year, i + 1, 1).Date;
                    DateObject.MonthMain.itemArr[i].Value = now;
                    DateObject.MonthMain.itemArr[i].Text = string.Format("{0}月", now.ToString("MM"));
                    DateObject.MonthMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                    DateObject.MonthMain.itemArr[i].DateItemType = now < month_min || now > month_max ? DateItemTypes.Disabled : DateItemTypes.Normal;
                }
            }
            #endregion
            #region 日面板
            if (YearMonthDayOrTime && DateDisplayStatus == DateDisplayStatuss.Default) {
                int days = DateTime.DaysInMonth(DateObject.year, DateObject.month);//指定月份的总天数
                DateTime first_day = new DateTime(DateObject.year, DateObject.month, 1).Date;//指定年月的第一天
                int week_day = (int)first_day.DayOfWeek;//指定日期为星期几
                if (week_day == 0)
                    week_day = 7;

                DateTime year_min = MinValue.Date;
                DateTime year_max = MaxValue.Date;
                for (int i = 0; i < DateObject.DayMain.itemArr.Length; i++) {
                    if (i < 7)//绘制标题
                    {
                        DateObject.DayMain.itemArr[i].Value = DateTime.MinValue.Date;
                        DateObject.DayMain.itemArr[i].Text = days_titles[i];
                        DateObject.DayMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                        DateObject.DayMain.itemArr[i].DateItemType = DateItemTypes.Title;
                    } else if (i - 7 < week_day)//绘制指定月份上一个月的日期
                      {
                        int day = -(week_day - (i - 7));
                        DateTime now = first_day.AddDays(day);
                        DateObject.DayMain.itemArr[i].Value = now;
                        DateObject.DayMain.itemArr[i].Text = now.Day.ToString();
                        DateObject.DayMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                        DateObject.DayMain.itemArr[i].DateItemType = now < year_min || now > year_max ? DateItemTypes.Disabled : DateItemTypes.Past;
                    } else if (i - 7 - week_day < days)//绘制指定月份的日期
                      {
                        int day = i - 7 - week_day;
                        DateTime now = first_day.AddDays(day).Date;
                        DateObject.DayMain.itemArr[i].Value = now;
                        DateObject.DayMain.itemArr[i].Text = now.Day.ToString();
                        DateObject.DayMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                        DateObject.DayMain.itemArr[i].DateItemType = now < year_min || now > year_max ? DateItemTypes.Disabled : DateItemTypes.Normal;
                    } else//绘制指定月份下一个月的日期
                      {
                        int day = i - 7 - week_day;
                        DateTime now = first_day.AddDays(day).Date;
                        DateObject.DayMain.itemArr[i].Value = now;
                        DateObject.DayMain.itemArr[i].Text = now.Day.ToString();
                        DateObject.DayMain.itemArr[i].MoveStatus = MoveStatuss.Normal;
                        DateObject.DayMain.itemArr[i].DateItemType = now < year_min || now > year_max ? DateItemTypes.Disabled : DateItemTypes.Future;
                    }
                }
            }
            #endregion
        }

        /// <summary>
        /// 更新底部画面信息
        /// </summary>
        private void UpdateBottomRectangleText() {
            #region 底部工具栏
            string strformat = "";
            if (DateDisplayType == DateDisplayTypes.Year)
                strformat = "yyyy";
            else if (DateDisplayType == DateDisplayTypes.YearMonth)
                strformat = "yyyy-MM";
            else if (YearMonthDayOrTime)
                strformat = "yyyy-MM-dd";

            DateObject.BottomBar.bottombar_mindate_lab.Text = MinValue.ToString(strformat);
            DateObject.BottomBar.bottombar_maxdate_lab.Text = MaxValue.ToString(strformat);

            DateObject.BottomBar.bottombar_confirm_btn.MoveStatus = MoveStatuss.Normal;
            DateObject.BottomBar.bottombar_confirm_btn.ItemStatus = dateReadOnly ? BottomBarItemStatuss.Disabled : BottomBarItemStatuss.Normal;

            DateObject.BottomBar.bottombar_now_btn.MoveStatus = MoveStatuss.Normal;
            DateObject.BottomBar.bottombar_now_btn.ItemStatus = dateReadOnly || DateTime.Now.Date < MinValue || DateTime.Now.Date > MaxValue ? BottomBarItemStatuss.Disabled : BottomBarItemStatuss.Normal;

            DateObject.BottomBar.bottombar_clear_btn.MoveStatus = MoveStatuss.Normal;
            DateObject.BottomBar.bottombar_clear_btn.ItemStatus = dateReadOnly ? BottomBarItemStatuss.Disabled : BottomBarItemStatuss.Normal;
            #endregion
        }

        /// <summary>
        /// 更新所有画面信息
        /// </summary>
        private void UpdateRectangleText() {
            #region 顶部工具栏
            UpdateTopRectangleText();
            #endregion
            #region 年月日面板
            UpdateYearMonthDayRectangleText();
            #endregion
            #region 底部工具栏
            UpdateBottomRectangleText();
            #endregion
        }

        /// <summary>
        /// 获取指定年份的年面板第一个开始的年份(以2010年为第一格)
        /// </summary>
        /// <param name="year">指定年份</param>
        /// <returns></returns>
        private int GetStartYaer(int year) {
            if (year > 2010) {
                return 2010 + (year - 2010) / 12 * 12;
            }
            if (year < 2010) {
                int remainder = (2010 - year) % 12 == 0 ? 0 : 1;
                return 2010 - ((2010 - year) / 12 + remainder) * 12;
            }
            return year;
        }

        /// <summary>
        /// 获取时间选项列表Rect的开始Y坐标
        /// </summary>
        /// <param name="scroll_obj"></param>
        /// <returns></returns>
        private int GetDisplayY(VerticalScroll scroll_obj) {
            float y = 0;
            if (scroll_obj.ScrollBack.Rect.Height > scroll_obj.ScrollSlide.Rect.Height) {
                y = -(scroll_obj.ScrollSlide.Rect.Y - scroll_obj.ScrollBack.Rect.Y) / (scroll_obj.ScrollBack.Rect.Height - scroll_obj.ScrollSlide.Rect.Height) * (scroll_obj.ContentRect.Height - scroll_obj.DisplayRect.Height);
            }
            return (int)y;
        }

        #region 绘制

        /// <summary>
        /// 绘制顶部工具栏
        /// </summary>
        /// <param name="g"></param>
        private void DrawTopBar(Graphics g) {
            if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time)
                return;

            //背景
            g.FillRectangle(SolidBrushManageObject.topbarback_sb, DateObject.TopBar.Rect);

            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            #region 上一年
            if (DateObject.TopBar.prev_year_btn.MoveStatus == MoveStatuss.Enter) {
                g.DrawLines(SolidBrushManageObject.topbarbtnfore_enter_pen, DateObject.TopBar.prev_year_btn.LineLeftPointArr);
                g.DrawLines(SolidBrushManageObject.topbarbtnfore_enter_pen, DateObject.TopBar.prev_year_btn.LineRightPointArr);
            } else {
                g.DrawLines(SolidBrushManageObject.topbarbtnfore_pen, DateObject.TopBar.prev_year_btn.LineLeftPointArr);
                g.DrawLines(SolidBrushManageObject.topbarbtnfore_pen, DateObject.TopBar.prev_year_btn.LineRightPointArr);
            }
            #endregion
            #region 上一月

            if (YearMonthDayOrTime) {
                if (DateObject.TopBar.prev_month_btn.MoveStatus == MoveStatuss.Enter) {
                    g.DrawLines(SolidBrushManageObject.topbarbtnfore_enter_pen, DateObject.TopBar.prev_month_btn.LineLeftPointArr);
                } else {
                    g.DrawLines(SolidBrushManageObject.topbarbtnfore_pen, DateObject.TopBar.prev_month_btn.LineLeftPointArr);
                }
            }
            #endregion
            #region 年面板
            if (DateDisplayType == DateDisplayTypes.Year) {
                g.DrawString(DateObject.TopBar.yearscope_btn.Text, SolidBrushManageObject.topbar_rect_font, SolidBrushManageObject.topbarbtnfore_sb, DateObject.TopBar.yearscope_btn.Rect, center_sf);
            }
            #endregion
            #region 月面板
            else if (DateDisplayType == DateDisplayTypes.YearMonth) {
                g.DrawString(DateObject.TopBar.monthyear_btn.Text, SolidBrushManageObject.topbar_rect_font, SolidBrushManageObject.topbarbtnfore_sb, DateObject.TopBar.monthyear_btn.Rect, center_sf);
            }
            #endregion
            #region 日面板
            else if (YearMonthDayOrTime) {
                g.DrawString(DateObject.TopBar.month_btn.Text, SolidBrushManageObject.topbar_rect_font, SolidBrushManageObject.topbarbtnfore_sb, DateObject.TopBar.month_btn.Rect, center_sf);
                g.DrawString(DateObject.TopBar.year_btn.Text, SolidBrushManageObject.topbar_rect_font, SolidBrushManageObject.topbarbtnfore_sb, DateObject.TopBar.year_btn.Rect, center_sf);
            }
            #endregion
            #region 下一月
            if (YearMonthDayOrTime) {
                if (DateObject.TopBar.next_month_btn.MoveStatus == MoveStatuss.Enter) {
                    g.DrawLines(SolidBrushManageObject.topbarbtnfore_enter_pen, DateObject.TopBar.next_month_btn.LineRightPointArr);
                } else {
                    g.DrawLines(SolidBrushManageObject.topbarbtnfore_pen, DateObject.TopBar.next_month_btn.LineRightPointArr);
                }
            }
            #endregion
            #region 下一年
            if (DateObject.TopBar.next_year_btn.MoveStatus == MoveStatuss.Enter) {
                g.DrawLines(SolidBrushManageObject.topbarbtnfore_enter_pen, DateObject.TopBar.next_year_btn.LineLeftPointArr);
                g.DrawLines(SolidBrushManageObject.topbarbtnfore_enter_pen, DateObject.TopBar.next_year_btn.LineRightPointArr);
            } else {
                g.DrawLines(SolidBrushManageObject.topbarbtnfore_pen, DateObject.TopBar.next_year_btn.LineLeftPointArr);
                g.DrawLines(SolidBrushManageObject.topbarbtnfore_pen, DateObject.TopBar.next_year_btn.LineRightPointArr);
            }
            #endregion

            g.SmoothingMode = sm;
        }

        /// <summary>
        /// 绘制年面板
        /// </summary>
        /// <param name="g"></param>
        private void DrawYear(Graphics g) {
            //背景
            g.FillRectangle(SolidBrushManageObject.dateback_sb, DateObject.YearMain.Rect);

            for (int i = 0; i < DateObject.YearMain.itemArr.Length; i++) {
                if (DateObject.display_year != -1) {
                    if (DateObject.YearMain.itemArr[i].Value.Year < MinValue.Year || DateObject.YearMain.itemArr[i].Value.Year > MaxValue.Year) {
                        if (DateObject.YearMain.itemArr[i].Value.Year == DateObject.display_year) {
                            g.FillRectangle(SolidBrushManageObject.backdisabled_sb, DateObject.YearMain.itemArr[i].Rect);
                        }
                        g.DrawString(DateObject.YearMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.foredisabled_sb, DateObject.YearMain.itemArr[i].Rect, center_sf);
                    } else if (DateObject.YearMain.itemArr[i].Value.Year == DateObject.display_year) {
                        g.FillRectangle(SolidBrushManageObject.backselected_sb, DateObject.YearMain.itemArr[i].Rect);
                        g.DrawString(DateObject.YearMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.foreselected_sb, DateObject.YearMain.itemArr[i].Rect, center_sf);
                    } else {
                        if (DateObject.YearMain.itemArr[i].MoveStatus == MoveStatuss.Enter) {
                            g.FillRectangle(SolidBrushManageObject.backenter_sb, DateObject.YearMain.itemArr[i].Rect);
                        }
                        g.DrawString(DateObject.YearMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.normalfore_sb, DateObject.YearMain.itemArr[i].Rect, center_sf);
                    }
                } else {
                    if (DateObject.YearMain.itemArr[i].MoveStatus == MoveStatuss.Enter) {
                        g.FillRectangle(SolidBrushManageObject.backenter_sb, DateObject.YearMain.itemArr[i].Rect);
                    }
                    g.DrawString(DateObject.YearMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.normalfore_sb, DateObject.YearMain.itemArr[i].Rect, center_sf);
                }
            }

        }

        /// <summary>
        /// 绘制月面板
        /// </summary>
        /// <param name="g"></param>
        private void DrawYearMonth(Graphics g) {
            //背景
            g.FillRectangle(SolidBrushManageObject.dateback_sb, DateObject.MonthMain.Rect);

            DateTime min = new DateTime(MinValue.Year, MinValue.Month, 1);
            DateTime max = new DateTime(MaxValue.Year, MaxValue.Month, 1);
            for (int i = 0; i < DateObject.MonthMain.itemArr.Length; i++) {
                if (DateObject.display_year != -1 && DateObject.display_month != -1) {
                    DateTime now = new DateTime(DateObject.display_year, DateObject.display_month, 1).Date;
                    if (DateObject.MonthMain.itemArr[i].Value < min || DateObject.MonthMain.itemArr[i].Value > max) {
                        if (DateObject.MonthMain.itemArr[i].Value == now) {
                            g.FillRectangle(SolidBrushManageObject.backdisabled_sb, DateObject.MonthMain.itemArr[i].Rect);
                        }
                        g.DrawString(DateObject.MonthMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.foredisabled_sb, DateObject.MonthMain.itemArr[i].Rect, center_sf);
                    } else if (DateObject.MonthMain.itemArr[i].Value == now) {
                        g.FillRectangle(SolidBrushManageObject.backselected_sb, DateObject.MonthMain.itemArr[i].Rect);
                        g.DrawString(DateObject.MonthMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.foreselected_sb, DateObject.MonthMain.itemArr[i].Rect, center_sf);
                    } else {
                        if (DateObject.MonthMain.itemArr[i].MoveStatus == MoveStatuss.Enter) {
                            g.FillRectangle(SolidBrushManageObject.backenter_sb, DateObject.MonthMain.itemArr[i].Rect);
                        }
                        g.DrawString(DateObject.MonthMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.normalfore_sb, DateObject.MonthMain.itemArr[i].Rect, center_sf);
                    }
                } else {
                    if (DateObject.MonthMain.itemArr[i].MoveStatus == MoveStatuss.Enter) {
                        g.FillRectangle(SolidBrushManageObject.backenter_sb, DateObject.MonthMain.itemArr[i].Rect);
                    }
                    g.DrawString(DateObject.MonthMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.normalfore_sb, DateObject.MonthMain.itemArr[i].Rect, center_sf);
                }
            }

        }

        /// <summary>
        /// 绘制日面板
        /// </summary>
        /// <param name="g"></param>
        private void DrawYearMonthDay(Graphics g) {
            //背景
            g.FillRectangle(SolidBrushManageObject.dateback_sb, DateObject.DayMain.Rect);

            for (int i = 0; i < 7; i++) {
                g.DrawString(DateObject.DayMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.titlefore_sb, DateObject.DayMain.itemArr[i].Rect, center_sf);
            }

            bool isselect = DateObject.display_year != -1 && DateObject.display_month != -1 && DateObject.display_day != -1;//是否有选中日期
            DateTime select_date = isselect ? new DateTime(DateObject.display_year, DateObject.display_month, DateObject.display_day).Date : new DateTime(0001, 1, 1).Date;

            for (int i = 7; i < DateObject.DayMain.itemArr.Length; i++) {
                if (DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Disabled) {
                    if (isselect && DateObject.DayMain.itemArr[i].Value == select_date) {
                        g.FillRectangle(SolidBrushManageObject.backdisabled_sb, DateObject.DayMain.itemArr[i].Rect);
                    }
                    g.DrawString(DateObject.DayMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.foredisabled_sb, DateObject.DayMain.itemArr[i].Rect, center_sf);
                } else if (isselect && DateObject.DayMain.itemArr[i].Value == select_date) {
                    g.FillRectangle(SolidBrushManageObject.backselected_sb, DateObject.DayMain.itemArr[i].Rect);
                    g.DrawString(DateObject.DayMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.foreselected_sb, DateObject.DayMain.itemArr[i].Rect, center_sf);
                } else if (DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Past) {
                    if (DateObject.DayMain.itemArr[i].MoveStatus == MoveStatuss.Enter) {
                        g.FillRectangle(SolidBrushManageObject.backenter_sb, DateObject.DayMain.itemArr[i].Rect);
                    }
                    g.DrawString(DateObject.DayMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.pastfore_sb, DateObject.DayMain.itemArr[i].Rect, center_sf);
                } else if (DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Normal) {
                    if (DateObject.DayMain.itemArr[i].MoveStatus == MoveStatuss.Enter) {
                        g.FillRectangle(SolidBrushManageObject.backenter_sb, DateObject.DayMain.itemArr[i].Rect);
                    }
                    g.DrawString(DateObject.DayMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.normalfore_sb, DateObject.DayMain.itemArr[i].Rect, center_sf);
                } else if (DateObject.DayMain.itemArr[i].DateItemType == DateItemTypes.Future) {
                    if (DateObject.DayMain.itemArr[i].MoveStatus == MoveStatuss.Enter) {
                        g.FillRectangle(SolidBrushManageObject.backenter_sb, DateObject.DayMain.itemArr[i].Rect);
                    }
                    g.DrawString(DateObject.DayMain.itemArr[i].Text, SolidBrushManageObject.date_rect_font, SolidBrushManageObject.futurefore_sb, DateObject.DayMain.itemArr[i].Rect, center_sf);
                }
            }

        }

        /// <summary>
        /// 绘制时间面板
        /// </summary>
        /// <param name="g"></param>
        private void DrawTime(Graphics g) {
            #region
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHour || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                int y = GetDisplayY(DateObject.TimeMain.HourArea.verticalScroll);
                for (int i = 0; i < DateObject.TimeMain.HourArea.itemArr.Length; i++) {
                    if (DateObject.TimeMain.HourArea.itemArr[i].Rect.Bottom + y < DateObject.TimeMain.Rect.Y || DateObject.TimeMain.HourArea.itemArr[i].Rect.Y + y > DateObject.TimeMain.Rect.Bottom) {
                        continue;
                    }
                    RectangleF item_rect = new RectangleF(DateObject.TimeMain.HourArea.itemArr[i].Rect.X, DateObject.TimeMain.HourArea.itemArr[i].Rect.Y + y, DateObject.TimeMain.HourArea.itemArr[i].Rect.Width, DateObject.TimeMain.HourArea.itemArr[i].Rect.Height);
                    if (DateObject.TimeMain.HourArea.itemArr[i].Value == DateObject.display_hour) {
                        g.FillRectangle(SolidBrushManageObject.timebackselected_sb, item_rect);
                    }
                    g.DrawString(DateObject.TimeMain.HourArea.itemArr[i].Text, SolidBrushManageObject.time_rect_font, DateObject.display_hour == DateObject.TimeMain.HourArea.itemArr[i].Value ? SolidBrushManageObject.timeforeselected_sb : SolidBrushManageObject.timeforenormal_sb, item_rect, center_sf);
                    g.DrawLine(SolidBrushManageObject.timecrossline_pen, new PointF(item_rect.X, item_rect.Bottom), new PointF(item_rect.Right, item_rect.Bottom));

                }
                DrawScroll(g, DateObject.TimeMain.HourArea.verticalScroll);
            }
            #endregion
            #region
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                int y = GetDisplayY(DateObject.TimeMain.MinuteArea.verticalScroll);
                for (int i = 0; i < DateObject.TimeMain.MinuteArea.itemArr.Length; i++) {
                    if (DateObject.TimeMain.MinuteArea.itemArr[i].Rect.Bottom + y < DateObject.TimeMain.Rect.Y || DateObject.TimeMain.MinuteArea.itemArr[i].Rect.Y + y > DateObject.TimeMain.Rect.Bottom) {
                        continue;
                    }
                    RectangleF item_rect = new RectangleF(DateObject.TimeMain.MinuteArea.itemArr[i].Rect.X, DateObject.TimeMain.MinuteArea.itemArr[i].Rect.Y + y, DateObject.TimeMain.MinuteArea.itemArr[i].Rect.Width, DateObject.TimeMain.MinuteArea.itemArr[i].Rect.Height);
                    if (DateObject.TimeMain.MinuteArea.itemArr[i].Value == DateObject.display_minute) {
                        g.FillRectangle(SolidBrushManageObject.timebackselected_sb, item_rect);
                    }

                    g.DrawString(DateObject.TimeMain.MinuteArea.itemArr[i].Text, SolidBrushManageObject.time_rect_font, DateObject.display_minute == DateObject.TimeMain.MinuteArea.itemArr[i].Value ? SolidBrushManageObject.timeforeselected_sb : SolidBrushManageObject.timeforenormal_sb, item_rect, center_sf);
                    g.DrawLine(SolidBrushManageObject.timecrossline_pen, new PointF(item_rect.X, item_rect.Bottom), new PointF(item_rect.Right, item_rect.Bottom));

                }
                DrawScroll(g, DateObject.TimeMain.MinuteArea.verticalScroll);
            }
            #endregion
            #region
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                int y = GetDisplayY(DateObject.TimeMain.SecondArea.verticalScroll);
                for (int i = 0; i < DateObject.TimeMain.SecondArea.itemArr.Length; i++) {
                    if (DateObject.TimeMain.SecondArea.itemArr[i].Rect.Bottom + y < DateObject.TimeMain.Rect.Y || DateObject.TimeMain.SecondArea.itemArr[i].Rect.Y + y > DateObject.TimeMain.Rect.Bottom) {
                        continue;
                    }

                    RectangleF item_rect = new RectangleF(DateObject.TimeMain.SecondArea.itemArr[i].Rect.X, DateObject.TimeMain.SecondArea.itemArr[i].Rect.Y + y, DateObject.TimeMain.SecondArea.itemArr[i].Rect.Width, DateObject.TimeMain.SecondArea.itemArr[i].Rect.Height);
                    if (DateObject.TimeMain.SecondArea.itemArr[i].Value == DateObject.display_second) {
                        g.FillRectangle(SolidBrushManageObject.timebackselected_sb, item_rect);
                    }
                    g.DrawString(DateObject.TimeMain.SecondArea.itemArr[i].Text, SolidBrushManageObject.time_rect_font, DateObject.display_second == DateObject.TimeMain.SecondArea.itemArr[i].Value ? SolidBrushManageObject.timeforeselected_sb : SolidBrushManageObject.timeforenormal_sb, item_rect, center_sf);
                    g.DrawLine(SolidBrushManageObject.timecrossline_pen, new PointF(item_rect.X, item_rect.Bottom), new PointF(item_rect.Right, item_rect.Bottom));

                }
                DrawScroll(g, DateObject.TimeMain.SecondArea.verticalScroll);
            }
            #endregion

            #region 绘制时间面板顶部工具栏
            g.FillRectangle(SolidBrushManageObject.topbarback_sb, DateObject.TimeMain.TopBarRect);
            g.DrawLine(SolidBrushManageObject.timecrossline_pen, new PointF(DateObject.TimeMain.TopBarRect.X, DateObject.TimeMain.TopBarRect.Bottom), new PointF(DateObject.TimeMain.TopBarRect.Right, DateObject.TimeMain.TopBarRect.Bottom));

            string time_text = "";
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHour) {
                time_text = string.Format("{0}时", DateObject.display_hour.ToString().PadLeft(2, '0'));
            } else
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute) {
                time_text = string.Format("{0}时:{1}分", DateObject.display_hour.ToString().PadLeft(2, '0'), DateObject.display_minute.ToString().PadLeft(2, '0'));
            } else
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                time_text = string.Format("{0}时:{1}分:{2}秒", DateObject.display_hour.ToString().PadLeft(2, '0'), DateObject.display_minute.ToString().PadLeft(2, '0'), DateObject.display_second.ToString().PadLeft(2, '0'));
            }

            Size time_size = Size.Ceiling(g.MeasureString(time_text, Font, 1000));

            Rectangle time_rect = new Rectangle(
                (int)(DateObject.TimeMain.TopBarRect.X + (DateObject.TimeMain.TopBarRect.Width - time_size.Width) / 2f),
                (int)(DateObject.TimeMain.TopBarRect.Y + (DateObject.TimeMain.TopBarRect.Height - time_size.Height) / 2f),
                time_size.Width,
                time_size.Height);

            g.DrawString(time_text, Font, SolidBrushManageObject.topbarbtnfore_sb, time_rect);
            #endregion


        }

        /// <summary>
        /// 绘制滚动条
        /// </summary>
        /// <param name="g"></param>
        /// <param name="scroll_obj"></param>
        private void DrawScroll(Graphics g, VerticalScroll scroll_obj) {
            #region 滚动条
            if (scroll_obj.ScrollBack.Rect.Height > scroll_obj.ScrollSlide.Rect.Height) {
                #region 滚动条背景

                PointF scroll_start_point = new PointF(scroll_obj.ScrollBack.Rect.X + timeScrollThickness / 2f, scroll_obj.ScrollBack.Rect.Y);
                PointF scroll_end_point = new PointF(scroll_obj.ScrollBack.Rect.X + timeScrollThickness / 2f, scroll_obj.ScrollBack.Rect.Bottom);

                g.DrawLine(SolidBrushManageObject.timescrollback_pen, scroll_start_point, scroll_end_point);
                #endregion

                #region  滚动条滑块
                PointF scroll_slide_start_point = new PointF(scroll_obj.ScrollSlide.Rect.X + timeScrollThickness / 2f, scroll_obj.ScrollSlide.Rect.Y);
                PointF scroll_slide_end_point = new PointF(scroll_obj.ScrollSlide.Rect.X + timeScrollThickness / 2f, scroll_obj.ScrollSlide.Rect.Bottom);

                g.DrawLine(SolidBrushManageObject.timescrollslide_pen, scroll_slide_start_point, scroll_slide_end_point);
                #endregion

            }
            #endregion
        }

        /// <summary>
        /// 绘制底部工具栏
        /// </summary>
        /// <param name="g"></param>
        private void DrawBottomBar(Graphics g) {
            //背景
            g.FillRectangle(SolidBrushManageObject.bottombarback_sb, DateObject.BottomBar.Rect);

            //边框
            g.DrawLine(SolidBrushManageObject.bottombarborder_pen, DateObject.BottomBar.Rect.X, DateObject.BottomBar.Rect.Y, DateObject.BottomBar.Rect.Right, DateObject.BottomBar.Rect.Y);
            if (MinMaxTip) {
                g.DrawLines(SolidBrushManageObject.bottombarborder_pen, DateObject.BottomBar.bottombar_minmaxborder_lab.LinePointArr);
                g.DrawString(DateObject.BottomBar.bottombar_mindate_lab.Text, SolidBrushManageObject.bottom_rect_tip_font, SolidBrushManageObject.bottombar_tip_sb, DateObject.BottomBar.bottombar_mindate_lab.Rect.Location);
                g.DrawString(DateObject.BottomBar.bottombar_maxdate_lab.Text, SolidBrushManageObject.bottom_rect_tip_font, SolidBrushManageObject.bottombar_tip_sb, DateObject.BottomBar.bottombar_maxdate_lab.Rect.Location);

            }

            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            SolidBrush confirm_btn_back_sb = !Enabled || DateObject.BottomBar.bottombar_confirm_btn.ItemStatus == BottomBarItemStatuss.Disabled ? SolidBrushManageObject.bottombarbtnbackdisabled_sb : DateObject.BottomBar.bottombar_confirm_btn.MoveStatus == MoveStatuss.Enter ? SolidBrushManageObject.bottombarbtnbackenter_sb : SolidBrushManageObject.bottombarbtnback_sb;
            SolidBrush confirm_btn_fore_sb = !Enabled || DateObject.BottomBar.bottombar_confirm_btn.ItemStatus == BottomBarItemStatuss.Disabled ? SolidBrushManageObject.bottombarbtnforedisabled_sb : DateObject.BottomBar.bottombar_confirm_btn.MoveStatus == MoveStatuss.Enter ? SolidBrushManageObject.bottombarbtnforeenter_sb : SolidBrushManageObject.bottombarbtnfore_sb;

            SolidBrush now_btn_back_sb = !Enabled || DateObject.BottomBar.bottombar_now_btn.ItemStatus == BottomBarItemStatuss.Disabled ? SolidBrushManageObject.bottombarbtnbackdisabled_sb : DateObject.BottomBar.bottombar_now_btn.MoveStatus == MoveStatuss.Enter ? SolidBrushManageObject.bottombarbtnbackenter_sb : SolidBrushManageObject.bottombarbtnback_sb;
            SolidBrush now_btn_fore_sb = !Enabled || DateObject.BottomBar.bottombar_now_btn.ItemStatus == BottomBarItemStatuss.Disabled ? SolidBrushManageObject.bottombarbtnforedisabled_sb : DateObject.BottomBar.bottombar_now_btn.MoveStatus == MoveStatuss.Enter ? SolidBrushManageObject.bottombarbtnforeenter_sb : SolidBrushManageObject.bottombarbtnfore_sb;

            SolidBrush clear_btn_back_sb = !Enabled || DateObject.BottomBar.bottombar_clear_btn.ItemStatus == BottomBarItemStatuss.Disabled ? SolidBrushManageObject.bottombarbtnbackdisabled_sb : DateObject.BottomBar.bottombar_clear_btn.MoveStatus == MoveStatuss.Enter ? SolidBrushManageObject.bottombarbtnbackenter_sb : SolidBrushManageObject.bottombarbtnback_sb;
            SolidBrush clear_btn_fore_sb = !Enabled || DateObject.BottomBar.bottombar_clear_btn.ItemStatus == BottomBarItemStatuss.Disabled ? SolidBrushManageObject.bottombarbtnforedisabled_sb : DateObject.BottomBar.bottombar_clear_btn.MoveStatus == MoveStatuss.Enter ? SolidBrushManageObject.bottombarbtnforeenter_sb : SolidBrushManageObject.bottombarbtnfore_sb;

            g.FillPath(confirm_btn_back_sb, ControlCommom.TransformCircular(DateObject.BottomBar.bottombar_confirm_btn.Rect, 0, 4, 4, 0));
            g.DrawString(DateObject.BottomBar.bottombar_confirm_btn.Text, SolidBrushManageObject.bottom_rect_font, confirm_btn_fore_sb, DateObject.BottomBar.bottombar_confirm_btn.Rect, center_sf);

            g.FillRectangle(now_btn_back_sb, DateObject.BottomBar.bottombar_now_btn.Rect);
            g.DrawString(DateObject.BottomBar.bottombar_now_btn.Text, SolidBrushManageObject.bottom_rect_font, now_btn_fore_sb, DateObject.BottomBar.bottombar_now_btn.Rect, center_sf);

            g.FillPath(clear_btn_back_sb, ControlCommom.TransformCircular(DateObject.BottomBar.bottombar_clear_btn.Rect, 4, 0, 0, 4));
            g.DrawString(DateObject.BottomBar.bottombar_clear_btn.Text, SolidBrushManageObject.bottom_rect_font, clear_btn_fore_sb, DateObject.BottomBar.bottombar_clear_btn.Rect, center_sf);

            if (DateDisplayType == DateDisplayTypes.YearMonthDayHour || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                DrawBottomBarClock(g);
            }

            g.SmoothingMode = sm;
        }

        /// <summary>
        /// 绘制底部工具栏时钟按钮
        /// </summary>
        /// <param name="g"></param>
        private void DrawBottomBarClock(Graphics g) {
            #region 边框
            float border = SolidBrushManageObject.bottombarclockborder_pen.Width;
            g.DrawEllipse(SolidBrushManageObject.bottombarclockborder_pen, DateObject.BottomBar.bottombar_time_btn.Rect);
            #endregion
            #region 点
            int dot_diameter = 1;
            g.FillRectangle(SolidBrushManageObject.bottombarclockdot_sb, new RectangleF(DateObject.BottomBar.bottombar_time_btn.Rect.X + DateObject.BottomBar.bottombar_time_btn.Rect.Width / 2, DateObject.BottomBar.bottombar_time_btn.Rect.Y + border + dot_diameter, dot_diameter, dot_diameter));
            g.FillRectangle(SolidBrushManageObject.bottombarclockdot_sb, new RectangleF(DateObject.BottomBar.bottombar_time_btn.Rect.X + DateObject.BottomBar.bottombar_time_btn.Rect.Width / 2, DateObject.BottomBar.bottombar_time_btn.Rect.Bottom - border - dot_diameter * 2, dot_diameter, dot_diameter));
            g.FillRectangle(SolidBrushManageObject.bottombarclockdot_sb, new RectangleF(DateObject.BottomBar.bottombar_time_btn.Rect.X + +border + dot_diameter, DateObject.BottomBar.bottombar_time_btn.Rect.Y + DateObject.BottomBar.bottombar_time_btn.Rect.Height / 2, dot_diameter, dot_diameter));
            g.FillRectangle(SolidBrushManageObject.bottombarclockdot_sb, new RectangleF(DateObject.BottomBar.bottombar_time_btn.Rect.Right - +border - dot_diameter * 2, DateObject.BottomBar.bottombar_time_btn.Rect.Y + DateObject.BottomBar.bottombar_time_btn.Rect.Height / 2, dot_diameter, dot_diameter));
            #endregion
            #region 圆心
            int radius = DateObject.BottomBar.bottombar_time_btn.Rect.Width / 2;
            Point center = new Point(DateObject.BottomBar.bottombar_time_btn.Rect.X + DateObject.BottomBar.bottombar_time_btn.Rect.Width / 2, DateObject.BottomBar.bottombar_time_btn.Rect.Y + DateObject.BottomBar.bottombar_time_btn.Rect.Height / 2);
            g.FillRectangle(SolidBrushManageObject.bottombarclockdot_sb, new Rectangle(center.X - 1, center.Y - 1, 2, 2));
            #endregion
            #region 时
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHour || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                g.DrawLine(SolidBrushManageObject.bottombarclockhour_pen, center, ControlCommom.CalculatePointForAngle(center, radius / 5f * 2.5f, GetClockHourAngle()));
            }
            #endregion
            #region 分
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinute || DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                g.DrawLine(SolidBrushManageObject.bottombarclockminute_pen, center, ControlCommom.CalculatePointForAngle(center, radius / 5f * 3, GetClockMinuteAngle()));
            }
            #endregion
            #region 秒
            if (DateDisplayType == DateDisplayTypes.YearMonthDayHourMinuteSecond) {
                g.DrawLine(SolidBrushManageObject.bottombarclocksecond_pen, center, ControlCommom.CalculatePointForAngle(center, radius / 5f * 4, GetClockSecondAngle()));
            }
            #endregion
        }

        /// <summary>
        /// 绘制激活边框
        /// </summary>
        /// <param name="g"></param>
        /// <param name="rectf"></param>
        private void DrawActiveBorder(Graphics g, RectangleF rectf) {
            Pen activate_border_pen = new Pen(ActivateColor, 1) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(activate_border_pen, rectf.X, rectf.Y, rectf.Width - 1, rectf.Height - 1);
            activate_border_pen.Dispose();
        }

        /// <summary>
        /// 绘制激活边框
        /// </summary>
        /// <param name="g"></param>
        /// <param name="gp"></param>
        private void DrawActiveBorder(Graphics g, GraphicsPath gp) {
            Pen activate_border_pen = new Pen(ActivateColor, 1) { DashStyle = DashStyle.Dash };
            g.DrawPath(activate_border_pen, gp);
            activate_border_pen.Dispose();
        }

        #endregion

        #region 时钟

        /// <summary>
        /// 获取时钟时指针角度
        /// </summary>
        /// <returns></returns>
        private float GetClockHourAngle() {
            int i = DateObject.display_hour;
            if (i > 12)
                i -= 12;
            float angle = 270f + 360f / 12f * i;//270度开始
            angle += 360f / 60f * 5f * (DateObject.minute / 60f);
            if (angle > 360)
                angle -= 360;
            return angle;
        }

        /// <summary>
        /// 获取时钟分指针角度
        /// </summary>
        /// <returns></returns>
        private float GetClockMinuteAngle() {
            float angle = 270f + 360f / 60f * DateObject.display_minute;//270度开始
            if (angle > 360)
                angle -= 360;
            return angle;
        }

        /// <summary>
        /// 获取时钟秒指针角度
        /// </summary>
        /// <returns></returns>
        private float GetClockSecondAngle() {
            float angle = 270f + 360f / 60f * DateObject.display_second;//270度开始
            if (angle > 360)
                angle -= 360;
            return angle;
        }


        #endregion

        #region 激活索引

        /// <summary>
        ///更新激活索引
        /// </summary>
        /// <param name="offset">索引的偏移量</param>
        /// <returns></returns>
        private int UpdateActiveIndexByKey(int offset) {
            int index = 0;
            int index_tmp = 0;

            #region 年面板
            if (DateDisplayType == DateDisplayTypes.Year) {
                #region
                index = DateObject.YearMain.activeIndex;
                index_tmp = ValidActiveIndex(index, offset, true, -2, -1, true, 0, 11, true, 12, 14, 3);
                if (index != index_tmp) {
                    DateObject.YearMain.activeIndex = index_tmp;
                    index = index_tmp;
                    Invalidate();
                }
                #endregion
            }
            #endregion
            #region 年月面板
            else if (DateDisplayType == DateDisplayTypes.YearMonth) {
                #region 年月面板月
                if (DateDisplayStatus == DateDisplayStatuss.Default) {
                    index = DateObject.MonthMain.activeIndex;
                    index_tmp = ValidActiveIndex(index, offset, true, -3, -1, true, 0, 11, true, 12, 14, 3);
                    if (index != index_tmp) {
                        DateObject.MonthMain.activeIndex = index_tmp;
                        index = index_tmp;
                        Invalidate();
                    }
                }
                #endregion
                #region 年月面板年
                else if (DateDisplayStatus == DateDisplayStatuss.YearMonth_Year) {
                    index = DateObject.YearMain.activeIndex;
                    index_tmp = ValidActiveIndex(index, offset, true, -3, -1, true, 0, 11, true, 12, 14, 3);
                    if (index != index_tmp) {
                        DateObject.YearMain.activeIndex = index_tmp;
                        index = index_tmp;
                        Invalidate();
                    }
                }
                #endregion
            }
            #endregion
            #region 年月日面板
            else if (YearMonthDayOrTime) {
                #region 年月日面板日
                if (DateDisplayStatus == DateDisplayStatuss.Default) {
                    index = DateObject.DayMain.activeIndex;
                    index_tmp = ValidActiveIndex(index, offset, true, -6, -1, true, 7, 48, true, 49, 52, 7);
                    if (index != index_tmp) {
                        DateObject.DayMain.activeIndex = index_tmp;
                        index = index_tmp;
                        Invalidate();
                    }
                }
                #endregion
                #region 年月日面板月
                else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                    index = DateObject.MonthMain.activeIndex;
                    index_tmp = ValidActiveIndex(index, offset, true, -6, -1, true, 0, 11, true, 12, 15, 3);
                    if (index != index_tmp) {
                        DateObject.MonthMain.activeIndex = index_tmp;
                        index = index_tmp;
                        Invalidate();
                    }
                }
                #endregion
                #region 年月日面板年
                else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                    index = DateObject.YearMain.activeIndex;
                    index_tmp = ValidActiveIndex(index, offset, true, -6, -1, true, 0, 11, true, 12, 15, 3);
                    if (index != index_tmp) {
                        DateObject.YearMain.activeIndex = index_tmp;
                        index = index_tmp;
                        Invalidate();
                    }
                }
                #endregion
                #region 年月日面板时间
                else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                    index = DateObject.DayMain.activeIndex;
                    index_tmp = ValidActiveIndex(index, offset, false, -1, -1, false, -1, -1, true, 0, 3, 0);
                    if (index != index_tmp) {
                        DateObject.DayMain.activeIndex = index_tmp;
                        index = index_tmp;
                        Invalidate();
                    }
                }
                #endregion
            }
            #endregion

            return index;
        }

        /// <summary>
        ///激活索引单击
        /// </summary>
        /// <returns></returns>
        private void ActiveIndexClick() {
            int index = 0;
            #region 年面板
            if (DateDisplayType == DateDisplayTypes.Year) {
                #region
                index = DateObject.YearMain.activeIndex;
                if (index == -2) {
                    OnTopBarPrevYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_year_btn.Text });
                } else if (index == -1) {
                    OnTopBarNextYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_year_btn.Text });
                } else if (0 <= index && index <= 11) {
                    OnYearMainItemClick(new YearMainItemEventArgs() { Item = DateObject.YearMain.itemArr[index] });
                } else if (index == 12) {
                    OnBottomBarClearClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_clear_btn.Text });
                } else if (index == 13) {
                    OnBottomBarNowClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_now_btn.Text });
                } else if (index == 14) {
                    OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                }
                UpdateTopRectangleText();
                UpdateYearMonthDayRectangleText();
                Invalidate();
                #endregion
            }
            #endregion
            #region 年月面板
            else if (DateDisplayType == DateDisplayTypes.YearMonth) {
                #region 年月面板月
                if (DateDisplayStatus == DateDisplayStatuss.Default) {
                    index = DateObject.MonthMain.activeIndex;
                    if (index == -3) {
                        OnTopBarPrevYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_year_btn.Text });
                    } else if (index == -2) {
                        OnTopBarYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.year_btn.Text });
                    } else if (index == -1) {
                        OnTopBarNextYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_year_btn.Text });
                    } else if (0 <= index && index <= 11) {
                        OnMonthMainItemClick(new MonthMainItemEventArgs() { Item = DateObject.MonthMain.itemArr[index] });
                    } else if (index == 12) {
                        OnBottomBarClearClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_clear_btn.Text });
                    } else if (index == 13) {
                        OnBottomBarNowClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_now_btn.Text });
                    } else if (index == 14) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                    UpdateTopRectangleText();
                    UpdateYearMonthDayRectangleText();
                    Invalidate();
                }
                #endregion
                #region 年月面板年
                else if (DateDisplayStatus == DateDisplayStatuss.YearMonth_Year) {
                    index = DateObject.YearMain.activeIndex;
                    if (index == -3) {
                        OnTopBarPrevYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_year_btn.Text });
                    } else if (index == -2) {
                        OnTopBarYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.year_btn.Text });
                    } else if (index == -1) {
                        OnTopBarNextYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_year_btn.Text });
                    } else if (0 <= index && index <= 11) {
                        OnYearMainItemClick(new YearMainItemEventArgs() { Item = DateObject.YearMain.itemArr[index] });
                    } else if (index == 12) {
                        OnBottomBarClearClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_clear_btn.Text });
                    } else if (index == 13) {
                        OnBottomBarNowClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_now_btn.Text });
                    } else if (index == 14) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                    UpdateTopRectangleText();
                    UpdateYearMonthDayRectangleText();
                    Invalidate();
                }
                #endregion
            }
            #endregion
            #region 年月日面板
            else if (YearMonthDayOrTime) {
                #region 年月日面板日
                if (DateDisplayStatus == DateDisplayStatuss.Default) {
                    index = DateObject.DayMain.activeIndex;
                    if (index == -6) {
                        OnTopBarPrevYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_year_btn.Text });
                    } else if (index == -5) {
                        OnTopBarPrevMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_month_btn.Text });
                    } else if (index == -4) {
                        OnTopBarMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.month_btn.Text });
                    } else if (index == -3) {
                        OnTopBarYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.year_btn.Text });
                    } else if (index == -2) {
                        OnTopBarNextMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_month_btn.Text });
                    } else if (index == -1) {
                        OnTopBarNextYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_year_btn.Text });
                    } else if (7 <= index && index <= 48) {
                        OnDayMainItemClick(new DayMainItemEventArgs() { Item = DateObject.DayMain.itemArr[index] });
                    } else if (index == 49) {
                        OnBottomBarTimeClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_time_btn.Text });
                    } else if (index == 50) {
                        OnBottomBarClearClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_clear_btn.Text });
                    } else if (index == 51) {
                        OnBottomBarNowClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_now_btn.Text });
                    } else if (index == 52) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                    UpdateYearMonthDayRectangleText();
                    Invalidate();
                }
                #endregion
                #region 年月日面板月
                else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                    InitializeTimeRectangle();
                    index = DateObject.MonthMain.activeIndex;
                    if (index == -6) {
                        OnTopBarPrevYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_year_btn.Text });
                    } else if (index == -5) {
                        OnTopBarPrevMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_month_btn.Text });
                    } else if (index == -4) {
                        OnTopBarMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.month_btn.Text });
                    } else if (index == -3) {
                        OnTopBarYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.year_btn.Text });
                    } else if (index == -2) {
                        OnTopBarNextMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_month_btn.Text });
                    } else if (index == -1) {
                        OnTopBarNextYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_year_btn.Text });
                    } else if (0 <= index && index <= 11) {
                        OnMonthMainItemClick(new MonthMainItemEventArgs() { Item = DateObject.MonthMain.itemArr[index] });
                    } else if (index == 12) {
                        OnBottomBarTimeClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_time_btn.Text });
                    } else if (index == 13) {
                        OnBottomBarClearClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_clear_btn.Text });
                    } else if (index == 14) {
                        OnBottomBarNowClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_now_btn.Text });
                    } else if (index == 15) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                    UpdateTopRectangleText();
                    UpdateYearMonthDayRectangleText();
                    Invalidate();
                }
                #endregion
                #region 年月日面板月日
                else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year) {
                    index = DateObject.YearMain.activeIndex;
                    if (index == -6) {
                        OnTopBarPrevYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_year_btn.Text });
                    } else if (index == -5) {
                        OnTopBarPrevMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.prev_month_btn.Text });
                    } else if (index == -4) {
                        OnTopBarMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.month_btn.Text });
                    } else if (index == -3) {
                        OnTopBarYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.year_btn.Text });
                    } else if (index == -2) {
                        OnTopBarNextMonthClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_month_btn.Text });
                    } else if (index == -1) {
                        OnTopBarNextYearClick(new TopBarIiemEventArgs() { Text = DateObject.TopBar.next_year_btn.Text });
                    } else if (0 <= index && index <= 11) {
                        OnYearMainItemClick(new YearMainItemEventArgs() { Item = DateObject.YearMain.itemArr[index] });
                    } else if (index == 12) {
                        OnBottomBarTimeClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_time_btn.Text });
                    } else if (index == 13) {
                        OnBottomBarClearClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_clear_btn.Text });
                    } else if (index == 14) {
                        OnBottomBarNowClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_now_btn.Text });
                    } else if (index == 15) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                    UpdateTopRectangleText();
                    UpdateYearMonthDayRectangleText();
                    Invalidate();
                }
                #endregion
                #region 年月日面板时间
                else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                    index = DateObject.DayMain.activeIndex;

                    if (index == 0) {
                        OnBottomBarTimeClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_time_btn.Text });
                    } else if (index == 1) {
                        OnBottomBarClearClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_clear_btn.Text });
                    } else if (index == 2) {
                        OnBottomBarNowClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_now_btn.Text });
                    } else if (index == 3) {
                        OnBottomBarConfirmClick(new BottomBarIiemEventArgs() { Text = DateObject.BottomBar.bottombar_confirm_btn.Text });
                    }
                    UpdateYearMonthDayRectangleText();
                    Invalidate();
                }
                #endregion
            }
            #endregion
        }

        /// <summary>
        /// 获取对应面板索引偏移量
        /// </summary>
        /// <param name="offsetTypes"></param>
        /// <returns></returns>
        private int GetIndexOffset(KeyOffsetTypes offsetTypes) {
            int offset = 0;
            switch (DateDisplayType) {
                case DateDisplayTypes.Year:
                case DateDisplayTypes.YearMonth: {
                        if (offsetTypes == KeyOffsetTypes.Left)
                            offset = -1;
                        else if (offsetTypes == KeyOffsetTypes.Right)
                            offset = 1;
                        else if (offsetTypes == KeyOffsetTypes.Up)
                            offset = -3;
                        else if (offsetTypes == KeyOffsetTypes.Down)
                            offset = 3;
                        break;
                    }
                case DateDisplayTypes.YearMonthDay:
                case DateDisplayTypes.YearMonthDayHour:
                case DateDisplayTypes.YearMonthDayHourMinute:
                case DateDisplayTypes.YearMonthDayHourMinuteSecond: {
                        if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Year || DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Month) {
                            if (offsetTypes == KeyOffsetTypes.Left)
                                offset = -1;
                            else if (offsetTypes == KeyOffsetTypes.Right)
                                offset = 1;
                            else if (offsetTypes == KeyOffsetTypes.Up)
                                offset = -3;
                            else if (offsetTypes == KeyOffsetTypes.Down)
                                offset = 3;
                        } else if (DateDisplayStatus == DateDisplayStatuss.Default) {
                            if (offsetTypes == KeyOffsetTypes.Left)
                                offset = -1;
                            else if (offsetTypes == KeyOffsetTypes.Right)
                                offset = 1;
                            else if (offsetTypes == KeyOffsetTypes.Up)
                                offset = -7;
                            else if (offsetTypes == KeyOffsetTypes.Down)
                                offset = 7;
                        } else if (DateDisplayStatus == DateDisplayStatuss.YearMonthDay_Time) {
                            if (offsetTypes == KeyOffsetTypes.Left)
                                offset = -1;
                            else if (offsetTypes == KeyOffsetTypes.Right)
                                offset = 1;
                            else if (offsetTypes == KeyOffsetTypes.Up)
                                offset = -4;
                            else if (offsetTypes == KeyOffsetTypes.Down)
                                offset = 4;
                        }
                        break;
                    }
            }
            return offset;
        }

        /// <summary>
        /// 获取激活索引
        /// </summary>
        /// <param name="index">源索索引</param>
        /// <param name="offset">索引的偏移量</param>
        /// <param name="top_enable">顶部工具栏索引启用</param>
        /// <param name="top_start">顶部工具栏开始索引</param>
        /// <param name="top_end">顶部工具栏结束索引</param>
        /// <param name="date_enable">日期索引启用</param>
        /// <param name="date_start">日期开始索引</param>
        /// <param name="date_end">日期结束索引</param>
        /// <param name="bottom_enable">底部工具栏索引启用</param>
        /// <param name="bottom_start">底部工具栏开始索引</param>
        /// <param name="bottom_end">底部工具栏结束索引</param>
        /// <param name="colunm">上下偏移索引量</param>
        /// <returns></returns>
        private int ValidActiveIndex(int index, int offset, bool top_enable, int top_start, int top_end, bool date_enable, int date_start, int date_end, bool bottom_enable, int bottom_start, int bottom_end, int colunm) {
            int value = index + offset;
            #region
            if (top_enable) {
                if (top_start <= index && index <= top_end)//顶部工具栏
                {
                    #region
                    if (Math.Abs(offset) == 1)//左右移动
                    {
                        if (value < top_start)//跳到底部工具栏最后一个
                        {
                            if (bottom_enable)
                                return bottom_end;
                            else if (date_enable)
                                return date_end;
                            else
                                return top_end;
                        } else if (value > top_end)//跳到日期第一个
                          {
                            if (date_enable)
                                return date_start;
                            else if (bottom_enable)
                                return bottom_start;
                            else
                                return top_start;
                        } else {
                            return value;
                        }
                    }
                    #endregion
                    #region
                    else if (offset == -colunm)//上移动
                    {
                        if (bottom_enable)
                            return bottom_end;//跳到底部工具栏最后一个
                        else if (date_enable)
                            return date_end;
                    }
                    #endregion
                    #region
                    else if (offset == colunm)//下移动
                    {
                        if (date_enable)
                            return date_start;//跳到日期第一个
                        else if (bottom_enable)
                            return bottom_start;
                    }
                    #endregion
                }
            }
            #endregion
            #region
            if (date_enable) {
                if (date_start <= index && index <= date_end)//年面板
                {
                    #region
                    if (Math.Abs(offset) == 1)//左右移动
                    {
                        if (value < date_start)//跳到顶部工具栏最后一个
                        {
                            if (top_enable)
                                return top_end;
                            else if (bottom_enable)
                                return bottom_end;
                            else
                                return date_end;
                        } else if (value > date_end)//跳到底部工具栏第一个
                          {
                            if (bottom_enable)
                                return bottom_start;
                            else if (top_enable)
                                return top_start;
                            else
                                return date_start;
                        } else {
                            return value;
                        }
                    }
                    #endregion
                    #region
                    else if (offset == -colunm)//上移动
                    {
                        if (value < date_start)//跳到顶部工具栏最后一个
                        {
                            if (top_enable)
                                return top_end;
                            else if (bottom_enable)
                                return bottom_end;
                            else
                                return date_end;
                        } else {
                            return value;
                        }
                    }
                    #endregion
                    #region
                    else if (offset == colunm)//下移动
                    {
                        if (value > date_end)//跳到底部工具栏第一个
                        {
                            if (bottom_enable)
                                return bottom_start;
                            else if (top_enable)
                                return top_start;
                            else
                                return date_start;
                        } else {
                            return value;
                        }
                    }
                    #endregion
                }
            }
            #endregion
            #region
            if (bottom_enable) {
                if (bottom_start <= index && index <= bottom_end)//底部工具栏
                {
                    #region
                    if (Math.Abs(offset) == 1) {
                        if (value < bottom_start)//跳到日期最后一个
                        {
                            if (date_enable)
                                return date_end;
                            else if (top_enable)
                                return top_end;
                            else
                                return bottom_end;
                        }
                        if (value > bottom_end)//跳到顶部工具栏第一个
                        {
                            if (top_enable)
                                return top_start;
                            else if (date_enable)
                                return date_start;
                            else
                                return bottom_start;
                        } else {
                            return value;
                        }
                    }
                    #endregion
                    #region
                    else if (offset == -colunm)//上移动
                    {
                        if (date_enable)
                            return date_end;//跳到日期最后一个
                        else if (top_enable)
                            return top_end;
                    }
                    #endregion
                    #region
                    else if (offset == colunm)//下移动
                    {
                        if (top_enable)
                            return top_start;//跳到顶部工具栏第一个
                        else if (date_enable)
                            return date_start;
                    }
                    #endregion
                }
            }
            #endregion

            return index;
        }

        #endregion

        #endregion

        #region 类

        /// <summary>
        /// 画笔管理
        /// </summary>
        [Description("画笔管理")]
        public class SolidBrushManage {
            private DatePickerExt ower;

            public SolidBrushManage(DatePickerExt ower) {
                this.ower = ower;
            }

            #region 顶部工具栏

            private SolidBrush _topbarback_sb = null;
            public SolidBrush topbarback_sb {
                get {
                    if (_topbarback_sb == null)
                        _topbarback_sb = new SolidBrush(ower.TopBarBackColor);
                    return _topbarback_sb;
                }
            }

            private SolidBrush _topbarbtnfore_sb = null;
            public SolidBrush topbarbtnfore_sb {
                get {
                    if (_topbarbtnfore_sb == null)
                        _topbarbtnfore_sb = new SolidBrush(ower.TopBarBtnForeNormalColor);
                    return _topbarbtnfore_sb;
                }
            }

            private Pen _topbarbtnfore_pen = null;
            public Pen topbarbtnfore_pen {
                get {
                    if (_topbarbtnfore_pen == null)
                        _topbarbtnfore_pen = new Pen(ower.TopBarBtnForeNormalColor, 1);
                    return _topbarbtnfore_pen;
                }
            }

            private Pen _topbarbtnfore_enter_pen = null;
            public Pen topbarbtnfore_enter_pen {
                get {
                    if (_topbarbtnfore_enter_pen == null)
                        _topbarbtnfore_enter_pen = new Pen(ower.topBarBtnForeEnterColor, 1);
                    return _topbarbtnfore_enter_pen;
                }
            }

            #endregion

            #region 日期面板

            private SolidBrush _dateback_sb = null;
            public SolidBrush dateback_sb {
                get {
                    if (_dateback_sb == null)
                        _dateback_sb = new SolidBrush(ower.DateBackNormalColor);
                    return _dateback_sb;
                }
            }

            private SolidBrush _titlefore_sb = null;
            public SolidBrush titlefore_sb {
                get {
                    if (_titlefore_sb == null)
                        _titlefore_sb = new SolidBrush(ower.DateTitleForeColor);
                    return _titlefore_sb;
                }
            }

            private SolidBrush _pastfore_sb = null;
            public SolidBrush pastfore_sb {
                get {
                    if (_pastfore_sb == null)
                        _pastfore_sb = new SolidBrush(ower.DateForePastColor);
                    return _pastfore_sb;
                }
            }

            private SolidBrush _normalfore_sb = null;
            public SolidBrush normalfore_sb {
                get {
                    if (_normalfore_sb == null)
                        _normalfore_sb = new SolidBrush(ower.DateForeNormalColor);
                    return _normalfore_sb;
                }
            }

            private SolidBrush _futurefore_sb = null;
            public SolidBrush futurefore_sb {
                get {
                    if (_futurefore_sb == null)
                        _futurefore_sb = new SolidBrush(ower.DateForeFutureColor);
                    return _futurefore_sb;
                }
            }

            private SolidBrush _backdisabled_sb = null;
            public SolidBrush backdisabled_sb {
                get {
                    if (_backdisabled_sb == null)
                        _backdisabled_sb = new SolidBrush(ower.DateBackDisabledColor);
                    return _backdisabled_sb;
                }
            }

            private SolidBrush _foredisabled_sb = null;
            public SolidBrush foredisabled_sb {
                get {
                    if (_foredisabled_sb == null)
                        _foredisabled_sb = new SolidBrush(ower.DateForeDisabledColor);
                    return _foredisabled_sb;
                }
            }

            private SolidBrush _backselected_sb = null;
            public SolidBrush backselected_sb {
                get {
                    if (_backselected_sb == null)
                        _backselected_sb = new SolidBrush(ower.DateBackSelectedColor);
                    return _backselected_sb;
                }
            }

            private SolidBrush _foreselected_sb = null;
            public SolidBrush foreselected_sb {
                get {
                    if (_foreselected_sb == null)
                        _foreselected_sb = new SolidBrush(ower.DateForeSelectedColor);
                    return _foreselected_sb;
                }
            }

            private SolidBrush _backenter_sb = null;
            public SolidBrush backenter_sb {
                get {
                    if (_backenter_sb == null)
                        _backenter_sb = new SolidBrush(ower.DateBackEnterColor);
                    return _backenter_sb;
                }
            }


            private Pen _timescrollback_pen = null;
            public Pen timescrollback_pen {
                get {
                    if (_timescrollback_pen == null)
                        _timescrollback_pen = new Pen(ower.TimeScrollBackColor, ower.DateObject.TimeMain.HourArea.verticalScroll.ScrollBack.Rect.Width);
                    return _timescrollback_pen;
                }
            }

            private Pen _timescrollslide_pen = null;
            public Pen timescrollslide_pen {
                get {
                    if (_timescrollslide_pen == null)
                        _timescrollslide_pen = new Pen(ower.TimeScrollSlideColor, ower.DateObject.TimeMain.HourArea.verticalScroll.ScrollBack.Rect.Width);
                    return _timescrollslide_pen;
                }
            }




            private Pen _timecrossline_pen = null;
            public Pen timecrossline_pen {
                get {
                    if (_timecrossline_pen == null)
                        _timecrossline_pen = new Pen(ower.TimeCrossLineColor);
                    return _timecrossline_pen;
                }
            }

            private SolidBrush _timebackselected_sb = null;
            public SolidBrush timebackselected_sb {
                get {
                    if (_timebackselected_sb == null)
                        _timebackselected_sb = new SolidBrush(ower.TimeBackSelectedColor);
                    return _timebackselected_sb;
                }
            }

            private SolidBrush _timeforenormal_sb = null;
            public SolidBrush timeforenormal_sb {
                get {
                    if (_timeforenormal_sb == null)
                        _timeforenormal_sb = new SolidBrush(ower.TimeForeNormalColor);
                    return _timeforenormal_sb;
                }
            }

            private SolidBrush _timeforeselected_sb = null;
            public SolidBrush timeforeselected_sb {
                get {
                    if (_timeforeselected_sb == null)
                        _timeforeselected_sb = new SolidBrush(ower.TimeForeSelectedColor);
                    return _timeforeselected_sb;
                }
            }
            #endregion

            #region 底部工具栏

            private SolidBrush _bottombarback_sb = null;
            public SolidBrush bottombarback_sb {
                get {
                    if (_bottombarback_sb == null)
                        _bottombarback_sb = new SolidBrush(ower.BottomBarBackColor);
                    return _bottombarback_sb;
                }
            }

            private Pen _bottombarborder_pen = null;
            public Pen bottombarborder_pen {
                get {
                    if (_bottombarborder_pen == null)
                        _bottombarborder_pen = new Pen(ower.BottomBarBackBorderColor, 1);
                    return _bottombarborder_pen;
                }
            }

            private SolidBrush _bottombar_tip_sb = null;
            public SolidBrush bottombar_tip_sb {
                get {
                    if (_bottombar_tip_sb == null)
                        _bottombar_tip_sb = new SolidBrush(ower.BottomBarTipForeColor);
                    return _bottombar_tip_sb;
                }
            }

            private SolidBrush _bottombarbtnback_sb = null;
            public SolidBrush bottombarbtnback_sb {
                get {
                    if (_bottombarbtnback_sb == null)
                        _bottombarbtnback_sb = new SolidBrush(ower.BottomBarBtnBackNormalColor);
                    return _bottombarbtnback_sb;
                }
            }

            private SolidBrush _bottombarbtnfore_sb = null;
            public SolidBrush bottombarbtnfore_sb {
                get {
                    if (_bottombarbtnfore_sb == null)
                        _bottombarbtnfore_sb = new SolidBrush(ower.BottomBarBtnForeNormalColor);
                    return _bottombarbtnfore_sb;
                }
            }

            private SolidBrush _bottombarbtnbackdisabled_sb = null;
            public SolidBrush bottombarbtnbackdisabled_sb {
                get {
                    if (_bottombarbtnbackdisabled_sb == null)
                        _bottombarbtnbackdisabled_sb = new SolidBrush(ower.BottomBarBtnBackDisabledColor);
                    return _bottombarbtnbackdisabled_sb;
                }
            }

            private SolidBrush _bottombarbtnforedisabled_sb = null;
            public SolidBrush bottombarbtnforedisabled_sb {
                get {
                    if (_bottombarbtnforedisabled_sb == null)
                        _bottombarbtnforedisabled_sb = new SolidBrush(ower.BottomBarBtnForeDisabledColor);
                    return _bottombarbtnforedisabled_sb;
                }
            }

            private SolidBrush _bottombarbtnbackenter_sb = null;
            public SolidBrush bottombarbtnbackenter_sb {
                get {
                    if (_bottombarbtnbackenter_sb == null)
                        _bottombarbtnbackenter_sb = new SolidBrush(ower.BottomBarBtnBackEnterColor);
                    return _bottombarbtnbackenter_sb;
                }
            }

            private SolidBrush _bottombarbtnforeenter_sb = null;
            public SolidBrush bottombarbtnforeenter_sb {
                get {
                    if (_bottombarbtnforeenter_sb == null)
                        _bottombarbtnforeenter_sb = new SolidBrush(ower.BottomBarBtnForeEnterColor);
                    return _bottombarbtnforeenter_sb;
                }
            }

            private Pen _bottombarclockborder_pen = null;
            public Pen bottombarclockborder_pen {
                get {
                    if (_bottombarclockborder_pen == null)
                        _bottombarclockborder_pen = new Pen(ower.BottomBarClockBorderColor, 2);
                    return _bottombarclockborder_pen;
                }
            }

            private SolidBrush _bottombarclockdot_sb = null;
            public SolidBrush bottombarclockdot_sb {
                get {
                    if (_bottombarclockdot_sb == null)
                        _bottombarclockdot_sb = new SolidBrush(ower.BottomBarClockDotColor);
                    return _bottombarclockdot_sb;
                }
            }

            private Pen _bottombarclockhour_pen = null;
            public Pen bottombarclockhour_pen {
                get {
                    if (_bottombarclockhour_pen == null)
                        _bottombarclockhour_pen = new Pen(ower.BottomBarClockHourColor, 1.5f);
                    return _bottombarclockhour_pen;
                }
            }

            private Pen _bottombarclockminute_pen = null;
            public Pen bottombarclockminute_pen {
                get {
                    if (_bottombarclockminute_pen == null)
                        _bottombarclockminute_pen = new Pen(ower.BottomBarClockMinuteColor, 1.5f);
                    return _bottombarclockminute_pen;
                }
            }

            private Pen _bottombarclocksecond_pen = null;
            public Pen bottombarclocksecond_pen {
                get {
                    if (_bottombarclocksecond_pen == null)
                        _bottombarclocksecond_pen = new Pen(ower.BottomBarClockSecondColor, 1f);
                    return _bottombarclocksecond_pen;
                }
            }

            #endregion

            #region 字体

            private Font _topbar_rect_font = null;
            /// <summary>
            /// 顶部工具栏字体
            /// </summary>
            public Font topbar_rect_font {
                get {
                    if (_topbar_rect_font == null)
                        _topbar_rect_font = new Font("微软雅黑", 10);
                    return _topbar_rect_font;
                }
            }

            private Font _date_rect_font = null;
            /// <summary>
            /// 日期面板字体
            /// </summary>
            public Font date_rect_font {
                get {
                    if (_date_rect_font == null)
                        _date_rect_font = new Font("微软雅黑", 10);
                    return _date_rect_font;
                }
            }

            private Font _time_rect_font = null;
            /// <summary>
            /// 时间面板字体
            /// </summary>
            public Font time_rect_font {
                get {
                    if (_time_rect_font == null)
                        _time_rect_font = new Font("微软雅黑", 9);
                    return _time_rect_font;
                }
            }

            private Font _bottom_rect_font = null;
            /// <summary>
            /// 底部工具栏字体
            /// </summary>
            public Font bottom_rect_font {
                get {
                    if (_bottom_rect_font == null)
                        _bottom_rect_font = new Font("微软雅黑", 10);
                    return _bottom_rect_font;
                }
            }

            private Font _bottom_rect_tip_font = null;
            /// <summary>
            /// 底部工具栏提示信息字体
            /// </summary>
            public Font bottom_rect_tip_font {
                get {
                    if (_bottom_rect_tip_font == null)
                        _bottom_rect_tip_font = new Font("微软雅黑", 9f);
                    return _bottom_rect_tip_font;
                }
            }

            #endregion

            /// <summary>
            /// 释放所有画笔、字体
            /// </summary>
            public void ReleaseSolidBrushs() {
                #region 顶部工具栏
                if (_topbarback_sb != null) {
                    _topbarback_sb.Dispose();
                    _topbarback_sb = null;
                }
                if (_topbarbtnfore_sb != null) {
                    _topbarbtnfore_sb.Dispose();
                    _topbarbtnfore_sb = null;
                }
                if (_topbarbtnfore_pen != null) {
                    _topbarbtnfore_pen.Dispose();
                    _topbarbtnfore_pen = null;
                }
                if (_topbarbtnfore_enter_pen != null) {
                    _topbarbtnfore_enter_pen.Dispose();
                    _topbarbtnfore_enter_pen = null;
                }
                #endregion

                #region 日期面板
                if (_dateback_sb != null) {
                    _dateback_sb.Dispose();
                    _dateback_sb = null;
                }
                if (_titlefore_sb != null) {
                    _titlefore_sb.Dispose();
                    _titlefore_sb = null;
                }
                if (_pastfore_sb != null) {
                    _pastfore_sb.Dispose();
                    _pastfore_sb = null;
                }
                if (_normalfore_sb != null) {
                    _normalfore_sb.Dispose();
                    _normalfore_sb = null;
                }
                if (_futurefore_sb != null) {
                    _futurefore_sb.Dispose();
                    _futurefore_sb = null;
                }
                if (_backdisabled_sb != null) {
                    _backdisabled_sb.Dispose();
                    _backdisabled_sb = null;
                }
                if (_foredisabled_sb != null) {
                    _foredisabled_sb.Dispose();
                    _foredisabled_sb = null;
                }
                if (_backselected_sb != null) {
                    _backselected_sb.Dispose();
                    _backselected_sb = null;
                }
                if (_foreselected_sb != null) {
                    _foreselected_sb.Dispose();
                    _foreselected_sb = null;
                }
                if (_backenter_sb != null) {
                    _backenter_sb.Dispose();
                    _backenter_sb = null;
                }

                if (_timecrossline_pen != null) {
                    _timecrossline_pen.Dispose();
                    _timecrossline_pen = null;
                }

                if (_timebackselected_sb != null) {
                    _timebackselected_sb.Dispose();
                    _timebackselected_sb = null;
                }

                if (_timeforenormal_sb != null) {
                    _timeforenormal_sb.Dispose();
                    _timeforenormal_sb = null;
                }
                if (_timeforeselected_sb != null) {
                    _timeforeselected_sb.Dispose();
                    _timeforeselected_sb = null;
                }

                #endregion

                #region 底部工具栏
                if (_bottombarback_sb != null) {
                    _bottombarback_sb.Dispose();
                    _bottombarback_sb = null;
                }
                if (_bottombarborder_pen != null) {
                    _bottombarborder_pen.Dispose();
                    _bottombarborder_pen = null;
                }
                if (_bottombar_tip_sb != null) {
                    _bottombar_tip_sb.Dispose();
                    _bottombar_tip_sb = null;
                }
                if (_bottombarbtnback_sb != null) {
                    _bottombarbtnback_sb.Dispose();
                    _bottombarbtnback_sb = null;
                }
                if (_bottombarbtnfore_sb != null) {
                    _bottombarbtnfore_sb.Dispose();
                    _bottombarbtnfore_sb = null;
                }
                if (_bottombarbtnbackdisabled_sb != null) {
                    _bottombarbtnbackdisabled_sb.Dispose();
                    _bottombarbtnbackdisabled_sb = null;
                }
                if (_bottombarbtnforedisabled_sb != null) {
                    _bottombarbtnforedisabled_sb.Dispose();
                    _bottombarbtnforedisabled_sb = null;
                }
                if (_bottombarbtnbackenter_sb != null) {
                    _bottombarbtnbackenter_sb.Dispose();
                    _bottombarbtnbackenter_sb = null;
                }
                if (_bottombarbtnforeenter_sb != null) {
                    _bottombarbtnforeenter_sb.Dispose();
                    _bottombarbtnforeenter_sb = null;
                }
                if (_bottombarclockborder_pen != null) {
                    _bottombarclockborder_pen.Dispose();
                    _bottombarclockborder_pen = null;
                }
                if (_bottombarclockdot_sb != null) {
                    _bottombarclockdot_sb.Dispose();
                    _bottombarclockdot_sb = null;
                }
                if (_bottombarclockhour_pen != null) {
                    _bottombarclockhour_pen.Dispose();
                    _bottombarclockhour_pen = null;
                }
                if (_bottombarclockminute_pen != null) {
                    _bottombarclockminute_pen.Dispose();
                    _bottombarclockminute_pen = null;
                }
                if (_bottombarclocksecond_pen != null) {
                    _bottombarclocksecond_pen.Dispose();
                    _bottombarclocksecond_pen = null;
                }
                #endregion

                #region 字体
                if (_topbar_rect_font != null) {
                    _topbar_rect_font.Dispose();
                    _topbar_rect_font = null;
                }
                if (_date_rect_font != null) {
                    _date_rect_font.Dispose();
                    _date_rect_font = null;
                }
                if (_time_rect_font != null) {
                    _time_rect_font.Dispose();
                    _time_rect_font = null;
                }
                if (_bottom_rect_font != null) {
                    _bottom_rect_font.Dispose();
                    _bottom_rect_font = null;
                }
                if (_bottom_rect_tip_font != null) {
                    _bottom_rect_tip_font.Dispose();
                    _bottom_rect_tip_font = null;
                }
                #endregion
            }
        }

        /// <summary>
        /// 日期面板
        /// </summary>
        [Description("日期面板")]
        public class DateClass {
            #region 面板

            private TopBarClass topBar;
            /// <summary>
            /// 顶部工具栏面板
            /// </summary>
            [Description("顶部工具栏面板")]
            public TopBarClass TopBar {
                get {
                    if (topBar == null)
                        topBar = new TopBarClass();

                    return topBar;
                }
                set { topBar = value; }
            }

            private YearMainClass yearMain;
            /// <summary>
            /// 年面板
            /// </summary>
            [Description("年面板")]
            public YearMainClass YearMain {
                get {
                    if (yearMain == null)
                        yearMain = new YearMainClass();

                    return yearMain;
                }
                set { yearMain = value; }
            }

            private MonthMainClass monthMain;
            /// <summary>
            /// 月面板
            /// </summary>
            [Description("月面板")]
            public MonthMainClass MonthMain {
                get {
                    if (monthMain == null)
                        monthMain = new MonthMainClass();

                    return monthMain;
                }
                set { monthMain = value; }
            }

            private DayMainClass dayMain;
            /// <summary>
            /// 日面板
            /// </summary>
            [Description("日面板")]
            public DayMainClass DayMain {
                get {
                    if (dayMain == null)
                        dayMain = new DayMainClass();

                    return dayMain;
                }
                set { dayMain = value; }
            }

            private TimeMainClass timeMain;
            /// <summary>
            /// 时间面板
            /// </summary>
            [Description("时间面板")]
            public TimeMainClass TimeMain {
                get {
                    if (timeMain == null)
                        timeMain = new TimeMainClass();

                    return timeMain;
                }
                set { timeMain = value; }
            }

            private BottomBarClass bottomBar;
            /// <summary>
            /// 底部工具栏面板
            /// </summary>
            [Description("底部工具栏面板")]
            public BottomBarClass BottomBar {
                get {
                    if (bottomBar == null)
                        bottomBar = new BottomBarClass();

                    return bottomBar;
                }
                set { bottomBar = value; }
            }

            #endregion

            #region 值存放

            private int _year = 1005;
            /// <summary>
            /// 年份选择(已选择值)
            /// </summary>
            [Description("年份选择(已选择值)")]
            public int year {
                get { return _year; }
                set { _year = value; }
            }

            private int _month = 1;
            /// <summary>
            /// 月份选择(已选择值)
            /// </summary>
            [Description("月份选择(已选择值)")]
            public int month {
                get { return _month; }
                set { _month = value; }
            }

            private int _day = 1;
            /// <summary>
            /// 日选择(已选择值)
            /// </summary>
            [Description("日选择(已选择值)")]
            public int day {
                get { return _day; }
                set { _day = value; }
            }

            private int _hour = 0;
            /// <summary>
            /// 时选择(已选择值)
            /// </summary>
            [Description("时选择(已选择值)")]
            public int hour {
                get { return _hour; }
                set { _hour = value; }
            }

            private int _minute = 0;
            /// <summary>
            /// 分选择(已选择值)
            /// </summary>
            [Description("分选择(已选择值)")]
            public int minute {
                get { return _minute; }
                set { _minute = value; }
            }

            private int _second = 0;
            /// <summary>
            /// 秒选择(已选择值)
            /// </summary>
            [Description("秒选择(已选择值)")]
            public int second {
                get { return _second; }
                set { _second = value; }
            }

            #endregion

            #region 用于显示

            private int _display_year = 1005;
            /// <summary>
            /// 年份选择(用于显示)
            /// </summary>
            [Description("年份选择(用于显示)")]
            public int display_year {
                get { return _display_year; }
                set { _display_year = value; }
            }

            private int _display_month = 1;
            /// <summary>
            /// 月份选择(用于显示)
            /// </summary>
            [Description("月份选择(用于显示)")]
            public int display_month {
                get { return _display_month; }
                set { _display_month = value; }
            }

            private int _display_day = 1;
            /// <summary>
            /// 日选择(用于显示)
            /// </summary>
            [Description("日选择(用于显示)")]
            public int display_day {
                get { return _display_day; }
                set { _display_day = value; }
            }

            private int _display_hour = 0;
            /// <summary>
            /// 时选择(用于显示)
            /// </summary>
            [Description("时选择(用于显示)")]
            public int display_hour {
                get { return _display_hour; }
                set { _display_hour = value; }
            }

            private int _display_minute = 0;
            /// <summary>
            /// 分选择(用于显示)
            /// </summary>
            [Description("分选择(用于显示)")]
            public int display_minute {
                get { return _display_minute; }
                set { _display_minute = value; }
            }

            private int _display_second = 0;
            /// <summary>
            /// 秒选择(用于显示)
            /// </summary>
            [Description("秒选择(用于显示)")]
            public int display_second {
                get { return _display_second; }
                set { _display_second = value; }
            }
            #endregion
        }

        #region 顶部工具栏

        /// <summary>
        /// 顶部工具栏面板
        /// </summary>
        [Description("顶部工具栏面板")]
        public class TopBarClass {
            public Rectangle rect;
            /// <summary>
            /// 顶部工具栏rect
            /// </summary>
            [Description("顶部工具栏rect")]
            public Rectangle Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;
                    rect = value;
                }
            }

            private TopBarItemClass _prev_year_btn;
            /// <summary>
            /// 上一年按钮
            /// </summary>
            [Description("上一年按钮")]
            public TopBarItemClass prev_year_btn {
                get {
                    if (_prev_year_btn == null)
                        _prev_year_btn = new TopBarItemClass();

                    return _prev_year_btn;
                }
                set { _prev_year_btn = value; }
            }

            private TopBarItemClass _prev_month_btn;
            /// <summary>
            /// 上一月按钮
            /// </summary>
            [Description("上一月按钮")]
            public TopBarItemClass prev_month_btn {
                get {
                    if (_prev_month_btn == null)
                        _prev_month_btn = new TopBarItemClass();

                    return _prev_month_btn;
                }
                set { _prev_month_btn = value; }
            }

            private TopBarItemClass _yearscope_btn;
            /// <summary>
            /// 年范围描述
            /// </summary>
            [Description("年范围描述")]
            public TopBarItemClass yearscope_btn {
                get {
                    if (_yearscope_btn == null)
                        _yearscope_btn = new TopBarItemClass();

                    return _yearscope_btn;
                }
                set { _yearscope_btn = value; }
            }

            private TopBarItemClass _monthyear_btn;
            /// <summary>
            /// 月面板年按钮
            /// </summary>
            [Description("月面板年按钮")]
            public TopBarItemClass monthyear_btn {
                get {
                    if (_monthyear_btn == null)
                        _monthyear_btn = new TopBarItemClass();

                    return _monthyear_btn;
                }
                set { _monthyear_btn = value; }
            }

            private TopBarItemClass _month_btn;
            /// <summary>
            /// 月按钮
            /// </summary>
            [Description("月按钮")]
            public TopBarItemClass month_btn {
                get {
                    if (_month_btn == null)
                        _month_btn = new TopBarItemClass();

                    return _month_btn;
                }
                set { _month_btn = value; }
            }

            private TopBarItemClass _year_btn;
            /// <summary>
            /// 年按钮
            /// </summary>
            [Description("年按钮")]
            public TopBarItemClass year_btn {
                get {
                    if (_year_btn == null)
                        _year_btn = new TopBarItemClass();

                    return _year_btn;
                }
                set { _year_btn = value; }
            }

            private TopBarItemClass _next_month_btn;
            /// <summary>
            /// 下一月按钮
            /// </summary>
            [Description("下一月按钮")]
            public TopBarItemClass next_month_btn {
                get {
                    if (_next_month_btn == null)
                        _next_month_btn = new TopBarItemClass();

                    return _next_month_btn;
                }
                set { _next_month_btn = value; }
            }

            private TopBarItemClass _next_year_btn;
            /// <summary>
            /// 下一年按钮
            /// </summary>
            [Description("下一年按钮")]
            public TopBarItemClass next_year_btn {
                get {
                    if (_next_year_btn == null)
                        _next_year_btn = new TopBarItemClass();

                    return _next_year_btn;
                }
                set { _next_year_btn = value; }
            }
        }

        /// <summary>
        /// 顶部工具栏面板选项
        /// </summary>
        [Description("顶部工具栏面板选项")]
        public class TopBarItemClass {
            public Rectangle rect;
            /// <summary>
            /// 顶部工具栏选项rect
            /// </summary>
            [Description("顶部工具栏选项rect")]
            public Rectangle Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;
                    rect = value;
                }
            }

            private bool _ismovedown = false;
            /// <summary>
            ///  顶部工具栏选项是否按下鼠标
            /// </summary>
            [Description("顶部工具栏选项是否按下鼠标")]
            public bool ismovedown {
                get { return _ismovedown; }
                set { _ismovedown = value; }
            }

            private string text;
            /// <summary>
            /// 顶部工具栏选项文本
            /// </summary>
            [Description("顶部工具栏选项文本")]
            public string Text {
                get { return text; }
                set {
                    if (text == value)
                        return;
                    text = value;
                }
            }

            private Point[] lineLeftPointArr;
            /// <summary>
            /// 顶部工具栏选项按钮图形路径
            /// </summary>
            [Description("顶部工具栏选项按钮图形路径")]
            public Point[] LineLeftPointArr {
                get { return lineLeftPointArr; }
                set {
                    if (lineLeftPointArr == value)
                        return;
                    lineLeftPointArr = value;
                }
            }

            private Point[] lineRightPointArr;
            /// <summary>
            /// 顶部工具栏选项按钮图形路径
            /// </summary>
            [Description("顶部工具栏选项按钮图形路径")]
            public Point[] LineRightPointArr {
                get { return lineRightPointArr; }
                set {
                    if (lineRightPointArr == value)
                        return;
                    lineRightPointArr = value;
                }
            }

            private MoveStatuss moveStatus = MoveStatuss.Normal;
            /// <summary>
            /// 顶部工具栏选项鼠标状态
            /// </summary>
            [DefaultValue(MoveStatuss.Normal)]
            [Description("顶部工具栏选项鼠标状态")]
            public MoveStatuss MoveStatus {
                get { return moveStatus; }
                set {
                    if (moveStatus == value)
                        return;
                    moveStatus = value;
                }
            }
        }

        #endregion

        #region 年月日

        /// <summary>
        /// 年面板
        /// </summary>
        [Description("年面板")]
        public class YearMainClass {
            private Rectangle rect = Rectangle.Empty;
            /// <summary>
            /// 面板rect
            /// </summary>
            [Description("年面板rect")]
            public Rectangle Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;
                    rect = value;
                }
            }

            private YearMainItemClass[] _itemArr;
            /// <summary>
            /// 选项列表
            /// </summary>
            [Description("年选项列表")]
            public YearMainItemClass[] itemArr {
                get {
                    if (_itemArr == null) {
                        _itemArr = new YearMainItemClass[12];
                        for (int i = 0; i < _itemArr.Length; i++) {
                            _itemArr[i] = new YearMainItemClass();
                        }
                    }
                    return _itemArr;
                }
                set { _itemArr = value; }
            }

            private int _activeIndex = -2;
            /// <summary>
            /// 激活选项索引(年功能下：-2至14)(年月功能下： -3至14)(年月日功能下：-6至14、-6至15)
            /// </summary>
            [Description("激活选项索引(年功能下：-2至14)(年月功能下： -3至14)(年月日功能下：-6至14、-6至15)")]
            public int activeIndex {
                get { return _activeIndex; }
                set {
                    if (_activeIndex == value)
                        return;
                    _activeIndex = value;
                }
            }
        }
        /// <summary>
        /// 月面板
        /// </summary>
        [Description("月面板")]
        public class MonthMainClass : YearMainClass {
            private MonthMainItemClass[] _itemArr;
            /// <summary>
            /// 选项列表
            /// </summary>
            [Description("年选项列表")]
            public new MonthMainItemClass[] itemArr {
                get {
                    if (_itemArr == null) {
                        _itemArr = new MonthMainItemClass[12];
                        for (int i = 0; i < _itemArr.Length; i++) {
                            _itemArr[i] = new MonthMainItemClass();
                        }
                    }
                    return _itemArr;
                }
                set { _itemArr = value; }
            }

            private int _activeIndex = -3;
            /// <summary>
            /// 激活选项索引(年月功能下： -3至14)(年月日功能下：-6至14、-6至15)
            /// </summary>
            [Description("激活选项索引(年月功能下： -3至14)(年月日功能下：-6至14、-6至15)")]
            public new int activeIndex {
                get { return _activeIndex; }
                set {
                    if (_activeIndex == value)
                        return;
                    _activeIndex = value;
                }
            }
        }
        /// <summary>
        /// 月面板
        /// </summary>
        [Description("月面板")]
        public class DayMainClass : YearMainClass {
            private DayMainItemClass[] _itemArr;
            /// <summary>
            /// 选项列表
            /// </summary>
            [Description("年选项列表")]
            public new DayMainItemClass[] itemArr {
                get {
                    if (_itemArr == null) {
                        _itemArr = new DayMainItemClass[49];
                        for (int i = 0; i < _itemArr.Length; i++) {
                            _itemArr[i] = new DayMainItemClass();
                        }
                    }
                    return _itemArr;
                }
                set { _itemArr = value; }
            }

            private int _activeIndex = -6;
            /// <summary>
            /// 激活选项索引(年月日功能下：-6至-1至7至52)(年月日功时间面板能下：0至4)
            /// </summary>
            [Description("激活选项索引(年月日功能下：-6至-1至7至52)(年月日功时间面板能下：0至4)")]
            public new int activeIndex {
                get { return _activeIndex; }
                set {
                    if (_activeIndex == value)
                        return;
                    _activeIndex = value;
                }
            }
        }
        /// <summary>
        /// 年面板选项
        /// </summary>
        [Description("年面板选项")]
        public class YearMainItemClass {
            private Rectangle rect = Rectangle.Empty;
            /// <summary>
            /// 选项rect
            /// </summary>
            [Description("选项rect")]
            public Rectangle Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;
                    rect = value;
                }
            }

            private bool _ismovedown = false;
            /// <summary>
            ///  底部工具栏选项是否按下鼠标
            /// </summary>
            [Description("底部工具栏选项是否按下鼠标")]
            public bool ismovedown {
                get { return _ismovedown; }
                set { _ismovedown = value; }
            }

            private DateTime value;
            /// <summary>
            /// 选项值
            /// </summary>
            [Description("选项值")]
            public DateTime Value {
                get { return value; }
                set {
                    if (this.value == value)
                        return;
                    this.value = value;
                }
            }

            private string text = "";
            /// <summary>
            /// 选项文本
            /// </summary>
            [DefaultValue("")]
            [Description("选项文本")]
            public string Text {
                get { return text; }
                set {
                    if (text == value)
                        return;
                    text = value;
                }
            }

            private MoveStatuss moveStatus = MoveStatuss.Normal;
            /// <summary>
            /// 选项鼠标状态
            /// </summary>
            [DefaultValue(MoveStatuss.Normal)]
            [Description("选项鼠标状态")]
            public MoveStatuss MoveStatus {
                get { return moveStatus; }
                set {
                    if (moveStatus == value)
                        return;
                    moveStatus = value;
                }
            }

            private DateItemTypes dateItemType = DateItemTypes.Normal;
            /// <summary>
            /// 日期选项类型
            /// </summary>
            [DefaultValue(MoveStatuss.Normal)]
            [Description("日期选项类型")]
            public DateItemTypes DateItemType {
                get { return dateItemType; }
                set {
                    if (dateItemType == value)
                        return;
                    dateItemType = value;
                }
            }
        }
        /// <summary>
        /// 月面板选项
        /// </summary>
        [Description("月面板选项")]
        public class MonthMainItemClass : YearMainItemClass {

        }
        /// <summary>
        /// 日面板选项
        /// </summary>
        [Description("日面板选项")]
        public class DayMainItemClass : YearMainItemClass {

        }

        #endregion

        #region 时间

        /// <summary>
        /// 时间面板
        /// </summary>
        [Description("时间面板")]
        public class TimeMainClass {
            private Rectangle topBarRect = Rectangle.Empty;
            /// <summary>
            ///  时间面板顶部rect
            /// </summary>
            [Description("时间面板顶部rect")]
            public Rectangle TopBarRect {
                get { return topBarRect; }
                set { topBarRect = value; }
            }

            private Rectangle rect = Rectangle.Empty;
            /// <summary>
            ///  时间面板rect
            /// </summary>
            [Description("时间面板rect")]
            public Rectangle Rect {
                get { return rect; }
                set { rect = value; }
            }


            private TimeMainHourArea hourArea = new TimeMainHourArea();
            /// <summary>
            /// 时间面板时区域
            /// </summary>
            [Description("时间面板时区域")]
            public TimeMainHourArea HourArea {
                get { return hourArea; }
                set { hourArea = value; }
            }

            private TimeMainMinuteArea minuteArea = new TimeMainMinuteArea();
            /// <summary>
            /// 时间面板分区域
            /// </summary>
            [Description("时间面板分区域")]
            public TimeMainMinuteArea MinuteArea {
                get { return minuteArea; }
                set { minuteArea = value; }
            }

            private TimeMainSecondArea secondArea = new TimeMainSecondArea();
            /// <summary>
            /// 时间面板秒区域
            /// </summary>
            [Description("时间面板秒区域")]
            public TimeMainSecondArea SecondArea {
                get { return secondArea; }
                set { secondArea = value; }
            }

        }
        /// <summary>
        /// 时间面板时区域
        /// </summary>
        [Description("时间面板时区域")]
        public class TimeMainHourArea {
            private RectangleF rect = Rectangle.Empty;
            /// <summary>
            ///  区域Rect
            /// </summary>
            [Description("区域Rect")]
            public RectangleF Rect {
                get { return rect; }
                set { rect = value; }
            }

            private bool _ismovedown = false;
            /// <summary>
            ///  区域是否按下鼠标
            /// </summary>
            [Description("区域鼠标按下的坐标")]
            public bool ismovedown {
                get { return _ismovedown; }
                set { _ismovedown = value; }
            }

            private Point _movedownpoint = Point.Empty;
            /// <summary>
            ///  区域鼠标按下的坐标
            /// </summary>
            [Description("区域鼠标按下的坐标")]
            public Point movedownpoint {
                get { return _movedownpoint; }
                set { _movedownpoint = value; }
            }

            private TimeMainHourItemClass[] _itemArr;
            /// <summary>
            /// 区域选项列表
            /// </summary>
            [Description("区域选项列表")]
            public TimeMainHourItemClass[] itemArr {
                get {
                    if (_itemArr == null) {
                        _itemArr = new TimeMainHourItemClass[24];
                        for (int i = 0; i < _itemArr.Length; i++) {
                            _itemArr[i] = new TimeMainHourItemClass() { Value = i, Text = i.ToString().PadLeft(2, '0') };
                        }
                    }

                    return _itemArr;
                }
                set { _itemArr = value; }
            }

            private MoveStatuss moveStatus;
            /// <summary>
            /// 区域选项鼠标状态
            /// </summary>
            [Description("区域选项鼠标状态")]
            public MoveStatuss MoveStatus {
                get { return moveStatus; }
                set { moveStatus = value; }
            }

            private VerticalScroll _verticalScroll = new VerticalScroll();
            /// <summary>
            /// 区域垂直滚动条
            /// </summary>
            [Description("区域垂直滚动条")]
            public VerticalScroll verticalScroll {
                get { return _verticalScroll; }
                set { _verticalScroll = value; }
            }
        }
        /// <summary>
        /// 时间面板分区域
        /// </summary>
        [Description("时间面板分区域")]
        public class TimeMainMinuteArea : TimeMainHourArea {

            private TimeMainMinuteItemClass[] _itemArr;
            /// <summary>
            /// 区域选项列表
            /// </summary>
            [Description("区域选项列表")]
            public new TimeMainMinuteItemClass[] itemArr {
                get {
                    if (_itemArr == null) {
                        _itemArr = new TimeMainMinuteItemClass[60];
                        for (int i = 0; i < _itemArr.Length; i++) {
                            _itemArr[i] = new TimeMainMinuteItemClass() { Value = i, Text = i.ToString().PadLeft(2, '0') };
                        }
                    }

                    return _itemArr;
                }
                set { _itemArr = value; }
            }

        }
        /// <summary>
        /// 时间面板分区域
        /// </summary>
        [Description("时间面板分区域")]
        public class TimeMainSecondArea : TimeMainHourArea {

            private TimeMainSecondItemClass[] _itemArr;
            /// <summary>
            /// 区域选项列表
            /// </summary>
            [Description("区域选项列表")]
            public new TimeMainSecondItemClass[] itemArr {
                get {
                    if (_itemArr == null) {
                        _itemArr = new TimeMainSecondItemClass[60];
                        for (int i = 0; i < _itemArr.Length; i++) {
                            _itemArr[i] = new TimeMainSecondItemClass() { Value = i, Text = i.ToString().PadLeft(2, '0') };
                        }
                    }

                    return _itemArr;
                }
                set { _itemArr = value; }
            }

        }
        /// <summary>
        /// 时间面板时选项
        /// </summary>
        [Description("时间面板时选项")]
        public class TimeMainHourItemClass {
            private Rectangle rect = Rectangle.Empty;
            /// <summary>
            /// 选项rect
            /// </summary>
            [Description("选项rect")]
            public Rectangle Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;
                    rect = value;
                }
            }

            private bool _ismovedown = false;
            /// <summary>
            ///  选项是否按下鼠标
            /// </summary>
            [Description("选项鼠标按下的坐标")]
            public bool ismovedown {
                get { return _ismovedown; }
                set { _ismovedown = value; }
            }

            public int value;
            /// <summary>
            /// 选项值
            /// </summary>
            [Description("选项值")]
            public int Value {
                get { return value; }
                set {
                    if (this.value == value)
                        return;
                    this.value = value;
                }
            }

            private string text = "";
            /// <summary>
            /// 选项文本
            /// </summary>
            [DefaultValue("")]
            [Description("选项文本")]
            public string Text {
                get { return text; }
                set {
                    if (text == value)
                        return;
                    text = value;
                }
            }

        }
        /// <summary>
        /// 时间面板分选项
        /// </summary>
        [Description("时间面板分选项")]
        public class TimeMainMinuteItemClass : TimeMainHourItemClass {

        }
        /// <summary>
        /// 时间面板秒选项
        /// </summary>
        [Description("时间面板秒选项")]
        public class TimeMainSecondItemClass : TimeMainHourItemClass {

        }
        /// <summary>
        /// 垂直滚动条
        /// </summary>
        [Description("垂直滚动条")]
        public class VerticalScroll {
            #region 属性

            /// <summary>
            /// 滚动条背景
            /// </summary>
            public ScrollClass scrollBack = new ScrollClass();
            [Description("滚动条背景")]
            public ScrollClass ScrollBack {
                get { return scrollBack; }
                set { scrollBack = value; }
            }

            private ScrollClass scrollSlide = new ScrollClass();
            /// <summary>
            /// 滚动条滑块
            /// </summary>
            [Description("滚动条滑块")]
            public ScrollClass ScrollSlide {
                get { return scrollSlide; }
                set { scrollSlide = value; }
            }

            public RectangleF displayRect = RectangleF.Empty;
            /// <summary>
            /// 内容显示区rect
            /// </summary>
            [Description("内容显示区rect")]
            public RectangleF DisplayRect {
                get { return displayRect; }
                set { displayRect = value; }
            }

            public RectangleF contentRect = RectangleF.Empty;
            /// <summary>
            /// 内容真实区rect
            /// </summary>
            [Description("内容真实区rect")]
            public RectangleF ContentRect {
                get { return contentRect; }
                set { contentRect = value; }
            }

            #endregion

            #region 公开方法

            /// <summary>
            /// 判断是否需要更新滚动条UI根据滚动条滑块偏移量
            /// </summary>
            /// <param name="offset">滚动条滑块偏移量</param>
            /// <returns>是否要刷新</returns>
            public bool IsResetScroll(int offset) {
                float y = ScrollSlide.Rect.Y + offset;
                if (y < ScrollBack.Rect.Y)
                    y = ScrollBack.Rect.Y;
                if (y > ScrollBack.Rect.Bottom - ScrollSlide.Rect.Height)
                    y = ScrollBack.Rect.Bottom - ScrollSlide.Rect.Height;

                if (ScrollSlide.Rect.Y != y) {
                    ScrollSlide.Rect = new RectangleF(ScrollSlide.Rect.X, y, ScrollSlide.Rect.Width, ScrollSlide.Rect.Height);
                    return true;
                } else {
                    return false;
                }
            }

            #endregion

            #region 类

            /// <summary>
            /// 滚动条选项
            /// </summary>
            [Description("滚动条选项")]
            public class ScrollClass {
                private RectangleF rect = RectangleF.Empty;
                /// <summary>
                /// 选项rect
                /// </summary>
                [Description("选项rect")]
                public RectangleF Rect {
                    get { return rect; }
                    set { rect = value; }
                }

                private bool _ismovedown = false;
                /// <summary>
                ///  选项是否按下鼠标
                /// </summary>
                [Description("选项鼠标按下的坐标")]
                public bool ismovedown {
                    get { return _ismovedown; }
                    set { _ismovedown = value; }
                }

                private Point _movedownpoint = Point.Empty;
                /// <summary>
                ///  选项鼠标按下的坐标
                /// </summary>
                [Description("选项鼠标按下的坐标")]
                public Point movedownpoint {
                    get { return _movedownpoint; }
                    set { _movedownpoint = value; }
                }

                private MoveStatuss moveStatus = MoveStatuss.Normal;
                /// <summary>
                /// 选项鼠标状态
                /// </summary>
                [DefaultValue(MoveStatuss.Normal)]
                [Description("选项鼠标状态")]
                public MoveStatuss MoveStatus {
                    get { return moveStatus; }
                    set {
                        if (moveStatus == value)
                            return;
                        moveStatus = value;
                    }
                }
            }

            #endregion
        }

        #endregion

        #region 底部工具栏

        /// <summary>
        /// 底部工具栏面板
        /// </summary>
        [Description("底部工具栏面板")]
        public class BottomBarClass {
            private Rectangle rect;
            /// <summary>
            /// 底部工具栏rect
            /// </summary>
            [Description("底部工具栏rect")]
            public Rectangle Rect {
                get { return rect; }
                set { rect = value; }
            }

            private BottomBarItemClass _bottombar_minmaxborder_lab;
            /// <summary>
            /// 底部工具栏最小时间最大时间线
            /// </summary>
            [Description("底部工具栏最小时间最大时间线")]
            public BottomBarItemClass bottombar_minmaxborder_lab {
                get {
                    if (_bottombar_minmaxborder_lab == null)
                        _bottombar_minmaxborder_lab = new BottomBarItemClass() { Text = "", MoveStatus = MoveStatuss.Normal };

                    return _bottombar_minmaxborder_lab;
                }
                set { _bottombar_minmaxborder_lab = value; }
            }

            private BottomBarItemClass _bottombar_mindate_lab;
            /// <summary>
            /// 底部工具栏最小时间
            /// </summary>
            [Description("底部工具栏最小时间")]
            public BottomBarItemClass bottombar_mindate_lab {
                get {
                    if (_bottombar_mindate_lab == null)
                        _bottombar_mindate_lab = new BottomBarItemClass() { Text = "", MoveStatus = MoveStatuss.Normal };

                    return _bottombar_mindate_lab;
                }
                set { _bottombar_mindate_lab = value; }
            }

            private BottomBarItemClass _bottombar_maxdate_lab;
            /// <summary>
            /// 底部工具栏最大时间
            /// </summary>
            [Description("底部工具栏最大时间")]
            public BottomBarItemClass bottombar_maxdate_lab {
                get {
                    if (_bottombar_maxdate_lab == null)
                        _bottombar_maxdate_lab = new BottomBarItemClass() { Text = "", MoveStatus = MoveStatuss.Normal };

                    return _bottombar_maxdate_lab;
                }
                set { _bottombar_maxdate_lab = value; }
            }

            private BottomBarItemClass _bottombar_time_btn;
            /// <summary>
            /// 底部工具栏时间按钮
            /// </summary>
            [Description("底部工具栏时间按钮")]
            public BottomBarItemClass bottombar_time_btn {
                get {
                    if (_bottombar_time_btn == null)
                        _bottombar_time_btn = new BottomBarItemClass() { Text = "时间", MoveStatus = MoveStatuss.Normal };

                    return _bottombar_time_btn;
                }
                set { _bottombar_time_btn = value; }
            }

            private BottomBarItemClass _bottombar_clear_btn;
            /// <summary>
            /// 底部工具栏清除按钮
            /// </summary>
            [Description("底部工具栏清除按钮")]
            public BottomBarItemClass bottombar_clear_btn {
                get {
                    if (_bottombar_clear_btn == null)
                        _bottombar_clear_btn = new BottomBarItemClass() { Text = "清除", MoveStatus = MoveStatuss.Normal };

                    return _bottombar_clear_btn;
                }
                set { _bottombar_clear_btn = value; }
            }

            private BottomBarItemClass _bottombar_now_btn;
            /// <summary>
            /// 底部工具栏现在按钮
            /// </summary>
            [Description("底部工具栏现在按钮")]
            public BottomBarItemClass bottombar_now_btn {
                get {
                    if (_bottombar_now_btn == null)
                        _bottombar_now_btn = new BottomBarItemClass() { Text = "现在", MoveStatus = MoveStatuss.Normal };

                    return _bottombar_now_btn;
                }
                set { _bottombar_now_btn = value; }
            }

            private BottomBarItemClass _bottombar_confirm_btn;
            /// <summary>
            /// 底部工具栏确认按钮
            /// </summary>
            [Description("底部工具栏确认按钮")]
            public BottomBarItemClass bottombar_confirm_btn {
                get {
                    if (_bottombar_confirm_btn == null)
                        _bottombar_confirm_btn = new BottomBarItemClass() { Text = "确认", MoveStatus = MoveStatuss.Normal };

                    return _bottombar_confirm_btn;
                }
                set { _bottombar_confirm_btn = value; }
            }

        }

        /// <summary>
        /// 底部工具栏面板选项
        /// </summary>
        [Description("底部工具栏面板选项")]
        public class BottomBarItemClass {
            private Rectangle rect;
            /// <summary>
            /// 底部工具栏选项rect
            /// </summary>
            [Description("底部工具栏选项rect")]
            public Rectangle Rect {
                get { return rect; }
                set {
                    if (rect == value)
                        return;
                    rect = value;
                }
            }

            private bool _ismovedown = false;
            /// <summary>
            ///  底部工具栏选项是否按下鼠标
            /// </summary>
            [Description("底部工具栏选项是否按下鼠标")]
            public bool ismovedown {
                get { return _ismovedown; }
                set { _ismovedown = value; }
            }

            private string text;
            /// <summary>
            ///底部工具栏选项文本
            /// </summary>
            [Description("底部工具栏选项文本")]
            public string Text {
                get { return text; }
                set {
                    if (text == value)
                        return;
                    text = value;
                }
            }

            private Point[] linePointArr;
            /// <summary>
            /// 底部工具栏选项按钮图形路径
            /// </summary>
            [Description("底部工具栏选项按钮图形路径")]
            public Point[] LinePointArr {
                get { return linePointArr; }
                set {
                    if (linePointArr == value)
                        return;
                    linePointArr = value;
                }
            }

            private MoveStatuss moveStatus = MoveStatuss.Normal;
            /// <summary>
            /// 底部工具栏选项鼠标状态
            /// </summary>
            [DefaultValue(MoveStatuss.Normal)]
            [Description("底部工具栏选项鼠标状态")]
            public MoveStatuss MoveStatus {
                get { return moveStatus; }
                set {
                    if (moveStatus == value)
                        return;
                    moveStatus = value;
                }
            }

            private BottomBarItemStatuss itemStatus = BottomBarItemStatuss.Normal;
            /// <summary>
            /// 底部工具栏按钮状态类型
            /// </summary>
            [DefaultValue(BottomBarItemStatuss.Normal)]
            [Description("底部工具栏按钮状态类型")]
            public BottomBarItemStatuss ItemStatus {
                get { return itemStatus; }
                set {
                    if (itemStatus == value)
                        return;
                    itemStatus = value;
                }
            }
        }

        #endregion

        #region 事件参数

        /// <summary>
        /// 顶部工具栏选项单击事件参数
        /// </summary>
        [Description("顶部工具栏选项单击事件参数")]
        public class TopBarIiemEventArgs : EventArgs {
            /// <summary>
            ///顶部工具栏选项文本
            /// </summary>
            [Description("时间面板选项文本")]
            public string Text { get; set; }
        }

        /// <summary>
        /// 年选项单击事件参数
        /// </summary>
        [Description("年选项单击事件参数")]
        public class YearMainItemEventArgs : EventArgs {
            /// <summary>
            /// 年选项
            /// </summary>
            [Description("年选项")]
            public YearMainItemClass Item { get; set; }
        }

        /// <summary>
        /// 月选项单击事件参数
        /// </summary>
        [Description("月选项单击事件参数")]
        public class MonthMainItemEventArgs : EventArgs {
            /// <summary>
            /// 月选项
            /// </summary>
            [Description("月选项")]
            public MonthMainItemClass Item { get; set; }
        }

        /// <summary>
        /// 日选项单击事件参数
        /// </summary>
        [Description("日选项单击事件参数")]
        public class DayMainItemEventArgs : EventArgs {
            /// <summary>
            /// 日选项
            /// </summary>
            [Description("日选项")]
            public DayMainItemClass Item { get; set; }
        }

        /// <summary>
        /// 时间面板时选项单击事件参数
        /// </summary>
        [Description("时间面板时选项单击事件参数")]
        public class TimeMainHourEventArgs : EventArgs {
            /// <summary>
            /// 选项值
            /// </summary>
            [Description("选项值")]
            public int Value { get; set; }

            /// <summary>
            ///选项文本
            /// </summary>
            [Description("选项文本")]
            public string Text { get; set; }
        }

        /// <summary>
        /// 时间面板分选项单击事件参数
        /// </summary>
        [Description("时间面板分选项单击事件参数")]
        public class TimeMainMinuteEventArgs : TimeMainHourEventArgs {

        }

        /// <summary>
        /// 时间面板秒选项单击事件参数
        /// </summary>
        [Description("时间面板秒选项单击事件参数")]
        public class TimeMainSecondEventArgs : TimeMainHourEventArgs {

        }

        /// <summary>
        /// 底部工具栏选项单击事件参数
        /// </summary>
        [Description("底部工具栏选项单击事件参数")]
        public class BottomBarIiemEventArgs : EventArgs {
            /// <summary>
            ///底部工具栏选项文本
            /// </summary>
            [Description("底部工具栏选项文本")]
            public string Text { get; set; }
        }

        /// <summary>
        /// 日期值更改事件参数
        /// </summary>
        [Description("日期值更改事件参数")]
        public class DateValueChangedEventArgs : EventArgs {
            /// <summary>
            /// 更改前日期
            /// </summary>
            [Description("更改前日期")]
            public DateTime? OldDateValue { get; set; }
            /// <summary>
            /// 更改后日期
            /// </summary>
            [Description("更改后日期")]
            public DateTime? NewDateValue { get; set; }
        }

        /// <summary>
        /// 显示功能类型更改事件参数
        /// </summary>
        [Description("显示功能类型更改事件参数")]
        public class DateDisplayTypeChangedEventArgs : EventArgs {
            /// <summary>
            /// 更改前显示功能类型
            /// </summary>
            [Description("更改前日期")]
            public DateDisplayTypes OldDateDisplayType { get; set; }
            /// <summary>
            /// 更改后显示功能类型
            /// </summary>
            [Description("更改后日期")]
            public DateDisplayTypes NewDateDisplayType { get; set; }
        }

        #endregion

        #endregion

        #region 枚举

        /// <summary>
        /// 显示功能类型
        /// </summary>
        [Description("显示功能类型")]
        public enum DateDisplayTypes {
            /// <summary>
            /// 年
            /// </summary>
            Year,
            /// <summary>
            /// 年月
            /// </summary>
            YearMonth,
            /// <summary>
            /// 年月日
            /// </summary>
            YearMonthDay,
            /// <summary>
            /// 年月日时
            /// </summary>
            YearMonthDayHour,
            /// <summary>
            /// 年月日时分
            /// </summary>
            YearMonthDayHourMinute,
            /// <summary>
            /// 年月日时分秒
            /// </summary>
            YearMonthDayHourMinuteSecond
        }

        /// <summary>
        /// 在指定显示功能类型下面板显示状态
        /// </summary>
        [Browsable(false)]
        [Description("在指定显示功能类型下面板显示状态")]
        public enum DateDisplayStatuss {
            /// <summary>
            /// 功能默认面板【年面板->年】【年月面板->月】【年月日面板->日】【年月日时间面板->日】
            /// </summary>
            Default,
            /// <summary>
            /// 年月功能中(年面板)
            /// </summary>
            YearMonth_Year,
            /// <summary>
            /// 年月日功能中(月面板)
            /// </summary>
            YearMonthDay_Month,
            /// <summary>
            /// 年月日功能中(年面板)
            /// </summary>
            YearMonthDay_Year,
            /// <summary>
            /// 年月日功能中(时间面板)
            /// </summary>
            YearMonthDay_Time
        }

        /// <summary>
        /// 选项的鼠标状态
        /// </summary>
        [Description("选项的鼠标状态")]
        public enum MoveStatuss {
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
        /// 日期选项类型
        /// </summary>
        [Description("日期选项类型")]
        public enum DateItemTypes {
            /// <summary>
            /// 标题
            /// </summary>
            Title,
            /// <summary>
            /// 过期日期
            /// </summary>
            Past,
            /// <summary>
            /// 正常日期
            /// </summary>
            Normal,
            /// <summary>
            /// 未来日期
            /// </summary>
            Future,
            /// <summary>
            /// 禁用
            /// </summary>
            Disabled
        }

        /// <summary>
        /// 底部工具栏按钮状态类型
        /// </summary>
        [Description("底部工具栏按钮状态类型")]
        public enum BottomBarItemStatuss {
            /// <summary>
            /// 正常
            /// </summary>
            Normal,
            /// <summary>
            /// 禁用
            /// </summary>
            Disabled
        }

        /// <summary>
        /// 键盘方向键使激活索引偏移类型
        /// </summary>
        [Description("键盘方向键使激活索引偏移类型")]
        public enum KeyOffsetTypes {
            /// <summary>
            /// 左
            /// </summary>
            Left,
            /// <summary>
            /// 右
            /// </summary>
            Right,
            /// <summary>
            /// 上
            /// </summary>
            Up,
            /// <summary>
            /// 下
            /// </summary>
            Down
        }

        #endregion
    }

}
