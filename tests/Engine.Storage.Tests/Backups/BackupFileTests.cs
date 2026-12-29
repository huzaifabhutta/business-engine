using System.Text;
using Engine.Storage.Backups;

namespace Engine.Storage.Tests.Backups;

public sealed class BackupFileTests
{
    private const int MegaByte = 1 << 20;
    private static readonly SystemSecretSource Secrets = new();
    private static readonly RecoveryKey Key = RecoveryKey.Create(Secrets);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(MegaByte)]
    [InlineData((3 * MegaByte) + 17)]
    public async Task What_was_encrypted_comes_back_byte_for_byte(int length)
    {
        var content = Content(length);
        Assert.Equal(content, await OpenAsync(await SealAsync(content), Key));
    }

    [Fact]
    public async Task Nobody_can_read_a_backup_without_its_key()
    {
        var content = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("Bilal 0300 0000000 ", 1_000)));
        var file = await SealAsync(content);
        Assert.DoesNotContain("Bilal", Encoding.Latin1.GetString(file), StringComparison.Ordinal);
        Assert.NotEqual(file, await SealAsync(content));
        Assert.Equal("backup.wrong-key", await RefusalAsync(file, RecoveryKey.Create(Secrets)));
    }

    [Fact]
    public async Task Whatever_is_changed_or_missing_is_noticed()
    {
        var file = await SealAsync(Content((2 * MegaByte) + 5));
        var random = new Random(7);
        for (var i = 0; i < 40; i++)
        {
            var place = i < 10 ? i * 4 : random.Next(file.Length);
            var changed = (byte[])file.Clone();
            changed[place] ^= 1;
            Assert.StartsWith("backup.", await RefusalAsync(changed, Key), StringComparison.Ordinal);
            Assert.StartsWith("backup.", await RefusalAsync(file[..place], Key), StringComparison.Ordinal);
        }

        Assert.Equal("backup.incomplete", await RefusalAsync(file[..^1], Key));
        Assert.Equal("backup.changed", await RefusalAsync([.. file, 0], Key));
    }

    [Fact]
    public async Task A_part_that_was_left_out_or_repeated_is_noticed()
    {
        var file = await SealAsync(Content(3 * MegaByte));
        const int start = 8 + 16;
        int Length(int at) => 1 + 4 + BitConverter.ToInt32(file, at + 1) + 16;
        var (first, second) = (Length(start), Length(start + Length(start)));

        Assert.Equal("backup.changed", await RefusalAsync([.. file[..(start + first)], .. file[(start + first + second)..]], Key));
        Assert.Equal("backup.changed", await RefusalAsync([.. file[..(start + first)], .. file[start..]], Key));

        // Without the last part, which holds nothing, all records are there. Still, nobody could know that.
        Assert.Equal("backup.incomplete", await RefusalAsync(file[..^(1 + 4 + 2 + 16)], Key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("SQLite format 3 and much more text than the mark and the salt need")]
    public async Task Another_file_is_not_taken_for_a_backup(string text) =>
        Assert.StartsWith("backup.", await RefusalAsync(Encoding.UTF8.GetBytes(text), Key), StringComparison.Ordinal);

    [Fact]
    public void A_key_can_be_typed_from_paper()
    {
        var text = Key.Text.Reveal();
        Assert.Matches("^([2-9A-Z]{5}-){4}[2-9A-Z]{5}$", text);
        Assert.Equal(text, RecoveryKey.Read(text)!.Text.Reveal());
        Assert.Equal(text, RecoveryKey.Read($"  {text.Replace('-', ' ').ToLowerInvariant()}\n")!.Text.Reveal());
        Assert.NotEqual(text, RecoveryKey.Create(Secrets).Text.Reveal());
        Assert.Equal("***", $"{Key.Text}");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCDE-ABCDE-ABCDE-ABCDE-ABCD")]
    [InlineData("ABCDE-ABCDE-ABCDE-ABCDE-ABCDEF")]
    [InlineData("ABCDE-ABCDE-ABCDE-ABCDE-ABCD0")]
    [InlineData("ABCDE-ABCDE-ABCDE-ABCDE-ABCDİ")]
    public void A_text_that_cannot_be_a_key_is_no_key(string? typed) => Assert.Null(RecoveryKey.Read(typed));

    private static byte[] Content(int length)
    {
        // Half of it can be compressed.
        var bytes = new byte[length];
        new Random(length).NextBytes(bytes.AsSpan(0, length / 2));
        return bytes;
    }

    private static async Task<byte[]> SealAsync(byte[] content)
    {
        using var file = new MemoryStream();
        await BackupFile.WriteAsync(new MemoryStream(content), file, Key, Secrets, Cancel);
        return file.ToArray();
    }

    private static async Task<byte[]> OpenAsync(byte[] file, RecoveryKey key)
    {
        using var content = new MemoryStream();
        await BackupFile.ReadAsync(new MemoryStream(file), content, key, Cancel);
        return content.ToArray();
    }

    private static async Task<string> RefusalAsync(byte[] file, RecoveryKey key) =>
        (await Assert.ThrowsAsync<BackupException>(() => OpenAsync(file, key))).Code;
}
