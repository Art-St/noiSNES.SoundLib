using System.Buffers.Binary;
using System.Text;
using noiSNESs.SoundLib.Models;
using noiSNESs.SoundLib.Extensions;

namespace noiSNESs.SoundLib
{
    /// <remarks>
    /// IMPORTANT NOTE: 
    /// This class is a copy, translation and modernization to C# made from the code written by Bregalad in his BRRtools. All the credit from this class goes to him.
    /// Translation performed by noisecross.
    /// Modernization performed by ArtStrange.
    /// </remarks>
    public static class Brr
    {
        public static byte[] DecodeBrr(byte[] brr, ref bool ptrLooped)
        {
            ArgumentNullException.ThrowIfNull(brr);
            
            ptrLooped = false;
            
            var rawSamples = DecodeBrrToInt16(brr, ref ptrLooped);
            var pcmBytes = new byte[rawSamples.Count * sizeof(short)];

            for (var i = 0; i < rawSamples.Count; i++)
                BinaryPrimitives.WriteInt16LittleEndian(pcmBytes.AsSpan(i * sizeof(short)), rawSamples[i]);

            return pcmBytes;
        }

        // Audio playback deliberately does not live in this codec. The decoder returns
        // PCM data; the application can send it to its preferred audio backend.

        private static void GaussFilter(ref List<short> buffer)
        {
            var length = buffer.Count;
            if (length < 2)
                return;

            var prev = (372 + 1304) * buffer[0] + 372 * buffer[1]; // First sample
            for (var i = 1; i < length - 1; ++i)
            {
                var k0 = 372 * (buffer[i - 1] + buffer[i + 1]);
                var k = 1304 * buffer[i];
                buffer[i - 1] = Convert.ToInt16(prev / 2048);
                prev = k0 + k;
            }

            var last = 372 * buffer[length - 2] + (1304 + 372) * buffer[length - 1];
            buffer[length - 2] = Convert.ToInt16(prev / 2048);
            buffer[length - 1] = Convert.ToInt16(last / 2048);
        }

        /// <summary>
        /// Truncates BRR samples
        /// </summary>
        /// <param name="brr"></param>
        /// <param name="newLength"></param>
        /// <returns></returns>
        public static byte[] TruncateBrr(byte[]? brr, int newLength)
        {
            //Make length a product of 9
            newLength = newLength - newLength % 9;

            //Avoid bad input data
            if (brr is null || brr.Length < 9 || newLength < 9)
                return [];

            //Return the same if no truncation needed
            if (brr.Length <= newLength)
                return [.. brr];

            //Truncate and mark last sample as end-of-brr
            var output = brr.Take(newLength).ToArray();
            output[newLength - 9] = Convert.ToByte((output[newLength - 9] & 0x00FC) | Constants.Formats.PcmFormat);
            return output;
        }

        #region Export brr

        private static List<short> DecodeBrrToInt16(byte[] brr, ref bool ptrLooped, bool checkMultiplicity = true)
        {
            ArgumentNullException.ThrowIfNull(brr);
            var rawSamples = new List<short>();

            //Check if size is a multiple of 9
            if (checkMultiplicity && (brr.Length % 9) is not 0)
                return rawSamples;

            int[] prev = [0, 0];
            var decodedSize = 0;

            while (decodedSize + Constants.BrrChunkSize <= brr.Length)
            {
                var flags = brr[decodedSize];
                var chunkEnd = (flags & 1) is not 0;
                var chunkLoop = (flags & 2) is not 0;
                var filter = Convert.ToByte((flags >> 2) & 3);
                var range = Convert.ToByte(flags >> 4);
                var validRange = (range <= 0x0c);

                var s1 = prev[0];
                var s2 = prev[1];

                for (var byteIndex = 0; byteIndex < 8; byteIndex++)
                {
                    var sample1 = (sbyte)brr[decodedSize + 1 + byteIndex];
                    var sample2 = (sbyte)(sample1 << 4);
                    sample1 >>= 4;
                    sample2 >>= 4;

                    for (var nybble = 0; nybble < 2; nybble++)
                    {
                        int output = nybble is not 0 ? sample2 : sample1;
                        output = validRange ? (output << range) >> 1 : output & ~0x7FF;

                        switch (filter)
                        {
                            case 0: // Direct
                                break;

                            case 1: // 15/16
                                output += s1 + ((-s1) >> 4);
                                break;

                            case 2: // 61/32 - 15/16
                                output += (s1 << 1) + ((-((s1 << 1) + s1)) >> 5) - s2 + (s2 >> 4);
                                break;

                            case 3: // 115/64 - 13/16
                                output += (s1 << 1) + ((-(s1 + (s1 << 2) + (s1 << 3))) >> 6) - s2 +
                                          (((s2 << 1) + s2) >> 4);
                                break;
                        }

                        output = Sclip15(Sclamp16(output));

                        s2 = s1;
                        s1 = output;

                        rawSamples.Add(Convert.ToInt16(output << 1));
                    }
                }

                prev[0] = s1;
                prev[1] = s2;

                decodedSize += Constants.BrrChunkSize;

                if (chunkEnd)
                {
                    ptrLooped = chunkLoop;
                    break;
                }
            }

            return rawSamples;
        }

        public static byte[] DecodeBrrToWav(byte[] brr, ref bool ptrLooped, bool addWavHeader = true,
            bool applyGaussFilter = true, short bitWidth = 16, short channels = 1, uint sampleRate = 32000)
        {
            var rawSamples = DecodeBrrToInt16(brr, ref ptrLooped);
            if (rawSamples.Count <= 0)
                return [];

            if (applyGaussFilter)
                GaussFilter(ref rawSamples);

            var pcmBytes = ToPcm16LittleEndian(rawSamples);
            if (!addWavHeader)
                return pcmBytes;

            var wavBytes = Brr.GetWavHeader(rawSamples.Count, 16, 1, sampleRate).ToArray();
            return [.. wavBytes, .. pcmBytes];
        }

        //This process is specific to decode STAR OCEAN samples.
        public static byte[] DecodeSoStreamBrrToWav(ref byte[] brr, ref bool ptrLooped, bool addWavHeader = true,
            bool applyGaussFilter = true, short bitwidth = 16, short channels = 1, uint samplerate = 32000)
        {
            ArgumentNullException.ThrowIfNull(brr);
            ptrLooped = false;
            var rawSamples = new List<short>();

            if (brr.Length < 9)
                return [];

            var nOfBrrBytes = brr[7] + (brr[8] & 0x3F) * 0x0100;
            if (nOfBrrBytes <= 0 || nOfBrrBytes > brr.Length - 9)
                return [];
            brr = brr.Skip(9).ToArray();
            brr = brr.Take(nOfBrrBytes).ToArray();
            nOfBrrBytes = (nOfBrrBytes / 9) * 16;

            while (rawSamples.Count < nOfBrrBytes)
            {
                var startIndex = (rawSamples.Count * 9) / 16;
                rawSamples.AddRange(DecodeBrrToInt16(brr.Skip(startIndex).ToArray(), ref ptrLooped, false));
            }

            if (rawSamples.Count <= 0)
                return [];

            if (applyGaussFilter)
                GaussFilter(ref rawSamples);

            var pcmBytes = ToPcm16LittleEndian(rawSamples);
            if (!addWavHeader)
                return pcmBytes;

            var wavBytes = Brr.GetWavHeader(rawSamples.Count, 16, 1, samplerate).ToArray();
            return [.. wavBytes, .. pcmBytes];
        }

        private static byte[] ToPcm16LittleEndian(IReadOnlyList<short> samples)
        {
            var bytes = new byte[samples.Count * sizeof(short)];
            for (var i = 0; i < samples.Count; i++)
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * sizeof(short)), samples[i]);
            return bytes;
        }

        public static List<byte> GetWavHeader(int nSamples, short bitwidth = 16, short channels = 1,
            uint sampleRate = 32000)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(nSamples);
            if (bitwidth is not Constants.BitDepths.Pcm8Bit && bitwidth is not Constants.BitDepths.Pcm16Bit)
                throw new ArgumentOutOfRangeException(nameof(bitwidth), "Only 8-bit and 16-bit PCM are supported.");
            if (channels <= 0)
                throw new ArgumentOutOfRangeException(nameof(channels));
            if (sampleRate is 0)
                throw new ArgumentOutOfRangeException(nameof(sampleRate));

            var bytesPerSample = bitwidth / 8;
            var blockAlign = checked(bytesPerSample * channels);
            var dataSize = checked((uint)(nSamples * blockAlign));
            var riffSize = checked(36u + dataSize);
            var byteRate = checked(sampleRate * (uint)blockAlign);

            var header = new byte[44];
            Encoding.ASCII.GetBytes(Constants.Identifiers.Riff).CopyTo(header, 0);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), riffSize);
            Encoding.ASCII.GetBytes(Constants.Identifiers.Wave).CopyTo(header, 8);
            Encoding.ASCII.GetBytes(Constants.Identifiers.FormatChunk).CopyTo(header, 12);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(16), 16);
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(20), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(22), (ushort)channels);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(24), sampleRate);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(28), byteRate);
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(32), (ushort)blockAlign);
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(34), (ushort)bitwidth);
            Encoding.ASCII.GetBytes(Constants.Identifiers.DataChunk).CopyTo(header, 36);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40), dataSize);

            return [.. header];
        }

        #endregion

        #region Import Wav as Brr

        public static byte[] EncodeBrr(WavFileHeader header, short[] samples, BrrEncoderOptions options)
        {
            try
            {
                ArgumentNullException.ThrowIfNull(header);
                ArgumentNullException.ThrowIfNull(samples);
                ArgumentNullException.ThrowIfNull(options);
                if (header.BlockAlign is 0 || header.Channels is 0)
                    throw new ArgumentException("The WAV header has an invalid channel count or block alignment.",
                        nameof(header));
                if (samples.Length is 0)
                    return [];

                var output = new List<byte>();

                byte loopFlag = 0x00;
                ushort loopStart = 0;
                uint newLoopsize = 0;

                if (options.LoopAddress >= 0)
                {
                    loopFlag = 0x02; // 0x02 if loop flag is active.
                    loopStart = Convert.ToUInt16(options.LoopAddress);
                }

                var samplesLength = (uint)samples.Length;

                samples = AdjustAmplitudeOfWavSamples(samples, options);

                // Apply resampling if needed
                ApplyResampling(ref samples, ref samplesLength, ref newLoopsize, header.SampleRate, loopStart, options);

                // Apply trebble boost filter (gussian lowpass compensation) if requested by user
                if (options.TrebleBoost)
                    samples = TrebleBoostFilter(samples, samplesLength);

                //Add zeroes at the beginning if the Amount of PCM samples isn't a multiple of 16
                var zeroesToAdd = (16 - (samples.Length % 16)) % 16;
                if (zeroesToAdd is not 0)
                    samples = Enumerable.Repeat((short)0, zeroesToAdd).Concat(samples).ToArray();

                // The encoder now processes the complete, block-aligned buffer. This also
                // keeps the final-block and loop-point tests aligned with the actual data.
                samplesLength = (uint)samples.Length;

                //Begin the actual BRR encoding

                //Initialization needed if any of the first 16 samples isn't zero
                var needsInitialBrrBlock = false;
                if (samples.Length >= 16)
                {
                    for (var i = 0; i < 16 && !needsInitialBrrBlock; ++i)
                        needsInitialBrrBlock |= samples[i] is not 0;
                }
                else
                    needsInitialBrrBlock = true;

                if (needsInitialBrrBlock)
                    output = new List<byte>() { loopFlag, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

                //Encode BRR

                //Set the truncate size
                int truncateLength = options.TruncateLen;
                if (truncateLength is not 0 && output.Count > 0)
                    truncateLength = Math.Max(0, truncateLength - 16);

                if (truncateLength is not 0 && truncateLength != samplesLength)
                    samplesLength = (uint)truncateLength;

                short p1 = 0;
                short p2 = 0;
                BrrEncoderStatistics statistics = new BrrEncoderStatistics();
                for (var n = 0; n < samplesLength; n += 16)
                {
                    var brrChunk = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

                    //Encode BRR block, tell the encoder if we're at loop point (if loop is enabled), and if we're at end point
                    var isLoopPoint = options.FixLoopEn && (n == (samplesLength - newLoopsize));
                    var isEndPoint = n == samplesLength - 16;

                    var samplesToCheck = samples.Skip(n).ToArray();
                    if (samplesToCheck.Length < 16)
                        samplesToCheck = samplesToCheck
                            .Concat(new short[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }).ToArray();

                    AdpcmBlockMash(samplesToCheck, isLoopPoint, isEndPoint, options, statistics, ref p1, ref p2,
                        ref brrChunk);

                    //Set the loop flag if needed
                    brrChunk[0] |= loopFlag;
                    output.AddRange(brrChunk);
                }

                //HACKME recover this
                //    if(fix_loop_en)
                //    {
                //        unsigned int k = samples_length - (initial_block ? new_loopsize - 16 : new_loopsize);
                //        printf("Position of the loop within the BRR sample : %u samples = %u BRR blocks.\n", k, k/16);
                //    }

                //    for(int i=0; i<4; i++)
                //        if (FIRstats[i]>0) printf("Filter %u used on %u blocks.\n", i, FIRstats[i]);
                return output.ToArray();

            }
            catch (Exception ex)
            {
                options.ErrorMessage = ex.Message;
                return[];
            }

        }

        public static WavFileHeader OpenWavFile(string fileName, out short[] wavSampleData)
        {
            try
            {
                return OpenWavFile(File.ReadAllBytes(fileName), out wavSampleData);
            }
            catch (Exception ex) when (
                ex is IOException or
                    UnauthorizedAccessException or
                    ArgumentException)
            {
                wavSampleData = [];
                return InvalidWavHeader($"Error reading WAV file: {ex.Message}");
            }
        }

        public static WavFileHeader OpenWavFile(byte[] inputWavData, out short[] wavSampleData)
        {
            ArgumentNullException.ThrowIfNull(inputWavData);

            wavSampleData = [];

            var header = new WavFileHeader();

            if (inputWavData.Length < 12)
                return InvalidWavHeader("The input file is too small to contain a RIFF/WAVE header.");

            ReadOnlySpan<byte> data = inputWavData;

            if (data[..4].SequenceNotEquals(Constants.Identifiers.RiffId))
                return InvalidWavHeader("Unsupported container: RIFF is missing.");

            if (data.Slice(8, 4).SequenceNotEquals(Constants.Identifiers.WaveId))
                return InvalidWavHeader("Unsupported container: WAVE is missing.");

            var riffSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4));
            var riffEndLong = (long)riffSize + 8;

            if (riffEndLong > data.Length || riffEndLong < 12)
                return InvalidWavHeader("Invalid RIFF chunk size.");

            var riffEnd = (int)riffEndLong;

            header.ChunkId = data[..4].ToArray();
            header.ChunkSize = riffSize;
            header.WaveStr = data.Slice(8, 4).ToArray();

            ReadOnlySpan<byte> formatChunk = [];
            ReadOnlySpan<byte> audioChunk = [];

            var audioOffset = 0;
            var audioSize = 0;

            var offset = 12;

            while (offset <= riffEnd - 8)
            {
                var chunkId = data.Slice(offset, 4);
                var chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(
                    data.Slice(offset + 4, 4));

                offset += 8;

                if (chunkSize > riffEnd - offset)
                    return InvalidWavHeader("A WAV chunk extends beyond the RIFF boundary.");

                var chunkLength = checked((int)chunkSize);
                var chunk = data.Slice(offset, chunkLength);

                if (chunkId.SequenceEqual(Constants.Identifiers.FormatChunkId))
                {
                    if (formatChunk.IsNotEmpty())
                        return InvalidWavHeader("Multiple format chunks are not supported.");

                    formatChunk = chunk;
                    header.Sc1Id = chunkId.ToArray();
                    header.Sc1Size = chunkSize;
                }
                else if (chunkId.SequenceEqual(Constants.Identifiers.DataChunkId))
                {
                    if (audioSize is not 0)
                        return InvalidWavHeader("Multiple data chunks are not supported.");

                    audioChunk = chunk;
                    audioOffset = offset;
                    audioSize = chunkLength;
                }

                offset = checked(offset + chunkLength + (chunkLength & 1));
            }

            if (formatChunk.Length < 16)
                return InvalidWavHeader("The WAV format chunk is missing or incomplete.");

            if (audioSize is 0)
                return InvalidWavHeader("The WAV data chunk is missing or empty.");

            var audioFormat = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk);
            var channels = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk.Slice(2, 2));
            var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(formatChunk.Slice(4, 4));
            var byteRate = BinaryPrimitives.ReadUInt32LittleEndian(formatChunk.Slice(8, 4));
            var blockAlign = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk.Slice(12, 2));
            var bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk.Slice(14, 2));

            var validBitsPerSample = bitsPerSample;

            // WAVE_FORMAT_EXTENSIBLE
            if (audioFormat is Constants.Formats.ExtensibleFormat)
            {
                if (formatChunk.Length < 40)
                    return InvalidWavHeader("The extensible WAV format chunk is incomplete.");

                var extensionSize = BinaryPrimitives.ReadUInt16LittleEndian(
                    formatChunk.Slice(16, 2));

                if (extensionSize < 22)
                    return InvalidWavHeader("Invalid extensible WAV format information.");

                validBitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(
                    formatChunk.Slice(18, 2));

                ReadOnlySpan<byte> subFormat = formatChunk.Slice(24, 16);

                ReadOnlySpan<byte> pcmGuid =
                [
                    0x01, 0x00, 0x00, 0x00,
                    0x00, 0x00,
                    0x10, 0x00,
                    0x80, 0x00,
                    0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71
                ];

                ReadOnlySpan<byte> floatGuid =
                [
                    0x03, 0x00, 0x00, 0x00,
                    0x00, 0x00,
                    0x10, 0x00,
                    0x80, 0x00,
                    0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71
                ];

                if (subFormat.SequenceEqual(pcmGuid))
                    audioFormat = Constants.Formats.PcmFormat;
                else if (subFormat.SequenceEqual(floatGuid))
                    audioFormat = Constants.Formats.IeeeFloatFormat;
                else
                    return InvalidWavHeader("Unsupported extensible WAV subformat.");
            }

            if (channels is 0 || sampleRate is 0 || blockAlign is 0)
                return InvalidWavHeader("Invalid channel count, sample rate or block alignment.");

            if (bitsPerSample is not (Constants.BitDepths.UnsignedPcm8Bit or Constants.BitDepths.UnsignedPcm16Bit
                or Constants.BitDepths.UnsignedPcm24Bit or Constants.BitDepths.Float32Bit
                or Constants.BitDepths.Float64Bit))
                return InvalidWavHeader("Unsupported bit depth.");

            if (audioFormat is 1 && bitsPerSample is Constants.BitDepths.Float64Bit)
                return InvalidWavHeader("64-bit integer PCM is not supported.");

            if (audioFormat is 3 &&
                bitsPerSample is not (Constants.BitDepths.Float32Bit or Constants.BitDepths.Float64Bit))
                return InvalidWavHeader("IEEE floating-point WAV must use 32 or 64 bits.");

            if (audioFormat is not (1 or 3))
                return InvalidWavHeader("Only PCM and IEEE floating-point WAV are supported.");

            if (validBitsPerSample is 0 || validBitsPerSample > bitsPerSample)
                return InvalidWavHeader("Invalid valid-bits-per-sample value.");

            var bytesPerSample = bitsPerSample / 8;

            if (blockAlign != channels * bytesPerSample)
                return InvalidWavHeader("Invalid block alignment.");

            if (byteRate != sampleRate * blockAlign)
                return InvalidWavHeader("Invalid byte rate.");

            if (audioSize % blockAlign is not 0)
                return InvalidWavHeader("The audio data does not contain complete sample frames.");

            header.AudioFormat = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk);
            header.Channels = channels;
            header.SampleRate = sampleRate;
            header.ByteRate = byteRate;
            header.BlockAlign = blockAlign;
            header.BitsPerSample = bitsPerSample;
            header.DataIndex = (uint)audioOffset;
            header.DataSize = (uint)audioSize;
            header.ValidHeader = true;

            var frameCount = audioSize / blockAlign;
            var samples = new short[frameCount];

            for (var frame = 0; frame < frameCount; frame++)
            {
                long mixedSample = 0;

                for (var channel = 0; channel < channels; channel++)
                {
                    var sampleOffset = frame * blockAlign + channel * bytesPerSample;
                    var sampleBytes = audioChunk.Slice(sampleOffset, bytesPerSample);

                    var sample = audioFormat switch
                    {
                        Constants.Formats.PcmFormat => DecodePcmSample(sampleBytes, bitsPerSample, validBitsPerSample),
                        Constants.Formats.IeeeFloatFormat => DecodeFloatSample(sampleBytes, bitsPerSample),
                        _ => 0
                    };

                    mixedSample += sample;
                }

                samples[frame] = (short)Math.Clamp(
                    mixedSample / channels,
                    short.MinValue,
                    short.MaxValue);
            }

            wavSampleData = samples;

            if (channels is not 1)
                header.InvalidHeaderMessage = "Multichannel audio was automatically downmixed to mono.";

            return header;
        }

        #endregion

        #region private functions

        private static int GetBrrPrediction(byte filter, short p1, short p2)
        {
            int p;

            //Different formulas for 4 filters
            switch (filter)
            {
                case 0:
                    return 0;

                case 1:
                    p = p1;
                    p -= p1 >> 4;
                    return p;

                case 2:
                    p = p1 << 1;
                    p += (-(p1 + (p1 << 1))) >> 5;
                    p -= p2;
                    p += p2 >> 4;
                    return p;

                case 3:
                    p = p1 << 1;
                    p += (-(p1 + (p1 << 2) + (p1 << 3))) >> 6;
                    p -= p2;
                    p += (p2 + (p2 << 1)) >> 4;
                    return p;

                default:
                    return 0;
            }
        }

        // Convert a block from PCM to BRR
        // Returns the squared error between original data and encoded data
        // If "is_end_point" is true, the predictions p1/p2 at loop are also used in caluclating the error (depending on filter at loop)
        private static double AdpcmMash(int shiftAmount, byte filter, short[] pcmData, bool write, bool isEndPoint,
            BrrEncoderOptions options, BrrEncoderStatistics statistics, ref short p1, ref short p2, ref byte[] brr)
        {
            var d2 = 0.0;
            var l1 = p1;
            var l2 = p2;
            var step = 1 << shiftAmount;

            int vLin, d, da, dp, c;

            if (pcmData.Length < 16)
                return 0;

            for (var i = 0; i < 16; ++i)
            {
                //Make linear prediction for next sample
                //vlin = (v0 * iCoef[0] + v1 * iCoef[1]) >> 8;
                vLin = GetBrrPrediction(filter, l1, l2) >> 1;
                d = (pcmData[i] >> 1) - vLin; //difference between linear prediction and current sample
                da = Math.Abs(d);

                // Take advantage of wrapping
                if (options.WrapEn && da > 16384 && da < 32768)
                {
                    d = d - 32768 * (d >> 24);
                    //if(write) printf("Caution : Wrapping was used.\n");
                }

                dp = d + (step << 2) + (step >> 2);
                c = 0;
                if (dp > 0)
                {
                    if (step > 1)
                        c = dp / (step / 2);
                    else
                        c = dp * 2;
                    if (c > 15)
                        c = 15;
                }

                c -= 8;
                dp = (c << shiftAmount) >> 1; // quantized estimate of samp - vlin
                // edge case, if caller even wants to use it
                if (shiftAmount > 12)
                    dp = (dp >> 14) & ~0x7FF;
                c &= 0x0f; // mask to 4 bits

                l2 = l1; //shift history */
                l1 = (short)(Sclamp16(vLin + dp) * 2);

                d = pcmData[i] - l1;
                d2 += (double)d * d; // update square-error

                if (write) // If we want output, put it in proper place
                {
                    brr[1 + (i >> 1)] |= ((i & 1) is not 0) ? (byte)c : (byte)(c << 4);
                }
            }

            // Also account for history points when looping is enabled & filters used
            if (!isEndPoint)
                d2 /= 16.0;
            else
            {
                switch (statistics.FilterAtLoop)
                {
                    case 0:
                        d2 /= 16.0;
                        break;

                    case 1: // Filter 1
                        d = l1 - statistics.P1AtLoop;
                        d2 += (double)d * d;
                        d2 /= 17.0;
                        break;

                    default: // Filters 2 & 3
                        d = l1 - statistics.P1AtLoop;
                        d2 += (double)d * d;
                        d = l2 - statistics.P2AtLoop;
                        d2 += (double)d * d;
                        d2 /= 18.0;
                        break;
                }
            }

            // when generating real output, we want to return these
            if (write)
            {
                p1 = l1;
                p2 = l2;

                //Set the end bit if we're on the last block
                brr[0] = Convert.ToByte((shiftAmount << 4) | (filter << 2));
                if (isEndPoint)
                    brr[0] |= 1;
            }

            return d2;
        }

        // Encode a ADPCM block using brute force over filters and shift amounts
        private static void AdpcmBlockMash(short[] pcmData, bool isLoopPoint, bool isEndPoint,
            BrrEncoderOptions options, BrrEncoderStatistics statistics, ref short p1, ref short p2, ref byte[] brr)
        {
            var sMin = byte.MaxValue;
            var kMin = byte.MaxValue;
            var dMin = double.MaxValue;

            for (byte s = 0; s < 13; ++s)
            {
                for (byte k = 0; k < 4; ++k)
                {
                    if (!options.FirEn[k])
                        continue;
                    var d = AdpcmMash(s, k, pcmData, false, isEndPoint, options, statistics, ref p1, ref p2,
                        ref brr);
                    if (d >= dMin)
                        continue;

                    kMin = k; //Memorize the filter, shift values with smaller error
                    dMin = d;
                    sMin = s;
                }
            }

            if (isLoopPoint)
            {
                statistics.FilterAtLoop = kMin;
                statistics.P1AtLoop = p1;
                statistics.P2AtLoop = p2;
            }

            AdpcmMash(sMin, kMin, pcmData, true, isEndPoint, options, statistics, ref p1, ref p2, ref brr);
            statistics.FirStats[kMin]++;
        }

        // This function applies a treble boosting filter that compensates the gauss lowpass filter
        private static short[] TrebleBoostFilter(short[] samples, uint length)
        {
            // Tepples' coefficient multiplied by 0.6 to avoid overflow in most cases
            double[] coefficients =
                [0.912962, -0.16199, -0.0153283, 0.0426783, -0.0372004, 0.023436, -0.0105816, 0.00250474];

            var output = new short[length];

            for (var i = 0; i < length; ++i)
            {
                var acc = samples[i] * coefficients[0];

                for (var k = 7; k > 0; --k)
                {
                    acc += coefficients[k] * ((i + k < length) ? samples[i + k] : samples[length - 1]);
                    acc += coefficients[k] * ((i - k >= 0) ? samples[i - k] : samples[0]);
                }

                output[i] = (short)acc;
            }

            return output;
        }

        private static short[] AdjustAmplitudeOfWavSamples(short[] samples, BrrEncoderOptions options)
        {
            var output = new short[samples.Length];

            for (var i = 0; i < samples.Length; i++)
            {
                var adjustedSample = samples[i] * options.AmplAdjust;

                output[i] = (short)Math.Clamp(
                    (long)Math.Round(adjustedSample),
                    short.MinValue,
                    short.MaxValue);
            }

            return output;
        }

        private static void ApplyResampling(ref short[] samples, ref uint samplesLength, ref uint newLoopSize,
            uint sourceSampleRate, uint loopStart, BrrEncoderOptions options)
        {
            if (samplesLength is 0 || samples.Length is 0)
                throw new ArgumentException("Cannot resample an empty sample buffer.", nameof(samples));
            if (sourceSampleRate is 0)
                throw new ArgumentOutOfRangeException(nameof(sourceSampleRate));
            if (options.Ratio <= 0 || double.IsNaN(options.Ratio) || double.IsInfinity(options.Ratio))
                throw new ArgumentOutOfRangeException(nameof(options), "Resampling ratio must be finite and positive.");

            uint targetLength;

            // Set resample factor if auto samplerate mode
            if (options.TargetSamplerate is not 0)
                targetLength = (samplesLength * options.TargetSamplerate) / sourceSampleRate;
            else
                targetLength = Convert.ToUInt32(samplesLength / options.Ratio);

            if (options.FixLoopEn)
            {
                if (loopStart >= samplesLength)
                    throw new ArgumentOutOfRangeException(nameof(loopStart), "Loop start must be inside the sample.");
                var loopSize = ((samplesLength - loopStart) * targetLength) / samplesLength;
                if (loopSize is 0)
                    throw new InvalidOperationException("The resampled loop is empty.");

                // Adjust resampling
                newLoopSize =
                    ((loopSize + 15) / 16) * 16; // New loopsize is the multiple of 16 that comes after loopsize
                targetLength = (targetLength * newLoopSize) / loopSize;
            }

            if (targetLength is 0 || targetLength > int.MaxValue)
                throw new InvalidOperationException("The requested resampled length is invalid.");

            samples = Resample(samples, samplesLength, targetLength, options);
            samplesLength = targetLength;
        }

        private static short[] Resample(short[] samples, uint samplesLength, uint outLength, BrrEncoderOptions options)
        {
            short[] output;

            if (outLength is 0 || samplesLength is 0)
                throw new ArgumentOutOfRangeException(nameof(outLength));

            var type = options.ResampleType;
            var ratio = (double)samplesLength / outLength;

            switch (type)
            {
                case Enums.ResampleTypes.Linear: // Linear interpolation
                    output = WaveformsInterpolation.LinearInterpolation(samples, ratio, outLength);
                    break;
                case Enums.ResampleTypes.Sine: // Sine interpolation
                    output = WaveformsInterpolation.SineInterpolation(samples, ratio, outLength, samplesLength);
                    break;
                case Enums.ResampleTypes.Cubic: // Cubic interpolation
                    output = WaveformsInterpolation.CubicInterpolation(samples, ratio, outLength,
                        samplesLength);
                    break;
                case Enums.ResampleTypes.BandLimited: // Bandlimited interpolation
                    output = WaveformsInterpolation.BandLimitedInterpolation(samples, ratio, outLength,
                        samplesLength);
                    break;
                case Enums.ResampleTypes.Nearest: // No interpolation
                default: // Undefined
                    output = new short[outLength];
                    for (var i = 0; i < outLength; ++i)
                        output[i] = samples[Convert.ToInt32(Math.Min(Math.Floor(i * ratio), samplesLength - 1))];
                    break;
            }

            return [.. output];
        }

        private static int Sclip15(int x)
        {
            if ((x & 16384) is not 0)
                return x | ~16383;
            else
                return x & 16383;
        }

        private static int Sclamp16(int x)
        {
            if (x > 32767)
                return 32767;

            return (x < -32768) ? -32768 : x;
        }

        private static class WaveformsInterpolation
        {
            public static short[] LinearInterpolation(short[] samples, double ratio, uint outLength)
            {
                // Linear interpolation
                if (samples.Length is 0 || outLength is 0)
                    return [];

                var output = new short[outLength];

                for (var i = 0; i < outLength; ++i)
                {
                    var a = (int)(i * ratio); //Whole part of index
                    var b = i * ratio - a; //Fractional part of index
                    if (a + 1 >= samples.Length)
                        output[i] = samples[Math.Min(a, samples.Length - 1)];
                    else
                        output[i] = Convert.ToInt16((1 - b) * samples[a] + b * samples[a + 1]);
                }


                return output;
            }

            public static short[] SineInterpolation(short[] samples, double ratio, uint outLength, uint samplesLength)
            {
                var output = new short[outLength];

                //Sine interpolation
                for (var i = 0; i < outLength; ++i)
                {
                    var a = (int)(i * ratio);
                    var b = i * ratio - a;
                    var c = (1.0 - Math.Cos(b * Math.PI)) / 2.0;

                    if ((a + 1) == samplesLength)
                        output[i] = samples[a]; //This used only for the last sample
                    else
                        output[i] = Convert.ToInt16((1 - c) * samples[a] + c * samples[a + 1]);
                }

                return output;
            }

            public static short[] CubicInterpolation(short[] samples, double ratio, uint outLength, uint samplesLength)
            {
                var output = new short[outLength];

                //Cubic interpolation
                for (var i = 0; i < outLength; ++i)
                {
                    var a = (int)Math.Min(i * ratio, samplesLength - 1);

                    var s0 = (a is 0) ? samples[0] : samples[a - 1];
                    var s1 = samples[a];
                    var s2 = (a + 1 >= samplesLength) ? samples[samplesLength - 1] : samples[a + 1];
                    var s3 = (a + 2 >= samplesLength) ? samples[samplesLength - 1] : samples[a + 2];

                    var a0 = s3 - s2 - s0 + s1;
                    var a1 = s0 - s1 - a0;
                    var a2 = s2 - s0;
                    var b = i * ratio - a;
                    var b2 = b * b;
                    var b3 = b2 * b;
                    output[i] = Convert.ToInt16(Math.Max(Math.Min(b3 * a0 + b2 * a1 + b * a2 + s1, short.MaxValue),
                        short.MinValue));
                }

                return output;
            }

            public static short[] BandLimitedInterpolation(short[] samples, double ratio, uint outLength,
                uint samplesLength)
            {
                var output = new short[outLength];

                // Bandlimited interpolation

                // Antialisaing pre-filtering
                if (ratio > 1.0)
                {
                    var samplesAntialiased = new short[samplesLength];
                    double[] firCoefs = new double[Constants.FirOrder + 1];

                    // Compute FIR coefficients
                    for (var k = 0; k <= Constants.FirOrder; ++k)
                        firCoefs[k] = SinC(k / ratio) / ratio;

                    // Apply FIR filter to samples
                    for (var i = 0; i < samplesLength; ++i)
                    {
                        var acc = samples[i] * firCoefs[0];
                        for (var k = Constants.FirOrder; k > 0; --k)
                        {
                            acc += firCoefs[k] *
                                   ((i + k < samplesLength) ? samples[i + k] : samples[samplesLength - 1]);
                            acc += firCoefs[k] * ((i - k >= 0) ? samples[i - k] : samples[0]);
                        }

                        samplesAntialiased[i] = (short)acc;
                    }

                    samples = samplesAntialiased;
                }

                // Actual resampling using sinc interpolation
                for (var i = 0; i < outLength; ++i)
                {
                    var a = i * ratio;
                    var acc = 0.0;
                    for (var j = (int)a - Constants.FirOrder; j <= (int)a + Constants.FirOrder; ++j)
                    {
                        short sample;
                        if (j >= 0)
                            if (j < samplesLength)
                                sample = samples[j];
                            else
                                sample = samples[samplesLength - 1];
                        else
                            sample = samples[0];

                        acc += sample * SinC(a - j);
                    }

                    output[i] = (short)acc;
                }

                return output;
            }

            private static double SinC(double x)
            {
                if (x is 0.0)
                    return 1.0;
                else
                    return Math.Sin(Math.PI * x) / (Math.PI * x);
            }
        }

        #endregion

        private static WavFileHeader InvalidWavHeader(string message)
        {
            return new WavFileHeader
            {
                ValidHeader = false,
                InvalidHeaderMessage = message
            };
        }

        private static short DecodePcmSample(
            ReadOnlySpan<byte> sample,
            ushort bitsPerSample,
            ushort validBitsPerSample)
        {
            long value = bitsPerSample switch
            {
                8 => sample[0] - 128,

                16 => BinaryPrimitives.ReadInt16LittleEndian(sample),

                24 => ReadInt24LittleEndian(sample),

                32 => BinaryPrimitives.ReadInt32LittleEndian(sample),

                _ => throw new ArgumentOutOfRangeException(nameof(bitsPerSample))
            };

            // Eight-bit PCM is unsigned; the other supported depths are signed.
            if (bitsPerSample is 8)
            {
                value <<= 8;
                return (short)value;
            }

            // WAVE_FORMAT_EXTENSIBLE stores valid bits left-aligned
            // inside the sample container.
            value >>= bitsPerSample - validBitsPerSample;

            // Convert the remaining precision to signed 16-bit PCM.
            if (validBitsPerSample > 16)
                value >>= validBitsPerSample - 16;
            else if (validBitsPerSample < 16)
                value <<= 16 - validBitsPerSample;

            return (short)Math.Clamp(value, short.MinValue, short.MaxValue);
        }

        private static int ReadInt24LittleEndian(ReadOnlySpan<byte> data)
        {
            var value = data[0] | (data[1] << 8) | (data[2] << 16);

            // Sign extension.
            if ((value & 0x800000) is not 0)
                value |= unchecked((int)0xFF000000);

            return value;
        }

        private static short DecodeFloatSample(
            ReadOnlySpan<byte> sample,
            ushort bitsPerSample)
        {
            var value = bitsPerSample switch
            {
                32 => BitConverter.Int32BitsToSingle(
                    BinaryPrimitives.ReadInt32LittleEndian(sample)),

                64 => BitConverter.Int64BitsToDouble(
                    BinaryPrimitives.ReadInt64LittleEndian(sample)),

                _ => throw new ArgumentOutOfRangeException(nameof(bitsPerSample))
            };

            if (value.IsNaN())
                return 0;

            value = Math.Clamp(value, -1.0, 1.0);

            return (short)Math.Round(
                value * (value < 0 ? 32768.0 : 32767.0),
                MidpointRounding.AwayFromZero);
        }
    }
}