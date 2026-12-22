using System;
using System.Collections.Generic;

[Serializable]
public class Game
{
	public int numberOfPlayers;

	public List<PlayerAccount> listOfPlayers;

	public Game(int numberOfPlayers, List<PlayerAccount> listOfPlayers)
	{
		this.numberOfPlayers = numberOfPlayers;
		this.listOfPlayers = listOfPlayers;
	}
}
