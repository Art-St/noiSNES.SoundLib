using System.Buffers.Binary;

namespace noiSNESs.SoundLib.Tests;

internal static partial class WavTestData
{
    public static byte[] PcmSubFormat =>
    [
        0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x10, 0x00,
        0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71
    ];

    public static byte[] FloatSubFormat =>
    [
        0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x10, 0x00,
        0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71
    ];

    public static byte[] CreatePcm(ushort bitsPerSample, byte[] sampleData,
        ushort channels = 1, uint sampleRate = 32_000)
    {
        byte[] format = CreateFormatChunk(1, bitsPerSample, channels, sampleRate);
        return CreateWave(("fmt ", format), ("data", sampleData));
    }

    public static byte[] CreatePcm16(short[] samples, ushort channels = 1)
        => CreatePcm(16, Pcm16Data(samples), channels);

    public static byte[] CreatePcm24(int sample)
    {
        int value = sample & 0x00FF_FFFF;
        byte[] data =
        [
            (byte)value,
            (byte)(value >> 8),
            (byte)(value >> 16)
        ];

        return CreatePcm(24, data);
    }

    public static byte[] CreatePcm32(int[] samples)
    {
        byte[] data = new byte[samples.Length * sizeof(int)];

        for (var i = 0; i < samples.Length; i++)
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(i * sizeof(int)), samples[i]);

        return CreatePcm(32, data);
    }

    public static byte[] CreateFloat32(float sample)
        => CreateFloat32DataFile([sample]);

    public static byte[] CreateFloat64(double sample)
    {
        byte[] data = new byte[sizeof(double)];
        BinaryPrimitives.WriteInt64LittleEndian(data, BitConverter.DoubleToInt64Bits(sample));
        byte[] format = CreateFormatChunk(3, 64, channels: 1);
        return CreateWave(("fmt ", format), ("data", data));
    }

    public static byte[] CreateExtensible(byte[] subFormat, ushort bitsPerSample,
        ushort validBitsPerSample, byte[] sampleData, ushort channels = 1, uint sampleRate = 32_000)
    {
        byte[] format = new byte[40];

        BinaryPrimitives.WriteUInt16LittleEndian(format, 0xFFFE);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(2), channels);
        BinaryPrimitives.WriteUInt32LittleEndian(format.AsSpan(4), sampleRate);

        ushort blockAlign = checked((ushort)(channels * (bitsPerSample / 8)));
        BinaryPrimitives.WriteUInt32LittleEndian(format.AsSpan(8), sampleRate * blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(12), blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(14), bitsPerSample);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(16), 22);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(18), validBitsPerSample);
        subFormat.CopyTo(format, 24);

        return CreateWave(("fmt ", format), ("data", sampleData));
    }

    public static byte[] CreateFormatChunk(ushort formatTag, ushort bitsPerSample,
        ushort channels = 1, uint sampleRate = 32_000)
    {
        byte[] format = new byte[16];
        ushort blockAlign = checked((ushort)(channels * (bitsPerSample / 8)));

        BinaryPrimitives.WriteUInt16LittleEndian(format, formatTag);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(2), channels);
        BinaryPrimitives.WriteUInt32LittleEndian(format.AsSpan(4), sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(format.AsSpan(8), sampleRate * blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(12), blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(14), bitsPerSample);

        return format;
    }

    public static byte[] Pcm16Data(params short[] samples)
    {
        byte[] data = new byte[samples.Length * sizeof(short)];

        for (var i = 0; i < samples.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * sizeof(short)), samples[i]);

        return data;
    }

    public static byte[] Float32Data(params float[] samples)
    {
        byte[] data = new byte[samples.Length * sizeof(float)];

        for (var i = 0; i < samples.Length; i++)
            BinaryPrimitives.WriteInt32LittleEndian(
                data.AsSpan(i * sizeof(float)),
                BitConverter.SingleToInt32Bits(samples[i]));

        return data;
    }

    private static byte[] CreateFloat32DataFile(float[] samples)
    {
        byte[] format = CreateFormatChunk(3, 32, channels: 1);
        return CreateWave(("fmt ", format), ("data", Float32Data(samples)));
    }

    public static byte[] CreateWave(params (string Id, byte[] Data)[] chunks)
    {
        using var stream = new MemoryStream();
        stream.Write("RIFF"u8);
        stream.Write(new byte[4]);
        stream.Write("WAVE"u8);

        foreach (var (id, chunkData) in chunks)
        {
            stream.Write(System.Text.Encoding.ASCII.GetBytes(id));

            Span<byte> size = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)chunkData.Length);
            stream.Write(size);
            stream.Write(chunkData);

            if ((chunkData.Length & 1) != 0)
                stream.WriteByte(0);
        }

        byte[] result = stream.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)(result.Length - 8));
        return result;
    }
}
