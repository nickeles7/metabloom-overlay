using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Services.TextFormatting
{
    /// <summary>
    /// Implementation of the universal text formatting service.
    /// Handles markdown parsing, card detection, theming, and streaming updates.
    /// </summary>
    public class TextFormatterService : ITextFormatterService
    {
        private readonly Dictionary<string, CardRarity> _cardDatabase;
        private StreamingState _streamingState;
        private TextTheme _currentTheme;
        private readonly Dictionary<TextTheme, ThemeColors> _themes;
        private readonly Dictionary<string, Color> _keywordColors;
        private readonly Dictionary<string, Color> _indicatorColors;

        public TextTheme CurrentTheme
        {
            get => _currentTheme;
            set
            {
                if (_currentTheme != value)
                {
                    _currentTheme = value;
                    ThemeChanged?.Invoke(this, value);
                }
            }
        }

        public event EventHandler<TextTheme> ThemeChanged;

        public TextFormatterService()
        {
            _cardDatabase = new Dictionary<string, CardRarity>();
            _streamingState = new StreamingState();
            _currentTheme = TextTheme.Dark;
            _themes = InitializeThemes();
            _keywordColors = InitializeKeywordColors();
            _indicatorColors = InitializeIndicatorColors();
            InitializeCardDatabase();
        }

        public FormattedContent FormatMarkdown(string text)
        {
            if (string.IsNullOrEmpty(text))
                return FormattedContent.FromPlainText(string.Empty);

            var content = new FormattedContent
            {
                Type = TextType.Plain,
                Theme = CurrentTheme
            };

            var segments = ParseMarkdown(text);
            content.Segments = segments;

            return content;
        }

        public FormattedContent FormatCardName(string cardName, CardRarity rarity)
        {
            var content = new FormattedContent
            {
                Type = TextType.CardName,
                Theme = CurrentTheme
            };

            var segment = new TextSegment
            {
                Text = cardName,
                Format = TextFormat.Bold,
                IsCardName = true,
                CardRarity = rarity,
                ForegroundColor = GetCardRarityColor(rarity),
                Tooltip = $"{rarity} Card"
            };

            content.Segments.Add(segment);
            return content;
        }

        public FormattedContent FormatSystemMessage(string message, SystemMessageType type)
        {
            var content = new FormattedContent
            {
                Type = TextType.SystemMessage,
                Theme = CurrentTheme
            };

            var color = GetSystemMessageColor(type);
            var segment = new TextSegment
            {
                Text = message,
                Format = TextFormat.Normal,
                ForegroundColor = color,
                FontWeight = System.Windows.FontWeights.Medium
            };

            content.Segments.Add(segment);
            return content;
        }

        public FormattedContent FormatPickInfo(int pickNumber, string heroClass, string phase)
        {
            var content = new FormattedContent
            {
                Type = TextType.PickHeader,
                Theme = CurrentTheme
            };

            var phaseDisplay = phase?.Replace("_", " ").ToUpper() ?? "UNKNOWN";
            var text = $"Pick #{pickNumber} - {heroClass} - {phaseDisplay}";

            var segment = new TextSegment
            {
                Text = text,
                Format = TextFormat.Header2 | TextFormat.Bold,
                ForegroundColor = Colors.Gold,
                FontSize = 16
            };

            content.Segments.Add(segment);
            return content;
        }

        public FormattedContent FormatStreamingChunk(string chunk, FormattedContent existingContent = null)
        {
            if (existingContent == null)
            {
                existingContent = new FormattedContent
                {
                    Type = TextType.AiResponse,
                    Theme = CurrentTheme,
                    IsStreaming = true
                };
            }

            if (string.IsNullOrEmpty(chunk))
                return existingContent;

            _streamingState.Buffer += chunk;
            
            var processedSegments = ProcessStreamingBuffer();
            existingContent.Segments.AddRange(processedSegments);

            return existingContent;
        }

        public FormattedContent ApplyTheme(FormattedContent content, TextTheme theme)
        {
            if (content == null)
                return null;

            var themed = content.Clone();
            themed.Theme = theme;

            var themeColors = _themes[theme];
            
            foreach (var segment in themed.Segments)
            {
                if (!segment.ForegroundColor.HasValue)
                {
                    segment.ForegroundColor = themeColors.Foreground;
                }
                
                if (segment.IsCardName && segment.CardRarity.HasValue)
                {
                    segment.ForegroundColor = themeColors.CardRarityColors[segment.CardRarity.Value];
                }
            }

            return themed;
        }

        public FormattedContent DetectAndFormatCards(string text, List<object> enhancedCards = null)
        {
            if (string.IsNullOrEmpty(text))
                return FormattedContent.FromPlainText(string.Empty);

            var content = new FormattedContent
            {
                Type = TextType.AiResponse,
                Theme = CurrentTheme
            };
            
            // Build temporary card database from enhanced cards if provided
            var cardDatabase = new Dictionary<string, CardRarity>(_cardDatabase);
            if (enhancedCards != null)
            {
                foreach (dynamic card in enhancedCards)
                {
                    try
                    {
                        string name = card.name?.ToString() ?? "";
                        string rarity = card.rarity?.ToString() ?? "common";
                        
                        if (!string.IsNullOrEmpty(name))
                        {
                            var cardRarity = ParseCardRarity(rarity);
                            cardDatabase[name.ToLower()] = cardRarity;
                        }
                    }
                    catch
                    {
                        // Skip malformed cards
                    }
                }
            }

            // Process Lambda formatting markers first
            text = ProcessFormattingMarkers(text, content);

            // Auto-enhance text with formatting if no markdown is present
            // This makes key phrases stand out even in plain text responses
            text = AutoEnhanceText(text);

            // First, parse markdown to get formatted segments
            var segments = ParseMarkdown(text);
            
            
            // If no segments were created, add the text as plain
            if (segments.Count == 0)
            {
                segments.Add(TextSegment.Create(text, TextFormat.Normal));
            }
            
            // Then enhance segments with card detection
            foreach (var segment in segments)
            {
                // Skip if already marked as a card or has special formatting
                if (segment.IsCardName || segment.Format == TextFormat.Code)
                {
                    content.Segments.Add(segment);
                    continue;
                }
                
                // Skip empty segments
                if (string.IsNullOrEmpty(segment.Text))
                {
                    continue;
                }
                
                // Check if this segment contains potential card names
                var cardPattern = @"\b([A-Z][a-z]+(?:\s+[A-Z]?[a-z]+)*)\b";
                var matches = Regex.Matches(segment.Text, cardPattern);
                
                // Apply visual indicator colors
                var processedSegment = ApplyIndicatorColors(segment);
                
                // Check for keyword enhancements from metadata
                var enhancedSegment = EnhanceSegmentWithMetadata(processedSegment, content);
                
                if (matches.Count == 0)
                {
                    // No cards found, add the enhanced segment
                    content.Segments.Add(enhancedSegment);
                    continue;
                }
                
                // Split segment by card names
                int lastIndex = 0;
                bool anySegmentAdded = false;
                
                foreach (Match match in matches)
                {
                    // Add text before card name
                    if (match.Index > lastIndex)
                    {
                        var beforeText = segment.Text.Substring(lastIndex, match.Index - lastIndex);
                        if (!string.IsNullOrEmpty(beforeText))
                        {
                            content.Segments.Add(new TextSegment
                            {
                                Text = beforeText,
                                Format = segment.Format,
                                ForegroundColor = segment.ForegroundColor,
                                FontWeight = segment.FontWeight,
                                FontStyle = segment.FontStyle
                            });
                            anySegmentAdded = true;
                        }
                    }
                    
                    var cardName = match.Value;
                    if (cardDatabase.TryGetValue(cardName.ToLower(), out var rarity))
                    {
                        // Found a card - enhance it
                        content.Segments.Add(new TextSegment
                        {
                            Text = cardName,
                            Format = segment.Format | TextFormat.Bold, // Preserve original format and add bold
                            IsCardName = true,
                            CardRarity = rarity,
                            ForegroundColor = GetCardRarityColor(rarity),
                            Tooltip = $"{rarity} Card"
                        });
                    }
                    else
                    {
                        // Not a card, keep original formatting
                        content.Segments.Add(new TextSegment
                        {
                            Text = cardName,
                            Format = segment.Format,
                            ForegroundColor = segment.ForegroundColor,
                            FontWeight = segment.FontWeight,
                            FontStyle = segment.FontStyle
                        });
                    }
                    anySegmentAdded = true;
                    
                    lastIndex = match.Index + match.Length;
                }
                
                // Add remaining text after last card
                if (lastIndex < segment.Text.Length)
                {
                    var remainingText = segment.Text.Substring(lastIndex);
                    if (!string.IsNullOrEmpty(remainingText))
                    {
                        content.Segments.Add(new TextSegment
                        {
                            Text = remainingText,
                            Format = segment.Format,
                            ForegroundColor = segment.ForegroundColor,
                            FontWeight = segment.FontWeight,
                            FontStyle = segment.FontStyle
                        });
                        anySegmentAdded = true;
                    }
                }
                
                // CRITICAL FIX: If nothing was added from this segment at all, add the whole segment
                // This should never happen if our regex matched, but it's a safety check
                if (!anySegmentAdded)
                {
                    content.Segments.Add(segment);
                }
            }
            
            // Debug log final result

            return content;
        }

        public FormattedContent Combine(params FormattedContent[] contents)
        {
            var combined = new FormattedContent
            {
                Theme = CurrentTheme
            };

            foreach (var content in contents.Where(c => c != null))
            {
                combined.Segments.AddRange(content.Segments);
                
                if (combined.Type == TextType.Plain && content.Type != TextType.Plain)
                {
                    combined.Type = content.Type;
                }
            }

            return combined;
        }

        public FormattedContent FormatScore(string cardName, double score, RecommendationLevel? recommendation = null)
        {
            var content = new FormattedContent
            {
                Type = TextType.Score,
                Theme = CurrentTheme
            };

            content.Segments.Add(new TextSegment
            {
                Text = cardName,
                Format = TextFormat.Bold,
                FontWeight = System.Windows.FontWeights.SemiBold
            });

            content.Segments.Add(TextSegment.Create(": "));

            var scoreColor = GetScoreColor(score);
            content.Segments.Add(new TextSegment
            {
                Text = score.ToString("F1"),
                Format = TextFormat.Bold,
                ForegroundColor = scoreColor,
                FontSize = 14
            });

            if (recommendation.HasValue)
            {
                content.Segments.Add(TextSegment.Create(" - "));
                content.Segments.Add(new TextSegment
                {
                    Text = recommendation.Value.ToString(),
                    ForegroundColor = GetRecommendationColor(recommendation.Value),
                    FontStyle = System.Windows.FontStyles.Italic
                });
            }

            return content;
        }

        public void ClearStreamingState()
        {
            _streamingState.Reset();
        }

        private List<TextSegment> ParseMarkdown(string text)
        {
            var segments = new List<TextSegment>();
            
            if (string.IsNullOrEmpty(text))
                return segments;

            // Simple linear parsing - find the first matching pattern, process it, then continue
            var currentPos = 0;
            
            while (currentPos < text.Length)
            {
                var bestMatch = (Match: (Match)null, Format: TextFormat.Normal, Priority: int.MaxValue);
                
                // Define patterns with priority (lower number = higher priority)
                var patterns = new[]
                {
                    (@"\*\*(.+?)\*\*", TextFormat.Bold, 1),      // **bold**
                    (@"\*(.+?)\*", TextFormat.Italic, 2),        // *italic*  
                    (@"`(.+?)`", TextFormat.Code, 3),            // `code`
                };
                
                // Find the earliest match among all patterns
                foreach (var (pattern, format, priority) in patterns)
                {
                    var regex = new Regex(pattern);
                    var match = regex.Match(text, currentPos);
                    
                    if (match.Success && match.Index < (bestMatch.Match?.Index ?? int.MaxValue))
                    {
                        bestMatch = (match, format, priority);
                    }
                }
                
                if (bestMatch.Match != null)
                {
                    // Add any plain text before the match
                    if (bestMatch.Match.Index > currentPos)
                    {
                        var plainText = text.Substring(currentPos, bestMatch.Match.Index - currentPos);
                        segments.Add(TextSegment.Create(plainText, TextFormat.Normal));
                    }
                    
                    // Add the formatted text
                    var formattedText = bestMatch.Match.Groups[1].Value;
                    segments.Add(TextSegment.Create(formattedText, bestMatch.Format));
                    
                    // Log for debugging
                    
                    // Move position past this match
                    currentPos = bestMatch.Match.Index + bestMatch.Match.Length;
                }
                else
                {
                    // No more matches, add the rest as plain text
                    var remainingText = text.Substring(currentPos);
                    segments.Add(TextSegment.Create(remainingText, TextFormat.Normal));
                    break;
                }
            }

            // Log total segments for debugging

            return segments.Any() ? segments : new List<TextSegment> { TextSegment.Create(text, TextFormat.Normal) };
        }

        private bool IsRangeProcessed(int start, int length, List<(int start, int end)> processedRanges)
        {
            var end = start + length;
            return processedRanges.Any(r => (start >= r.start && start < r.end) || (end > r.start && end <= r.end));
        }

        private List<TextSegment> ProcessStreamingBuffer()
        {
            var segments = new List<TextSegment>();
            
            // For streaming, we want to show text immediately rather than waiting for complete patterns
            // Just output all buffer content as plain text for now
            // We'll do proper markdown parsing when the stream is complete
            if (!string.IsNullOrEmpty(_streamingState.Buffer))
            {
                segments.Add(TextSegment.Create(_streamingState.Buffer, TextFormat.Normal));
                _streamingState.Buffer = string.Empty;
            }

            return segments;
        }

        private Color GetCardRarityColor(CardRarity rarity)
        {
            var colors = _themes[CurrentTheme].CardRarityColors;
            return colors.ContainsKey(rarity) ? colors[rarity] : Colors.White;
        }

        private Color GetSystemMessageColor(SystemMessageType type)
        {
            var theme = _themes[CurrentTheme];
            return type switch
            {
                SystemMessageType.Error => theme.Error,
                SystemMessageType.Warning => theme.Warning,
                SystemMessageType.Success => theme.Success,
                SystemMessageType.Info => theme.Info,
                _ => theme.Foreground
            };
        }

        private Color GetScoreColor(double score)
        {
            if (score >= 80) return Colors.Gold;
            if (score >= 60) return Colors.LightGreen;
            if (score >= 40) return Colors.Yellow;
            if (score >= 20) return Colors.Orange;
            return Colors.OrangeRed;
        }

        private Color GetRecommendationColor(RecommendationLevel level)
        {
            var colors = _themes[CurrentTheme].RecommendationColors;
            return colors.ContainsKey(level) ? colors[level] : Colors.Gray;
        }

        private Dictionary<TextTheme, ThemeColors> InitializeThemes()
        {
            var themes = new Dictionary<TextTheme, ThemeColors>();

            themes[TextTheme.Dark] = new ThemeColors
            {
                Background = Color.FromRgb(18, 18, 18),
                Foreground = Color.FromRgb(255, 255, 255),
                Accent = Color.FromRgb(255, 215, 0),
                Secondary = Color.FromRgb(170, 170, 170),
                Error = Color.FromRgb(255, 69, 69),
                Warning = Color.FromRgb(255, 165, 0),
                Success = Color.FromRgb(50, 205, 50),
                Info = Color.FromRgb(100, 149, 237),
                CardRarityColors = new Dictionary<CardRarity, Color>
                {
                    [CardRarity.Legendary] = Color.FromRgb(255, 128, 0),
                    [CardRarity.Epic] = Color.FromRgb(163, 53, 238),
                    [CardRarity.Rare] = Color.FromRgb(0, 112, 221),
                    [CardRarity.Common] = Color.FromRgb(255, 255, 255),
                    [CardRarity.Free] = Color.FromRgb(150, 150, 150)
                },
                RecommendationColors = new Dictionary<RecommendationLevel, Color>
                {
                    [RecommendationLevel.Strong] = Color.FromRgb(50, 205, 50),
                    [RecommendationLevel.Good] = Color.FromRgb(144, 238, 144),
                    [RecommendationLevel.Average] = Color.FromRgb(255, 215, 0),
                    [RecommendationLevel.Weak] = Color.FromRgb(255, 140, 0),
                    [RecommendationLevel.Avoid] = Color.FromRgb(255, 69, 69)
                }
            };

            themes[TextTheme.Light] = new ThemeColors
            {
                Background = Color.FromRgb(245, 245, 245),
                Foreground = Color.FromRgb(33, 33, 33),
                Accent = Color.FromRgb(218, 165, 32),
                Secondary = Color.FromRgb(100, 100, 100),
                Error = Color.FromRgb(220, 20, 60),
                Warning = Color.FromRgb(255, 140, 0),
                Success = Color.FromRgb(34, 139, 34),
                Info = Color.FromRgb(70, 130, 180),
                CardRarityColors = themes[TextTheme.Dark].CardRarityColors,
                RecommendationColors = themes[TextTheme.Dark].RecommendationColors
            };

            themes[TextTheme.Compact] = themes[TextTheme.Dark];
            themes[TextTheme.HighContrast] = new ThemeColors
            {
                Background = Color.FromRgb(0, 0, 0),
                Foreground = Color.FromRgb(255, 255, 255),
                Accent = Color.FromRgb(255, 255, 0),
                Secondary = Color.FromRgb(200, 200, 200),
                Error = Color.FromRgb(255, 0, 0),
                Warning = Color.FromRgb(255, 165, 0),
                Success = Color.FromRgb(0, 255, 0),
                Info = Color.FromRgb(0, 191, 255),
                CardRarityColors = themes[TextTheme.Dark].CardRarityColors,
                RecommendationColors = themes[TextTheme.Dark].RecommendationColors
            };

            return themes;
        }

        private void InitializeCardDatabase()
        {
            // Basic fallback cards - most will come from enhanced card data
            _cardDatabase["fireball"] = CardRarity.Common;
            _cardDatabase["flamestrike"] = CardRarity.Common;
            _cardDatabase["pyroblast"] = CardRarity.Epic;
            _cardDatabase["alexstrasza"] = CardRarity.Legendary;
            _cardDatabase["ragnaros"] = CardRarity.Legendary;
            _cardDatabase["bloodmage thalnos"] = CardRarity.Legendary;
        }
        
        private CardRarity ParseCardRarity(string rarity)
        {
            if (string.IsNullOrEmpty(rarity))
                return CardRarity.Common;
                
            switch (rarity.ToLower())
            {
                case "legendary":
                    return CardRarity.Legendary;
                case "epic":
                    return CardRarity.Epic;
                case "rare":
                    return CardRarity.Rare;
                case "common":
                default:
                    return CardRarity.Common;
            }
        }

        private Dictionary<string, Color> InitializeKeywordColors()
        {
            return new Dictionary<string, Color>
            {
                ["essential"] = Color.FromRgb(255, 215, 0),    // Gold
                ["critical"] = Color.FromRgb(255, 128, 0),     // Orange
                ["strong"] = Color.FromRgb(50, 205, 50),       // Green
                ["recommended"] = Color.FromRgb(100, 149, 237), // CornflowerBlue
                ["avoid"] = Color.FromRgb(255, 69, 69),        // Red
                ["weak"] = Color.FromRgb(255, 140, 0),         // DarkOrange
                ["priority"] = Color.FromRgb(255, 215, 0),     // Gold
                ["best pick"] = Color.FromRgb(255, 215, 0),    // Gold
                ["top tier"] = Color.FromRgb(163, 53, 238),    // Epic purple
            };
        }

        private Dictionary<string, Color> InitializeIndicatorColors()
        {
            return new Dictionary<string, Color>
            {
                ["✅"] = Color.FromRgb(76, 175, 80),   // Green checkmark
                ["✓"] = Color.FromRgb(76, 175, 80),   // Green check
                ["❌"] = Color.FromRgb(244, 67, 54),   // Red X
                ["✗"] = Color.FromRgb(244, 67, 54),   // Red cross
                ["⚠️"] = Color.FromRgb(255, 167, 38), // Amber warning
                ["→"] = Color.FromRgb(74, 158, 255),  // Blue arrow
                ["━"] = Color.FromRgb(96, 96, 96),    // Gray separator
            };
        }

        private string ProcessFormattingMarkers(string text, FormattedContent content)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("{{"))
                return text;

            // Store processed markers metadata for enhanced styling
            var processedText = text;
            
            // Process {{CARD:name:rarity}} markers
            // Pattern matches {{CARD:Lord Jaraxxus:common}} format
            // Use non-greedy matching to avoid capturing nested markers
            var cardPattern = @"\{\{CARD:([^{}:]+):([^{}]+)\}\}";
            var cardMatches = Regex.Matches(processedText, cardPattern);
            System.Diagnostics.Debug.WriteLine($"[ProcessFormattingMarkers] Found {cardMatches.Count} card markers");
            
            // Process from innermost to outermost to handle nested markers
            while (Regex.IsMatch(processedText, cardPattern))
            {
                processedText = Regex.Replace(processedText, cardPattern, match =>
            {
                var cardName = match.Groups[1].Value;
                var rarityStr = match.Groups[2].Value;
                
                // Parse rarity (handle variations like "common", "Common", "legendary")
                CardRarity rarity = CardRarity.Common;
                if (!Enum.TryParse<CardRarity>(rarityStr, true, out rarity))
                {
                    // Default to common if we can't parse
                    rarity = CardRarity.Common;
                }
                
                // Store card metadata for later processing
                if (!content.Metadata.ContainsKey("cards"))
                    content.Metadata["cards"] = new Dictionary<string, CardRarity>();
                
                ((Dictionary<string, CardRarity>)content.Metadata["cards"])[cardName] = rarity;
                
                // Return card name with markdown bold for parsing
                return $"**{cardName}**";
                });
            }
            
            // Process {{KEY:keyword}} markers
            var keyPattern = @"\{\{KEY:([^{}]+)\}\}";
            processedText = Regex.Replace(processedText, keyPattern, match =>
            {
                var keyword = match.Groups[1].Value;
                
                // Store keyword metadata
                if (!content.Metadata.ContainsKey("keywords"))
                    content.Metadata["keywords"] = new List<string>();
                
                ((List<string>)content.Metadata["keywords"]).Add(keyword);
                
                // Return keyword with markdown bold
                return $"**{keyword}**";
            });
            
            // Process {{META:data}} markers  
            var metaPattern = @"\{\{META:([^{}]+)\}\}";
            processedText = Regex.Replace(processedText, metaPattern, match =>
            {
                var metadata = match.Groups[1].Value;
                
                // Store metadata
                if (!content.Metadata.ContainsKey("meta"))
                    content.Metadata["meta"] = new List<string>();
                
                ((List<string>)content.Metadata["meta"]).Add(metadata);
                
                // Return metadata with italic markdown
                return $"*{metadata}*";
            });
            
            // Process {{SECTION:title}} markers
            var sectionPattern = @"\{\{SECTION:([^{}]+)\}\}";
            processedText = Regex.Replace(processedText, sectionPattern, match =>
            {
                var title = match.Groups[1].Value;
                
                // Return as header
                return $"\n**{title}**\n";
            });
            
            // Process {{PICK:→}} markers
            var pickPattern = @"\{\{PICK:([^{}]+)\}\}";
            processedText = Regex.Replace(processedText, pickPattern, match =>
            {
                var arrow = match.Groups[1].Value;
                return $" {arrow} ";
            });
            
            // Process {{REC:✓/✗}} markers
            var recPattern = @"\{\{REC:([^{}]+)\}\}";
            processedText = Regex.Replace(processedText, recPattern, match =>
            {
                var indicator = match.Groups[1].Value;
                
                // Store indicator metadata for color application
                if (!content.Metadata.ContainsKey("indicators"))
                    content.Metadata["indicators"] = new List<string>();
                
                ((List<string>)content.Metadata["indicators"]).Add(indicator);
                
                return $" {indicator} ";
            });
            
            // Debug log to see if markers are being replaced
            if (text.Contains("{{") && processedText.Contains("{{"))
            {
                System.Diagnostics.Debug.WriteLine("[WARNING] Markers not fully processed. Original had markers, processed still has markers");
                System.Diagnostics.Debug.WriteLine($"[Original]: {text.Substring(0, Math.Min(200, text.Length))}");
                System.Diagnostics.Debug.WriteLine($"[Processed]: {processedText.Substring(0, Math.Min(200, processedText.Length))}");
            }
            
            return processedText;
        }

        private string AutoEnhanceText(string text)
        {
            // Only auto-enhance if there's no existing markdown
            if (text.Contains("**") || text.Contains("*") || text.Contains("`"))
                return text;

            // Auto-bold the first sentence if it's a recommendation
            var firstPeriod = text.IndexOf('.');
            if (firstPeriod > 0 && firstPeriod < 100)
            {
                var firstSentence = text.Substring(0, firstPeriod + 1);
                if (firstSentence.Contains("best pick") || firstSentence.Contains("pick this") || 
                    firstSentence.Contains("strong choice") || firstSentence.Contains("recommended"))
                {
                    text = $"**{firstSentence}**{text.Substring(firstPeriod + 1)}";
                }
            }

            // Auto-bold key phrases
            var keyPhrases = new[]
            {
                "best pick",
                "strong choice", 
                "highly recommended",
                "avoid",
                "key gap",
                "immediate need",
                "prioritize"
            };

            foreach (var phrase in keyPhrases)
            {
                var pattern = $@"\b{Regex.Escape(phrase)}\b";
                text = Regex.Replace(text, pattern, $"**{phrase}**", RegexOptions.IgnoreCase);
            }

            // Auto-italicize card evaluation phrases
            text = Regex.Replace(text, @"(\d+-mana|\d+ mana|\d+-drop)", "*$1*");

            return text;
        }

        private TextSegment EnhanceSegmentWithMetadata(TextSegment segment, FormattedContent content)
        {
            // Check if this segment is a card from metadata
            if (content.Metadata.ContainsKey("cards") && segment.Format.HasFlag(TextFormat.Bold))
            {
                var cards = (Dictionary<string, CardRarity>)content.Metadata["cards"];
                
                if (cards.ContainsKey(segment.Text))
                {
                    var rarity = cards[segment.Text];
                    segment.IsCardName = true;
                    segment.CardRarity = rarity;
                    segment.ForegroundColor = GetCardRarityColor(rarity);
                    segment.FontSize = 14; // Larger for cards
                    segment.FontWeight = System.Windows.FontWeights.Bold;
                    segment.Tooltip = $"{rarity} Card";
                    
                    // Add glow effect metadata
                    segment.Properties["GlowEffect"] = true;
                    segment.Properties["GlowColor"] = GetCardRarityColor(rarity);
                }
            }
            
            // Check if this segment text matches any stored keywords
            else if (content.Metadata.ContainsKey("keywords") && segment.Format.HasFlag(TextFormat.Bold))
            {
                var keywords = (List<string>)content.Metadata["keywords"];
                var segmentLower = segment.Text.ToLower();
                
                foreach (var keyword in keywords)
                {
                    if (segmentLower.Contains(keyword.ToLower()))
                    {
                        // Apply keyword color
                        if (_keywordColors.ContainsKey(keyword.ToLower()))
                        {
                            segment.ForegroundColor = _keywordColors[keyword.ToLower()];
                            segment.FontSize = 15; // Slightly larger
                            segment.FontWeight = System.Windows.FontWeights.Bold;
                        }
                        break;
                    }
                }
            }
            
            // Check if this segment is a card from metadata
            if (content.Metadata.ContainsKey("cards") && segment.Format.HasFlag(TextFormat.Bold))
            {
                var cards = (Dictionary<string, CardRarity>)content.Metadata["cards"];
                
                if (cards.ContainsKey(segment.Text))
                {
                    var rarity = cards[segment.Text];
                    segment.IsCardName = true;
                    segment.CardRarity = rarity;
                    segment.ForegroundColor = GetCardRarityColor(rarity);
                    segment.FontSize = 16; // Larger for cards
                    segment.FontWeight = System.Windows.FontWeights.Bold;
                    segment.Tooltip = $"{rarity} Card";
                    
                    // Add glow effect metadata
                    segment.Properties["GlowEffect"] = true;
                    segment.Properties["GlowColor"] = GetCardRarityColor(rarity);
                }
            }
            
            // Check for metadata styling
            if (content.Metadata.ContainsKey("meta") && segment.Format.HasFlag(TextFormat.Italic))
            {
                var metaList = (List<string>)content.Metadata["meta"];
                if (metaList.Any(m => segment.Text.Contains(m)))
                {
                    segment.ForegroundColor = Color.FromRgb(170, 170, 170); // Gray for metadata
                    segment.FontSize = 13; // Smaller for metadata
                }
            }
            
            return segment;
        }

        private TextSegment ApplyIndicatorColors(TextSegment segment)
        {
            // Apply colors to visual indicators
            foreach (var indicator in _indicatorColors.Keys)
            {
                if (segment.Text.Contains(indicator))
                {
                    // Don't override existing color if set
                    if (!segment.ForegroundColor.HasValue)
                    {
                        segment.ForegroundColor = _indicatorColors[indicator];
                    }
                    
                    // Make indicators slightly larger for visibility
                    if (indicator != "→" && indicator != "━") // Not for arrows and separators
                    {
                        segment.FontSize = segment.FontSize ?? 14;
                    }
                    break;
                }
            }
            
            return segment;
        }
    }
}