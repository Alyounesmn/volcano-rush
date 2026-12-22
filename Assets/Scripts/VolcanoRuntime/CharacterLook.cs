using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Volcano Rush - ULTRA look of the 4 heroes (runtime side, see Editor/VolcanoTools/CharacterUpgrader).
//
// On High and Ultra quality every hero gets:
//  * its refined meshes (bevelled block edges, smoothed low-poly curves, baked ambient occlusion), from
//    Resources/ultra; the shapes and the blocky style are the same as before;
//  * physically based materials (shader Volcano/CharacterUltra) chosen for each part: brushed steel for the
//    Knight's armour, shield and sword; gold and a glowing gem for the Witch; silky saturated cloth for
//    the Jester; rough fur, glossy claws and a fiery rim for the Werewolf;
//  * a stronger identity: the Werewolf is 12% bigger (more imposing), each hero has his own rim light colour.
// On Ultra only, a light particle aura: violet magic around the Witch's staff, embers at the Werewolf's
// feet, coloured sparkles on the Jester's hat, a few steel glints on the Knight's sword.
// On Low and Medium the original meshes and materials are kept (fast on weak PCs). F10 switches live.
// Every hero model is found automatically (game board, intro, end cinematic, menus): a small scanner looks
// for the heroes' skinned meshes once per second. Command line: -noultrachars keeps the original look.
// Shadows: on the smoothed low-poly shapes the shadow map (built from the flat facets) drew hard dark bands across
// the Werewolf's chest and arms (the "shadow terminator" problem). The shader fades the shadow only where the surface
// turns away from the sun, so the heroes still get the shadows of rocks and trees.
public class CharacterLook : MonoBehaviour
{
	public enum Hero { Unknown, Knight, Witch, Jester, Werewolf }

	public const int MeshLevel = 3;     // quality index: 0 Very Low, 1 Low, 2 Medium, 3 High, 4 Very High, 5 Ultra

	public const int FxLevel = 5;

	public static bool Disabled;

	public static int Applied { get; private set; }

	public Hero hero;

	private class Slot
	{
		public Renderer r;

		public MeshFilter mf;

		public Mesh orig;

		public Mesh ultra;

		public Material[] origMats;

		public Material[] ultraMats;
	}

	private readonly List<Slot> slots = new List<Slot>();

	private readonly List<GameObject> fx = new List<GameObject>();

	private bool meshesOn, fxOn, ready;

	private Vector3 baseScale;

	private float nextCheck;

	private static readonly Dictionary<Mesh, Mesh> ultraOf = new Dictionary<Mesh, Mesh>();

	private static readonly Dictionary<(Hero, Material), Material> matCache = new Dictionary<(Hero, Material), Material>();

	private static Shader shader;

	// ======================================================================
	// Finding the heroes
	// ======================================================================

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		foreach (string a in System.Environment.GetCommandLineArgs())
		{
			if (a == "-noultrachars")
			{
				Disabled = true;
			}

		}
		GameObject go = new GameObject("CharacterLookScanner");
		Object.DontDestroyOnLoad(go);
		go.hideFlags = HideFlags.HideInHierarchy;
		go.AddComponent<Scanner>();
	}

	private class Scanner : MonoBehaviour
	{
		private float next;

		private void Update()
		{
			if (Time.unscaledTime < next)
			{
				return;
			}
			next = Time.unscaledTime + 1f;
			foreach (SkinnedMeshRenderer smr in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
			{
				if (smr.sharedMesh == null || HeroOf(smr.sharedMesh.name) == Hero.Unknown)
				{
					continue;
				}
				// Already handled by a CharacterLook higher up (for example one added by a cinematic on the
				// clone's root): adding a second one would swap the meshes twice and scale the Werewolf twice.
				if (smr.GetComponentInParent<CharacterLook>(true) != null)
				{
					continue;
				}
				Animator a = smr.GetComponentInParent<Animator>();
				GameObject root = a != null ? a.gameObject : smr.transform.parent != null ? smr.transform.parent.gameObject : smr.gameObject;
				if (root.GetComponent<CharacterLook>() == null)
				{
					Apply(root);
				}
			}
		}
	}

	public static CharacterLook Apply(GameObject root)
	{
		if (root == null)
		{
			return null;
		}
		CharacterLook look = root.GetComponent<CharacterLook>();
		if (look == null)
		{
			look = root.AddComponent<CharacterLook>();
		}
		look.Init();
		look.Refresh();
		return look;
	}

	private static Hero HeroOf(string meshName)
	{
		if (meshName.StartsWith("Plane_001") || meshName.StartsWith("Shield_1_UV") || meshName.StartsWith("temp."))
		{
			return Hero.Knight;
		}
		if (meshName.StartsWith("Witch_Legs") || meshName.StartsWith("Body_01"))
		{
			return Hero.Witch;
		}
		if (meshName.StartsWith("Cube.087") || meshName.StartsWith("hair.") || meshName.StartsWith("Mesh1.") || meshName.StartsWith("Sphere.009") || meshName.StartsWith("Sphere.010") || meshName.StartsWith("Plane.004"))
		{
			return Hero.Jester;
		}
		if (meshName.StartsWith("Cube.002"))
		{
			return Hero.Werewolf;
		}
		return Hero.Unknown;
	}

	public static string Key(Mesh m)
	{
		StringBuilder sb = new StringBuilder();
		foreach (char c in m.name)
		{
			sb.Append(char.IsLetterOrDigit(c) ? c : '_');
		}
		return sb + "_" + m.vertexCount;
	}

	private static Mesh UltraOf(Mesh m)
	{
		if (m == null)
		{
			return null;
		}
		if (!ultraOf.TryGetValue(m, out Mesh u))
		{
			u = Resources.Load<Mesh>("ultra/" + Key(m));
			ultraOf[m] = u;
		}
		return u;
	}

	private void Init()
	{
		if (ready)
		{
			return;
		}
		ready = true;
		baseScale = transform.localScale;
		foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
		{
			if (r is ParticleSystemRenderer)
			{
				continue;
			}
			MeshFilter mf = r is SkinnedMeshRenderer ? null : r.GetComponent<MeshFilter>();
			Mesh m = r is SkinnedMeshRenderer smr ? smr.sharedMesh : mf != null ? mf.sharedMesh : null;
			if (m == null)
			{
				continue;
			}
			if (hero == Hero.Unknown)
			{
				hero = HeroOf(m.name);
			}
			slots.Add(new Slot { r = r, mf = mf, orig = m, ultra = UltraOf(m), origMats = r.sharedMaterials });
		}
	}

	// ======================================================================
	// Switching with the quality level
	// ======================================================================

	private void Update()
	{
		if (Time.unscaledTime >= nextCheck)
		{
			nextCheck = Time.unscaledTime + 0.5f;
			Refresh();
		}
	}

	public void Refresh()
	{
		int level = QualitySettings.GetQualityLevel();
		bool wantMeshes = !Disabled && level >= MeshLevel && hero != Hero.Unknown;
		bool wantFx = wantMeshes && level >= FxLevel && !Application.isBatchMode;
		if (wantMeshes != meshesOn)
		{
			meshesOn = wantMeshes;
			int swapped = 0;
			foreach (Slot s in slots)
			{
				if (s.r == null)
				{
					continue;
				}
				if (wantMeshes && s.ultra != null)
				{
					if (s.ultraMats == null)
					{
						s.ultraMats = new Material[s.origMats.Length];
						for (int i = 0; i < s.origMats.Length; i++)
						{
							s.ultraMats[i] = UltraMaterial(hero, s.origMats[i]);
						}
					}
					SetMesh(s, s.ultra);
					s.r.sharedMaterials = s.ultraMats;
					swapped++;
				}
				else
				{
					SetMesh(s, s.orig);
					s.r.sharedMaterials = s.origMats;
				}
			}
			transform.localScale = wantMeshes && hero == Hero.Werewolf ? baseScale * 1.12f : baseScale;
			if (wantMeshes)
			{
				Applied++;
			}
			Debug.Log($"CharacterLook: {hero} {(wantMeshes ? "ULTRA" : "original")} ({swapped}/{slots.Count} meshes) quality={QualitySettings.names[level]}");
		}
		if (wantFx != fxOn)
		{
			fxOn = wantFx;
			foreach (GameObject g in fx)
			{
				if (g != null)
				{
					Destroy(g);
				}
			}
			fx.Clear();
			if (wantFx)
			{
				MakeFx();
			}
		}
	}

	private static void SetMesh(Slot s, Mesh m)
	{
		if (s.r is SkinnedMeshRenderer smr)
		{
			smr.sharedMesh = m;
		}
		else if (s.mf != null)
		{
			s.mf.sharedMesh = m;
		}
	}

	private void OnDestroy()
	{
		foreach (GameObject g in fx)
		{
			if (g != null)
			{
				Destroy(g);
			}
		}
	}

	// ======================================================================
	// Materials
	// ======================================================================

	private enum Kind { Cloth, Velvet, Satin, Skin, Leather, Wood, Hair, Fur, Steel, BrightSteel, Gold, Gem, Eye, Claw, Mouth }

	private static Kind KindOf(Hero hero, string mat, Color c)
	{
		mat = mat.Replace(" (Instance)", "");
		switch (hero)
		{
		case Hero.Knight:
			switch (mat)
			{
			case "Material_007.010": return Kind.Steel;          // armour
			case "Material_008.010": return Kind.Skin;
			case "Material_009.010": return Kind.Eye;
			case "Material_010.010": return Kind.Cloth;
			case "Material_011.010": return Kind.Leather;
			case "Material_012.010": return Kind.Velvet;         // red cloth
			case "mat_1.004": return Kind.Steel;                 // shield
			case "Material.042": return Kind.Steel;
			case "Material.041": return Kind.Wood;
			case "Material.033": return Kind.BrightSteel;        // blade
			case "Material.035": return Kind.Steel;              // guard
			case "Material.034": return Kind.Leather;            // grip
			case "Material.036": return Kind.Leather;
			}
			break;
		case Hero.Witch:
			switch (mat)
			{
			case "Gold.012": return Kind.Gold;
			case "Purple.012": return Kind.Velvet;
			case "Hair_Black.010": return Kind.Hair;
			case "Brown.010": return Kind.Leather;
			case "Brown2.012": return Kind.Cloth;
			case "Skin.012":
			case "Skin.003": return Kind.Skin;
			case "Material": return Kind.Wood;                   // staff
			case "Jewelry_co_01.005": return Kind.Gem;           // staff gem
			}
			break;
		case Hero.Jester:
			switch (mat)
			{
			case "Material.044": return Kind.Eye;
			case "Material.056":
			case "Material.059": return Kind.Hair;
			case "Material.057":
			case "Material.060":
			case "sculpture.011": return Kind.Skin;
			case "None.009": return Kind.Leather;
			case "Material.055":
			case "Material.063":
			case "Material.050": return Kind.Cloth;
			}
			return Kind.Satin;                                   // the bright costume
		case Hero.Werewolf:
			switch (mat)
			{
			case "Material.025": return Kind.Claw;               // nose, claws
			case "Material.057": return Kind.Mouth;
			case "Material.020": return Kind.Claw;               // teeth
			}
			return Kind.Fur;
		}
		Color.RGBToHSV(c, out float h, out float s, out float v);
		return s < 0.12f && v > 0.45f ? Kind.Steel : Kind.Cloth;
	}

	private static Material UltraMaterial(Hero hero, Material orig)
	{
		if (orig == null)
		{
			return null;
		}
		if (matCache.TryGetValue((hero, orig), out Material m))
		{
			return m;
		}
		if (shader == null)
		{
			shader = Shader.Find("Volcano/CharacterUltra");
		}
		if (shader == null || !shader.isSupported)
		{
			return orig;
		}
		Color c = orig.HasProperty("_Color") ? orig.color : Color.white;
		Kind kind = KindOf(hero, orig.name, c);
		m = new Material(shader) { name = orig.name + " (ULTRA " + kind + ")" };
		float metal = 0f, gloss = 0.35f, grain = 0.06f, sheen = 0f, env = 0.3f, grainScale = 55f, ao = 1f;
		Color glow = Color.black;
		float pulse = 0f;
		Color.RGBToHSV(c, out float h, out float s, out float v);
		switch (kind)
		{
		case Kind.Steel:
			metal = 0.85f; gloss = 0.7f; grain = 0.05f; env = 0.85f; grainScale = 80f;
			c = Color.HSVToRGB(h, s * 0.6f, Mathf.Clamp01(v * 1.2f + 0.06f));
			break;
		case Kind.BrightSteel:
			metal = 0.95f; gloss = 0.86f; grain = 0.025f; env = 0.9f; grainScale = 90f;
			c = Color.HSVToRGB(0.58f, 0.04f, 0.88f);
			break;
		case Kind.Gold:
			metal = 1f; gloss = 0.78f; grain = 0.04f; env = 0.9f;
			c = new Color(1f, 0.77f, 0.34f) * Mathf.Clamp(v * 1.25f, 0.6f, 1f);
			break;
		case Kind.Gem:
			gloss = 0.95f; grain = 0f; env = 0.6f;
			c = new Color(0.85f, 0.08f, 0.32f);
			glow = new Color(0.9f, 0.1f, 0.45f) * 0.9f;
			pulse = 0.4f;
			break;
		case Kind.Eye:
			gloss = 0.95f; grain = 0f; env = 0.7f;
			break;
		case Kind.Cloth:
			gloss = 0.22f; grain = 0.09f; sheen = 0.35f;
			break;
		case Kind.Velvet:
			gloss = 0.3f; grain = 0.08f; sheen = 0.85f;
			c = Color.HSVToRGB(h, Mathf.Clamp01(s * 1.08f), Mathf.Clamp01(v * 1.12f));
			break;
		case Kind.Satin:
			gloss = 0.52f; grain = 0.045f; sheen = 0.3f; env = 0.35f;
			c = Color.HSVToRGB(h, Mathf.Clamp01(s * 1.12f), Mathf.Clamp01(v * 1.02f));
			break;
		case Kind.Skin:
			gloss = 0.42f; grain = 0.03f; sheen = 0.18f;
			break;
		case Kind.Leather:
			gloss = 0.4f; grain = 0.11f; env = 0.3f;
			break;
		case Kind.Wood:
			gloss = 0.26f; grain = 0.15f; grainScale = 35f;
			break;
		case Kind.Hair:
			gloss = 0.55f; grain = 0.12f; sheen = 0.2f; grainScale = 90f;
			break;
		case Kind.Fur:
			gloss = 0.14f; grain = 0.16f; sheen = 0.4f; grainScale = 70f; ao = 0.7f;
			c = Color.HSVToRGB(h, s, Mathf.Clamp01(Mathf.Lerp(v, v * v * 1.3f, 0.35f)));      // a bit more contrast
			break;
		case Kind.Claw:
			gloss = 0.7f; grain = 0.03f; env = 0.5f;
			break;
		case Kind.Mouth:
			gloss = 0.65f; grain = 0.03f;
			glow = c * 0.12f;
			break;
		}
		m.SetColor("_Color", c);
		m.SetFloat("_Metallic", metal);
		m.SetFloat("_Glossiness", gloss);
		m.SetFloat("_DetailStrength", grain);
		m.SetFloat("_DetailScale", grainScale);
		m.SetFloat("_Sheen", sheen);
		m.SetFloat("_AOStrength", ao);
		m.SetFloat("_EnvMix", env);
		m.SetColor("_EmissionColor", glow);
		m.SetFloat("_EmissionPulse", pulse);
		Rim(hero, out Color rim, out float rimStrength, out float rimPower);
		m.SetColor("_RimColor", rim);
		m.SetFloat("_RimStrength", rimStrength);
		m.SetFloat("_RimPower", rimPower);
		matCache[(hero, orig)] = m;
		return m;
	}

	private static void Rim(Hero hero, out Color color, out float strength, out float power)
	{
		switch (hero)
		{
		case Hero.Knight:
			color = new Color(0.55f, 0.75f, 1f); strength = 0.35f; power = 3.5f;
			break;
		case Hero.Witch:
			color = new Color(0.72f, 0.38f, 1f); strength = 0.55f; power = 3f;
			break;
		case Hero.Jester:
			color = new Color(1f, 0.82f, 0.4f); strength = 0.35f; power = 3.5f;
			break;
		case Hero.Werewolf:
			color = new Color(1f, 0.48f, 0.28f); strength = 0.3f; power = 3.2f;
			break;
		default:
			color = Color.white; strength = 0.2f; power = 4f;
			break;
		}
	}

	// ======================================================================
	// Ultra-only particle aura
	// ======================================================================

	private void MakeFx()
	{
		float size = Height();
		Transform at(string meshPrefix)
		{
			foreach (Slot s in slots)
			{
				if (s.r != null && s.orig.name.StartsWith(meshPrefix))
				{
					return s.r.transform;
				}
			}
			return transform;
		}
		switch (hero)
		{
		case Hero.Witch:
			AddAura(at("Body_01"), new Color(0.75f, 0.35f, 1f), size * 0.12f, size * 0.035f, 9f, rising: false);
			AddAura(transform, new Color(0.55f, 0.3f, 1f), size * 0.3f, size * 0.025f, 4f, rising: true);
			break;
		case Hero.Werewolf:
			AddAura(transform, new Color(1f, 0.42f, 0.12f), size * 0.3f, size * 0.022f, 6f, rising: true);
			break;
		case Hero.Jester:
			AddAura(at("Mesh1."), new Color(1f, 0.85f, 0.3f), size * 0.2f, size * 0.03f, 5f, rising: false);
			AddAura(at("Mesh1."), new Color(0.4f, 0.9f, 1f), size * 0.2f, size * 0.025f, 3f, rising: false);
			break;
		case Hero.Knight:
			AddAura(at("temp."), new Color(0.75f, 0.88f, 1f), size * 0.1f, size * 0.03f, 3f, rising: false);
			break;
		}
	}

	private void AddAura(Transform parent, Color color, float radius, float size, float rate, bool rising)
	{
		float k = Mathf.Max(1e-6f, parent.lossyScale.x);
		ParticleSystem ps = VolcanoFX.Aura(parent, Vector3.zero, color, radius / k, size / k, rate, rising);
		ps.gameObject.name = "UltraAura";
		fx.Add(ps.gameObject);
	}

	private float Height()
	{
		Bounds b = default(Bounds);
		bool first = true;
		foreach (Slot s in slots)
		{
			if (s.r == null)
			{
				continue;
			}
			if (first)
			{
				b = s.r.bounds;
				first = false;
			}
			else
			{
				b.Encapsulate(s.r.bounds);
			}
		}
		return first ? 0.15f : Mathf.Max(0.02f, b.size.y);
	}
}
