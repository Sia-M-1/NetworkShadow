using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO;


namespace NetworkShadow
{
    public partial class GameForm : Form
    {
        // ---------- состояние ----------
        public string Difficulty { get; private set; } = "Джуниор";
        public int Level { get; private set; } = 1;
        private readonly Random _rnd = new Random();

        // уровень 1: накопленные номера (4 Entera), не очищаются при неверном ответе
        private readonly List<int> _enteredNumbers = new List<int>();
        // уровень 1: КАК кандидаты показаны в логе (позиция -> id). Поле, не локальное:
        // CheckLevel1 читает позиции отсюда после 4-го Enter'а. Локальное — «1234» вернётся.
        private List<(string Id, string Text)> _shownCandidates = new List<(string, string)>();
        private bool _level1Answered;
        private readonly Dictionary<int, string> _middleStates = new Dictionary<int, string>();
        private readonly HashSet<int> _juniorChecked = new HashSet<int>();
        private int _level2Stage;

        // ---------- конструкторы ----------
        public GameForm() : this("Джуниор", 1) { }   // старый вызов не падает

        public GameForm(string difficulty, int level)
        {
            Difficulty = difficulty ?? "Джуниор";
            Level = level;

            InitializeComponent();

            // общий вид «терминала» — один раз, при рождении формы
            textBoxThoughts.BackColor = Color.Black;
            textBoxLog.BackColor = Color.Black;
            textBoxInput.BackColor = Color.Black;
            textBoxThoughts.ForeColor = Color.BlueViolet;   // сменится в LoadLevel по уровню
            textBoxLog.ForeColor = Color.BlueViolet;
            textBoxInput.ForeColor = Color.BlueViolet;
            textBoxThoughts.Font = new Font("Consolas", 10);
            textBoxLog.Font = new Font("Consolas", 10);
            textBoxInput.Font = new Font("Consolas", 10);
            textBoxInput.KeyDown += textBoxInput_KeyDown;

            // стрелка и звук (из прошлого кода, + положение при старте)
            SoundButton.Apply(buttonSound);
            buttonSound.Location = new Point(ClientSize.Width - buttonSound.Width - 10, 10);
            buttonBack.Location = new Point(10, 10);
            buttonBack.Click += buttonBack_Click;
            buttonYes.Click += buttonYes_Click;
            buttonNo.Click += buttonNo_Click;
            buttonOk.Click += buttonOk_Click;
            Resize += GameForm_Resize;

            // кат-сцена «cutscene_0» ПЕРЕД уровнем 1 — один раз, только при старте с 1 уровня.
            // (переход с другого уровня сюда не попадает: тот идёт через OnLevelPassed -> new GameForm(..., n+1))
            if (Level == 1)
            {
                HideGameUiForCutscene();
                using (var cutscene = new CutsceneForm("cutscene_0"))
                {
                    if (cutscene.ShowDialog(this) == DialogResult.OK)
                        LoadLevel(1);
                    else
                        LoadLevel(1);   // закрыли крестиком — всё равно грузим уровень
                }
                ShowGameUiAfterCutscene();
            }
            else
            {
                LoadLevel(Level);
            }
        }

        private void GameForm_Resize(object sender, EventArgs e)
        {
            buttonSound.Location = new Point(ClientSize.Width - buttonSound.Width - 10, 10);
            buttonBack.Location = new Point(10, 10);
        }

        // ---------- ввод: Enter, не кнопка ----------
        private void textBoxInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;                 // без писка и без \r в поле
            string raw = textBoxInput.Text.Trim();
            if (raw.Length == 0) return;               // пустой Enter — игнор

            textBoxLog.AppendText("> " + raw + Environment.NewLine);
            textBoxInput.Clear();

            switch (Level)
            {
                case 1:
                    // ПЕРВЫМ — флаг. Любой ввод при флаге = сброс, включая вне диапазона.
                    // Диапазон проверяется ПОСЛЕ флага, не до — иначе вне-диапазон ловится
                    // до флага (предупреждение), а валидный номер уходит в ветку сброса
                    // и не добавляется: «игнорирует правильные/неправильные, но предупреждает».
                    if (_level1Answered)
                    {
                        if (int.TryParse(raw, out _))
                        {
                            _enteredNumbers.Clear();
                            _level1Answered = false;
                            textBoxLog.AppendText("-- nachni zanovo: vvedi 4 nomera --" + Environment.NewLine);
                            // номер НЕ добавляется: сброс и «первый номер нового набора» — два Enter'а
                        }
                        // не число при флаге — просто игнор (пустой Enter уже отсечён выше)
                        return;
                    }

                    // флаг СНЯТ — это набор открыт: теперь диапазон и добавление
                    if (!int.TryParse(raw, out int num) || num < 1 || num > _shownCandidates.Count)
                    {
                        textBoxLog.AppendText("Pereprover' — vvedi nomer testa iz spiska." + Environment.NewLine);
                        return;
                    }
                    _enteredNumbers.Add(num);
                    if (_enteredNumbers.Count == 4)
                    {
                        _level1Answered = true;      // приём закрыт ПОСЛЕ проверки, не «после 4 ввода»
                        CheckLevel1();
                    }
                    break;
                case 2:
                    if (_level2Stage == 0)
                    {
                        var parts = raw.Split(' ');
                        if (parts.Length != 2 || !int.TryParse(parts[0], out int p)
                            || !LevelData.Level2PortsMiddle.Any(t => t.Port == p)
                            || (parts[1] != "открыт" && parts[1] != "закрыт"))
                        {
                            textBoxLog.AppendText("Vvedi: nomer porta + sostoyanie (\"3306 otkryt\")." + Environment.NewLine);
                            return;
                        }
                        if (p == LevelData.Level2CorrectPort && parts[1] == LevelData.Level2CorrectState)
                        {
                            _middleStates[p] = parts[1];
                            textBoxLog.AppendText(LevelData.Level2Comment(p) + Environment.NewLine);
                        }
                        else if (p == LevelData.Level2CorrectPort)
                        {
                            textBoxLog.AppendText("Kazhetsya etot port ne podoydet, nado prismotretsya k drugim…" + Environment.NewLine);
                            return;
                        }
                        else
                        {
                            _middleStates[p] = parts[1];
                            textBoxLog.AppendText(LevelData.Level2Comment(p) + Environment.NewLine);
                        }
                        PrintPortTable();
                        if (_middleStates.Count == LevelData.Level2PortsMiddle.Count)
                        {
                            _level2Stage = 1;
                            textBoxLog.AppendText("Teper vvedi konkretnyj port (3306)." + Environment.NewLine);
                        }
                    }
                    else
                    {
                        if (!int.TryParse(raw, out int chosen) || chosen < 1)
                        {
                            textBoxLog.AppendText("Vvedi nomer porta." + Environment.NewLine);
                            return;
                        }
                        if (_juniorChecked.Contains(chosen) && Difficulty != "Мддл")
                        {
                            textBoxLog.AppendText("Uzhe proveryal etot port." + Environment.NewLine);
                            return;
                        }
                        if (Difficulty != "Мддл")
                            _juniorChecked.Add(chosen);
                        if (chosen == LevelData.Level2CorrectPort)
                        {
                            textBoxLog.AppendText("Verno. Perehod k zadaniyu 3…" + Environment.NewLine);
                            OnLevelPassed();
                        }
                        else
                        {
                            textBoxLog.AppendText("Kazhetsya etot port ne podoydet, nado prismotretsya k drugim…" + Environment.NewLine);
                        }
                    }
                    break;
                    // case 2..7 — добавятся с уровнями. Парсер у каждого свой, но ввод один: Enter.
            }
        }

        // ---------- уровень 1: сверка по позициям->id->эталон, не «1 2 3 4» ----------
        private void CheckLevel1()
        {
            // позиции верных в ПОКАЗАННОМ (перемешанном) списке — не константа
            var correctPositions = new HashSet<int>();
            for (int i = 0; i < _shownCandidates.Count; i++)
                if (LevelData.Level1CorrectIds.Contains(_shownCandidates[i].Id))
                    correctPositions.Add(i + 1);        // номера с 1

            bool ok = new HashSet<int>(_enteredNumbers).SetEquals(correctPositions);
            if (ok)
            {
                textBoxLog.AppendText("Verno. Perehod k zadaniyu 2…" + Environment.NewLine);
                OnLevelPassed();
            }
            else
            {
                textBoxLog.AppendText("Pereprover' napisannoe — ubedis', chto vse testy verny." + Environment.NewLine);
                // выбор НЕ сбрасывается: _enteredNumbers и лог остаются (перепроверка).
                // но новых Enter'ов сверх 4 не копим — см. ниже.
            }
        }

        // ---------- переход уровня (общий для всех уровней) ----------
        private void OnLevelPassed()
        {
            HideGameUiForCutscene();
            using (var cutscene = new CutsceneForm("cutscene_" + Level))
            {
                if (cutscene.ShowDialog(this) == DialogResult.OK)
                {
                    ShowGameUiAfterCutscene();
                    Hide();
                    new GameForm(Difficulty, Level + 1).Show();
                }
                else
                {
                    ShowGameUiAfterCutscene();
                    Hide();
                    new GameForm(Difficulty, Level + 1).Show();
                }
            }
        }

        // ---------- загрузка уровня ----------
        private void LoadLevel(int level)
        {
            Level = level;
            textBoxThoughts.Clear();
            textBoxLog.Clear();
            _enteredNumbers.Clear();
            _shownCandidates = new List<(string, string)>();


            // цвет по СЮЖЕТУ (граница 1-4 / 5-7), не по сложности.
            // ДО печати текста: ForeColor действует на весь текст контрола.
            Color c = level <= 4 ? Color.BlueViolet : Color.LightBlue;
            textBoxThoughts.ForeColor = c;
            textBoxLog.ForeColor = c;
            textBoxInput.ForeColor = c;

            switch (level)
            {
                case 1:
                    LoadLevel1();
                    break;
                // case 2..7 — добавятся с уровнями
                case 2:
                    LoadLevel2();
                    break;
            }
        }

        private void LoadLevel1()
        {
            // мысли героя — дословно твой текст, один раз, не накапливается,
            // не очищается при неверном ответе (перечитать задание при перепроверке).
            textBoxThoughts.Text =
                "Tak..chto tam prosili? Napisat' 4 testa na granichnye sluchai dlya parolya?\r\n" +
                "Kazhetsya vyshlo chut' bol'she..nado vybrat' tochnye...\r\n" +
                "Chto tam bylo?..Proverka na 0 simvolov i kirillitsu...diapazon ot 4 do 20...\r\n" +
                "Nuzhno kak perepisat' podhodyashchie...";

            // кандидаты по сложности: джуниор 5 (4 верных + 1 лишняя), мидл 8 (4 + 4).
            // Эталон — ПО ID теста, не по позиции: перемешивается порядок печати, не «кто верный».
            var pool = Difficulty == "Мддл"
                ? LevelData.Level1CandidatesMiddle   // 8: 4 верных + 4 лишних
                : LevelData.Level1CandidatesJunior;  // 5: 4 верных + test_twenty_chars (лишняя)

            _shownCandidates = pool
                .OrderBy(_ => _rnd.Next())           // перемешивать ПРИ КАЖДОМ LoadLevel, не статически
                .ToList();

            textBoxLog.AppendText("Zadanie 1. Testy dlya parolya.\r\n" + Environment.NewLine);
            for (int i = 0; i < _shownCandidates.Count; i++)
                textBoxLog.AppendText((i + 1) + ") " + _shownCandidates[i].Text + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine + "Vvedi nomera 4 vernyh testov (po odnomu na Enter)." + Environment.NewLine);
        }

        private void PrintPortTable()
        {
            textBoxLog.AppendText("---- tablica portov ----" + Environment.NewLine);
            if (Difficulty == "Мддл")
            {
                foreach (var (port, service) in LevelData.Level2PortsMiddle)
                    textBoxLog.AppendText(
                        (port) + "  " + service + "  "
                        + (_middleStates.TryGetValue(port, out var st) ? st : "[ ]") + Environment.NewLine);
            }
            else
            {
                foreach (var (port, service, state) in LevelData.Level2PortsJunior)
                    textBoxLog.AppendText(port + "  " + service + "  " + state + Environment.NewLine);
            }
            textBoxLog.AppendText("------------------------" + Environment.NewLine);
        }


        private void LoadLevel2()
        {
            _level2Stage = Difficulty == "Мддл" ? 0 : 1;
            _middleStates.Clear();
            _juniorChecked.Clear();

            textBoxThoughts.Text = Difficulty == "Мддл"
                ? "Так так...Макс говорил, что за каким-то портов не досмотрели...но какой именно? Сначала надо узнать их состояние...А потом уже выберу где уязвимость..."
                : "Так так так...Макс говорил, что один из этих портов не прикрыт..ну вариантов не так много...Надо только выбрать какой...";

            PrintPortTable();
            textBoxLog.AppendText(Environment.NewLine
                + (_level2Stage == 0
                    ? "Snachala vvedi sostoyanie kazhdogo porta: \"3306 otkryt\" (nomer + sostoyanie cherez probel)."
                    : "Vvedi nomer porta (3306).") + Environment.NewLine);
        }


        // ---------- стрелка: панель подтверждения (код из прошлого ответа, тут написан) ----------
        private void buttonBack_Click(object sender, EventArgs e)
        {
            if (panelConfirm.Visible) return;       // уже открыта — второй клик не откроет вторую
            panelConfirm.Visible = true;
            buttonBack.Visible = false;              // стрелку спрятать, иначе вторая панель поверх
            labelConfirm.Text = "Вы хотите сохранить прогресс?";
            buttonYes.Visible = true;
            buttonNo.Visible = true;
            buttonOk.Visible = false;
        }

        private void buttonNo_Click(object sender, EventArgs e)
        {
            HidePanelAndGoToMenu();                  // ничего не пишет
        }

        private void buttonYes_Click(object sender, EventArgs e)
        {
            int slot = FirstFreeSlot();
            textBoxLog.AppendText("[DBG] buttonYes: slot=" + slot + " diff=" + Difficulty + " lvl=" + Level + Environment.NewLine);
            if (slot > 0)
            {
                SaveData.Save(slot, Difficulty, Level);
                HidePanelAndGoToMenu();
            }
            else
            {
                // свободных нет — уведомление с «Ок», не второй вопрос (ты решила: просто Ок)
                labelConfirm.Text = "Свободных слотов не осталось — сохранение будет записано в самый первый слот (самое старое будет удалено)";
                buttonYes.Visible = false;
                buttonNo.Visible = false;
                buttonOk.Visible = true;
            }
        }

        private void buttonOk_Click(object sender, EventArgs e)
        {
            SaveData.Save(1, Difficulty, Level);     // всегда слот 1, без даты, молча
            HidePanelAndGoToMenu();
        }

        private void HidePanelAndGoToMenu()
        {
            panelConfirm.Visible = false;
            buttonBack.Visible = true;               // вернуть стрелку — одно место, не три
            Hide();
            new NetworkShadow().Show();
        }

        private static int FirstFreeSlot()
        {
            for (int i = 1; i <= 3; i++)
                if (!File.Exists(SaveData.PathFor(i))) return i;
            return 0;
        }

        // ---------- кат-сцена во время уровня (между уровнями — не здесь) ----------
        private void HideGameUiForCutscene()
        {
            buttonBack.Visible = false;
            buttonSound.Visible = false;
        }
        private void ShowGameUiAfterCutscene()
        {
            buttonBack.Visible = true;
            buttonSound.Visible = true;
        }

        // ---------- пустые обработчики, что уже были в твоём файле: оставляю ----------
        private void GameForm_Load(object sender, EventArgs e) { }
        private void buttonSound_Click(object sender, EventArgs e) { }
        private void panelMain_Paint(object sender, PaintEventArgs e) { }
    }

    // ---------- данные уровней (внизу того же файла, как договорились) ----------
    public static class LevelData
    {
        // id верных тестов уровня 1 — по ИМЕНИ теста, не по позиции в списке.
        // Позиция — только при печати в лог (1..N). Эталон не знает номеров.
        public static readonly HashSet<string> Level1CorrectIds = new HashSet<string>
        {
            "test_empty",
            "test_four_chars",
            "test_twenty_one_chars",
            "test_cyrillic"
        };

        // кандидаты джуниора: 5 строк (4 верных + test_twenty_chars — лишняя выглядит «правильной»)
        public static readonly List<(string Id, string Text)> Level1CandidatesJunior = new List<(string, string)>
        {
            ("test_empty",            "def test_empty(): assert not validate_password(\"\")"),
            ("test_four_chars",       "def test_four_chars(): assert validate_password(\"aB1!\")"),
            ("test_twenty_one_chars", "def test_twenty_one_chars(): assert not validate_password(\"a\" * 21)"),
            ("test_cyrillic",         "def test_cyrillic(): assert not validate_password(\"Пароль123\")"),
            ("test_twenty_chars",     "def test_twenty_chars(): assert validate_password(\"a\" * 20)"),
        };

        // кандидаты мидла: 8 (те же 4 верных + 4 лишних). Эталон тот же Level1CorrectIds.
        public static readonly List<(string Id, string Text)> Level1CandidatesMiddle = new List<(string, string)>
        {
            ("test_empty",            "def test_empty(): assert not validate_password(\"\")"),
            ("test_four_chars",       "def test_four_chars(): assert validate_password(\"aB1!\")"),
            ("test_twenty_one_chars", "def test_twenty_one_chars(): assert not validate_password(\"a\" * 21)"),
            ("test_cyrillic",         "def test_cyrillic(): assert not validate_password(\"Пароль123\")"),
            ("test_five_chars",       "def test_five_chars(): assert validate_password(\"aB1!x\")"),
            ("test_twenty_chars",     "def test_twenty_chars(): assert validate_password(\"a\" * 20)"),
            ("test_digits_only",      "def test_digits_only(): assert not validate_password(\"1234\")"),
            ("test_space_in_password","def test_space_in_password(): assert not validate_password(\"aB1! \")"),
        };

        // Уровень 2: порт — служба — (состояние). Эталон один: 3306 / MySQL / открыт.
        public static readonly List<(int Port, string Service, string StateJunior)> Level2PortsJunior = new List<(int, string, string)>
        {
            (21,   "FTP",   "закрыт"),
            (22,   "SSH",   "закрыт"),
            (3306, "MySQL", "открыт"),
            (25,   "SMTP",  "закрыт"),
            (3389, "RDP",   "закрыт"),
            (5900, "VNC",   "закрыт"),
        };

        public static readonly List<(int Port, string Service)> Level2PortsMiddle = new List<(int, string)>
        {
            (21,   "FTP"),
            (22,   "SSH"),
            (80,   "HTTP"),
            (443,  "HTTPS"),
            (3306, "MySQL"),
            (25,   "SMTP"),
            (3389, "RDP"),
            (5900, "VNC"),
        };

        // комментарий после проверки порта (столбец 4 из плана), по номеру порта
        public static string Level2Comment(int port)
        {
            if (port == 443) return "Kazhetsya tut dostup zashchishchyon, cherez nego zayti ne vydet…";
            if (port == 3306) return "Tut baza — k ney i shli.";
            if (port == 22) return "Udalenka, versiya starovata — no ne faktor.";
            return "Provereno. Zapisi net.";
        }

        public static int Level2CorrectPort = 3306;
        public static string Level2CorrectState = "открыт";

    }

    // ---------- сохранения: 3 файла, «первый свободный → слот 1», без даты ----------
    public static class SaveData
    {
        public static string PathFor(int slot) => "save" + slot + ".json";

        public static void Save(int slot, string difficulty, int level)
        {
            // ручная сборка JSON: 3 поля + levelState=null. Без System.Text.Json.
            // difficulty экранируем — на случай кавычек/обратной косой в строке сложности.
            string safeDiff = difficulty.Replace("\\", "\\\\").Replace("\"", "\\\"");
            string json = "{\"slot\":" + slot +
                          ",\"difficulty\":\"" + safeDiff + "\"" +
                          ",\"level\":" + level +
                          ",\"levelState\":null}";
            File.WriteAllText(PathFor(slot), json);
        }

        public static (string difficulty, int level)? Load(int slot)
        {
            try
            {
                if (!File.Exists(PathFor(slot))) return null;
                string json = File.ReadAllText(PathFor(slot));

                string ReadString(string key)
                {
                    string pattern = "\"" + key + "\":";
                    int i = json.IndexOf(pattern);
                    if (i < 0) return null;
                    i += pattern.Length;
                    while (i < json.Length && (json[i] == ' ' || json[i] == '\t')) i++;
                    if (i >= json.Length) return null;
                    if (json[i] == '"')                       // строковое поле: до закрывающей "
                    {
                        var sb = new System.Text.StringBuilder();
                        i++;
                        while (i < json.Length && json[i] != '"') { sb.Append(json[i]); i++; }
                        return sb.ToString();
                    }
                    // числовое поле: до ',' или '}' (для level)
                    int end = json.IndexOfAny(new char[] { ',', '}' }, i);
                    if (end < 0) end = json.Length;
                    return json.Substring(i, end - i).Trim();
                }

                string d = ReadString("difficulty");
                string l = ReadString("level");
                if (d == null || l == null || !int.TryParse(l, out int lv)) return null;
                return (d, lv);
            }
            catch { return null; }   // битый файл/не тот формат — «пусто», не падение
        }
        public static string LoadDifficulty(int slot) => Load(slot)?.difficulty ?? "—";
        public static int LoadLevel(int slot) => Load(slot)?.level ?? 0;
    }
}

