using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using TrueHDR.Core.Models;
using TrueHDR.Core.Services;
using Xunit;

namespace TrueHDR.Core.Tests;

public class ClassifierAndRenamerTests
{
    [Theory]
    [InlineData("DSC001.png", "DSC001", false, false, "")]
    [InlineData("DSC001-2.png", "DSC001-2", false, false, "")]
    [InlineData("DSC001_BW.png", "DSC001", false, true, "_BW")]
    [InlineData("DSC001_bw.png", "DSC001", false, true, "_BW")]
    [InlineData("DSC001_HDR.png", "DSC001", true, false, "_HDR")]
    [InlineData("DSC001_hdr.png", "DSC001", true, false, "_HDR")]
    [InlineData("DSC001-2_HDR.png", "DSC001-2", true, false, "_HDR")]
    [InlineData("DSC001_HDR_BW.png", "DSC001", true, true, "_BW_HDR")]
    [InlineData("DSC001_bw_hdr.png", "DSC001", true, true, "_BW_HDR")]
    public void Classify_ParsesSuffixesAndNormalizedBases(
        string name, string expectedBase, bool isHdr, bool isBw, string suffix)
    {
        var info = FileClassifier.Classify(name);
        Assert.Equal(expectedBase, info.NormalizedBase);
        Assert.Equal(isHdr, info.IsHdr);
        Assert.Equal(isBw, info.IsBw);
        Assert.Equal(suffix, info.Suffix);
    }

    [Fact]
    public void IsSupportedInput_AcceptsPngOnly()
    {
        Assert.True(FileClassifier.IsSupportedInput("photo.png"));
        Assert.True(FileClassifier.IsSupportedInput("photo_HDR.png"));
        Assert.True(FileClassifier.IsSupportedInput("photo_BW_HDR.PNG"));
        Assert.False(FileClassifier.IsSupportedInput("photo.exr"));
        Assert.False(FileClassifier.IsSupportedInput("photo_HDR.exr"));
        Assert.False(FileClassifier.IsSupportedInput("photo_HDR.jpg"));
        Assert.False(FileClassifier.IsSupportedInput("photo_HDR_BW.jpeg"));
        Assert.False(FileClassifier.IsSupportedInput("photo.jpg"));
        Assert.False(FileClassifier.IsSupportedInput("photo_BW.jpeg"));
        Assert.False(FileClassifier.IsSupportedInput("notes.txt"));
    }

    [Fact]
    public void HdrOutputStem_PlacesBwBeforeVariant()
    {
        Assert.EndsWith("Photo 01_HDR-PQ", FileClassifier.HdrOutputStem(@"C:\x\Photo 01_HDR.png", "HDR-PQ"));
        Assert.EndsWith("Photo 01_BW_HDR-GM", FileClassifier.HdrOutputStem(@"C:\x\Photo 01_HDR_BW.png", "HDR-GM"));
        Assert.EndsWith("Photo 01_BW_HDR", FileClassifier.HdrOutputStem(@"C:\x\Photo 01_BW_HDR.png", "HDR"));
    }

    [Fact]
    public void RenamePlan_GroupsCompanionsAndHandlesSpaceAfterPrefix()
    {
        var files = new[]
        {
            FileClassifier.Classify(@"C:\in\ShotA.png"),
            FileClassifier.Classify(@"C:\in\ShotA_HDR.png"),
            FileClassifier.Classify(@"C:\in\ShotA_BW.png"),
            FileClassifier.Classify(@"C:\in\ShotA_HDR_BW.png"),
        };

        var settings = new AppSettings { Prefix = "Auto", SpaceAfterPrefix = true, StartCounter = 23 };
        var plan = FileRenamer.BuildRenamePlan(files, @"C:\in\output", settings);

        Assert.Equal("Auto 23.png", Path.GetFileName(plan[0].TargetPath));
        Assert.Equal("Auto 23_HDR.png", Path.GetFileName(plan[1].TargetPath));
        Assert.Equal("Auto 23_BW.png", Path.GetFileName(plan[2].TargetPath));
        Assert.Equal("Auto 23_BW_HDR.png", Path.GetFileName(plan[3].TargetPath));

        settings.SpaceAfterPrefix = false;
        var planNoSpace = FileRenamer.BuildRenamePlan(files, @"C:\in\output", settings);
        Assert.Equal("Auto23.png", Path.GetFileName(planNoSpace[0].TargetPath));

        settings.Prefix = "Image_";
        settings.SpaceAfterPrefix = true;
        var planUnderscore = FileRenamer.BuildRenamePlan(files, @"C:\in\output", settings);
        Assert.Equal("Image_23.png", Path.GetFileName(planUnderscore[0].TargetPath));
    }

    [Fact]
    public void ZeroFill_MatchesPythonAutoAndManualRules()
    {
        var auto = new AppSettings { ZeroFillEnabled = true, ZeroFillMode = "auto", StartCounter = 1 };
        Assert.Equal(1, FileRenamer.ComputeZeroFillDigits(0, auto));
        Assert.Equal(1, FileRenamer.ComputeZeroFillDigits(1, auto));
        Assert.Equal(1, FileRenamer.ComputeZeroFillDigits(9, auto));
        Assert.Equal(2, FileRenamer.ComputeZeroFillDigits(10, auto));
        Assert.Equal(2, FileRenamer.ComputeZeroFillDigits(99, auto));
        Assert.Equal(3, FileRenamer.ComputeZeroFillDigits(100, auto));

        var highStart = new AppSettings { ZeroFillEnabled = true, ZeroFillMode = "auto", StartCounter = 95 };
        Assert.Equal(2, FileRenamer.ComputeZeroFillDigits(5, highStart));   // 95..99
        Assert.Equal(3, FileRenamer.ComputeZeroFillDigits(6, highStart));   // 95..100

        var manualSmall = new AppSettings { ZeroFillEnabled = true, ZeroFillMode = "manual", ZeroFillDigits = 1, StartCounter = 1 };
        Assert.Equal(3, FileRenamer.ComputeZeroFillDigits(150, manualSmall)); // never truncates

        var manualPad = new AppSettings { ZeroFillEnabled = true, ZeroFillMode = "manual", ZeroFillDigits = 4, StartCounter = 1 };
        Assert.Equal(4, FileRenamer.ComputeZeroFillDigits(1, manualPad));
        Assert.Equal(4, FileRenamer.ComputeZeroFillDigits(0, manualPad));

        // 12-digit 64-bit StartCounter up to 999,999,999,999
        var huge = new AppSettings { ZeroFillEnabled = true, ZeroFillMode = "auto", StartCounter = AppSettings.MaxStartCounter }.Normalize();
        Assert.Equal(999_999_999_999L, huge.StartCounter);
        Assert.Equal(12, FileRenamer.ComputeZeroFillDigits(1, huge));
        Assert.Equal(13, FileRenamer.ComputeZeroFillDigits(2, huge));
    }

    [Fact]
    public void Classify_DetectsHdrFromRealPngMetadataFirstWithFilenameFallbackAndPreservesBw()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"truehdr_meta_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            // 1. HDRFrame-style PQ PNG WITHOUT _HDR in filename -> detected as HDR via cICP (9/16/0/1)
            string hdrNoSuffix = Path.Combine(tmp, "HDRFrame 2026-12-03.png");
            WriteMinimalPng(hdrNoSuffix, [("cICP", [9, 16, 0, 1])]);
            var c1 = FileClassifier.Classify(hdrNoSuffix);
            Assert.True(c1.IsHdr);
            Assert.False(c1.IsBw);
            Assert.Equal("_HDR", c1.Suffix);
            Assert.Equal("HDRFrame 2026-12-03", c1.NormalizedBase);
            Assert.EndsWith("HDRFrame 2026-12-03_HDR-PQ", FileClassifier.HdrOutputStem(hdrNoSuffix, "HDR-PQ"));

            // 2. HDR PNG with _BW in filename (no _HDR) -> preserves Black & White + HDR metadata
            string hdrBwNoHdrSuffix = Path.Combine(tmp, "Monochrome_BW.png");
            WriteMinimalPng(hdrBwNoHdrSuffix, [("cICP", [9, 18, 0, 1])]); // HLG
            var c2 = FileClassifier.Classify(hdrBwNoHdrSuffix);
            Assert.True(c2.IsHdr);
            Assert.True(c2.IsBw);
            Assert.Equal("_BW_HDR", c2.Suffix);
            Assert.Equal("Monochrome", c2.NormalizedBase);
            Assert.EndsWith("Monochrome_BW_HDR-GM-SF", FileClassifier.HdrOutputStem(hdrBwNoHdrSuffix, "HDR-GM-SF"));

            // 3. HDR PNG without cICP, detected via iCCP profile name ("RGB_D65_202_Rel_PeQ")
            string hdrIccpOnly = Path.Combine(tmp, "IccpPq.png");
            WriteMinimalPng(hdrIccpOnly, [("iCCP", BuildIccpPayload("RGB_D65_202_Rel_PeQ", [0, 1, 2, 3]))]);
            var c3 = FileClassifier.Classify(hdrIccpOnly);
            Assert.True(c3.IsHdr);
            Assert.Equal("_HDR", c3.Suffix);

            // 4. HDR PNG detected via cLLI mastering chunk alone
            string hdrClliOnly = Path.Combine(tmp, "ClliOnly.png");
            WriteMinimalPng(hdrClliOnly, [("cLLI", [0, 0, 0x27, 0x10, 0, 0, 0x07, 0xD0])]);
            var c4 = FileClassifier.Classify(hdrClliOnly);
            Assert.True(c4.IsHdr);

            // 5. Explicit SDR sRGB metadata wins over misleading _HDR filename and avoids colliding with paired SDR base
            string fakeHdrSrgb = Path.Combine(tmp, "Misnamed_HDR.png");
            WriteMinimalPng(fakeHdrSrgb, [("sRGB", [0])]);
            var c5 = FileClassifier.Classify(fakeHdrSrgb);
            Assert.False(c5.IsHdr);
            Assert.Equal("", c5.Suffix);
            Assert.Equal("Misnamed_HDR", c5.NormalizedBase);

            // 6. Stripped PNG with NO color metadata falls back cleanly to _HDR filename suffix
            string strippedHdr = Path.Combine(tmp, "Stripped_HDR.png");
            WriteMinimalPng(strippedHdr, []);
            var c6 = FileClassifier.Classify(strippedHdr);
            Assert.True(c6.IsHdr);
            Assert.Equal("_HDR", c6.Suffix);
            Assert.Equal("Stripped", c6.NormalizedBase);

            string strippedSdr = Path.Combine(tmp, "Stripped.png");
            WriteMinimalPng(strippedSdr, []);
            var c7 = FileClassifier.Classify(strippedSdr);
            Assert.False(c7.IsHdr);
            Assert.Equal("", c7.Suffix);
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    private static byte[] BuildIccpPayload(string name, byte[] rawIcc)
    {
        using var ms = new MemoryStream();
        ms.Write(Encoding.Latin1.GetBytes(name));
        ms.WriteByte(0); // null separator
        ms.WriteByte(0); // zlib deflate
        using (var zlib = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true))
            zlib.Write(rawIcc, 0, rawIcc.Length);
        return ms.ToArray();
    }

    private static void WriteMinimalPng(string path, (string Type, byte[] Data)[] extraChunks)
    {
        using var fs = File.Create(path);
        fs.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        // Minimal 1x1 16-bit RGB IHDR
        WriteChunk(fs, "IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 16, 2, 0, 0, 0]);
        foreach (var (type, data) in extraChunks)
            WriteChunk(fs, type, data);
        WriteChunk(fs, "IDAT", [0x78, 0x9C, 0x63, 0x00, 0x00, 0x00, 0x02, 0x00, 0x01]);
        WriteChunk(fs, "IEND", []);
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        Span<byte> lenBuf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(lenBuf, (uint)data.Length);
        s.Write(lenBuf);
        s.Write(Encoding.ASCII.GetBytes(type));
        s.Write(data);
        s.Write([0, 0, 0, 0]); // CRC unused by header inspector
    }
}
