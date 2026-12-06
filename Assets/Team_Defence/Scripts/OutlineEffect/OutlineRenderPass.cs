using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class OutlineRenderPass : ScriptableRenderPass
{
    private const string ProfilerTag = "Render Outline";

    private Material m_OutlineMaterial;
    private Color m_OutlineColor;
    private float m_OutlineWidth;
    private int m_DownSampleScale;
    private int m_BlurIterations;
    private float m_BlurSpread;

    public Renderer[] OutlineObjects;

    private class PassData
    {
        public Material outlineMaterial;
        public Color outlineColor;
        public float outlineWidth;
        public int blurIterations;
        public float blurSpread;
        public List<Renderer> outlineObjects;
        public TextureHandle outlineColorTex;
        public TextureHandle blurTex;
        public TextureHandle blurTempTex;
        public TextureHandle cameraColorTex;
        public TextureHandle finalTex;
    }

    public OutlineRenderPass(Material outlineMaterial)
    {
        m_OutlineMaterial = outlineMaterial;
        renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
    }

    public void Setup(Color outlineColor, float outlineWidth, int downSampleScale, int blurIterations, float blurSpread)
    {
        m_OutlineColor = outlineColor;
        m_OutlineWidth = outlineWidth;
        m_DownSampleScale = downSampleScale;
        m_BlurIterations = blurIterations;
        m_BlurSpread = blurSpread;
    }

    // ---------------------------------------------------------------------
    // Compatibility Mode (non Render Graph) path
    // ---------------------------------------------------------------------
    private static readonly int OutlineColorTexId = Shader.PropertyToID("_OutlineColorTex");
    private static readonly int BlurTexId = Shader.PropertyToID("_BlurTex");
    private static readonly int BlurSizeId = Shader.PropertyToID("_BlurSize");
    private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
    private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");

    private RTHandle m_OutlineColorHandle;
    private RTHandle m_BlurHandle;
    private RTHandle m_BlurTempHandle;
    private RTHandle m_FinalHandle;

    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        // Keep the camera descriptor so XR textures stay Tex2DArray with one slice per eye.
        RenderTextureDescriptor desc = renderingData.cameraData.cameraTargetDescriptor;
        desc.depthBufferBits = 0;
        desc.msaaSamples = 1;

        RenderingUtils.ReAllocateHandleIfNeeded(ref m_OutlineColorHandle, desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_OutlineColorRT");
        RenderingUtils.ReAllocateHandleIfNeeded(ref m_FinalHandle, desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_OutlineFinalRT");

        RenderTextureDescriptor blurDesc = desc;
        blurDesc.width = Mathf.Max(1, desc.width >> m_DownSampleScale);
        blurDesc.height = Mathf.Max(1, desc.height >> m_DownSampleScale);

        RenderingUtils.ReAllocateHandleIfNeeded(ref m_BlurHandle, blurDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_BlurRT");
        RenderingUtils.ReAllocateHandleIfNeeded(ref m_BlurTempHandle, blurDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_BlurTempRT");
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        if (OutlineObjects == null || OutlineObjects.Length == 0 || m_OutlineMaterial == null)
        {
            return;
        }

        RTHandle cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
        if (cameraColor == null || cameraColor.rt == null || m_FinalHandle?.rt == null)
        {
            return;
        }

        CommandBuffer cmd = CommandBufferPool.Get(ProfilerTag);

        RenderOutline(cmd, m_OutlineMaterial, m_OutlineColor, m_OutlineWidth, m_BlurIterations, m_BlurSpread,
            OutlineObjects, m_OutlineColorHandle, m_BlurHandle, m_BlurTempHandle,
            cameraColor, m_FinalHandle);

        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }

    public void Dispose()
    {
        m_OutlineColorHandle?.Release();
        m_BlurHandle?.Release();
        m_BlurTempHandle?.Release();
        m_FinalHandle?.Release();
    }

    private static void RenderOutline(CommandBuffer cmd, Material material, Color outlineColor, float outlineWidth,
        int blurIterations, float blurSpread, IList<Renderer> renderers,
        RTHandle outlineColorTex, RTHandle blurTex, RTHandle blurTempTex, RTHandle cameraColorTex, RTHandle finalTex)
    {
        material.SetColor(OutlineColorId, outlineColor);
        material.SetFloat(OutlineWidthId, outlineWidth);

        // depthSlice -1 binds all XR eye slices so single pass instanced draws into both eyes.
        CoreUtils.SetRenderTarget(cmd, outlineColorTex, ClearFlag.Color, Color.clear, 0, CubemapFace.Unknown, -1);
        for (int i = 0; i < renderers.Count; ++i)
        {
            if (renderers[i] != null)
            {
                cmd.DrawRenderer(renderers[i], material, 0, 0);
            }
        }

        Blitter.BlitCameraTexture(cmd, outlineColorTex, blurTex);

        for (int i = 0; i < blurIterations; ++i)
        {
            material.SetFloat(BlurSizeId, 1.0f + i * blurSpread);
            Blitter.BlitCameraTexture(cmd, blurTex, blurTempTex, material, 1);
            Blitter.BlitCameraTexture(cmd, blurTempTex, blurTex, material, 2);
        }

        cmd.SetGlobalTexture(OutlineColorTexId, outlineColorTex);
        cmd.SetGlobalTexture(BlurTexId, blurTex);

        Blitter.BlitCameraTexture(cmd, cameraColorTex, finalTex, material, 3);
        Blitter.BlitCameraTexture(cmd, finalTex, cameraColorTex);
    }

    // ---------------------------------------------------------------------
    // Render Graph path
    // ---------------------------------------------------------------------
    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        if (OutlineObjects == null || OutlineObjects.Length == 0 || m_OutlineMaterial == null)
        {
            return;
        }

        var resourceData = frameData.Get<UniversalResourceData>();
        var cameraData = frameData.Get<UniversalCameraData>();

        var desc = cameraData.cameraTargetDescriptor;
        desc.depthBufferBits = 0;
        desc.msaaSamples = 1;

        TextureHandle outlineColorTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_OutlineColorRT", true, FilterMode.Bilinear);
        TextureHandle finalTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_OutlineFinalRT", false, FilterMode.Bilinear);

        var blurDesc = desc;
        blurDesc.width = Mathf.Max(1, desc.width >> m_DownSampleScale);
        blurDesc.height = Mathf.Max(1, desc.height >> m_DownSampleScale);

        TextureHandle blurTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, blurDesc, "_BlurRT", false, FilterMode.Bilinear);
        TextureHandle blurTempTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, blurDesc, "_BlurTempRT", false, FilterMode.Bilinear);

        using (var builder = renderGraph.AddUnsafePass<PassData>(ProfilerTag, out var passData))
        {
            passData.outlineMaterial = m_OutlineMaterial;
            passData.outlineColor = m_OutlineColor;
            passData.outlineWidth = m_OutlineWidth;
            passData.blurIterations = m_BlurIterations;
            passData.blurSpread = m_BlurSpread;
            passData.outlineObjects = new List<Renderer>(OutlineObjects);
            passData.outlineColorTex = outlineColorTex;
            passData.blurTex = blurTex;
            passData.blurTempTex = blurTempTex;
            passData.cameraColorTex = resourceData.cameraColor;
            passData.finalTex = finalTex;

            builder.UseTexture(outlineColorTex, AccessFlags.Write);
            builder.UseTexture(blurTex, AccessFlags.ReadWrite);
            builder.UseTexture(blurTempTex, AccessFlags.ReadWrite);
            builder.UseTexture(finalTex, AccessFlags.Write);
            builder.UseTexture(resourceData.cameraColor, AccessFlags.ReadWrite);

            builder.AllowPassCulling(false);

            builder.SetRenderFunc((PassData data, UnsafeGraphContext ctx) =>
            {
                CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(ctx.cmd);

                RenderOutline(cmd, data.outlineMaterial, data.outlineColor, data.outlineWidth, data.blurIterations, data.blurSpread,
                    data.outlineObjects, data.outlineColorTex, data.blurTex, data.blurTempTex, data.cameraColorTex, data.finalTex);
            });
        }
    }
}