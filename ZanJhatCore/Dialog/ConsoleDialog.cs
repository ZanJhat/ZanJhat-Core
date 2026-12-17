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
        private readonly CommandAutocompleteController m_autocomplete;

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
            }

            m_autocomplete = new CommandAutocompleteController(
                m_inputTextBox,
                m_suggestionBar,
                m_suggestionStackPanel,
                () => m_componentConsole != null
                    ? CommandSource.FromPlayer(m_componentConsole.m_subsystemConsole, m_componentConsole)
                    : CommandSource.FromSystem(m_componentConsole?.m_subsystemConsole),
                requireLeadingSlash: true,
                fontScale: 0.72f,
                chipHeight: 36f,
                minChipWidth: 78f,
                charWidth: 11f,
                chipPadding: 22f);

            if (m_componentConsole?.m_subsystemConsole != null)
            {
                m_componentConsole.m_subsystemConsole.MessageAdded += OnMessageAdded;
                m_componentConsole.m_subsystemConsole.LogsCleared += OnLogsCleared;
            }

            UpdateLogUI();
            m_autocomplete.Attach();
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

            m_autocomplete?.Update();

            if (m_clearButton != null && m_clearButton.IsClicked)
            {
                m_componentConsole?.m_subsystemConsole?.ClearLogs();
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
                m_autocomplete?.Refresh();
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
            m_autocomplete?.Refresh();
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
