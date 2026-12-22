// Volcano Rush - colour grading on the main camera (see Resources/VolcanoRush/VolcanoColorGrade.shader).
// Added automatically by AutoQuality to every main camera; active on Medium quality and above,
// off on Very Low / Low to keep every millisecond for weak PCs.
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class VolcanoPostFX : MonoBehaviour
{
    public float exposure = 1.1f;
    [Range(0f, 2f)] public float saturation = 0.95f;
    [Range(0.5f, 1.5f)] public float contrast = 1.1f;
    [Range(0f, 1f)] public float vignette = 0.25f;
    public Color tint = new Color(1.04f, 1.0f, 0.95f);

    static Shader shader;
    Material mat;

    public static bool WantedForQuality(string qualityName) =>
        qualityName != "Very Low" && qualityName != "Low";

    void OnEnable()
    {
        if (shader == null) shader = Resources.Load<Shader>("VolcanoRush/VolcanoColorGrade");
        if (shader == null || !shader.isSupported) { enabled = false; return; }
        if (mat == null) mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        mat.SetFloat("_Exposure", exposure);
        mat.SetFloat("_Saturation", saturation);
        mat.SetFloat("_Vignette", vignette);
        mat.SetFloat("_Contrast", contrast);
        mat.SetColor("_Tint", tint);
        Graphics.Blit(src, dst, mat);
    }

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}
