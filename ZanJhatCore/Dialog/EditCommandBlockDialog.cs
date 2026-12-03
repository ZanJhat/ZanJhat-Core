using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Engine;
using Engine.Input;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Hộp thoại chỉnh sửa Command Block thiết kế theo giao diện Minecraft Bedrock Edition:
    /// - Cột trái: Hover Note, Block Type (Impulse / Chain / Repeat kèm icon khối), Condition, Electric,
    ///   Execute on First Tick, Delay in Ticks và nút Cancel.
    /// - Cột phải: Command Input + nút chèn tọa độ Pos + nút mở rộng (+), gợi ý Brigadier Autocomplete,
    ///   chú thích Target Selector (@s/@p/@r/@a/@e), công tắc &amp; khung Previous Output, và bảng tóm tắt trạng thái.
    /// - Nút X (góc trên phải) lưu và đóng; nút Cancel hủy thay đổi và đóng.
    /// </summary>
    public class EditCommandBlockDialog : Dialog
    {
        private static readonly Color ImpulseColor = new(224, 132, 74);
        private static readonly Color ChainColor = new(118, 198, 168);
        private static readonly Color RepeatColor = new(150, 120, 235);
        private static readonly Color ToggleOnTrackColor = new(115, 115, 115);
        private static readonly Color ToggleOffTrackColor = new(65, 65, 65);

        private readonly SubsystemCommandBlockBehavior m_subsystem;
        private readonly Point3 m_point;
        private readonly CommandBlockData m_draftData;

        private CommandBlock.Type m_blockType;
        private bool m_conditional;
        private bool m_isExpanded;
        private bool m_suppressDelayTextEvent;

        private BevelledButtonWidget m_closeButton;
        private BevelledButtonWidget m_cancelButton;
        private Widget m_leftColumn;
        private Widget m_columnDivider;

        private TextBoxWidget m_hoverNoteTextBox;
        private LabelWidget m_hoverNotePlaceholder;

        private BevelledButtonWidget m_blockTypeButton;
        private BlockIconWidget m_blockTypeIcon;
        private LabelWidget m_blockTypeLabel;

        private BevelledButtonWidget m_conditionButton;
        private LabelWidget m_conditionLabel;

        private BevelledButtonWidget m_electricButton;
        private LabelWidget m_electricLabel;

        private ClickableWidget m_firstTickToggle;
        private RectangleWidget m_firstTickTrack;
        private RectangleWidget m_firstTickKnob;

        private TextBoxWidget m_delayTextBox;

        private TextBoxWidget m_commandTextBox;
        private BevelledButtonWidget m_insertPosButton;
        private BevelledButtonWidget m_expandButton;

        private Widget m_suggestionBar;
        private StackPanelWidget m_suggestionStackPanel;
        private Widget m_selectorLegendPanel;

        private ClickableWidget m_outputToggle;
        private RectangleWidget m_outputTrack;
        private RectangleWidget m_outputKnob;
        private LabelWidget m_previousOutputLabel;

        private LabelWidget m_summaryBlockTypeLabel;
        private LabelWidget m_summaryConditionLabel;
        private LabelWidget m_summaryElectricLabel;

        private string m_lastAutocompleteQuery;
        private readonly List<(string DisplayText, string ReplacementLine, int NewCaret)> m_currentSuggestions = new();
        private readonly List<(BevelledButtonWidget Button, string ReplacementLine, int NewCaret)> m_suggestionButtons = new();

        public EditCommandBlockDialog(SubsystemCommandBlockBehavior subsystem, Point3 point)
        {
            XElement node = ContentManager.Get<XElement>("Dialogs/EditCommandBlockDialog");
            LoadContents(this, node);

            m_subsystem = subsystem;
            m_point = point;

            int cellValue = subsystem.SubsystemTerrain.Terrain.GetCellValue(point.X, point.Y, point.Z);
            int blockData = Terrain.ExtractData(cellValue);
            m_blockType = CommandBlock.GetBlockType(blockData);
            m_conditional = CommandBlock.GetConditional(blockData);
            m_draftData = subsystem.GetOrCreateCommandBlockData(point).Clone();

            m_closeButton = Children.Find<BevelledButtonWidget>("CloseButton");
            m_cancelButton = Children.Find<BevelledButtonWidget>("CancelButton");
            m_leftColumn = Children.Find<Widget>("LeftColumn");
            m_columnDivider = Children.Find<Widget>("ColumnDivider");

            m_hoverNoteTextBox = Children.Find<TextBoxWidget>("HoverNoteTextBox");
            m_hoverNotePlaceholder = Children.Find<LabelWidget>("HoverNotePlaceholder");

            m_blockTypeButton = Children.Find<BevelledButtonWidget>("BlockTypeButton");
            m_blockTypeIcon = Children.Find<BlockIconWidget>("BlockTypeIcon");
            m_blockTypeLabel = Children.Find<LabelWidget>("BlockTypeLabel");

            m_conditionButton = Children.Find<BevelledButtonWidget>("ConditionButton");
            m_conditionLabel = Children.Find<LabelWidget>("ConditionLabel");

            m_electricButton = Children.Find<BevelledButtonWidget>("ElectricButton");
            m_electricLabel = Children.Find<LabelWidget>("ElectricLabel");

            m_firstTickToggle = Children.Find<ClickableWidget>("FirstTickToggle");
            m_firstTickTrack = Children.Find<RectangleWidget>("FirstTickTrack");
            m_firstTickKnob = Children.Find<RectangleWidget>("FirstTickKnob");

            m_delayTextBox = Children.Find<TextBoxWidget>("DelayTextBox");

            m_commandTextBox = Children.Find<TextBoxWidget>("CommandTextBox");
            m_insertPosButton = Children.Find<BevelledButtonWidget>("InsertPosButton");
            m_expandButton = Children.Find<BevelledButtonWidget>("ExpandButton");

            m_suggestionBar = Children.Find<Widget>("SuggestionBar", false);
            m_suggestionStackPanel = Children.Find<StackPanelWidget>("SuggestionStackPanel", false);
            m_selectorLegendPanel = Children.Find<Widget>("SelectorLegendPanel", false);

            m_outputToggle = Children.Find<ClickableWidget>("OutputToggle");
            m_outputTrack = Children.Find<RectangleWidget>("OutputTrack");
            m_outputKnob = Children.Find<RectangleWidget>("OutputKnob");
            m_previousOutputLabel = Children.Find<LabelWidget>("PreviousOutputLabel");

            m_summaryBlockTypeLabel = Children.Find<LabelWidget>("SummaryBlockTypeLabel");
            m_summaryConditionLabel = Children.Find<LabelWidget>("SummaryConditionLabel");
            m_summaryElectricLabel = Children.Find<LabelWidget>("SummaryElectricLabel");

            if (m_hoverNoteTextBox != null)
            {
                m_hoverNoteTextBox.MaximumLength = 64;
                m_hoverNoteTextBox.Title = "Hover Note";
                m_hoverNoteTextBox.Text = m_draftData.HoverNote ?? string.Empty;
                m_hoverNoteTextBox.TextChanged += _ => UpdateHoverNotePlaceholder();
            }

            if (m_delayTextBox != null)
            {
                m_delayTextBox.MaximumLength = 6;
                m_delayTextBox.Title = "Delay in Ticks";
                m_delayTextBox.Text = m_draftData.TickDelay.ToString(CultureInfo.InvariantCulture);
                m_delayTextBox.TextChanged += OnDelayTextChanged;
            }

            if (m_commandTextBox != null)
            {
                m_commandTextBox.MaximumLength = 2048;
                m_commandTextBox.Title = "Command Input";
                m_commandTextBox.SwitchTextBoxWhenTabbed = false;
                m_commandTextBox.Text = m_draftData.Command ?? string.Empty;
                m_commandTextBox.TextChanged += _ => RefreshAutocompleteSuggestions();
                m_commandTextBox.FocusLost += tb =>
                {
                    // Trên Android, Keyboard.ShowKeyboard gán Text rồi set HasFocus = false nhưng giữ Caret cũ (thường = 0)
                    tb.Caret = tb.Text?.Length ?? 0;
                    RefreshAutocompleteSuggestions();
                };
                m_commandTextBox.Enter += _ => SaveAndDismiss();
            }

            RefreshAllUI();
            RefreshAutocompleteSuggestions();
        }

        private void OnDelayTextChanged(TextBoxWidget textBox)
        {
            if (m_suppressDelayTextEvent || textBox == null)
                return;

            string raw = textBox.Text ?? string.Empty;
            StringBuilder filtered = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                if (char.IsDigit(raw[i]))
                    filtered.Append(raw[i]);
            }

            string clean = filtered.ToString();
            if (clean != raw)
            {
                m_suppressDelayTextEvent = true;
                textBox.Text = clean;
                textBox.Caret = clean.Length;
                m_suppressDelayTextEvent = false;
            }

            if (int.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ticks))
            {
                m_draftData.TickDelay = Math.Clamp(ticks, 0, 72000);
            }
            else
            {
                m_draftData.TickDelay = 0;
            }
        }

        public override void Update()
        {
            if (m_blockTypeButton != null && m_blockTypeButton.IsClicked)
            {
                OpenBlockTypeSelector();
            }

            if (m_conditionButton != null && m_conditionButton.IsClicked)
            {
                OpenConditionSelector();
            }

            if (m_electricButton != null && m_electricButton.IsClicked)
            {
                OpenElectricSelector();
            }

            if (m_firstTickToggle != null && m_firstTickToggle.IsClicked)
            {
                AudioManager.PlaySound("Audio/UI/ButtonClick", 1f, 0f, 0f);
                m_draftData.ExecuteOnFirstTick = !m_draftData.ExecuteOnFirstTick;
                RefreshToggleVisuals();
            }

            if (m_outputToggle != null && m_outputToggle.IsClicked)
            {
                AudioManager.PlaySound("Audio/UI/ButtonClick", 1f, 0f, 0f);
                m_draftData.TrackOutput = !m_draftData.TrackOutput;
                if (!m_draftData.TrackOutput)
                {
                    m_draftData.LastOutput = string.Empty;
                }
                RefreshOutputUI();
            }

            if (m_insertPosButton != null && m_insertPosButton.IsClicked && m_commandTextBox != null)
            {
                AudioManager.PlaySound("Audio/UI/ButtonClick", 1f, 0f, 0f);
                string coords = $"{m_point.X} {m_point.Y} {m_point.Z}";
                ClipboardManager.ClipboardString = coords;
                InsertTextAtCaret(m_commandTextBox, coords);
            }

            if (m_expandButton != null && m_expandButton.IsClicked)
            {
                AudioManager.PlaySound("Audio/UI/ButtonClick", 1f, 0f, 0f);
                m_isExpanded = !m_isExpanded;
                if (m_leftColumn != null) m_leftColumn.IsVisible = !m_isExpanded;
                if (m_columnDivider != null) m_columnDivider.IsVisible = !m_isExpanded;
                if (m_selectorLegendPanel != null) m_selectorLegendPanel.IsVisible = !m_isExpanded;
                m_expandButton.Text = m_isExpanded ? "-" : "+";
            }

            // Tự động hoàn thành bằng phím Tab trên PC
            if (m_commandTextBox != null && m_commandTextBox.HasFocus && Keyboard.IsKeyDownOnce(Key.Tab))
            {
                if (m_commandTextBox.Text.Contains('\t'))
                {
                    m_commandTextBox.Text = m_commandTextBox.Text.Replace("\t", string.Empty);
                }

                if (m_currentSuggestions.Count > 0)
                {
                    ApplySuggestion(m_currentSuggestions[0].ReplacementLine, m_currentSuggestions[0].NewCaret);
                }
            }

            if (m_commandTextBox != null)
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

            // Nút X lưu & đóng giống Minecraft Bedrock
            if (m_closeButton != null && m_closeButton.IsClicked)
            {
                SaveAndDismiss();
                return;
            }

            // Nút Cancel hoặc phím Back/Escape hủy thay đổi & đóng
            if (Input.Cancel || (m_cancelButton != null && m_cancelButton.IsClicked))
            {
                DialogsManager.HideDialog(this);
            }
        }

        private void OpenBlockTypeSelector()
        {
            CommandBlock.Type[] options = { CommandBlock.Type.Impulse, CommandBlock.Type.Chain, CommandBlock.Type.Repeating };
            ListSelectionDialog dialog = new ListSelectionDialog(
                "Block Type",
                options,
                54f,
                obj =>
                {
                    CommandBlock.Type t = (CommandBlock.Type)obj;
                    int iconData = CommandBlock.SetConditional(CommandBlock.SetBlockType(0, t), m_conditional);
                    int iconValue = Terrain.MakeBlockValue(CommandBlock.Index, 0, iconData);
                    StackPanelWidget row = new StackPanelWidget
                    {
                        Direction = LayoutDirection.Horizontal,
                        HorizontalAlignment = WidgetAlignment.Near,
                        VerticalAlignment = WidgetAlignment.Center,
                        Margin = new Vector2(14f, 0f)
                    };
                    row.Children.Add(new BlockIconWidget
                    {
                        Value = iconValue,
                        Size = new Vector2(34f, 34f),
                        VerticalAlignment = WidgetAlignment.Center,
                        Margin = new Vector2(0f, 0f)
                    });
                    row.Children.Add(new LabelWidget
                    {
                        Text = GetBlockTypeDisplayName(t),
                        Color = GetBlockTypeColor(t),
                        FontScale = 0.9f,
                        VerticalAlignment = WidgetAlignment.Center,
                        Margin = new Vector2(12f, 0f)
                    });
                    return row;
                },
                obj =>
                {
                    CommandBlock.Type selected = (CommandBlock.Type)obj;
                    if (selected != m_blockType)
                    {
                        m_blockType = selected;
                        // Giống Bedrock: chuyển sang Chain mặc định đề xuất Always Active
                        if (selected == CommandBlock.Type.Chain)
                        {
                            m_draftData.AlwaysActive = true;
                        }
                        RefreshAllUI();
                    }
                });
            DialogsManager.ShowDialog(this, dialog);
        }

        private void OpenConditionSelector()
        {
            bool[] options = { false, true };
            ListSelectionDialog dialog = new ListSelectionDialog(
                "Condition",
                options,
                48f,
                obj => (bool)obj ? "Conditional" : "Unconditional",
                obj =>
                {
                    m_conditional = (bool)obj;
                    RefreshAllUI();
                });
            DialogsManager.ShowDialog(this, dialog);
        }

        private void OpenElectricSelector()
        {
            bool[] options = { false, true };
            ListSelectionDialog dialog = new ListSelectionDialog(
                "Electric",
                options,
                48f,
                obj => (bool)obj ? "Always Active" : "Needs Electric",
                obj =>
                {
                    m_draftData.AlwaysActive = (bool)obj;
                    RefreshAllUI();
                });
            DialogsManager.ShowDialog(this, dialog);
        }

        private void RefreshAllUI()
        {
            UpdateHoverNotePlaceholder();

            string typeName = GetBlockTypeDisplayName(m_blockType);
            Color typeColor = GetBlockTypeColor(m_blockType);
            string condName = m_conditional ? "Conditional" : "Unconditional";
            string electricName = m_draftData.AlwaysActive ? "Always Active" : "Needs Electric";

            if (m_blockTypeIcon != null)
            {
                int previewData = CommandBlock.SetConditional(CommandBlock.SetBlockType(0, m_blockType), m_conditional);
                m_blockTypeIcon.Value = Terrain.MakeBlockValue(CommandBlock.Index, 0, previewData);
            }

            if (m_blockTypeLabel != null)
            {
                m_blockTypeLabel.Text = typeName;
                m_blockTypeLabel.Color = typeColor;
            }

            if (m_conditionLabel != null)
                m_conditionLabel.Text = condName;

            if (m_electricLabel != null)
                m_electricLabel.Text = electricName;

            if (m_summaryBlockTypeLabel != null)
            {
                m_summaryBlockTypeLabel.Text = typeName;
                m_summaryBlockTypeLabel.Color = typeColor;
            }

            if (m_summaryConditionLabel != null)
                m_summaryConditionLabel.Text = condName;

            if (m_summaryElectricLabel != null)
                m_summaryElectricLabel.Text = electricName;

            RefreshToggleVisuals();
            RefreshOutputUI();
        }

        private void UpdateHoverNotePlaceholder()
        {
            if (m_hoverNotePlaceholder != null && m_hoverNoteTextBox != null)
            {
                m_hoverNotePlaceholder.IsVisible = string.IsNullOrEmpty(m_hoverNoteTextBox.Text);
            }
        }

        private void RefreshToggleVisuals()
        {
            if (m_firstTickTrack != null)
                m_firstTickTrack.FillColor = m_draftData.ExecuteOnFirstTick ? ToggleOnTrackColor : ToggleOffTrackColor;
            if (m_firstTickKnob != null)
                m_firstTickKnob.HorizontalAlignment = m_draftData.ExecuteOnFirstTick ? WidgetAlignment.Far : WidgetAlignment.Near;
        }

        private void RefreshOutputUI()
        {
            if (m_outputTrack != null)
                m_outputTrack.FillColor = m_draftData.TrackOutput ? ToggleOnTrackColor : ToggleOffTrackColor;
            if (m_outputKnob != null)
                m_outputKnob.HorizontalAlignment = m_draftData.TrackOutput ? WidgetAlignment.Far : WidgetAlignment.Near;

            if (m_previousOutputLabel != null)
            {
                string outputText = m_draftData.TrackOutput && !string.IsNullOrWhiteSpace(m_draftData.LastOutput)
                    ? m_draftData.LastOutput
                    : "-";
                m_previousOutputLabel.Text = outputText;
            }
        }

        private void InsertTextAtCaret(TextBoxWidget textBox, string insert)
        {
            string current = textBox.Text ?? string.Empty;
            int caret = Math.Clamp(textBox.Caret, 0, current.Length);
            bool needLeadingSpace = caret > 0 && !char.IsWhiteSpace(current[caret - 1]);
            string payload = needLeadingSpace ? " " + insert : insert;
            string updated = current.Insert(caret, payload);
            if (updated.Length <= textBox.MaximumLength)
            {
                textBox.Text = updated;
                textBox.Caret = caret + payload.Length;
                textBox.HasFocus = true;
                RefreshAutocompleteSuggestions();
            }
        }

        private void ApplySuggestion(string replacementLine, int newCaret)
        {
            if (m_commandTextBox == null || string.IsNullOrEmpty(replacementLine))
                return;

            m_commandTextBox.Text = replacementLine;
            m_commandTextBox.Caret = Math.Clamp(newCaret, 0, m_commandTextBox.Text.Length);
            m_commandTextBox.HasFocus = true;
            RefreshAutocompleteSuggestions();
        }

        private void RefreshAutocompleteSuggestions()
        {
            if (m_suggestionStackPanel == null || m_commandTextBox == null)
                return;

            string currentText = m_commandTextBox.Text ?? string.Empty;
            int caret = m_commandTextBox.HasFocus
                ? Math.Clamp(m_commandTextBox.Caret, 0, currentText.Length)
                : currentText.Length;
            string cacheKey = $"{caret}:{currentText}";
            if (cacheKey == m_lastAutocompleteQuery)
                return;

            m_lastAutocompleteQuery = cacheKey;
            m_suggestionStackPanel.Children.Clear();
            m_suggestionButtons.Clear();
            m_currentSuggestions.Clear();
            if (m_suggestionBar != null) m_suggestionBar.IsVisible = false;

            if (string.IsNullOrWhiteSpace(currentText))
                return;

            if (CommandManager.Dispatcher == null)
                CommandManager.Initialize();

            string trimmedStart = currentText.TrimStart();
            int leadingSpaces = currentText.Length - trimmedStart.Length;
            bool hasSlash = trimmedStart.StartsWith("/", StringComparison.Ordinal);
            int prefixLen = leadingSpaces + (hasSlash ? 1 : 0);
            if (caret < prefixLen)
                return;

            string prefix = currentText.Substring(0, prefixLen);
            string body = currentText.Substring(prefixLen);
            int bodyCursor = Math.Clamp(caret - prefixLen, 0, body.Length);

            Vector3 blockCenter = new(m_point.X + 0.5f, m_point.Y + 0.5f, m_point.Z + 0.5f);
            CommandSource previewSource = CommandSource.FromCommandBlock(
                m_subsystem.m_subsystemConsole,
                blockCenter,
                string.IsNullOrWhiteSpace(m_hoverNoteTextBox?.Text) ? "@" : m_hoverNoteTextBox.Text.Trim());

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
                    FontScale = 0.7f,
                    Size = new Vector2(MathUtils.Max(74f, display.Length * 10.5f + 20f), 32f),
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

        private void SaveAndDismiss()
        {
            AudioManager.PlaySound("Audio/UI/ButtonClick", 1f, 0f, 0f);
            m_draftData.Command = m_commandTextBox?.Text?.Trim() ?? string.Empty;
            m_draftData.HoverNote = m_hoverNoteTextBox?.Text?.Trim() ?? string.Empty;
            if (m_delayTextBox != null &&
                int.TryParse(m_delayTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ticks))
            {
                m_draftData.TickDelay = Math.Clamp(ticks, 0, 72000);
            }
            else
            {
                m_draftData.TickDelay = 0;
            }

            m_subsystem.ApplyBlockSettings(m_point, m_blockType, m_conditional, m_draftData);
            DialogsManager.HideDialog(this);
        }

        private static string GetBlockTypeDisplayName(CommandBlock.Type type) => type switch
        {
            CommandBlock.Type.Chain => "Chain",
            CommandBlock.Type.Repeating => "Repeat",
            _ => "Impulse"
        };

        private static Color GetBlockTypeColor(CommandBlock.Type type) => type switch
        {
            CommandBlock.Type.Chain => ChainColor,
            CommandBlock.Type.Repeating => RepeatColor,
            _ => ImpulseColor
        };
    }
}
