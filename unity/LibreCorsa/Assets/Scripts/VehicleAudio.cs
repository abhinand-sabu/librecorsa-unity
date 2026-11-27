using System;
using System.Text;
using System.Threading;
using UnityEngine;

namespace LibreCorsa
{
    [RequireComponent(typeof(AudioSource))]
    internal sealed class VehicleAudio : MonoBehaviour
    {
        private const string AudioRoot = "RiseShort/Audio/";
        private const float SourceRate = 48000f;
        private const float TwoPi = 2f * Mathf.PI;
        private const float DefaultMasterVolume = 0.78f;
        private static readonly int[] BandRpms = { 4200, 6200, 8200, 11200 };

        private sealed class LoopBand
        {
            public double NominalRpm = 6000.0;
            public double InverseRpm = 1.0 / 6000.0;
            public float[] Samples;
            public double Phase;
            public int Overlap;

            public float Sample()
            {
                if (Samples == null || Samples.Length < 2)
                    return 0f;
                int len = Samples.Length;
                float value = Read(Phase, len);
                double tail = Phase - (len - Overlap);
                if (Overlap == 0 || tail <= 0.0)
                    return value;
                float t = (float)(tail / Overlap);
                return value + (Read(tail, len) - value) * t;
            }

            public void Advance(double sourceRpm)
            {
                if (Samples == null || Samples.Length < 2)
                    return;
                Phase += sourceRpm * InverseRpm;
                double end = Samples.Length;
                while (Phase >= end)
                    Phase -= end - Overlap;
            }

            private float Read(double p, int len)
            {
                int i = (int)p;
                if (i < 0) i = 0;
                int next = i + 1 < len ? i + 1 : len - 1;
                float frac = (float)(p - i);
                return Samples[i] + (Samples[next] - Samples[i]) * frac;
            }
        }

        private struct ActiveVoice
        {
            public int Slot;
            public int Pos;
            public float Gain;
        }

        private readonly LoopBand[] onBands = new LoopBand[4];
        private readonly LoopBand[] offBands = new LoopBand[4];
        private readonly float[][] oneShots = new float[2][];
        private readonly ActiveVoice[] voices = new ActiveVoice[8];
        private readonly float[] pendingShotGains = new float[2];

        private AudioSource source;
        private AudioClip carrierClip;
        private int sampleRate = 48000;
        private bool recordedEngine;
        private bool ready;

        // Lock-free telemetry targets written on main thread, read on audio thread.
        private float targetMasterVolume = DefaultMasterVolume;
        private float targetRpm = 4000f;
        private float targetThrottle;
        private float targetSpeedMs;
        private float targetScrub;
        private float targetKerb;
        private bool muted;
        private bool paused;
        private int prevGear = int.MinValue;

        // Audio-thread DSP state.
        private float rpm = 4000f;
        private float throttle;
        private float volume;
        private float wind;
        private float scrub;
        private float kerb;
        private float envelopeStep;
        private float pitchStep;
        private float windStep;
        private float kerbStep;
        private float scrubHighStep;
        private float scrubLowStep;
        private float windNoise;
        private float kerbNoise;
        private float scrubHigh;
        private float scrubBand;
        private float scrubLow;
        private float enginePhase;
        private uint rngState = 0x12345678u;

        public bool Muted => muted;

        public void Initialize()
        {
            muted = PlayerPrefs.GetInt("SoundMuted", 0) != 0;
            sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            ConfigureSteps();

            int loadedBands = 0;
            for (int i = 0; i < BandRpms.Length; i++)
            {
                onBands[i] = LoadBand($"engine_on_{BandRpms[i]}", BandRpms[i]);
                offBands[i] = LoadBand($"engine_off_{BandRpms[i]}", BandRpms[i]);
                if (onBands[i].Samples != null && offBands[i].Samples != null)
                    loadedBands++;
            }
            recordedEngine = loadedBands == BandRpms.Length;
            oneShots[0] = LoadWav($"shift_up");
            oneShots[1] = LoadWav($"shift_down");

            for (int i = 0; i < voices.Length; i++)
                voices[i].Slot = -1;

            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.priority = 0;

            carrierClip = AudioClip.Create("LibreCorsaEngineCarrier", sampleRate, 2, sampleRate, false);
            source.clip = carrierClip;
            RefreshVolumeTarget();
            ready = true;
            source.Play();
            Debug.Log($"VehicleAudio ready. Recorded bands: {loadedBands}/{BandRpms.Length}, Output rate: {sampleRate} Hz.");
        }

        public void ResetTelemetry(int gear, float initialRpm)
        {
            prevGear = gear;
            Volatile.Write(ref targetRpm, Mathf.Clamp(initialRpm, 900f, 16000f));
            Volatile.Write(ref targetThrottle, 0f);
            Volatile.Write(ref targetSpeedMs, 0f);
            Volatile.Write(ref targetScrub, 0f);
            Volatile.Write(ref targetKerb, 0f);
        }

        public void UpdateTelemetry(DrivingFrame frame)
        {
            if (!ready)
                return;

            if (prevGear != int.MinValue && frame.Gear != prevGear)
            {
                if (frame.Gear > prevGear)
                    TriggerOneShot(0, 0.72f);
                else if (frame.Gear < prevGear && frame.Gear >= 1)
                    TriggerOneShot(1, 0.75f);
            }
            prevGear = frame.Gear;

            Volatile.Write(ref targetRpm, Mathf.Clamp(frame.Rpm, 900f, 16000f));
            Volatile.Write(ref targetThrottle, Mathf.Clamp01(frame.Throttle));
            Volatile.Write(ref targetSpeedMs, Mathf.Abs(frame.SpeedKmh) / 3.6f);
            Volatile.Write(ref targetScrub, Mathf.Clamp01(frame.TireScrub));
            Volatile.Write(ref targetKerb, Mathf.Clamp01(frame.KerbIntensity));
        }

        public void SetPaused(bool value)
        {
            paused = value;
            RefreshVolumeTarget();
        }

        public bool ToggleMute()
        {
            muted = !muted;
            PlayerPrefs.SetInt("SoundMuted", muted ? 1 : 0);
            RefreshVolumeTarget();
            return muted;
        }

        private void RefreshVolumeTarget()
        {
            Volatile.Write(ref targetMasterVolume, (paused || muted) ? 0f : DefaultMasterVolume);
        }

        private void TriggerOneShot(int slot, float gain)
        {
            if (slot < 0 || slot >= oneShots.Length || oneShots[slot] == null)
                return;
            Volatile.Write(ref pendingShotGains[slot], Mathf.Clamp01(gain));
        }

        private void ConfigureSteps()
        {
            float Step(float time) => 1f - Mathf.Exp(-1f / (time * sampleRate));
            envelopeStep = Step(0.045f);
            pitchStep = Step(0.026f);
            windStep = Step(1f / (TwoPi * 310f));
            kerbStep = Step(1f / (TwoPi * 105f));
            scrubHighStep = Step(1f / (TwoPi * 1450f));
            scrubLowStep = Step(1f / (TwoPi * 370f));
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!ready || channels <= 0)
                return;

            float volumeTarget = Volatile.Read(ref targetMasterVolume);
            float rpmTarget = Volatile.Read(ref targetRpm);
            float throttleTarget = Volatile.Read(ref targetThrottle);
            float speed = Volatile.Read(ref targetSpeedMs);
            float scrubTarget = Volatile.Read(ref targetScrub) * 0.075f;
            float kerbTarget = Volatile.Read(ref targetKerb) * 0.09f;
            float windTarget = Mathf.Clamp01((speed - 4f) / 85f) * 0.05f;
            float rateRatio = SourceRate / sampleRate;

            for (int slot = 0; slot < pendingShotGains.Length; slot++)
            {
                float gain = Interlocked.Exchange(ref pendingShotGains[slot], 0f);
                if (gain <= 0f || oneShots[slot] == null)
                    continue;
                for (int v = 0; v < voices.Length; v++)
                {
                    if (voices[v].Slot >= 0)
                        continue;
                    voices[v] = new ActiveVoice { Slot = slot, Pos = 0, Gain = gain };
                    break;
                }
            }

            int frames = data.Length / channels;
            for (int f = 0; f < frames; f++)
            {
                rpm += (rpmTarget - rpm) * pitchStep;
                throttle += (throttleTarget - throttle) * envelopeStep;
                volume += (volumeTarget - volume) * envelopeStep;
                wind += (windTarget - wind) * envelopeStep;
                scrub += (scrubTarget - scrub) * envelopeStep;
                kerb += (kerbTarget - kerb) * envelopeStep;

                float signal;
                if (recordedEngine)
                {
                    int low = 0;
                    while (low < 2 && rpm >= onBands[low + 1].NominalRpm)
                        low++;
                    int high = low + 1;
                    double rLow = onBands[low].NominalRpm;
                    double rHigh = onBands[high].NominalRpm;
                    float t = rHigh > rLow ? Mathf.Clamp01((float)((rpm - rLow) / (rHigh - rLow))) : 0f;
                    float onSample = onBands[low].Sample();
                    float on = onSample + (onBands[high].Sample() - onSample) * t;
                    float offSample = offBands[low].Sample();
                    float off = offSample + (offBands[high].Sample() - offSample) * t;
                    signal = (off + (on - off) * throttle) * 0.68f;

                    double sourceRpm = rpm * rateRatio;
                    for (int b = 0; b < 4; b++)
                    {
                        onBands[b].Advance(sourceRpm);
                        offBands[b].Advance(sourceRpm);
                    }
                }
                else
                {
                    enginePhase += rpm / (20f * sampleRate);
                    if (enginePhase >= 1f) enginePhase -= 1f;
                    signal = (Mathf.Sin(enginePhase * TwoPi) * 0.4f + Mathf.Sin(enginePhase * TwoPi * 2f) * 0.25f)
                        * (0.25f + 0.35f * throttle);
                }

                rngState = rngState * 1664525u + 1013904223u;
                float white = (rngState >> 8) / 8388608f - 1f;
                windNoise += (white - windNoise) * windStep;
                kerbNoise += (white - kerbNoise) * kerbStep;
                scrubHigh += (white - scrubHigh) * scrubHighStep;
                scrubBand += (scrubHigh - scrubBand) * scrubHighStep;
                scrubLow += (scrubBand - scrubLow) * scrubLowStep;
                signal += windNoise * wind + kerbNoise * kerb + (scrubBand - scrubLow) * scrub;

                for (int v = 0; v < voices.Length; v++)
                {
                    int slot = voices[v].Slot;
                    if (slot < 0)
                        continue;
                    float[] samples = oneShots[slot];
                    int pos = voices[v].Pos;
                    int remaining = samples.Length - 1 - pos;
                    int edgeDist = pos < remaining ? pos : remaining;
                    float edge = edgeDist < 96 ? edgeDist / 96f : 1f;
                    signal += samples[pos] * voices[v].Gain * edge;
                    pos++;
                    if (pos >= samples.Length)
                        voices[v].Slot = -1;
                    else
                        voices[v].Pos = pos;
                }

                float output = CapPeaks(signal * volume);
                int offset = f * channels;
                for (int c = 0; c < channels; c++)
                    data[offset + c] = output;
            }
        }

        private static float CapPeaks(float sample)
        {
            float mag = sample >= 0f ? sample : -sample;
            if (mag <= 0.78f)
                return sample;
            float excess = mag - 0.78f;
            float capped = 0.78f + 0.22f * excess / (0.22f + excess);
            return sample >= 0f ? capped : -capped;
        }

        private static LoopBand LoadBand(string resourceName, double nominalRpm)
        {
            float[] pcm = LoadWav(resourceName);
            var band = new LoopBand
            {
                NominalRpm = Math.Max(1000.0, nominalRpm),
                InverseRpm = 1.0 / Math.Max(1000.0, nominalRpm),
                Samples = pcm
            };
            if (pcm != null && pcm.Length >= 4)
            {
                band.Overlap = Math.Min(720, pcm.Length / 4);
                band.Phase = band.Overlap;
            }
            return band;
        }

        private static float[] LoadWav(string resourceName)
        {
            var asset = Resources.Load<TextAsset>(AudioRoot + resourceName);
            if (asset == null)
                return null;
            return ParseWav16Mono(asset.bytes);
        }

        private static float[] ParseWav16Mono(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 44)
                return null;
            if (Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
                return null;

            int riffSize = BitConverter.ToInt32(bytes, 4);
            int end = Math.Min(bytes.Length, riffSize + 8);
            bool validFmt = false;
            int pos = 12;
            while (pos <= end - 8)
            {
                string id = Encoding.ASCII.GetString(bytes, pos, 4);
                int chunkSize = BitConverter.ToInt32(bytes, pos + 4);
                pos += 8;
                if (chunkSize < 0 || chunkSize > end - pos)
                    return null;
                if (id == "fmt ")
                {
                    if (chunkSize >= 16)
                    {
                        short audioFormat = BitConverter.ToInt16(bytes, pos);
                        short channels = BitConverter.ToInt16(bytes, pos + 2);
                        short bitsPerSample = BitConverter.ToInt16(bytes, pos + 14);
                        validFmt = audioFormat == 1 && channels == 1 && bitsPerSample == 16;
                    }
                }
                else if (id == "data" && validFmt && chunkSize >= 2)
                {
                    int sampleCount = chunkSize / 2;
                    var pcm = new float[sampleCount];
                    for (int i = 0; i < sampleCount; i++)
                        pcm[i] = BitConverter.ToInt16(bytes, pos + i * 2) / 32768f;
                    return pcm;
                }
                pos += chunkSize + (chunkSize & 1);
            }
            return null;
        }

        private void OnDestroy()
        {
            ready = false;
            if (source != null)
                source.Stop();
            if (carrierClip != null)
                Destroy(carrierClip);
        }
    }
}
