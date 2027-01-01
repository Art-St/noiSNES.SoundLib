namespace noiSNESs.SoundLib.Models;

public class BrrEncoderOptions
{
    public double AmplAdjust { get; set; } = 1.0; // Adjusting amplitude
    public double Ratio { get; set; } = 1.0; // Resampling factor (range (0..4]) 
    public int LoopAddress { get; set; } = -1; //
    public ushort TargetSamplerate { get; set; } = 0; // Output sample rate (0 = don't change)
    public bool FixLoopEn { get; set; } = false; // True if fixed loop is activated
    public ushort TruncateLen { get; set; } = 0; // Point at which input wave will be truncated (if = 0, input wave is not truncated)
    public bool TrebleBoost { get; set; } = false; // True to boost the treble in the output BRR
    public bool WrapEn { get; set; } = true; // Enable wrapping (encoded sample would not be compatible with old SPC players)
    public Enums.ResampleTypes ResampleType { get; set; } = Enums.ResampleTypes.Linear; // Resampling type (n = nearest neighbour, l = linear, c = cubic, s = sine, b = bandlimited)
    public bool[] FirEn { get; set; } = [ true, true, true, true ]; // Which BRR filters are enabled
    public string ErrorMessage { get; set; } = string.Empty;
}