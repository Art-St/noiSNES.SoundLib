using System.Buffers.Binary;
using noiSNESs.SoundLib;
using Xunit;

namespace noiSNESs.SoundLib.Tests;

public class WavTests
{
    [Fact]
    public void OpenWavFile_Pcm8Bit_ConvertsUnsignedSamplesToSigned16Bit()
    {
        byte[] wav = WavTestData.CreatePcm(8, [0, 128, 255]);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal((ushort)8, header.BitsPerSample);
        Assert.Equal(new short[] { short.MinValue, 0, 32512 }, samples);
    }

    [Fact]
    public void OpenWavFile_Pcm16Bit_PreservesSamples()
    {
        short[] expected = [short.MinValue, -1, 0, 1, short.MaxValue];
        byte[] wav = WavTestData.CreatePcm16(expected);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal((ushort)16, header.BitsPerSample);
        Assert.Equal(expected, samples);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(-1, -1)]
    [InlineData(255, 0)]
    [InlineData(256, 1)]
    [InlineData(-256, -1)]
    [InlineData(8388607, 32767)]
    [InlineData(-8388608, -32768)]
    public void OpenWavFile_Pcm24Bit_ConvertsToSigned16Bit(int source, short expected)
    {
        byte[] wav = WavTestData.CreatePcm24(source);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal((ushort)24, header.BitsPerSample);
        Assert.Equal(new short[] { expected }, samples);
    }

    [Fact]
    public void OpenWavFile_Pcm32Bit_ConvertsToSigned16Bit()
    {
        int[] source = [int.MinValue, -65536, -1, 0, 1, 65536, int.MaxValue];
        short[] expected = [short.MinValue, -1, -1, 0, 0, 1, short.MaxValue];
        byte[] wav = WavTestData.CreatePcm32(source);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal((ushort)32, header.BitsPerSample);
        Assert.Equal(expected, samples);
    }

    [Theory]
    [InlineData(-1.0f, short.MinValue)]
    [InlineData(-0.5f, -16384)]
    [InlineData(0.0f, 0)]
    [InlineData(0.5f, 16384)]
    [InlineData(1.0f, short.MaxValue)]
    [InlineData(2.0f, short.MaxValue)]
    [InlineData(-2.0f, short.MinValue)]
    public void OpenWavFile_Float32_NormalizesAndClamps(float source, short expected)
    {
        byte[] wav = WavTestData.CreateFloat32(source);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal((ushort)32, header.BitsPerSample);
        Assert.Equal(new short[] { expected }, samples);
    }

    [Fact]
    public void OpenWavFile_Float32_NaNBecomesZero()
    {
        byte[] wav = WavTestData.CreateFloat32(float.NaN);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal(new short[] { 0 }, samples);
    }

    [Theory]
    [InlineData(-1.0, short.MinValue)]
    [InlineData(-0.5, -16384)]
    [InlineData(0.0, 0)]
    [InlineData(0.5, 16384)]
    [InlineData(1.0, short.MaxValue)]
    public void OpenWavFile_Float64_NormalizesSamples(double source, short expected)
    {
        byte[] wav = WavTestData.CreateFloat64(source);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal((ushort)64, header.BitsPerSample);
        Assert.Equal(new short[] { expected }, samples);
    }

    [Fact]
    public void OpenWavFile_StereoPcm16_DownmixesByAveragingChannels()
    {
        short[] interleaved = [10000, 20000, -10000, 20000, short.MinValue, short.MaxValue];
        short[] expected = [15000, 5000, 0];
        byte[] wav = WavTestData.CreatePcm16(interleaved, channels: 2);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal((ushort)2, header.Channels);
        Assert.Equal(expected, samples);
        Assert.Contains("downmixed", header.InvalidHeaderMessage);
    }

    [Fact]
    public void OpenWavFile_ExtensiblePcm16_IsRecognized()
    {
        byte[] wav = WavTestData.CreateExtensible(
            subFormat: WavTestData.PcmSubFormat,
            bitsPerSample: 16,
            validBitsPerSample: 16,
            sampleData: WavTestData.Pcm16Data(-1234, 0, 2345));

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal((ushort)Constants.Formats.ExtensibleFormat, header.AudioFormat);
        Assert.Equal(new short[] { -1234, 0, 2345 }, samples);
    }

    [Fact]
    public void OpenWavFile_ExtensibleFloat32_IsRecognized()
    {
        byte[] wav = WavTestData.CreateExtensible(
            subFormat: WavTestData.FloatSubFormat,
            bitsPerSample: 32,
            validBitsPerSample: 32,
            sampleData: WavTestData.Float32Data(-0.5f, 0.0f, 0.5f));

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal(new short[] { -16384, 0, 16384 }, samples);
    }

    [Fact]
    public void OpenWavFile_ChunksCanAppearInDifferentOrder_AndUnknownChunksAreSkipped()
    {
        byte[] format = WavTestData.CreateFormatChunk(1, 16, channels: 1);
        byte[] audio = WavTestData.Pcm16Data(1234, -2345);
        byte[] wav = WavTestData.CreateWave(
            ("JUNK", [0x42]),
            ("data", audio),
            ("fmt ", format));

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.True(header.ValidHeader, header.InvalidHeaderMessage);
        Assert.Equal(new short[] { 1234, -2345 }, samples);
    }

    [Fact]
    public void OpenWavFile_InvalidRiffIdentifier_ReturnsInvalidHeader()
    {
        byte[] wav = WavTestData.CreatePcm(8, [128]);
        wav[0] = (byte)'X';

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.False(header.ValidHeader);
        Assert.Empty(samples);
        Assert.Contains("RIFF", header.InvalidHeaderMessage);
    }

    [Fact]
    public void OpenWavFile_TruncatedRiff_ReturnsInvalidHeader()
    {
        byte[] wav = WavTestData.CreatePcm(8, [128]);
        Array.Resize(ref wav, wav.Length - 1);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.False(header.ValidHeader);
        Assert.Empty(samples);
    }

    [Fact]
    public void OpenWavFile_UnsupportedEncoding_ReturnsInvalidHeader()
    {
        byte[] format = WavTestData.CreateFormatChunk(6, 16, channels: 1);
        byte[] wav = WavTestData.CreateWave(("fmt ", format), ("data", [128]));

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.False(header.ValidHeader);
        Assert.Empty(samples);
        Assert.Contains("Only PCM and IEEE", header.InvalidHeaderMessage);
    }

    [Fact]
    public void OpenWavFile_IncompleteSampleFrame_ReturnsInvalidHeader()
    {
        byte[] wav = WavTestData.CreatePcm(16, [0x00, 0x01, 0x02]);

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.False(header.ValidHeader);
        Assert.Empty(samples);
        Assert.Contains("complete sample frames", header.InvalidHeaderMessage);
    }

    [Fact]
    public void OpenWavFile_InvalidBlockAlignment_ReturnsInvalidHeader()
    {
        byte[] format = WavTestData.CreateFormatChunk(1, 16, channels: 1);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(12), 1);
        byte[] wav = WavTestData.CreateWave(("fmt ", format), ("data", [0, 0]));

        var header = Brr.OpenWavFile(wav, out short[] samples);

        Assert.False(header.ValidHeader);
        Assert.Empty(samples);
        Assert.Contains("block alignment", header.InvalidHeaderMessage);
    }
}
