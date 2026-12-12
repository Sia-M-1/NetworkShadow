using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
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
        private int _trustScore;
        private readonly List<int> _level3Choices = new List<int>();
        private int _level3Step;
        private bool _level3Answered;
        private bool _computerUnlocked;
        private bool _hasKey;
        private bool _node1Open;
        private bool _node2Open;
        private bool _printerUsed;
        private bool _firewallPassed;
        private string _level4Screen = "start";
        private string _level4Prev = "start";
        private List<string> _level5Vulns = new List<string>();
        private List<string> _level5Events = new List<string>();
        private int _level5Stage;
        private int _level6Stage;                       // не счётчик попыток — этап (0 — журнал/IP/фрагменты/шаги, 1 — после «Записать данные» финал)
        private bool _computerJournalDone, _recordDone;
        private string _level6Screen = "start", _level6Prev = "start";
        private List<string> _level6RecordSteps = new List<string>();   // текущий (перемешанный) порядок шагов
        private bool _recordShuffled;                                  // перемешать один раз при входе, не при перепроверке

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

            if (Level == 4)
                textBoxLog.AppendText("[DBG] key4 raw=" + raw + " scr=" + _level4Screen + " prev=" + _level4Prev + " compUnlocked=" + _computerUnlocked + " node1Open=" + _node1Open + Environment.NewLine);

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
                case 3:
                    if (_level3Answered)                                // после порога приём закрыт — сброс вводом
                    {
                        if (int.TryParse(raw, out _)) { _trustScore = 0; _level3Choices.Clear(); _level3Step = 0; _level3Answered = false; textBoxLog.AppendText("-- nachni zanovo: vybor 1 --" + Environment.NewLine); }
                        return;
                    }
                    var steps3 = Difficulty == "Мддл" ? LevelData.Level3StepsMiddle : LevelData.Level3StepsJunior;
                    var counts3 = Difficulty == "Мддл" ? LevelData.Level3VariantsCountMiddle : LevelData.Level3VariantsCountJunior;
                    var weights3 = Difficulty == "Мддл" ? LevelData.Level3WeightsMiddle : LevelData.Level3WeightsJunior;
                    int maxVar = counts3[_level3Step];                  // диапазон ЭТОГО шага (2/3 — не «1..3 глобально»)
                    if (!int.TryParse(raw, out int v3) || v3 < 1 || v3 > maxVar)
                    { textBoxLog.AppendText("Vvedi nomer varianta iz spiska." + Environment.NewLine); return; }
                    int idx3 = v3 - 1;                                  // номер → индекс веса (вариант 1 = индекс 0 — порядок твоей записи)
                    _level3Choices.Add(idx3);
                    _trustScore += weights3[steps3[_level3Step]][idx3]; // вес по [шаг][индекс] — числа из блока
                    PrintTrustBar();                                    // шкала в лог после каждого Enter (слово «лог» — беру лог, не thoughts — не второй контрол)
                    _level3Step++;
                    if (_level3Step < steps3.Count) { PrintLevel3Step(); }   // следующий вопрос (не все сразу)
                    else
                    {                                                   // ПОСЛЕ последнего Enter'а — порог (не после каждого)
                        int thr = Difficulty == "Мддл" ? LevelData.Level3ThresholdMiddle : LevelData.Level3ThresholdJunior;
                        if (_trustScore >= thr)                          // >= (не >) — максимум 60/80 ровно проходит
                        {
                            textBoxLog.AppendText("Verno. Pismo pravdopodobno. Perekhod k zadaniyu 4…" + Environment.NewLine);
                            OnLevelPassed();                             // cutscene_3 → уровень 4 заглушка (переход общий — не «сразу уровень 4 без заставки»)
                        }
                        else
                        {
                            textBoxLog.AppendText("Pismo vyglyadit slishkom podozritelno — nado by podumat nad nekotorymi elementami." + Environment.NewLine);
                            _level3Answered = true;                      // приём закрыт; выборы не сброшены (лог остаётся — перепроверка)
                        }
                    }
                    break;
                case 4:
                    // пароль — текст, не номер: ловим ДО int-парсера, иначе "cats1983" отсекается как "Vvedi nomer"
                    if (_level4Screen == "computer-password" || _level4Screen == "node2-password")
                    {
                        if (_level4Screen == "computer-password")
                        {
                            if (raw == LevelData.Level4ComputerPassword)      // "cats1983"
                            {
                                _computerUnlocked = true; _hasKey = true;
                                textBoxLog.AppendText(LevelData.Level4TextComputerSuccess + Environment.NewLine);
                                _level4Screen = "computer";                   // вернуться в меню computer
                            }
                            else
                            {
                                textBoxLog.AppendText(LevelData.Level4TextComputerFail + Environment.NewLine);  // "Podumat eshchyo."
                                                                                                                // экран остаётся "computer-password" — ввод заново, не цикл меню
                            }
                        }
                        else // node2-password
                        {
                            if (raw == LevelData.Level4Node2Password)         // "true"
                            {
                                _node2Open = true; textBoxLog.AppendText(LevelData.Level4TextNode2Done + Environment.NewLine);
                                _level4Screen = "node2";
                            }
                            else
                            {
                                textBoxLog.AppendText(LevelData.Level4TextComputerFail + Environment.NewLine);
                            }
                        }
                        PrintLevel4Menu();     // при успехе — меню computer/node2 (флаги уже стоят); при провале — та же подсказка пароля
                        break;                 // НЕ пускать ввод в int-парсер ниже
                    }
                    int n4;
                    if (!int.TryParse(raw, out n4) || n4 < 1) { textBoxLog.AppendText("Vvedi nomer iz menyu." + Environment.NewLine); break; }
                    switch (_level4Screen)
                    {
                        case "start":
                            if (n4 == 1) { _level4Prev = "start"; _level4Screen = "computer"; PrintLevel4Menu(); }
                            else if (n4 == 2) { _level4Prev = "start"; _level4Screen = "node1"; PrintLevel4Menu(); }
                            else if (n4 == 3 && Difficulty == "Мддл") { textBoxLog.AppendText(LevelData.Level4TextNode2Blocked + Environment.NewLine); PrintLevel4Menu(); }  // шлюз2 без node1Open — сообщение — то же меню start — не смена экрана — «снова список» — старт-меню — не node1
                            else { textBoxLog.AppendText("Vvedi nomer iz menyu." + Environment.NewLine); }
                            break;
                        case "computer":
                            if (n4 == 1) { _level4Screen = _level4Prev; PrintLevel4Menu(); }              // НАЗАД — prev (B), не "computer"
                            else if (n4 == 2) { textBoxLog.AppendText(LevelData.Level4TextComputerTask + Environment.NewLine); _level4Screen = "computer-password"; PrintLevel4Menu(); }
                            else if (n4 == 3 && Difficulty == "Мддл" && _node1Open) { _printerUsed = true; textBoxLog.AppendText((Difficulty == "Мддл" ? LevelData.Level4TextPrinterMiddle : LevelData.Level4TextPrinterJunior) + Environment.NewLine); PrintLevel4Menu(); }
                            else if (n4 == 3) { _printerUsed = true; textBoxLog.AppendText((Difficulty == "Мддл" ? LevelData.Level4TextPrinterMiddle : LevelData.Level4TextPrinterJunior) + Environment.NewLine); PrintLevel4Menu(); }   // ← ДЖУНИОР: пункт 3 без _node1Open
                            else { textBoxLog.AppendText("Vvedi nomer iz menyu." + Environment.NewLine); }
                            break;
                        case "computer-password":
                            if (raw == LevelData.Level4ComputerPassword)      // "cats1983" — уже в данных — не менять
                            {
                                _computerUnlocked = true; _hasKey = true;
                                textBoxLog.AppendText(LevelData.Level4TextComputerSuccess + Environment.NewLine);   // "Klyuch poluchen."
                                _level4Screen = "computer"; PrintLevel4Menu();   // меню computer (назад/взломан/принтер) — не старт — не «Vvedi nomer» — флаги — не сброс
                            }
                            else { textBoxLog.AppendText(LevelData.Level4TextComputerFail + Environment.NewLine); }   // "Podumat eshchyo." — не «Vvedi nomer» — экран тот же — ввод заново — D — не цикл меню
                            break;
                        case "node2-password":
                            if (raw == LevelData.Level4Node2Password)         // "true" — заглушка — не выдуманная загадка — D
                            {
                                _node2Open = true; textBoxLog.AppendText(LevelData.Level4TextNode2Done + Environment.NewLine); _level4Screen = "node2"; PrintLevel4Menu();
                            }
                            else { textBoxLog.AppendText(LevelData.Level4TextComputerFail + Environment.NewLine); }
                            break;
                        case "node1":
                            if (Difficulty == "Мддл")
                            {
                                // мидл: 1 — шлюз 2 (заблокирован, пока шлюз 1 не открыт; после открытия — переход в node2)
                                if (n4 == 1)
                                {
                                    if (_node1Open) { _level4Prev = "node1"; _level4Screen = "node2"; PrintLevel4Menu(); }   // шлюз 1 открыт → войти в шлюз 2
                                    else { textBoxLog.AppendText(LevelData.Level4TextNode2Blocked + Environment.NewLine); PrintLevel4Menu(); }  // заблокировано — то же меню node1
                                }
                                else if (n4 == 2) { _level4Screen = _level4Prev; PrintLevel4Menu(); }      // назад (node1 → start)
                                else if (n4 == 3) { textBoxLog.AppendText(LevelData.Level4TextNode1Intro + Environment.NewLine); _level4Screen = "node1-ports"; PrintLevel4Menu(); }  // открыть шлюз 1 → порты
                                else { textBoxLog.AppendText("Vvedi nomer iz menyu." + Environment.NewLine); }
                            }
                            else
                            {
                                // джуниор: 1 назад, 2 открыть шлюз1 → порты, 3 пройти Firewall (только после компьютера и шлюза 1)
                                if (n4 == 1) { _level4Screen = _level4Prev; PrintLevel4Menu(); }
                                else if (n4 == 2) { textBoxLog.AppendText(LevelData.Level4TextNode1Intro + Environment.NewLine); _level4Screen = "node1-ports"; PrintLevel4Menu(); }
                                else if (n4 == 3)
                                {
                                    if (_computerUnlocked && _node1Open)
                                    {
                                        _firewallPassed = true; OnLevelPassed();          // оба решены — пройти
                                    }
                                    else
                                    {
                                        // заблокировано: что именно не решено — данные, не выдумываю текст
                                        textBoxLog.AppendText(LevelData.Level4TextFirewallNoKey + Environment.NewLine);  // «Hm..kazhetsya… nuzhen klyuch… na kompyutere…»
                                        PrintLevel4Menu();      // то же меню node1 — не смена экрана, «снова список»
                                    }
                                }
                                else { textBoxLog.AppendText("Vvedi nomer iz menyu." + Environment.NewLine); }
                            }
                            break;
                        case "node1-ports":
                            if (n4 == LevelData.Level4Node1CorrectIndex) { _node1Open = true; textBoxLog.AppendText(LevelData.Level4TextNode1Done + Environment.NewLine); _level4Screen = "node1"; PrintLevel4Menu(); }   // «возвращается к списку (шлюз2 доступно, назад)» — node1 меню по флагу _node1Open — печать — не «старт» — ты: «возвращается к списку (шлюз 2 (доступно), вернуться назад)» — node1-экран — не старт — _level4Screen node1 — PrintLevel4Menu — флаги — не start
                            else if (n4 >= 1 && n4 <= LevelData.Level4Node1Ports.Count) { textBoxLog.AppendText(LevelData.Level4TextNode1Wrong + Environment.NewLine); PrintLevel4Menu(); }   // «Кажется не тот..» + повторная попытка — ТОТ ЖЕ список портов — экран node1-ports не меняется — не «назад в меню node1» — «повторная попытка выбора» — тот же подэкран — D — не смена экрана — экран остаётся node1-ports — PrintLevel4Menu печатает список портов снова — не «меню node1» — «снова список трёх портов» — не «вернуться назад» — тот же экран — не _level4Screen="node1" — не prev — «повторная попытка» — экран тот же — не «назад»
                            else { textBoxLog.AppendText("Vvedi nomer iz spiska." + Environment.NewLine); }
                            break;
                        case "node2":
                            if (n4 == 1) { _level4Screen = _level4Prev; PrintLevel4Menu(); }                        // назад (node2 → node1)
                            else if (n4 == 2 && !_node2Open) { textBoxLog.AppendText(LevelData.Level4TextNode2Task + Environment.NewLine); _level4Screen = "node2-password"; PrintLevel4Menu(); }  // открыть шлюз 2 (до открытия)
                            else if (n4 == 2 && _node2Open) { _firewallPassed = true; OnLevelPassed(); }            // шлюз 2 открыт → пункт 2 = Firewall → кат-сцена 4 → уровень 5
                            else if (n4 == 3 && !_node2Open) { textBoxLog.AppendText(LevelData.Level4TextFirewallBlocked + Environment.NewLine); PrintLevel4Menu(); }  // до открытия: пункт 3 «заблокировано»
                            else { textBoxLog.AppendText("Vvedi nomer iz menyu." + Environment.NewLine); }
                            break;
                        case "firewall":
                            if (n4 == 1) { if (!_hasKey) { _level4Screen = "start"; PrintLevel4Menu(); } else { _level4Screen = _level4Prev; PrintLevel4Menu(); } }   // НАЗАД: firewall без ключа → start (ты дословно «возвращает на старт к выбору компьютер и шлюз 1» — firewall-исключение B — единственная строка start — не «всегда start» — с ключом → prev (firewall→node2) — не start — if экран+флаг — одна строка — не «два стека» — C флаг _hasKey)
                            else if (n4 == 2) { if (_hasKey) { textBoxLog.AppendText(LevelData.Level4TextFirewallKey + Environment.NewLine); _level4Screen = "firewall-ready"; PrintLevel4Menu(); } else { textBoxLog.AppendText(LevelData.Level4TextFirewallNoKey + Environment.NewLine); PrintLevel4Menu(); } }   // «если ключ — сообщение + меню (назад/пройти последний рубеж) — _level4Screen firewall-ready — печать 2 пункта (данные строка+split — шаг 2 — не «два списка») — если не ключ — «Хм..кажется…нужен ключ…на компьютере…» (твой текст дословно — данные) + то же меню firewall (1 пункт «назад» — печать — `Level4TextFirewallReadyMenu` split — без ключа — не «2 пункта» — данные строкой — split — печать по флагу — не «два списка» — строка+split — шаг 2 — не «Level4MenuFirewall2 списка» — одна строка — split — не дублируй)
                            else { textBoxLog.AppendText("Vvedi nomer iz menyu." + Environment.NewLine); }
                            break;
                        case "firewall-ready":
                            if (n4 == 1) { _level4Screen = _level4Prev; PrintLevel4Menu(); }              // назад (prev — firewall→node2 — B — не start — с ключом — не firewall-исключение — флаг true — «назад» prev — не start)
                            else if (n4 == 2) { _firewallPassed = true; OnLevelPassed(); }                // «пройти последний рубеж» → кат-сцена 4 → уровень 5 (заглушка уровня 5 — не ошибка — уровень 5 отдельно — не здесь — переход общий — не «сразу уровень 5 без заставки» — OnLevelPassed — cutscene_4 — картинки _lvl4 отдельно — заглушка 1 кадр — не ошибка шага — «переход на кат сцену и уровень 5» — ты — OnLevelPassed общее — не пишу уровень 5 — не здесь)
                            else { textBoxLog.AppendText("Vvedi nomer iz menyu." + Environment.NewLine); }
                            break;
                    }
                    break;
                case 5:
                        // этап 0: перестановка (три токена). этап 1: после полной раскладки — ввод порта 3306.
                        if (_level5Stage == 1)
                {
                    if (raw == LevelData.Level5CorrectPort.ToString())   // "3306"
                    {
                        textBoxLog.AppendText(LevelData.Level5Done + Environment.NewLine);
                        OnLevelPassed();                                  // cutscene_5 → уровень 6
                    }
                    else
                    {
                        textBoxLog.AppendText(LevelData.Level5PortWrong + Environment.NewLine);
                        // порт не «сброс раскладки» — раскладка остаётся (перепроверка), просто неверный порт
                    }
                    break;
                }

                    // этап 0: перестановка. ФОРМАТ ПО СЛОЖНОСТИ: мидл — 3 токена (порт + первое слово + номер события),
                    // джуниор — 2 токена (порт + номер события), у джуниора столбца уязвимостей нет — второго токена нет.
                    if (_level5Stage == 0)
                    {
                        var tokens5 = raw.Split(' ');

                        if (Difficulty == "Мддл")
                        {
                            // мидл: порт + первое слово уязвимости + номер события (1..3)
                            if (tokens5.Length != 3
                                || !LevelData.Level5RowByPort.ContainsKey(tokens5[0])
                                || !LevelData.Level5VulnByFirstWord.ContainsKey(tokens5[1])
                                || !int.TryParse(tokens5[2], out int evNumM) || evNumM < 1 || evNumM > 3)
                            {
                                textBoxLog.AppendText(LevelData.Level5PortPrompt + Environment.NewLine);
                                break;
                            }
                            int anchorRowM = LevelData.Level5RowByPort[tokens5[0]];

                            string targetVuln = LevelData.Level5VulnByFirstWord[tokens5[1]];
                            int fromIdx = _level5Vulns.IndexOf(targetVuln);
                            if (fromIdx >= 0 && fromIdx != anchorRowM)
                            {
                                string tmp = _level5Vulns[anchorRowM];
                                _level5Vulns[anchorRowM] = _level5Vulns[fromIdx];
                                _level5Vulns[fromIdx] = tmp;
                            }

                            int evIdxM = evNumM - 1;
                            if (evIdxM >= 0 && evIdxM < _level5Events.Count && evIdxM != anchorRowM)
                            {
                                string tmpE = _level5Events[anchorRowM];
                                _level5Events[anchorRowM] = _level5Events[evIdxM];
                                _level5Events[evIdxM] = tmpE;
                            }
                        }
                        else
                        {
                            // джуниор: порт + номер события (1..3). «Первое слово» не вводится — столбца уязвимостей нет.
                            if (tokens5.Length != 2
                                || !LevelData.Level5RowByPort.ContainsKey(tokens5[0])
                                || !int.TryParse(tokens5[1], out int evNumJ) || evNumJ < 1 || evNumJ > 3)
                            {
                                textBoxLog.AppendText(LevelData.Level5PortPromptJunior + Environment.NewLine);
                                break;
                            }
                            int anchorRowJ = LevelData.Level5RowByPort[tokens5[0]];

                            // уязвимостей у джуниора нет — ничего не двигаем в _level5Vulns (он и не печатается, и не перемешан)

                            int evIdxJ = evNumJ - 1;
                            if (evIdxJ >= 0 && evIdxJ < _level5Events.Count && evIdxJ != anchorRowJ)
                            {
                                string tmpE = _level5Events[anchorRowJ];
                                _level5Events[anchorRowJ] = _level5Events[evIdxJ];
                                _level5Events[evIdxJ] = tmpE;
                            }
                        }

                        PrintLevel5Table();   // перепечатка после обмена — раскладка не сбрасывается, просто новый вид

                        // проверка ВСЕЙ раскладки (не «порт угадан»): мидл — порядок уязвимостей И событий; джуниор — только событий
                        bool vulnsOk = Difficulty != "Мддл" || _level5Vulns.SequenceEqual(LevelData.Level5VulnOrderMiddle);
                        bool eventsOk = _level5Events.SequenceEqual(LevelData.Level5EventOrder);
                        if (vulnsOk && eventsOk)
                        {
                            _level5Stage = 1;
                            textBoxLog.AppendText(LevelData.Level5PortAsk + Environment.NewLine);
                        }
                        else
                        {
                            textBoxLog.AppendText(LevelData.Level5CheckFail + Environment.NewLine);
                        }
                        break;
                    }
                    break;
                case 6:
                    // экраны журнала/ip/фрагментов/шагов — текст/номера, ловятся ДО int-парсера (как пароль уровня 4)
                    if (_level6Screen == "computer-journal" || _level6Screen == "node1-ips"
                        || _level6Screen == "node2-fragments" || _level6Screen == "record-data")
                    {
                        if (_level6Screen == "computer-journal")
                        {
                            if (int.TryParse(raw, out int jn) && jn == LevelData.Level6JournalCorrectNumber)   // 3
                            {
                                _computerJournalDone = true; textBoxLog.AppendText(LevelData.Level6TextJournalDone + Environment.NewLine);
                                _level6Screen = "computer"; PrintLevel6Menu();        // меню computer — [2] стал «Журнал записан»
                            }
                            else { textBoxLog.AppendText(LevelData.Level6TextJournalWrong + Environment.NewLine); }   // экран тот же, перепроверка
                        }
                        else if (_level6Screen == "node1-ips")
                        {
                            if (raw == LevelData.Level6Node1CorrectIp)                // "101.055.5.35" — текст, формат xxx.xxx.x.xx
                            {
                                _node1Open = true; textBoxLog.AppendText(LevelData.Level6TextNode1Done + Environment.NewLine);
                                _level6Screen = "node1"; PrintLevel6Menu();           // node1: шлюз2 стал «доступно» (мидл) / у джуниора — «Записать данные» остаётся
                            }
                            else { textBoxLog.AppendText(LevelData.Level6TextNode1Wrong + Environment.NewLine); }
                        }
                        else if (_level6Screen == "node2-fragments")
                        {
                            if (int.TryParse(raw, out int fr) && fr == LevelData.Level6Node2CorrectIndex)   // 3 (номер строки)
                            {
                                _node2Open = true; textBoxLog.AppendText(LevelData.Level6TextNode2Done + Environment.NewLine);
                                _level6Screen = "node2"; PrintLevel6Menu();           // node2: [2] стал «Записать данные»
                            }
                            else { textBoxLog.AppendText(LevelData.Level6TextNode2Wrong + Environment.NewLine); }
                        }
                        // record-data: ввод = номера ПОЗИЦИЙ перемешанного списка в порядке ЭТАЛОНА (4 1 2 3 — «какая позиция идёт первой…»).
                        // Эталон — не константа {1,2,3,4}, а позиции перемешанных строк, упорядоченные по эталонному порядку шагов.
                        else // record-data
                        {
                            var tokens = raw.Split(' ');
                            var referenceSteps = Difficulty == "Мддл" ? LevelData.Level6RecordStepsMiddle : LevelData.Level6RecordStepsJunior;
                            var correctOrder = Difficulty == "Мддл" ? LevelData.Level6RecordOrderMiddle : LevelData.Level6RecordOrderJunior; // {1,2,3,4}/{1,2,3} — номера ЭТАЛОННЫХ шагов (порядок)

                            // 1) сколько позиций: 4 (мидл) / 3 (джуниор) — длина перемешанного списка
                            if (tokens.Length != _level6RecordSteps.Count
                                || !tokens.All(t => int.TryParse(t, out var _x) && _x >= 1 && _x <= _level6RecordSteps.Count))
                            {
                                textBoxLog.AppendText("Vvedi poryadok cherez probel (nomera pozitsiy 1.." + _level6RecordSteps.Count + ")." + Environment.NewLine);
                                break;
                            }

                            // 2) эталон позиций: для каждого эталонного шага (в порядке correctOrder) найти его позицию в ТЕКУЩЕМ перемешанном списке
                            var expectedPositions = new List<int>();
                            foreach (var stepIndex in correctOrder)                       // 1,2,3,4 (мидл) / 1,2,3 (джуниор) — номера шагов в эталонном порядке
                            {
                                string stepText = referenceSteps[stepIndex - 1];          // эталонный текст шага (Level6RecordStepsMiddle[0] = «Вход со служебного…»)
                                int posInShuffled = _level6RecordSteps.IndexOf(stepText); // позиция этой строки в перемешанном списке (1-based ниже)
                                expectedPositions.Add(posInShuffled + 1);                 // 4 1 2 3 — «какая позиция перемешанного идёт первой»
                            }

                            // 3) ввод == expectedPositions (порядок позиций, не «1 2 3 4»)
                            var entered = tokens.Select(int.Parse).ToList();
                            if (entered.SequenceEqual(expectedPositions))
                            {
                                _recordDone = true;
                                textBoxLog.AppendText(LevelData.Level6TextRecordDone + Environment.NewLine);
                                HideGameUiForCutscene();
                                using (var fin = new CutsceneForm("cutscene_6")) { fin.ShowDialog(this); }
                                ShowGameUiAfterCutscene();
                                Hide();
                                new NetworkShadow().Show();
                            }
                            else
                            {
                                textBoxLog.AppendText(LevelData.Level6TextRecordWrong + Environment.NewLine);  // порядок НЕ сброшен — перепроверка
                            }
                        }
                        break;   // не пускать в int-парсер ниже
                    }

                    int n6;
                    if (!int.TryParse(raw, out n6) || n6 < 1) { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); break; }
                    switch (_level6Screen)
                    {
                        case "start":
                            if (n6 == 1) { _level6Prev = "start"; _level6Screen = "computer"; PrintLevel6Menu(); }
                            else if (n6 == 2) { _level6Prev = "start"; _level6Screen = "node1"; PrintLevel6Menu(); }
                            else if (n6 == 3 && Difficulty == "Мддл") { textBoxLog.AppendText(LevelData.Level6TextNode2Blocked + Environment.NewLine); PrintLevel6Menu(); }  // шлюз2 без node1Open — то же меню start
                            else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            break;
                        case "computer":
                            if (n6 == 1) { _level6Screen = _level6Prev; PrintLevel6Menu(); }            
                            else if (n6 == 2) { textBoxLog.AppendText(LevelData.Level6TextComputerJournalTask + Environment.NewLine); _level6Screen = "computer-journal"; PrintLevel6Menu(); }  // журнал (не пароль — таблица)
                            else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            break;
                        case "node1":
                            if (Difficulty == "Мддл")
                            {
                                if (n6 == 1) { if (_node1Open) { _level6Prev = "node1"; _level6Screen = "node2"; PrintLevel6Menu(); } else { textBoxLog.AppendText(LevelData.Level6TextNode2Blocked + Environment.NewLine); PrintLevel6Menu(); } }
                                else if (n6 == 2) { _level6Screen = _level6Prev; PrintLevel6Menu(); }      // назад (node1 → start)
                                else if (n6 == 3) { textBoxLog.AppendText(LevelData.Level6TextNode1Intro + Environment.NewLine); _level6Screen = "node1-ips"; PrintLevel6Menu(); }  // таблица IP (не порты уровня 4)
                                else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            }
                            else
                            {
                                // джуниор: 1 назад, 2 открыть шлюз1 (→ таблица IP — та же, ввод адреса), 3 Записать данные (после компьютера и шлюза1 — флаги)
                                if (n6 == 1) { _level6Screen = _level6Prev; PrintLevel6Menu(); }
                                else if (n6 == 2) { _level6Screen = "node1-ips"; PrintLevel6Menu(); }
                                else if (n6 == 3)
                                {
                                    if (_computerJournalDone && _node1Open) { _level6Screen = "record-data"; PrintLevel6Menu(); }   // «Записать данные» — перемешанные шаги
                                    else { textBoxLog.AppendText(LevelData.Level4TextFirewallNoKey + Environment.NewLine); PrintLevel6Menu(); }
                                }
                                else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            }
                            break;
                        case "node2":   // только мидл
                            if (n6 == 1) { _level6Screen = _level6Prev; PrintLevel6Menu(); }             // назад (node2 → node1 — prev)
                            else if (n6 == 2 && !_node2Open) { _level6Screen = "node2-fragments"; PrintLevel6Menu(); }  // фрагменты
                            else if (n6 == 2 && _node2Open) { _level6Screen = "record-data"; PrintLevel6Menu(); }   // «Записать данные» (после шлюза 2)
                            else if (n6 == 3 && !_node2Open) { textBoxLog.AppendText(LevelData.Level6TextRecordBlocked + Environment.NewLine); PrintLevel6Menu(); }  // «Записать данные» заблокировано до шлюза 2 (мидл)
                            else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            break;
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
            Color c = level <= 4 ? Color.BlueViolet : Color.White;
            textBoxThoughts.ForeColor = c;
            textBoxLog.ForeColor = c;
            textBoxInput.ForeColor = c;

            switch (level)
            {
                case 1:
                    LoadLevel1();
                    break;
                case 2:
                    LoadLevel2();
                    break;
                case 3: 
                    LoadLevel3(); 
                    break;
                case 4:
                    LoadLevel4();
                    break;
                case 5:
                    LoadLevel5();
                    break;
                case 6:
                    LoadLevel6();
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

        private void PrintTrustBar()
        {
            int shown = Math.Max(0, Math.Min(100, _trustScore));
            int cells = shown / 10;
            var bar = new System.Text.StringBuilder("[");
            for (int i = 0; i < 10; i++) bar.Append(i < cells ? "#" : "░");
            bar.Append("] ").Append(_trustScore).Append("%");
            textBoxLog.AppendText(bar.ToString() + Environment.NewLine);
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

        private void LoadLevel3()
        {
            _trustScore = 0;
            _level3Choices.Clear();
            _level3Step = 0;
            _level3Answered = false;

            textBoxThoughts.Text = "Zadanie 3 (zaglushka mysli): …"; // замени кириллицей когда дашь текст мысли (данные, не парсер — не блокирует сборку)
            PrintLevel3Step();     // печатает «Выбор 1: <заголовок>: 1) текст0 2) текст1 …» по _level3Step (шаг 1, не все сразу — по очереди)
        }
        private void PrintLevel3Step()
        {
            var steps = Difficulty == "Мддл" ? LevelData.Level3StepsMiddle : LevelData.Level3StepsJunior;
            var titles = Difficulty == "Мддл" ? LevelData.Level3StepTitlesMiddle : LevelData.Level3StepTitlesJunior;
            var texts = Difficulty == "Мддл" ? LevelData.Level3TextsMiddle : LevelData.Level3TextsJunior;
            int idx = _level3Step;
            if (idx >= steps.Count) return;                    // последний шаг пройден — не печатать «Выбор 5»
            textBoxLog.AppendText("Vybor " + (idx + 1) + ": " + titles[idx] + Environment.NewLine);
            var vars = texts[idx];
            for (int i = 0; i < vars.Count; i++)
                textBoxLog.AppendText((i + 1) + ") " + vars[i] + Environment.NewLine);
            textBoxLog.AppendText("Vvedi nomer varianta i Enter." + Environment.NewLine);
        }
        private void LoadLevel4()
        {
            textBoxLog.AppendText("[DBG] diff=" + Difficulty + Environment.NewLine);
            _computerUnlocked = false; _hasKey = false; _node1Open = false;
            _node2Open = false; _printerUsed = false; _firewallPassed = false;
            _level4Screen = "start"; _level4Prev = "start";

            textBoxThoughts.Text = "Задание 4: в сети два шлюза и FireWall. Компьютер директора — с ключом. " + "Шлюз 1 — порт, который не починили. Шлюз 2 — лазейка в коде: вписать true туда, где проверка доступа. " + "Потом — последний рубеж.";
            textBoxLog.AppendText(Difficulty == "Мддл" ? LevelData.Level4MapMiddle : LevelData.Level4MapJunior
                + Environment.NewLine);                       // карта ОДИН раз в начале (A) — не в PrintLevel4Menu
            PrintLevel4Menu();                                // старт-меню под картой (по _level4Screen= start — флаги false — данные старта)
        }
        private void PrintLevel4Menu()
        {
            textBoxLog.AppendText("[DBG] plm diff=" + Difficulty + " scr=" + _level4Screen + " jr=" + (Difficulty == "Джуниор") + Environment.NewLine);
            List<string> items;
            switch (_level4Screen)
            {
                case "computer":
                    items = _computerUnlocked
                        ? (_printerUsed ? LevelData.Level4MenuComputerDone : LevelData.Level4MenuComputerUnlocked)
                        : (_printerUsed ? LevelData.Level4MenuComputerPrinterUsed : LevelData.Level4MenuComputer);
                    break;
                case "computer-password":
                    textBoxLog.AppendText("Vvedi parol (podskazka: koty, 1983) i Enter." + Environment.NewLine);
                    textBoxLog.AppendText(Environment.NewLine);
                    return;                       // ДО for — не печатать номера — экран пароля не меню — D
                case "node2-password":
                    textBoxLog.AppendText("Vvedite 'true' i Enter." + Environment.NewLine);
                    textBoxLog.AppendText(Environment.NewLine);
                    return;
                case "node1":
                    items = Difficulty == "Мддл"
                        ? (_node1Open ? LevelData.Level4MenuNode1Open : LevelData.Level4MenuNode1)
                        : (_node1Open ? LevelData.Level4MenuNode1OpenJunior : LevelData.Level4MenuNode1Junior);
                    break;
                case "node2": items = _node2Open ? LevelData.Level4MenuNode2Open : LevelData.Level4MenuNode2; break;
                case "firewall": items = _hasKey ? LevelData.Level4TextLastRidgeMenu.Split('\n').ToList() : LevelData.Level4TextFirewallReadyMenu.Split('\n').ToList(); break;
                case "node1-ports": items = LevelData.Level4Node1Ports; break;   // список портов — не меню-экран — тот же печатник — номера строк — эталон номер
                default: items = Difficulty == "Мддл" ? LevelData.Level4MenuStartMiddle : LevelData.Level4MenuStartJunior; break; // start — по сложности (E — длина данных — у джуниора 2 пункта — «3» вне диапазона — не «шлюз2 заблокирован» у джуниора)
            }
            textBoxLog.AppendText(Environment.NewLine);
            for (int i = 0; i < items.Count; i++) textBoxLog.AppendText((i + 1) + ") " + items[i] + Environment.NewLine);
            // «назад» в списке — пункт с номером (items содержит «[1] Vernutsya nazad» в данных — печать номера 1 — не «печатать назад отдельно» — данные содержат пункт назад — не «+1 пункт» — данные — не case 4 — E — список данных с «назад» — не «всегда пункт назад в конце» — данные)
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void LoadLevel5()
        {
            // цвет: 5 — белый (граница уже в LoadLevel: level <= 4 ? BlueViolet : White)
            _level5Vulns = Difficulty == "Мддл"
                ? LevelData.Level5VulnsMiddle.OrderBy(_ => _rnd.Next()).ToList()   // перемешано ВНУТРИ столбца уязвимостей
                : new List<string>(LevelData.Level5VulnOrderMiddle);               // джуниор: уязвимости ДАНЫ правильно (не печатаются, но эталон тот же)
            _level5Events = LevelData.Level5Events.OrderBy(_ => _rnd.Next()).ToList(); // перемешано ВНУТРИ столбца событий (обе сложности)

            textBoxThoughts.Text = LevelData.Level5Thought;   // кириллица, один раз, не очищается

            PrintLevel5Table();                                // таблица один раз в начале (не при каждом вводе — перепечатка после обмена ниже)
        }

        private void PrintLevel5Table()
        {
            textBoxLog.AppendText(LevelData.Level5TaskLine + Environment.NewLine);   // «Надо бы восстановить все его действия...»
            textBoxLog.AppendText(Environment.NewLine);

            // шапка
            if (Difficulty == "Мддл")
                textBoxLog.AppendText("Скан портов            |      Уязвимости              |             Событие" + Environment.NewLine);
            else
                textBoxLog.AppendText("Скан портов            |             Событие" + Environment.NewLine);
            textBoxLog.AppendText("————————————————————————————————————————————————————————————————————————" + Environment.NewLine);

            var vulns = _level5Vulns;          // текущий (перемешанный) порядок уязвимостей
            var events = _level5Events;        // текущий порядок событий
            for (int i = 0; i < LevelData.Level5TimePortRows.Count; i++)
            {
                var (time, port) = LevelData.Level5TimePortRows[i];
                string line;
                if (Difficulty == "Мддл")
                    line = time + "  " + port + "  |  " + (i < vulns.Count ? vulns[i] : "") + "  |  " + (i < events.Count ? events[i] : "");
                else
                    line = time + "  " + port + "  |  " + (i < events.Count ? events[i] : "");   // джуниор: без столбца уязвимостей
                textBoxLog.AppendText(line + Environment.NewLine);
                // номера строк для «номер события» — печатаем слева у событий (для джуниора и мидла одинаково)
                // (ввод «номер события» = 1..3 по порядку печати событий — см. case 5)
            }
            textBoxLog.AppendText(Environment.NewLine + LevelData.Level5HowToLine + Environment.NewLine);
            textBoxLog.AppendText(LevelData.Level5PortPrompt + Environment.NewLine);
        }

        private void LoadLevel6()
        {
            // цвет: 6 — белый (граница уже в LoadLevel: level <= 4 ? BlueViolet : White)
            _computerJournalDone = false; _node1Open = false; _node2Open = false; _recordDone = false;
            _level6Screen = "start"; _level6Prev = "start";

            textBoxThoughts.Text = LevelData.Level6Thought;   // кириллица (дай свою — заменишь)

            textBoxLog.AppendText(Difficulty == "Мддл" ? LevelData.Level6MapMiddle : LevelData.Level6MapJunior
                + Environment.NewLine);                       // карта ОДИН раз в начале (как уровень 4 — A)
            PrintLevel6Menu();                                // старт-меню под картой (данные без принтера)
        }

        private void PrintLevel6Menu()
        {
            List<string> items;
            switch (_level6Screen)
            {
                case "computer":
                    items = _computerJournalDone
                        ? LevelData.Level6MenuComputerDone               // [1] Назад / [2] Журнал записан  (принтера НЕТ)
                        : LevelData.Level6MenuComputer;                  // [1] Назад / [2] Журнал действий
                    break;
                case "computer-journal":
                    // печать таблицы журнала + задания + подсказки — НЕ меню-номера (как computer-password в уровне 4 — D)
                    PrintLevel6JournalTable();
                    return;
                case "node1":
                    items = Difficulty == "Мддл"
                        ? (_node1Open ? LevelData.Level6MenuNode1Open : LevelData.Level6MenuNode1Middle)
                        : (_node1Open ? LevelData.Level6MenuNode1OpenJunior : LevelData.Level6MenuNode1Junior);
                    break;
                case "node1-ips":
                    PrintLevel6IpTable();      // большая таблица IP + задание + формат — не меню (D)
                    return;
                case "node2":                  // только мидл (джуниор недостижим — старт 2 пункта)
                    items = _node2Open ? LevelData.Level6MenuNode2Open : LevelData.Level6MenuNode2Middle;
                    break;
                case "node2-fragments":
                    PrintLevel6Fragments();    // 4 фрагмента с номерами + задание + «выбрать одно» — не меню (D)
                    return;
                case "record-data":            // «Записать данные» — бывший firewall
                    PrintLevel6RecordSteps();  // шаги перемешаны + задание + «порядок числами через пробел» — не меню (D)
                    return;
                default:
                    items = Difficulty == "Мддл" ? LevelData.Level6MenuStartMiddle : LevelData.Level6MenuStartJunior;
                    break;
            }
            textBoxLog.AppendText(Environment.NewLine);
            for (int i = 0; i < items.Count; i++) textBoxLog.AppendText((i + 1) + ") " + items[i] + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void PrintLevel6JournalTable()
        {
            textBoxLog.AppendText(LevelData.Level6TextComputerJournalTask + Environment.NewLine);   // «Так так так...что это тут у нас? Журнал действий...крайне подозрительное место..»
            textBoxLog.AppendText(Environment.NewLine);

            // таблица: слева время, справа событие, у каждого справа номер 1..3 (по порядку печати — ввод «номер события»)
            textBoxLog.AppendText("Время     | Событие" + Environment.NewLine);
            textBoxLog.AppendText("——————————————————————————————————————————————" + Environment.NewLine);
            for (int i = 0; i < LevelData.Level6JournalRows.Count; i++)
            {
                var (time, ev) = LevelData.Level6JournalRows[i];
                textBoxLog.AppendText(time + "  |  " + ev + "   [" + (i + 1) + "]" + Environment.NewLine);
            }
            textBoxLog.AppendText(Environment.NewLine);
            textBoxLog.AppendText(LevelData.Level6TextComputerJournalPrompt + Environment.NewLine);   // «Надо записать его, выбрав только одно»
            textBoxLog.AppendText("Vvedi nomer (1-3) i Enter." + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void PrintLevel6IpTable()
        {
            textBoxLog.AppendText(LevelData.Level6TextNode1Intro + Environment.NewLine);   // «Охохохо! Сколько тут адресов то..чтож..посмотрим какой из адресов тут пакостничал..»
            textBoxLog.AppendText(Environment.NewLine);

            textBoxLog.AppendText("IP-адрес        | Действие в сети" + Environment.NewLine);
            textBoxLog.AppendText("————————————————————————————————————————————————————————————" + Environment.NewLine);
            foreach (var (ip, action) in LevelData.Level6Node1IpRows)
                textBoxLog.AppendText(ip + "  |  " + action + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);

            textBoxLog.AppendText(LevelData.Level6TextNode1Think + Environment.NewLine);   // «Чтож..я думаю, что злоумышленник пользовался ай пи...»
            textBoxLog.AppendText(LevelData.Level6TextNode1Prompt + Environment.NewLine);  // «Ввести предполагаемый адрес в формате xxx.xxx.x.xx»
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void PrintLevel6Fragments()
        {
            textBoxLog.AppendText(LevelData.Level6TextNode2Intro + Environment.NewLine);   // «Чтож..я изучил всю страницу и нашёл несколько потенциально уязвимых мест…»
            textBoxLog.AppendText(Environment.NewLine);

            for (int i = 0; i < LevelData.Level6Node2Fragments.Count; i++)
                textBoxLog.AppendText((i + 1) + ") " + LevelData.Level6Node2Fragments[i] + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);

            textBoxLog.AppendText(LevelData.Level6TextNode2Prompt + Environment.NewLine);  // «Надо только выбрать одно....»
            textBoxLog.AppendText("Vvedi nomer (1-4) i Enter." + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void PrintLevel6RecordSteps()
        {
            textBoxLog.AppendText(LevelData.Level6TextRecordIntro + Environment.NewLine);   // «Кажется я понимаю как он зашёл..способ нехитрый...осталось собрать полную картину его действий...»
            textBoxLog.AppendText(Environment.NewLine);

            // шаги перемешаны ОДИН раз при входе на экран (не при каждой печати и не при перепроверке)
            if (!_recordShuffled)
            {
                _level6RecordSteps = (Difficulty == "Мддл"
                        ? LevelData.Level6RecordStepsMiddle
                        : LevelData.Level6RecordStepsJunior)
                    .OrderBy(_ => _rnd.Next()).ToList();
                _recordShuffled = true;
            }

            for (int i = 0; i < _level6RecordSteps.Count; i++)
                textBoxLog.AppendText((i + 1) + ") " + _level6RecordSteps[i] + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);

            textBoxLog.AppendText(LevelData.Level6TextRecordPrompt + Environment.NewLine);   // «Хм..я думаю правильный порядок такой....(числами через пробел)»
            textBoxLog.AppendText("Vvedi poryadok cherez probel (naprimer: 1 2 3 4 / 1 2 3)." + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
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
        // Уровень 3 — Choice: шкала правдоподобия. Ввод = номер варианта (Enter).
        // Порядок перечисления = порядок печати = индексу веса: первый названный = вариант 1 = индекс 0.
        // Джуниор: 3 выбора (почта/текст/ссылка), порог 60 (макс 60 — впритык: все «большие»).
        // Мидл: 4 выбора (логотип убран: почта→обращение→текст→ссылка), порог 80 (макс 80 — впритык).
        public static readonly List<string> Level3StepsJunior = new List<string> { "sender", "body", "link" };
        public static readonly List<string> Level3StepsMiddle = new List<string> { "sender", "greeting", "body", "link" };

        public static readonly List<int> Level3VariantsCountJunior = new List<int> { 2, 2, 2 };
        public static readonly List<int> Level3VariantsCountMiddle = new List<int> { 3, 3, 3, 3 };

        public static readonly List<string> Level3StepTitlesJunior = new List<string>
        { "Какая почта похожа на настоящую?", "Текст письма", "Ссылка в конце письма" };
        public static readonly List<string> Level3StepTitlesMiddle = new List<string>
        { "Какая почта похожа на настоящую?", "Обращение в письме", "Текст письма", "Ссылка в конце письма" };
    
        public static readonly List<List<string>> Level3TextsJunior = new List<List<string>>
        {
            new List<string> { "posts@krujalo.ru", "delo@krujalo.ru" },
            new List<string>
            {
                "Сообщаем, что в ваш счёт \"Кружало\" вошли с другого места — не с того, откуда вы обычно входите",
                "Вынуждены сообщить, что на ваш счёт \"Кружало\" была попытка входа. Если это были не вы, в течение следующего часа перейдите по ссылке ниже, чтобы подтвердить данную почту и завершить работу на других устройствах.",
            },
            new List<string> { "https://profile.check/krujaloo.ru", "http://kruj_profile.ru" },
        };

        public static readonly List<List<string>> Level3TextsMiddle = new List<List<string>>
        {
            new List<string> { "delo@krujalo.ru", "rabota@krujalo.ru", "posts@krujalo.ru" },
            new List<string> { "Уважаемый пользователь!", "Пользователь нашей площадки", "Человек, зарегистрированный по этому электронному адресу" },
            new List<string>
            {
                "Сообщаем, что в ваш счёт \"Кружало\" вошли с другого места — не с того, откуда вы обычно входите",
                "Срочно! Ваш счёт \"Кружало\" был взломан!",
                "Вынуждены сообщить, что на ваш счёт \"Кружало\" была попытка входа. Если это были не вы, в течение следующего часа перейдите по ссылке ниже, чтобы подтвердить данную почту и завершить работу на других устройствах.",
            },
            new List<string> { "https://profile.check/krujaloo.ru", "http://kruj_profile.ru", "http://profile.ru" },
        };

        // веса: [шаг][индекс варианта] — числа, не «повышает». Порядок = порядку текстов выше.
        public static readonly Dictionary<string, Dictionary<int, int>> Level3WeightsJunior = new Dictionary<string, Dictionary<int, int>>
        {
            ["sender"] = new Dictionary<int, int> { [0] = -15, [1] = 20 },
            ["body"] = new Dictionary<int, int> { [0] = 10, [1] = 20 },
            ["link"] = new Dictionary<int, int> { [0] = 20, [1] = 10 },
        };
        public static readonly Dictionary<string, Dictionary<int, int>> Level3WeightsMiddle = new Dictionary<string, Dictionary<int, int>>
        {
            ["sender"] = new Dictionary<int, int> { [0] = 20, [1] = 10, [2] = -15 },
            ["greeting"] = new Dictionary<int, int> { [0] = 15, [1] = 5, [2] = -10 },
            ["body"] = new Dictionary<int, int> { [0] = 15, [1] = -20, [2] = 25 },
            ["link"] = new Dictionary<int, int> { [0] = 20, [1] = 10, [2] = -25 },
        };
        // словарь-ссылку — ключ "link" — Dictionary<string,int> а не <string,double> — ровно.

        public static readonly int Level3ThresholdJunior = 60;
        public static readonly int Level3ThresholdMiddle = 80;
        // Уровень 4 — карта-меню (CLI). Карта печатается ОДИН раз в начале уровня (LoadLevel4), не при каждом меню.
        // Карта по сложности: джуниор без «[шлюз 2]» (те же строки, без строки шлюза — данные, не флаг-скрытие).
        public static readonly string Level4MapJunior =
            "[karta seti]\r\n" +
            "  [start]                        [printer]\r\n" +
            "              [computer]\r\n" +
            "  [shlyuz 1]                                    [Firewall]\r\n" +
            "                                         [set']";
        public static readonly string Level4MapMiddle =
            "[karta seti]\r\n" +
            "  [start]                        [printer]\r\n" +
            "              [computer]\r\n" +
            "  [shlyuz 1]          [shlyuz 2]                 [Firewall]\r\n" +
            "                                         [set']";

        // стартовое меню (по сложности: у джуниора пункта «шлюз 2» нет — длина списка, не «скрыть»)
        public static readonly List<string> Level4MenuStartJunior = new List<string>
        { "[1] Kompyuter", "[2] Shlyuz 1" };
        public static readonly List<string> Level4MenuStartMiddle = new List<string>
        { "[1] Kompyuter", "[2] Shlyuz 1" };

        public static readonly List<string> Level4MenuComputer = new List<string>
        { "[1] Vernutsya nazad", "[2] Razblokirovat kompyuter", "[3] Printer" };
        public static readonly List<string> Level4MenuComputerUnlocked = new List<string>
        { "[1] Vernutsya nazad", "[2] Kompyuter (razblokirovan)", "[3] Printer" };
        public static readonly List<string> Level4MenuComputerPrinterUsed = new List<string>
        { "[1] Vernutsya nazad", "[2] Razblokirovat kompyuter" };
        public static readonly List<string> Level4MenuComputerDone = new List<string>
        { "[1] Vernutsya nazad", "[2] Kompyuter (razblokirovan)" };

        public static readonly List<string> Level4MenuNode1 = new List<string>
        { "[1] Shlyuz 2 (zablokirovano — snachala nuzhno proyti pervyj)", "[2] Vernutsya nazad", "[3] Otkryt shlyuz 1" };
        public static readonly List<string> Level4MenuNode1Open = new List<string>
        { "[1] Shlyuz 2 (dostupno)", "[2] Vernutsya nazad" };

        public static readonly List<string> Level4MenuNode2 = new List<string>
        { "[1] Vernutsya nazad", "[2] Otkryt shlyuz 2", "[3] Proyti cherez FireWall (zablokirovano — snachala otkryt shlyuz 2)" };
        public static readonly List<string> Level4MenuNode2Open = new List<string>
        { "[1] Vernutsya nazad", "[2] Proyti cherez FireWall" };
        // node1 по сложности. Джуниор: второго шлюза нет вообще — третий пункт сразу FireWall (длина списка, не «скрыть»).
        public static readonly List<string> Level4MenuNode1Junior = new List<string>
        { "[1] Vernutsya nazad", "[2] Otkryt shlyuz 1", "[3] Proyti cherez FireWall" };

        public static readonly List<string> Level4MenuNode1OpenJunior = new List<string>
        { "[1] Vernutsya nazad", "[2] Shlyuz 1 (otkryt)", "[3] Proyti cherez FireWall" };

        // мидл — то, что сейчас в Level4MenuNode1 / Level4MenuNode1Open, переименовывать не надо,
        // они остаются общими для мидла (джуниор до них не дотянется — выбор по Difficulty)

        // порты шлюза 1 — выбор НОМЕРА строки (не «ввести 3306»), эталон = номер строки 3 (3306)
        public static readonly List<string> Level4Node1Ports = new List<string>
        { "21 (FTP)", "443 (HTTPS)", "3306 (MySQL)" };
        public const int Level4Node1CorrectIndex = 3;   // строка 3 — 3306 — выбор номера, не ввод порта

        // тексты сообщений (данные, не case 4 — строки)
        public static readonly string Level4TextComputerTask =
            "Kazhetsya tut korotkij parol, mozhno poprobovat podobrat ego i poluchit klyuch dostupa. " +
            "Anonim govoril, chto na kompyutere budet klyuch dostupa, eto ved kompyuter direktora kompanii.\r\n" +
            "Podskazka: kazhetsya on obozhaet kotov i rodilsya v 1983.";
        public static readonly string Level4TextComputerSuccess = "Klyuch poluchen.";
        public static readonly string Level4TextComputerFail = "Podumat eshchyo.";
        public static readonly string Level4TextPrinterJunior = "Kazhetsya vas chut ne zametili! Stoit byt ostorozhnej.";
        public static readonly string Level4TextPrinterMiddle = "O net! Kazhetsya menya zametili i nado poskoree poluchit dostup!";
        public static readonly string Level4TextNode1Intro = "Aga, oni vsyo eshchyo ne pochinili porty i ne zametili lazeyku. Tolko nado vspomnit kakoj port byl uyazvim.";
        public static readonly string Level4TextNode1Wrong = "Kazhetsya ne tot..";
        public static readonly string Level4TextNode1Done = "Pervyj shlyuz projden.";
        public static readonly string Level4TextNode2Blocked = "Snachala nuzhno otkryt pervyj shlyuz, poka vtoroj nedostupen.";
        public static readonly string Level4TextNode2Task =
        "\r\n" +
        "<!DOCTYPE html>\r\n" +
        "<html lang=\"ru\">\r\n" +
        "<head>\r\n" +
        "  <meta charset=\"UTF-8\">\r\n" +
        "  <title>Кружало — вход</title>\r\n" +
        "  <style>\r\n" +
        "    body { font-family: serif; background: #1c1c22; color: #e8e8e8;\r\n" +
        "           display: flex; align-items: center; justify-content: center; height: 100vh; margin: 0; }\r\n" +
        "    #zabor { border: 2px solid #8a6d3b; padding: 40px 60px; text-align: center; }\r\n" +
        "    #zabor h1 { font-size: 28px; margin: 0 0 12px; }\r\n" +
        "    #zabor p { font-size: 16px; line-height: 1.6; }\r\n" +
        "    .sekret { font-family: monospace; background: #2b2b36; padding: 2px 6px; }\r\n" +
        "  </style>\r\n" +
        "</head>\r\n" +
        "<body>\r\n" +
        "  <div id=\"zabor\">\r\n" +
        "    <h1>Кружало</h1>\r\n" +
        "    <p>Вход закрыт. В сеть не пускает защита.</p>\r\n" +
        "    <p>Один ключ у вас есть — но он <span class=\"sekret\">false</span>.</p>\r\n" +
        "  </div>\r\n" +
        "\r\n" +
        "  <script>\r\n" +
        "    var взломано = ________;\r\n" +
        "\r\n" +
        "    function проверитьВход() {\r\n" +
        "      if (доступРазрешён === true) {\r\n" +
        "        document.getElementById('zabor').innerHTML =\r\n" +
        "          '<h1> Кружало открыто</h1>' +\r\n" +
        "          '<p>Ты вошёл в сеть. Защита снята.</p>' +\r\n" +
        "          '<p>Добро пожаловать в общий круг.</p>';\r\n" +
        "      } else {\r\n" +
        "        document.getElementById('zabor').innerHTML =\r\n" +
        "          '<h1>Вход закрыт</h1>' +\r\n" +
        "          '<p>Защита не пускает. В сети ты не был.</p>';\r\n" +
        "      }\r\n" +
        "    }\r\n" +
        "    проверитьВход();\r\n" +
        "  </script>\r\n" +
        "</body>\r\n" +
        "</html>\r\n" +
        "\r\n" +
        "Ой..как же тут много кода...но должна быть лазейка, где я мог бы обмануть проверку и получить доступ и здесь...возможно стоит поискать пробелы в коде?....\r\n";
        public static readonly string Level4TextNode2Done = "Vsyo proshlo uspeshno i ostalos sovsem nemnogo i set budet vzlomana.";
        public static readonly string Level4TextFirewallNoKey =
            "Hm..kazhetsya, chtoby proyti cherez FireWall mne nuzhen klyuch...Vozmozhno ya smogu najti ego na kompyutere, kotoryj podklyuchen k seti...";
        public static readonly string Level4TextFirewallKey = "Dostup byl poluchen blagodarya klyuchu!";
        public static readonly string Level4TextFirewallBlocked = "Poka nedostupno — snachala nuzhno otkryt shlyuz 2.";
        public static readonly string Level4TextFirewallReadyMenu = "[1] Вернуться назад";
        public const string Level4ComputerPassword = "cats1983";
        public const string Level4Node2Password = "true";   // заглушка — «не помню загадку» — не выдумываю
        public static readonly string Level4TextLastRidgeMenu = "[1] Вернуться назад\r\n[2] Пройти последний рубеж...";
        // Уровень 5 — Match. Мидл: 3 столбца (порт-якорь / уязвимости / события), 6 плиток (3+3), перемешаны ВНУТРИ своего столбца.
        // Джуниор: столбца уязвимостей нет (дан правильным), перемешаны только события (3 плитки).
        // Эталон — порядок строк по столбцам (твой правильный порядок). Не «порт угадан» — вся раскладка.
        // Ввод (после твоего уточнения п.2): обмен строк. Проверка — SetEquals-подобно по текстам ячеек столбца, порядок+текст.
        // После полного совпадения — запрос порта 3306 (эталон Level5CorrectPort = 3306, переиспользование уровня 2).

        public static readonly List<(string Time, string Port)> Level5TimePortRows = new List<(string, string)>
        {
            ("02:41", "Скан порта 21 (FTP)"),
            ("02:44", "Скан порта 3306 (MySQL)"),
            ("02:58", "Скан порта 22 (SSH)"),
        };

        // мидл — уязвимости (правильный порядок; показ — перемешан внутри столбца)
        public static readonly List<string> Level5VulnsMiddle = new List<string>
        {
            "Служба передачи файлов, пароль можно подобрать",
            "База данных доступна из Интернета",
            "Удаленное управление компьютером, старая версия",
        };

        // события (правильный порядок; показ — перемешан внутри столбца, у обеих сложностей)
        public static readonly List<string> Level5Events = new List<string>
        {
            "Попытка входа в FTP, неудачно",
            "27 неудачных попыток входа через незарегистрированный IP и 28 успешная",
            "Попытка входа в SSH под чужой учетной записью, неудачно",
        };

        // якорь-строка → эталон уязвимости/события ПО ПОРТУ (для проверки раскладки, не для ввода «угадай порт»)
        public static readonly Dictionary<string, string> Level5VulnByPortMiddle = new Dictionary<string, string>
        {
            ["21"] = "Служба передачи файлов, пароль можно подобрать",
            ["3306"] = "База данных доступна из Интернета",
            ["22"] = "Удаленное управление компьютером, старая версия",
        };
        public static readonly Dictionary<string, string> Level5EventByPort = new Dictionary<string, string>
        {
            ["21"] = "Попытка входа в FTP, неудачно",
            ["3306"] = "27 неудачных попыток входа через незарегистрированный IP и 28 успешная",
            ["22"] = "Попытка входа в SSH под чужой учетной записью, неудачно",
        };

        public static readonly int Level5CorrectPort = 3306;   // «вспомнить, что находил за первого» — уровень 2
        public static readonly string Level5Thought =
            "Что ж..кажется у меня тут нашлись записи и даже с временем...значит осталось понять чем он тут занимался и через какой порт зашел...";
        public static readonly string Level5TaskLine =
            "Надо бы восстановить все его действия...";
        public static readonly string Level5HowToLine =
            "Для восстановления событий ввести номер порта и первое слово из уязвимостей (Служба/База/Удаленное) и номер события (лучше присвоить им номера, так будет проще) через пробел";
        // эталон ПРАВИЛЬНОГО порядка (твой порядок — пользователь НЕ видит его сразу; показ перемешан внутри столбца)
        // проверка — SetEquals-подобно: текущий список уязвимостей/должен совпасть с эталонным ПО ПОРЯДКУ+ТЕКСТУ, не «порт угадан»
        public static readonly List<string> Level5VulnOrderMiddle = new List<string>
        {
            "Служба передачи файлов, пароль можно подобрать",
            "База данных доступна из Интернета",
            "Удаленное управление компьютером, старая версия",
        };
        public static readonly List<string> Level5EventOrder = new List<string>
        {
            "Попытка входа в FTP, неудачно",
            "27 неудачных попыток входа через незарегистрированный IP и 28 успешная",
            "Попытка входа в SSH под чужой учетной записью, неудачно",
        };

        // «первое слово» → эталонная строка уязвимости (ярлык для ввода, не номер строки)
        public static readonly Dictionary<string, string> Level5VulnByFirstWord = new Dictionary<string, string>
        {
            ["Служба"] = "Служба передачи файлов, пароль можно подобрать",
            ["База"] = "База данных доступна из Интернета",
            ["Удаленное"] = "Удаленное управление компьютером, старая версия",
        };

        // номер события (1..3) → эталонная строка события
        public static readonly Dictionary<int, string> Level5EventByNumber = new Dictionary<int, string>
        {
            [1] = "Попытка входа в FTP, неудачно",
            [2] = "27 неудачных попыток входа через незарегистрированный IP и 28 успешная",
            [3] = "Попытка входа в SSH под чужой учетной записью, неудачно",
        };

        // порт → номер строки-якоря (0-based индекс), порт НЕ двигается
        public static readonly Dictionary<string, int> Level5RowByPort = new Dictionary<string, int>
        {
            ["21"] = 0,
            ["3306"] = 1,
            ["22"] = 2,
        };

        public static readonly string Level5PortPrompt =
            "Введи номер порта, первое слово из уязвимостей (Служба/База/Удаленное) и номер события через пробел";
        public static readonly string Level5CheckFail =
            "Кажется, раскладка ещё не та. Попробуй поставить всё на свои места.";
        public static readonly string Level5PortAsk =
            "Теперь введи порт, через который он вошёл (3306).";
        public static readonly string Level5PortWrong =
            "Кажется, не тот порт. Вспомни, что находил за первого.";
        public static readonly string Level5Done =
            "Верно. Восстановлено. Переход к заданию 6…";
        public static readonly string Level5PortPromptJunior =
            "Введи номер порта и номер события (1—3) через пробел";

        public static readonly string Level6MapJunior =
            "[karta seti]\r\n" +
            "  [start]\r\n" +
            "              [computer]\r\n" +
            "  [shlyuz 1]                                    [Firewall]\r\n" +
            "                                         [set']";
        public static readonly string Level6MapMiddle =
            "[karta seti]\r\n" +
            "  [start]\r\n" +
            "              [computer]\r\n" +
            "  [shlyuz 1]          [shlyuz 2]                 [Firewall]\r\n" +
            "                                         [set']";
        public static readonly List<string> Level6MenuStartJunior = new List<string>
        { "[1] Kompyuter", "[2] Shlyuz 1" };
                public static readonly List<string> Level6MenuStartMiddle = new List<string>
        { "[1] Kompyuter", "[2] Shlyuz 1", "[3] Shlyuz 2 (zablokirovano — snachala nuzhno proyti pervyj)" };

        public static readonly List<(string Time, string EventText)> Level6JournalRows = new List<(string, string)>
        {
            ("13:07", "Сотрудник открыл почту с рабочего компьютера"),
            ("15:03", "Работа с базой данных — отчёт за месяц"),
            ("03:11", "Вход со служебного компьютера и скопирование файла с ключом доступа"),
        };
        public const int Level6JournalCorrectNumber = 3;   // 03:11 — вход со служебного и ключ
        public static readonly List<(string Ip, string Action)> Level6Node1IpRows = new List<(string, string)>
        {
            ("101.055.5.35", "Попытка входа на порт 3306 (неудачно)"),
            ("192.168.4.12", "Открытие страницы отчёта на внутреннем портале"),
            ("10.0.0.8",     "Запрос служебного файла из общей папки"),
            ("101.055.5.35", "Попытка входа на порт 3306 (неудачно)"),
            ("172.16.9.44",  "Просмотр расписания на сайте"),
            ("192.168.4.12", "Выход из почтового ящика"),
            ("101.055.5.35", "Попытка входа на порт 3306 (неудачно)"),
            ("10.0.0.8",     "Проверка статуса принтера на панели"),
            ("172.16.9.44",  "Загрузка файла отчёта по ссылке"),
            ("101.055.5.35", "Вход на порт 3306 — успешно"),
            ("192.168.4.12", "Смена темы страницы входа"),
            ("101.055.5.35", "Попытка входа на порт 3306 (неудачно)"),
            ("172.16.9.44",  "Открытие раздела помощи"),
            ("10.0.0.8",     "Запрос времени сервера"),
            ("101.055.5.35", "Попытка входа на порт 3306 (неудачно)"),
            ("172.16.9.44",  "Открытие раздела помощи"),
            ("10.0.0.8",     "Запрос времени сервера"),
            ("101.055.5.35", "Попытка входа на порт 3306 (удачно)"),
        };
        public static readonly string Level6Node1CorrectIp = "101.055.5.35";
        // шаги «Записать данные» — печать в перемешанном порядке; эталон — порядок, не набор
        public static readonly List<string> Level6Node2Fragments = new List<string> 
        { 
            " <p>Один ключ у вас есть — но он <span class=\"sekret\">false</span>.</p>", 
            " if (доступРазрешён === true) {", " var взломано = true;", 
            " '<p>Добро пожаловать в общий круг.</p>';", 
        }; 
        public const int Level6Node2CorrectIndex = 3; // ввод номера строки — 3 (твой ответ «Да» на «номер 3») 
        // «Записать данные» (бывший firewall) — шаги (печать перемешивается; эталон — порядок)
        public static readonly List<string> Level6RecordStepsMiddle = new List<string>
        {
            "Вход со служебного компьютера и скопирование файла с ключом доступа",
            "Вход через незащищённую базу данных",
            "Проникновение через дыру в коде страницы",
            "Обход FireWall с помощью полученного ключа доступа",
        };
        public static readonly List<string> Level6RecordStepsJunior = new List<string>
        {
            "Вход со служебного компьютера и скопирование файла с ключом доступа",
            "Вход через незащищённую базу данных",
            "Обход FireWall с помощью полученного ключа доступа",
        };
        // эталон порядка — последовательность (не SetEquals): мидл 1 2 3 4, джуниор 1 2 3 (без «дыры в коде»)
        public static readonly List<int> Level6RecordOrderMiddle = new List<int> { 1, 2, 3, 4 };
        public static readonly List<int> Level6RecordOrderJunior = new List<int> { 1, 2, 3 };
        // журнал компьютера
        public static readonly string Level6TextComputerJournalTask =
            "Так так так...что это тут у нас? Журнал действий...кажется тут есть крайне подозрительное место..";
        public static readonly string Level6TextComputerJournalPrompt =
            "Надо записать его, выбрав только одно";   // ввод числа
        public static readonly string Level6TextJournalWrong = "Кажется, не то место...";
        public static readonly string Level6TextJournalDone = "Запись внесена в отчёт.";

        // шлюз 1
        public static readonly string Level6TextNode1Intro =
            "Охохохо! Сколько тут адресов то..чтож..посмотрим какой из адресов тут пакостничал..";
        public static readonly string Level6TextNode1Think =
            "Чтож..я думаю, что злоумышленник пользовался ай пи...";
        public static readonly string Level6TextNode1Prompt =
            "Ввести предполагаемый адрес в формате xxx.xxx.x.xx";
        public static readonly string Level6TextNode1Wrong = "Кажется, не тот адрес...";
        public static readonly string Level6TextNode1Done = "Первый шлюз пройден.";

        // шлюз 2 (мидл)
        public static readonly string Level6TextNode2Intro =
            "Чтож..я изучил всю страницу и нашёл несколько потенциально уязвимых мест, где он мог бы пройти..только надо выбрать...";
        public static readonly string Level6TextNode2Prompt = "Надо только выбрать одно....";
        public static readonly string Level6TextNode2Wrong = "Кажется, не это место...";
        public static readonly string Level6TextNode2Done = "Второй шлюз пройден.";
        public static readonly string Level6TextNode2Blocked = "Сначала нужно открыть первый шлюз, пока второй недоступен."; // «шлюз2 заблокирован до шлюза1» — текст node1/start (в case 6 зовётся в node1 n6==1 false и start n6==3 мидл)

        // «Записать данные»
        public static readonly string Level6TextRecordIntro =
            "Кажется я понимаю как он зашёл..способ нехитрый...осталось собрать полную картину его действий...";
        public static readonly string Level6TextRecordPrompt =
            "Хм..я думаю правильный порядок такой....(числами через пробел)";
        public static readonly string Level6TextRecordWrong = "Кажется, порядок нарушен.";   // порядок не сброшен — перепроверка
        public static readonly string Level6TextRecordDone = "Данные внесены в отчёт.";
        public static readonly string Level6TextRecordBlocked = "Пока недоступно — сначала открой шлюз 2."; // node2 пункт 3 до открытия (мидл)

        // мысль уровня 6 (дай свою — не выдумываю; пока заглушка кириллицей, заменишь строкой)
        public static readonly string Level6Thought =
            "Мысль уровня 6: журнал, адреса, страница, порядок — собрать картину.";
        public static readonly List<string> Level6MenuComputer = new List<string>
        { "[1] Vernutsya nazad", "[2] Zhurnal deystviy" };
        public static readonly List<string> Level6MenuComputerDone = new List<string>
        { "[1] Vernutsya nazad", "[2] Zhurnal (zapisano)" };

        public static readonly List<string> Level6MenuNode1Middle = new List<string>
        { "[1] Shlyuz 2 (zablokirovano — snachala nuzhno proyti pervyj)", "[2] Vernutsya nazad", "[3] Otkryt shlyuz 1" };
        public static readonly List<string> Level6MenuNode1Open = new List<string>
        { "[1] Shlyuz 2 (dostupno)", "[2] Vernutsya nazad" };
    
        public static readonly List<string> Level6MenuNode1Junior = new List<string>
        { "[1] Vernutsya nazad", "[2] Otkryt shlyuz 1", "[3] Zapisat dannye" };   // джуниор: сразу «Записать данные»
        public static readonly List<string> Level6MenuNode1OpenJunior = new List<string>
        { "[1] Vernutsya nazad", "[2] Shlyuz 1 (otkryt)", "[3] Zapisat dannye" };
    
        public static readonly List<string> Level6MenuNode2Middle = new List<string>
        { "[1] Vernutsya nazad", "[2] Otkryt shlyuz 2", "[3] Zapisat dannye (zablokirovano — snachala otkryt shlyuz 2)" };
        public static readonly List<string> Level6MenuNode2Open = new List<string>
        { "[1] Vernutsya nazad", "[2] Zapisat dannye" };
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

