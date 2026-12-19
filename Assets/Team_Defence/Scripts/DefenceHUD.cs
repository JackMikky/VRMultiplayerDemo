using System;
using TMPro;
using UnityEngine;

/// <summary>
/// World-space VR HUD that displays remaining round time and live score,
/// and keeps either the HUD or the result canvas aligned to the player's stereo view.
/// </summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Canvas))]
public sealed class DefenceHUD : MonoBehaviour
{
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Canvas resultCanvas;
    [Tooltip("Defaults to the active MainCamera if left empty.")]
    [SerializeField] private Camera playerCamera;
    [SerializeField, Min(0.5f)] private float distance = 1.5f;

    private Canvas canvas;
    private Camera viewCamera;
    private int displayedSeconds = -1;
    private double displayedScore = double.NaN;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        if (statusText == null)
        {
            Debug.LogError("Defence HUD requires a status text.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        Application.onBeforeRender += AlignToView;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= AlignToView;
        canvas.enabled = false;
        if (resultCanvas != null) resultCanvas.enabled = false;
    }

    private void LateUpdate()
    {
        GameManager game = GameManager.Instance;
        viewCamera = playerCamera != null ? playerCamera : Camera.main;
        bool canRender = viewCamera != null && viewCamera.isActiveAndEnabled;
        canvas.enabled = canRender && game != null && game.IsGameRunning;
        if (resultCanvas != null)
        {
            resultCanvas.worldCamera = viewCamera;
            resultCanvas.enabled = canRender && game != null && game.IsResultScreenVisible;
        }

        if (canvas.enabled)
        {
            int seconds = (int)Math.Ceiling(game.RemainingTimeSeconds);
            double score = game.StageScore;
            // Cache displayed values to avoid rebuilding the TMP text mesh every frame.
            if (seconds != displayedSeconds || score != displayedScore)
            {
                statusText.text = $"Time: {seconds / 60:00}:{seconds % 60:00}\nScore: {score:0.##}";
                displayedSeconds = seconds;
                displayedScore = score;
            }
        }

        AlignToView();
    }

    [BeforeRenderOrder(1000)]
    private void AlignToView()
    {
        bool showResult = resultCanvas != null && resultCanvas.enabled;
        if ((!canvas.enabled && !showResult) || viewCamera == null) return;

        Transform eye = viewCamera.transform;
        float depth = Mathf.Max(distance, viewCamera.nearClipPlane + 0.1f);
        Vector3 bottomLeft = ViewCorner(0, depth, Camera.MonoOrStereoscopicEye.Mono);
        Vector3 topRight = ViewCorner(1, depth, Camera.MonoOrStereoscopicEye.Mono);
        if (viewCamera.stereoEnabled)
        {
            // Stay inside the viewport area visible to both eyes.
            bottomLeft = Vector3.Max(
                ViewCorner(0, depth, Camera.MonoOrStereoscopicEye.Left),
                ViewCorner(0, depth, Camera.MonoOrStereoscopicEye.Right));
            topRight = Vector3.Min(
                ViewCorner(1, depth, Camera.MonoOrStereoscopicEye.Left),
                ViewCorner(1, depth, Camera.MonoOrStereoscopicEye.Right));
        }

        float anchor = showResult ? 0.5f : 0.9f;
        float x = Mathf.Lerp(bottomLeft.x, topRight.x, anchor);
        float y = Mathf.Lerp(bottomLeft.y, topRight.y, anchor);
        Transform target = showResult ? resultCanvas.transform : transform;
        target.SetPositionAndRotation(eye.TransformPoint(new Vector3(x, y, depth)), eye.rotation);
        float scale = (topRight.y - bottomLeft.y) / 1080f;
        if (showResult)
        {
            // Clamp result scale so the wider 660px panel fits comfortably inside narrow stereo FOVs.
            float width = ((RectTransform)target).rect.width;
            scale = Mathf.Min(scale, (topRight.x - bottomLeft.x) / (width * 1.15f));
        }
        target.localScale = Vector3.one * scale;
    }

    private Vector3 ViewCorner(float extent, float depth, Camera.MonoOrStereoscopicEye eye)
    {
        Vector3 viewport = new Vector3(extent, extent, depth);
        return viewCamera.transform.InverseTransformPoint(viewCamera.ViewportToWorldPoint(viewport, eye));
    }
}
