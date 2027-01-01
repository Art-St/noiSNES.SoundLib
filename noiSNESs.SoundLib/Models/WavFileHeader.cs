namespace noiSNESs.SoundLib.Models;

public class WavFileHeader
{
    public byte[] ChunkId { get; set; } = []; // Should be 'RIFF'
    public uint ChunkSize { get; set; }
    public byte[] WaveStr { get; set; } = [];// Should be 'WAVE'
    public byte[] Sc1Id { get; set; }  = [];// Should be 'fmt '
    public uint Sc1Size { get; set; } // Should be at least 16
    public ushort AudioFormat { get; set; }  // Should be 1 for PCM
    public ushort Channels { get; set; } // 1 for mono, 2 for stereo, etc
    public uint SampleRate { get; set; }
    public uint ByteRate { get; set; }
    public ushort BlockAlign { get; set; }
    public ushort BitsPerSample { get; set; }

    public uint DataIndex { get; set; }
    public uint DataSize { get; set; }

    public bool ValidHeader { get; set; } = false;
    public string InvalidHeaderMessage { get; set; } = string.Empty;
}