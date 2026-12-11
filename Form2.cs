using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO;   // нужен для File.Exists в списке (если в GameForm.cs уже есть в том же проекте — в Form2 нужен свой)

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

            // Сохранения — из реальных файлов, не заглушки (файл есть → что сохранено; нет → пусто)
            listBoxSaves.Items.Clear();
            for (int i = 1; i <= 3; i++)
                listBoxSaves.Items.Add(File.Exists(SaveData.PathFor(i))
                    ? "Сохранение " + i + " — " + SaveData.LoadDifficulty(i) + ", уровень " + SaveData.LoadLevel(i)
                    : "Сохранение " + i + " — пусто");
            listBoxSaves.SelectedIndex = 0;

            // Подписка ПОСЛЕ заполнения и SelectedIndex=0 — не до.
            // Иначе при открытии Form2 сразу вызовется загрузка (SelectedIndexChanged на =0),
            // и «Сохранение 1» само откроет GameForm при старте меню, без клика.
            listBoxSaves.SelectedIndexChanged += listBoxSaves_SelectedIndexChanged;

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
            // buttonBack при ресайзе не двигался — добавлено (в прошлом файле не было)
            buttonBack.Location = new Point(10, 10);
        }

        private void buttonBack_Click(object sender, EventArgs e)
        {
            this.Hide();
            new NetworkShadow().Show();
        }

        // «Начать» — новая игра: уровень 1, сложность из комбобокса. НЕ загрузка.
        private void buttonStart_Click(object sender, EventArgs e)
        {
            this.Hide();
            new GameForm(comboBoxDifficulty.SelectedItem?.ToString() ?? "Джуниор", 1).Show();
        }

        // Клик по строке списка = продолжить из файла, а не «выбрать слот для записи».
        // Запись — только через стрелку в GameForm (первый свободный → слот 1), не отсюда.
        private void listBoxSaves_SelectedIndexChanged(object sender, EventArgs e)
        {
            int slot = listBoxSaves.SelectedIndex + 1;   // 0..2 → 1..3
            var loaded = SaveData.Load(slot);
            if (loaded == null) return;                  // «пусто» — клик по пустому слоту ничего не делает
            this.Hide();
            new GameForm(loaded.Value.difficulty, loaded.Value.level).Show();
        }
    }
}
