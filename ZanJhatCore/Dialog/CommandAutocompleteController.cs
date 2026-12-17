using System;
using System.Collections.Generic;
using Engine;
using Engine.Input;
using Game;

namespace ZanJhat.Core
{
    // Bộ điều khiển gợi ý lệnh Brigadier dùng chung cho các dialog nhập lệnh (ConsoleDialog, EditCommandBlockDialog...).
    public class CommandAutocompleteController
    {
        private readonly TextBoxWidget m_textBox;
        private readonly Widget m_suggestionBar;
        private readonly StackPanelWidget m_suggestionStackPanel;
        private readonly Func<CommandSource> m_previewSourceFactory;
        private readonly bool m_requireLeadingSlash;
        private readonly float m_fontScale;
        private readonly float m_chipHeight;
        private readonly float m_minChipWidth;
        private readonly float m_charWidth;
        private readonly float m_chipPadding;
        private readonly int m_maxSuggestions;

        private string m_lastQuery;
        private readonly List<(string DisplayText, string ReplacementLine, int NewCaret)> m_currentSuggestions =
            new List<(string, string, int)>();
        private readonly List<(BevelledButtonWidget Button, string ReplacementLine, int NewCaret)> m_suggestionButtons =
            new List<(BevelledButtonWidget, string, int)>();

        public CommandAutocompleteController(
            TextBoxWidget textBox,
            Widget suggestionBar,
            StackPanelWidget suggestionStackPanel,
            Func<CommandSource> previewSourceFactory,
            bool requireLeadingSlash,
            float fontScale = 0.72f,
            float chipHeight = 36f,
            float minChipWidth = 78f,
            float charWidth = 11f,
            float chipPadding = 22f,
            int maxSuggestions = 6)
        {
            m_textBox = textBox;
            m_suggestionBar = suggestionBar;
            m_suggestionStackPanel = suggestionStackPanel;
            m_previewSourceFactory = previewSourceFactory;
            m_requireLeadingSlash = requireLeadingSlash;
            m_fontScale = fontScale;
            m_chipHeight = chipHeight;
            m_minChipWidth = minChipWidth;
            m_charWidth = charWidth;
            m_chipPadding = chipPadding;
            m_maxSuggestions = maxSuggestions;
        }

        public void Attach()
        {
            if (m_textBox != null)
            {
                m_textBox.TextChanged += _ => Refresh();
                m_textBox.FocusLost += tb =>
                {
                    // WORKAROUND (Android): Keyboard.ShowKeyboard cập nhật Text rồi bỏ Focus nhưng giữ Caret cũ (thường = 0)
                    tb.Caret = tb.Text?.Length ?? 0;
                    Refresh();
                };
            }

            Refresh();
        }

        public void Update()
        {
            if (m_textBox != null && m_textBox.HasFocus && Keyboard.IsKeyDownOnce(Key.Tab))
            {
                // Lọc ký tự '\t' do TextBoxWidget tự chèn trước khi chạy autocomplete
                if (m_textBox.Text != null && m_textBox.Text.Contains('\t'))
                {
                    m_textBox.Text = m_textBox.Text.Replace("\t", string.Empty);
                }

                if (m_currentSuggestions.Count > 0)
                {
                    ApplySuggestion(m_currentSuggestions[0].ReplacementLine, m_currentSuggestions[0].NewCaret);
                }
            }

            // Luôn đồng bộ gợi ý kể cả khi bàn phím ảo Android đóng và làm mất Focus
            if (m_textBox != null)
            {
                Refresh();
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
        }

        public void ApplySuggestion(string replacementLine, int newCaret)
        {
            if (m_textBox == null || string.IsNullOrEmpty(replacementLine))
                return;

            m_textBox.Text = replacementLine;
            m_textBox.Caret = Math.Clamp(newCaret, 0, m_textBox.Text.Length);
            m_textBox.HasFocus = true;
            Refresh();
        }

        public void Refresh()
        {
            if (m_suggestionStackPanel == null || m_textBox == null)
                return;

            string currentText = m_textBox.Text ?? string.Empty;
            int caret = m_textBox.HasFocus
                ? Math.Clamp(m_textBox.Caret, 0, currentText.Length)
                : currentText.Length;
            string cacheKey = $"{caret}:{currentText}";
            if (cacheKey == m_lastQuery)
                return;

            m_lastQuery = cacheKey;
            m_suggestionStackPanel.Children.Clear();
            m_suggestionButtons.Clear();
            m_currentSuggestions.Clear();
            if (m_suggestionBar != null)
                m_suggestionBar.IsVisible = false;

            string trimmedStart = currentText.TrimStart();
            int leadingSpaces = currentText.Length - trimmedStart.Length;
            bool hasSlash = trimmedStart.StartsWith("/", StringComparison.Ordinal);

            if (m_requireLeadingSlash)
            {
                if (!hasSlash || caret <= leadingSpaces)
                    return;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(currentText))
                    return;
            }

            int prefixLen = leadingSpaces + (hasSlash ? 1 : 0);
            if (caret < prefixLen)
                return;

            if (CommandManager.Dispatcher == null)
                CommandManager.Initialize();

            string prefix = currentText.Substring(0, prefixLen);
            string body = currentText.Substring(prefixLen);
            int bodyCursor = Math.Clamp(caret - prefixLen, 0, body.Length);

            CommandSource previewSource = m_previewSourceFactory != null
                ? m_previewSourceFactory()
                : CommandSource.FromSystem(null);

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

            int limit = Math.Min(m_maxSuggestions, brigSuggestions.List.Count);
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
                    FontScale = m_fontScale,
                    Size = new Vector2(MathUtils.Max(m_minChipWidth, display.Length * m_charWidth + m_chipPadding), m_chipHeight),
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
    }
}
