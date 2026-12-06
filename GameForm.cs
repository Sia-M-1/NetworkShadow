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
    public partial class GameForm : Form
    {
        public GameForm()
        {
            InitializeComponent();
            SoundButton.Apply(buttonSound); 
            buttonSound.Location = new Point(ClientSize.Width - buttonSound.Width - 10, 10); 
            Resize += GameForm_Resize;
        }

        private void GameForm_Resize(object sender, EventArgs e) 
        { 
            buttonSound.Location = new Point(ClientSize.Width - buttonSound.Width - 10, 10); 
        }

        private void GameForm_Load(object sender, EventArgs e)
        {

        }

        private void buttonSound_Click(object sender, EventArgs e)
        {

        }
    }
}

