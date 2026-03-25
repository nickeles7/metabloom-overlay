using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    public class CardImageService : ICardImageService
    {
        private readonly ILogger<CardImageService> _logger;
        private readonly HttpClient _httpClient;
        private readonly Dictionary<string, string> _cardNameToId;
        private readonly Dictionary<string, BitmapImage> _imageCache;
        private readonly string _cacheDirectory;

        public CardImageService(ILogger<CardImageService> logger)
        {
            _logger = logger;
            _httpClient = new HttpClient();
            _cardNameToId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _imageCache = new Dictionary<string, BitmapImage>();
            
            // Create cache directory in AppData
            _cacheDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MetaBloom.AI",
                "CardImages"
            );
            Directory.CreateDirectory(_cacheDirectory);
        }

        public async Task LoadCardMappingsAsync()
        {
            try
            {
                _logger.LogInformation("Loading card mappings from HearthstoneJSON API");
                
                var response = await _httpClient.GetStringAsync(
                    "https://api.hearthstonejson.com/v1/latest/enUS/cards.collectible.json");
                
                var cards = JsonSerializer.Deserialize<List<CardData>>(response);
                
                foreach (var card in cards)
                {
                    if (!string.IsNullOrEmpty(card.Name) && !string.IsNullOrEmpty(card.Id))
                    {
                        _cardNameToId[card.Name] = card.Id;
                    }
                }
                
                _logger.LogInformation($"Loaded {_cardNameToId.Count} card mappings");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load card mappings");
            }
        }

        public string GetCardId(string cardName)
        {
            if (string.IsNullOrEmpty(cardName))
                return null;

            _cardNameToId.TryGetValue(cardName, out var cardId);
            return cardId;
        }

        public async Task<string> GetCardImageUrlAsync(string cardName)
        {
            var cardId = GetCardId(cardName);
            if (string.IsNullOrEmpty(cardId))
            {
                _logger.LogWarning($"Card ID not found for: {cardName}");
                return null;
            }

            // Use the tile (cropped art) endpoint for list views
            return $"https://art.hearthstonejson.com/v1/tiles/{cardId}.jpg";
        }

        public async Task<ImageSource> GetCardImageAsync(string cardName)
        {
            try
            {
                // Check memory cache first
                if (_imageCache.ContainsKey(cardName))
                {
                    return _imageCache[cardName];
                }

                var cardId = GetCardId(cardName);
                if (string.IsNullOrEmpty(cardId))
                {
                    _logger.LogWarning($"Card ID not found for: {cardName}");
                    return null;
                }

                // Check disk cache
                var cacheFile = Path.Combine(_cacheDirectory, $"{cardId}.jpg");
                if (File.Exists(cacheFile))
                {
                    return LoadImageFromFile(cacheFile, cardName);
                }

                // Download from API
                var imageUrl = await GetCardImageUrlAsync(cardName);
                if (string.IsNullOrEmpty(imageUrl))
                    return null;

                var imageBytes = await _httpClient.GetByteArrayAsync(imageUrl);
                
                // Save to disk cache (synchronous in .NET Framework 4.8)
                File.WriteAllBytes(cacheFile, imageBytes);
                
                // Load and cache in memory
                return LoadImageFromBytes(imageBytes, cardName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get image for card: {cardName}");
                return null;
            }
        }

        private BitmapImage LoadImageFromFile(string filePath, string cardName)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(filePath);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze(); // Make thread-safe
            
            _imageCache[cardName] = bitmap;
            return bitmap;
        }

        private BitmapImage LoadImageFromBytes(byte[] imageBytes, string cardName)
        {
            var bitmap = new BitmapImage();
            using (var stream = new MemoryStream(imageBytes))
            {
                bitmap.BeginInit();
                bitmap.StreamSource = stream;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
            }
            bitmap.Freeze(); // Make thread-safe
            
            _imageCache[cardName] = bitmap;
            return bitmap;
        }

        private class CardData
        {
            [JsonPropertyName("id")]
            public string Id { get; set; }
            
            [JsonPropertyName("name")]
            public string Name { get; set; }
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }
}