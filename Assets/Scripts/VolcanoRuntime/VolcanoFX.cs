using System.Collections;
using UnityEngine;

// Volcano Rush - particle effects made from code (no prefab needed): fireworks, fire, smoke,
// confetti, magic bursts and auras. Used by the end cinematic and the ULTRA character look.
// The shaders "Volcano/ParticleAdd" and "Volcano/ParticleAlpha" are in Resources/shaders, so they are
// always in the build (the shaders exported by AssetRipper are dummies).
public static class VolcanoFX
{
	private static Texture2D dot;

	private static Material addMat, alphaMat;

	public static Texture2D Dot
	{
		get
		{
			if (dot == null)
			{
				const int n = 64;
				dot = new Texture2D(n, n, TextureFormat.RGBA32, true);
				dot.wrapMode = TextureWrapMode.Clamp;
				for (int y = 0; y < n; y++)
				{
					for (int x = 0; x < n; x++)
					{
						float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
						float a = Mathf.Clamp01(1f - d);
						a = a * a * (3f - 2f * a);
						dot.SetPixel(x, y, new Color(1f, 1f, 1f, a));
					}
				}
				dot.Apply();
			}
			return dot;
		}
	}

	public static Material Additive
	{
		get
		{
			if (addMat == null)
			{
				Shader s = Shader.Find("Volcano/ParticleAdd");
				addMat = new Material(s != null ? s : Shader.Find("Sprites/Default"));
				addMat.mainTexture = Dot;
			}
			return addMat;
		}
	}

	public static Material Alpha
	{
		get
		{
			if (alphaMat == null)
			{
				Shader s = Shader.Find("Volcano/ParticleAlpha");
				alphaMat = new Material(s != null ? s : Shader.Find("Sprites/Default"));
				alphaMat.mainTexture = Dot;
			}
			return alphaMat;
		}
	}

	// A particle system with sensible defaults, not playing yet.
	public static ParticleSystem Make(string name, Vector3 pos, Transform parent, bool additive, int max)
	{
		GameObject go = new GameObject(name);
		if (parent != null)
		{
			go.transform.SetParent(parent, false);
			go.transform.localPosition = pos;
		}
		else
		{
			go.transform.position = pos;
		}
		ParticleSystem ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule m = ps.main;
		m.playOnAwake = false;
		m.loop = false;
		m.maxParticles = max;
		m.simulationSpace = ParticleSystemSimulationSpace.World;
		m.scalingMode = ParticleSystemScalingMode.Hierarchy;
		ParticleSystem.EmissionModule e = ps.emission;
		e.rateOverTime = 0f;
		ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = additive ? Additive : Alpha;
		r.renderMode = ParticleSystemRenderMode.Billboard;
		r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		r.receiveShadows = false;
		return ps;
	}

	private static Gradient Fade(Color a, Color b)
	{
		Gradient g = new Gradient();
		g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
		return g;
	}

	// Firework: a rocket rises from 'from' to 'to', then bursts. 'scale' = size of the world (1 = a house).
	public static IEnumerator Firework(MonoBehaviour host, Vector3 from, Vector3 to, Color color, float scale, AudioSource sound, AudioClip clip)
	{
		ParticleSystem trail = Make("Rocket", from, null, additive: true, 200);
		ParticleSystem.MainModule tm = trail.main;
		tm.startLifetime = 0.45f;
		tm.startSpeed = 0.1f * scale;
		tm.startSize = 0.12f * scale;
		tm.startColor = Color.Lerp(color, Color.white, 0.6f);
		tm.loop = true;
		ParticleSystem.EmissionModule te = trail.emission;
		te.rateOverTime = 90f;
		ParticleSystem.ColorOverLifetimeModule tc = trail.colorOverLifetime;
		tc.enabled = true;
		tc.color = Fade(Color.white, color);
		trail.Play();
		if (sound != null && clip != null)
		{
			sound.PlayOneShot(clip, 0.55f);
		}
		float t = 0f;
		while (t < 1f && trail != null)
		{
			t += Time.deltaTime / 0.75f;
			trail.transform.position = Vector3.Lerp(from, to, 1f - (1f - t) * (1f - t));
			yield return null;
		}
		if (trail == null)
		{
			yield break;
		}
		trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
		Object.Destroy(trail.gameObject, 1f);
		Burst(to, color, scale);
	}

	public static void Burst(Vector3 at, Color color, float scale)
	{
		ParticleSystem ps = Make("Burst", at, null, additive: true, 260);
		ParticleSystem.MainModule m = ps.main;
		m.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
		m.startSpeed = new ParticleSystem.MinMaxCurve(1.6f * scale, 2.4f * scale);
		m.startSize = new ParticleSystem.MinMaxCurve(0.14f * scale, 0.26f * scale);
		m.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.5f));
		m.gravityModifier = 0.05f * scale;
		ParticleSystem.EmissionModule e = ps.emission;
		e.SetBursts(new[] { new ParticleSystem.Burst(0f, 170) });
		ParticleSystem.ShapeModule s = ps.shape;
		s.shapeType = ParticleSystemShapeType.Sphere;
		s.radius = 0.05f * scale;
		ParticleSystem.LimitVelocityOverLifetimeModule lv = ps.limitVelocityOverLifetime;
		lv.enabled = true;
		lv.dampen = 0.08f;
		lv.limit = 0.2f * scale;
		ParticleSystem.ColorOverLifetimeModule c = ps.colorOverLifetime;
		c.enabled = true;
		c.color = Fade(Color.white, color);
		ps.Play();
		Object.Destroy(ps.gameObject, 2.5f);
	}

	// Looping fire with smoke above it (burning house, lava). Returns the root to destroy later.
	public static GameObject Fire(Vector3 at, float size)
	{
		GameObject root = new GameObject("Fire");
		root.transform.position = at;
		ParticleSystem f = Make("Flames", Vector3.zero, root.transform, additive: true, 300);
		ParticleSystem.MainModule m = f.main;
		m.loop = true;
		m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
		m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * size, 1.1f * size);
		m.startSize = new ParticleSystem.MinMaxCurve(0.35f * size, 0.8f * size);
		m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.2f), new Color(1f, 0.35f, 0.05f));
		ParticleSystem.EmissionModule e = f.emission;
		e.rateOverTime = 55f;
		ParticleSystem.ShapeModule s = f.shape;
		s.shapeType = ParticleSystemShapeType.Cone;
		s.angle = 12f;
		s.radius = 0.35f * size;
		s.rotation = new Vector3(-90f, 0f, 0f);
		ParticleSystem.ColorOverLifetimeModule c = f.colorOverLifetime;
		c.enabled = true;
		c.color = Fade(new Color(1f, 0.85f, 0.4f), new Color(0.8f, 0.1f, 0.02f));
		ParticleSystem.SizeOverLifetimeModule sz = f.sizeOverLifetime;
		sz.enabled = true;
		sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
		f.Play();
		ParticleSystem k = Make("Smoke", new Vector3(0f, 0.6f * size, 0f), root.transform, additive: false, 120);
		ParticleSystem.MainModule km = k.main;
		km.loop = true;
		km.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
		km.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * size, 0.9f * size);
		km.startSize = new ParticleSystem.MinMaxCurve(0.7f * size, 1.2f * size);
		km.startColor = new Color(0.12f, 0.1f, 0.09f, 0.55f);
		ParticleSystem.EmissionModule ke = k.emission;
		ke.rateOverTime = 9f;
		ParticleSystem.ShapeModule ks = k.shape;
		ks.shapeType = ParticleSystemShapeType.Cone;
		ks.angle = 18f;
		ks.radius = 0.3f * size;
		ks.rotation = new Vector3(-90f, 0f, 0f);
		ParticleSystem.SizeOverLifetimeModule ksz = k.sizeOverLifetime;
		ksz.enabled = true;
		ksz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
		ParticleSystem.ColorOverLifetimeModule kc = k.colorOverLifetime;
		kc.enabled = true;
		Gradient g = new Gradient();
		g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
		kc.color = g;
		k.Play();
		return root;
	}

	// Coloured confetti falling around a point.
	public static void Confetti(Vector3 at, float scale)
	{
		ParticleSystem ps = Make("Confetti", at, null, additive: false, 300);
		ParticleSystem.MainModule m = ps.main;
		m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
		m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f * scale, 2.2f * scale);
		m.startSize = new ParticleSystem.MinMaxCurve(0.05f * scale, 0.09f * scale);
		m.startColor = new ParticleSystem.MinMaxGradient(new Gradient
		{
			colorKeys = new[] { new GradientColorKey(new Color(1f, 0.3f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.33f), new GradientColorKey(new Color(0.3f, 0.8f, 1f), 0.66f), new GradientColorKey(new Color(0.5f, 1f, 0.4f), 1f) }
		})
		{
			mode = ParticleSystemGradientMode.RandomColor
		};
		m.gravityModifier = 0.06f * scale;
		ParticleSystem.EmissionModule e = ps.emission;
		e.SetBursts(new[] { new ParticleSystem.Burst(0f, 220) });
		ParticleSystem.ShapeModule s = ps.shape;
		s.shapeType = ParticleSystemShapeType.Cone;
		s.angle = 35f;
		s.radius = 0.2f * scale;
		s.rotation = new Vector3(-90f, 0f, 0f);
		ParticleSystem.LimitVelocityOverLifetimeModule lv = ps.limitVelocityOverLifetime;
		lv.enabled = true;
		lv.dampen = 0.06f;
		lv.limit = 0.25f * scale;
		ps.Play();
		Object.Destroy(ps.gameObject, 3.5f);
	}

	// Magic shock wave (the volcano is sealed): a sphere of light plus a ring of sparks.
	public static void MagicBurst(Vector3 at, Color color, float scale)
	{
		ParticleSystem ps = Make("Magic", at, null, additive: true, 500);
		ParticleSystem.MainModule m = ps.main;
		m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
		m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * scale, 4f * scale);
		m.startSize = new ParticleSystem.MinMaxCurve(0.2f * scale, 0.5f * scale);
		m.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
		ParticleSystem.EmissionModule e = ps.emission;
		e.SetBursts(new[] { new ParticleSystem.Burst(0f, 300), new ParticleSystem.Burst(0.25f, 150) });
		ParticleSystem.ShapeModule s = ps.shape;
		s.shapeType = ParticleSystemShapeType.Sphere;
		s.radius = 0.3f * scale;
		ParticleSystem.LimitVelocityOverLifetimeModule lv = ps.limitVelocityOverLifetime;
		lv.enabled = true;
		lv.dampen = 0.1f;
		lv.limit = 0.3f * scale;
		ParticleSystem.ColorOverLifetimeModule c = ps.colorOverLifetime;
		c.enabled = true;
		c.color = Fade(Color.white, color);
		ps.Play();
		Object.Destroy(ps.gameObject, 3f);
	}

	// Small looping sparkles around a character (ULTRA look), parented to it.
	public static ParticleSystem Aura(Transform parent, Vector3 localPos, Color color, float radius, float size, float rate, bool rising)
	{
		ParticleSystem ps = Make("Aura", localPos, parent, additive: true, 80);
		ParticleSystem.MainModule m = ps.main;
		m.loop = true;
		m.simulationSpace = ParticleSystemSimulationSpace.Local;
		m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
		m.startSpeed = rising ? new ParticleSystem.MinMaxCurve(radius * 0.3f, radius * 0.6f) : new ParticleSystem.MinMaxCurve(0f, radius * 0.15f);
		m.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
		m.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.5f));
		ParticleSystem.EmissionModule e = ps.emission;
		e.rateOverTime = rate;
		ParticleSystem.ShapeModule s = ps.shape;
		s.shapeType = rising ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
		s.radius = radius;
		s.rotation = rising ? new Vector3(-90f, 0f, 0f) : Vector3.zero;
		ParticleSystem.ColorOverLifetimeModule c = ps.colorOverLifetime;
		c.enabled = true;
		Gradient g = new Gradient();
		g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
		c.color = g;
		ps.Play();
		return ps;
	}
}
