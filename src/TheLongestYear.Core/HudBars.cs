namespace TheLongestYear.Core;

/// <summary>Where the game's energy and health bars stand (Game1.drawHUD), so the JP box can keep clear of
/// them: they grow upwards with the farmer, and in a short window they reach the box.</summary>
public static class HudBars
{
    private const int EnergyFromRight = 56, HealthFromRight = 112, ShortestBar = 240, ExhaustedMark = 44, Gap = 8;
    private const int FirstEnergy = 270, FirstHealth = 100;
    private const float PixelsPerEnergy = 0.625f;

    /// <summary>The right edge for something whose lowest pixel is <paramref name="bottom"/>: beside the window's
    /// edge, or left of the bars that reach up to it.</summary>
    public static int RightEdge(int width, int height, int bottom, int maxEnergy, int maxHealth, bool healthShown, bool exhausted)
    {
        int energyTop = height - ShortestBar - (int)((maxEnergy - FirstEnergy) * PixelsPerEnergy) - (exhausted ? ExhaustedMark : 0);
        int healthTop = height - ShortestBar - (maxHealth - FirstHealth);
        if (healthShown && (bottom > healthTop || bottom > energyTop)) return width - HealthFromRight - Gap;
        return bottom > energyTop ? width - EnergyFromRight - Gap : width - Gap;
    }
}
