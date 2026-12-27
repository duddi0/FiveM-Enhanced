using System.Numerics;

namespace Core.Shared;

public sealed record Place(string Id, string Label, Vector3 Point, int Duration, int Sprite)
{
    public static readonly Place[] All = [
        new("canteen","Get a meal and water",new(198.4f,-934.6f,30.69f),3500,52),
        new("atm","Use ATM",new(149.9f,-1040.4f,29.37f),500,277),
        new("shop","Shop for supplies",new(25.7f,-1346.7f,29.5f),500,52),
        new("stash","Open storage",new(201.6f,-930.7f,30.69f),500,478),
        new("dealer","Browse dealership",new(-56.5f,-1096.6f,26.42f),500,225),
        new("garage","Legion garage",new(215.5f,-810.2f,30.73f),500,357),
        new("impound","Recover vehicle",new(409.2f,-1623.1f,29.29f),500,67),
        new("fuel","Refuel vehicle",new(265.1f,-1261.3f,29.3f),500,361),
        new("work","Employment desk",new(208.4f,-921.4f,30.69f),500,351),
        new("delivery","Deliver parcel",new(115.9f,-1037.1f,29.3f),2500,478),
        new("taxi","Finish taxi fare",new(895.3f,-179.2f,74.7f),2500,198),
        new("truck","Unload freight",new(1204.8f,-3116.5f,5.5f),5000,477),
        new("mechanic","Service vehicle",new(-337.9f,-136.8f,39.0f),4000,446),
        new("home","Apartment lobby",new(-268.0f,-962.3f,31.22f),500,40),
        new("inside","Apartment door and storage",new(266.1f,-1007.4f,-101.0f),500,40),
        new("bench","Workshop and fence",new(707.0f,-966.9f,30.4f),2500,566),
        new("safe","Force store safe",new(28.8f,-1339.3f,29.5f),30000,156)
    ];

    public bool Near(Vector3 position) => Vector3.DistanceSquared(position, Point) <= 7.84f;
    public static Place? Closest(Vector3 position)
    {
        Place? best = null;
        var bestDist = float.MaxValue;
        foreach (var p in All)
        {
            var dist = Vector3.DistanceSquared(position, p.Point);
            if (dist <= 7.84f && dist < bestDist)
            {
                bestDist = dist;
                best = p;
            }
        }
        return best;
    }
}

public sealed class TimedAction
{
    private Place? _place;
    private long _end;
    private long _next;
    public Place? Current => _place;
    public bool Start(Place place, Vector3 position, long now)
    {
        if (_place != null || now < _next || !place.Near(position)) return false;
        _place = place;
        _end = now + place.Duration;
        _next = now + 500;
        return true;
    }
    public void Cancel() => _place = null;
    public Place? Poll(Vector3? position, long now)
    {
        if (_place == null) return null;
        var place = _place;
        if (position == null || !place.Near(position.Value) || now > _end + 3000) Cancel();
        if (_place == null || now < _end) return null;
        Cancel();
        return place;
    }
}






