namespace noiSNESs.SoundLib;

public static class Constants
{
    public const int BrrChunkSize = 9;
    public const int FirOrder = 15;

    public struct Identifiers
    {
        // RIFF / WAVE identifiers
        public const string Riff = "RIFF";
        public const string Wave = "WAVE";
        public const string FormatChunk = "fmt ";
        public const string DataChunk = "data";

        public static ReadOnlySpan<byte> RiffId => "RIFF"u8;
        public static ReadOnlySpan<byte> WaveId => "WAVE"u8;
        public static ReadOnlySpan<byte> FormatChunkId => "fmt "u8;
        public static ReadOnlySpan<byte> DataChunkId => "data"u8;
    }

    public struct Formats
    {
        // WAV audio formats
        public const ushort PcmFormat = 0x0001;
        public const ushort IeeeFloatFormat = 0x0003;
        public const ushort ExtensibleFormat = 0xFFFE;
    }

    public struct BitDepths
    {
        // Supported PCM bit depths
        public const short Pcm8Bit = 8;
        public const short Pcm16Bit = 16;
        public const short Pcm24Bit = 24;
        public const short Pcm32Bit = 32;
        
        public const ushort UnsignedPcm8Bit = 8;
        public const ushort UnsignedPcm16Bit = 16;
        public const ushort UnsignedPcm24Bit = 24;
        public const ushort UnsignedPcm32Bit = 32;

        // Supported floating-point bit depths
        public const ushort Float32Bit = 32;
        public const ushort Float64Bit = 64;
    }

    public struct FormatStructure
    {
        // RIFF structure
        public const int RiffHeaderSize = 12;
        public const int ChunkHeaderSize = 8;
        public const int MinimumFormatChunkSize = 16;
        public const int ExtensibleFormatChunkSize = 40;
        public const ushort ExtensibleMinimumSize = 22;

        // WAVE_FORMAT_EXTENSIBLE GUID fields
        public const int SubFormatOffset = 24;
        public const int SubFormatSize = 16;
        public const int ValidBitsOffset = 18;
    }

    public struct Pcm
    {
        // PCM conversion
        public const int OutputBitDepth = 16;
        public const int OutputBytesPerSample = sizeof(short);
        public const int Pcm8BitCenter = 128;
        public const int Pcm24BitSignBit = 0x800000;
        public const int Pcm24BitSignExtension = unchecked((int)0xFF000000);

        // Floating-point conversion
        public const double FloatScale = 32768.0;
    }
}
