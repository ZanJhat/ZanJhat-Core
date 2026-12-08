using System;
using System.Collections.Generic;
using System.Text;
using System.Xml.Linq;
using Engine;
using Engine.Input;
using Game;

namespace ZanJhat.Core
{
    // UI Console (Dialogs/ConsoleDialog.xml), đồng bộ trực tiếp với SubsystemConsole, CommandManager.Dispatcher và RichTextParser.
    public class ConsoleDialog : Dialog
    {
        public ComponentConsole m_componentConsole;

        public StackPanelWidget m_logStackPanel;
        public Widget m_suggestionBar;
        public StackPanelWidget m_suggestionStackPanel;
        public BevelledButtonWidget m_qcButton;
        public TextBoxWidget m_inputTextBox;
        public BevelledButtonWidget m_sendButton;
        public BevelledButtonWidget m_cancelButton;

        public BevelledButtonWidget m_historyPrevButton;
        public BevelledButtonWidget m_historyNextButton;
        public BevelledButtonWidget m_clearButton;
        public BevelledButtonWidget m_copyButton;

        public bool m_scrollPending;

        private int m_historyIndex = -1;
        private string m_draftInput = string.Empty;
        private string m_lastAutocompleteQuery = null;
        private List<(string DisplayText, string ReplacementLine, int NewCaret)> m_currentSuggestions = new List<(string, string, int)>();
        private readonly List<(BevelledButtonWidget Button, string ReplacementLine, int NewCaret)> m_suggestionButtons =
            new List<(BevelledButtonWidget, string, int)>();

        public ConsoleDialog(ComponentConsole componentConsole)
        {
            XElement node = ContentManager.Get<XElement>("Dialogs/ConsoleDialog");
            LoadContents(this, node);

            m_componentConsole = componentConsole;

            m_logStackPanel = Children.Find<StackPanelWidget>("LogStackPanel");
            m_suggestionBar = Children.Find<Widget>("SuggestionBar", false);
            m_suggestionStackPanel = Children.Find<StackPanelWidget>("SuggestionStackPanel", false);
            m_qcButton = Children.Find<BevelledButtonWidget>("QCButton");
            m_inputTextBox = Children.Find<TextBoxWidget>("InputTextBox");
            m_sendButton = Children.Find<BevelledButtonWidget>("SendButton");
            m_cancelButton = Children.Find<BevelledButtonWidget>("CancelButton");

            m_historyPrevButton = Children.Find<BevelledButtonWidget>("HistoryPrevButton", false);
            m_historyNextButton = Children.Find<BevelledButtonWidget>("HistoryNextButton", false);
            m_clearButton = Children.Find<BevelledButtonWidget>("ClearButton", false);
            m_copyButton = Children.Find<BevelledButtonWidget>("CopyButton", false);

            if (m_inputTextBox != null)
            {
                m_inputTextBox.SwitchTextBoxWhenTabbed = false;
                m_inputTextBox.MaximumLength = 1024;
                m_inputTextBox.Enter += _ => SubmitCurrentInput();
                m_inputTextBox.TextChanged += _ => RefreshAutocompleteSuggestions();
                m_inputTextBox.FocusLost += tb =>
                {
                    // WORKAROUND (Android): Keyboard.ShowKeyboard cập nhật Text rồi bỏ Focus nhưng giữ Caret cũ (thường = 0)
                    tb.Caret = tb.Text?.Length ?? 0;
                    RefreshAutocompleteSuggestions();
                };
            }

            if (m_componentConsole?.m_subsystemConsole != null)
            {
                m_componentConsole.m_subsystemConsole.MessageAdded += OnMessageAdded;
                m_componentConsole.m_subsystemConsole.LogsCleared += OnLogsCleared;
            }

            UpdateLogUI();
            RefreshAutocompleteSuggestions();
        }

        private void OnMessageAdded(MessageLogEntry entry)
        {
            // Dialog có thể bị đóng mà không qua Dismiss() (HideAllDialogs, đổi gamemode...) -> tự gỡ đăng ký để không rò rỉ
            if (ParentWidget == null)
            {
                Unsubscribe();
                return;
            }

            AppendLogEntryWidget(entry);
            m_scrollPending = true;
        }

        private void OnLogsCleared()
        {
            if (ParentWidget == null)
            {
                Unsubscribe();
                return;
            }

            m_logStackPanel?.Children.Clear();
        }

        private void Unsubscribe()
        {
            SubsystemConsole subsystem = m_componentConsole?.m_subsystemConsole;
            if (subsystem != null)
            {
                subsystem.MessageAdded -= OnMessageAdded;
                subsystem.LogsCleared -= OnLogsCleared;
            }
        }

        public override void Update()
        {
            // Tắt lớp phủ tối mặc định của DialogsManager vì ConsoleDialog tự vẽ nền toàn màn hình
            if (DialogsManager.m_animationData.TryGetValue(this, out DialogsManager.AnimationData animData) &&
                animData.CoverWidget != null &&
                animData.CoverWidget.FillColor.A != 0)
            {
                animData.CoverWidget.FillColor = Color.Transparent;
            }
            if (m_scrollPending)
            {
                ScrollToBottom();
                m_scrollPending = false;
            }

            if (m_qcButton != null && m_qcButton.IsClicked && m_inputTextBox != null)
            {
                if (string.IsNullOrEmpty(m_inputTextBox.Text))
                {
                    SetInputText("/");
                }
                else if (m_inputTextBox.Text == "/")
                {
                    SetInputText("/help ");
                }
                else if (!m_inputTextBox.Text.StartsWith("/"))
                {
                    SetInputText("/" + m_inputTextBox.Text);
                }
                m_inputTextBox.HasFocus = true;
            }

            if ((m_historyPrevButton != null && m_historyPrevButton.IsClicked) ||
                (m_inputTextBox != null && m_inputTextBox.HasFocus && Keyboard.IsKeyDownOnce(Key.UpArrow)))
            {
                NavigateHistory(-1);
            }

            if ((m_historyNextButton != null && m_historyNextButton.IsClicked) ||
                (m_inputTextBox != null && m_inputTextBox.HasFocus && Keyboard.IsKeyDownOnce(Key.DownArrow)))
            {
                NavigateHistory(1);
            }

            if (m_inputTextBox != null && m_inputTextBox.HasFocus && Keyboard.IsKeyDownOnce(Key.Tab))
            {
                // Lọc ký tự '\t' do TextBoxWidget tự chèn trước khi chạy autocomplete
                if (m_inputTextBox.Text.Contains('\t'))
                {
                    m_inputTextBox.Text = m_inputTextBox.Text.Replace("\t", "");
                }

                if (m_currentSuggestions.Count > 0)
                {
                    ApplySuggestion(m_currentSuggestions[0].ReplacementLine, m_currentSuggestions[0].NewCaret);
                }
            }

            // Luôn đồng bộ gợi ý kể cả khi bàn phím ảo Android đóng và làm mất Focus
            if (m_inputTextBox != null)
            {
                RefreshAutocompleteSuggestions();
            }

            for (int i = 0; i < m_suggestionButtons.Count; i++)
            {
                (BevelledButtonWidget Button, string ReplacementLine, int NewCaret) item = m_suggestionButtons[i];
                if (item.Button.IsClicked)
                {
                    ApplySuggestion(item.ReplacementLine, item.NewCaret);
                    break;
                }
            }

            if (m_clearButton != null && m_clearButton.IsClicked)
            {
                m_componentConsole?.m_subsystemConsole?.ClearLogs();
                UpdateLogUI();
            }

            if (m_copyButton != null && m_copyButton.IsClicked)
            {
                CopyLogsToClipboard();
            }

            if (m_sendButton != null && m_sendButton.IsClicked)
            {
                SubmitCurrentInput();
            }

            if (Input.Cancel || (m_cancelButton != null && m_cancelButton.IsClicked))
            {
                Dismiss();
            }
        }

        private void SubmitCurrentInput()
        {
            if (m_inputTextBox == null)
                return;

            string rawText = m_inputTextBox.Text;
            if (!string.IsNullOrWhiteSpace(rawText))
            {
                PlayerData playerData = m_componentConsole?.m_componentPlayer?.PlayerData;
                string senderName = playerData?.Name ?? "Player";

                m_inputTextBox.Text = string.Empty;
                m_historyIndex = -1;
                m_draftInput = string.Empty;

                m_componentConsole.AddMessage(MessageType.Chat, senderName, rawText);
                m_scrollPending = true;
                RefreshAutocompleteSuggestions();
            }
        }

        private void NavigateHistory(int direction)
        {
            IReadOnlyList<string> history = m_componentConsole?.m_subsystemConsole?.CommandHistory;
            if (history == null || history.Count == 0 || m_inputTextBox == null)
                return;

            if (m_historyIndex == -1)
            {
                m_draftInput = m_inputTextBox.Text ?? string.Empty;
                if (direction < 0)
                {
                    m_historyIndex = history.Count - 1;
                    SetInputText(history[m_historyIndex]);
                }
                return;
            }

            int nextIdx = m_historyIndex + direction;
            if (nextIdx < 0)
            {
                m_historyIndex = 0;
                SetInputText(history[0]);
            }
            else if (nextIdx >= history.Count)
            {
                m_historyIndex = -1;
                SetInputText(m_draftInput);
            }
            else
            {
                m_historyIndex = nextIdx;
                SetInputText(history[m_historyIndex]);
            }
        }

        private void SetInputText(string text, int? caretPos = null)
        {
            if (m_inputTextBox == null)
                return;

            m_inputTextBox.Text = text ?? string.Empty;
            m_inputTextBox.Caret = caretPos.HasValue
                ? Math.Clamp(caretPos.Value, 0, m_inputTextBox.Text.Length)
                : m_inputTextBox.Text.Length;
            RefreshAutocompleteSuggestions();
        }

        private void ApplySuggestion(string replacementLine, int newCaret)
        {
            if (!string.IsNullOrEmpty(replacementLine))
            {
                SetInputText(replacementLine, newCaret);
                if (m_inputTextBox != null)
                {
                    m_inputTextBox.HasFocus = true;
                }
            }
        }

        private void RefreshAutocompleteSuggestions()
        {
            if (m_suggestionStackPanel == null || m_inputTextBox == null)
                return;

            string currentText = m_inputTextBox.Text ?? string.Empty;
            int caret = m_inputTextBox.HasFocus
                ? Math.Clamp(m_inputTextBox.Caret, 0, currentText.Length)
                : currentText.Length;
            string cacheKey = $"{caret}:{currentText}";
            if (cacheKey == m_lastAutocompleteQuery)
                return;

            m_lastAutocompleteQuery = cacheKey;
            m_suggestionStackPanel.Children.Clear();
            m_suggestionButtons.Clear();
            m_currentSuggestions.Clear();
            if (m_suggestionBar != null) m_suggestionBar.IsVisible = false;

            string trimmedStart = currentText.TrimStart();
            if (!trimmedStart.StartsWith("/"))
                return;

            int leadingSpaces = currentText.Length - trimmedStart.Length;
            if (caret <= leadingSpaces)
                return;

            if (CommandManager.Dispatcher == null)
                CommandManager.Initialize();

            string prefix = currentText.Substring(0, leadingSpaces + 1);
            string body = currentText.Substring(leadingSpaces + 1);
            int bodyCursor = Math.Clamp(caret - (leadingSpaces + 1), 0, body.Length);

            CommandSource previewSource = m_componentConsole != null
                ? CommandSource.FromPlayer(m_componentConsole.m_subsystemConsole, m_componentConsole)
                : CommandSource.FromSystem(m_componentConsole?.m_subsystemConsole);

            Suggestions brigSuggestions;
            try
            {
                ParseResults<CommandSource> parse = CommandManager.Dispatcher.Parse(body, previewSource);
                brigSuggestions = CommandManager.Dispatcher
                    .GetCompletionSuggestions(parse, bodyCursor)
                    .GetAwaiter()
                    .GetResult();
            }
            catch (Exception)
            {
                return;
            }

            int limit = Math.Min(6, brigSuggestions.List.Count);
            for (int i = 0; i < limit; i++)
            {
                Suggestion suggestion = brigSuggestions.List[i];
                string display = suggestion.Text;
                string appliedBody = suggestion.Apply(body);
                bool addSpace = suggestion.Range.End >= body.Length
                    && !display.StartsWith("@", StringComparison.Ordinal)
                    && !display.StartsWith("~", StringComparison.Ordinal)
                    && !display.EndsWith("=", StringComparison.Ordinal);

                string applied = prefix + appliedBody + (addSpace ? " " : string.Empty);
                int newCaret = prefix.Length + suggestion.Range.Start + display.Length + (addSpace ? 1 : 0);
                m_currentSuggestions.Add((display, applied, newCaret));

                BevelledButtonWidget chipButton = new BevelledButtonWidget
                {
                    Text = display,
                    FontScale = 0.72f,
                    Size = new Vector2(MathUtils.Max(78f, display.Length * 11f + 22f), 36f),
                    Margin = new Vector2(3f, 0f),
                    HorizontalAlignment = WidgetAlignment.Near,
                    VerticalAlignment = WidgetAlignment.Center
                };
                m_suggestionStackPanel.Children.Add(chipButton);
                m_suggestionButtons.Add((chipButton, applied, newCaret));
            }
            if (m_suggestionBar != null)
                m_suggestionBar.IsVisible = m_currentSuggestions.Count > 0;
        }

        private void CopyLogsToClipboard()
        {
            SubsystemConsole sub = m_componentConsole?.m_subsystemConsole;
            if (sub == null)
                return;

            StringBuilder sb = new StringBuilder();
            foreach (MessageLogEntry entry in sub.m_logs)
            {
                string sender = string.IsNullOrEmpty(entry.Sender) ? string.Empty : $"{entry.Sender}: ";
                sb.AppendLine($"[{entry.Type}] {sender}{StripRichTextTags(entry.Content)}");
            }

            ClipboardManager.ClipboardString = sb.ToString();
            sub.AddSystemLine(MessageType.Info, "<color=90,235,105>Copied console logs to clipboard.</color>");
        }

        private static string StripRichTextTags(string input)
        {
            if (string.IsNullOrEmpty(input) || !input.Contains('<'))
                return input ?? string.Empty;

            return System.Text.RegularExpressions.Regex.Replace(input, @"<(/?color(?:=[^>]*)?|icon=[^>]*)>", string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        public virtual void UpdateLogUI()
        {
            if (m_logStackPanel == null || m_componentConsole?.m_subsystemConsole == null)
                return;

            m_logStackPanel.Children.Clear();
            List<MessageLogEntry> logs = m_componentConsole.m_subsystemConsole.m_logs;

            for (int i = 0; i < logs.Count; i++)
            {
                AppendLogEntryWidget(logs[i]);
            }

            m_scrollPending = true;
        }

        private void AppendLogEntryWidget(MessageLogEntry entry)
        {
            if (m_logStackPanel == null || m_componentConsole?.m_subsystemConsole == null)
                return;

            MessageType type = entry.Type;
            Color defaultColor = m_componentConsole.m_subsystemConsole.GetColor(type);
            string senderPrefix = string.IsNullOrEmpty(entry.Sender) || entry.Sender == "System"
                ? string.Empty
                : $"{entry.Sender}: ";
            string content = entry.Content ?? string.Empty;

            bool hasRichTags = content.IndexOf("<color=", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               content.IndexOf("<icon=", StringComparison.OrdinalIgnoreCase) >= 0;

            if (hasRichTags)
            {
                string fullRichLine = $" [{type}] {senderPrefix}{content}";
                float availableWidth = m_logStackPanel.ParentWidget != null && m_logStackPanel.ParentWidget.ActualSize.X > 100f
                    ? m_logStackPanel.ParentWidget.ActualSize.X - 24f
                    : (ActualSize.X > 100f ? ActualSize.X - 32f : 1000f);
                WidgetUtils.AddRichText(
                    m_logStackPanel,
                    fullRichLine,
                    defaultColor,
                    0.85f,
                    new Vector2(2f, 1f),
                    WidgetAlignment.Center,
                    WidgetAlignment.Near,
                    wordWrap: true,
                    maxWidth: availableWidth);
            }
            else
            {
                LabelWidget label = new LabelWidget
                {
                    Color = defaultColor,
                    FontScale = 0.85f,
                    HorizontalAlignment = WidgetAlignment.Near,
                    WordWrap = true,
                    Margin = new Vector2(2f, 1f),
                    Text = $" [{type}] {senderPrefix}{content}"
                };
                m_logStackPanel.Children.Add(label);
            }

            // SubsystemConsole chỉ giữ MaxLogs dòng; UI cũng phải cắt bớt để không phình vô hạn khi log bị spam (vd Repeating Command Block)
            while (m_logStackPanel.Children.Count > SubsystemConsole.MaxLogs)
                m_logStackPanel.Children.RemoveAt(0);
        }

        public void ScrollToBottom()
        {
            if (m_logStackPanel?.ParentWidget is ScrollPanelWidget scrollPanel)
            {
                float maxScroll = MathUtils.Max(scrollPanel.m_scrollAreaLength - scrollPanel.ActualSize.Y, 0f);
                scrollPanel.ScrollPosition = maxScroll;
                scrollPanel.ScrollSpeed = 0f;
            }
        }

        public void Dismiss()
        {
            Unsubscribe();
            DialogsManager.HideDialog(this);
        }
    }
}
