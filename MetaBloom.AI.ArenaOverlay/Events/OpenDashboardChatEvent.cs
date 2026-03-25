using System.Collections.Generic;

namespace MetaBloom.AI.ArenaOverlay.Events
{
    public class OpenDashboardChatEvent
    {
        public List<string> CurrentDeck { get; set; } = new List<string>();
        public string HeroClass { get; set; } = "";
        public int PickNumber { get; set; }
        public string LastRecommendation { get; set; } = "";
        public string DraftPhase { get; set; } = "";
    }
}