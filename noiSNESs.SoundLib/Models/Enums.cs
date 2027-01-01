using System.ComponentModel;

namespace noiSNESs.SoundLib.Models;

public class Enums
{
    public enum ResampleTypes
    {
        [Description("nearest-neighbor")]
        Nearest,
        [Description("linear")]
        Linear,
        [Description("cubic")]
        Cubic,
        [Description("sine")]
        Sine,
        [Description("band-limited")]
        BandLimited
    }
}