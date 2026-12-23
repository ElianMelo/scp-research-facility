using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// What an interference does to the operator's own eyes: their whole view, with everything already in
/// it (glass, vapour, the room melting), goes through the ScreenHaze shader before the lens effects.
/// It is a pass this component adds to its own camera and only while something is wrong with the eyes,
/// so it costs nothing the rest of the time. ControlRoomAnomalyFx sets the material's levels.
/// </summary>
[RequireComponent(typeof(Camera))]
public class OperatorSight : MonoBehaviour
{
    [SerializeField] Material look;

    Camera eye;
    Material own;
    SightPass pass;

    public Material Look => own != null ? own : look != null ? own = new Material(look) : null;

    /// <summary>Whether anything is wrong with them now.</summary>
    public bool Troubled { get; set; }

    public void Configure(Material material) => look = material;

    void Awake()
    {
        eye = GetComponent<Camera>();
        pass = new SightPass();
    }

    void OnEnable() => RenderPipelineManager.beginCameraRendering += OnCamera;
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnCamera;

    void OnDestroy()
    {
        if (own != null) Destroy(own);
    }

    void OnCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!Troubled || camera != eye || Look == null) return;
        pass.Material = own;
        camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    sealed class SightPass : ScriptableRenderPass
    {
        public Material Material;

        public SightPass()
        {
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var targets = frame.Get<UniversalResourceData>();
            if (Material == null || targets.isActiveTargetBackBuffer) return;
            var from = targets.activeColorTexture;
            var shape = graph.GetTextureDesc(from);
            shape.name = "_OperatorSight";
            shape.clearBuffer = false;
            shape.msaaSamples = MSAASamples.None;
            var to = graph.CreateTexture(shape);
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(from, to, Material, 0), "Operator sight");
            targets.cameraColor = to;
        }
    }
}
