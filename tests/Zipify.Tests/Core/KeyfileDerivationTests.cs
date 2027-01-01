using Zipify.Core.Providers;

namespace Zipify.Tests.Core;

public class KeyfileDerivationTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_keyfile_").FullName;

    private string Key(string name, byte[] bytes)
    {
        var p = Path.Combine(_work, name);
        File.WriteAllBytes(p, bytes);
        return p;
    }

    [Fact]
    public void No_keyfile_returns_the_typed_password_unchanged()
    {
        Assert.Equal("hunter2", KeyfileDerivation.Derive("hunter2", null));
        Assert.Equal("hunter2", KeyfileDerivation.Derive("hunter2", []));
        Assert.Null(KeyfileDerivation.Derive(null, null));
    }

    [Fact]
    public void Keyfile_only_is_a_64_hex_char_deterministic_digest()
    {
        var k = Key("k.bin", [1, 2, 3, 4]);
        var a = KeyfileDerivation.Derive(null, [k]);
        var b = KeyfileDerivation.Derive("", [k]);
        Assert.NotNull(a);
        Assert.Equal(64, a!.Length);
        Assert.Matches("^[0-9a-f]{64}$", a);
        Assert.Equal(a, b); // null vs empty password treated the same
    }

    [Fact]
    public void Password_plus_keyfile_differs_from_either_alone()
    {
        var k = Key("k.bin", [9, 9, 9]);
        var both = KeyfileDerivation.Derive("pw", [k]);
        var keyOnly = KeyfileDerivation.Derive(null, [k]);
        Assert.NotEqual(both, keyOnly);
        Assert.NotEqual("pw", both);
    }

    [Fact]
    public void Keyfile_order_matters()
    {
        var k1 = Key("k1", [1]);
        var k2 = Key("k2", [2]);
        Assert.NotEqual(
            KeyfileDerivation.Derive("pw", [k1, k2]),
            KeyfileDerivation.Derive("pw", [k2, k1]));
    }

    [Fact]
    public void Different_keyfile_contents_give_different_results()
    {
        var k1 = Key("a", [1, 1, 1]);
        var k2 = Key("b", [2, 2, 2]);
        Assert.NotEqual(
            KeyfileDerivation.Derive("pw", [k1]),
            KeyfileDerivation.Derive("pw", [k2]));
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
