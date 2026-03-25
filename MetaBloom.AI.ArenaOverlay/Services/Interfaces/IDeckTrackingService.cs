using System;
using System.Collections.Generic;
using HackF5.UnitySpy.HearthstoneLib;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    public interface IDeckTrackingService
    {
        event EventHandler<MatchEventArgs> MatchStarted;
        event EventHandler MatchEnded;
        
        void StartTracking();
        void StopTracking();
        IDeck GetCurrentDeck();
        IMatchInfo GetCurrentMatch();
        bool IsInMatch();
    }

    public class MatchEventArgs : EventArgs
    {
        public IMatchInfo MatchInfo { get; set; }
        public IDeck Deck { get; set; }
    }
}