using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Antananarivo
{
    [RequireComponent(typeof(Volume))]
    public sealed class AntananarivoCinematicVolume : MonoBehaviour
    {
        public Transform focusTarget;
        private DepthOfField depthOfField;

        private void Awake()
        {
            Volume volume = GetComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;

            ColorAdjustments grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.value = 0.15f;
            grade.contrast.value = 12f;
            grade.colorFilter.value = new Color(1f, 0.89f, 0.78f);

            SplitToning split = profile.Add<SplitToning>(true);
            split.shadows.value = new Color(0.58f, 0.69f, 1f);
            split.highlights.value = new Color(1f, 0.72f, 0.48f);
            split.balance.value = 8f;

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1.15f;
            bloom.intensity.value = 0.28f;

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.17f;
            vignette.smoothness.value = 0.72f;

            depthOfField = profile.Add<DepthOfField>(true);
            depthOfField.mode.value = DepthOfFieldMode.Gaussian;
            depthOfField.gaussianStart.value = 22f;
            depthOfField.gaussianEnd.value = 75f;
            depthOfField.gaussianMaxRadius.value = 1.1f;
            depthOfField.focusDistance.value = 12f;

            MotionBlur motionBlur = profile.Add<MotionBlur>(true);
            motionBlur.mode.value = MotionBlurMode.CameraOnly;
            motionBlur.quality.value = MotionBlurQuality.Low;
            motionBlur.intensity.value = 0.12f;
        }

        private void LateUpdate()
        {
            if (focusTarget == null || depthOfField == null || Camera.main == null) return;
            float distance = Vector3.Distance(Camera.main.transform.position, focusTarget.position);
            depthOfField.focusDistance.value = distance;
            depthOfField.gaussianStart.value = Mathf.Max(0f, distance - 2.5f);
            depthOfField.gaussianEnd.value = distance + 16f;
        }

        private void OnDestroy()
        {
            Volume volume = GetComponent<Volume>();
            if (volume != null && volume.sharedProfile != null)
            {
                if (Application.isPlaying) Destroy(volume.sharedProfile);
                else DestroyImmediate(volume.sharedProfile);
            }
        }
    }
}
