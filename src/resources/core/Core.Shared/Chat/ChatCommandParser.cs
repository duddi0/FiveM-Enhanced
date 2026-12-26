using MessagePack;

namespace Core.Shared.Chat;

public static class ChatCommandParser
{
    public static List<string> ParseCommandNames(byte[]? raw)
    {
        var names = new List<string>();
        if (raw is null || raw.Length == 0)
        {
            return names;
        }

        var reader = new MessagePackReader(raw);
        if (reader.NextMessagePackType != MessagePackType.Array)
        {
            return names;
        }

        var count = reader.ReadArrayHeader();
        for (var i = 0; i < count; i++)
        {
            if (reader.NextMessagePackType != MessagePackType.Map)
            {
                reader.Skip();
                continue;
            }

            var mapCount = reader.ReadMapHeader();
            for (var j = 0; j < mapCount; j++)
            {
                var key = reader.NextMessagePackType == MessagePackType.String
                    ? reader.ReadString()
                    : null;

                if (key is null)
                {
                    reader.Skip();
                    reader.Skip();
                    continue;
                }

                if (string.Equals(key, "name", StringComparison.OrdinalIgnoreCase) &&
                    reader.NextMessagePackType == MessagePackType.String)
                {
                    var cmdName = reader.ReadString();
                    if (!string.IsNullOrWhiteSpace(cmdName))
                    {
                        names.Add(cmdName);
                    }
                }
                else
                {
                    reader.Skip();
                }
            }
        }

        return names;
    }
}
