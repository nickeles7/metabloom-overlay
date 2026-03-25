using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.Services.TextFormatting;

namespace MetaBloom.AI.ArenaOverlay.Controls
{
    /// <summary>
    /// Universal formatted text view control for displaying styled text throughout the application.
    /// </summary>
    public partial class FormattedTextView : UserControl
    {
        private ITextFormatterService _formatterService;
        private FormattedContent _currentContent;
        private bool _useRichText;

        #region Dependency Properties

        public static readonly DependencyProperty SourceProperty =
            DependencyProperty.Register(nameof(Source), typeof(object), typeof(FormattedTextView),
                new PropertyMetadata(null, OnSourceChanged));

        public static readonly DependencyProperty TextTypeProperty =
            DependencyProperty.Register(nameof(TextType), typeof(TextType), typeof(FormattedTextView),
                new PropertyMetadata(TextType.Plain, OnTextTypeChanged));

        public static readonly DependencyProperty ThemeProperty =
            DependencyProperty.Register(nameof(Theme), typeof(TextTheme), typeof(FormattedTextView),
                new PropertyMetadata(TextTheme.Dark, OnThemeChanged));

        public static readonly DependencyProperty PlaceholderTextProperty =
            DependencyProperty.Register(nameof(PlaceholderTextContent), typeof(string), typeof(FormattedTextView),
                new PropertyMetadata("No content to display", OnPlaceholderTextChanged));

        public static readonly DependencyProperty IsStreamingProperty =
            DependencyProperty.Register(nameof(IsStreaming), typeof(bool), typeof(FormattedTextView),
                new PropertyMetadata(false, OnIsStreamingChanged));

        public static readonly DependencyProperty AutoScrollProperty =
            DependencyProperty.Register(nameof(AutoScroll), typeof(bool), typeof(FormattedTextView),
                new PropertyMetadata(true));

        /// <summary>
        /// Gets or sets the source content (string, FormattedContent, or object with ToString).
        /// </summary>
        public object Source
        {
            get => GetValue(SourceProperty);
            set => SetValue(SourceProperty, value);
        }

        /// <summary>
        /// Gets or sets the text type for contextual styling.
        /// </summary>
        public TextType TextType
        {
            get => (TextType)GetValue(TextTypeProperty);
            set => SetValue(TextTypeProperty, value);
        }

        /// <summary>
        /// Gets or sets the theme to apply.
        /// </summary>
        public TextTheme Theme
        {
            get => (TextTheme)GetValue(ThemeProperty);
            set => SetValue(ThemeProperty, value);
        }

        /// <summary>
        /// Gets or sets the placeholder text when no content is available.
        /// </summary>
        public string PlaceholderTextContent
        {
            get => (string)GetValue(PlaceholderTextProperty);
            set => SetValue(PlaceholderTextProperty, value);
        }

        /// <summary>
        /// Gets or sets whether content is currently streaming.
        /// </summary>
        public bool IsStreaming
        {
            get => (bool)GetValue(IsStreamingProperty);
            set => SetValue(IsStreamingProperty, value);
        }

        /// <summary>
        /// Gets or sets whether to auto-scroll to bottom on new content.
        /// </summary>
        public bool AutoScroll
        {
            get => (bool)GetValue(AutoScrollProperty);
            set => SetValue(AutoScrollProperty, value);
        }

        #endregion

        public FormattedTextView()
        {
            InitializeComponent();
            // Service will be injected via SetFormatterService method
            // _formatterService is initially null until set by parent
            PlaceholderText.Text = PlaceholderTextContent;
        }

        #region Property Changed Handlers

        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (FormattedTextView)d;
            control.UpdateContent();
        }

        private static void OnTextTypeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (FormattedTextView)d;
            control.UpdateContentType();
        }

        private static void OnThemeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (FormattedTextView)d;
            control.ApplyTheme();
        }

        private static void OnPlaceholderTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (FormattedTextView)d;
            control.PlaceholderText.Text = (string)e.NewValue;
        }

        private static void OnIsStreamingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (FormattedTextView)d;
            control.UpdateStreamingIndicator((bool)e.NewValue);
        }

        #endregion

        #region Content Rendering

        private void UpdateContent()
        {
            if (Source == null)
            {
                ShowPlaceholder();
                return;
            }

            FormattedContent content = null;

            switch (Source)
            {
                case FormattedContent fc:
                    content = fc;
                    break;
                
                case string text:
                    content = ProcessStringContent(text);
                    break;
                
                default:
                    content = FormattedContent.FromPlainText(Source.ToString());
                    break;
            }

            if (content != null)
            {
                _currentContent = content;
                RenderContent(content);
                HidePlaceholder();
            }
            else
            {
                ShowPlaceholder();
            }
        }

        private FormattedContent ProcessStringContent(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            // Return plain text if formatter service not yet injected
            if (_formatterService == null)
                return FormattedContent.FromPlainText(text);

            FormattedContent content;

            switch (TextType)
            {
                case TextType.AiResponse:
                    content = _formatterService.DetectAndFormatCards(text);
                    break;
                
                case TextType.SystemMessage:
                    content = _formatterService.FormatSystemMessage(text, SystemMessageType.Info);
                    break;
                
                case TextType.CardName:
                    content = _formatterService.FormatCardName(text, CardRarity.Common);
                    break;
                
                default:
                    content = _formatterService.FormatMarkdown(text);
                    break;
            }

            content.Type = TextType;
            return _formatterService.ApplyTheme(content, Theme);
        }

        private void RenderContent(FormattedContent content)
        {
            if (content == null || !content.Segments.Any())
            {
                ShowPlaceholder();
                return;
            }

            _useRichText = ShouldUseRichText(content);
            
            // Debug logging
            foreach (var segment in content.Segments.Take(3)) // Log first 3 segments
            {
            }

            if (_useRichText)
            {
                RenderToRichTextBox(content);
            }
            else
            {
                RenderToTextBlock(content);
            }

            if (AutoScroll)
            {
                ContentScrollViewer.ScrollToEnd();
            }

            StartFadeInAnimation();
        }

        private bool ShouldUseRichText(FormattedContent content)
        {
            return content.Segments.Any(s => 
                s.Format != TextFormat.Normal ||
                s.IsCardName ||
                s.ForegroundColor.HasValue ||
                s.BackgroundColor.HasValue ||
                !string.IsNullOrEmpty(s.LinkUrl) ||
                !string.IsNullOrEmpty(s.Tooltip));
        }

        private void RenderToTextBlock(FormattedContent content)
        {
            SimpleTextBlock.Visibility = Visibility.Visible;
            RichTextBox.Visibility = Visibility.Collapsed;
            
            SimpleTextBlock.Inlines.Clear();
            
            var theme = TextThemes.AllThemes[Theme];
            SimpleTextBlock.Foreground = theme.ForegroundBrush;
            SimpleTextBlock.FontSize = theme.FontSizes.Normal;
            SimpleTextBlock.FontFamily = theme.FontFamily;

            foreach (var segment in content.Segments)
            {
                var run = new Run(segment.Text);
                
                // Apply formatting based on TextFormat flags
                if ((segment.Format & TextFormat.Bold) != 0)
                {
                    run.FontWeight = FontWeights.Bold;
                }
                
                if ((segment.Format & TextFormat.Italic) != 0)
                {
                    run.FontStyle = FontStyles.Italic;
                }
                
                if ((segment.Format & TextFormat.Code) != 0)
                {
                    run.FontFamily = new FontFamily("Consolas, Courier New");
                    run.Background = new SolidColorBrush(Color.FromArgb(26, 0, 0, 0));
                }
                
                // Apply explicit overrides if present
                if (segment.ForegroundColor.HasValue)
                {
                    run.Foreground = new SolidColorBrush(segment.ForegroundColor.Value);
                }
                
                if (segment.FontSize.HasValue)
                {
                    run.FontSize = segment.FontSize.Value;
                }
                
                if (segment.FontWeight.HasValue)
                {
                    run.FontWeight = segment.FontWeight.Value;
                }
                
                if (segment.FontStyle.HasValue)
                {
                    run.FontStyle = segment.FontStyle.Value;
                }
                
                SimpleTextBlock.Inlines.Add(run);
            }
        }

        private void RenderToRichTextBox(FormattedContent content)
        {
            SimpleTextBlock.Visibility = Visibility.Collapsed;
            RichTextBox.Visibility = Visibility.Visible;
            
            RichTextBox.Document.Blocks.Clear();
            
            var theme = TextThemes.AllThemes[Theme];
            RichTextBox.Foreground = theme.ForegroundBrush;
            RichTextBox.FontSize = theme.FontSizes.Normal;
            RichTextBox.FontFamily = theme.FontFamily;
            
            // Log which font is being used for Claude's responses

            var paragraph = new Paragraph();
            
            foreach (var segment in content.Segments)
            {
                // Check if segment contains newlines
                if (segment.Text.Contains("\n"))
                {
                    var lines = segment.Text.Split(new[] { "\n" }, StringSplitOptions.None);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (i > 0)
                        {
                            // Add current paragraph and create new one
                            if (paragraph.Inlines.Any())
                            {
                                RichTextBox.Document.Blocks.Add(paragraph);
                            }
                            paragraph = new Paragraph();
                            
                            // Check if this is an empty line (for spacing between card name and reasoning)
                            if (string.IsNullOrEmpty(lines[i]) || string.IsNullOrWhiteSpace(lines[i]))
                            {
                                // Smaller spacing for empty lines
                                paragraph.Margin = new Thickness(0, 2, 0, 2);
                                paragraph.LineHeight = 5;
                            }
                            else
                            {
                                // Normal spacing for content lines
                                paragraph.Margin = new Thickness(0, 5, 0, 5);
                            }
                        }
                        
                        if (!string.IsNullOrEmpty(lines[i]))
                        {
                            var lineSeg = new TextSegment { Text = lines[i], Format = segment.Format };
                            var run = CreateRunFromSegment(lineSeg, theme);
                            paragraph.Inlines.Add(run);
                        }
                    }
                }
                else
                {
                    var run = CreateRunFromSegment(segment, theme);
                    
                    if ((segment.Format & TextFormat.ListItem) != 0)
                    {
                        if (paragraph.Inlines.Any())
                        {
                            RichTextBox.Document.Blocks.Add(paragraph);
                            paragraph = new Paragraph();
                        }
                        paragraph.Margin = new Thickness(20, 5, 0, 5);
                        paragraph.Inlines.Add(new Run("• "));
                    }
                    
                    if ((segment.Format & (TextFormat.Header1 | TextFormat.Header2 | TextFormat.Header3)) != 0)
                    {
                        if (paragraph.Inlines.Any())
                        {
                            RichTextBox.Document.Blocks.Add(paragraph);
                            paragraph = new Paragraph();
                        }
                        paragraph.Margin = new Thickness(0, 10, 0, 10);
                    }
                    
                    // Check if segment has glow effect to apply
                    if (segment.Properties != null && segment.Properties.ContainsKey("DropShadowEffect"))
                    {
                        // Wrap run in UI element to apply effect
                        var border = new Border
                        {
                            Child = new TextBlock(run),
                            Effect = segment.Properties["DropShadowEffect"] as Effect
                        };
                        paragraph.Inlines.Add(new InlineUIContainer(border));
                    }
                    else
                    {
                        paragraph.Inlines.Add(run);
                    }
                }
            }
            
            if (paragraph.Inlines.Any())
            {
                RichTextBox.Document.Blocks.Add(paragraph);
            }
        }

        private Run CreateRunFromSegment(TextSegment segment, ThemeDefinition theme)
        {
            var run = new Run(segment.Text);
            
            if ((segment.Format & TextFormat.Bold) != 0)
            {
                run.FontWeight = FontWeights.Bold;
            }
            
            if ((segment.Format & TextFormat.Italic) != 0)
            {
                run.FontStyle = FontStyles.Italic;
            }
            
            if ((segment.Format & TextFormat.Underline) != 0)
            {
                run.TextDecorations = TextDecorations.Underline;
            }
            
            if ((segment.Format & TextFormat.Strikethrough) != 0)
            {
                run.TextDecorations = TextDecorations.Strikethrough;
            }
            
            if ((segment.Format & TextFormat.Code) != 0)
            {
                run.FontFamily = new FontFamily("Consolas, Courier New");
                run.Background = new SolidColorBrush(Color.FromArgb(26, 0, 0, 0));
            }
            
            // Apply glow effect for cards
            if (segment.IsCardName && segment.CardRarity.HasValue)
            {
                run.Foreground = theme.GetCardRarityBrush(segment.CardRarity.Value);
                run.FontWeight = FontWeights.Bold;
                run.Cursor = System.Windows.Input.Cursors.Hand;
                
                // Add glow effect if specified in properties
                if (segment.Properties != null && 
                    segment.Properties.ContainsKey("GlowEffect") && 
                    (bool)segment.Properties["GlowEffect"])
                {
                    var rarityBrush = theme.GetCardRarityBrush(segment.CardRarity.Value) as SolidColorBrush;
                    var glowColor = segment.ForegroundColor ?? (rarityBrush?.Color ?? Colors.White);
                    if (segment.Properties.ContainsKey("GlowColor") && segment.Properties["GlowColor"] is Color color)
                    {
                        glowColor = color;
                    }
                    
                    // Create a subtle glow effect
                    var dropShadow = new DropShadowEffect
                    {
                        Color = glowColor,
                        Direction = 0,
                        ShadowDepth = 0,
                        BlurRadius = 8,
                        Opacity = 0.8
                    };
                    
                    // Note: Can't apply effects directly to Run, need to wrap in UI element
                    // Store effect in properties for parent to apply
                    segment.Properties["DropShadowEffect"] = dropShadow;
                }
                
                if (!string.IsNullOrEmpty(segment.Tooltip))
                {
                    run.ToolTip = CreateEnhancedTooltip(segment);
                }
            }
            else if (segment.ForegroundColor.HasValue)
            {
                run.Foreground = new SolidColorBrush(segment.ForegroundColor.Value);
            }
            
            if (segment.BackgroundColor.HasValue)
            {
                run.Background = new SolidColorBrush(segment.BackgroundColor.Value);
            }
            
            var fontSize = theme.FontSizes.GetSizeForFormat(segment.Format);
            if (segment.FontSize.HasValue)
            {
                fontSize = segment.FontSize.Value;
            }
            run.FontSize = fontSize;
            
            if (segment.FontWeight.HasValue)
            {
                run.FontWeight = segment.FontWeight.Value;
            }
            
            if (segment.FontStyle.HasValue)
            {
                run.FontStyle = segment.FontStyle.Value;
            }
            
            // Add hover effect handlers for interactive elements
            if (segment.IsCardName || (segment.Properties != null && segment.Properties.ContainsKey("Interactive")))
            {
                run.MouseEnter += (s, e) => OnInteractiveHover(run, segment, true);
                run.MouseLeave += (s, e) => OnInteractiveHover(run, segment, false);
            }
            
            return run;
        }

        private object CreateEnhancedTooltip(TextSegment segment)
        {
            var tooltipPanel = new StackPanel
            {
                Background = new SolidColorBrush(Color.FromArgb(230, 18, 18, 18)),
                Margin = new Thickness(5)
            };
            
            // Card name header
            var headerText = new TextBlock
            {
                Text = segment.Text,
                FontWeight = FontWeights.Bold,
                FontSize = 14,
                Foreground = new SolidColorBrush(segment.ForegroundColor ?? Colors.White),
                Margin = new Thickness(0, 0, 0, 5)
            };
            tooltipPanel.Children.Add(headerText);
            
            // Rarity info
            if (segment.CardRarity.HasValue)
            {
                var rarityText = new TextBlock
                {
                    Text = $"{segment.CardRarity} Card",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromArgb(200, 170, 170, 170)),
                    FontStyle = FontStyles.Italic
                };
                tooltipPanel.Children.Add(rarityText);
            }
            
            // Additional metadata if available
            if (segment.Properties != null && segment.Properties.ContainsKey("Score"))
            {
                var scoreText = new TextBlock
                {
                    Text = $"Score: {segment.Properties["Score"]}",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Colors.Gold),
                    Margin = new Thickness(0, 5, 0, 0)
                };
                tooltipPanel.Children.Add(scoreText);
            }
            
            return tooltipPanel;
        }

        private void OnInteractiveHover(Run run, TextSegment segment, bool isHovering)
        {
            if (isHovering)
            {
                // Scale up slightly on hover
                var originalSize = run.FontSize;
                run.FontSize = originalSize * 1.05;
                
                // Brighten the color
                if (run.Foreground is SolidColorBrush brush)
                {
                    var color = brush.Color;
                    var brighterColor = Color.FromArgb(
                        color.A,
                        (byte)Math.Min(255, color.R + 20),
                        (byte)Math.Min(255, color.G + 20),
                        (byte)Math.Min(255, color.B + 20)
                    );
                    run.Foreground = new SolidColorBrush(brighterColor);
                }
            }
            else
            {
                // Restore original size
                if (segment.FontSize.HasValue)
                {
                    run.FontSize = segment.FontSize.Value;
                }
                else
                {
                    var theme = TextThemes.AllThemes[Theme];
                    run.FontSize = theme.FontSizes.GetSizeForFormat(segment.Format);
                }
                
                // Restore original color
                if (segment.ForegroundColor.HasValue)
                {
                    run.Foreground = new SolidColorBrush(segment.ForegroundColor.Value);
                }
                else if (segment.IsCardName && segment.CardRarity.HasValue)
                {
                    var theme = TextThemes.AllThemes[Theme];
                    run.Foreground = theme.GetCardRarityBrush(segment.CardRarity.Value);
                }
            }
        }

        #endregion

        #region Helper Methods

        private void UpdateContentType()
        {
            if (_currentContent != null)
            {
                _currentContent.Type = TextType;
                UpdateContent();
            }
        }

        private void ApplyTheme()
        {
            if (_formatterService != null)
            {
                _formatterService.CurrentTheme = Theme;
                
                if (_currentContent != null)
                {
                    _currentContent = _formatterService.ApplyTheme(_currentContent, Theme);
                    RenderContent(_currentContent);
                }
            }
        }

        private void ShowPlaceholder()
        {
            PlaceholderText.Visibility = Visibility.Visible;
            SimpleTextBlock.Visibility = Visibility.Collapsed;
            RichTextBox.Visibility = Visibility.Collapsed;
            StreamingIndicator.Visibility = Visibility.Collapsed;
        }

        private void HidePlaceholder()
        {
            PlaceholderText.Visibility = Visibility.Collapsed;
        }

        private void UpdateStreamingIndicator(bool isStreaming)
        {
            StreamingIndicator.Visibility = isStreaming ? Visibility.Visible : Visibility.Collapsed;
            
            if (_currentContent != null)
            {
                _currentContent.IsStreaming = isStreaming;
            }
        }

        private void StartFadeInAnimation()
        {
            var storyboard = (Storyboard)Resources["FadeInAnimation"];
            if (_useRichText)
            {
                storyboard.Begin(RichTextBox);
            }
            else
            {
                storyboard.Begin(SimpleTextBlock);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Appends streaming content to the existing content.
        /// </summary>
        public void AppendStreamingContent(string chunk)
        {
            if (_formatterService == null)
                return; // Can't process streaming without formatter
                
            if (_currentContent == null)
            {
                _currentContent = new FormattedContent
                {
                    Type = TextType,
                    Theme = Theme,
                    IsStreaming = true
                };
            }

            _currentContent = _formatterService.FormatStreamingChunk(chunk, _currentContent);
            RenderContent(_currentContent);
        }

        /// <summary>
        /// Clears all content.
        /// </summary>
        public void Clear()
        {
            _currentContent = null;
            SimpleTextBlock.Inlines.Clear();
            RichTextBox.Document.Blocks.Clear();
            ShowPlaceholder();
            if (_formatterService != null)
            {
                _formatterService.ClearStreamingState();
            }
        }

        /// <summary>
        /// Sets the formatter service (for dependency injection).
        /// </summary>
        public void SetFormatterService(ITextFormatterService service)
        {
            if (service == null)
                throw new ArgumentNullException(nameof(service), "Formatter service is required");
                
            _formatterService = service;
            UpdateContent();
        }

        #endregion
    }
}