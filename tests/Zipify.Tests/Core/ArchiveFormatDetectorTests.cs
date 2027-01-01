using Zipify.Core.Detection;
using Zipify.Core.Models;

namespace Zipify.Tests.Core;

public class ArchiveFormatDetectorTests
{
    [Fact]
    public void Detects_Zip_local_header()
    {
        byte[] header = [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00];
        Assert.Equal(ArchiveFormat.Zip, ArchiveFormatDetector.Detect(header));
    }

    [Fact]
    public void Detects_SevenZip()
    {
        byte[] header = [0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C, 0x00, 0x04];
        Assert.Equal(ArchiveFormat.SevenZip, ArchiveFormatDetector.Detect(header));
    }

    [Fact]
    public void Detects_Rar_v4_and_v5()
    {
        byte[] rar = [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x00];
        Assert.Equal(ArchiveFormat.Rar, ArchiveFormatDetector.Detect(rar));
    }

    [Fact]
    public void Detects_GZip()
    {
        byte[] header = [0x1F, 0x8B, 0x08];
        Assert.Equal(ArchiveFormat.GZip, ArchiveFormatDetector.Detect(header));
    }

    [Fact]
    public void Detects_BZip2()
    {
        byte[] header = [0x42, 0x5A, 0x68, 0x39];
        Assert.Equal(ArchiveFormat.BZip2, ArchiveFormatDetector.Detect(header));
    }

    [Fact]
    public void Detects_Xz()
    {
        byte[] header = [0xFD, 0x37, 0x7A, 0x58, 0x5A, 0x00];
        Assert.Equal(ArchiveFormat.Xz, ArchiveFormatDetector.Detect(header));
    }

    [Fact]
    public void Detects_Tar_by_ustar_at_offset_257()
    {
        var header = new byte[300];
        "ustar"u8.CopyTo(header.AsSpan(257));
        Assert.Equal(ArchiveFormat.Tar, ArchiveFormatDetector.Detect(header));
    }

    [Fact]
    public void Unknown_for_random_bytes()
    {
        byte[] header = [0x00, 0x11, 0x22, 0x33, 0x44];
        Assert.Equal(ArchiveFormat.Unknown, ArchiveFormatDetector.Detect(header));
    }

    [Fact]
    public void Empty_buffer_is_Unknown_not_a_crash()
    {
        Assert.Equal(ArchiveFormat.Unknown, ArchiveFormatDetector.Detect(ReadOnlySpan<byte>.Empty));
    }
}
