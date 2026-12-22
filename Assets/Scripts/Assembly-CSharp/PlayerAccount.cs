using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

public class PlayerAccount
{
	public string name { get; set; }

	public string password { get; set; }

	public long elo { get; set; }

	public PlayerAccount(string name, string password)
	{
		this.name = name;
		this.password = password;
		elo = 1000L;
	}

	public bool saveInJSON()
	{
		string text = Path.Combine(Directory.GetCurrentDirectory(), "Players.json");
		Dictionary<string, PlayerAccount> dictionary = new Dictionary<string, PlayerAccount>();
		if (File.Exists("Players.json"))
		{
			string text2 = File.ReadAllText(text);
			if (text2 != null)
			{
				dictionary = JsonConvert.DeserializeObject<Dictionary<string, PlayerAccount>>(text2);
			}
		}
		else
		{
			File.Create(text).Close();
		}
		bool result;
		if (!dictionary.ContainsKey(name))
		{
			dictionary.Add(name, this);
			result = true;
		}
		else
		{
			Console.WriteLine("This player already exists!");
			result = false;
		}
		string contents = JsonConvert.SerializeObject(dictionary, Formatting.Indented);
		File.WriteAllText(text, contents);
		return result;
	}
}
