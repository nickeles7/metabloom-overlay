using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service for managing and loading application assets
    /// </summary>
    public class AssetService : IAssetService
    {
        private readonly ILogger<AssetService> _logger;
        private readonly Dictionary<string, BitmapImage> _imageCache;
        private readonly string _baseAssetsPath;

        public AssetService(ILogger<AssetService> logger)
        {
            _logger = logger;
            _imageCache = new Dictionary<string, BitmapImage>();
            
            // Get the base path for assets relative to the executable
            var appPath = AppDomain.CurrentDomain.BaseDirectory;
            _baseAssetsPath = Path.Combine(appPath, "Assets");
            
            _logger.LogInformation("AssetService initialized with base path: {Path}", _baseAssetsPath);
        }

        public Uri GetAssetUri(string relativePath)
        {
            try
            {
                // Create a pack URI for the asset
                // Format: pack://application:,,,/Assets/{relativePath}
                var uri = new Uri($"pack://application:,,,/Assets/{relativePath}", UriKind.Absolute);
                _logger.LogDebug("Generated asset URI: {Uri}", uri);
                return uri;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create URI for asset: {Path}", relativePath);
                return null;
            }
        }

        public BitmapImage LoadImage(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
                return null;

            try
            {
                // Check cache first
                if (_imageCache.ContainsKey(relativePath))
                {
                    _logger.LogDebug("Returning cached image: {Path}", relativePath);
                    return _imageCache[relativePath];
                }

                // Try to load from pack URI first (embedded resources)
                var packUri = GetAssetUri(relativePath);
                if (packUri != null)
                {
                    try
                    {
                        var image = new BitmapImage(packUri);
                        _imageCache[relativePath] = image;
                        _logger.LogInformation("Loaded image from pack URI: {Path}", relativePath);
                        return image;
                    }
                    catch
                    {
                        // Fall through to file system load
                    }
                }

                // Try to load from file system
                var fullPath = Path.Combine(_baseAssetsPath, relativePath);
                if (File.Exists(fullPath))
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.UriSource = new Uri(fullPath, UriKind.Absolute);
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.EndInit();
                    
                    _imageCache[relativePath] = image;
                    _logger.LogInformation("Loaded image from file: {Path}", fullPath);
                    return image;
                }

                _logger.LogWarning("Image not found: {Path}", relativePath);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load image: {Path}", relativePath);
                return null;
            }
        }

        public BitmapImage LoadImageWithFallback(string relativePath, string fallbackPath)
        {
            var image = LoadImage(relativePath);
            if (image != null)
                return image;

            _logger.LogInformation("Primary image not found, trying fallback: {Fallback}", fallbackPath);
            return LoadImage(fallbackPath);
        }

        public bool AssetExists(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
                return false;

            try
            {
                // Check if it exists as an embedded resource
                var packUri = GetAssetUri(relativePath);
                if (packUri != null)
                {
                    try
                    {
                        var test = new BitmapImage(packUri);
                        return true;
                    }
                    catch
                    {
                        // Not an embedded resource, check file system
                    }
                }

                // Check file system
                var fullPath = Path.Combine(_baseAssetsPath, relativePath);
                return File.Exists(fullPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking if asset exists: {Path}", relativePath);
                return false;
            }
        }

        public string GetScorePodBackground(string position, bool isRecommended)
        {
            // Use the actual container images that combine background and border
            if (isRecommended)
            {
                // Use the recommended container image
                return "Images/ScoreOverlay/recommended-score.png";
            }
            
            // Use the standard container image
            return "Images/ScoreOverlay/standard-score.png";
        }

        public string GetScorePodBorder(bool isRecommended)
        {
            // Border is now included in the container image, so return null
            // This method is kept for compatibility but returns null
            return null;
        }

        public string GetChatOverlayBackground()
        {
            // Use the actual container image that combines background and border
            return "Images/ChatOverlay/container_chat.png";
        }

        public string GetChatOverlayBorder()
        {
            // Border is now included in the container image, so return null
            return null;
        }

        public void PreloadAssets()
        {
            _logger.LogInformation("Preloading common assets for DPI scale {Scale}...", GetCurrentDpiScale());

            // Preload score overlay assets with DPI awareness
            var scorePodAssets = new[]
            {
                "Images/ScoreOverlay/standard-score.png",
                "Images/ScoreOverlay/recommended-score.png"
            };

            // Preload chat overlay assets with DPI awareness
            var chatAssets = new[]
            {
                "Images/ChatOverlay/container_chat.png",
                "Images/Icons/metabloom-logo.png"     // Using as AI assistant icon
            };

            foreach (var asset in scorePodAssets)
            {
                LoadImageForDpi(asset);
            }

            foreach (var asset in chatAssets)
            {
                LoadImageForDpi(asset);
            }

            _logger.LogInformation("Preloaded {Count} assets", _imageCache.Count);
        }

        public void ClearCache()
        {
            _logger.LogInformation("Clearing asset cache with {Count} items", _imageCache.Count);
            _imageCache.Clear();
        }

        public BitmapImage LoadImageForDpi(string basePath)
        {
            if (string.IsNullOrEmpty(basePath))
                return null;

            var dpiScale = GetCurrentDpiScale();
            _logger.LogInformation("Loading image for DPI scale: {Scale} ({Percent}%)", 
                dpiScale, (int)(dpiScale * 100));

            // Get all possible DPI variants to try, in order of preference
            var dpiVariants = GetDpiVariants(basePath, dpiScale);
            
            foreach (var variant in dpiVariants)
            {
                _logger.LogDebug("Trying DPI variant: {Path}", variant);
                
                // Check if this variant exists
                if (AssetExists(variant) || File.Exists(Path.Combine(_baseAssetsPath, variant)))
                {
                    _logger.LogInformation("Found DPI-specific asset: {Path} for scale {Scale}", 
                        variant, dpiScale);
                    return LoadImage(variant);
                }
            }

            // Fall back to base image
            _logger.LogInformation("No DPI-specific asset found, using base: {Path}", basePath);
            return LoadImage(basePath);
        }

        public double GetCurrentDpiScale()
        {
            try
            {
                // Try to get DPI from the main application window
                if (Application.Current?.MainWindow != null)
                {
                    var source = System.Windows.PresentationSource.FromVisual(Application.Current.MainWindow);
                    if (source?.CompositionTarget != null)
                    {
                        var dpiScale = source.CompositionTarget.TransformToDevice.M11;
                        _logger.LogDebug("Got DPI scale from MainWindow: {Scale}", dpiScale);
                        return dpiScale;
                    }
                }

                // Fallback: Try to get from Hearthstone window if available
                var hsWindow = Win32Helper.FindHearthstoneWindow();
                if (hsWindow != IntPtr.Zero)
                {
                    var scale = Win32Helper.GetDpiScale(hsWindow);
                    _logger.LogDebug("Got DPI scale from Hearthstone window: {Scale}", scale);
                    return scale;
                }

                // Default to system DPI
                _logger.LogDebug("Using default DPI scale: 1.0");
                return 1.0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get DPI scale, defaulting to 1.0");
                return 1.0;
            }
        }

        private List<string> GetDpiVariants(string basePath, double dpiScale)
        {
            var variants = new List<string>();
            var directory = Path.GetDirectoryName(basePath) ?? "";
            var fileName = Path.GetFileNameWithoutExtension(basePath);
            var extension = Path.GetExtension(basePath);

            // Determine which scale suffixes to try based on current DPI
            var suffixes = GetScaleSuffixes(dpiScale);

            // Add each variant in priority order
            foreach (var suffix in suffixes)
            {
                var variantPath = Path.Combine(directory, $"{fileName}{suffix}{extension}")
                    .Replace('\\', '/'); // Normalize path separators
                variants.Add(variantPath);
            }

            return variants;
        }

        private List<string> GetScaleSuffixes(double dpiScale)
        {
            var suffixes = new List<string>();

            // Map DPI scale to appropriate suffixes, in order of preference
            if (dpiScale >= 2.75)
            {
                suffixes.AddRange(new[] { "@3x", "@2.5x", "@2x", "@1.75x", "@1.5x", "@1.25x" });
            }
            else if (dpiScale >= 2.25)
            {
                suffixes.AddRange(new[] { "@2.5x", "@2x", "@3x", "@1.75x", "@1.5x" });
            }
            else if (dpiScale >= 1.875)
            {
                suffixes.AddRange(new[] { "@2x", "@1.75x", "@2.5x", "@1.5x" });
            }
            else if (dpiScale >= 1.625)
            {
                suffixes.AddRange(new[] { "@1.75x", "@1.5x", "@2x", "@1.25x" });
            }
            else if (dpiScale >= 1.375)
            {
                suffixes.AddRange(new[] { "@1.5x", "@1.25x", "@1.75x", "@2x" });
            }
            else if (dpiScale >= 1.125)
            {
                suffixes.AddRange(new[] { "@1.25x", "@1.5x", "@1.75x" });
            }
            // For 100% scale (1.0), we'll try no suffix (handled by fallback to base)

            // Also try DPI-specific naming (e.g., _120, _144, _192)
            var dpiValue = (int)(dpiScale * 96);
            suffixes.Add($"_{dpiValue}");

            return suffixes;
        }
    }
}