using System;
using System.Drawing;
using System.Windows.Forms;

namespace NetworkShadow
{
    public partial class CutsceneForm : Form
    {
        private readonly string _scene;
        private int _frame = 0;
        private readonly Timer _timer = new Timer { Interval = 1200 };
        public CutsceneForm(string scene)
        {
            _scene = scene;
            InitializeComponent();
            _timer.Tick += Timer_Tick;
        }

        private void CutsceneForm_Load(object sender, EventArgs e)
        {
            pictureBox1.Image = GetFrame(_frame);
            _timer.Start();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            _frame++;
            if (_frame >= FrameCountFor(_scene))
            {
                _timer.Stop();
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                pictureBox1.Image = GetFrame(_frame);
            }
        }

        // Первая кат-сцена (lvl0) — 7 кадров. Остальные — по 1, пока не заполним.
        private static int FrameCountFor(string scene)
            => scene == "cutscene_0" ? 7 : 1;

        // Имя ресурса собирается по алгоритму: scene{N}_lvl0, N = кадр + 1.
        // Кадр 0 → scene1_lvl0, кадр 6 → scene7_lvl0.
        private Image GetFrame(int frame)
        {
            string resourceName = "scene" + (frame + 1) + "_lvl0";
            return (Image)Properties.Resources.ResourceManager.GetObject(resourceName);
        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {

        }
    }
}
