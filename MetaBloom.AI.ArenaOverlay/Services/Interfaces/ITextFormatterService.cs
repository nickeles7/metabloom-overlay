using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Universal text formatting service for consistent text rendering throughout the application.
    /// Handles markdown, card detection, theming, and streaming text updates.
    /// </summary>
    public interface ITextFormatterService
    {
        /// <summary>
        /// Formats markdown text into structured content with support for bold, italic, lists, and code.
        /// </summary>
        /// <param name="text">The markdown text to format</param>
        /// <returns>Formatted content with parsed markdown elements</returns>
        FormattedContent FormatMarkdown(string text);

        /// <summary>
        /// Formats a card name with appropriate styling based on rarity.
        /// </summary>
        /// <param name="cardName">The name of the card</param>
        /// <param name="rarity">The card's rarity (Legendary, Epic, Rare, Common, Free)</param>
        /// <returns>Formatted content with card-specific styling</returns>
        FormattedContent FormatCardName(string cardName, CardRarity rarity);

        /// <summary>
        /// Formats system messages with consistent styling based on message type.
        /// </summary>
        /// <param name="message">The system message text</param>
        /// <param name="type">The type of message (Info, Warning, Error, Success)</param>
        /// <returns>Formatted content with appropriate system message styling</returns>
        FormattedContent FormatSystemMessage(string message, SystemMessageType type);

        /// <summary>
        /// Formats pick information header for arena drafts.
        /// </summary>
        /// <param name="pickNumber">The current pick number</param>
        /// <param name="heroClass">The hero class being drafted</param>
        /// <param name="phase">The draft phase (legendary_choice, foundation, refinement, completion)</param>
        /// <returns>Formatted content for the pick header</returns>
        FormattedContent FormatPickInfo(int pickNumber, string heroClass, string phase);

        /// <summary>
        /// Formats a streaming chunk of text, optimized for incremental updates.
        /// Maintains state for proper markdown parsing across chunks.
        /// </summary>
        /// <param name="chunk">The text chunk to append</param>
        /// <param name="existingContent">The existing formatted content to append to</param>
        /// <returns>Updated formatted content with the new chunk integrated</returns>
        FormattedContent FormatStreamingChunk(string chunk, FormattedContent existingContent = null);

        /// <summary>
        /// Applies a theme to formatted content.
        /// </summary>
        /// <param name="content">The formatted content to theme</param>
        /// <param name="theme">The theme to apply</param>
        /// <returns>Themed formatted content</returns>
        FormattedContent ApplyTheme(FormattedContent content, TextTheme theme);

        /// <summary>
        /// Detects and highlights card names within text automatically.
        /// </summary>
        /// <param name="text">The text to scan for card names</param>
        /// <param name="enhancedCards">Optional list of enhanced card data with rarity information</param>
        /// <returns>Formatted content with detected card names highlighted</returns>
        FormattedContent DetectAndFormatCards(string text, List<object> enhancedCards = null);

        /// <summary>
        /// Combines multiple formatted content pieces into a single formatted content.
        /// </summary>
        /// <param name="contents">The formatted content pieces to combine</param>
        /// <returns>Combined formatted content</returns>
        FormattedContent Combine(params FormattedContent[] contents);

        /// <summary>
        /// Creates formatted content for a score display.
        /// </summary>
        /// <param name="cardName">The card name</param>
        /// <param name="score">The card's score</param>
        /// <param name="recommendation">Optional recommendation level</param>
        /// <returns>Formatted score display</returns>
        FormattedContent FormatScore(string cardName, double score, RecommendationLevel? recommendation = null);

        /// <summary>
        /// Clears any internal state used for streaming operations.
        /// </summary>
        void ClearStreamingState();

        /// <summary>
        /// Gets the current active theme.
        /// </summary>
        TextTheme CurrentTheme { get; set; }

        /// <summary>
        /// Event raised when theme changes.
        /// </summary>
        event System.EventHandler<TextTheme> ThemeChanged;
    }

    /// <summary>
    /// Card rarity levels for styling.
    /// </summary>
    public enum CardRarity
    {
        Free,
        Common,
        Rare,
        Epic,
        Legendary
    }

    /// <summary>
    /// System message types for consistent styling.
    /// </summary>
    public enum SystemMessageType
    {
        Info,
        Success,
        Warning,
        Error,
        Debug
    }

    /// <summary>
    /// Recommendation levels for card picks.
    /// </summary>
    public enum RecommendationLevel
    {
        Strong,
        Good,
        Average,
        Weak,
        Avoid
    }

    /// <summary>
    /// Text themes available in the application.
    /// </summary>
    public enum TextTheme
    {
        Dark,
        Light,
        Compact,
        HighContrast
    }
}