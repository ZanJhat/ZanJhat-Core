using System;
using System.Collections.Generic;
using System.Text;
using System.Xml.Linq;
using Engine;
using Engine.Input;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Interactive Survivalcraft 2 Terminal Dialog featuring:
    /// - Multi-color RichText log rendering (<see cref="RichTextParser" />)
    /// - Live contextual Autocomplete suggestion bar (touch chips + Tab key completion)
    /// - Command History navigation (Up/Down arrow keys + touch Prev/Next buttons)
    /// - One-tap Clear & Copy Log buttons
    /// </summary>
    public class ConsoleDialog : Dialog
    {
        public ComponentConsole m_componentConsole;

        public StackPanelWidget m_logStackPanel;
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
        private List<CompletionSuggestion> m_currentSuggestions = new List<CompletionSuggestion>();
        private readonly List<(BevelledButtonWidget Button, CompletionSuggestion Suggestion)> m_suggestionButtons =
            new List<(BevelledButtonWidget, CompletionSuggestion)>();

        public ConsoleDialog(ComponentConsole componentConsole)
        {
            XElement node = ContentManager.Get<XElement>("Dialogs/ConsoleDialog");
            LoadContents(this, node);

            m_componentConsole = componentConsole;

            m_logStackPanel = Children.Find<StackPanelWidget>("LogStackPanel");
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
            }

            if (m_componentConsole?.m_subsystemConsole != null)
            {
                m_componentConsole.m_subsystemConsole.MessageAdded += OnMessageAdded;
            }

            UpdateLogUI();
            RefreshAutocompleteSuggestions();
        }

        private void OnMessageAdded(MessageLogEntry entry)
        {
            AppendLogEntryWidget(entry);
            m_scrollPending = true;
        }

        public override void Update()
        {
            if (m_scrollPending)
            {
                ScrollToBottom();
                m_scrollPending = false;
            }

            // Quick '/' command prefix toggle button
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

            // History navigation buttons (touch/mobile friendly) + keyboard Up/Down arrows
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

            // Tab key autocomplete on PC
            if (m_inputTextBox != null && m_inputTextBox.HasFocus && Keyboard.IsKeyDownOnce(Key.Tab))
            {
                // Remove literal '	' if TextBoxWidget inserted one
                if (m_inputTextBox.Text.Contains('\t'))
                {
                    m_inputTextBox.Text = m_inputTextBox.Text.Replace("\t", "");
                }

                if (m_currentSuggestions.Count > 0)
                {
                    ApplySuggestion(m_currentSuggestions[0]);
                }
            }

            // Check suggestion chip clicks
            for (int i = 0; i < m_suggestionButtons.Count; i++)
            {
                var item = m_suggestionButtons[i];
                if (item.Button.IsClicked)
                {
                    ApplySuggestion(item.Suggestion);
                    break;
                }
            }

            // Clear button
            if (m_clearButton != null && m_clearButton.IsClicked)
            {
                m_componentConsole?.m_subsystemConsole?.ClearLogs();
                UpdateLogUI();
            }

            // Copy all logs to clipboard button
            if (m_copyButton != null && m_copyButton.IsClicked)
            {
                CopyLogsToClipboard();
            }

            // Send button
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
                UpdateLogUI();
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

        private void SetInputText(string text)
        {
            if (m_inputTextBox == null)
                return;

            m_inputTextBox.Text = text ?? string.Empty;
            m_inputTextBox.Caret = m_inputTextBox.Text.Length;
            RefreshAutocompleteSuggestions();
        }

        private void ApplySuggestion(CompletionSuggestion suggestion)
        {
            if (!string.IsNullOrEmpty(suggestion.ReplacementLine))
            {
                SetInputText(suggestion.ReplacementLine);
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
            if (currentText == m_lastAutocompleteQuery)
                return;

            m_lastAutocompleteQuery = currentText;
            m_suggestionStackPanel.Children.Clear();
            m_suggestionButtons.Clear();
            m_currentSuggestions.Clear();

            if (!currentText.TrimStart().StartsWith("/"))
                return;

            CommandRootDescriptor root = CommandManager.Application?.Root;
            if (root == null)
                return;

            m_currentSuggestions = CommandAutoCompleter.GetSuggestions(
                currentText,
                root,
                m_componentConsole?.m_subsystemConsole,
                5);

            foreach (CompletionSuggestion suggestion in m_currentSuggestions)
            {
                var chipButton = new BevelledButtonWidget
                {
                    Text = suggestion.DisplayText,
                    FontScale = 0.72f,
                    Size = new Vector2(MathUtils.Max(78f, suggestion.DisplayText.Length * 11f + 22f), 32f),
                    Margin = new Vector2(3f, 0f),
                    HorizontalAlignment = WidgetAlignment.Near,
                    VerticalAlignment = WidgetAlignment.Center
                };
                m_suggestionStackPanel.Children.Add(chipButton);
                m_suggestionButtons.Add((chipButton, suggestion));
            }
        }

        private void CopyLogsToClipboard()
        {
            SubsystemConsole sub = m_componentConsole?.m_subsystemConsole;
            if (sub == null)
                return;

            var sb = new StringBuilder();
            foreach (MessageLogEntry entry in sub.m_logs)
            {
                string sender = string.IsNullOrEmpty(entry.Sender) ? string.Empty : $"{entry.Sender}: ";
                sb.AppendLine($"[{entry.Type}] {sender}{StripRichTextTags(entry.Content)}");
            }

            ClipboardManager.ClipboardString = sb.ToString();
            sub.AddSystemLine(MessageType.Info, "<color=90,235,105>Copied terminal logs to clipboard.</color>");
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
                WidgetUtils.AddRichText(
                    m_logStackPanel,
                    fullRichLine,
                    defaultColor,
                    0.85f,
                    new Vector2(2f, 1f),
                    WidgetAlignment.Center,
                    WidgetAlignment.Near,
                    wordWrap: true,
                    maxWidth: 610f);
            }
            else
            {
                var label = new LabelWidget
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
            if (m_componentConsole?.m_subsystemConsole != null)
            {
                m_componentConsole.m_subsystemConsole.MessageAdded -= OnMessageAdded;
            }
            DialogsManager.HideDialog(this);
        }
    }
}
