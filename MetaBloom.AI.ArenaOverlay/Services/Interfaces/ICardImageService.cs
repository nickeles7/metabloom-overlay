using System;
using System.Threading.Tasks;
using System.Windows.Media;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    public interface ICardImageService : IDisposable
    {
        /// <summary>
        /// Gets the card image URL for a given card name
        /// </summary>
        Task<string> GetCardImageUrlAsync(string cardName);

        /// <summary>
        /// Downloads and caches a card image
        /// </summary>
        Task<ImageSource> GetCardImageAsync(string cardName);

        /// <summary>
        /// Gets the card ID from the card name
        /// </summary>
        string GetCardId(string cardName);

        /// <summary>
        /// Loads the card name to ID mapping
        /// </summary>
        Task LoadCardMappingsAsync();
    }
}