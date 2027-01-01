namespace noiSNESs.SoundLib.Models;

public class BrrEncoderStatistics
{
    public short P1AtLoop { get; set; }
    public short P2AtLoop { get; set; } 
    public byte FilterAtLoop { get; set; }
    public ushort[] FirStats { get; set; } = [0, 0, 0, 0]; // Statistics on BRR filter usage
}