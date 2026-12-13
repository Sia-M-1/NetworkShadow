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
        public string Difficulty { get; private set; } = "Джуниор";
        public int Level { get; private set; } = 1;
        private readonly Random _rnd = new Random();
        private readonly List<int> _enteredNumbers = new List<int>();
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
        private int _level6Stage;                      
        private bool _computerJournalDone, _recordDone;
        private string _level6Screen = "start", _level6Prev = "start";
        private List<string> _level6RecordSteps = new List<string>();   
        private bool _recordShuffled;                                 

        public GameForm() : this("Джуниор", 1) { }   

        public GameForm(string difficulty, int level)
        {
            Difficulty = difficulty ?? "Джуниор";
            Level = level;

            InitializeComponent();

            // Общий вид терминала
            textBoxThoughts.BackColor = Color.Black;
            textBoxLog.BackColor = Color.Black;
            textBoxInput.BackColor = Color.Black;
            textBoxThoughts.ForeColor = Color.Violet;   // Сменится в LoadLevel по уровню
            textBoxLog.ForeColor = Color.Violet;
            textBoxInput.ForeColor = Color.Violet;
            textBoxThoughts.Font = new Font("Courier New", 14);
            textBoxLog.Font = new Font("Courier New", 14);
            textBoxInput.Font = new Font("Courier New", 14);
            textBoxInput.KeyDown += textBoxInput_KeyDown;
            // Стрелка и звук 
            SoundButton.Apply(buttonSound);
            buttonSound.Location = new Point(ClientSize.Width - buttonSound.Width - 10, 10);
            buttonBack.Location = new Point(10, 10);
            buttonBack.Click += buttonBack_Click;
            buttonYes.Click += buttonYes_Click;
            buttonNo.Click += buttonNo_Click;
            buttonOk.Click += buttonOk_Click;
            Resize += GameForm_Resize;
            // Кат-сцена cutscene_0 ПЕРЕД уровнем 1, один раз, только при старте с 1 уровня.
            if (Level == 1)
            {
                HideGameUiForCutscene();
                using (var cutscene = new CutsceneForm("cutscene_0"))
                {
                    if (cutscene.ShowDialog(this) == DialogResult.OK)
                        LoadLevel(1);
                    else
                        LoadLevel(1);  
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
        //Ввод: Enter
        private void textBoxInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;                 
            string raw = textBoxInput.Text.Trim();
            if (raw.Length == 0) return;              
            if (Level == 4)
                textBoxLog.AppendText("[DBG] key4 raw=" + raw + " scr=" + _level4Screen + " prev=" + _level4Prev + " compUnlocked=" + _computerUnlocked + " node1Open=" + _node1Open + Environment.NewLine);
            textBoxLog.AppendText("> " + raw + Environment.NewLine);
            textBoxInput.Clear();

            switch (Level)
            {
                case 1:
                    if (_level1Answered)
                    {
                        if (int.TryParse(raw, out _))
                        {
                            _enteredNumbers.Clear();
                            _level1Answered = false;
                            textBoxLog.AppendText("Лучше начать заново. Ввести 4 номера" + Environment.NewLine);
                        }
                        return;
                    }
                    if (!int.TryParse(raw, out int num) || num < 1 || num > _shownCandidates.Count)
                    {
                        textBoxLog.AppendText("Стоит перепроверить и ввести номер из списка" + Environment.NewLine);
                        return;
                    }
                    _enteredNumbers.Add(num);
                    if (_enteredNumbers.Count == 4)
                    {
                        _level1Answered = true;      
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
                            textBoxLog.AppendText("Нужно ввести номер порта и состояние (\"[номер] [состояние]\")." + Environment.NewLine);
                            return;
                        }
                        if (p == LevelData.Level2CorrectPort && parts[1] == LevelData.Level2CorrectState)
                        {
                            _middleStates[p] = parts[1];
                            textBoxLog.AppendText(LevelData.Level2Comment(p) + Environment.NewLine);
                        }
                        else if (p == LevelData.Level2CorrectPort)
                        {
                            textBoxLog.AppendText("Кажется этот порт не подходит...надо присмотреться к другим" + Environment.NewLine);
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
                            textBoxLog.AppendText("Теперь надо ввести выбранный порт" + Environment.NewLine);
                        }

                    }
                    else
                    {
                        if (!int.TryParse(raw, out int chosen) || chosen < 1)
                        {
                            textBoxLog.AppendText("Нужно ввести номер порта" + Environment.NewLine);
                            return;
                        }
                        if (_juniorChecked.Contains(chosen) && Difficulty != "Мддл")
                        {
                            textBoxLog.AppendText("Уже проверял этот порт..." + Environment.NewLine);
                            return;
                        }
                        if (Difficulty != "Мддл")
                            _juniorChecked.Add(chosen);
                        if (chosen == LevelData.Level2CorrectPort)
                        {
                            textBoxLog.AppendText("Верно!" + Environment.NewLine);
                            OnLevelPassed();
                        }
                        else
                        {
                            textBoxLog.AppendText("Кажется этот порт не подходит...надо присмотреться к другим" + Environment.NewLine);
                        }
                    }
                    break;
                case 3:
                    if (_level3Answered)                               
                    {
                        if (int.TryParse(raw, out _)) { _trustScore = 0; _level3Choices.Clear(); _level3Step = 0; _level3Answered = false; textBoxLog.AppendText("Начало с выбора 1" + Environment.NewLine); }
                        return;
                    }
                    var steps3 = Difficulty == "Мддл" ? LevelData.Level3StepsMiddle : LevelData.Level3StepsJunior;
                    var counts3 = Difficulty == "Мддл" ? LevelData.Level3VariantsCountMiddle : LevelData.Level3VariantsCountJunior;
                    var weights3 = Difficulty == "Мддл" ? LevelData.Level3WeightsMiddle : LevelData.Level3WeightsJunior;
                    int maxVar = counts3[_level3Step];                  
                    if (!int.TryParse(raw, out int v3) || v3 < 1 || v3 > maxVar)
                    { textBoxLog.AppendText("Нужно ввести номер варианта из списка" + Environment.NewLine); return; }
                    int idx3 = v3 - 1;                                 
                    _level3Choices.Add(idx3);
                    _trustScore += weights3[steps3[_level3Step]][idx3]; 
                    PrintTrustBar();                                     
                    _level3Step++;
                    if (_level3Step < steps3.Count) { PrintLevel3Step(); }   
                    else
                    {                                                   
                        int thr = Difficulty == "Мддл" ? LevelData.Level3ThresholdMiddle : LevelData.Level3ThresholdJunior;
                        if (_trustScore >= thr)                          
                        {
                            textBoxLog.AppendText("Верно! Письмо достаточно правдоподобно" + Environment.NewLine);
                            OnLevelPassed();                             
                        }
                        else
                        {
                            textBoxLog.AppendText("Письмо выглядит слишком подозрительно..надо бы подумать ещё..." + Environment.NewLine);
                            _level3Answered = true;                      
                        }
                    }
                    break;
                case 4:
                    // Пароль текст
                    if (_level4Screen == "computer-password" || _level4Screen == "node2-password")
                    {
                        if (_level4Screen == "computer-password")
                        {
                            if (raw == LevelData.Level4ComputerPassword)      // cats1983
                            {
                                _computerUnlocked = true; _hasKey = true;
                                textBoxLog.AppendText(LevelData.Level4TextComputerSuccess + Environment.NewLine);
                                _level4Screen = "computer";                   
                            }
                            else
                            {
                                textBoxLog.AppendText(LevelData.Level4TextComputerFail + Environment.NewLine);  
                                                                                                               
                            }
                        }
                        else // node2-password
                        {
                            if (raw == LevelData.Level4Node2Password)         
                            {
                                _node2Open = true; textBoxLog.AppendText(LevelData.Level4TextNode2Done + Environment.NewLine);
                                _level4Screen = "node2";
                            }
                            else
                            {
                                textBoxLog.AppendText(LevelData.Level4TextComputerFail + Environment.NewLine);
                            }
                        }
                        PrintLevel4Menu();     
                        break;                 
                    }
                    int n4;
                    if (!int.TryParse(raw, out n4) || n4 < 1) { textBoxLog.AppendText("Нужно вводить номер из меню" + Environment.NewLine); break; }
                    switch (_level4Screen)
                    {
                        case "start":
                            if (n4 == 1) { _level4Prev = "start"; _level4Screen = "computer"; PrintLevel4Menu(); }
                            else if (n4 == 2) { _level4Prev = "start"; _level4Screen = "node1"; PrintLevel4Menu(); }
                            else if (n4 == 3 && Difficulty == "Мддл") { textBoxLog.AppendText(LevelData.Level4TextNode2Blocked + Environment.NewLine); PrintLevel4Menu(); }  
                            else { textBoxLog.AppendText("Нужно вводить номер из меню" + Environment.NewLine); }
                            break;
                        case "computer":
                            if (n4 == 1) { _level4Screen = _level4Prev; PrintLevel4Menu(); }              
                            else if (n4 == 2) { textBoxLog.AppendText(LevelData.Level4TextComputerTask + Environment.NewLine); _level4Screen = "computer-password"; PrintLevel4Menu(); }
                            else if (n4 == 3 && Difficulty == "Мддл" && _node1Open) { _printerUsed = true; textBoxLog.AppendText((Difficulty == "Мддл" ? LevelData.Level4TextPrinterMiddle : LevelData.Level4TextPrinterJunior) + Environment.NewLine); PrintLevel4Menu(); }
                            else if (n4 == 3) { _printerUsed = true; textBoxLog.AppendText((Difficulty == "Мддл" ? LevelData.Level4TextPrinterMiddle : LevelData.Level4TextPrinterJunior) + Environment.NewLine); PrintLevel4Menu(); }  
                            else { textBoxLog.AppendText("Нужно вводить номер из меню" + Environment.NewLine); }
                            break;
                        case "computer-password":
                            if (raw == LevelData.Level4ComputerPassword)     
                            {
                                _computerUnlocked = true; _hasKey = true;
                                textBoxLog.AppendText(LevelData.Level4TextComputerSuccess + Environment.NewLine);   
                                _level4Screen = "computer"; PrintLevel4Menu();   
                            }
                            else { textBoxLog.AppendText(LevelData.Level4TextComputerFail + Environment.NewLine); }  
                            break;
                        case "node2-password":
                            if (raw == LevelData.Level4Node2Password)        
                            {
                                _node2Open = true; textBoxLog.AppendText(LevelData.Level4TextNode2Done + Environment.NewLine); _level4Screen = "node2"; PrintLevel4Menu();
                            }
                            else { textBoxLog.AppendText(LevelData.Level4TextComputerFail + Environment.NewLine); }
                            break;
                        case "node1":
                            if (Difficulty == "Мддл")
                            {
                                // Мидл шлюз 2 (заблокирован, пока шлюз 1 не открыт; после открытия переход в node2)
                                if (n4 == 1)
                                {
                                    if (_node1Open) { _level4Prev = "node1"; _level4Screen = "node2"; PrintLevel4Menu(); }  
                                    else { textBoxLog.AppendText(LevelData.Level4TextNode2Blocked + Environment.NewLine); PrintLevel4Menu(); }  
                                }
                                else if (n4 == 2) { _level4Screen = _level4Prev; PrintLevel4Menu(); }     
                                else if (n4 == 3) { textBoxLog.AppendText(LevelData.Level4TextNode1Intro + Environment.NewLine); _level4Screen = "node1-ports"; PrintLevel4Menu(); }  
                                else { textBoxLog.AppendText("Нужно вводить номер из меню" + Environment.NewLine); }
                            }
                            else
                            {
                                if (n4 == 1) { _level4Screen = _level4Prev; PrintLevel4Menu(); }
                                else if (n4 == 2) { textBoxLog.AppendText(LevelData.Level4TextNode1Intro + Environment.NewLine); _level4Screen = "node1-ports"; PrintLevel4Menu(); }
                                else if (n4 == 3)
                                {
                                    if (_computerUnlocked && _node1Open)
                                    {
                                        _firewallPassed = true; OnLevelPassed();         
                                    }
                                    else
                                    {
                                        textBoxLog.AppendText(LevelData.Level4TextFirewallNoKey + Environment.NewLine);  
                                        PrintLevel4Menu();     
                                    }
                                }
                                else { textBoxLog.AppendText("Нужно вводить номер из меню" + Environment.NewLine); }
                            }
                            break;
                        case "node1-ports":
                            if (n4 == LevelData.Level4Node1CorrectIndex) { _node1Open = true; textBoxLog.AppendText(LevelData.Level4TextNode1Done + Environment.NewLine); _level4Screen = "node1"; PrintLevel4Menu(); }  
                            else if (n4 >= 1 && n4 <= LevelData.Level4Node1Ports.Count) { textBoxLog.AppendText(LevelData.Level4TextNode1Wrong + Environment.NewLine); PrintLevel4Menu(); }  
                            else { textBoxLog.AppendText("Нужно вводить номер из списка" + Environment.NewLine); }
                            break;
                        case "node2":
                            if (n4 == 1) { _level4Screen = _level4Prev; PrintLevel4Menu(); }                        
                            else if (n4 == 2 && !_node2Open) { textBoxLog.AppendText(LevelData.Level4TextNode2Task + Environment.NewLine); _level4Screen = "node2-password"; PrintLevel4Menu(); } 
                            else if (n4 == 2 && _node2Open) { _firewallPassed = true; OnLevelPassed(); }         
                            else if (n4 == 3 && !_node2Open) { textBoxLog.AppendText(LevelData.Level4TextFirewallBlocked + Environment.NewLine); PrintLevel4Menu(); }  // До открытия пункт 3 заблокировано
                            else { textBoxLog.AppendText("Нужно вводить номер из меню" + Environment.NewLine); }
                            break;
                        case "firewall":
                            if (n4 == 1) { if (!_hasKey) { _level4Screen = "start"; PrintLevel4Menu(); } else { _level4Screen = _level4Prev; PrintLevel4Menu(); } }  
                            else if (n4 == 2) { if (_hasKey) { textBoxLog.AppendText(LevelData.Level4TextFirewallKey + Environment.NewLine); _level4Screen = "firewall-ready"; PrintLevel4Menu(); } else { textBoxLog.AppendText(LevelData.Level4TextFirewallNoKey + Environment.NewLine); PrintLevel4Menu(); } } 
                            else { textBoxLog.AppendText("Нужно вводить номер из меню" + Environment.NewLine); }
                            break;
                        case "firewall-ready":
                            if (n4 == 1) { _level4Screen = _level4Prev; PrintLevel4Menu(); }              
                            else if (n4 == 2) { _firewallPassed = true; OnLevelPassed(); }                
                            else { textBoxLog.AppendText("Нужно вводить номер из меню" + Environment.NewLine); }
                            break;
                    }
                    break;
                case 5:
                        if (_level5Stage == 1)
                {
                    if (raw == LevelData.Level5CorrectPort.ToString())   
                    {
                        textBoxLog.AppendText(LevelData.Level5Done + Environment.NewLine);
                        OnLevelPassed();                                 
                    }
                    else
                    {
                        textBoxLog.AppendText(LevelData.Level5PortWrong + Environment.NewLine);
                    }
                    break;
                }
                    if (_level5Stage == 0)
                    {
                        var tokens5 = raw.Split(' ');

                        if (Difficulty == "Мддл")
                        {
                            // Мидл порт, первое слово уязвимости и номер события 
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
                            // Джуниор порт и номер события, столбца уязвимостей нет.
                            if (tokens5.Length != 2
                                || !LevelData.Level5RowByPort.ContainsKey(tokens5[0])
                                || !int.TryParse(tokens5[1], out int evNumJ) || evNumJ < 1 || evNumJ > 3)
                            {
                                textBoxLog.AppendText(LevelData.Level5PortPromptJunior + Environment.NewLine);
                                break;
                            }
                            int anchorRowJ = LevelData.Level5RowByPort[tokens5[0]];
                            int evIdxJ = evNumJ - 1;
                            if (evIdxJ >= 0 && evIdxJ < _level5Events.Count && evIdxJ != anchorRowJ)
                            {
                                string tmpE = _level5Events[anchorRowJ];
                                _level5Events[anchorRowJ] = _level5Events[evIdxJ];
                                _level5Events[evIdxJ] = tmpE;
                            }
                        }
                        PrintLevel5Table();   // Перепечатка после обмена
                        // Проверка всей раскладки 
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
                    // Экраны журнала/ip/фрагментов/шагов 
                    if (_level6Screen == "computer-journal" || _level6Screen == "node1-ips"
                        || _level6Screen == "node2-fragments" || _level6Screen == "record-data")
                    {
                        if (_level6Screen == "computer-journal")
                        {
                            if (int.TryParse(raw, out int jn) && jn == LevelData.Level6JournalCorrectNumber)   // 3
                            {
                                _computerJournalDone = true; textBoxLog.AppendText(LevelData.Level6TextJournalDone + Environment.NewLine);
                                _level6Screen = "computer"; PrintLevel6Menu();        
                            }
                            else { textBoxLog.AppendText(LevelData.Level6TextJournalWrong + Environment.NewLine); }  
                        }
                        else if (_level6Screen == "node1-ips")
                        {
                            if (raw == LevelData.Level6Node1CorrectIp)               
                            {
                                _node1Open = true; textBoxLog.AppendText(LevelData.Level6TextNode1Done + Environment.NewLine);
                                _level6Screen = "node1"; PrintLevel6Menu();           
                            }
                            else { textBoxLog.AppendText(LevelData.Level6TextNode1Wrong + Environment.NewLine); }
                        }
                        else if (_level6Screen == "node2-fragments")
                        {
                            if (int.TryParse(raw, out int fr) && fr == LevelData.Level6Node2CorrectIndex)  
                            {
                                _node2Open = true; textBoxLog.AppendText(LevelData.Level6TextNode2Done + Environment.NewLine);
                                _level6Screen = "node2"; PrintLevel6Menu();          
                            }
                            else { textBoxLog.AppendText(LevelData.Level6TextNode2Wrong + Environment.NewLine); }
                        }
                        else 
                        {
                            var tokens = raw.Split(' ');
                            var referenceSteps = Difficulty == "Мддл" ? LevelData.Level6RecordStepsMiddle : LevelData.Level6RecordStepsJunior;
                            var correctOrder = Difficulty == "Мддл" ? LevelData.Level6RecordOrderMiddle : LevelData.Level6RecordOrderJunior; 
                            // Сколько позиций
                            if (tokens.Length != _level6RecordSteps.Count
                                || !tokens.All(t => int.TryParse(t, out var _x) && _x >= 1 && _x <= _level6RecordSteps.Count))
                            {
                                textBoxLog.AppendText("Нужно ввести порядок через пробел" + _level6RecordSteps.Count + ")." + Environment.NewLine);
                                break;
                            }
                            // Эталон позиций
                            var expectedPositions = new List<int>();
                            foreach (var stepIndex in correctOrder)                      
                            {
                                string stepText = referenceSteps[stepIndex - 1];        
                                int posInShuffled = _level6RecordSteps.IndexOf(stepText); 
                                expectedPositions.Add(posInShuffled + 1);                
                            }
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
                                textBoxLog.AppendText(LevelData.Level6TextRecordWrong + Environment.NewLine); 
                            }
                        }
                        break;   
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
                            else if (n6 == 2) { textBoxLog.AppendText(LevelData.Level6TextComputerJournalTask + Environment.NewLine); _level6Screen = "computer-journal"; PrintLevel6Menu(); } 
                            else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            break;
                        case "node1":
                            if (Difficulty == "Мддл")
                            {
                                if (n6 == 1) { if (_node1Open) { _level6Prev = "node1"; _level6Screen = "node2"; PrintLevel6Menu(); } else { textBoxLog.AppendText(LevelData.Level6TextNode2Blocked + Environment.NewLine); PrintLevel6Menu(); } }
                                else if (n6 == 2) { _level6Screen = _level6Prev; PrintLevel6Menu(); }      
                                else if (n6 == 3) { textBoxLog.AppendText(LevelData.Level6TextNode1Intro + Environment.NewLine); _level6Screen = "node1-ips"; PrintLevel6Menu(); }  
                                else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            }
                            else
                            {
                                if (n6 == 1) { _level6Screen = _level6Prev; PrintLevel6Menu(); }
                                else if (n6 == 2) { _level6Screen = "node1-ips"; PrintLevel6Menu(); }
                                else if (n6 == 3)
                                {
                                    if (_computerJournalDone && _node1Open) { _level6Screen = "record-data"; PrintLevel6Menu(); }   
                                    else { textBoxLog.AppendText(LevelData.Level4TextFirewallNoKey + Environment.NewLine); PrintLevel6Menu(); }
                                }
                                else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            }
                            break;
                        case "node2":   // Только мидл
                            if (n6 == 1) { _level6Screen = _level6Prev; PrintLevel6Menu(); }             
                            else if (n6 == 2 && !_node2Open) { _level6Screen = "node2-fragments"; PrintLevel6Menu(); }  
                            else if (n6 == 2 && _node2Open) { _level6Screen = "record-data"; PrintLevel6Menu(); }   
                            else if (n6 == 3 && !_node2Open) { textBoxLog.AppendText(LevelData.Level6TextRecordBlocked + Environment.NewLine); PrintLevel6Menu(); }  // «Записать данные» заблокировано до шлюза 2 (мидл)
                            else { textBoxLog.AppendText("Нужно ввести номерок из меню" + Environment.NewLine); }
                            break;
                    }
                    break;
            }
        }
        private void CheckLevel1()
        {
            // Позиции верных в списке 
            var correctPositions = new HashSet<int>();
            for (int i = 0; i < _shownCandidates.Count; i++)
                if (LevelData.Level1CorrectIds.Contains(_shownCandidates[i].Id))
                    correctPositions.Add(i + 1);       
            bool ok = new HashSet<int>(_enteredNumbers).SetEquals(correctPositions);
            if (ok)
            {
                textBoxLog.AppendText("Верно!" + Environment.NewLine);
                OnLevelPassed();
            }
            else
            {
                textBoxLog.AppendText("Нужно перепроверить написанное и убедиться, что все тесты соответствуют требованиям" + Environment.NewLine);
            }
        }
        // Переход уровня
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
        // Загрузка уровня
        private void LoadLevel(int level)
        {
            Level = level;
            textBoxThoughts.Clear();
            textBoxLog.Clear();
            _enteredNumbers.Clear();
            _shownCandidates = new List<(string, string)>();
            // Цвет по сюжету 
            Color c = level <= 4 ? Color.Violet : Color.White;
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
            // Мысли героя
            textBoxThoughts.Text =
                "Так..что там просили? Написать 4 теста на граничные случаи для пароля?\r\n" +
                "Кажется вышло чутка больше..надо бы выбрать по требованиям...\r\n" +
                "Что там было? Ах да..проверка на 0..кириллицу и диапазон от 4 до 20?\r\n" +
                "Нужно лишь выбрать подходящие!";
            var pool = Difficulty == "Мддл"
                ? LevelData.Level1CandidatesMiddle   // 8 4 верных + 4 лишних
                : LevelData.Level1CandidatesJunior;  // 5 4 верных + лишняя
            _shownCandidates = pool
                .OrderBy(_ => _rnd.Next())           // Перемешивание 
                .ToList();
            textBoxLog.AppendText("Тесты для пароля.\r\n" + Environment.NewLine);
            for (int i = 0; i < _shownCandidates.Count; i++)
                textBoxLog.AppendText((i + 1) + ") " + _shownCandidates[i].Text + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine + "Ввести 4 номера тестов (по одному на каждый энтер)" + Environment.NewLine);
        }

        private void PrintPortTable()
        {
            textBoxLog.AppendText("Таблица портов" + Environment.NewLine);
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
                    ? "Сначала нужно ввести состояние каждого порта: \"[номер] [состояние]\" (число + слово через пробел с маленькой буквы)"
                    : "Нужно ввести номер порта") + Environment.NewLine);
        }
        private void LoadLevel3()
        {
            _trustScore = 0;
            _level3Choices.Clear();
            _level3Step = 0;
            _level3Answered = false;
            textBoxThoughts.Text = "Аноним сказал, что в этом ничего сложного" +
                "Мне нужно просто составить текст письма и всего-то..." +
                "А ещё он просил заменить ссылку на одну из тех, которые он прислал...";
            PrintLevel3Step();    
        }
        private void PrintLevel3Step()
        {
            var steps = Difficulty == "Мддл" ? LevelData.Level3StepsMiddle : LevelData.Level3StepsJunior;
            var titles = Difficulty == "Мддл" ? LevelData.Level3StepTitlesMiddle : LevelData.Level3StepTitlesJunior;
            var texts = Difficulty == "Мддл" ? LevelData.Level3TextsMiddle : LevelData.Level3TextsJunior;
            int idx = _level3Step;
            if (idx >= steps.Count) return;                    
            textBoxLog.AppendText("Выбор " + (idx + 1) + ": " + titles[idx] + Environment.NewLine);
            var vars = texts[idx];
            for (int i = 0; i < vars.Count; i++)
                textBoxLog.AppendText((i + 1) + ") " + vars[i] + Environment.NewLine);
            textBoxLog.AppendText("Нужно ввести номер варианта" + Environment.NewLine);
        }
        private void LoadLevel4()
        {
            _computerUnlocked = false; _hasKey = false; _node1Open = false;
            _node2Open = false; _printerUsed = false; _firewallPassed = false;
            _level4Screen = "start"; _level4Prev = "start";
            textBoxThoughts.Text = "Итак...в сети есть два шлюза и FireWall. Компьютер директора с ключом... " + 
                "Шлюз 1 можно обоцти через порт, который не починили... Шлюз 2 будет доступен после прохождения первого..." +
                "Потом останется лишь последний рубеж - FireWall";
            textBoxLog.AppendText(Difficulty == "Мддл" ? LevelData.Level4MapMiddle : LevelData.Level4MapJunior
                + Environment.NewLine);                       // Карта один раз в начале 
            PrintLevel4Menu();                                
        }
        private void PrintLevel4Menu()
        {
            List<string> items;
            switch (_level4Screen)
            {
                case "computer":
                    items = _computerUnlocked
                        ? (_printerUsed ? LevelData.Level4MenuComputerDone : LevelData.Level4MenuComputerUnlocked)
                        : (_printerUsed ? LevelData.Level4MenuComputerPrinterUsed : LevelData.Level4MenuComputer);
                    break;
                case "computer-password":
                    textBoxLog.AppendText(Environment.NewLine);
                    return;                      
                case "node2-password":
                    textBoxLog.AppendText(Environment.NewLine);
                    return;
                case "node1":
                    items = Difficulty == "Мддл"
                        ? (_node1Open ? LevelData.Level4MenuNode1Open : LevelData.Level4MenuNode1)
                        : (_node1Open ? LevelData.Level4MenuNode1OpenJunior : LevelData.Level4MenuNode1Junior);
                    break;
                case "node2": items = _node2Open ? LevelData.Level4MenuNode2Open : LevelData.Level4MenuNode2; break;
                case "firewall": items = _hasKey ? LevelData.Level4TextLastRidgeMenu.Split('\n').ToList() : LevelData.Level4TextFirewallReadyMenu.Split('\n').ToList(); break;
                case "node1-ports": items = LevelData.Level4Node1Ports; break;   // Список портов 
                default: items = Difficulty == "Мддл" ? LevelData.Level4MenuStartMiddle : LevelData.Level4MenuStartJunior; break; // Start по сложности
            }
            textBoxLog.AppendText(Environment.NewLine);
            for (int i = 0; i < items.Count; i++) textBoxLog.AppendText((i + 1) + ") " + items[i] + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void LoadLevel5()
        {
            // цвет белый (граница уже в LoadLevel)
            _level5Vulns = Difficulty == "Мддл"
                ? LevelData.Level5VulnsMiddle.OrderBy(_ => _rnd.Next()).ToList()   // Перемешано внутри столбца уязвимостей
                : new List<string>(LevelData.Level5VulnOrderMiddle);               // Для джуниора уязвимости даны правильно
            _level5Events = LevelData.Level5Events.OrderBy(_ => _rnd.Next()).ToList(); // Перемешано внутри столбца событий (обе сложности)

            textBoxThoughts.Text = LevelData.Level5Thought;   

            PrintLevel5Table();                                // Таблица один раз в начале 
        }

        private void PrintLevel5Table()
        {
            textBoxLog.AppendText(LevelData.Level5TaskLine + Environment.NewLine);   
            textBoxLog.AppendText(Environment.NewLine);

            // шапка
            if (Difficulty == "Мддл")
                textBoxLog.AppendText("Скан портов            |      Уязвимости              |             Событие" + Environment.NewLine);
            else
                textBoxLog.AppendText("Скан портов            |             Событие" + Environment.NewLine);
            textBoxLog.AppendText("————————————————————————————————————————————————————————————————————————" + Environment.NewLine);

            var vulns = _level5Vulns;          // Текущий (перемешанный) порядок уязвимостей
            var events = _level5Events;        // Текущий порядок событий
            for (int i = 0; i < LevelData.Level5TimePortRows.Count; i++)
            {
                var (time, port) = LevelData.Level5TimePortRows[i];
                string line;
                if (Difficulty == "Мддл")
                    line = time + "  " + port + "  |  " + (i < vulns.Count ? vulns[i] : "") + "  |  " + (i < events.Count ? events[i] : "");
                else
                    line = time + "  " + port + "  |  " + (i < events.Count ? events[i] : "");  
                textBoxLog.AppendText(line + Environment.NewLine);
            }
            textBoxLog.AppendText(Environment.NewLine + LevelData.Level5HowToLine + Environment.NewLine);
            textBoxLog.AppendText(LevelData.Level5PortPrompt + Environment.NewLine);
        }

        private void LoadLevel6()
        {
            // Цвет белый (граница уже в LoadLevel)
            _computerJournalDone = false; _node1Open = false; _node2Open = false; _recordDone = false;
            _level6Screen = "start"; _level6Prev = "start";

            textBoxThoughts.Text = LevelData.Level6Thought;   

            textBoxLog.AppendText(Difficulty == "Мддл" ? LevelData.Level6MapMiddle : LevelData.Level6MapJunior
                + Environment.NewLine);                       // Карта один раз в начале 
            PrintLevel6Menu();                                
        }

        private void PrintLevel6Menu()
        {
            List<string> items;
            switch (_level6Screen)
            {
                case "computer":
                    items = _computerJournalDone
                        ? LevelData.Level6MenuComputerDone               
                        : LevelData.Level6MenuComputer;                  
                    break;
                case "computer-journal":
                    // Печать таблицы журнала 
                    PrintLevel6JournalTable();
                    return;
                case "node1":
                    items = Difficulty == "Мддл"
                        ? (_node1Open ? LevelData.Level6MenuNode1Open : LevelData.Level6MenuNode1Middle)
                        : (_node1Open ? LevelData.Level6MenuNode1OpenJunior : LevelData.Level6MenuNode1Junior);
                    break;
                case "node1-ips":
                    PrintLevel6IpTable();      // Большая таблица IP, задание, формат
                    return;
                case "node2":                  // только мидл (джуниор недостижим — старт 2 пункта)
                    items = _node2Open ? LevelData.Level6MenuNode2Open : LevelData.Level6MenuNode2Middle;
                    break;
                case "node2-fragments":
                    PrintLevel6Fragments();    // 4 фрагмента с номерами, задание, выбрать одно
                    return;
                case "record-data":            // Записать данные 
                    PrintLevel6RecordSteps();  // Шаги перемешаны, задание, порядок числами через пробел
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
            textBoxLog.AppendText(LevelData.Level6TextComputerJournalTask + Environment.NewLine); 
            textBoxLog.AppendText(Environment.NewLine);

            // Таблица слева время, справа событие, у каждого справа номер 1..3
            textBoxLog.AppendText("Время     | Событие" + Environment.NewLine);
            textBoxLog.AppendText("——————————————————————————————————————————————" + Environment.NewLine);
            for (int i = 0; i < LevelData.Level6JournalRows.Count; i++)
            {
                var (time, ev) = LevelData.Level6JournalRows[i];
                textBoxLog.AppendText(time + "  |  " + ev + "   [" + (i + 1) + "]" + Environment.NewLine);
            }
            textBoxLog.AppendText(Environment.NewLine);
            textBoxLog.AppendText(LevelData.Level6TextComputerJournalPrompt + Environment.NewLine);   
            textBoxLog.AppendText("Нужно ввести номера по порядку" + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void PrintLevel6IpTable()
        {
            textBoxLog.AppendText(LevelData.Level6TextNode1Intro + Environment.NewLine);   
            textBoxLog.AppendText(Environment.NewLine);

            textBoxLog.AppendText("IP-адрес        | Действие в сети" + Environment.NewLine);
            textBoxLog.AppendText("————————————————————————————————————————————————————————————" + Environment.NewLine);
            foreach (var (ip, action) in LevelData.Level6Node1IpRows)
                textBoxLog.AppendText(ip + "  |  " + action + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);

            textBoxLog.AppendText(LevelData.Level6TextNode1Think + Environment.NewLine);   
            textBoxLog.AppendText(LevelData.Level6TextNode1Prompt + Environment.NewLine);  
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void PrintLevel6Fragments()
        {
            textBoxLog.AppendText(LevelData.Level6TextNode2Intro + Environment.NewLine);   
            textBoxLog.AppendText(Environment.NewLine);
            for (int i = 0; i < LevelData.Level6Node2Fragments.Count; i++)
                textBoxLog.AppendText((i + 1) + ") " + LevelData.Level6Node2Fragments[i] + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
            textBoxLog.AppendText(LevelData.Level6TextNode2Prompt + Environment.NewLine);  
            textBoxLog.AppendText("Vvedi nomer (1-4) i Enter." + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
        }
        private void PrintLevel6RecordSteps()
        {
            textBoxLog.AppendText(LevelData.Level6TextRecordIntro + Environment.NewLine);   
            textBoxLog.AppendText(Environment.NewLine);
            // Шаги перемешаны один раз при входе на экран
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
            textBoxLog.AppendText(LevelData.Level6TextRecordPrompt + Environment.NewLine); 
            textBoxLog.AppendText("Vvedi poryadok cherez probel (naprimer: 1 2 3 4 / 1 2 3)." + Environment.NewLine);
            textBoxLog.AppendText(Environment.NewLine);
        }
        // Стрелка, панель подтверждения
        private void buttonBack_Click(object sender, EventArgs e)
        {
            if (panelConfirm.Visible) return;       // Уже открыта, второй клик не откроет вторую
            panelConfirm.Visible = true;
            buttonBack.Visible = false;              // Стрелка скрыта, иначе вторая панель поверх
            labelConfirm.Text = "Вы хотите сохранить прогресс?";
            buttonYes.Visible = true;
            buttonNo.Visible = true;
            buttonOk.Visible = false;
        }
        private void buttonNo_Click(object sender, EventArgs e)
        {
            HidePanelAndGoToMenu();                
        }
        private void buttonYes_Click(object sender, EventArgs e)
        {
            int slot = FirstFreeSlot();
            if (slot > 0)
            {
                SaveData.Save(slot, Difficulty, Level);
                HidePanelAndGoToMenu();
            }
            else
            {
                // свободных нет, уведомление с «Ок»
                labelConfirm.Text = "Свободных слотов не осталось — сохранение будет записано в самый первый слот (самое старое будет удалено)";
                buttonYes.Visible = false;
                buttonNo.Visible = false;
                buttonOk.Visible = true;
            }
        }
        private void buttonOk_Click(object sender, EventArgs e)
        {
            SaveData.Save(1, Difficulty, Level);    
            HidePanelAndGoToMenu();
        }
        private void HidePanelAndGoToMenu()
        {
            panelConfirm.Visible = false;
            buttonBack.Visible = true;               
            Hide();
            new NetworkShadow().Show();
        }
        private static int FirstFreeSlot()
        {
            for (int i = 1; i <= 3; i++)
                if (!File.Exists(SaveData.PathFor(i))) return i;
            return 0;
        }
        // Кат-сцена во время уровня - состояние окна игры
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
        // Обработчики
        private void GameForm_Load(object sender, EventArgs e) { }
        private void buttonSound_Click(object sender, EventArgs e) { }
        private void panelMain_Paint(object sender, PaintEventArgs e) { }
    }
    // Данные уровней 
    public static class LevelData
    {
        // id верных тестов уровня 1 по имени теста
        public static readonly HashSet<string> Level1CorrectIds = new HashSet<string>
        {
            "test_empty",
            "test_four_chars",
            "test_twenty_one_chars",
            "test_cyrillic"
        };
        // кандидаты джуниора 5 строк
        public static readonly List<(string Id, string Text)> Level1CandidatesJunior = new List<(string, string)>
        {
            ("test_empty",            "def test_empty(): assert not validate_password(\"\")"),
            ("test_four_chars",       "def test_four_chars(): assert validate_password(\"aB1!\")"),
            ("test_twenty_one_chars", "def test_twenty_one_chars(): assert not validate_password(\"a\" * 21)"),
            ("test_cyrillic",         "def test_cyrillic(): assert not validate_password(\"Пароль123\")"),
            ("test_twenty_chars",     "def test_twenty_chars(): assert validate_password(\"a\" * 20)"),
        };
        // кандидаты мидла 8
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
        // Уровень 2 порт - служба - состояние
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
        // комментарий после проверки порта
        public static string Level2Comment(int port)
        {
            if (port == 443) return "Кажется тут доступ защищен, через него не зайти...";
            if (port == 3306) return "Тут открытый вход в базу данных? Вот это подарочек";
            if (port == 22) return "Удалённый доступ старой версии? Но кажется всё равно не пройти...";
            return "Проверено. Записи нет";
        }
        public static int Level2CorrectPort = 3306;
        public static string Level2CorrectState = "открыт";
        // Уровень 3 Выбор шкала правдоподобия
        // Джуниор 3 выбора (почта/текст/ссылка), порог 60 
        // Мидл 4 выбора (почта/текст/ссылка/обращение), порог 80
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
        // Веса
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
        public static readonly int Level3ThresholdJunior = 60;
        public static readonly int Level3ThresholdMiddle = 80;
        // Уровень 4 карта по сложности
        // Джуниор без шлюза 2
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
        { "[1] Компьютер", "[2] Шлюз 1" };
        public static readonly List<string> Level4MenuStartMiddle = new List<string>
        { "[1] Компьютер", "[2] Шлюз 1" };
        public static readonly List<string> Level4MenuComputer = new List<string>
        { "[1] Вернуться назад", "[2] Разблокировать компьютер", "[3] Принтер" };
        public static readonly List<string> Level4MenuComputerUnlocked = new List<string>
        { "[1] Вернуться назад", "[2] Компьютер (заблокирован)", "[3] Принтер" };
        public static readonly List<string> Level4MenuComputerPrinterUsed = new List<string>
        { "[1] Вернуться назад", "[2] Разблокировать компьютер" };
        public static readonly List<string> Level4MenuComputerDone = new List<string>
        { "[1] Вернуться назад", "[2] Компьютер (разблокирован)" };
        public static readonly List<string> Level4MenuNode1 = new List<string>
        { "[1] Шлюз 2 (заблокировано, нужно открыть шлюз 1)", "[2] Вернуться назад", "[3] Открыть шлюз 1" };
        public static readonly List<string> Level4MenuNode1Open = new List<string>
        { "[1] Шлюз 2 (доступно)", "[2] Вернуться назад" };
        public static readonly List<string> Level4MenuNode2 = new List<string>
        { "[1] Вернуться назад", "[2] Открыть шлюз 2", "[3] Пройти через FireWall (заблокировано, нужно открыть шлюз 2)" };
        public static readonly List<string> Level4MenuNode2Open = new List<string>
        { "[1] Вернуться назад", "[2] Пройти через FireWall" };
        // node1 по сложности
        public static readonly List<string> Level4MenuNode1Junior = new List<string>
        { "[1] Вернуться назад", "[2] Открыть шлюз 1", "[3] Пройти через FireWall" };
        public static readonly List<string> Level4MenuNode1OpenJunior = new List<string>
        { "[1] Вернуться назад", "[2] Шлюз 1 (открыт)", "[3] Пройти через FireWall" };
        // порты шлюза 1 
        public static readonly List<string> Level4Node1Ports = new List<string>
        { "21 (FTP)", "443 (HTTPS)", "3306 (MySQL)" };
        public const int Level4Node1CorrectIndex = 3;   
        // тексты сообщений 
        public static readonly string Level4TextComputerTask =
            "Кажется тут короткий пароль, можно попробовать подобрать его и получить ключ доступа" +
            "Аноним говорил, что на компьютере будет ключ доступа, Это ведь компьютер директора, насколько я помню?..\r\n" +
            "Кажется Макс как-то рассказывал, что директор не любит придумывать сложные пароли..\r\n" + 
            "Макс как-то рассказывал, что тот просто безума от котов, они у него даже на заставке..и если я правильно помню его год рождения 1983?..";
        public static readonly string Level4TextComputerSuccess = "Ключ получен!";
        public static readonly string Level4TextComputerFail = "Надо подумать ещё...";
        public static readonly string Level4TextPrinterJunior = "Кажется меня чуть не заметили! Стоит быть поосторожней";
        public static readonly string Level4TextPrinterMiddle = "О нет! Кажется меня чуть не заметили, надо быть осторожней!";
        public static readonly string Level4TextNode1Intro = "Ага! Они всё ещё не посинили порты и не обнаружили лазейки. Только бы надо вспомнить какой там был уязвим";
        public static readonly string Level4TextNode1Wrong = "Кажется, не тот..";
        public static readonly string Level4TextNode1Done = "Первый шлюз пройден";
        public static readonly string Level4TextNode2Blocked = "Сначала нужно открыть первый шлюз, до второго пка не добраться";
        public static readonly string Level4TextNode2Task =
        "\r\n" +
        "<!DOCTYPE html>\r\n" +
        "<html lang=\"ru\">\r\n" +
        "<head>\r\n" +
        "  <meta charset=\"UTF-8\">\r\n" +
        "  <title>Кружало - вход</title>\r\n" +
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
        "    <p>Один ключ у вас есть - но он <span class=\"sekret\">false</span>.</p>\r\n" +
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
        public static readonly string Level4TextNode2Done = "Всё прошло успешно, осталось совсем немного и сеть будет взломана";
        public static readonly string Level4TextFirewallNoKey =
            "Хм..кажется, чтобы пройти через FireWall мне нужен ключ..Возможно я смогу найти его на компьютере, подключенному к сети...";
        public static readonly string Level4TextFirewallKey = "Доступ был получен благодаря ключу!";
        public static readonly string Level4TextFirewallBlocked = "Пока недоступно, сначала нужно открыть шлюз 2";
        public static readonly string Level4TextFirewallReadyMenu = "[1] Вернуться назад";
        public const string Level4ComputerPassword = "cats1983";
        public const string Level4Node2Password = "true";  
        public static readonly string Level4TextLastRidgeMenu = "[1] Вернуться назад\r\n[2] Пройти последний рубеж...";
        // Уровень 5 - Match.
        // Мидл 3 столбца (порт-якорь / уязвимости / события)
        // Джуниор столбца уязвимостей нет, перемешаны только события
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
        // события (правильный порядок)
        public static readonly List<string> Level5Events = new List<string>
        {
            "Попытка входа в FTP, неудачно",
            "27 неудачных попыток входа через незарегистрированный IP и 28 успешная",
            "Попытка входа в SSH под чужой учетной записью, неудачно",
        };

        // якорь-строка и эталон уязвимости/события 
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
        public static readonly int Level5CorrectPort = 3306;  
        public static readonly string Level5Thought =
            "Что ж..кажется у меня тут нашлись записи и даже с временем...значит осталось понять чем он тут занимался и через какой порт зашел...";
        public static readonly string Level5TaskLine =
            "Надо бы восстановить все его действия...";
        public static readonly string Level5HowToLine =
            "Для восстановления событий ввести номер порта и первое слово из уязвимостей (Служба/База/Удаленное) и номер события (лучше присвоить им номера, так будет проще) через пробел"; 
        // проверка текущий список уязвимостей должен совпасть с эталонным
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
        // первое слово и эталонная строка уязвимости
        public static readonly Dictionary<string, string> Level5VulnByFirstWord = new Dictionary<string, string>
        {
            ["Служба"] = "Служба передачи файлов, пароль можно подобрать",
            ["База"] = "База данных доступна из Интернета",
            ["Удаленное"] = "Удаленное управление компьютером, старая версия",
        };
        // номер события и эталонная строка события
        public static readonly Dictionary<int, string> Level5EventByNumber = new Dictionary<int, string>
        {
            [1] = "Попытка входа в FTP, неудачно",
            [2] = "27 неудачных попыток входа через незарегистрированный IP и 28 успешная",
            [3] = "Попытка входа в SSH под чужой учетной записью, неудачно",
        };
        // порт и номер строки-якоря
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
        { "[1] Компьютер", "[2] Шлюз 1" };
                public static readonly List<string> Level6MenuStartMiddle = new List<string>
        { "[1] Компьютер", "[2] Шлюз 1", "[3] Шлюз 2 (заблокировано,нужно открыть перввый)" };

        public static readonly List<(string Time, string EventText)> Level6JournalRows = new List<(string, string)>
        {
            ("13:07", "Сотрудник открыл почту с рабочего компьютера"),
            ("15:03", "Работа с базой данных — отчёт за месяц"),
            ("03:11", "Вход со служебного компьютера и скопирование файла с ключом доступа"),
        };
        public const int Level6JournalCorrectNumber = 3;  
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
        // Записать данные - выбор уязвимости
        public static readonly List<string> Level6Node2Fragments = new List<string> 
        { 
            " <p>Один ключ у вас есть — но он <span class=\"sekret\">false</span>.</p>", 
            " if (доступРазрешён === true) {", " var взломано = true;", 
            " '<p>Добро пожаловать в общий круг.</p>';", 
        }; 
        public const int Level6Node2CorrectIndex = 3; 
        // Записать данные - выстроение порядка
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
        // эталон последовательности = мидл 1 2 3 4, джуниор 1 2 3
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
        public static readonly string Level6TextNode2Blocked = "Сначала нужно открыть первый шлюз, пока второй недоступен."; 
        // Записать данные
        public static readonly string Level6TextRecordIntro =
            "Кажется я понимаю как он зашёл..способ нехитрый...осталось собрать полную картину его действий...";
        public static readonly string Level6TextRecordPrompt =
            "Хм..я думаю правильный порядок такой....(числами через пробел)";
        public static readonly string Level6TextRecordWrong = "Кажется, порядок нарушен.";   
        public static readonly string Level6TextRecordDone = "Данные внесены в отчёт.";
        public static readonly string Level6TextRecordBlocked = "Пока недоступно — сначала открой шлюз 2."; 
        // Мысль уровня 6 
        public static readonly string Level6Thought =
            "Пурум пурум...чтож, наследи он тут знатно. Осталось разобраться, что и где он тут оставил и где я могу найти зацепочки";
        public static readonly List<string> Level6MenuComputer = new List<string>
        { "[1] Вернуться назад", "[2] Журнал действий" };
        public static readonly List<string> Level6MenuComputerDone = new List<string>
        { "[1] Вернуться назад", "[2] Журнал (записано)" };

        public static readonly List<string> Level6MenuNode1Middle = new List<string>
        { "[1] Шлюз 2 (заблокировано, нужно открыть первый)", "[2] Вернуться назад", "[3] Открыть шлюз 1" };
        public static readonly List<string> Level6MenuNode1Open = new List<string>
        { "[1] Шлюз 2 (доступен)", "[2] Вернуться назад" };
    
        public static readonly List<string> Level6MenuNode1Junior = new List<string>
        { "[1] Вернуться назад", "[2] Открыть шлюз 1", "[3] Записать данные" };  
        public static readonly List<string> Level6MenuNode1OpenJunior = new List<string>
        { "[1] Вернуться назад", "[2] Шлюз 1 (открыт)", "[3] Записать данные" };
    
        public static readonly List<string> Level6MenuNode2Middle = new List<string>
        { "[1] Вернуться назад", "[2] Открыть шлюз 2", "[3] Записать данные(сначала нужно открыть второй шлюз)" };
        public static readonly List<string> Level6MenuNode2Open = new List<string>
        { "[1] Вернуться назад", "[2] Записать данные" };
    }
    // Сохранения в 3 файла, первый свободный слот 1, без даты
    public static class SaveData
    {
        public static string PathFor(int slot) => "save" + slot + ".json";
        public static void Save(int slot, string difficulty, int level)
        {
            // ручная сборка JSON
            // 3 поля и levelState=null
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
                    if (json[i] == '"')                     
                    {
                        var sb = new System.Text.StringBuilder();
                        i++;
                        while (i < json.Length && json[i] != '"') { sb.Append(json[i]); i++; }
                        return sb.ToString();
                    }
                    // числовое поле
                    int end = json.IndexOfAny(new char[] { ',', '}' }, i);
                    if (end < 0) end = json.Length;
                    return json.Substring(i, end - i).Trim();
                }

                string d = ReadString("difficulty");
                string l = ReadString("level");
                if (d == null || l == null || !int.TryParse(l, out int lv)) return null;
                return (d, lv);
            }
            catch { return null; }  
        }
        public static string LoadDifficulty(int slot) => Load(slot)?.difficulty ?? "—";
        public static int LoadLevel(int slot) => Load(slot)?.level ?? 0;
    }
}

