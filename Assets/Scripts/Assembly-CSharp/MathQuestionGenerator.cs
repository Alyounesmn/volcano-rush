using System.Collections.Generic;
using System.Linq;

// Volcano Rush - math questions made on the fly, so they never repeat and are always correct.
// level 0 = easy (mental arithmetic, dice sums), 1 = medium (tables, %, simple equations),
// 2 = hard (equations, priorities, square roots, discounts, powers).
public static class MathQuestionGenerator
{
	public static Question Make(int level)
	{
		var r = new System.Random(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
		string text;
		int answer;
		switch (level)
		{
		case 0:
			switch (r.Next(8))
			{
			case 5: { int s0 = r.Next(1, 10), k = r.Next(2, 6); text = $"What comes next?  {s0}, {s0 + k}, {s0 + 2 * k}, {s0 + 3 * k}, ?"; answer = s0 + 4 * k; break; }
			case 6: { int c = r.Next(2, 6), d = r.Next(1, 5); text = $"How many legs do {c} chickens and {d} cats have?"; answer = c * 2 + d * 4; break; }
			case 7: { int h = r.Next(1, 9), plus = r.Next(2, 4); text = $"It is {h} o'clock. What hour is it {plus} hours later?"; answer = h + plus; break; }
			case 0: { int a = r.Next(5, 50), b = r.Next(5, 50); text = $"{a} + {b} = ?"; answer = a + b; break; }
			case 1: { int a = r.Next(20, 99), b = r.Next(5, a); text = $"{a} - {b} = ?"; answer = a - b; break; }
			case 2: { int a = r.Next(2, 10), b = r.Next(2, 10); text = $"{a} x {b} = ?"; answer = a * b; break; }
			case 3: { int b = r.Next(2, 10); answer = r.Next(2, 10); text = $"{b * answer} / {b} = ?"; break; }
			default: { int a = r.Next(1, 7), b = r.Next(1, 7); text = $"Your dice show {a} and {b}. How many tiles do you move?"; answer = a + b; break; }
			}
			break;
		case 1:
			switch (r.Next(8))
			{
			case 5: { int s0 = r.Next(1, 6), m = r.Next(2, 4); text = $"What comes next?  {s0}, {s0 * m}, {s0 * m * m}, {s0 * m * m * m}, ?"; answer = s0 * m * m * m * m; break; }
			case 6: { int n = r.Next(2, 6), price = r.Next(2, 9) * 5, pay = (n * price / 100 + 1) * 100; text = $"You buy {n} pens at {price} DA each and pay {pay} DA. How much change?"; answer = pay - n * price; break; }
			case 7: { int ali = r.Next(6, 15), diff = r.Next(2, 8), later = r.Next(2, 6); text = $"Sara is {diff} years older than Ali. Ali is {ali}. How old is Sara in {later} years?"; answer = ali + diff + later; break; }
			case 0: { int a = r.Next(11, 30), b = r.Next(3, 10); text = $"{a} x {b} = ?"; answer = a * b; break; }
			case 1: { int[] ps = { 10, 20, 25, 50 }; int p = ps[r.Next(ps.Length)], n = r.Next(2, 20) * 20; text = $"What is {p}% of {n}?"; answer = n * p / 100; break; }
			case 2: { int x = r.Next(2, 20), a = r.Next(2, 30); text = $"Find n:  n + {a} = {x + a}"; answer = x; break; }
			case 3: { int a = r.Next(2, 10), b = r.Next(2, 10), c = r.Next(2, 20); text = $"{a} x {b} + {c} = ?"; answer = a * b + c; break; }
			default: { int a = r.Next(1, 7), b = r.Next(1, 7), c = r.Next(1, 7); text = $"Three dice show {a}, {b} and {c}. What is the total?"; answer = a + b + c; break; }
			}
			break;
		default:
			switch (r.Next(9))
			{
			case 6: { int a = r.Next(1, 5), b = r.Next(a, a + 4); int c = a + b, d = b + c, e = c + d; text = $"What comes next?  {a}, {b}, {c}, {d}, {e}, ?"; answer = d + e; break; }
			case 7: { int n = r.Next(3, 9); text = $"{n} friends each shake hands once with every other friend. How many handshakes?"; answer = n * (n - 1) / 2; break; }
			case 8: { int st = r.Next(1, 6); text = $"What comes next?  {st * st}, {(st + 1) * (st + 1)}, {(st + 2) * (st + 2)}, {(st + 3) * (st + 3)}, ?"; answer = (st + 4) * (st + 4); break; }
			case 0: { int x = r.Next(2, 12), a = r.Next(2, 9), b = r.Next(1, 30); text = $"Find n:  {a}n + {b} = {a * x + b}"; answer = x; break; }
			case 1: { int a = r.Next(2, 30), b = r.Next(2, 10), c = r.Next(2, 10), d = r.Next(1, 20); text = $"{a} + {b} x {c} - {d} = ?"; answer = a + b * c - d; break; }
			case 2: { int n = r.Next(11, 25); text = $"What is the square root of {n * n}?"; answer = n; break; }
			case 3: { int m = r.Next(10, 60), d1 = r.Next(1, 9), d2 = r.Next(1, 9); text = $"What is the average of {m - d1}, {m + d2} and {m + d1 - d2}?"; answer = m; break; }
			case 4: { int[] ps = { 10, 20, 25, 50 }; int p = ps[r.Next(ps.Length)], price = r.Next(1, 10) * 200; text = $"A {price} DA shirt is {p}% off. What is the new price (DA)?"; answer = price * (100 - p) / 100; break; }
			default: { int n = r.Next(5, 11); text = $"What is 2 to the power of {n}?"; answer = 1 << n; break; }
			}
			break;
		}

		// Three wrong answers close to the right one (typical mistakes: +-1, +-2, +-10).
		var wrong = new List<int>();
		int[] offsets = { 1, -1, 2, -2, 10, -10, 3, -3, 5, -5 };
		foreach (int o in offsets.OrderBy(_ => r.Next()))
		{
			int w = answer + o;
			if (w != answer && (w >= 0 || answer < 0) && !wrong.Contains(w)) wrong.Add(w);
			if (wrong.Count == 3) break;
		}
		var all = new List<int>(wrong) { answer };
		all = all.OrderBy(_ => r.Next()).ToList();
		int[] difficulty = { 2, 5, 8 };
		return Question.Create(text, all.Select(v => v.ToString()).ToArray(), all.IndexOf(answer), difficulty[level], NormalQuizManager.TimerForLevel(level));
	}
}
