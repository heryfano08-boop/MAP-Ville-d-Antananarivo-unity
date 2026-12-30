using UnityEngine;

namespace Antananarivo
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class EngineAudioSynth : MonoBehaviour
    {
        private volatile float rpm = 900f;
        private volatile float load;
        private volatile float pendingImpact;
        private double phaseA;
        private double phaseB;
        private float filteredNoise;
        private float impactEnvelope;
        private uint noiseState = 0xA341316Cu;

        private void Awake()
        {
            AudioSource source = GetComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.minDistance = 4f;
            source.maxDistance = 65f;
            source.dopplerLevel = 0.35f;
            source.loop = true;
            source.clip = AudioClip.Create("Synthesized engine carrier", 256, 1, 22050, false);
            source.Play();
        }

        public void SetEngineLoad(float normalizedSpeed, float throttle, float brake)
        {
            rpm = Mathf.Lerp(900f, 6800f, Mathf.Clamp01(Mathf.Max(normalizedSpeed * 0.8f, throttle * 0.9f)));
            load = Mathf.Clamp01(throttle * 0.72f + brake * 0.18f + normalizedSpeed * 0.1f);
        }

        public void TriggerImpact(float strength)
        {
            pendingImpact = Mathf.Max(pendingImpact, Mathf.Clamp01(strength));
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float sampleRate = AudioSettings.outputSampleRate;
            double frequency = rpm / 60.0 * 2.0;
            double incrementA = 2.0 * System.Math.PI * frequency / sampleRate;
            double incrementB = 2.0 * System.Math.PI * frequency * 1.51 / sampleRate;
            float gain = 0.08f + load * 0.2f;
            impactEnvelope = Mathf.Max(impactEnvelope, pendingImpact);
            pendingImpact = 0f;
            for (int i = 0; i < data.Length; i += channels)
            {
                phaseA += incrementA;
                phaseB += incrementB;
                if (phaseA > System.Math.PI * 2) phaseA -= System.Math.PI * 2;
                if (phaseB > System.Math.PI * 2) phaseB -= System.Math.PI * 2;
                noiseState = noiseState * 1664525u + 1013904223u;
                float white = ((noiseState >> 8) / 8388608f) - 1f;
                filteredNoise += (white - filteredNoise) * 0.045f;
                float engine = (Mathf.Sin((float)phaseA) * 0.65f + Mathf.Sin((float)phaseB) * 0.35f) * gain;
                float impact = white * impactEnvelope * 0.32f;
                impactEnvelope *= 0.9988f;
                float sample = engine + filteredNoise * load * 0.035f + impact;
                for (int channel = 0; channel < channels; channel++)
                    data[i + channel] = sample;
            }
        }
    }
}
