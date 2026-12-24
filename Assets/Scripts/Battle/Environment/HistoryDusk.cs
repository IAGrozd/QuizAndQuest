using UnityEngine;

public sealed class HistoryDusk : MonoBehaviour
{
    [SerializeField] Transform cameraRig;
    [SerializeField] Light sun;
    [SerializeField] float startX = -85, endX = 196;
    [SerializeField] Color sunset = new Color(1f,.77f,.54f);
    [SerializeField] Color night = new Color(.56f,.62f,.96f);
    [SerializeField] float sunsetIntensity = 1.15f, nightIntensity = .48f;
    [SerializeField] Light[] runeLights;
    Material original, sky;
    Color initialFog, initialColor;
    float initialIntensity;

    void OnEnable()
    {
        if (!sun || !cameraRig || !RenderSettings.skybox) return;
        original = RenderSettings.skybox;
        sky = new Material(original);
        RenderSettings.skybox = sky;
        initialFog = RenderSettings.fogColor;
        initialIntensity = sun.intensity;
        initialColor = sun.color;
    }

    void LateUpdate()
    {
        if (!sky || !cameraRig || !sun) return;
        float t = Mathf.SmoothStep(0,1,Mathf.InverseLerp(startX,endX,cameraRig.position.x));
        sky.SetFloat("_Dusk",t);
        sun.color = Color.Lerp(sunset,night,t);
        sun.intensity = Mathf.Lerp(sunsetIntensity,nightIntensity,t);
        RenderSettings.fogColor = Color.Lerp(initialFog,new Color(.19f,.32f,.39f),t);
        for (int i=0;i<runeLights.Length;i++)
            if (runeLights[i]) runeLights[i].intensity = 4f + 1.4f*Mathf.Sin(Time.time*2.5f+i);
    }

    void OnDisable()
    {
        if (!sky) return;
        if (RenderSettings.skybox == sky) RenderSettings.skybox = original;
        RenderSettings.fogColor = initialFog;
        if (sun) { sun.color = initialColor; sun.intensity = initialIntensity; }
        Destroy(sky);
    }
}
