using UnityEngine;
using UnityEngine.UI;

// Dark overlay of the treasure maze: only a round "flashlight" around the cursor shows the maze.
public class CursorSpotlightController : MonoBehaviour
{
	// Test helper: when set, the light follows this screen point instead of the mouse.
	public static Vector2? TestPointer;

	private Material spotlightMaterial;

	private RawImage rawImage;

	private RectTransform rect;

	private Canvas canvas;

	private void Start()
	{
		rawImage = GetComponent<RawImage>();
		rect = (RectTransform)transform;
		canvas = GetComponentInParent<Canvas>();
		Shader shader = Shader.Find("UI/SpotlightMask");
		if (shader == null)
		{
			shader = Resources.Load<Shader>("VolcanoRush/SpotlightMask");
		}
		if (shader == null)
		{
			// Without the shader the overlay would hide the whole maze: hide the overlay instead.
			Debug.LogWarning("CursorSpotlightController: shader UI/SpotlightMask not found, overlay disabled");
			rawImage.enabled = false;
			enabled = false;
			return;
		}
		spotlightMaterial = new Material(shader);
		rawImage.material = spotlightMaterial;
		// Fully opaque: with linear colour space, even 97 % still shows the maze and the X at ~20 % brightness.
		spotlightMaterial.SetColor("_Color", new Color(0f, 0f, 0f, 1f));
		// Radius as a fraction of the overlay height (was 0.03 of the width and height: a tiny ellipse).
		spotlightMaterial.SetFloat("_Radius", 0.085f);
		spotlightMaterial.SetFloat("_Softness", 0.035f);
		Update();
	}

	private void Update()
	{
		if (spotlightMaterial == null)
		{
			return;
		}
		Vector2 screenPoint = TestPointer ?? (Vector2)Input.mousePosition;
		Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
		Rect r = rect.rect;
		Vector2 uv = new Vector2(0.5f, 0.5f);
		if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, cam, out Vector2 local) && r.width > 0f && r.height > 0f)
		{
			uv = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
		}
		spotlightMaterial.SetVector("_MousePos", new Vector4(uv.x, uv.y, 0f, 0f));
		spotlightMaterial.SetFloat("_Aspect", r.height > 0f ? r.width / r.height : 1.777f);
	}
}
