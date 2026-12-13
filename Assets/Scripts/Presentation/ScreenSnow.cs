using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Roxi SnowGenerator as URP Overlay cams stacked on each gameplay Base cam.
/// Split-screen needs one overlay per pane — a single stack only covers one third.
/// </summary>
public sealed class ScreenSnow : MonoBehaviour
{
    public const string LayerName = "ScreenSnow";
    const string PrefabPath = "Carol/SnowGenerator";

    const float EmitRate = 7f;
    const float MinSize = 0.05f;
    const float MaxSize = 0.11f;
    const float Alpha = 0.22f;
    const int MaxParticles = 70;

    sealed class Pane
    {
        public Camera baseCam;
        public Camera overlay;
        public ParticleSystem flakes;
    }

    readonly List<Pane> panes = new List<Pane>(4);
    readonly List<Camera> wanted = new List<Camera>(4);
    bool wantVisible = true;
    static int layer = -1;

    public static int LayerIndex
    {
        get
        {
            if (layer < 0)
                layer = LayerMask.NameToLayer(LayerName);
            return layer;
        }
    }

    public static void ExcludeFrom(Camera camera)
    {
        int snow = LayerIndex;
        if (camera == null || snow < 0)
            return;
        camera.cullingMask &= ~(1 << snow);
    }

    public static ScreenSnow Attach(Transform stageRoot, Camera reference)
    {
        if (stageRoot == null || LayerIndex < 0)
            return null;

        var stage = stageRoot.GetComponent<Stage>();
        Camera[] cameras = stage != null
            ? stage.SnowCameras()
            : (reference != null ? new[] { reference } : null);
        if (cameras == null || cameras.Length == 0)
        {
            if (reference == null)
                return null;
            cameras = new[] { reference };
        }

        var existing = stageRoot.GetComponentInChildren<ScreenSnow>(true);
        if (existing != null)
        {
            existing.SyncBases(cameras);
            existing.SetVisible(existing.wantVisible);
            return existing;
        }

        var go = new GameObject("ScreenSnow");
        go.transform.SetParent(stageRoot, false);
        var snow = go.AddComponent<ScreenSnow>();
        snow.SyncBases(cameras);
        return snow;
    }

    public static void SetVisible(Transform stageRoot, bool visible)
    {
        if (stageRoot == null)
            return;
        var snow = stageRoot.GetComponentInChildren<ScreenSnow>(true);
        if (snow != null)
            snow.SetVisible(visible);
    }

    /// <summary>Keep snow stacked on every live Base camera (split panes + solo).</summary>
    public static void SyncFromStage(Stage stage)
    {
        if (stage == null)
            return;
        var snow = stage.GetComponentInChildren<ScreenSnow>(true);
        if (snow == null)
            return;
        snow.SyncBases(stage.SnowCameras());
    }

    public void SetVisible(bool visible)
    {
        wantVisible = visible;
        for (int i = 0; i < panes.Count; i++)
        {
            var pane = panes[i];
            if (pane.overlay != null)
                pane.overlay.enabled = visible;
            if (pane.flakes == null)
                continue;
            if (visible)
            {
                if (!pane.flakes.isPlaying)
                    pane.flakes.Play(true);
            }
            else
            {
                pane.flakes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    public void SyncBases(params Camera[] cameras)
    {
        wanted.Clear();
        if (cameras != null)
        {
            for (int i = 0; i < cameras.Length; i++)
            {
                var cam = cameras[i];
                if (cam != null && cam.enabled && !wanted.Contains(cam))
                    wanted.Add(cam);
            }
        }

        // Drop panes whose base is gone.
        for (int i = panes.Count - 1; i >= 0; i--)
        {
            if (panes[i].baseCam == null || !wanted.Contains(panes[i].baseCam))
            {
                DestroyPane(panes[i]);
                panes.RemoveAt(i);
            }
        }

        for (int i = 0; i < wanted.Count; i++)
            EnsurePane(wanted[i]);

        SetVisible(wantVisible);
    }

    void EnsurePane(Camera reference)
    {
        for (int i = 0; i < panes.Count; i++)
        {
            if (panes[i].baseCam == reference)
            {
                RefreshPane(panes[i], reference);
                return;
            }
        }

        var pane = new Pane { baseCam = reference };
        BuildPane(pane, reference);
        panes.Add(pane);
    }

    void BuildPane(Pane pane, Camera reference)
    {
        ExcludeFrom(reference);

        var camGo = new GameObject("SnowOverlay");
        camGo.transform.SetParent(transform, false);
        camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
        pane.overlay = camGo.AddComponent<Camera>();
        pane.overlay.orthographic = true;
        pane.overlay.orthographicSize = reference.orthographicSize;
        pane.overlay.nearClipPlane = 0.1f;
        pane.overlay.farClipPlane = 50f;
        pane.overlay.clearFlags = CameraClearFlags.Nothing;
        pane.overlay.cullingMask = 1 << LayerIndex;
        pane.overlay.depth = reference.depth + 0.1f;
        pane.overlay.rect = reference.rect;
        pane.overlay.allowMSAA = false;
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderType = CameraRenderType.Overlay;
        data.antialiasing = AntialiasingMode.None;
        data.renderPostProcessing = false;

        StackOn(pane, reference);
        EnsureRoxiParticles(pane);
        Soften(pane.flakes);
        FitEmitter(pane, reference.orthographicSize, Mathf.Max(0.5f, reference.aspect));
        if (pane.overlay != null)
            pane.overlay.enabled = wantVisible;
    }

    void RefreshPane(Pane pane, Camera reference)
    {
        ExcludeFrom(reference);
        StackOn(pane, reference);
        if (pane.overlay != null)
        {
            pane.overlay.rect = reference.rect;
            pane.overlay.depth = reference.depth + 0.1f;
            pane.overlay.orthographicSize = reference.orthographicSize;
            pane.overlay.enabled = wantVisible && reference.enabled;
        }

        FitEmitter(pane, reference.orthographicSize, Mathf.Max(0.5f, reference.aspect));
    }

    void StackOn(Pane pane, Camera reference)
    {
        if (pane.overlay == null || reference == null)
            return;

        var overlayData = pane.overlay.GetUniversalAdditionalCameraData();
        overlayData.renderType = CameraRenderType.Overlay;

        if (pane.baseCam != null && pane.baseCam != reference)
            Unstack(pane);

        pane.baseCam = reference;
        ExcludeFrom(reference);
        var baseData = reference.GetUniversalAdditionalCameraData();
        if (baseData == null)
            baseData = reference.gameObject.AddComponent<UniversalAdditionalCameraData>();
        baseData.renderType = CameraRenderType.Base;
        if (!baseData.cameraStack.Contains(pane.overlay))
            baseData.cameraStack.Add(pane.overlay);
    }

    void Unstack(Pane pane)
    {
        if (pane.baseCam == null || pane.overlay == null)
            return;
        var baseData = pane.baseCam.GetComponent<UniversalAdditionalCameraData>();
        if (baseData != null)
            baseData.cameraStack.Remove(pane.overlay);
    }

    void DestroyPane(Pane pane)
    {
        Unstack(pane);
        if (pane.overlay != null)
            Destroy(pane.overlay.gameObject);
        pane.overlay = null;
        pane.flakes = null;
        pane.baseCam = null;
    }

    void OnDestroy()
    {
        for (int i = 0; i < panes.Count; i++)
            DestroyPane(panes[i]);
        panes.Clear();
    }

    void EnsureRoxiParticles(Pane pane)
    {
        if (pane.flakes != null)
            return;

        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("ScreenSnow: missing Resources/" + PrefabPath);
            return;
        }

        var parent = pane.overlay != null ? pane.overlay.transform : transform;
        var instance = Instantiate(prefab, parent);
        instance.name = "SnowGenerator";
        SetLayerRecursive(instance.transform, LayerIndex);
        pane.flakes = instance.GetComponent<ParticleSystem>();
        if (pane.flakes == null)
            pane.flakes = instance.GetComponentInChildren<ParticleSystem>();

        if (pane.flakes != null)
        {
            pane.flakes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = pane.flakes.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.prewarm = true;
            if (wantVisible)
                pane.flakes.Play(true);
        }
    }

    static void SetLayerRecursive(Transform root, int value)
    {
        root.gameObject.layer = value;
        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursive(root.GetChild(i), value);
    }

    static void Soften(ParticleSystem flakes)
    {
        if (flakes == null)
            return;

        var main = flakes.main;
        main.startSize = new ParticleSystem.MinMaxCurve(MinSize, MaxSize);
        main.startColor = new Color(1f, 1f, 1f, Alpha);
        main.maxParticles = MaxParticles;

        var emission = flakes.emission;
        emission.rateOverTime = EmitRate;

        var velocity = flakes.velocityOverLifetime;
        if (velocity.enabled)
        {
            velocity.x = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
            velocity.y = new ParticleSystem.MinMaxCurve(-1.2f, -1.2f);
        }

        var noise = flakes.noise;
        if (noise.enabled)
            noise.strength = 0.12f;
    }

    static void FitEmitter(Pane pane, float orthoSize, float aspect)
    {
        if (pane.flakes == null)
            return;

        float halfW = orthoSize * aspect;
        var shape = pane.flakes.shape;
        shape.scale = new Vector3(halfW * 2.35f, 0.5f, 1f);
        pane.flakes.transform.localPosition = new Vector3(0f, orthoSize + 0.75f, 2f);
        pane.flakes.transform.localRotation = Quaternion.identity;
        pane.flakes.transform.localScale = Vector3.one;
    }

    void LateUpdate()
    {
        if (Stage.Current == null)
            return;

        SyncBases(Stage.Current.SnowCameras());

        for (int i = 0; i < panes.Count; i++)
        {
            var pane = panes[i];
            if (pane.baseCam == null || pane.overlay == null)
                continue;

            float size = pane.baseCam.orthographicSize;
            if (!Mathf.Approximately(pane.overlay.orthographicSize, size)
                || pane.overlay.rect != pane.baseCam.rect)
            {
                pane.overlay.orthographicSize = size;
                pane.overlay.rect = pane.baseCam.rect;
                FitEmitter(pane, size, Mathf.Max(0.5f, pane.baseCam.aspect));
            }
        }
    }
}
