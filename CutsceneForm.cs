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
        => scene == "cutscene_0" ? 7
         : scene == "cutscene_1" ? 4
         : scene == "cutscene_2" ? 4
         : scene == "cutscene_3" ? 4
         : scene == "cutscene_4" ? 7
         : scene == "cutscene_5" ? 4      // ← 4, не 7 (ты сказала: у шестой — 4 изображения)
         : 1;
        private Image GetFrame(int frame)
        {
            string suffix = _scene == "cutscene_3" ? "_lvl3"
                : _scene == "cutscene_2" ? "_lvl2"
                : _scene == "cutscene_1" ? "_lvl1"
                : _scene == "cutscene_4" ? "_lvl4"
                : _scene == "cutscene_5" ? "_lvl5"     // ← уровень 6 (после уровня 5) — 7 кадров scene1_lvl5…scene7_lvl5
                : "_lvl0";
            string resourceName = "scene" + (frame + 1) + suffix;
            return (Image)Properties.Resources.ResourceManager.GetObject(resourceName)
                ?? (Image)Properties.Resources.ResourceManager.GetObject("scene1_lvl0");
        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {

        }
    }
}
