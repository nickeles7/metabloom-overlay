using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    public class ChatMessage : ObservableObject
    {
        private string _content = "";
        private bool _isProcessing;
        
        public string Content 
        { 
            get => _content; 
            set => SetProperty(ref _content, value); 
        }
        
        public DateTime Timestamp { get; set; }
        public MessageType Type { get; set; }
        
        public bool IsProcessing 
        { 
            get => _isProcessing; 
            set => SetProperty(ref _isProcessing, value); 
        }
    }

    public enum MessageType
    {
        System,
        AiResponse,
        CardDetection,
        Error,
        User
    }

    public class AiRecommendation
    {
        public string BestPick { get; set; }
        public string Reasoning { get; set; }
        public Dictionary<string, double> Scores { get; set; }
    }
    
    public class ScoreItem
    {
        public string CardName { get; set; }
        public double Score { get; set; }
        public string StarIndicator { get; set; }
    }
}
