using System.Buffers.Binary;
using System.Security.Cryptography;

namespace EflayGameSaveManager.Core.Services.GamePlugins;

/// <summary>Preserves target-device NFS MW 2005 control records before folder restoration.</summary>
public static class NfsMwControlRestorePlugin
{
    private const int SaveLength = 0xF86C;
    private const int ControlStart = 0xF4CC;
    private const int ControlEnd = 0xF85C;

    public static bool Matches(string gameName) => string.Equals(gameName, "NFS9", StringComparison.OrdinalIgnoreCase);

    public static void MergeFolder(string sourceRoot, string targetRoot, IReadOnlyList<string>? excludes)
    {
        if (!Directory.Exists(sourceRoot) || !Directory.Exists(targetRoot)) return;
        foreach (var source in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceRoot, source);
            var name = Path.GetFileName(source);
            // PC profiles are a file named after its parent; editor backups are not profiles.
            if (!string.Equals(name, Path.GetFileName(Path.GetDirectoryName(source)), StringComparison.OrdinalIgnoreCase)) continue;
            if (SavePathFilter.IsExcluded(name, relative, excludes)) continue;
            var target = Path.Combine(targetRoot, relative);
            if (!File.Exists(target)) continue; // First restore of this profile: no local controls exist.
            var remote = File.ReadAllBytes(source);
            var local = File.ReadAllBytes(target);
            Validate(remote, source);
            Validate(local, target);
            local.AsSpan(ControlStart, ControlEnd - ControlStart).CopyTo(remote.AsSpan(ControlStart));
            NfsMwPersonalSaveEditor.RepairIntegrity(remote, false);
            File.WriteAllBytes(source, remote); // extracted staging only; target has not been changed
        }
    }

    private static void Validate(byte[] bytes, string path)
    {
        bool digest = bytes.Length == SaveLength &&
            CryptographicOperations.FixedTimeEquals(bytes.AsSpan(^16), MD5.HashData(bytes.AsSpan(0x34, bytes.Length - 0x34 - 16)));
        if (!digest || BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4)) != SaveLength ||
            !bytes.AsSpan(0x44, 4).SequenceEqual("Game"u8) ||
            !CryptographicOperations.FixedTimeEquals(bytes.AsSpan(0x34, 16), MD5.HashData(bytes.AsSpan(0x44, 0x4034 - 0x44))) ||
            BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x10, 4)) != NfsMwPersonalSaveEditor.EaCrc32(bytes.AsSpan(0x1c, 8)) ||
            BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x14, 4)) != NfsMwPersonalSaveEditor.EaCrc32(bytes.AsSpan(0x24)) ||
            BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x18, 4)) != NfsMwPersonalSaveEditor.EaCrc32(bytes.AsSpan(0, 0x18)))
            throw new InvalidDataException($"NFS9 存档格式或校验异常，无法安全保留本机按键，已停止恢复：{path}");
    }
}
