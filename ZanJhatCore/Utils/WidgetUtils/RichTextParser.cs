using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Engine;
using Engine.Graphics;
using Engine.Media;
using Game;

namespace ZanJhat.Core
{
    public static class RichTextParser
    {
        public const string TypeName = "RichTextParser";

        // Chỉ khớp với các thẻ hợp lệ của RichTextParser: <color=...>, </color>, <icon=...>
        // Nhờ đó các chuỗi như <x>, <y>, <z>, <command>, <value> không bị nuốt mất.
        private static readonly Regex TagRegex = new Regex(
            @"<(/?color(?:=[^>]*)?|icon=[^>]*)>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private enum SegmentKind
        {
            Text,
            Icon
        }

        private struct RichSegment
        {
            public SegmentKind Kind;
            public string Content;
            public Color Color;
        }

        /// <summary>
        /// Phân tích chuỗi RichText và thêm các Widget vào một <see cref="StackPanelWidget" />.
        /// Cú pháp hỗ trợ:
        /// - Đổi màu: <c>&lt;color=R,G,B[,A]&gt;</c>
        /// - Trả về màu trước đó: <c>&lt;/color&gt;</c>
        /// - Chèn Icon: <c>&lt;icon=Đường/Dẫn/Ảnh&gt;</c>
        /// Khi <paramref name="wordWrap" /> = <c>true</c>, văn bản và icon sẽ tự động xuống dòng khi vượt quá <paramref name="maxWidth" />.
        /// </summary>
        public static void PopulateRichText(
            StackPanelWidget parent,
            string text,
            float fontScale,
            Color defaultColor,
            bool wordWrap = false,
            float maxWidth = 600f)
        {
            if (parent == null)
                return;

            text ??= string.Empty;
            List<RichSegment> segments = ParseSegments(text, defaultColor);

            if (!wordWrap)
            {
                parent.Direction = LayoutDirection.Horizontal;
                foreach (RichSegment seg in segments)
                {
                    if (seg.Kind == SegmentKind.Icon)
                        CreateIcon(parent, seg.Content, fontScale);
                    else
                        CreateLabel(parent, seg.Content, seg.Color, fontScale, false);
                }
                return;
            }

            // Chế độ WordWrap: Xếp các dòng ngang (Horizontal Row) bên trong StackPanel dọc (Vertical)
            parent.Direction = LayoutDirection.Vertical;
            parent.HorizontalAlignment = WidgetAlignment.Near;

            float effectiveMaxWidth = MathUtils.Max(maxWidth, 80f);
            StackPanelWidget currentRow = CreateHorizontalRow(parent);
            float currentRowWidth = 0f;

            StringBuilder pendingText = new StringBuilder();
            Color pendingColor = defaultColor;

            void FlushPendingText()
            {
                if (pendingText.Length > 0)
                {
                    CreateLabel(currentRow, pendingText.ToString(), pendingColor, fontScale, false);
                    pendingText.Clear();
                }
            }

            void StartNewRow()
            {
                FlushPendingText();
                currentRow = CreateHorizontalRow(parent);
                currentRowWidth = 0f;
            }

            foreach (RichSegment seg in segments)
            {
                if (seg.Kind == SegmentKind.Icon)
                {
                    FlushPendingText();
                    float iconSize = fontScale * 28f;
                    if (currentRowWidth > 0f && currentRowWidth + iconSize > effectiveMaxWidth)
                    {
                        StartNewRow();
                    }
                    CreateIcon(currentRow, seg.Content, fontScale);
                    currentRowWidth += iconSize;
                    continue;
                }

                // Nếu đổi màu so với đoạn text đang gom trên cùng dòng thì flush đoạn màu cũ trước
                if (pendingText.Length > 0 && pendingColor != seg.Color)
                {
                    FlushPendingText();
                }
                pendingColor = seg.Color;

                string normalized = seg.Content.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] lines = normalized.Split('\n');

                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    if (lineIdx > 0)
                    {
                        StartNewRow();
                        pendingColor = seg.Color;
                    }

                    string linePart = lines[lineIdx];
                    if (string.IsNullOrEmpty(linePart))
                        continue;

                    List<string> tokens = SplitIntoWrapTokens(linePart);
                    foreach (string token in tokens)
                    {
                        float tokenWidth = MeasureTextWidth(token, fontScale);

                        // Nếu dòng hiện tại đã có nội dung và thêm token này bị tràn -> xuống dòng mới
                        if (currentRowWidth > 0f && currentRowWidth + tokenWidth > effectiveMaxWidth)
                        {
                            StartNewRow();
                            pendingColor = seg.Color;

                            string trimmedToken = token.TrimStart(' ');
                            if (string.IsNullOrEmpty(trimmedToken))
                                continue;

                            float trimmedWidth = MeasureTextWidth(trimmedToken, fontScale);
                            if (trimmedWidth <= effectiveMaxWidth)
                            {
                                pendingText.Append(trimmedToken);
                                currentRowWidth += trimmedWidth;
                            }
                            else
                            {
                                AppendLongUnbrokenToken(
                                    trimmedToken,
                                    fontScale,
                                    effectiveMaxWidth,
                                    ref currentRowWidth,
                                    pendingText,
                                    StartNewRow);
                            }
                        }
                        else if (currentRowWidth == 0f && tokenWidth > effectiveMaxWidth)
                        {
                            AppendLongUnbrokenToken(
                                token,
                                fontScale,
                                effectiveMaxWidth,
                                ref currentRowWidth,
                                pendingText,
                                StartNewRow);
                        }
                        else
                        {
                            pendingText.Append(token);
                            currentRowWidth += tokenWidth;
                        }
                    }
                }
            }

            FlushPendingText();
        }

        private static void AppendLongUnbrokenToken(
            string token,
            float fontScale,
            float maxWidth,
            ref float currentRowWidth,
            StringBuilder pendingText,
            Action startNewRow)
        {
            for (int i = 0; i < token.Length; i++)
            {
                string ch = token[i].ToString();
                float cw = MeasureTextWidth(ch, fontScale);
                if (currentRowWidth > 0f && currentRowWidth + cw > maxWidth)
                {
                    startNewRow();
                }
                pendingText.Append(ch);
                currentRowWidth += cw;
            }
        }

        private static List<RichSegment> ParseSegments(string text, Color defaultColor)
        {
            List<RichSegment> segments = new List<RichSegment>();
            Stack<Color> colorStack = new Stack<Color>();
            colorStack.Push(defaultColor);

            int lastProcessedIndex = 0;

            foreach (Match match in TagRegex.Matches(text))
            {
                if (match.Index > lastProcessedIndex)
                {
                    string plainText = text.Substring(lastProcessedIndex, match.Index - lastProcessedIndex);
                    segments.Add(new RichSegment
                    {
                        Kind = SegmentKind.Text,
                        Content = plainText,
                        Color = colorStack.Peek()
                    });
                }

                string tagContent = match.Groups[1].Value.Trim();

                if (tagContent.StartsWith("color=", StringComparison.OrdinalIgnoreCase))
                {
                    ParseAndPushColor(tagContent.Substring(6), colorStack);
                }
                else if (tagContent.Equals("/color", StringComparison.OrdinalIgnoreCase))
                {
                    if (colorStack.Count > 1)
                        colorStack.Pop();
                }
                else if (tagContent.StartsWith("icon=", StringComparison.OrdinalIgnoreCase))
                {
                    string iconPath = tagContent.Substring(5).Trim();
                    segments.Add(new RichSegment
                    {
                        Kind = SegmentKind.Icon,
                        Content = iconPath,
                        Color = Color.White
                    });
                }
                else
                {
                    segments.Add(new RichSegment
                    {
                        Kind = SegmentKind.Text,
                        Content = match.Value,
                        Color = colorStack.Peek()
                    });
                }

                lastProcessedIndex = match.Index + match.Length;
            }

            if (lastProcessedIndex < text.Length)
            {
                string remainingText = text.Substring(lastProcessedIndex);
                segments.Add(new RichSegment
                {
                    Kind = SegmentKind.Text,
                    Content = remainingText,
                    Color = colorStack.Peek()
                });
            }

            return segments;
        }

        private static List<string> SplitIntoWrapTokens(string text)
        {
            List<string> tokens = new List<string>();
            if (string.IsNullOrEmpty(text))
                return tokens;

            StringBuilder current = new StringBuilder();
            bool inWhitespace = char.IsWhiteSpace(text[0]);

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool isWs = char.IsWhiteSpace(c);

                // Giữ khoảng trắng đi liền phía trước hoặc tách theo ranh giới từ
                if (isWs != inWhitespace && isWs)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                    inWhitespace = true;
                }
                else if (!isWs && inWhitespace && current.Length > 0)
                {
                    // Gộp khoảng trắng dẫn đầu vào từ ngay sau nó nếu đang ở đầu dòng, hoặc tách riêng
                    tokens.Add(current.ToString());
                    current.Clear();
                    inWhitespace = false;
                }

                current.Append(c);
            }

            if (current.Length > 0)
                tokens.Add(current.ToString());

            return tokens;
        }

        private static float MeasureTextWidth(string text, float fontScale)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;

            try
            {
                if (FontManager.DefaultChain != null)
                {
                    float size = FontManager.DefaultChain.DefaultSize * fontScale;
                    return FontManager.DefaultChain.MeasureString(text, size, false, false).X;
                }

                BitmapFont bmpFont = LabelWidget.BitmapFont;
                if (bmpFont != null)
                {
                    return bmpFont.MeasureText(text, new Vector2(fontScale), Vector2.Zero).X;
                }
            }
            catch
            {
                // Fallback ước lượng nếu font chưa sẵn sàng
            }

            return text.Length * 9f * fontScale;
        }

        private static StackPanelWidget CreateHorizontalRow(ContainerWidget parent)
        {
            StackPanelWidget row = new StackPanelWidget
            {
                Direction = LayoutDirection.Horizontal,
                HorizontalAlignment = WidgetAlignment.Near,
                VerticalAlignment = WidgetAlignment.Center
            };
            parent.Children.Add(row);
            return row;
        }

        private static void ParseAndPushColor(string colorData, Stack<Color> colorStack)
        {
            string[] components = colorData.Split(',');

            if (components.Length == 3 || components.Length == 4)
            {
                byte r = 255;
                byte g = 255;
                byte b = 255;
                byte a = 255;

                bool valid =
                    byte.TryParse(components[0].Trim(), out r) &&
                    byte.TryParse(components[1].Trim(), out g) &&
                    byte.TryParse(components[2].Trim(), out b);

                if (components.Length == 4)
                {
                    valid &= byte.TryParse(components[3].Trim(), out a);
                }

                if (valid)
                {
                    colorStack.Push(new Color(r, g, b, a));
                    return;
                }
            }

            colorStack.Push(colorStack.Peek());
        }

        private static void CreateLabel(ContainerWidget parent, string text, Color color, float fontScale, bool wordWrap = false)
        {
            if (string.IsNullOrEmpty(text))
                return;

            LabelWidget label = new LabelWidget
            {
                Text = text,
                Color = color,
                FontScale = fontScale,
                VerticalAlignment = WidgetAlignment.Center,
                WordWrap = wordWrap
            };
            parent.Children.Add(label);
        }

        private static void CreateIcon(ContainerWidget parent, string iconPath, float fontScale)
        {
            Subtexture icon = ContentManager.Get<Subtexture>(iconPath, null, false);

            if (icon == null)
            {
                Log.Warning($"[{TypeName}/CreateIcon]: Texture not found at {iconPath}. Use fallback");
                icon = ContentManager.Get<Subtexture>("Textures/Gui/Unavailable");
            }

            float iconSize = fontScale * 28f;

            RectangleWidget iconWidget = new RectangleWidget
            {
                Subtexture = icon,
                Size = new Vector2(iconSize),
                FillColor = Color.White,
                OutlineColor = Color.Transparent,
                VerticalAlignment = WidgetAlignment.Center
            };
            parent.Children.Add(iconWidget);
        }
    }
}
