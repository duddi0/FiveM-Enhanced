namespace Core.Shared;

public static class HudMetrics
{
    public static int Percent(float value) =>
        float.IsFinite(value) ? (int)MathF.Round(Math.Clamp(value, 0, 100)) : 0;

    // GTA V's GET_PLAYER_SPRINT_STAMINA_REMAINING returns 0 when rested and 100 when exhausted.
    public static int Stamina(float sprintUsed) => Percent(100f - sprintUsed);

    public static string Parachute(bool freefall, int state, int landingType, bool equipped)
    {
        if (freefall) return "Freefall";
        if (landingType != -1) return "Landing";
        return state switch
        {
            1 => "Opening",
            2 => "Open",
            3 => "Freefall",
            0 => "Ready",
            _ => equipped ? "Ready" : "None"
        };
    }

    public static int Speed(float metresPerSecond) =>
        float.IsFinite(metresPerSecond) ? Math.Max(0, (int)MathF.Round(metresPerSecond * 3.6f)) : 0;

    public static int? Altitude(float heightAboveGround, int vehicleClass)
    {
        if (!float.IsFinite(heightAboveGround)) return null;
        return heightAboveGround >= 2.5f || vehicleClass is 15 or 16
            ? (int)MathF.Round(Math.Max(0, heightAboveGround))
            : null;
    }

    public static float Stress(float previous, int damage, bool shooting, int speed, float seconds)
    {
        var rate = shooting ? 12 : speed >= 150 ? 2 : -0.6f;
        return Math.Clamp(previous + Math.Max(0, damage) * .5f + rate * seconds, 0, 100);
    }

    public static float Harness(float previous, float bodyLoss, bool buckled) =>
        buckled ? Math.Clamp(previous - Math.Max(0, bodyLoss) * .15f, 0, 100) : previous;

    public static bool HasBelt(int vehicleClass) =>
        vehicleClass is >= 0 and <= 22 and not (8 or 13 or 14 or 21);

    public static bool ValidChannel(int channel) => channel is >= 0 and <= 99;
}
