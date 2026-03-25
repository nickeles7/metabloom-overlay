using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for managing and loading application assets (images, icons, etc.)
    /// </summary>
    public interface IAssetService
    {
        /// <summary>
        /// Gets the URI for an asset in the Assets folder
        /// </summary>
        /// <param name="relativePath">Relative path from Assets folder (e.g., "Images/Icons/score_icon.png")</param>
        /// <returns>Pack URI for the asset</returns>
        Uri GetAssetUri(string relativePath);

        /// <summary>
        /// Loads an image from the Assets folder
        /// </summary>
        /// <param name="relativePath">Relative path from Assets folder</param>
        /// <returns>BitmapImage or null if not found</returns>
        BitmapImage LoadImage(string relativePath);

        /// <summary>
        /// Loads an image with fallback if primary doesn't exist
        /// </summary>
        /// <param name="relativePath">Primary asset path</param>
        /// <param name="fallbackPath">Fallback asset path</param>
        /// <returns>BitmapImage from primary or fallback, or null</returns>
        BitmapImage LoadImageWithFallback(string relativePath, string fallbackPath);

        /// <summary>
        /// Checks if an asset exists
        /// </summary>
        /// <param name="relativePath">Relative path from Assets folder</param>
        /// <returns>True if asset exists</returns>
        bool AssetExists(string relativePath);

        /// <summary>
        /// Gets the full path for score pod background based on position and state
        /// </summary>
        /// <param name="position">left, center, or right</param>
        /// <param name="isRecommended">Whether this is the recommended card</param>
        /// <returns>Relative path to the appropriate background image</returns>
        string GetScorePodBackground(string position, bool isRecommended);

        /// <summary>
        /// Gets the full path for score pod border based on state
        /// </summary>
        /// <param name="isRecommended">Whether this is the recommended card</param>
        /// <returns>Relative path to the appropriate border image</returns>
        string GetScorePodBorder(bool isRecommended);

        /// <summary>
        /// Gets the chat overlay background path
        /// </summary>
        /// <returns>Relative path to chat overlay background</returns>
        string GetChatOverlayBackground();

        /// <summary>
        /// Gets the chat overlay border/frame path
        /// </summary>
        /// <returns>Relative path to chat overlay border</returns>
        string GetChatOverlayBorder();

        /// <summary>
        /// Preloads commonly used assets into memory
        /// </summary>
        void PreloadAssets();

        /// <summary>
        /// Clears the asset cache
        /// </summary>
        void ClearCache();

        /// <summary>
        /// Loads an image with DPI awareness, automatically selecting the best resolution
        /// </summary>
        /// <param name="basePath">Base asset path without DPI suffix (e.g., "Images/Icons/logo.png")</param>
        /// <returns>BitmapImage at appropriate DPI or null if not found</returns>
        BitmapImage LoadImageForDpi(string basePath);

        /// <summary>
        /// Gets the current system DPI scale factor
        /// </summary>
        /// <returns>DPI scale (1.0 = 100%, 1.5 = 150%, 2.0 = 200%, etc.)</returns>
        double GetCurrentDpiScale();
    }
}