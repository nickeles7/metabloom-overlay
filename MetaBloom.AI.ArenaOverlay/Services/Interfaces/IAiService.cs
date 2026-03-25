using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    public class ChatMessage
    {
        public string Role { get; set; }
        public string Content { get; set; }
    }
    
    public class ChatRequest
    {
        public string Message { get; set; }
        public List<ChatMessage> ConversationHistory { get; set; } = new List<ChatMessage>();
        public CardPayload DeckContext { get; set; }
        public string ConversationId { get; set; }
        public Dictionary<string, object> InformationMatrices { get; set; }  // Optional matrices for enhanced context
        
        // NEW FIELDS REQUIRED FOR LAMBDA
        public List<string> CurrentOptions { get; set; }  // The 3 card names being offered
        public List<object> EnhancedCards { get; set; }    // Card data with scores (abbreviated fields)
        public List<object> PickHistory { get; set; }      // Simple pick chronicle
    }
    
    public class ChatResponse
    {
        public bool Success { get; set; }
        public string Response { get; set; }
        public string ConversationId { get; set; }
        public string Error { get; set; }
    }
    
    public interface IAiService
    {
        Task<string> GetCardRecommendationAsync(CardPayload payload, CancellationToken ct = default);
        IAsyncEnumerable<string> GetRecommendationStreamAsync(CardPayload payload, CancellationToken ct = default);
        Task<ChatResponse> SendChatMessageAsync(ChatRequest request, CancellationToken ct = default);
    }
}
