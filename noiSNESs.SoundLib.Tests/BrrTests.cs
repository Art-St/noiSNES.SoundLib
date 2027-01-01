using System.Buffers.Binary;
using noiSNESs.SoundLib.Extensions;
using Xunit;

namespace noiSNESs.SoundLib.Tests;

public class BrrTests
{
    [Fact]
    public void DecodeBrr_ZeroBlock_ReturnsSixteenZeroSamples()
    {
        byte[] brr = new byte[9];
        bool looped = true;

        byte[] pcm = Brr.DecodeBrr(brr, ref looped);

        Assert.False(looped);
        Assert.Equal(16 * sizeof(short), pcm.Length);

        for (var i = 0; i < pcm.Length; i += sizeof(short))
            Assert.Equal((short)0, BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i)));
    }

    [Fact]
    public void DecodeBrr_InputNotMultipleOfNine_ReturnsEmpty()
    {
        byte[] brr = new byte[8];
        bool looped = true;

        byte[] pcm = Brr.DecodeBrr(brr, ref looped);

        Assert.False(looped);
        Assert.Empty(pcm);
    }

    [Fact]
    public void DecodeBrr_EndAndLoopFlags_AreReported()
    {
        byte[] brr = new byte[9];
        brr[0] = 0x03;
        bool looped = false;

        byte[] pcm = Brr.DecodeBrr(brr, ref looped);

        Assert.True(looped);
        Assert.Equal(16 * sizeof(short), pcm.Length);
    }

    [Fact]
    public void TruncateBrr_TruncatesToWholeBlocksAndSetsEndFlag()
    {
        byte[] brr = new byte[27];

        byte[] result = Brr.TruncateBrr(brr, 18);

        Assert.Equal(18, result.Length);
        Assert.Equal(0x01, result[9]);
    }

    [Fact]
    public void TruncateBrr_ReturnsCopyWhenNoTruncationIsNeeded()
    {
        byte[] brr = new byte[9];

        byte[] result = Brr.TruncateBrr(brr, 18);

        Assert.Equal(brr, result);
        Assert.NotSame(brr, result);
    }

    [Fact]
    public void GetWavHeader_WritesValidPcm16MonoHeader()
    {
        const int sampleCount = 16;
        const uint sampleRate = 32_000;

        byte[] header = Brr.GetWavHeader(sampleCount, 16, 1, sampleRate).ToArray();

        Assert.Equal(44, header.Length);
        Assert.Equal("RIFF"u8.ToArray(), header[..4]);
        Assert.Equal("WAVE"u8.ToArray(), header[8..12]);
        Assert.Equal("fmt "u8.ToArray(), header[12..16]);
        Assert.Equal("data"u8.ToArray(), header[36..40]);
        Assert.Equal(32u, BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(40)));
        Assert.Equal(32_000u, BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(24)));
    }
}

public class ExtensionTests
{
    [Fact]
    public void SequenceNotEquals_ReturnsFalseForEqualSpans()
    {
        ReadOnlySpan<byte> first = [1, 2, 3];
        ReadOnlySpan<byte> second = [1, 2, 3];

        Assert.False(first.SequenceNotEquals(second));
    }

    [Fact]
    public void SequenceNotEquals_ReturnsTrueForDifferentContents()
    {
        ReadOnlySpan<byte> first = [1, 2, 3];
        ReadOnlySpan<byte> second = [1, 2, 4];

        Assert.True(first.SequenceNotEquals(second));
    }

    [Fact]
    public void SequenceNotEquals_ReturnsTrueForDifferentLengths()
    {
        ReadOnlySpan<byte> first = [1, 2, 3];
        ReadOnlySpan<byte> second = [1, 2];

        Assert.True(first.SequenceNotEquals(second));
    }
}
