namespace Core.Shared;

public static class CharacterData
{
    public static readonly string[] Labels = ["Father", "Mother", "Face blend", "Skin blend", "Hair", "Hair color", "Eyes", "Nose width", "Jaw width", "Top", "Arms", "Undershirt", "Pants", "Shoes"];
    public static readonly int[] Limits = [20, 20, 10, 10, 75, 63, 31, 20, 20, 200, 100, 99, 99, 75];
    public static int[] Defaults(bool female) => [0, 0, 5, 5, 0, 0, 0, 10, 10, 15, 15, 15, female ? 15 : 14, female ? 35 : 34];
    public static bool Valid(int[]? values) => values?.Length == Limits.Length &&
        values.Select((v,i) => v >= 0 && v <= Limits[i]).All(ok => ok);
    public static bool DryGround(float z, float? water) =>
        float.IsFinite(z) && z is >= -50 and <= 1000 && (water == null || water <= z);

    public static bool Safe(float[]? p) => p is {Length:4} && p.All(float.IsFinite)
        && Math.Abs(p[0]) < 8500 && Math.Abs(p[1]) < 9500 && p[2] is > -50 and < 1500
        && p[3] is >= 0 and <= 360 && (Math.Abs(p[0])+Math.Abs(p[1]) > 1);
}

