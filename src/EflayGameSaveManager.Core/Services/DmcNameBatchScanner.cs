using System.Buffers.Binary;
using System.Text;

namespace EflayGameSaveManager.Core.Services;

// Finds only candidate FName entries; caller must reread each result before using it.
internal sealed class DmcNameBatchScanner(IEnumerable<string> names)
{
    private readonly Dictionary<string, byte[]> _needles = names.Distinct(StringComparer.Ordinal)
        .ToDictionary(name => name, name => Encoding.ASCII.GetBytes(name + "\0"), StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<uint, uint>> _matches = names.Distinct(StringComparer.Ordinal)
        .ToDictionary(name => name, _ => new Dictionary<uint, uint>(), StringComparer.Ordinal);

    internal void Inspect(uint baseAddress, byte[] data)
    {
        var span = data.AsSpan();
        foreach (var (name, needle) in _needles)
        {
            var start = 8;
            while (start <= span.Length - needle.Length)
            {
                var relative = span[start..].IndexOf(needle);
                if (relative < 0) break;
                var offset = start + relative;
                var encoded = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(offset - 8, 4));
                if ((encoded & 1) == 0 && encoded > 0 && encoded < 0x1000000)
                    _matches[name].TryAdd(encoded >> 1, checked(baseAddress + (uint)offset - 8));
                start = offset + 1;
            }
        }
    }

    internal (uint Address, uint Id)? Find(string name)
    {
        var matches = _matches[name];
        if (matches.Count == 0) return null;
        if (matches.Count != 1) throw new InvalidOperationException($"未能唯一定位资源名称 {name}，请进入关卡后重试。");
        var result = matches.Single();
        return (result.Value, result.Key);
    }
}
