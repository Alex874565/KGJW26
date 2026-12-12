using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Per-camera URP volumes. Global volumes on private layers so Past/Future
/// grades do not leak onto Present, and local-collider stacking cannot fail silently.
/// </summary>
public static class CarolVision
{
    // Unused built-in layer slots — keep volume stacks camera-local.
    const int PastLayer = 6;
    const int FutureLayer = 7;

    static VolumeProfile pastProfile;
    static VolumeProfile futureProfile;

    public static void AttachPast(Camera camera)
    {
        Attach(camera, PastProfile(), PastLayer);
    }

    public static void AttachFuture(Camera camera)
    {
        Attach(camera, FutureProfile(), FutureLayer);
    }

    public static void AttachForRole(Camera camera, byte role)
    {
        if (camera == null)
        {
            return;
        }

        if (role == RoleId.Past)
        {
            AttachPast(camera);
            return;
        }

        if (role == RoleId.Future)
        {
            AttachFuture(camera);
            return;
        }

        Clear(camera);
    }

    public static void Clear(Camera camera)
    {
        if (camera == null)
        {
            return;
        }

        var data = camera.GetComponent<UniversalAdditionalCameraData>();
        if (data != null)
        {
            data.renderPostProcessing = false;
            // See every layer except our vision volumes.
            data.volumeLayerMask = ~((1 << PastLayer) | (1 << FutureLayer));
        }

        for (int i = camera.transform.childCount - 1; i >= 0; i--)
        {
            var child = camera.transform.GetChild(i);
            if (child.name == "VisionVolume")
            {
                Object.Destroy(child.gameObject);
            }
        }
    }

    static void Attach(Camera camera, VolumeProfile profile, int layer)
    {
        if (camera == null || profile == null)
        {
            return;
        }

        var data = camera.GetComponent<UniversalAdditionalCameraData>();
        if (data == null)
        {
            data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        }

        data.renderType = CameraRenderType.Base;
        data.renderPostProcessing = true;
        data.volumeTrigger = camera.transform;
        data.volumeLayerMask = 1 << layer;
        // Split-screen Base cameras each keep their own stack every frame.
        camera.SetVolumeFrameworkUpdateMode(VolumeFrameworkUpdateMode.EveryFrame);

        var existing = camera.transform.Find("VisionVolume");
        GameObject go;
        Volume volume;
        if (existing != null)
        {
            go = existing.gameObject;
            volume = go.GetComponent<Volume>() ?? go.AddComponent<Volume>();
        }
        else
        {
            go = new GameObject("VisionVolume");
            go.transform.SetParent(camera.transform, false);
            volume = go.AddComponent<Volume>();
        }

        go.layer = layer;
        go.SetActive(true);
        // Global + layer mask is reliable; local colliders often never blend on ortho cams.
        volume.enabled = true;
        volume.isGlobal = true;
        volume.priority = 50f;
        volume.blendDistance = 0f;
        volume.weight = 1f;
        volume.sharedProfile = profile;

        if (VolumeManager.instance != null && VolumeManager.instance.isInitialized)
        {
            camera.UpdateVolumeStack(data);
        }
    }

    static VolumeProfile PastProfile()
    {
        if (pastProfile == null)
        {
            pastProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            pastProfile.name = "Carol Past Vision";
            pastProfile.Add<ColorAdjustments>(true);
            pastProfile.Add<WhiteBalance>(true);
            pastProfile.Add<SplitToning>(true);
            pastProfile.Add<Vignette>(true);
            pastProfile.Add<FilmGrain>(true);
            pastProfile.Add<ChromaticAberration>(true);
            pastProfile.Add<Bloom>(true);
        }

        // Soft memory gray — readable, cozy, not a heavy film wash.
        if (pastProfile.TryGet(out ColorAdjustments color))
        {
            color.postExposure.Override(0.04f);
            color.contrast.Override(6f);
            color.saturation.Override(-48f);
            color.colorFilter.Override(new Color(0.96f, 0.96f, 0.97f));
        }

        if (pastProfile.TryGet(out WhiteBalance balance))
        {
            balance.temperature.Override(4f);
            balance.tint.Override(0f);
        }

        if (pastProfile.TryGet(out SplitToning split))
        {
            split.shadows.Override(new Color(0.42f, 0.42f, 0.44f));
            split.highlights.Override(new Color(0.98f, 0.98f, 0.97f));
            split.balance.Override(0f);
        }

        if (pastProfile.TryGet(out Vignette vignette))
        {
            vignette.color.Override(new Color(0.22f, 0.22f, 0.24f));
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.82f);
            vignette.rounded.Override(true);
        }

        if (pastProfile.TryGet(out FilmGrain grain))
        {
            grain.type.Override(FilmGrainLookup.Medium2);
            grain.intensity.Override(0.18f);
            grain.response.Override(0.55f);
        }

        if (pastProfile.TryGet(out ChromaticAberration chroma))
        {
            chroma.intensity.Override(0.012f);
        }

        if (pastProfile.TryGet(out Bloom bloom))
        {
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.08f);
            bloom.scatter.Override(0.5f);
            bloom.tint.Override(new Color(0.95f, 0.95f, 0.96f));
        }

        return pastProfile;
    }

    static VolumeProfile FutureProfile()
    {
        if (futureProfile == null)
        {
            futureProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            futureProfile.name = "Carol Future Vision";
            futureProfile.Add<ColorAdjustments>(true);
            futureProfile.Add<WhiteBalance>(true);
            futureProfile.Add<SplitToning>(true);
            futureProfile.Add<Vignette>(true);
            futureProfile.Add<FilmGrain>(true);
            futureProfile.Add<ChromaticAberration>(true);
            futureProfile.Add<Bloom>(true);
        }

        // Soft light-blue hush — winter air, not neon cold.
        if (futureProfile.TryGet(out ColorAdjustments color))
        {
            color.postExposure.Override(0.05f);
            color.contrast.Override(3f);
            color.saturation.Override(-10f);
            color.colorFilter.Override(new Color(0.9f, 0.95f, 1f));
        }

        if (futureProfile.TryGet(out WhiteBalance balance))
        {
            balance.temperature.Override(-12f);
            balance.tint.Override(2f);
        }

        if (futureProfile.TryGet(out SplitToning split))
        {
            split.shadows.Override(new Color(0.45f, 0.55f, 0.68f));
            split.highlights.Override(new Color(0.96f, 0.98f, 1f));
            split.balance.Override(-4f);
        }

        if (futureProfile.TryGet(out Vignette vignette))
        {
            vignette.color.Override(new Color(0.2f, 0.28f, 0.38f));
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.85f);
            vignette.rounded.Override(true);
        }

        if (futureProfile.TryGet(out FilmGrain grain))
        {
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.08f);
            grain.response.Override(0.75f);
        }

        if (futureProfile.TryGet(out ChromaticAberration chroma))
        {
            chroma.intensity.Override(0.015f);
        }

        if (futureProfile.TryGet(out Bloom bloom))
        {
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(0.1f);
            bloom.scatter.Override(0.55f);
            bloom.tint.Override(new Color(0.88f, 0.94f, 1f));
        }

        return futureProfile;
    }
}
