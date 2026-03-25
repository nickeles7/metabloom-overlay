using System.Collections.Generic;
using System.Threading.Tasks;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for translating Hearthstone card IDs to user-friendly card names
    /// </summary>
    public interface ICardTranslationService
    {
        /// <summary>
        /// Gets whether the translation service is initialized and ready
        /// </summary>
        bool IsInitialized { get; }

        /// <summary>
        /// Initialize the card translation database
        /// </summary>
        Task InitializeAsync();

        /// <summary>
        /// Translate a single card ID to its name
        /// </summary>
        /// <param name="cardId">The card ID to translate</param>
        /// <returns>The card name, or the original ID if translation fails</returns>
        string TranslateCardId(string cardId);

        /// <summary>
        /// Translate multiple card IDs to their names
        /// </summary>
        /// <param name="cardIds">The card IDs to translate</param>
        /// <returns>List of card names</returns>
        List<string> TranslateCardIds(IEnumerable<string> cardIds);

        /// <summary>
        /// Get the cached card database for export/statistics
        /// </summary>
        /// <returns>Dictionary of card ID to card name mappings</returns>
        Dictionary<string, string> GetCardCache();
    }
}