using System;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    public interface ICardDetectionService
    {
        void StartDetection();
        void StopDetection();
    }
}
