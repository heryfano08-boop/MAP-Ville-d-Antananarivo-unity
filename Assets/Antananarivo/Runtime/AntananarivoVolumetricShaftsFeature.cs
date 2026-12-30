using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Antananarivo
{
    public sealed class AntananarivoVolumetricShaftsFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public sealed class Settings
        {
            public Light sun;
            [Range(0f, 1f)] public float intensity = 0.28f;
            [Range(0.5f, 2f)] public float density = 0.92f;
            [Range(0.7f, 1f)] public float decay = 0.96f;
            [Range(0f, 1f)] public float skyThreshold = 0.68f;
            [Range(0f, 0.1f)] public float sampleWeight = 0.012f;
        }

        [SerializeField] private Settings settings = new Settings();
        private Material material;
        private ShaftsPass pass;

        public override void Create()
        {
            if (material == null)
            {
                Shader shader = Shader.Find("Antananarivo/Volumetric Shafts");
                if (shader != null) material = CoreUtils.CreateEngineMaterial(shader);
            }
            pass = new ShaftsPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void SetupRenderPasses(ScriptableRenderer renderer, in RenderingData renderingData)
        {
            if (material != null)
                pass.Setup(renderer.cameraColorTargetHandle, material, settings);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || renderingData.cameraData.cameraType != CameraType.Game ||
                renderingData.cameraData.camera.targetTexture != null)
                return;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            pass?.Dispose();
            CoreUtils.Destroy(material);
            material = null;
        }

        private sealed class ShaftsPass : ScriptableRenderPass
        {
            private RTHandle source;
            private RTHandle temporary;
            private Material material;
            private Settings settings;

            public void Setup(RTHandle cameraColor, Material effectMaterial, Settings effectSettings)
            {
                source = cameraColor;
                material = effectMaterial;
                settings = effectSettings;
            }

            public override void OnCameraSetup(CommandBuffer commandBuffer, ref RenderingData renderingData)
            {
                RenderTextureDescriptor descriptor = renderingData.cameraData.cameraTargetDescriptor;
                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = 1;
                RenderingUtils.ReAllocateIfNeeded(ref temporary, descriptor, FilterMode.Bilinear,
                    TextureWrapMode.Clamp, name: "_AntananarivoShaftsTexture");
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (source == null || temporary == null || material == null)
                    return;
                Light sun = settings.sun != null ? settings.sun : RenderSettings.sun;
                if (sun == null)
                    return;

                Camera camera = renderingData.cameraData.camera;
                Vector3 sunScreenPosition = camera.WorldToViewportPoint(
                    camera.transform.position - sun.transform.forward * 1000f);
                if (sunScreenPosition.z <= 0f || sunScreenPosition.x < -0.5f || sunScreenPosition.x > 1.5f ||
                    sunScreenPosition.y < -0.5f || sunScreenPosition.y > 1.5f)
                    return;

                material.SetVector("_SunPosition", new Vector4(sunScreenPosition.x, sunScreenPosition.y, 0f, 0f));
                material.SetFloat("_ShaftIntensity", settings.intensity);
                material.SetFloat("_ShaftDensity", settings.density);
                material.SetFloat("_ShaftDecay", settings.decay);
                material.SetFloat("_SkyThreshold", settings.skyThreshold);
                material.SetFloat("_SampleWeight", settings.sampleWeight);

                CommandBuffer commandBuffer = CommandBufferPool.Get("Antananarivo volumetric shafts");
                Blitter.BlitCameraTexture(commandBuffer, source, temporary, material, 0);
                Blitter.BlitCameraTexture(commandBuffer, temporary, source);
                context.ExecuteCommandBuffer(commandBuffer);
                CommandBufferPool.Release(commandBuffer);
            }

            public void Dispose()
            {
                temporary?.Release();
                temporary = null;
            }
        }
    }
}
