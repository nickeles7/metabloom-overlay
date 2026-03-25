using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Services.TextFormatting
{
    /// <summary>
    /// Defines and manages text themes for the application.
    /// </summary>
    public static class TextThemes
    {
        // Font family options - can toggle between these
        private static readonly FontFamily TahomaFont = new FontFamily("Tahoma, Segoe UI, Arial, sans-serif");
        private static readonly FontFamily HelveticaFont = new FontFamily("Helvetica Neue, Helvetica, Arial, Segoe UI, sans-serif");
        
        // Toggle this to switch fonts globally (true = Tahoma, false = Helvetica)
        public static bool UseTahomaFont = true;
        
        /// <summary>
        /// Gets the predefined dark theme.
        /// </summary>
        public static ThemeDefinition Dark => new ThemeDefinition
        {
            Name = "Dark",
            Type = TextTheme.Dark,
            Colors = new ThemeColors
            {
                Background = Color.FromArgb(179, 18, 18, 18),
                Foreground = Color.FromArgb(255, 255, 255, 255),
                Accent = Color.FromArgb(255, 255, 215, 0),
                Secondary = Color.FromArgb(204, 170, 170, 170),
                Error = Color.FromArgb(255, 255, 69, 69),
                Warning = Color.FromArgb(255, 255, 165, 0),
                Success = Color.FromArgb(255, 50, 205, 50),
                Info = Color.FromArgb(255, 100, 149, 237),
                CardRarityColors = GetCardRarityColors(),
                RecommendationColors = GetRecommendationColors()
            },
            FontSizes = new FontSizeSet
            {
                Small = 11,
                Normal = 13,
                Medium = 14,
                Large = 16,
                ExtraLarge = 20,
                Header1 = 24,
                Header2 = 20,
                Header3 = 16
            },
            Spacing = new SpacingSet
            {
                Tight = 2,
                Normal = 5,
                Relaxed = 10,
                Paragraph = 15,
                Section = 20
            },
            FontFamily = UseTahomaFont ? TahomaFont : HelveticaFont
        };

        /// <summary>
        /// Gets the predefined light theme.
        /// </summary>
        public static ThemeDefinition Light => new ThemeDefinition
        {
            Name = "Light",
            Type = TextTheme.Light,
            Colors = new ThemeColors
            {
                Background = Color.FromArgb(230, 245, 245, 245),
                Foreground = Color.FromArgb(255, 33, 33, 33),
                Accent = Color.FromArgb(255, 218, 165, 32),
                Secondary = Color.FromArgb(204, 100, 100, 100),
                Error = Color.FromArgb(255, 220, 20, 60),
                Warning = Color.FromArgb(255, 255, 140, 0),
                Success = Color.FromArgb(255, 34, 139, 34),
                Info = Color.FromArgb(255, 70, 130, 180),
                CardRarityColors = GetCardRarityColors(),
                RecommendationColors = GetRecommendationColors()
            },
            FontSizes = Dark.FontSizes,
            Spacing = Dark.Spacing,
            FontFamily = UseTahomaFont ? TahomaFont : HelveticaFont
        };

        /// <summary>
        /// Gets the parchment theme for light backgrounds.
        /// </summary>
        public static ThemeDefinition Parchment => new ThemeDefinition
        {
            Name = "Parchment",
            Type = TextTheme.Dark, // Using Dark enum but with dark text
            Colors = new ThemeColors
            {
                Background = Color.FromArgb(255, 212, 196, 160), // Parchment color
                Foreground = Color.FromArgb(255, 60, 60, 60),    // Dark gray text
                Accent = Color.FromArgb(255, 139, 69, 19),       // Saddle brown
                Secondary = Color.FromArgb(204, 100, 100, 100),
                Error = Color.FromArgb(255, 220, 20, 60),
                Warning = Color.FromArgb(255, 184, 134, 11),
                Success = Color.FromArgb(255, 34, 139, 34),
                Info = Color.FromArgb(255, 70, 130, 180),
                CardRarityColors = GetCardRarityColors(),
                RecommendationColors = GetRecommendationColors()
            },
            FontSizes = Dark.FontSizes,
            Spacing = Dark.Spacing,
            FontFamily = UseTahomaFont ? TahomaFont : HelveticaFont
        };

        /// <summary>
        /// Gets the predefined compact theme.
        /// </summary>
        public static ThemeDefinition Compact => new ThemeDefinition
        {
            Name = "Compact",
            Type = TextTheme.Compact,
            Colors = Dark.Colors,
            FontSizes = new FontSizeSet
            {
                Small = 10,
                Normal = 11,
                Medium = 12,
                Large = 14,
                ExtraLarge = 16,
                Header1 = 18,
                Header2 = 16,
                Header3 = 14
            },
            Spacing = new SpacingSet
            {
                Tight = 1,
                Normal = 3,
                Relaxed = 6,
                Paragraph = 10,
                Section = 15
            }
        };

        /// <summary>
        /// Gets the predefined high contrast theme.
        /// </summary>
        public static ThemeDefinition HighContrast => new ThemeDefinition
        {
            Name = "HighContrast",
            Type = TextTheme.HighContrast,
            Colors = new ThemeColors
            {
                Background = Color.FromArgb(255, 0, 0, 0),
                Foreground = Color.FromArgb(255, 255, 255, 255),
                Accent = Color.FromArgb(255, 255, 255, 0),
                Secondary = Color.FromArgb(255, 200, 200, 200),
                Error = Color.FromArgb(255, 255, 0, 0),
                Warning = Color.FromArgb(255, 255, 165, 0),
                Success = Color.FromArgb(255, 0, 255, 0),
                Info = Color.FromArgb(255, 0, 191, 255),
                CardRarityColors = GetHighContrastCardRarityColors(),
                RecommendationColors = GetHighContrastRecommendationColors()
            },
            FontSizes = new FontSizeSet
            {
                Small = 12,
                Normal = 14,
                Medium = 15,
                Large = 17,
                ExtraLarge = 21,
                Header1 = 26,
                Header2 = 22,
                Header3 = 18
            },
            Spacing = Dark.Spacing
        };

        /// <summary>
        /// Gets all available themes.
        /// </summary>
        public static Dictionary<TextTheme, ThemeDefinition> AllThemes => new Dictionary<TextTheme, ThemeDefinition>
        {
            [TextTheme.Dark] = Dark,
            [TextTheme.Light] = Light,
            [TextTheme.Compact] = Compact,
            [TextTheme.HighContrast] = HighContrast
        };

        /// <summary>
        /// Gets the standard card rarity colors.
        /// </summary>
        private static Dictionary<CardRarity, Color> GetCardRarityColors()
        {
            return new Dictionary<CardRarity, Color>
            {
                [CardRarity.Legendary] = Color.FromArgb(255, 255, 128, 0),
                [CardRarity.Epic] = Color.FromArgb(255, 163, 53, 238),
                [CardRarity.Rare] = Color.FromArgb(255, 0, 112, 221),
                [CardRarity.Common] = Color.FromArgb(255, 255, 255, 255),
                [CardRarity.Free] = Color.FromArgb(255, 150, 150, 150)
            };
        }

        /// <summary>
        /// Gets high contrast card rarity colors.
        /// </summary>
        private static Dictionary<CardRarity, Color> GetHighContrastCardRarityColors()
        {
            return new Dictionary<CardRarity, Color>
            {
                [CardRarity.Legendary] = Color.FromArgb(255, 255, 165, 0),
                [CardRarity.Epic] = Color.FromArgb(255, 255, 0, 255),
                [CardRarity.Rare] = Color.FromArgb(255, 0, 191, 255),
                [CardRarity.Common] = Color.FromArgb(255, 255, 255, 255),
                [CardRarity.Free] = Color.FromArgb(255, 192, 192, 192)
            };
        }

        /// <summary>
        /// Gets the standard recommendation level colors.
        /// </summary>
        private static Dictionary<RecommendationLevel, Color> GetRecommendationColors()
        {
            return new Dictionary<RecommendationLevel, Color>
            {
                [RecommendationLevel.Strong] = Color.FromArgb(255, 50, 205, 50),
                [RecommendationLevel.Good] = Color.FromArgb(255, 144, 238, 144),
                [RecommendationLevel.Average] = Color.FromArgb(255, 255, 215, 0),
                [RecommendationLevel.Weak] = Color.FromArgb(255, 255, 140, 0),
                [RecommendationLevel.Avoid] = Color.FromArgb(255, 255, 69, 69)
            };
        }

        /// <summary>
        /// Gets high contrast recommendation level colors.
        /// </summary>
        private static Dictionary<RecommendationLevel, Color> GetHighContrastRecommendationColors()
        {
            return new Dictionary<RecommendationLevel, Color>
            {
                [RecommendationLevel.Strong] = Color.FromArgb(255, 0, 255, 0),
                [RecommendationLevel.Good] = Color.FromArgb(255, 144, 255, 144),
                [RecommendationLevel.Average] = Color.FromArgb(255, 255, 255, 0),
                [RecommendationLevel.Weak] = Color.FromArgb(255, 255, 165, 0),
                [RecommendationLevel.Avoid] = Color.FromArgb(255, 255, 0, 0)
            };
        }
    }

    /// <summary>
    /// Represents a complete theme definition.
    /// </summary>
    public class ThemeDefinition
    {
        public string Name { get; set; }
        public TextTheme Type { get; set; }
        public ThemeColors Colors { get; set; }
        public FontSizeSet FontSizes { get; set; }
        public SpacingSet Spacing { get; set; }
        public FontFamily FontFamily { get; set; } = new FontFamily("Helvetica Neue, Helvetica, Arial, Segoe UI, sans-serif");

        /// <summary>
        /// Creates a brush from the background color.
        /// </summary>
        public Brush BackgroundBrush => new SolidColorBrush(Colors.Background);

        /// <summary>
        /// Creates a brush from the foreground color.
        /// </summary>
        public Brush ForegroundBrush => new SolidColorBrush(Colors.Foreground);

        /// <summary>
        /// Creates a brush from the accent color.
        /// </summary>
        public Brush AccentBrush => new SolidColorBrush(Colors.Accent);

        /// <summary>
        /// Gets a brush for a specific card rarity.
        /// </summary>
        public Brush GetCardRarityBrush(CardRarity rarity)
        {
            if (Colors.CardRarityColors.TryGetValue(rarity, out var color))
            {
                return new SolidColorBrush(color);
            }
            return ForegroundBrush;
        }

        /// <summary>
        /// Gets a brush for a specific recommendation level.
        /// </summary>
        public Brush GetRecommendationBrush(RecommendationLevel level)
        {
            if (Colors.RecommendationColors.TryGetValue(level, out var color))
            {
                return new SolidColorBrush(color);
            }
            return ForegroundBrush;
        }
    }

    /// <summary>
    /// Defines font sizes for a theme.
    /// </summary>
    public class FontSizeSet
    {
        public double Small { get; set; }
        public double Normal { get; set; }
        public double Medium { get; set; }
        public double Large { get; set; }
        public double ExtraLarge { get; set; }
        public double Header1 { get; set; }
        public double Header2 { get; set; }
        public double Header3 { get; set; }

        /// <summary>
        /// Gets the font size for a specific text format.
        /// </summary>
        public double GetSizeForFormat(TextFormat format)
        {
            if ((format & TextFormat.Header1) != 0) return Header1;
            if ((format & TextFormat.Header2) != 0) return Header2;
            if ((format & TextFormat.Header3) != 0) return Header3;
            if ((format & TextFormat.Code) != 0) return Small;
            return Normal;
        }
    }

    /// <summary>
    /// Defines spacing values for a theme.
    /// </summary>
    public class SpacingSet
    {
        public double Tight { get; set; }
        public double Normal { get; set; }
        public double Relaxed { get; set; }
        public double Paragraph { get; set; }
        public double Section { get; set; }
    }
}