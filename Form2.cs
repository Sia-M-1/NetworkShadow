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
    public partial class Form2 : Form
    {
        public Form2()
        {
            InitializeComponent();
        }

        private void Form2_Load(object sender, EventArgs e)
        {
            SoundButton.Apply(buttonSound);
            buttonSound.Location = new Point(this.ClientSize.Width - buttonSound.Width - 10, 10); 
            this.Resize += Form2_Resize;

            buttonBack.Location = new Point(10, 10); 
            buttonBack.Click += buttonBack_Click;

            // Сохранения — до трёх listBoxSaves.Items.Clear();
            listBoxSaves.Items.Add("Сохранение 1");
            listBoxSaves.Items.Add("Сохранение 2");
            listBoxSaves.Items.Add("Сохранение 3");
            listBoxSaves.SelectedIndex = 0;

            // Сложность
            comboBoxDifficulty.Items.Clear(); 
            comboBoxDifficulty.Items.Add("Джуниор"); 
            comboBoxDifficulty.Items.Add("Мддл"); 
            comboBoxDifficulty.SelectedIndex = 0;

            // «Начать» — внизу по центру
            buttonStart.Location = new Point( 
                (this.ClientSize.Width - buttonStart.Width) / 2, 
                this.ClientSize.Height - buttonStart.Height - 40); 
            buttonStart.Click += buttonStart_Click;
        }
        private void Form2_Resize(object sender, EventArgs e) 
        { 
            buttonSound.Location = new Point(this.ClientSize.Width - buttonSound.Width - 10, 10); 
            buttonStart.Location = new Point(
                (this.ClientSize.Width - buttonStart.Width) / 2, 
                this.ClientSize.Height - buttonStart.Height - 40); 
        }

        private void buttonBack_Click(object sender, EventArgs e) 
        { 
            this.Hide(); 
            new NetworkShadow().Show(); 
        }

        private void buttonStart_Click(object sender, EventArgs e) 
        {
            this.Hide(); 
            new GameForm().Show(); 
        }
    }
}

