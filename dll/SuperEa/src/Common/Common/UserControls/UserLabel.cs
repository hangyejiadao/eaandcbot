using System.Windows.Forms;

namespace Common.UserControls
{
    public partial class UserLabel : UserControl
    {
        public UserLabel()
        {
            InitializeComponent();
        }


        public string LabelText { get; set; }


        protected override void OnPaint(PaintEventArgs e)
        {
            this.label1.Text = LabelText;
            base.OnPaint(e);
        }
    }
}
