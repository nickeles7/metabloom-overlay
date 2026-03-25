using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    public class AnthropicRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = "claude-3-opus-20240229";
        
        [JsonPropertyName("messages")]
        public List<AnthropicMessage> Messages { get; set; }
        
        [JsonPropertyName("system")]
        public string System { get; set; }
        
        [JsonPropertyName("temperature")]
        public double Temperature { get; set; } = 0.7;
        
        [JsonPropertyName("max_tokens")]
        public int MaxTokens { get; set; } = 500;
        
        [JsonPropertyName("stream")]
        public bool Stream { get; set; } = true;
        
        [JsonPropertyName("metadata")]
        public AnthropicMetadata Metadata { get; set; }
    }
    
    public class AnthropicMetadata
    {
        [JsonPropertyName("user_id")]
        public string UserId { get; set; }
    }

    public class AnthropicMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; }
        
        [JsonPropertyName("content")]
        public string Content { get; set; }
    }

    public class AnthropicStreamResponse
    {
        [JsonPropertyName("type")]
        public string Type { get; set; }
        
        [JsonPropertyName("delta")]
        public AnthropicDelta Delta { get; set; }
    }

    public class AnthropicDelta
    {
        [JsonPropertyName("type")]
        public string Type { get; set; }
        
        [JsonPropertyName("text")]
        public string Text { get; set; }
    }
}