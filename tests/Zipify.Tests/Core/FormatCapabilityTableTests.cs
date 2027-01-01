using Zipify.Core.Detection;
using Zipify.Core.Models;

namespace Zipify.Tests.Core;

public class FormatCapabilityTableTests
{
    [Fact]
    public void Rar_is_readable_but_never_creatable()
    {
        var caps = FormatCapabilityTable.For(ArchiveFormat.Rar);
        Assert.True(caps.CanRead);
        Assert.False(caps.CanCreate);
    }

    [Fact]
    public void CreatableFormats_excludes_Rar_and_Iso_but_includes_Zip_and_SevenZip()
    {
        var creatable = FormatCapabilityTable.CreatableFormats;
        Assert.DoesNotContain(ArchiveFormat.Rar, creatable);
        Assert.DoesNotContain(ArchiveFormat.Iso, creatable);
        Assert.Contains(ArchiveFormat.Zip, creatable);
        Assert.Contains(ArchiveFormat.SevenZip, creatable);
    }

    [Fact]
    public void Zip_and_SevenZip_support_Aes256()
    {
        Assert.Contains(EncryptionMethod.Aes256, FormatCapabilityTable.For(ArchiveFormat.Zip).SupportedEncryption);
        Assert.Contains(EncryptionMethod.Aes256, FormatCapabilityTable.For(ArchiveFormat.SevenZip).SupportedEncryption);
    }

    [Fact]
    public void Only_SevenZip_advertises_encrypted_headers()
    {
        Assert.True(FormatCapabilityTable.For(ArchiveFormat.SevenZip).SupportsEncryptedHeaders);
        Assert.False(FormatCapabilityTable.For(ArchiveFormat.Zip).SupportsEncryptedHeaders);
    }

    [Fact]
    public void Tar_has_no_encryption()
    {
        var caps = FormatCapabilityTable.For(ArchiveFormat.Tar);
        Assert.False(caps.SupportsEncryption);
        Assert.Empty(caps.SupportedEncryption);
    }
}
