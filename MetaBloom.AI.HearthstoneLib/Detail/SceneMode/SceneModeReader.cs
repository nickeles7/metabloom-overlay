namespace HackF5.UnitySpy.HearthstoneLib.Detail.SceneMode
{
    using System;
    using JetBrains.Annotations;

    internal static class SceneModeReader
    {
        public static SceneModeEnum? ReadSceneMode([NotNull] HearthstoneImage image)
        {
            try
            {
                var sceneMgr = image["SceneMgr"]?["s_instance"];
                if (sceneMgr == null)
                {
                    // SceneMgr not initialized yet - try alternative paths
                    sceneMgr = image["SceneMgr"];
                    if (sceneMgr == null)
                    {
                        System.Diagnostics.Debug.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] SceneMgr is null");
                        return null;
                    }
                }
                
                // This regularly throws a "Only part of a ReadProcessMemory or WriteProcessMemory request was completed"
                // exception right after a scene change
                // Because this happens pretty frequently, and pollutes the logs quite a bit, for this call only we work with a 
                // try/catch
                var mode = Utils.TryGetField(sceneMgr, "m_mode");
                if (mode == null)
                {
                    // Try alternate path - sometimes mode is in a different location
                    mode = Utils.TryGetField(sceneMgr, "m_Mode");
                    if (mode == null)
                    {
                        // Try getting prevMode as fallback
                        mode = Utils.TryGetField(sceneMgr, "m_prevMode");
                        if (mode == null)
                        {
                            System.Diagnostics.Debug.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] All mode fields are null");
                            return null;
                        }
                    }
                }

                var sceneEnum = (SceneModeEnum)mode;
                System.Diagnostics.Debug.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Scene mode: {sceneEnum}");
                return sceneEnum;
            }
            catch (Exception ex)
            {
                // Log the exception
                System.Diagnostics.Debug.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Exception reading scene: {ex.Message}");
                return null;
            }
        }

        public static int? ReadMercenariesIsSelectingTreasures(HearthstoneImage image)
        {
            if (ReadSceneMode(image) != SceneModeEnum.LETTUCE_MAP)
            {
                return null;
            }

            var sceneDisplay = image["SceneMgr"]?["s_instance"]?["m_scene"]?["m_sceneDisplay", false];
            // Don't throw an exception if the field is missing - this can happen when the scene is not fully initialized yet
            var isSelectingTreasure = sceneDisplay?["m_waitingForTreasureSelection", false] ?? false;
            if (!isSelectingTreasure) 
            { 
                return null; 
            }

            return sceneDisplay["m_selectedTreasureChoices"];
        }
    }
}
