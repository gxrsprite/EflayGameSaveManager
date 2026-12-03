using System.Buffers.Binary;

namespace EflayGameSaveManager.Core.Services;

/// <summary>Code signatures and injected x86 instructions for DmC: Devil May Cry update 2/3.</summary>
public static class DmcTrainerDefinitions
{
    public sealed record Patch(string Id, string Pattern, string Original, string Body);

    private const string SkillFreezeBody = "9C 52 51 53 56 8B 90 D4 07 00 00 85 D2 74 61 8B 8A F0 00 00 00 85 C9 78 57 8B 9A F4 00 00 00 85 DB 78 4D 39 CB 77 49 8B 8A F8 00 00 00 85 C9 78 3F 8B B2 FC 00 00 00 01 F1 70 35 3B 8A F0 00 00 00 75 2D B9 3F 42 0F 00 29 D9 7E 24 8B 9A F0 00 00 00 01 CB 70 1A 01 CE 70 16 89 9A F0 00 00 00 89 B2 FC 00 00 00 C7 82 F4 00 00 00 3F 42 0F 00 5E 5B 59 5A 9D 8B 80 D4 07 00 00";

    // The body includes the overwritten instructions; a jump back is appended at runtime.
    public static IReadOnlyList<Patch> All { get; } =
    [
        new("health", "8B 80 14 06 00 00 C3 33 C0 C3 CC CC", "8B 80 14 06 00 00", "8B 80 14 06 00 00 3D 00 00 40 00 76 0A C7 80 40 08 00 00 80 4F C3 47"),
        new("sss", "8B 80 78 06 00 00 0F 28 C8", "8B 80 78 06 00 00", "8B 80 78 06 00 00 9C 53 3D 00 00 40 00 76 18 8B 98 B8 04 00 00 81 FB 00 00 40 00 76 0A C7 83 40 03 00 00 00 3C 1C 46 5B 9D"),
        new("score", "F3 0F 59 4C 24 24 F3 0F 59 44 24 20 ?? F3", "F3 0F 59 4C 24 24", "9C 53 3D 00 00 40 00 76 18 8B 98 B8 04 00 00 81 FB 00 00 40 00 76 0A C7 83 60 03 00 00 7F 96 18 4B 5B 9D F3 0F 59 4C 24 24"),
        // The following conditional branch remains in the game code, so the body must
        // finish with the original CMP and preserve its flags across the jump back.
        new("red_orbs", "03 48 0C 83 F9 FF 73 13 89 48 0C 8B 4C 24 04 64 89 0D 00 00 00 00", "03 48 0C 83 F9 FF", "3D 00 00 00 00 75 1E 81 38 00 00 00 00 75 16 81 78 04 00 00 00 00 75 0D 83 78 08 00 75 07 C7 40 0C 3F 42 0F 00 03 48 0C 83 F9 FF"),
        // Candidate based on the original trainer's profile accessor. This is not yet validated in gameplay.
        new("skill_freeze", "8B 80 D4 07 00 00 C3 33 C0 C3 CC CC CC CC", "8B 80 D4 07 00 00", SkillFreezeBody),
        new("skill_freeze_script", "8B 80 D4 07 00 00 8B 4C 24 08 89 01 C2 08 00", "8B 80 D4 07 00 00", SkillFreezeBody),
        // The actual body is generated with the currently resolved consumable identities.
        new("items", "8B 48 0C 85 C9 74 04 49", "8B 48 0C 85 C9", "8B 48 0C 85 C9"),
        new("devil_trigger", "8B 89 14 06 00 00 ?? ?? 74 ?? 83", "8B 89 14 06 00 00", "8B 89 14 06 00 00 9C 53 81 F9 00 00 40 00 76 60 8B 59 38 81 FB 00 00 40 00 76 55 8B 5B 68 81 FB 00 00 40 00 76 1A 81 BB 80 00 00 00 00 00 E1 44 72 0E 52 8B 93 80 00 00 00 89 93 84 00 00 00 5A 8B 59 38 81 FB 00 00 40 00 76 25 8B 5B 6C 81 FB 00 00 40 00 76 1A 81 BB 80 00 00 00 00 00 E1 44 72 0E 52 8B 93 80 00 00 00 89 93 88 00 00 00 5A 5B 9D"),
        new("mission_timer", "D9 98 9C 00 00 00 83 ?? ?? F3 0F", "D9 98 9C 00 00 00", "D9 98 9C 00 00 00 C7 80 9C 00 00 00 00 C0 15 44"),
        new("secret_timer", "8B 81 78 06 00 00 5E C3 CC", "8B 81 78 06 00 00", "8B 81 78 06 00 00 53 8B 98 EC 04 00 00 81 FB 00 00 40 00 76 0A C7 83 8C 00 00 00 00 00 00 00 5B"),
        new("one_hit", "0F 2F 86 40 08 00 00 73 02 5E C3", "0F 2F 86 40 08 00 00", "81 BE 40 08 00 00 00 1E C3 47 0F 83 1A 00 00 00 81 BE 40 08 00 00 00 00 00 40 0F 86 0A 00 00 00 C7 86 40 08 00 00 00 00 80 3F 0F 2F 86 40 08 00 00")
    ];

    internal static byte[] CreateOneHitBody(uint playerClass)
    {
        var originalBody = ParseBytes(All.Single(p => p.Id == "one_hit").Body);
        var displaced = ParseBytes(All.Single(p => p.Id == "one_hit").Original);
        if (originalBody.Length < displaced.Length || !originalBody.AsSpan()[^displaced.Length..].SequenceEqual(displaced))
            throw new InvalidOperationException("一击必杀补丁格式不符。");
        var skip = checked((byte)(originalBody.Length - displaced.Length));
        var body = new byte[9 + originalBody.Length];
        body[0] = 0x81; body[1] = 0x7e; body[2] = 0x30; // cmp [esi+0x30], player class
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(3, 4), playerClass);
        body[7] = 0x74; body[8] = skip; // equal -> execute only original instruction
        originalBody.CopyTo(body, 9);
        return body;
    }

    internal static byte[] CreateConsumablesBody(uint vtable, IReadOnlyList<(uint Address, uint NameId)> targets)
    {
        if (targets.Count is < 1 or > 6 || targets.Select(t => t.Address).Distinct().Count() != targets.Count)
            throw new ArgumentException("消耗品计数器无效或重复。", nameof(targets));
        var bytes = new List<byte>();
        void Add32(uint value) => bytes.AddRange(BitConverter.GetBytes(value));
        void Add(params byte[] value) => bytes.AddRange(value);
        var toDone = new List<int>();
        var toWrite = new List<int>();
        void Jump(byte opcode, List<int> patches) { Add(opcode, 0); patches.Add(bytes.Count - 1); }
        Add(0x81, 0x38); Add32(vtable); Jump(0x75, toDone); // cmp [eax], vtable
        Add(0x83, 0x78, 0x08, 0x00); Jump(0x75, toDone); // FName number must be zero
        foreach (var (address, nameId) in targets)
        {
            Add(0x3d); Add32(address); Add(0x75, 0x09); // if address differs, skip name check
            Add(0x81, 0x78, 0x04); Add32(nameId); Jump(0x74, toWrite);
        }
        Jump(0xeb, toDone);
        var writeOffset = bytes.Count;
        Add(0xc7, 0x40, 0x0c, 0x0a, 0x00, 0x00, 0x00); // current count = 10
        var doneOffset = bytes.Count;
        Add(0x8b, 0x48, 0x0c, 0x85, 0xc9); // displaced mov and test
        foreach (var at in toWrite) bytes[at] = checked((byte)(sbyte)(writeOffset - at - 1));
        foreach (var at in toDone) bytes[at] = checked((byte)(sbyte)(doneOffset - at - 1));
        return bytes.ToArray();
    }

    internal static byte[] CreateRedOrbBody(uint address, uint vtable, uint nameId)
    {
        var body = ParseBytes(All.Single(p => p.Id == "red_orbs").Body);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(1, 4), address);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(9, 4), vtable);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(18, 4), nameId);
        return body;
    }

    public static byte[] ParseBytes(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(token => Convert.ToByte(token, 16)).ToArray();

    public static IReadOnlyList<int> FindMatches(ReadOnlySpan<byte> data, string pattern)
    {
        var parts = pattern.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var bytes = parts.Select(p => p == "??" ? (byte?)null : Convert.ToByte(p, 16)).ToArray();
        if (bytes.Length == 0 || bytes.All(b => b is null)) throw new ArgumentException("Empty signature.", nameof(pattern));
        var results = new List<int>();
        for (var i = 0; i <= data.Length - bytes.Length; i++)
        {
            var j = 0;
            while (j < bytes.Length && (bytes[j] is null || bytes[j] == data[i + j])) j++;
            if (j == bytes.Length) results.Add(i);
        }
        return results;
    }

    public static byte[] CreateJump(uint from, uint to, int length = 5)
    {
        if (length < 5) throw new ArgumentOutOfRangeException(nameof(length));
        var result = Enumerable.Repeat((byte)0x90, length).ToArray();
        result[0] = 0xE9;
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(1), unchecked(to - from - 5));
        return result;
    }
}
