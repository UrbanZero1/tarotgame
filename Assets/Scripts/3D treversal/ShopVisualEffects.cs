using UnityEngine;
using UnityEngine.UI;

public class ShopVisualEffects : MonoBehaviour
{
    [SerializeField] private Transform goldLights;
    [SerializeField] private Transform RedLights;

    [SerializeField] private Material GoldMat;
    [SerializeField] private Material RedMat;

    [SerializeField] private float flashInterval = 0.5f;
    [SerializeField] private float glowIntensity = 1f;

    private Material goldInstance;
    private Material redInstance;

    //crystal ball variables 
    [SerializeField] private UnityEngine.UI.Image crystalBallGlow;
    [SerializeField] private float pulseSpeed = 1.5f;
    [SerializeField] private float minAlpha = 0.2f;
    [SerializeField] private float maxAlpha = 0.8f;


    void Start()
    {
        goldInstance = new Material(GoldMat);
        redInstance = new Material(RedMat);

        goldInstance.EnableKeyword("_EMISSION");
        redInstance.EnableKeyword("_EMISSION");

        foreach (Renderer light in goldLights.GetComponentsInChildren<Renderer>())
        {
            light.sharedMaterial = goldInstance;
        }

        foreach (Renderer light in RedLights.GetComponentsInChildren<Renderer>())
        {
            light.sharedMaterial = redInstance;
        }

        UpdateSignLights();
    }

    void Update()
    {
        UpdateSignLights();
        UpdateCrystalBallGlow();
    }

    private void UpdateSignLights()
    {
        bool goldActive = Mathf.PingPong(
            Time.time / flashInterval, 1f) < 0.5f;

        Color goldColor = goldActive ? Color.yellow : Color.red;
        Color redColor = goldActive ? Color.red : Color.yellow;

        goldInstance.SetColor("_BaseColor", goldColor);
        redInstance.SetColor("_BaseColor", redColor);

        goldInstance.SetColor("_EmissionColor", goldColor * glowIntensity);
        redInstance.SetColor("_EmissionColor", redColor * glowIntensity);
    }

    private void UpdateCrystalBallGlow()
    {
        float progress = (Mathf.Sin(Time.time * pulseSpeed) + 1f) / 2f;

        Color glowColor = crystalBallGlow.color;

        glowColor.a = Mathf.Lerp(minAlpha, maxAlpha, progress);

        crystalBallGlow.color = glowColor;
    }
}