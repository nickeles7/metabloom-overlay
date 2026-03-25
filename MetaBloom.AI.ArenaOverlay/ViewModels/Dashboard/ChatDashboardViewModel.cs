using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.Dashboard
{
    public class ChatMessage : ObservableObject
    {
        private string _content;
        private FormattedContent _formattedContent;
        
        public string Role { get; set; }
        
        public string Content 
        { 
            get => _content;
            set
            {
                SetProperty(ref _content, value);
                OnPropertyChanged(nameof(HasFormattedContent));
            }
        }
        
        public FormattedContent FormattedContent 
        { 
            get => _formattedContent;
            set
            {
                SetProperty(ref _formattedContent, value);
                OnPropertyChanged(nameof(HasFormattedContent));
            }
        }
        
        public bool HasFormattedContent => FormattedContent != null;
        
        public DateTime Timestamp { get; set; }
        public Brush Background { get; set; }
        public Brush RoleColor { get; set; }
        public bool IsUserMessage { get; set; } // Added for message type distinction
    }
    
    public class ChatDashboardViewModel : ObservableObject, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly IAiService _aiService;
        private readonly IMatrixCacheService _matrixCache;
        private readonly IDraftSessionService _draftSessionService;
        private readonly ISessionPersistence _sessionPersistence;
        private readonly ITextFormatterService _textFormatterService;
        private readonly ILogger<ChatDashboardViewModel> _logger;
        private readonly List<IDisposable> _subscriptions = new();
        private DraftSession _currentSession;
        
        // Draft context
        private List<string> _currentDeck = new();
        private string _conversationId = Guid.NewGuid().ToString();
        private List<Services.Interfaces.ChatMessage> _conversationHistory = new();
        private List<object> _currentEnhancedCards = null; // Store enhanced cards for formatting
        
        public ObservableCollection<ChatMessage> ChatMessages { get; } = new();
        
        private string _heroClass = "";
        public string HeroClass
        {
            get => _heroClass;
            set => SetProperty(ref _heroClass, value);
        }
        
        private int _pickNumber = 0;
        public int PickNumber
        {
            get => _pickNumber;
            set => SetProperty(ref _pickNumber, value);
        }
        
        private string _draftPhase = "";
        public string DraftPhase
        {
            get => _draftPhase;
            set => SetProperty(ref _draftPhase, value);
        }
        
        private int _deckSize = 0;
        public int DeckSize
        {
            get => _deckSize;
            set => SetProperty(ref _deckSize, value);
        }
        
        private bool _isProcessing = false;
        public bool IsProcessing
        {
            get => _isProcessing;
            set => SetProperty(ref _isProcessing, value);
        }
        
        private bool _isTyping = false;
        public bool IsTyping
        {
            get => _isTyping;
            set => SetProperty(ref _isTyping, value);
        }
        
        public ChatDashboardViewModel(
            IEventBus eventBus,
            IAiService aiService,
            IMatrixCacheService matrixCache,
            IDraftSessionService draftSessionService,
            ISessionPersistence sessionPersistence,
            ITextFormatterService textFormatterService,
            ILogger<ChatDashboardViewModel> logger)
        {
            _eventBus = eventBus;
            _aiService = aiService;
            _matrixCache = matrixCache;
            _draftSessionService = draftSessionService;
            _sessionPersistence = sessionPersistence;
            _textFormatterService = textFormatterService;
            _logger = logger;
            
            // Subscribe to deck context updates - only from dashboard open event to avoid race conditions
            _subscriptions.Add(_eventBus.Subscribe<OpenDashboardChatEvent>(OnDashboardChatOpened));
            
            // Also subscribe to CardsDetectedEvent to maintain current state
            _subscriptions.Add(_eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected));
            
            // CRITICAL: Load existing session and conversation on initialization
            LoadSessionAndConversation();
            
            // Try to get last cards detected for late initialization
            if (_draftSessionService.TryGetLastCardsDetected(out var lastCards))
            {
                _logger.LogInformation("ChatDashboardViewModel late initialization: found cards from pick #{Pick}", lastCards.PickNumber);
                OnCardsDetected(lastCards);
            }
            else
            {
                _logger.LogInformation("ChatDashboardViewModel initialized (no active draft session)");
            }
        }
        
        private void LoadSessionAndConversation()
        {
            try
            {
                // Load active session from persistence
                _currentSession = _sessionPersistence.Load();
                
                if (_currentSession != null && _currentSession.IsActive && !_currentSession.IsExpired())
                {
                    _logger.LogInformation("Restoring session {SessionId} with conversation", _currentSession.SessionId);
                    
                    // Restore conversation ID - CRITICAL for continuity
                    _conversationId = _currentSession.ConversationId ?? Guid.NewGuid().ToString();
                    
                    // Restore conversation history
                    if (_currentSession.ConversationHistory != null && _currentSession.ConversationHistory.Count > 0)
                    {
                        _conversationHistory.Clear();
                        var messagesToRestore = _currentSession.ConversationHistory.Skip(Math.Max(0, _currentSession.ConversationHistory.Count - 10));
                        foreach (var msg in messagesToRestore)
                        {
                            _conversationHistory.Add(new Services.Interfaces.ChatMessage
                            {
                                Role = msg.Role,
                                Content = msg.Content
                            });
                            
                            // Add to UI
                            AddMessage(
                                msg.Role == "user" ? "You" : "Claude",
                                msg.Content,
                                isAssistant: msg.Role == "assistant",
                                isUserMessage: msg.Role == "user"
                            );
                        }
                        _logger.LogInformation("Restored {Count} conversation messages", _conversationHistory.Count);
                    }
                    
                    // Restore draft context
                    HeroClass = _currentSession.HeroClass ?? "Unknown";
                    PickNumber = _currentSession.CurrentPick;
                    DraftPhase = DeterminePhase(_currentSession.CurrentPick);
                    _currentDeck = _currentSession.CurrentDeck ?? new List<string>();
                    DeckSize = _currentDeck.Count;
                }
                else
                {
                    _logger.LogInformation("No active session to restore");
                    _conversationId = Guid.NewGuid().ToString();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading session and conversation");
                _conversationId = Guid.NewGuid().ToString();
            }
        }
        
        private void SaveConversationToSession()
        {
            try
            {
                if (_currentSession == null)
                {
                    _currentSession = _sessionPersistence.Load() ?? new DraftSession();
                }
                
                // Update session with current state
                _currentSession.ConversationId = _conversationId;
                _currentSession.HeroClass = HeroClass;
                _currentSession.CurrentPick = PickNumber;
                _currentSession.CurrentDeck = new List<string>(_currentDeck);
                
                // Save conversation history (last 10 messages)
                var lastMessages = _conversationHistory.Skip(Math.Max(0, _conversationHistory.Count - 10));
                _currentSession.ConversationHistory = lastMessages
                    .Select(m => new ConversationMessage
                    {
                        Role = m.Role,
                        Content = m.Content,
                        Timestamp = DateTime.Now
                    })
                    .ToList();
                
                // Save last AI response
                var lastAi = _conversationHistory.LastOrDefault(m => m.Role == "assistant");
                if (lastAi != null)
                {
                    _currentSession.LastAiResponse = lastAi.Content;
                }
                
                // Persist to disk
                _sessionPersistence.Save(_currentSession);
                _logger.LogDebug("Saved conversation to session {SessionId}", _currentSession.SessionId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving conversation to session");
            }
        }
        
        private void OnDashboardChatOpened(OpenDashboardChatEvent evt)
        {
            try
            {
                _logger.LogInformation("Received dashboard chat context: Hero={Hero}, Pick={Pick}, DraftPhase={Phase}, DeckSize={Size}", 
                    evt.HeroClass, evt.PickNumber, evt.DraftPhase, evt.CurrentDeck?.Count ?? 0);
                
                // Update context from the event
                _currentDeck = evt.CurrentDeck ?? new List<string>();
                HeroClass = !string.IsNullOrEmpty(evt.HeroClass) ? evt.HeroClass : "Unknown";
                PickNumber = evt.PickNumber > 0 ? evt.PickNumber : 1;
                DraftPhase = !string.IsNullOrEmpty(evt.DraftPhase) ? evt.DraftPhase : DeterminePhase(PickNumber);
                DeckSize = _currentDeck.Count;
                
                // Try to restore matrix cache from disk if returning to draft
                if (_matrixCache.IsCacheStale(PickNumber))
                {
                    // Try to restore from disk (warm cache)
                    if (_matrixCache.TryRestoreFromDisk(HeroClass, PickNumber))
                    {
                        _logger.LogInformation("Restored matrix cache from disk for hero {Hero}, pick {Pick}",
                            HeroClass, PickNumber);
                    }
                }
                
                // Reset conversation for new session
                _conversationId = Guid.NewGuid().ToString();
                _conversationHistory.Clear();
                
                // Add initial context message if we have a recommendation
                if (!string.IsNullOrEmpty(evt.LastRecommendation))
                {
                    AddMessage("Claude", evt.LastRecommendation, isAssistant: true, isUserMessage: false);
                }
                
                // Always add a context message
                var contextMsg = $"Chat opened with current draft context. Hero: {HeroClass}, Pick #{PickNumber}/{30}, Phase: {DraftPhase}, {DeckSize} cards in deck.";
                AddMessage("System", contextMsg, isSystem: true, isUserMessage: false);
                
                _logger.LogInformation("Chat dashboard initialized with context: {Context}", contextMsg);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling dashboard chat opened event");
            }
        }
        
        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            // Update context when new cards are detected
            if (evt.Payload != null)
            {
                HeroClass = evt.Payload.DeckClass ?? "Unknown";
                PickNumber = evt.Payload.PickNumber;
                DraftPhase = DeterminePhase(evt.Payload.PickNumber);
                _currentDeck = evt.Payload.CurrentDeck ?? new List<string>();
                DeckSize = _currentDeck.Count;
                
                _logger.LogInformation("ChatDashboardViewModel updated from CardsDetected: Hero={Hero}, Pick={Pick}, DeckSize={Size}", 
                    HeroClass, PickNumber, DeckSize);
            }
        }
        
        private string DeterminePhase(int pickNumber)
        {
            if (pickNumber == 1) return "legendary_choice";
            if (pickNumber >= 2 && pickNumber <= 10) return "foundation";
            if (pickNumber >= 11 && pickNumber <= 20) return "refinement";
            if (pickNumber >= 21 && pickNumber <= 30) return "completion";
            return "unknown";
        }
        
        public async void SendMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message) || IsProcessing)
                return;
            
            try
            {
                IsProcessing = true;
                
                // Add user message to UI
                AddMessage("You", message, isAssistant: false, isUserMessage: true);
                
                // Add to conversation history
                _conversationHistory.Add(new Services.Interfaces.ChatMessage 
                { 
                    Role = "user", 
                    Content = message 
                });
                
                // Save conversation after user message
                SaveConversationToSession();
                
                _logger.LogInformation("Sending chat message to Claude with draft context");
                
                // CRITICAL: Extract current_options, enhanced_cards, and pick_history
                List<string> currentOptions = null;
                List<object> enhancedCards = null;
                List<object> pickHistory = null;
                
                // Try to get cached matrices for enhanced context
                Dictionary<string, object> informationMatrices = null;
                var cachedMatrix = _matrixCache.GetCachedMatrix();
                if (cachedMatrix != null)
                {
                    // Extract information matrices if available
                    if (cachedMatrix.InformationMatrices != null)
                    {
                        informationMatrices = cachedMatrix.InformationMatrices;
                        _logger.LogInformation("Including {Count} cached matrices in chat request from pick {Pick}",
                            informationMatrices.Count, cachedMatrix.PickNumber);
                    }
                    
                    // CRITICAL: Extract EnhancedCards directly from cached payload (root level)
                    if (cachedMatrix.EnhancedCards != null && cachedMatrix.EnhancedCards.Count > 0)
                    {
                        enhancedCards = cachedMatrix.EnhancedCards;
                        _logger.LogInformation("Extracted {Count} enhanced cards from cached payload", enhancedCards.Count);
                        
                        // Build current options from enhanced cards
                        currentOptions = new List<string>();
                        foreach (var card in enhancedCards)
                        {
                            if (card is Dictionary<string, object> cardDict)
                            {
                                // Try to get name from various possible fields
                                if (cardDict.TryGetValue("name", out var nameObj) ||
                                    cardDict.TryGetValue("card_name", out nameObj) ||
                                    cardDict.TryGetValue("n", out nameObj))
                                {
                                    currentOptions.Add(nameObj.ToString());
                                }
                            }
                        }
                        
                        _logger.LogInformation("Built current options from enhanced cards: [{Options}]",
                            string.Join(", ", currentOptions));
                    }
                    // Fallback: Try to extract from decision_gradient if no EnhancedCards
                    else if (informationMatrices != null && informationMatrices.TryGetValue("decision_gradient", out var decisionGradient))
                    {
                        if (decisionGradient is Dictionary<string, object> gradient)
                        {
                            // Extract cards array from decision_gradient
                            if (gradient.TryGetValue("cards", out var cardsObj) && cardsObj is List<object> cards)
                            {
                                currentOptions = new List<string>();
                                
                                foreach (var card in cards)
                                {
                                    if (card is Dictionary<string, object> cardDict)
                                    {
                                        // Extract card name for current_options
                                        if (cardDict.TryGetValue("n", out var nameObj))
                                        {
                                            currentOptions.Add(nameObj.ToString());
                                        }
                                    }
                                }
                                
                                _logger.LogInformation("Extracted {Count} card options from decision_gradient matrix (fallback): [{Options}]",
                                    currentOptions.Count, string.Join(", ", currentOptions));
                            }
                        }
                    }
                }
                else
                {
                    _logger.LogDebug("No cached matrices available for chat request");
                }
                
                // Fallback: Try to get from last CardsDetectedEvent if not in matrices
                if (currentOptions == null || currentOptions.Count == 0)
                {
                    if (_draftSessionService.TryGetLastCardsDetected(out var lastCards))
                    {
                        currentOptions = lastCards.CardOptions;
                        _logger.LogInformation("Using card options from last CardsDetectedEvent: [{Options}]",
                            string.Join(", ", currentOptions ?? new List<string>()));
                    }
                }
                
                // Get pick history from draft session
                var pickRecords = _draftSessionService.GetPickChronicle();
                if (pickRecords != null && pickRecords.Count > 0)
                {
                    pickHistory = new List<object>();
                    foreach (var record in pickRecords)
                    {
                        pickHistory.Add(new Dictionary<string, object>
                        {
                            ["pick"] = record.PickNumber,
                            ["options"] = record.Options ?? new List<string>(),
                            ["chose"] = record.Chosen ?? ""
                        });
                    }
                    _logger.LogInformation("Including {Count} picks in history", pickHistory.Count);
                }
                
                // Create chat request with full context
                var chatRequest = new Services.Interfaces.ChatRequest
                {
                    Message = message,
                    ConversationHistory = _conversationHistory.Skip(Math.Max(0, _conversationHistory.Count - 10)).ToList(), // Keep last 10 messages
                    DeckContext = new CardPayload
                    {
                        CurrentDeck = _currentDeck,
                        DeckClass = HeroClass,
                        PickNumber = PickNumber,
                        CardNames = currentOptions ?? new List<string>()  // Include current options in CardNames
                    },
                    ConversationId = _conversationId,
                    InformationMatrices = informationMatrices,  // Include matrices if available
                    
                    // NEW FIELDS WITH EXTRACTED DATA
                    CurrentOptions = currentOptions ?? new List<string>(),
                    EnhancedCards = enhancedCards ?? new List<object>(),
                    PickHistory = pickHistory ?? new List<object>()
                };
                
                // Store enhanced cards for use when formatting the response
                _currentEnhancedCards = chatRequest.EnhancedCards;
                
                _logger.LogInformation("Chat request summary: CurrentOptions={OptionsCount}, EnhancedCards={EnhancedCount}, PickHistory={HistoryCount}",
                    chatRequest.CurrentOptions?.Count ?? 0,
                    chatRequest.EnhancedCards?.Count ?? 0,
                    chatRequest.PickHistory?.Count ?? 0);
                
                // Log the actual card names being sent
                if (chatRequest.CurrentOptions?.Count > 0)
                {
                    _logger.LogInformation("Current options being sent: [{Options}]",
                        string.Join(", ", chatRequest.CurrentOptions));
                }
                else
                {
                    _logger.LogWarning("WARNING: No current options available to send to Lambda!");
                }
                
                // Show typing indicator
                IsTyping = true;
                
                // Use the new chat API
                var response = await _aiService.SendChatMessageAsync(chatRequest);
                
                // Hide typing indicator
                IsTyping = false;
                
                if (response.Success && !string.IsNullOrEmpty(response.Response))
                {
                    // Add Claude's response to UI
                    AddMessage("Claude", response.Response, isAssistant: true, isUserMessage: false);
                    
                    // Add to conversation history
                    _conversationHistory.Add(new Services.Interfaces.ChatMessage 
                    { 
                        Role = "assistant", 
                        Content = response.Response 
                    });
                    
                    // Update conversation ID if provided
                    if (!string.IsNullOrEmpty(response.ConversationId))
                    {
                        _conversationId = response.ConversationId;
                    }
                    
                    // Save conversation after Claude's response
                    SaveConversationToSession();
                }
                else
                {
                    var errorMsg = response?.Error ?? "No response received from Claude.";
                    AddMessage("System", errorMsg, isSystem: true, isUserMessage: false);
                    _logger.LogWarning($"Chat response error: {errorMsg}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending chat message to Claude");
                AddMessage("System", $"Error: {ex.Message}", isSystem: true, isUserMessage: false);
            }
            finally
            {
                IsProcessing = false;
            }
        }
        
        private string BuildDraftContext()
        {
            var context = $"Current Arena Draft Context:\n";
            context += $"- Hero Class: {HeroClass}\n";
            context += $"- Pick Number: {PickNumber}/30\n";
            context += $"- Draft Phase: {DraftPhase}\n";
            context += $"- Current Deck ({DeckSize} cards):\n";
            
            if (_currentDeck.Any())
            {
                var grouped = _currentDeck.GroupBy(c => c)
                    .OrderBy(g => g.Key)
                    .Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key);
                context += string.Join(", ", grouped);
            }
            else
            {
                context += "No cards picked yet";
            }
            
            return context;
        }
        
        private void AddMessage(string role, string content, bool isAssistant = false, bool isSystem = false, bool isUserMessage = false)
        {
            var message = new ChatMessage
            {
                Role = role,
                Content = content,
                Timestamp = DateTime.Now,
                IsUserMessage = isUserMessage,
                Background = isAssistant ? 
                    new SolidColorBrush(Color.FromRgb(31, 41, 55)) : // Dark blue-gray for Claude
                    isSystem ?
                    new SolidColorBrush(Color.FromRgb(55, 48, 37)) : // Dark brown for system
                    new SolidColorBrush(Color.FromRgb(22, 30, 40)), // Darker for user
                RoleColor = isAssistant ?
                    new SolidColorBrush(Color.FromRgb(255, 215, 0)) : // Gold for Claude
                    isSystem ?
                    new SolidColorBrush(Color.FromRgb(156, 163, 175)) : // Gray for system
                    new SolidColorBrush(Color.FromRgb(110, 187, 110)) // Green for user
            };
            
            // Process content through formatter if it's an AI response
            if (isAssistant && _textFormatterService != null && !string.IsNullOrEmpty(content))
            {
                try
                {
                    // Pass enhanced cards if available for proper rarity coloring
                    message.FormattedContent = _textFormatterService.DetectAndFormatCards(content, _currentEnhancedCards);
                    _logger.LogDebug("Formatted AI response with {Count} segments", message.FormattedContent?.Segments?.Count ?? 0);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to format AI response content");
                    // Fall back to plain text
                    message.FormattedContent = null;
                }
            }
            
            ChatMessages.Add(message);
        }
        
        public void Dispose()
        {
            foreach (var sub in _subscriptions)
            {
                sub?.Dispose();
            }
            _subscriptions.Clear();
        }
    }
}