using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetworkShadow
{
    public partial class NetworkShadow : Form
    {
        private Image _startNormal; 
        private Image _startPressed; 
        private Image _exitNormal; 
        private Image _exitPressed;
        public NetworkShadow()
        {
            InitializeComponent();

            _startNormal = Properties.Resources.start; 
            _startPressed = Properties.Resources.start_press; 
            _exitNormal = Properties.Resources.exit; 
            _exitPressed = Properties.Resources.exit_press;

            SoundButton.Init(Properties.Resources.sound, Properties.Resources.no_sound); 
            SoundButton.Apply(Audio);

            // Начальное состояние кнопок звука, запуска и выхода 
            Start.BackgroundImage = _startNormal; 
            Start.BackgroundImageLayout = ImageLayout.Zoom; 
            Start.FlatStyle = FlatStyle.Flat; 
            Start.FlatAppearance.BorderSize = 0; 

            Exit.BackgroundImage = _exitNormal; 
            Exit.BackgroundImageLayout = ImageLayout.Zoom; 
            Exit.FlatStyle = FlatStyle.Flat; 
            Exit.FlatAppearance.BorderSize = 0;

            // Подмена картинок при нажатии/отпускании
            Start.MouseDown += Start_MouseDown; 
            Start.MouseUp += Start_MouseUp; 
            Start.MouseLeave += Start_MouseLeave; 

            Exit.MouseDown += Exit_MouseDown;
            Exit.MouseUp += Exit_MouseUp; 
            Exit.MouseLeave += Exit_MouseLeave;                                                                                                          // Exit.MouseUp += Exit_MouseUp;
                                                                                                                                                                                       // Exit.MouseLeave += Exit_MouseLeave;
        }

        private void Form1_Load(object sender, EventArgs e)
        {

        }

        private void button3_Click(object sender, EventArgs e)
        {
        }


        private void Start_MouseDown(object sender, MouseEventArgs e)
        {
            Start.BackgroundImage = _startPressed;
        }

        private void Start_MouseUp(object sender, MouseEventArgs e)
        {
            Start.BackgroundImage = _startNormal;
        }

        private void Start_MouseLeave(object sender, EventArgs e)
        {
            Start.BackgroundImage = _startNormal;
        }
        private void Start_Click(object sender, EventArgs e)
        {
            this.Hide(); 
            new Form2().Show();
        }

        private void Exit_MouseDown(object sender, MouseEventArgs e)
        {
            Exit.BackgroundImage = _exitPressed;
        }

        private void Exit_MouseUp(object sender, MouseEventArgs e)
        {
            Exit.BackgroundImage = _exitNormal;
        }

        private void Exit_MouseLeave(object sender, EventArgs e)
        {
            Exit.BackgroundImage = _exitNormal;
        }

        private void Exit_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }
    }
}
