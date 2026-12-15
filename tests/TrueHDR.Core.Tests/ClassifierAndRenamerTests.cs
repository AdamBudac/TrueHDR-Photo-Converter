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
    [InlineData("DSC001_SDR.png", "DSC001", false, false, "")]
    [InlineData("DSC001_sdr.png", "DSC001", false, false, "")]
    [InlineData("DSC001-2_SDR.png", "DSC001-2", false, false, "")]
    [InlineData("DSC001_BW.png", "DSC001", false, true, "_BW")]
    [InlineData("DSC001_bw.png", "DSC001", false, true, "_BW")]
    [InlineData("DSC001_BW_SDR.png", "DSC001", false, true, "_BW")]
    [InlineData("DSC001_SDR_BW.png", "DSC001", false, true, "_BW")]
    [InlineData("DSC001_bw_sdr.png", "DSC001", false, true, "_BW")]
    [InlineData("_SDR.png", "_SDR", false, false, "")]
    [InlineData("SDR.png", "SDR", false, false, "")]
    [InlineData("My_SDR_Photo.png", "My_SDR_Photo", false, false, "")]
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
    public void SdrOutputStem_And_GetTargetSuffix_MirrorHdrPositionAndAreIdempotent()
    {
        // GetTargetSuffix matrix (4 combinations x OFF/ON)
        var sdrColor = FileClassifier.Classify(@"C:\x\Photo 01.png");
        var sdrBw = FileClassifier.Classify(@"C:\x\Photo 01_BW.png");
        var hdrColor = FileClassifier.Classify(@"C:\x\Photo 01_HDR.png");
        var hdrBw = FileClassifier.Classify(@"C:\x\Photo 01_BW_HDR.png");

        Assert.Equal("", FileClassifier.GetTargetSuffix(sdrColor, addSdrSuffix: false));
        Assert.Equal("_SDR", FileClassifier.GetTargetSuffix(sdrColor, addSdrSuffix: true));
        Assert.Equal("_BW", FileClassifier.GetTargetSuffix(sdrBw, addSdrSuffix: false));
        Assert.Equal("_BW_SDR", FileClassifier.GetTargetSuffix(sdrBw, addSdrSuffix: true));
        Assert.Equal("_HDR", FileClassifier.GetTargetSuffix(hdrColor, addSdrSuffix: false));
        Assert.Equal("_HDR", FileClassifier.GetTargetSuffix(hdrColor, addSdrSuffix: true));
        Assert.Equal("_BW_HDR", FileClassifier.GetTargetSuffix(hdrBw, addSdrSuffix: false));
        Assert.Equal("_BW_HDR", FileClassifier.GetTargetSuffix(hdrBw, addSdrSuffix: true));

        // SdrOutputStem with addSdrSuffix=false preserves existing stem verbatim
        Assert.EndsWith("Photo 01", FileClassifier.SdrOutputStem(@"C:\x\Photo 01.png", addSdrSuffix: false));
        Assert.EndsWith("Photo 01_BW", FileClassifier.SdrOutputStem(@"C:\x\Photo 01_BW.png", addSdrSuffix: false));
        Assert.EndsWith("Photo 01_SDR", FileClassifier.SdrOutputStem(@"C:\x\Photo 01_SDR.png", addSdrSuffix: false));

        // SdrOutputStem with addSdrSuffix=true places _BW before _SDR and never duplicates _SDR
        Assert.EndsWith("Photo 01_SDR", FileClassifier.SdrOutputStem(@"C:\x\Photo 01.png", addSdrSuffix: true));
        Assert.EndsWith("Photo 01_SDR", FileClassifier.SdrOutputStem(@"C:\x\Photo 01_SDR.png", addSdrSuffix: true));
        Assert.EndsWith("Photo 01_BW_SDR", FileClassifier.SdrOutputStem(@"C:\x\Photo 01_BW.png", addSdrSuffix: true));
        Assert.EndsWith("Photo 01_BW_SDR", FileClassifier.SdrOutputStem(@"C:\x\Photo 01_BW_SDR.png", addSdrSuffix: true));
        Assert.EndsWith("Photo 01_BW_SDR", FileClassifier.SdrOutputStem(@"C:\x\Photo 01_SDR_BW.png", addSdrSuffix: true));
    }

    [Fact]
    public void FindPairedSdrPng_PairsSdrAndBwSdrSuffixedCompanions()
    {
        string[] candidates =
        [
            @"C:\out\Auto 1_SDR.png",
            @"C:\out\Auto 1_BW_SDR.png",
            @"C:\out\Shot_SDR_BW.png",
        ];

        Assert.Equal(@"C:\out\Auto 1_SDR.png", FileClassifier.FindPairedSdrPng(@"C:\out\Auto 1_HDR.png", candidates));
        Assert.Equal(@"C:\out\Auto 1_BW_SDR.png", FileClassifier.FindPairedSdrPng(@"C:\out\Auto 1_BW_HDR.png", candidates));
        Assert.Equal(@"C:\out\Shot_SDR_BW.png", FileClassifier.FindPairedSdrPng(@"C:\out\Shot_HDR_BW.png", candidates));
        Assert.Null(FileClassifier.FindPairedSdrPng(@"C:\out\Shot_HDR.png", candidates)); // B&W SDR must not pair with Color HDR
    }

    [Fact]
    public void RenamePlan_SdrSuffixEnabled_AppendsSdrAndGroupsExistingSdrInputs()
    {
        var files = new[]
        {
            FileClassifier.Classify(@"C:\in\ShotA.png"),
            FileClassifier.Classify(@"C:\in\ShotA_HDR.png"),
            FileClassifier.Classify(@"C:\in\ShotA_BW.png"),
            FileClassifier.Classify(@"C:\in\ShotA_HDR_BW.png"),
        };

        var settings = new AppSettings
        {
            RenameEnabled = true,
            Prefix = "Auto",
            SpaceAfterPrefix = true,
            StartCounter = 23,
            SdrSuffixEnabled = true,
        };
        var plan = FileRenamer.BuildRenamePlan(files, @"C:\in\output", settings);

        Assert.Equal("Auto 23_SDR.png", Path.GetFileName(plan[0].TargetPath));
        Assert.Equal("Auto 23_HDR.png", Path.GetFileName(plan[1].TargetPath));
        Assert.Equal("Auto 23_BW_SDR.png", Path.GetFileName(plan[2].TargetPath));
        Assert.Equal("Auto 23_BW_HDR.png", Path.GetFileName(plan[3].TargetPath));

        // Existing _SDR / _BW_SDR inputs stay in the SAME group as _HDR / _BW_HDR and never double-suffix
        var existingSdrFiles = new[]
        {
            FileClassifier.Classify(@"C:\in\ShotB_SDR.png"),
            FileClassifier.Classify(@"C:\in\ShotB_HDR.png"),
            FileClassifier.Classify(@"C:\in\ShotB_BW_SDR.png"),
            FileClassifier.Classify(@"C:\in\ShotB_BW_HDR.png"),
        };
        var planExistingOn = FileRenamer.BuildRenamePlan(existingSdrFiles, @"C:\in\output", settings);
        Assert.Equal("Auto 23_SDR.png", Path.GetFileName(planExistingOn[0].TargetPath));
        Assert.Equal("Auto 23_HDR.png", Path.GetFileName(planExistingOn[1].TargetPath));
        Assert.Equal("Auto 23_BW_SDR.png", Path.GetFileName(planExistingOn[2].TargetPath));
        Assert.Equal("Auto 23_BW_HDR.png", Path.GetFileName(planExistingOn[3].TargetPath));

        settings.SdrSuffixEnabled = false;
        var planExistingOff = FileRenamer.BuildRenamePlan(existingSdrFiles, @"C:\in\output", settings);
        Assert.Equal("Auto 23.png", Path.GetFileName(planExistingOff[0].TargetPath));
        Assert.Equal("Auto 23_HDR.png", Path.GetFileName(planExistingOff[1].TargetPath));
        Assert.Equal("Auto 23_BW.png", Path.GetFileName(planExistingOff[2].TargetPath));
        Assert.Equal("Auto 23_BW_HDR.png", Path.GetFileName(planExistingOff[3].TargetPath));

        // When RenameEnabled=false and SdrSuffixEnabled=true, copied PNG keeps original filename
        settings.RenameEnabled = false;
        settings.SdrSuffixEnabled = true;
        var planNoRename = FileRenamer.BuildRenamePlan(files, @"C:\in\output", settings);
        Assert.Equal("ShotA.png", Path.GetFileName(planNoRename[0].TargetPath));
        Assert.Equal("ShotA_HDR.png", Path.GetFileName(planNoRename[1].TargetPath));
        Assert.Equal("ShotA_BW.png", Path.GetFileName(planNoRename[2].TargetPath));
        Assert.Equal("ShotA_HDR_BW.png", Path.GetFileName(planNoRename[3].TargetPath));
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

            // 7. Explicit HDR metadata wins over misleading _SDR filename and avoids colliding with paired HDR base
            string fakeSdrPq = Path.Combine(tmp, "Misnamed_SDR.png");
            WriteMinimalPng(fakeSdrPq, [("cICP", [9, 16, 0, 1])]);
            var c8 = FileClassifier.Classify(fakeSdrPq);
            Assert.True(c8.IsHdr);
            Assert.Equal("_HDR", c8.Suffix);
            Assert.Equal("Misnamed_SDR", c8.NormalizedBase);

            // 8. Structured InspectColorInfo notices for non-canonical PNG color spaces vs canonical spaces
            var canonicalHdrInfo = PngMetadataInspector.InspectColorInfo(hdrNoSuffix);
            Assert.Equal((byte)9, canonicalHdrInfo.EffectivePrimaries);
            Assert.Equal((byte)16, canonicalHdrInfo.EffectiveTransfer);
            Assert.Null(canonicalHdrInfo.GetNormalizationNotice(effectiveIsHdr: true));

            var hlgInfo = PngMetadataInspector.InspectColorInfo(hdrBwNoHdrSuffix);
            Assert.Contains("HLG", hlgInfo.GetNormalizationNotice(effectiveIsHdr: true));

            string p3Pq = Path.Combine(tmp, "P3Pq.png");
            WriteMinimalPng(p3Pq, [("cICP", [12, 16, 0, 1])]);
            var p3PqInfo = PngMetadataInspector.InspectColorInfo(p3Pq);
            Assert.True(p3PqInfo.IsHdr);
            Assert.Contains("Display P3 PQ", p3PqInfo.GetNormalizationNotice(effectiveIsHdr: true));

            string p3Sdr = Path.Combine(tmp, "P3Sdr.png");
            WriteMinimalPng(p3Sdr, [("cICP", [12, 13, 0, 1])]);
            var p3SdrInfo = PngMetadataInspector.InspectColorInfo(p3Sdr);
            Assert.False(p3SdrInfo.IsHdr);
            Assert.Contains("Display P3 SDR", p3SdrInfo.GetNormalizationNotice(effectiveIsHdr: false));

            string adobeRgbSdr = Path.Combine(tmp, "AdobeRgb.png");
            WriteMinimalPng(adobeRgbSdr, [("iCCP", BuildIccpPayload("Adobe RGB (1998)", [0, 1, 2, 3]))]);
            var adobeInfo = PngMetadataInspector.InspectColorInfo(adobeRgbSdr);
            Assert.False(adobeInfo.IsHdr);
            Assert.Contains("Adobe RGB", adobeInfo.GetNormalizationNotice(effectiveIsHdr: false));

            var srgbInfo = PngMetadataInspector.InspectColorInfo(fakeHdrSrgb);
            Assert.Null(srgbInfo.GetNormalizationNotice(effectiveIsHdr: false));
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
