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

        // Cozy Christmas photo — amber, soft, clearly grainy.
        if (pastProfile.TryGet(out ColorAdjustments color))
        {
            color.postExposure.Override(0.12f);
            color.contrast.Override(4f);
            color.saturation.Override(-12f);
            color.colorFilter.Override(new Color(1f, 0.88f, 0.7f));
        }

        if (pastProfile.TryGet(out WhiteBalance balance))
        {
            balance.temperature.Override(48f);
            balance.tint.Override(10f);
        }

        if (pastProfile.TryGet(out SplitToning split))
        {
            split.shadows.Override(new Color(0.55f, 0.36f, 0.24f));
            split.highlights.Override(new Color(1f, 0.94f, 0.78f));
            split.balance.Override(-8f);
        }

        if (pastProfile.TryGet(out Vignette vignette))
        {
            vignette.color.Override(new Color(0.4f, 0.22f, 0.1f));
            vignette.intensity.Override(0.36f);
            vignette.smoothness.Override(0.75f);
            vignette.rounded.Override(true);
        }

        if (pastProfile.TryGet(out FilmGrain grain))
        {
            grain.type.Override(FilmGrainLookup.Large01);
            grain.intensity.Override(0.72f);
            grain.response.Override(0.2f);
        }

        if (pastProfile.TryGet(out ChromaticAberration chroma))
        {
            chroma.intensity.Override(0.03f);
        }

        if (pastProfile.TryGet(out Bloom bloom))
        {
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.18f);
            bloom.scatter.Override(0.55f);
            bloom.tint.Override(new Color(1f, 0.85f, 0.55f));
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

        // Soft evening snow — muted, a little lilac, not ice-blue.
        if (futureProfile.TryGet(out ColorAdjustments color))
        {
            color.postExposure.Override(0.08f);
            color.contrast.Override(5f);
            color.saturation.Override(-18f);
            color.colorFilter.Override(new Color(0.94f, 0.9f, 0.98f));
        }

        if (futureProfile.TryGet(out WhiteBalance balance))
        {
            balance.temperature.Override(-8f);
            balance.tint.Override(6f);
        }

        if (futureProfile.TryGet(out SplitToning split))
        {
            split.shadows.Override(new Color(0.36f, 0.3f, 0.4f));
            split.highlights.Override(new Color(1f, 0.95f, 0.9f));
            split.balance.Override(0f);
        }

        if (futureProfile.TryGet(out Vignette vignette))
        {
            vignette.color.Override(new Color(0.18f, 0.12f, 0.2f));
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.72f);
            vignette.rounded.Override(true);
        }

        if (futureProfile.TryGet(out FilmGrain grain))
        {
            grain.type.Override(FilmGrainLookup.Medium2);
            grain.intensity.Override(0.22f);
            grain.response.Override(0.7f);
        }

        if (futureProfile.TryGet(out ChromaticAberration chroma))
        {
            chroma.intensity.Override(0.04f);
        }

        if (futureProfile.TryGet(out Bloom bloom))
        {
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(0.95f, 0.85f, 1f));
        }

        return futureProfile;
    }
}
