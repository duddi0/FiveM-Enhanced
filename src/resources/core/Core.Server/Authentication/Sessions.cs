namespace Core.Server;

internal sealed class Sessions
{
    internal sealed class Entry(string license, string temporaryId)
    {
        internal readonly string License = license;
        internal readonly string TemporaryId = temporaryId;
        internal Identity? Account;
        internal int? Handle;
        internal bool Admitted, Authenticating, Verified;
        internal DateTime NextAttempt;
        internal bool Spawned, Flying, Watching, Frozen, SavingLook;
        internal readonly Core.Shared.TimedAction Action = new();
        internal string Service="";
        internal long NextService,DownSince,NextCall;
        internal string Call="";
        internal int? Responder;
        internal DateTime Custody;
        internal long Home;
        internal Entry? Phone;
        internal bool InCall,Incoming;
        internal long RingUntil;
        internal long MenuVersion,NextSubmit;
        internal HashSet<string> Choices = [];
        internal Guid Ticket;
        internal string Menu="";
        internal bool Processing;
        internal long NextMenu;
        internal int Radio;
        internal long NextRadio;
        internal long NextWaypoint;
        internal long NextDecay;
        internal Task Changes=Task.CompletedTask;
        internal DateTime NextLook;
        internal float[]? Latest;
        internal Task Pending = Task.CompletedTask;
        internal DateTime Deadline = DateTime.UtcNow.AddMinutes(6);
    }

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    internal bool Busy
    {
        get
        {
            lock (_entries) return _entries.Values.Any(e => e.Handle != null || e.Deadline > DateTime.UtcNow);
        }
    }

    internal Entry? Reserve(string license, string temporaryId)
    {
        lock (_entries)
        {
            foreach (var expired in _entries.Values.Where(e => e.Handle == null && e.Deadline <= DateTime.UtcNow).ToArray())
                _entries.Remove(expired.License);
            var entry = new Entry(license, temporaryId);
            return _entries.TryAdd(license, entry) ? entry : null;
        }
    }

    internal bool Bind(string license, string oldId, int handle)
    {
        lock (_entries)
        {
            if (!_entries.TryGetValue(license, out var e) || e.TemporaryId != oldId ||
                e.Handle != null || !e.Admitted || e.Deadline <= DateTime.UtcNow) return false;
            e.Handle = handle;
            return true;
        }
    }

    internal Entry[] Online()
    {
        lock (_entries) return _entries.Values.Where(e => e.Handle != null && e.Account?.Name != null).ToArray();
    }

    internal Entry? Connected(int handle)
    {
        lock (_entries) return _entries.Values.FirstOrDefault(e => e.Handle == handle);
    }

    internal Entry? Find(int handle) => Online().FirstOrDefault(e => e.Handle == handle);
    internal void Release(Entry e)
    {
        lock (_entries)
            if (_entries.GetValueOrDefault(e.License) == e) _entries.Remove(e.License);
    }
}










