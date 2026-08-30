namespace RoTools.Models;

/// <summary>
/// One keyboard key, expressed in both platforms' native vocabularies.
/// Windows needs a virtual-key code (the scan code is derived at runtime with
/// MapVirtualKey); macOS needs a CGKeyCode for the ANSI layout.
/// </summary>
/// <param name="Id">Stable identifier used in settings files.</param>
/// <param name="Display">Label shown in the UI.</param>
/// <param name="WindowsVk">Windows virtual-key code.</param>
/// <param name="MacKeyCode">macOS CGKeyCode (ANSI layout).</param>
/// <param name="Group">Grouping used by the key picker.</param>
public sealed record KeyDefinition(
    string Id,
    string Display,
    ushort WindowsVk,
    ushort MacKeyCode,
    string Group)
{
    public override string ToString() => Display;
}

public static class KeyCatalog
{
    // macOS CGKeyCodes are not alphabetical, so the letters and digits are
    // spelled out rather than generated.
    private static readonly (char Ch, ushort Mac)[] Letters =
    {
        ('a', 0), ('b', 11), ('c', 8), ('d', 2), ('e', 14), ('f', 3), ('g', 5),
        ('h', 4), ('i', 34), ('j', 38), ('k', 40), ('l', 37), ('m', 46),
        ('n', 45), ('o', 31), ('p', 35), ('q', 12), ('r', 15), ('s', 1),
        ('t', 17), ('u', 32), ('v', 9), ('w', 13), ('x', 7), ('y', 16), ('z', 6),
    };

    private static readonly (char Ch, ushort Mac)[] Digits =
    {
        ('0', 29), ('1', 18), ('2', 19), ('3', 20), ('4', 21),
        ('5', 23), ('6', 22), ('7', 26), ('8', 28), ('9', 25),
    };

    public static IReadOnlyList<KeyDefinition> All { get; } = Build();

    private static readonly Dictionary<string, KeyDefinition> ById =
        All.ToDictionary(k => k.Id, StringComparer.OrdinalIgnoreCase);

    public static KeyDefinition Get(string id) =>
        ById.TryGetValue(id, out var k) ? k : ById["x"];

    public static bool TryGet(string id, out KeyDefinition key) => ById.TryGetValue(id, out key!);

    private static List<KeyDefinition> Build()
    {
        var list = new List<KeyDefinition>();

        foreach (var (ch, mac) in Letters)
            list.Add(new KeyDefinition(ch.ToString(), char.ToUpperInvariant(ch).ToString(),
                (ushort)(0x41 + (ch - 'a')), mac, "Letters"));

        foreach (var (ch, mac) in Digits)
            list.Add(new KeyDefinition(ch.ToString(), ch.ToString(),
                (ushort)(0x30 + (ch - '0')), mac, "Digits"));

        list.AddRange(new[]
        {
            new KeyDefinition("space",     "Space",       0x20, 49,  "Common"),
            new KeyDefinition("enter",     "Enter",       0x0D, 36,  "Common"),
            new KeyDefinition("tab",       "Tab",         0x09, 48,  "Common"),
            new KeyDefinition("escape",    "Esc",         0x1B, 53,  "Common"),
            new KeyDefinition("backspace", "Backspace",   0x08, 51,  "Common"),
            new KeyDefinition("shift",     "Shift",       0x10, 56,  "Modifiers"),
            new KeyDefinition("ctrl",      "Ctrl",        0x11, 59,  "Modifiers"),
            new KeyDefinition("alt",       "Alt / Option",0x12, 58,  "Modifiers"),
            new KeyDefinition("left",      "Left Arrow",  0x25, 123, "Arrows"),
            new KeyDefinition("up",        "Up Arrow",    0x26, 126, "Arrows"),
            new KeyDefinition("right",     "Right Arrow", 0x27, 124, "Arrows"),
            new KeyDefinition("down",      "Down Arrow",  0x28, 125, "Arrows"),
        });

        ushort[] macFn = { 122, 120, 99, 118, 96, 97, 98, 100, 101, 109, 103, 111 };
        for (var i = 0; i < 12; i++)
            list.Add(new KeyDefinition($"f{i + 1}", $"F{i + 1}",
                (ushort)(0x70 + i), macFn[i], "Function"));

        return list;
    }
}

public enum ClickButton { Left, Right, Middle }
