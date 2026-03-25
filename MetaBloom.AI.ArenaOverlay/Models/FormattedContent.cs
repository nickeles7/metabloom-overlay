using System;
using System.Collections.Generic;
using System.Windows.Media;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    /// <summary>
    /// Represents formatted text content that can be rendered in the UI.
    /// Contains a collection of text segments with their associated formatting.
    /// </summary>
    public class FormattedContent
    {
        /// <summary>
        /// The segments that make up this formatted content.
        /// </summary>
        public List<TextSegment> Segments { get; set; }

        /// <summary>
        /// The overall text type for contextual styling.
        /// </summary>
        public TextType Type { get; set; }

        /// <summary>
        /// The theme applied to this content.
        /// </summary>
        public TextTheme Theme { get; set; }

        /// <summary>
        /// Metadata for additional context (e.g., card data, scores).
        /// </summary>
        public Dictionary<string, object> Metadata { get; set; }

        /// <summary>
        /// Indicates if this content is still being streamed/updated.
        /// </summary>
        public bool IsStreaming { get; set; }

        /// <summary>
        /// Timestamp when the content was created or last updated.
        /// </summary>
        public DateTime Timestamp { get; set; }

        public FormattedContent()
        {
            Segments = new List<TextSegment>();
            Metadata = new Dictionary<string, object>();
            Timestamp = DateTime.Now;
            Type = TextType.Plain;
            Theme = TextTheme.Dark;
        }

        /// <summary>
        /// Creates a simple formatted content from plain text.
        /// </summary>
        public static FormattedContent FromPlainText(string text)
        {
            return new FormattedContent
            {
                Segments = new List<TextSegment>
                {
                    new TextSegment { Text = text, Format = TextFormat.Normal }
                }
            };
        }

        /// <summary>
        /// Gets the plain text representation of all segments.
        /// </summary>
        public string GetPlainText()
        {
            var result = new System.Text.StringBuilder();
            foreach (var segment in Segments)
            {
                result.Append(segment.Text);
            }
            return result.ToString();
        }

        /// <summary>
        /// Appends another FormattedContent to this one.
        /// </summary>
        public void Append(FormattedContent other)
        {
            if (other?.Segments != null)
            {
                Segments.AddRange(other.Segments);
            }
        }

        /// <summary>
        /// Clones this FormattedContent.
        /// </summary>
        public FormattedContent Clone()
        {
            return new FormattedContent
            {
                Segments = new List<TextSegment>(Segments),
                Type = Type,
                Theme = Theme,
                Metadata = new Dictionary<string, object>(Metadata),
                IsStreaming = IsStreaming,
                Timestamp = Timestamp
            };
        }
    }

    /// <summary>
    /// Represents a single segment of formatted text.
    /// </summary>
    public class TextSegment
    {
        /// <summary>
        /// The text content of this segment.
        /// </summary>
        public string Text { get; set; }

        /// <summary>
        /// The formatting applied to this segment.
        /// </summary>
        public TextFormat Format { get; set; }

        /// <summary>
        /// Optional foreground color override.
        /// </summary>
        public Color? ForegroundColor { get; set; }

        /// <summary>
        /// Optional background color override.
        /// </summary>
        public Color? BackgroundColor { get; set; }

        /// <summary>
        /// Font size override (null uses default).
        /// </summary>
        public double? FontSize { get; set; }

        /// <summary>
        /// Font weight override.
        /// </summary>
        public System.Windows.FontWeight? FontWeight { get; set; }

        /// <summary>
        /// Font style override.
        /// </summary>
        public System.Windows.FontStyle? FontStyle { get; set; }

        /// <summary>
        /// Additional properties for special segments (e.g., card data).
        /// </summary>
        public Dictionary<string, object> Properties { get; set; }

        /// <summary>
        /// Indicates if this segment represents a card name.
        /// </summary>
        public bool IsCardName { get; set; }

        /// <summary>
        /// Card rarity if this segment is a card name.
        /// </summary>
        public CardRarity? CardRarity { get; set; }

        /// <summary>
        /// Indicates if this segment should be highlighted.
        /// </summary>
        public bool IsHighlighted { get; set; }

        /// <summary>
        /// Link URL if this segment is a hyperlink.
        /// </summary>
        public string LinkUrl { get; set; }

        /// <summary>
        /// Tooltip text to display on hover.
        /// </summary>
        public string Tooltip { get; set; }

        public TextSegment()
        {
            Properties = new Dictionary<string, object>();
            Format = TextFormat.Normal;
        }

        /// <summary>
        /// Creates a simple text segment.
        /// </summary>
        public static TextSegment Create(string text, TextFormat format = TextFormat.Normal)
        {
            return new TextSegment { Text = text, Format = format };
        }
    }

    /// <summary>
    /// Text formatting options that can be combined.
    /// </summary>
    [Flags]
    public enum TextFormat
    {
        Normal = 0,
        Bold = 1,
        Italic = 2,
        Underline = 4,
        Strikethrough = 8,
        Code = 16,
        Header1 = 32,
        Header2 = 64,
        Header3 = 128,
        ListItem = 256,
        BlockQuote = 512,
        CodeBlock = 1024,
        Subscript = 2048,
        Superscript = 4096
    }

    /// <summary>
    /// Types of text content for contextual styling.
    /// </summary>
    public enum TextType
    {
        Plain,
        AiResponse,
        SystemMessage,
        CardName,
        PickHeader,
        Score,
        Error,
        Warning,
        Success,
        Debug,
        Tooltip,
        StatusBar
    }

    /// <summary>
    /// Represents theme-specific styling information.
    /// </summary>
    public class ThemeColors
    {
        public Color Background { get; set; }
        public Color Foreground { get; set; }
        public Color Accent { get; set; }
        public Color Secondary { get; set; }
        public Color Error { get; set; }
        public Color Warning { get; set; }
        public Color Success { get; set; }
        public Color Info { get; set; }
        
        public Dictionary<CardRarity, Color> CardRarityColors { get; set; }
        public Dictionary<RecommendationLevel, Color> RecommendationColors { get; set; }

        public ThemeColors()
        {
            CardRarityColors = new Dictionary<CardRarity, Color>();
            RecommendationColors = new Dictionary<RecommendationLevel, Color>();
        }
    }

    /// <summary>
    /// Container for streaming text state.
    /// </summary>
    public class StreamingState
    {
        /// <summary>
        /// Buffer for incomplete markdown elements.
        /// </summary>
        public string Buffer { get; set; }

        /// <summary>
        /// Current formatting context (e.g., inside bold, list).
        /// </summary>
        public TextFormat CurrentFormat { get; set; }

        /// <summary>
        /// Stack of nested formatting contexts.
        /// </summary>
        public Stack<TextFormat> FormatStack { get; set; }

        /// <summary>
        /// Last processed position in the stream.
        /// </summary>
        public int Position { get; set; }

        /// <summary>
        /// Indicates if we're currently inside a code block.
        /// </summary>
        public bool InCodeBlock { get; set; }

        /// <summary>
        /// Current list depth for nested lists.
        /// </summary>
        public int ListDepth { get; set; }

        public StreamingState()
        {
            Buffer = string.Empty;
            CurrentFormat = TextFormat.Normal;
            FormatStack = new Stack<TextFormat>();
            Position = 0;
            InCodeBlock = false;
            ListDepth = 0;
        }

        /// <summary>
        /// Resets the streaming state.
        /// </summary>
        public void Reset()
        {
            Buffer = string.Empty;
            CurrentFormat = TextFormat.Normal;
            FormatStack.Clear();
            Position = 0;
            InCodeBlock = false;
            ListDepth = 0;
        }
    }
}