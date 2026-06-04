using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace MCA.Assistant
{
    internal sealed class ChatMessageControl : UserControl
    {
        private readonly string roleText;
        private readonly string messageText;
        private readonly bool isUser;
        private readonly Font headerFont;
        private readonly Font bodyFont;
        private readonly Font codeFont;
        private readonly Color transcriptBackColor = Color.FromArgb(18, 18, 22);
        private readonly Color bubbleBackColor;
        private readonly Color bubbleForeColor;
        private readonly Color headerForeColor;
        private Rectangle bubbleBounds;
        private Size messageSize;

        public ChatMessageControl(string role, DateTime timestamp, string message, bool isUser, int availableWidth)
        {
            roleText = $"{role} • {timestamp:HH:mm:ss}";
            messageText = message ?? string.Empty;
            this.isUser = isUser;

            AutoSize = false;
            Margin = new Padding(4, 6, 4, 6);
            BackColor = transcriptBackColor;
            Dock = DockStyle.None;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);

            headerFont = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point);
            bodyFont = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
            codeFont = new Font("Consolas", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            bubbleBackColor = isUser ? Color.FromArgb(52, 110, 176) : Color.FromArgb(58, 58, 66);
            bubbleForeColor = isUser ? Color.WhiteSmoke : Color.FromArgb(238, 238, 240);
            headerForeColor = isUser ? Color.FromArgb(232, 246, 255) : Color.FromArgb(244, 244, 248);

            var contextMenu = BuildContextMenu();
            ContextMenuStrip = contextMenu;

            UpdateAvailableWidth(availableWidth);
        }

        public void UpdateAvailableWidth(int availableWidth)
        {
            var controlWidth = Math.Max(availableWidth, 360);
            var transcriptWidth = Math.Max(controlWidth - 24, 260);
            var maxBubbleWidth = Math.Min(transcriptWidth, 760);
            var contentWidth = Math.Max(180, maxBubbleWidth - 28);

            messageSize = MeasureMessageSize(messageText, bodyFont, contentWidth);
            var titleSize = TextRenderer.MeasureText(roleText, headerFont, new Size(contentWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            var bubbleWidth = Math.Max(260, Math.Min(maxBubbleWidth, Math.Max(titleSize.Width, messageSize.Width) + 28));

            var bubbleContentWidth = Math.Max(180, bubbleWidth - 28);
            messageSize = MeasureMessageSize(messageText, bodyFont, bubbleContentWidth);
            titleSize = TextRenderer.MeasureText(roleText, headerFont, new Size(bubbleContentWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

            var bubbleHeight = titleSize.Height + messageSize.Height + 34;
            Width = controlWidth;
            Height = bubbleHeight + 8;

            var left = isUser ? Math.Max(8, controlWidth - bubbleWidth - 8) : 8;
            bubbleBounds = new Rectangle(left, 0, bubbleWidth, bubbleHeight);

            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(transcriptBackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using var bubblePath = CreateRoundedPath(bubbleBounds, 12);
            using var fillBrush = new SolidBrush(bubbleBackColor);
            using var headerBrush = new SolidBrush(headerForeColor);
            using var bodyBrush = new SolidBrush(bubbleForeColor);

            e.Graphics.FillPath(fillBrush, bubblePath);

            var headerBounds = new Rectangle(bubbleBounds.Left + 14, bubbleBounds.Top + 12, bubbleBounds.Width - 28, 0);
            headerBounds.Height = TextRenderer.MeasureText(roleText, headerFont, new Size(headerBounds.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
            TextRenderer.DrawText(e.Graphics, roleText, headerFont, headerBounds, headerBrush.Color, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

            var bodyBounds = new Rectangle(bubbleBounds.Left + 14, headerBounds.Bottom + 8, bubbleBounds.Width - 28, 0);
            var bodyBlocks = MarkdownBlockParser.Parse(messageText);
            var bodyY = bodyBounds.Top;

            foreach (var block in bodyBlocks)
            {
                if (block.IsCode)
                {
                    bodyY = DrawCodeBlock(e.Graphics, block.Text, bodyBounds.Left, bodyY, bodyBounds.Width, bodyBrush.Color);
                    continue;
                }

                foreach (var paragraph in SplitParagraphs(block.Text))
                {
                    if (string.IsNullOrWhiteSpace(paragraph))
                    {
                        continue;
                    }

                    var size = TextRenderer.MeasureText(paragraph, bodyFont, new Size(bodyBounds.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(e.Graphics, paragraph, bodyFont, new Rectangle(bodyBounds.Left, bodyY, bodyBounds.Width, size.Height + 2), bodyBrush.Color, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    bodyY += size.Height + 8;
                }
            }

            using var borderPen = new Pen(isUser ? Color.FromArgb(120, 180, 240) : Color.FromArgb(92, 92, 104));
            e.Graphics.DrawPath(borderPen, bubblePath);
        }

        private int DrawCodeBlock(Graphics graphics, string text, int x, int y, int width, Color foreColor)
        {
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var lineHeight = TextRenderer.MeasureText("Ag", codeFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height + 2;

            foreach (var line in lines)
            {
                TextRenderer.DrawText(graphics, line, codeFont, new Rectangle(x, y, width, lineHeight), foreColor, TextFormatFlags.NoPadding);
                y += lineHeight;
            }

            return y + 6;
        }

        private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return path;
            }

            var diameter = radius * 2;
            var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));

            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Size MeasureMessageSize(string text, Font font, int width)
        {
            var blocks = MarkdownBlockParser.Parse(text);
            var totalHeight = 0;
            var maxWidth = 0;

            foreach (var block in blocks)
            {
                if (block.IsCode)
                {
                    var codeLines = block.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                    foreach (var line in codeLines)
                    {
                        var lineSize = TextRenderer.MeasureText(line, new Font("Consolas", 9.25F, FontStyle.Regular, GraphicsUnit.Point), new Size(width, int.MaxValue), TextFormatFlags.NoPadding);
                        maxWidth = Math.Max(maxWidth, lineSize.Width);
                        totalHeight += lineSize.Height + 2;
                    }

                    totalHeight += 6;
                    continue;
                }

                foreach (var paragraph in SplitParagraphs(block.Text))
                {
                    if (string.IsNullOrWhiteSpace(paragraph))
                    {
                        continue;
                    }

                    var paragraphSize = TextRenderer.MeasureText(paragraph, font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    maxWidth = Math.Max(maxWidth, paragraphSize.Width);
                    totalHeight += paragraphSize.Height + 8;
                }
            }

            if (totalHeight == 0)
            {
                var fallback = TextRenderer.MeasureText(string.Empty, font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                totalHeight = Math.Max(22, fallback.Height);
            }

            return new Size(maxWidth, totalHeight);
        }

        private ContextMenuStrip BuildContextMenu()
        {
            var menu = new ContextMenuStrip();
            var copyItem = new ToolStripMenuItem("Copy Message");
            copyItem.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText(messageText);
                }
                catch
                {
                }
            };

            menu.Items.Add(copyItem);
            return menu;
        }

        private static IEnumerable<string> SplitParagraphs(string text)
        {
            return text.Split(new[] { "\r\n\r\n", "\n\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.Trim())
                .Where(part => !string.IsNullOrWhiteSpace(part));
        }
    }

    internal sealed class MarkdownBlock
    {
        public MarkdownBlock(bool isCode, string text)
        {
            IsCode = isCode;
            Text = text;
        }

        public bool IsCode { get; }
        public string Text { get; }
    }

    internal static class MarkdownBlockParser
    {
        public static List<MarkdownBlock> Parse(string text)
        {
            var blocks = new List<MarkdownBlock>();
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var current = new List<string>();
            var inCode = false;

            foreach (var line in lines)
            {
                if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    if (current.Count > 0)
                    {
                        blocks.Add(new MarkdownBlock(inCode, string.Join("\n", current)));
                        current.Clear();
                    }

                    inCode = !inCode;
                    continue;
                }

                current.Add(line);
            }

            if (current.Count > 0)
            {
                blocks.Add(new MarkdownBlock(inCode, string.Join("\n", current)));
            }

            return blocks;
        }
    }
}